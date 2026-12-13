using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// Part 5 — "one door for money that leaves and comes in, and advances are not mistakes".
///
/// The owner's decisions (2026-12-06):
///   1. An expense or an owner's drawing may be paid from a wallet. It is written in the online
///      book through the same door as everything else, and it must NOT be counted against the
///      drawer - money that never sat in the till cannot make the cashier look short.
///   2. A customer MAY pay more than he owes. The extra is his own money with us (an advance), it is
///      said in words, and it is never a refusal.
///   3. A supplier MAY be paid before the goods arrive. Spec 9.1.3 / rule U-30: allowed, only an
///      alert - not a block.
///
/// Every promise below has its own named test, and none of them touch each other's numbers.
/// </summary>
public sealed class Part5AdvanceAndExpenseTests
{
    // ---------------------------------------------------------------------------------------------
    // The two fixtures this file needs, written where their shape is visible.
    // ---------------------------------------------------------------------------------------------

    /// <summary>
    /// A customer who already owes money. TestData.AddCustomer always starts at zero, so the opening
    /// balance is set here - the same column the shop's own carried-forward udhaar uses.
    /// </summary>
    private static int CustomerOwing(TestDatabase test, long paisAs)
    {
        var id = TestData.AddCustomer(test);

        using var connection = test.Database.Open();

        // BOTH columns: the page counts the opening as the khata's start, and the stored balance is
        // what the running total must equal. Setting only balance_paisa made "BooksMatch" red in my
        // first version - the page said 0 opening, the row said 100000, and the difference was real.
        test.Database.Execute(connection,
            "UPDATE customers SET opening_balance_paisa = @p, balance_paisa = @p WHERE id = @id;",
            new { p = paisAs, id });

        return id;
    }

    /// <summary>The supplier's khata, built exactly as the other test files build it.</summary>
    private static SupplierLedgerService Suppliers(TestDatabase test) =>
        new(test.Database, test.Audit, new NumberingService(test.Settings), test.Settings,
            new PermissionService(test.Database, test.Log, test.Audit), test.Log);

    /// <summary>Cash operations must use a real synthetic shift, just like the shop requires.</summary>
    private static void OpenCashShift(TestDatabase test, string note)
    {
        var opened = TestData.Shifts(test).Open(TestData.Owner, 100000, note);
        Assert.True(opened.Ok, opened.Error);
    }

    // ---------------------------------------------------------------------------------------------
    // 1. An expense paid from a wallet
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public void AnExpensePaidFromAWallet_WritesOneLineInTheBookAndLeavesTheDrawerAlone()
    {
        using var test = new TestDatabase();
        var expenses = TestData.CashOut(test);
        var ledger = new OnlineLedgerService(test.Database, test.Audit, test.Log);

        using (var connection = test.Database.Open())
        {
            // The wallet must hold the money before it can pay: an opening line of Rs 500.
            Assert.True(ledger.Write(connection, TestData.Owner, new OnlineLedgerService.Line
            {
                Tag = OnlineLedgerService.Easypaisa, Direction = "opening", AmountPaisa = 50000, Cause = "opening"
            }).Ok);
        }

        var saved = expenses.AddExpense(TestData.Owner, new ExpenseInput
        {
            Category = "tea",
            Title = "Tea for the counter",
            AmountPaisa = 15000,
            PaidMethod = "online",
            Tag = OnlineLedgerService.Easypaisa
        });

        Assert.True(saved.Ok, saved.Error);

        using var check = test.Database.Open();

        // The method is on the row, so every reader can tell which pocket paid.
        Assert.Equal("online", Convert.ToString(test.Database.Scalar(check,
            "SELECT paid_method FROM expenses WHERE id = @id;", new { id = saved.Value!.Id })));

        // The wallet moved exactly once, out, pointed at the expense.
        Assert.Equal(1L, Convert.ToInt64(test.Database.Scalar(check,
            "SELECT COUNT(1) FROM online_entries WHERE expense_id = @id AND direction = 'out';",
            new { id = saved.Value.Id })));
        Assert.Equal(35000L, ledger.BalancePaisa(check, OnlineLedgerService.Easypaisa));
    }

    [Fact]
    public void ACashExpense_SaysCashAndNeverTouchesAWallet()
    {
        using var test = new TestDatabase();
        var expenses = TestData.CashOut(test);
        OpenCashShift(test, "Part 5 cash expense");

        var saved = expenses.AddExpense(TestData.Owner, new ExpenseInput
        {
            Category = "tea", Title = "Tea for the counter", AmountPaisa = 15000
        });

        Assert.True(saved.Ok, saved.Error);

        using var check = test.Database.Open();
        Assert.Equal("cash", Convert.ToString(test.Database.Scalar(check,
            "SELECT paid_method FROM expenses WHERE id = @id;", new { id = saved.Value!.Id })));
        Assert.Equal(0L, Convert.ToInt64(test.Database.Scalar(check,
            "SELECT COUNT(1) FROM online_entries;")));
    }

    [Fact]
    public void AnOnlineExpenseWithoutAWallet_IsRefusedInWordsAndWritesNothing()
    {
        using var test = new TestDatabase();
        var expenses = TestData.CashOut(test);

        var refused = expenses.AddExpense(TestData.Owner, new ExpenseInput
        {
            Category = "tea", Title = "Tea for the counter", AmountPaisa = 15000, PaidMethod = "online"
        });

        Assert.False(refused.Ok);
        Assert.Contains("wallet", refused.Error!);
        Assert.Contains("cannot follow", refused.Error!);

        using var check = test.Database.Open();
        Assert.Equal(0L, Convert.ToInt64(test.Database.Scalar(check, "SELECT COUNT(1) FROM expenses;")));
    }

    [Fact]
    public void AnOnlineExpenseBiggerThanTheWallet_IsRefusedAndNeitherRowSurvives()
    {
        using var test = new TestDatabase();
        var expenses = TestData.CashOut(test);

        // No opening line at all: the wallet is empty, and the book never goes below zero.
        var refused = expenses.AddExpense(TestData.Owner, new ExpenseInput
        {
            Category = "tea", Title = "A big repair", AmountPaisa = 900000,
            PaidMethod = "online", Tag = OnlineLedgerService.Easypaisa
        });

        Assert.False(refused.Ok);
        Assert.Contains("never goes below zero", refused.Error!);

        using var check = test.Database.Open();
        Assert.Equal(0L, Convert.ToInt64(test.Database.Scalar(check, "SELECT COUNT(1) FROM expenses;")));
        Assert.Equal(0L, Convert.ToInt64(test.Database.Scalar(check, "SELECT COUNT(1) FROM online_entries;")));
    }

    // ---------------------------------------------------------------------------------------------
    // 2. The owner's own drawing from a wallet
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public void AnOnlineDrawing_LeavesTheWalletAndKeepsItsCashType()
    {
        using var test = new TestDatabase();
        var expenses = TestData.CashOut(test);
        var ledger = new OnlineLedgerService(test.Database, test.Audit, test.Log);

        using (var connection = test.Database.Open())
        {
            Assert.True(ledger.Write(connection, TestData.Owner, new OnlineLedgerService.Line
            {
                Tag = OnlineLedgerService.Easypaisa, Direction = "opening", AmountPaisa = 50000, Cause = "opening"
            }).Ok);
        }

        var saved = expenses.AddDrawing(TestData.Owner, new DrawingInput
        {
            Type = "cash", AmountPaisa = 20000, PaidMethod = "online", Tag = OnlineLedgerService.Easypaisa
        });

        Assert.True(saved.Ok, saved.Error);

        using var check = test.Database.Open();

        // 'goods' vs 'cash' is still the drawing's own fact; the method is the second question.
        Assert.Equal("cash", Convert.ToString(test.Database.Scalar(check,
            "SELECT type FROM owner_drawings WHERE id = @id;", new { id = saved.Value!.Id })));
        Assert.Equal("online", Convert.ToString(test.Database.Scalar(check,
            "SELECT paid_method FROM owner_drawings WHERE id = @id;", new { id = saved.Value.Id })));

        Assert.Equal(1L, Convert.ToInt64(test.Database.Scalar(check,
            "SELECT COUNT(1) FROM online_entries WHERE drawing_id = @id AND direction = 'out';",
            new { id = saved.Value.Id })));
        Assert.Equal(30000L, ledger.BalancePaisa(check, OnlineLedgerService.Easypaisa));
    }

    // ---------------------------------------------------------------------------------------------
    // 3. The drawer: only cash money is counted against it
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public void TheDrawerCountsOnlyCash_SoAWalletExpenseCannotMakeTheCashierLookShort()
    {
        using var test = new TestDatabase();
        var expenses = TestData.CashOut(test);
        var ledger = new OnlineLedgerService(test.Database, test.Audit, test.Log);

        var shift = TestData.Shifts(test).Open(TestData.Owner, 100000, "Part 5 drawer");
        Assert.True(shift.Ok, shift.Error);

        using (var connection = test.Database.Open())
        {
            Assert.True(ledger.Write(connection, TestData.Owner, new OnlineLedgerService.Line
            {
                Tag = OnlineLedgerService.Easypaisa, Direction = "opening", AmountPaisa = 50000, Cause = "opening"
            }).Ok);
        }

        // The same money is spent twice in different pockets: the drawer pays one, the wallet the other.
        Assert.True(expenses.AddExpense(TestData.Owner, new ExpenseInput
        {
            Category = "tea", Title = "Drawer tea", AmountPaisa = 4000
        }).Ok);
        Assert.True(expenses.AddExpense(TestData.Owner, new ExpenseInput
        {
            Category = "repair", Title = "Wallet repair", AmountPaisa = 6000,
            PaidMethod = "online", Tag = OnlineLedgerService.Easypaisa
        }).Ok);

        var page = TestData.Shifts(test).Page(TestData.Owner);
        Assert.True(page.Ok, page.Error);

        var drawer = page.Value!.Current!;

        // Only the 4000 that really left the drawer. The 6000 that left the wallet is NOT in here -
        // before Part 5 both were, and the cashier was short by money the till never held.
        Assert.Equal(4000L, drawer.ExpensesPaisa);
    }

    // ---------------------------------------------------------------------------------------------
    // 4. A customer's advance
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public void ACustomerMayPayMoreThanHeOwes_AndTheExtraIsSaidInWords()
    {
        using var test = new TestDatabase();
        var customer = CustomerOwing(test, 100000);
        var ledger = TestData.Ledger(test);
        OpenCashShift(test, "Part 5 customer advance");

        var saved = ledger.Collect(TestData.Owner, customer, 100100, "cash", "Paid a little extra");

        Assert.True(saved.Ok, saved.Error);

        // The khata is now HIS money with us: negative by exactly one PAISA (the whole book is paisa;
        // I read -1 as a rupee in the first version and CI named the test, not the code).
        Assert.Equal(-100L, saved.Value.NewBalancePaisa);
        Assert.NotNull(saved.Value.AdvanceNote);
        Assert.Contains("advance", saved.Value.AdvanceNote!);
        // Money.Format speaks in paisa: one paisa over the khata reads "Rs 0.01". The same lesson
        // CI taught on the supplier side, and the code was right both times.
        Assert.Contains("Rs 1", saved.Value.AdvanceNote!);

        Assert.True(ledger.Page(TestData.Owner, customer).Value!.BooksMatch);
    }

    [Fact]
    public void APaymentAgainstAnAlreadyNegativeKhata_IsRefusedAndSaysWhy()
    {
        using var test = new TestDatabase();
        var customer = CustomerOwing(test, 100000);
        var ledger = TestData.Ledger(test);
        OpenCashShift(test, "Part 5 customer advance refusal");

        Assert.True(ledger.Collect(TestData.Owner, customer, 100001, "cash", null).Ok);

        var refused = ledger.Collect(TestData.Owner, customer, 5000, "cash", null);

        Assert.False(refused.Ok);
        Assert.Contains("advance", refused.Error!);
        Assert.Contains("nothing to pay", refused.Error!);
    }

    [Fact]
    public void AnOnlineKhataCollection_ArrivesInTheWalletItWasSentTo()
    {
        using var test = new TestDatabase();
        var customer = CustomerOwing(test, 100000);
        var ledger = TestData.Ledger(test);
        var book = new OnlineLedgerService(test.Database, test.Audit, test.Log);

        var saved = ledger.Collect(TestData.Owner, customer, 30000, "online", "Sent by Easypaisa",
            tag: OnlineLedgerService.Easypaisa);

        Assert.True(saved.Ok, saved.Error);

        using var check = test.Database.Open();

        // The wallet really holds it, and the line points at the customer, not at a bill.
        Assert.Equal(30000L, book.BalancePaisa(check, OnlineLedgerService.Easypaisa));
        Assert.Equal(1L, Convert.ToInt64(test.Database.Scalar(check, @"
SELECT COUNT(1) FROM online_entries
WHERE direction = 'in' AND cause = 'collection' AND customer_id = @id;", new { id = customer })));
    }

    [Fact]
    public void AnOnlineCollectionWithoutAWallet_IsRefusedAndNothingIsWritten()
    {
        using var test = new TestDatabase();
        var customer = CustomerOwing(test, 100000);
        var ledger = TestData.Ledger(test);

        var refused = ledger.Collect(TestData.Owner, customer, 30000, "online", null);

        Assert.False(refused.Ok);
        Assert.Contains("wallet", refused.Error!);

        using var check = test.Database.Open();
        Assert.Equal(0L, Convert.ToInt64(test.Database.Scalar(check, "SELECT COUNT(1) FROM payments;")));
        Assert.Equal(100000L, Convert.ToInt64(test.Database.Scalar(check,
            "SELECT balance_paisa FROM customers WHERE id = @id;", new { id = customer })));
    }

    // ---------------------------------------------------------------------------------------------
    // 5. A supplier's advance (allowed, only an alert)
    // ---------------------------------------------------------------------------------------------

    [Fact]
    public void ASupplierMayBePaidBeforeTheGoodsArrive_AndTheSlipSaysAdvance()
    {
        using var test = new TestDatabase();
        var supplier = TestData.AddSupplier(test, openingPaisa: 0);
        var ledger = Suppliers(test);
        OpenCashShift(test, "Part 5 supplier advance");

        var saved = ledger.Pay(TestData.Owner, supplier, 25000, "cash", "Advance for next stock");

        Assert.True(saved.Ok, saved.Error);
        Assert.NotNull(saved.Value!.AdvanceNote);
        Assert.Contains("ahead of any goods", saved.Value.AdvanceNote!);

        // The spec's own convention: a negative payable means the supplier owes the shop.
        Assert.Equal(-25000L, saved.Value.NewBalancePaisa);
        Assert.True(ledger.Page(TestData.Owner, supplier).Value!.BooksMatch);
    }

    [Fact]
    public void PayingASupplierWhoAlreadyOwesUs_AddsToThatCreditAndSaysSo()
    {
        using var test = new TestDatabase();
        var supplier = TestData.AddSupplier(test, openingPaisa: 0);
        var ledger = Suppliers(test);
        OpenCashShift(test, "Part 5 supplier credit");

        Assert.True(ledger.Pay(TestData.Owner, supplier, 10000, "cash", null).Ok);

        var saved = ledger.Pay(TestData.Owner, supplier, 5000, "cash", null);

        Assert.True(saved.Ok, saved.Error);
        Assert.NotNull(saved.Value!.AdvanceNote);
        Assert.Contains("already owes the shop", saved.Value.AdvanceNote!);
        Assert.Equal(-15000L, saved.Value.NewBalancePaisa);
    }
}
