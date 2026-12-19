using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// Part 4 of the online-money work: the refund, and the id that may run only once.
///
/// Two of the owner's decisions live here (2026-12-06):
///
///   1. **"One id, once - and if possible always once, because one receipt must not run in two
///      bills."** A wallet's id is the receipt of ONE transfer, so the same id on yesterday's bill
///      and today's is the same money claimed twice.
///   2. **The refund's method is chosen when the money is handed over** - cash, online, or goods -
///      with his standing rule: *cash only from the drawer, and online only once the money has
///      really left*. So an online refund is created first as "owed", and a separate step writes the
///      payout when the owner comes back from the wallet app.
///
/// The khata rule is deliberately untouched: an unpaid bill is reduced before any money is handed
/// back, and the owner kept that exactly as it was.
/// </summary>
public sealed class OnlineRefundTests
{
    private static (SaleService Sales, ReturnService Returns, int ProductId) Build(TestDatabase test)
    {
        var product = TestData.AddProduct(test, costPaisa: 20000, retailPaisa: 30000, batchQty: 100);
        return (TestData.Sales(test), TestData.Returns(test), product);
    }

    /// <summary>A bill paid wholly through the wallet - the shape an online refund comes from.</summary>
    private static SaleInput OnlineBill(int productId, string reference)
    {
        var input = TestData.Cart(productId);
        input.PaymentMethod = "split";
        input.Payments = new List<SalePaymentInput>
        {
            new() { Method = "online", AmountPaisa = 15000, Tag = OnlineLedgerService.Easypaisa, TransactionRef = reference },
            new() { Method = "cash", AmountPaisa = 15000 }
        };

        return input;
    }

    private static ReturnInput WithMethod(ReturnInput input, string method, string? tag = null)
    {
        input.RefundMethod = method;
        input.RefundTag = tag;
        return input;
    }

    private static long Count(TestDatabase test, string sql, object? parameters = null) =>
        Convert.ToInt64(test.Database.Scalar(test.Database.Open(), sql, parameters) ?? -1L);

    // ---------------------------- 1. one id, once ----------------------------

    [Fact]
    public void TheSameTransactionIdCannotBeUsedOnASecondBill_Later()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var sales = TestData.Sales(test);

        var first = sales.Create(OnlineBill(product, "ABC123"), TestData.Owner);
        Assert.True(first.Ok, first.Error);

        // The owner: "one receipt must not run in two bills."
        var second = sales.Create(OnlineBill(product, "ABC123"), TestData.Owner);

        Assert.False(second.Ok);
        Assert.Contains("ABC123", second.Error);
        Assert.Contains("already used", second.Error);

        using var connection = test.Database.Open();
        Assert.Equal(1L, Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT COUNT(1) FROM sales;") ?? 0L));
    }

    [Fact]
    public void OneIdOnTwoBillsIsRefusedInTheSameWayOnTheNextDay()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var sales = TestData.Sales(test);

        Assert.True(sales.Create(OnlineBill(product, "XYZ9"), TestData.Owner).Ok);

        // Nothing about the rule is "today": the check reads the whole book, so a bill from last week
        // blocks the id exactly like one from a minute ago.
        using (var connection = test.Database.Open())
        {
            test.Database.Execute(connection,
                "UPDATE online_entries SET date = '2025-01-01 09:00:00' WHERE txn_ref = 'XYZ9';");
        }

        var later = sales.Create(OnlineBill(product, "XYZ9"), TestData.Owner);

        Assert.False(later.Ok);
        Assert.Contains("2025-01-01", later.Error);
    }

    [Fact]
    public void TwoIdsOnOneBillAreStillFine_AndBothAreSpent()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var sales = TestData.Sales(test);

        // "600 + 400" spends two ids. Neither may be reused afterwards - that is the point of the
        // rule, and it is checked on both.
        Assert.True(sales.Create(OnlineBill(product, "600+400"), TestData.Owner).Ok);

        Assert.False(sales.Create(OnlineBill(product, "600"), TestData.Owner).Ok);
        Assert.False(sales.Create(OnlineBill(product, "400"), TestData.Owner).Ok);

        // The whole bill is judged before a row is written, so a bill that tries one fresh id and one
        // spent id writes nothing at all.
        var mixed = sales.Create(OnlineBill(product, "777+400"), TestData.Owner);
        Assert.False(mixed.Ok);

        using var connection = test.Database.Open();
        Assert.Equal(1L, Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT COUNT(1) FROM sales;") ?? 0L));
    }

    // ---------------------------- 2. the refund's three ways ----------------------------

    [Fact]
    public void AnOnlineRefund_IsOwedFirstAndTheMoneyLeavesOnlyWhenPaidOut()
    {
        using var test = new TestDatabase();
        var (sales, returns, product) = Build(test);

        var bill = sales.Create(TestData.Cart(product, qty: 1), TestData.Owner);
        Assert.True(bill.Ok, bill.Error);

        var refund = returns.Create(
            WithMethod(TestData.Return(bill.Value!, 1), "online", OnlineLedgerService.Easypaisa),
            TestData.Owner);

        Assert.True(refund.Ok, refund.Error);
        Assert.Equal(30000L, refund.Value!.OnlinePaisa);
        Assert.Equal(0L, refund.Value.CashPaisa);

        using var connection = test.Database.Open();

        // The row claims the wallet part, and claims no cash: the drawer is untouched.
        var cashPart = Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT cash_refund_paisa FROM sale_returns WHERE id = @id;", new { id = refund.Value.ReturnId }));
        Assert.Equal(0L, cashPart);

        // The wallet is UNTOUCHED: an unpaid refund is a promise, not money. My first design wrote an
        // 'in' row here and CI proved it invented an arrival - the wallet then "held" money the shop
        // never received. The refund row itself is the record that money is owed.
        Assert.Equal(0L, Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT COUNT(1) FROM online_entries WHERE return_id = @id;",
            new { id = refund.Value.ReturnId })));

        // The wallet it is owed through is kept ON THE REFUND ROW, because a payout must not guess.
        Assert.Equal("easypaisa", test.Database.Scalar(connection,
            "SELECT refund_tag FROM sale_returns WHERE id = @id;", new { id = refund.Value.ReturnId })?.ToString());
    }

    [Fact]
    public void PayingOutAnOnlineRefund_MovesTheWalletExactlyOnce()
    {
        using var test = new TestDatabase();
        var (sales, returns, product) = Build(test);

        var bill = sales.Create(TestData.Cart(product, qty: 1), TestData.Owner);
        Assert.True(bill.Ok, bill.Error);

        // The wallet must hold the money before it can give it back: an opening line of Rs 500.
        var ledger = new OnlineLedgerService(test.Database, test.Audit, test.Log);
        using (var openConnection = test.Database.Open())
        {
            var opened = ledger.Write(openConnection, TestData.Owner, new OnlineLedgerService.Line
            {
                Tag = OnlineLedgerService.Easypaisa, Direction = "opening", AmountPaisa = 50000, Cause = "opening"
            });
            Assert.True(opened.Ok, opened.Error);
        }

        var refund = returns.Create(
            WithMethod(TestData.Return(bill.Value!, 1), "online", OnlineLedgerService.Easypaisa),
            TestData.Owner);
        Assert.True(refund.Ok, refund.Error);

        var paid = returns.WriteOnlineRefund(refund.Value!.ReturnId, TestData.Owner);

        Assert.True(paid.Ok, paid.Error);

        using (var payConnection = test.Database.Open())
        {
            Assert.Equal(20000L, ledger.BalancePaisa(payConnection, OnlineLedgerService.Easypaisa));
            Assert.Equal(1L, Convert.ToInt64(test.Database.Scalar(payConnection,
                "SELECT COUNT(1) FROM online_entries WHERE return_id = @id AND direction = 'out';",
                new { id = refund.Value.ReturnId })));
        }

        // The owner's rule in one line: saying "paid" twice must not pay twice.
        var again = returns.WriteOnlineRefund(refund.Value.ReturnId, TestData.Owner);

        Assert.False(again.Ok);
        Assert.Contains("already left the wallet", again.Error);

        using (var againConnection = test.Database.Open())
        {
            Assert.Equal(20000L, ledger.BalancePaisa(againConnection, OnlineLedgerService.Easypaisa));
        }
    }

    [Fact]
    public void PendingOnlineRefundQueueShowsUnpaidRowsAndClearsAfterPayout()
    {
        using var test = new TestDatabase();
        var (sales, returns, product) = Build(test);
        var bill = sales.Create(TestData.Cart(product, qty: 1), TestData.Owner);
        Assert.True(bill.Ok, bill.Error);

        var refund = returns.Create(
            WithMethod(TestData.Return(bill.Value!, 1), "online", OnlineLedgerService.Easypaisa),
            TestData.Owner);
        Assert.True(refund.Ok, refund.Error);

        var pending = returns.PendingOnlineRefunds(TestData.Owner);
        Assert.True(pending.Ok, pending.Error);
        var row = Assert.Single(pending.Value!);
        Assert.Equal(refund.Value!.ReturnId, row.ReturnId);
        Assert.Equal(refund.Value.OnlinePaisa, row.AmountPaisa);
        Assert.Equal(row.AmountPaisa, row.UnsettledPaisa);
        Assert.True(row.IsReadyToPay);

        var ledger = new OnlineLedgerService(test.Database, test.Audit, test.Log);
        using (var connection = test.Database.Open())
        {
            var opening = ledger.Write(connection, TestData.Owner, new OnlineLedgerService.Line
            {
                Tag = OnlineLedgerService.Easypaisa,
                Direction = "opening",
                AmountPaisa = 50000,
                Cause = "opening"
            });
            Assert.True(opening.Ok, opening.Error);
        }

        var paid = returns.WriteOnlineRefund(refund.Value.ReturnId, TestData.Owner);
        Assert.True(paid.Ok, paid.Error);

        var afterPayout = returns.PendingOnlineRefunds(TestData.Owner);
        Assert.True(afterPayout.Ok, afterPayout.Error);
        Assert.Empty(afterPayout.Value!);
    }

    [Fact]
    public void AnOnlineRefundCannotBePaidOut_WhenTheWalletDoesNotHoldTheMoney()
    {
        using var test = new TestDatabase();
        var (sales, returns, product) = Build(test);

        var bill = sales.Create(TestData.Cart(product, qty: 1), TestData.Owner);
        var refund = returns.Create(
            WithMethod(TestData.Return(bill.Value!, 1), "online", OnlineLedgerService.Easypaisa),
            TestData.Owner);
        Assert.True(refund.Ok, refund.Error);

        // The wallet is empty: money that would leave it is the exact thing the owner's rule forbids.
        var paid = returns.WriteOnlineRefund(refund.Value!.ReturnId, TestData.Owner);

        Assert.False(paid.Ok);
        Assert.Contains("only", paid.Error);

        using var connection = test.Database.Open();
        Assert.Equal(0L, Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT COUNT(1) FROM online_entries WHERE return_id = @id AND direction = 'out';",
            new { id = refund.Value.ReturnId })));
    }

    [Fact]
    public void AProductRefundMovesNoMoneyAtAll_AndSaysSoWithoutTheZeroSentence()
    {
        using var test = new TestDatabase();
        var (sales, returns, product) = Build(test);

        var bill = sales.Create(TestData.Cart(product, qty: 1), TestData.Owner);
        var result = returns.Create(WithMethod(TestData.Return(bill.Value!, 1), "product"), TestData.Owner);

        Assert.True(result.Ok, result.Error);
        Assert.Equal(0L, result.Value!.CashPaisa);
        Assert.Equal(0L, result.Value.OnlinePaisa);

        // Goods came back, money did not move: the drawer and the book are both untouched.
        Assert.Equal(0L, Count(test, "SELECT COALESCE(SUM(cash_refund_paisa), 0) FROM sale_returns;"));

        // And the customer is NOT told "your refund is zero" - he walked out with goods instead.
        Assert.DoesNotContain(result.Value.Warnings, warning => warning.Contains("refund for these items is zero"));
    }

    [Fact]
    public void ACashRefundIsStillCash_AndNeverTouchesTheBook()
    {
        using var test = new TestDatabase();
        var (sales, returns, product) = Build(test);

        var bill = sales.Create(TestData.Cart(product, qty: 1), TestData.Owner);

        // No method chosen at all: the old behaviour, exactly as before this part.
        var result = returns.Create(TestData.Return(bill.Value!, 1), TestData.Owner);

        Assert.True(result.Ok, result.Error);
        Assert.Equal(30000L, result.Value!.CashPaisa);
        Assert.Equal(0L, result.Value.OnlinePaisa);
        Assert.Equal("cash", result.Value.RefundMethod);

        using var connection = test.Database.Open();
        Assert.Equal(0L, Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT COUNT(1) FROM online_entries;") ?? 0L));
    }

    [Fact]
    public void AnOnlineRefundWithoutAWalletIsRefused_BecauseNobodyCouldFindTheMoneyAgain()
    {
        using var test = new TestDatabase();
        var (sales, returns, product) = Build(test);

        var bill = sales.Create(TestData.Cart(product, qty: 1), TestData.Owner);

        var result = returns.Create(WithMethod(TestData.Return(bill.Value!, 1), "online", tag: null), TestData.Owner);

        Assert.False(result.Ok);
        Assert.Contains("which wallet", result.Error);

        using var connection = test.Database.Open();
        Assert.Equal(0L, Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT COUNT(1) FROM sale_returns;") ?? 0L));
    }

    [Fact]
    public void AnOldMarkedRepeatIsHistory_AndTheBookStaysClean()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var sales = TestData.Sales(test);

        Assert.True(sales.Create(OnlineBill(product, "HIST1"), TestData.Owner).Ok);

        using (var connection = test.Database.Open())
        {
            // An old book that already held the same id twice, marked as such (what migration 054
            // does). The money is not touched - only the note about the id.
            test.Database.Execute(connection, @"
INSERT INTO online_entries(date, tag, direction, amount_paisa, cause, duplicate_at_write)
VALUES(@at, 'easypaisa', 'in', 5000, 'manual', 1);", new { at = "2025-06-01 10:00:00" });
            test.Database.Execute(connection,
                "UPDATE online_entries SET txn_ref = 'HIST1' WHERE duplicate_at_write = 1;");
        }

        var report = new BookCheckService(test.Database, TestData.Permissions(test), test.Log, test.Settings)
            .Run(TestData.Owner);

        var rule = report.Value!.Rules.Single(rule => rule.Title == "A wallet receipt is used in one bill");

        // The past is reported as history in the sentence, never as a red finding for ever.
        Assert.Empty(rule.Findings);
        Assert.Contains("old line", rule.Why);
    }

    [Fact]
    public void AnUnmarkedRepeat_FromOutsideTheTill_IsNamed()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var sales = TestData.Sales(test);

        Assert.True(sales.Create(OnlineBill(product, "SEE1"), TestData.Owner).Ok);

        using (var connection = test.Database.Open())
        {
            // No mark: this is the shape of a hand edit, and it must be named.
            test.Database.Execute(connection, @"
INSERT INTO online_entries(date, tag, direction, amount_paisa, cause, txn_ref)
VALUES(@at, 'easypaisa', 'in', 5000, 'manual', 'SEE1');", new { at = "2026-12-06 11:00:00" });
        }

        var report = new BookCheckService(test.Database, TestData.Permissions(test), test.Log, test.Settings)
            .Run(TestData.Owner);

        var rule = report.Value!.Rules.Single(rule => rule.Title == "A wallet receipt is used in one bill");

        Assert.Single(rule.Findings);
        Assert.StartsWith("ONL-", rule.Findings[0].Code);
    }

    // ---------------------------- 3. BookCheck's new rule ----------------------------

    [Fact]
    public void TheBooksNameARefundThatClaimsTheSameRupeeTwice()
    {
        using var test = new TestDatabase();
        var (sales, returns, product) = Build(test);

        var bill = sales.Create(TestData.Cart(product, qty: 1), TestData.Owner);
        var refund = returns.Create(WithMethod(TestData.Return(bill.Value!, 1), "product"), TestData.Owner);
        Assert.True(refund.Ok, refund.Error);

        var before = new BookCheckService(test.Database, TestData.Permissions(test), test.Log, test.Settings)
            .Run(TestData.Owner);
        Assert.Equal(0, before.Value!.Problems);

        // A hand edit that makes the parts claim more than the refund: Rs 200 cash on a Rs 300 refund
        // whose online part was already Rs 200. The three parts are the same rupees.
        using (var connection = test.Database.Open())
        {
            test.Database.Execute(connection, @"
UPDATE sale_returns SET cash_refund_paisa = 20000, online_refund_paisa = 20000,
       refund_method = 'online' WHERE id = @id;", new { id = refund.Value.ReturnId });
        }

        var after = new BookCheckService(test.Database, TestData.Permissions(test), test.Log, test.Settings)
            .Run(TestData.Owner);

        var rule = after.Value!.Rules.Single(rule => rule.Title == "An online refund is paid once and says so");

        Assert.NotEmpty(rule.Findings);
        Assert.Contains(rule.Findings, finding => finding.Code.StartsWith("RET-", StringComparison.Ordinal));
    }

    [Fact]
    public void TheBooksStayQuietAboutARefundThatIsHonestButNotYetPaid()
    {
        using var test = new TestDatabase();
        var (sales, returns, product) = Build(test);

        var bill = sales.Create(TestData.Cart(product, qty: 1), TestData.Owner);
        var refund = returns.Create(
            WithMethod(TestData.Return(bill.Value!, 1), "online", OnlineLedgerService.Easypaisa),
            TestData.Owner);
        Assert.True(refund.Ok, refund.Error);

        var report = new BookCheckService(test.Database, TestData.Permissions(test), test.Log, test.Settings)
            .Run(TestData.Owner);

        var rule = report.Value!.Rules.Single(rule => rule.Title == "An online refund is paid once and says so");

        // An unpaid refund is not a fault - the owner's own rule - and the rule must have looked.
        Assert.Empty(rule.Findings);
        Assert.True(rule.Checked >= 1);
    }
}
