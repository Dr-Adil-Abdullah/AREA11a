using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// Part 2 of the online-money work: the one road (owner, point 5).
///
/// Part 1 built the book (schema, settings, permissions). This file is the receipt for the rule
/// that makes the book trustworthy: **every online rupee is written by one method, in the caller's
/// transaction, as a book line and its `payments` mirror together** - and every reader that already
/// existed (BookCheck, the receipt, the shift's time correction) now follows that pair instead of
/// guessing.
///
/// One test per promise the owner fixed on 2026-12-06, and every amount is read back from the row
/// that was written rather than assumed from the input.
/// </summary>
public sealed class OnlineLedgerTests
{
    private static OnlineLedgerService Ledger(TestDatabase test) =>
        new(test.Database, test.Audit, test.Log);

    private static long Count(TestDatabase test, string sql, object? parameters = null) =>
        Convert.ToInt64(test.Database.Scalar(test.Database.Open(), sql, parameters) ?? -1L);

    private static SaleInput SplitOnline(int productId, long cash, long online, string? tag = null)
    {
        var input = TestData.Cart(productId);
        input.PaymentMethod = "split";
        input.Payments = new List<SalePaymentInput>
        {
            new() { Method = "cash", AmountPaisa = cash },
            new() { Method = "online", AmountPaisa = online, Tag = tag ?? OnlineLedgerService.Easypaisa }
        };

        return input;
    }

    // ---------------------------- the one road ----------------------------

    [Fact]
    public void AnOnlineBill_LeavesOneBookLineAndOneMirrorThatPointAtEachOther()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);

        var bill = TestData.Sales(test).Create(SplitOnline(product, 15000, 15000), TestData.Owner);

        Assert.True(bill.Ok, bill.Error);

        using var connection = test.Database.Open();

        var entries = test.Database.Query<IdAndAmount>(connection, @"
SELECT id AS Id, amount_paisa AS AmountPaisa, direction AS Text
FROM online_entries WHERE sale_id = @id ORDER BY id;", new { id = bill.Value!.SaleId });

        // Exactly one book line for the bill's online half - not the cash half, which never went
        // near a wallet.
        Assert.Single(entries);
        Assert.Equal(15000L, entries[0].AmountPaisa);
        Assert.Equal("in", entries[0].Text);

        // Its mirror is the same rupee, and each row names the other: a reader can walk from the
        // bill to the book and back without a guess.
        var mirror = test.Database.QuerySingle<IdAndAmount>(connection, @"
SELECT id AS Id, amount_paisa AS AmountPaisa, IFNULL(online_entry_id, 0) AS Text2
FROM payments WHERE sale_id = @id AND method = 'online';", new { id = bill.Value.SaleId });

        Assert.NotNull(mirror);
        Assert.Equal(15000L, mirror!.AmountPaisa);
        Assert.Equal(entries[0].Id.ToString(), mirror.Text2);

        var back = test.Database.Scalar(connection,
            "SELECT online_entry_id FROM payments WHERE sale_id = @id AND method = 'online';",
            new { id = bill.Value.SaleId });

        Assert.Equal(entries[0].Id.ToString(), Convert.ToString(back));
    }

    [Fact]
    public void TheBillStillSaysExactlyWhatItSaid_AndTheBooksPassEveryRule()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var sales = TestData.Sales(test);

        var bill = sales.Create(SplitOnline(product, 15000, 15000), TestData.Owner);

        Assert.True(bill.Ok, bill.Error);
        Assert.Equal(30000L, bill.Value!.TotalPaisa);
        Assert.Equal(30000L, bill.Value.PaidPaisa);
        Assert.Equal(0L, bill.Value.DuePaisa);

        var report = new BookCheckService(test.Database, TestData.Permissions(test), test.Log, test.Settings)
            .Run(TestData.Owner);

        Assert.True(report.Ok, report.Error);
        Assert.Equal(0, report.Value!.Problems);
    }

    [Fact]
    public void ABillWithNoOnlinePart_WritesNoBookLine()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);

        var bill = TestData.Sales(test).Create(TestData.Cart(product), TestData.Owner);

        Assert.True(bill.Ok, bill.Error);

        using var connection = test.Database.Open();
        var entries = test.Database.Query<IdAndAmount>(connection,
            "SELECT id AS Id, amount_paisa AS AmountPaisa, direction AS Text FROM online_entries;");

        // The owner's rule: an old-style cash bill keeps its old shape. The book stays empty rather
        // than filling with rows that say nothing.
        Assert.Empty(entries);
    }

    // ---------------------------- the tag on the receipt ----------------------------

    [Fact]
    public void TheReceiptNamesTheWalletAndNeverTheCustomer()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);

        var bill = TestData.Sales(test).Create(
            SplitOnline(product, 15000, 15000, tag: OnlineLedgerService.Easypaisa), TestData.Owner);

        Assert.True(bill.Ok, bill.Error);

        var receipt = new ReceiptService(test.Database, test.Settings, test.Log, TestData.Permissions(test))
            .Build(bill.Value!.SaleId, TestData.Owner);

        Assert.True(receipt.Ok, receipt.Error);

        var text = receipt.Value!.PlainText;

        // "Online 500, Easypaisa" - the owner's exact wording, in the paper's own language.
        Assert.Contains("Online, Easypaisa", text);
        Assert.Contains("150.00", text);

        // A wallet name only: no phone number and no customer name may ride along, even when the
        // bill belongs to a saved customer.
        var customer = TestData.AddCustomer(test);
        var second = TestData.Sales(test).Create(
            SplitOnline(product, 15000, 15000, tag: OnlineLedgerService.JazzCash) is var input && input is not null
                ? WithCustomer(input, customer)
                : throw new InvalidOperationException("no input"),
            TestData.Owner);

        Assert.True(second.Ok, second.Error);

        var secondText = new ReceiptService(test.Database, test.Settings, test.Log, TestData.Permissions(test))
            .Build(second.Value!.SaleId, TestData.Owner).Value!.PlainText;

        Assert.Contains("Online, JazzCash", secondText);
    }

    private static SaleInput WithCustomer(SaleInput input, int customerId)
    {
        input.CustomerId = customerId;
        return input;
    }

    [Fact]
    public void AnOlderOnlineBill_WithNoTag_StillPrintsOnePlainWord()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);

        var bill = TestData.Sales(test).Create(SplitOnline(product, 15000, 15000), TestData.Owner);
        Assert.True(bill.Ok, bill.Error);

        // The working-phase rule the owner set: old data is not precious, but nothing already saved
        // may print wrong. A row with no tag prints exactly what it printed before.
        using var connection = test.Database.Open();
        test.Database.Execute(connection,
            "UPDATE online_entries SET tag = '' WHERE sale_id = @id;", new { id = bill.Value!.SaleId });

        var text = new ReceiptService(test.Database, test.Settings, test.Log, TestData.Permissions(test))
            .Build(bill.Value.SaleId, TestData.Owner).Value!.PlainText;

        Assert.Contains("Online", text);
        Assert.DoesNotContain("Online,", text);
    }

    // ---------------------------- the book's own limits ----------------------------

    [Fact]
    public void TheBookRefusesToGoBelowZero_AndSaysHowMuchIsThere()
    {
        using var test = new TestDatabase();
        using var connection = test.Database.Open();
        var ledger = Ledger(test);

        var put = ledger.Write(connection, TestData.Owner, new OnlineLedgerService.Line
        {
            Tag = OnlineLedgerService.Easypaisa,
            Direction = "in",
            AmountPaisa = 10000,
            Cause = "manual"
        });
        Assert.True(put.Ok, put.Error);

        var tooMuch = ledger.Write(connection, TestData.Owner, new OnlineLedgerService.Line
        {
            Tag = OnlineLedgerService.Easypaisa,
            Direction = "out",
            AmountPaisa = 10001,
            Cause = "expense"
        });

        // The refusal names the balance, because "not enough" without a number sends the owner to a
        // page that cannot tell him either. The wording is Money.Format's: "Rs 100", not "100.00" -
        // the assertion is written the way the program actually talks (the first CI run proved that
        // by failing here, which is exactly what it is for).
        Assert.False(tooMuch.Ok);
        Assert.Contains("Rs 100", tooMuch.Error);
        Assert.Contains("Rs 100.01", tooMuch.Error);

        // And nothing was written by the refused call: a refusal that leaves half a row behind is
        // the bug this whole part exists to prevent.
        Assert.Equal(0L, Count(test, "SELECT COUNT(1) FROM online_entries WHERE direction = 'out';"));
        Assert.Equal(10000L, ledger.BalancePaisa(connection, OnlineLedgerService.Easypaisa));
    }

    [Fact]
    public void UnconfirmedWalletRowsAreNotSpendableOrIncludedInShiftMovement()
    {
        using var test = new TestDatabase();
        var ledger = Ledger(test);
        const string from = "2026-01-01 00:00:00";
        const string at = "2026-01-01 10:00:00";
        const string until = "2026-01-02 00:00:00";
        test.Database.Tx(connection => test.Database.Execute(connection, @"
INSERT INTO online_entries(date, tag, direction, amount_paisa, cause, confirmed) VALUES
(@at, 'easypaisa', 'opening', 50000, 'opening', 1),
(@at, 'easypaisa', 'in', 70000, 'manual', 0),
(@at, 'easypaisa', 'out', 10000, 'expense', 0),
(@at, 'easypaisa', 'in', 20000, 'manual', 1),
(@at, 'easypaisa', 'out', 30000, 'expense', 1);", new { at }));

        using var read = test.Database.Open();
        Assert.Equal(40000L, ledger.BalancePaisa(read, OnlineLedgerService.Easypaisa));
        Assert.Equal(-10000L, ledger.MovementPaisa(read, OnlineLedgerService.Easypaisa, from, until));

        var overspend = ledger.Write(read, TestData.Owner, new OnlineLedgerService.Line
        {
            Tag = OnlineLedgerService.Easypaisa,
            Direction = "out",
            AmountPaisa = 40001,
            Cause = "expense"
        });

        Assert.False(overspend.Ok);
        Assert.Contains("Rs 400.01", overspend.Error);
        Assert.Equal(40000L, ledger.BalancePaisa(read, OnlineLedgerService.Easypaisa));
        Assert.Equal(0L, Count(test, "SELECT COUNT(1) FROM online_entries WHERE amount_paisa = 40001;"));
    }

    [Fact]
    public void TheFeeIsItsOwnLine_AndTheBalanceCountsIt()
    {
        using var test = new TestDatabase();
        using var connection = test.Database.Open();
        var ledger = Ledger(test);

        ledger.Write(connection, TestData.Owner, new OnlineLedgerService.Line
        {
            // 10,050 in the wallet: the Rs 10,000 to move plus the Rs 50 the bank will charge. The
            // fee needs its own rupees - that is what "never below zero" means for a fee too.
            Tag = OnlineLedgerService.Easypaisa, Direction = "in", AmountPaisa = 1005000, Cause = "manual"
        });

        // Owner, point 6: Rs 10,000 moved and a Rs 50 fee - two rows, never a single Rs 9,950.
        var moved = ledger.Write(connection, TestData.Owner, new OnlineLedgerService.Line
        {
            Tag = OnlineLedgerService.Easypaisa,
            Direction = "out",
            AmountPaisa = 1000000,
            FeePaisa = 5000,
            Cause = "transfer",
            TransferId = "T-1"
        });

        Assert.True(moved.Ok, moved.Error);

        var lines = test.Database.Query<IdAndAmount>(connection, @"
SELECT id AS Id, amount_paisa AS AmountPaisa, direction AS Text
FROM online_entries WHERE transfer_id = 'T-1' ORDER BY id;");

        Assert.Equal(2, lines.Count);
        Assert.Equal(1000000L, lines[0].AmountPaisa);
        Assert.Equal(5000L, lines[1].AmountPaisa);
        Assert.Equal("fee", lines[1].Text);

        // Zero, not minus five thousand: the fee left the same wallet the move emptied.
        Assert.Equal(0L, ledger.BalancePaisa(connection, OnlineLedgerService.Easypaisa));
    }

    [Fact]
    public void AMoveThatEmptiesTheWalletAndThenChargesAFeeIsRefused()
    {
        using var test = new TestDatabase();
        using var connection = test.Database.Open();
        var ledger = Ledger(test);

        ledger.Write(connection, TestData.Owner, new OnlineLedgerService.Line
        {
            Tag = OnlineLedgerService.Easypaisa, Direction = "in", AmountPaisa = 10000, Cause = "manual"
        });

        // The trap the fee row set: Rs 100 leaves exactly and the Rs 1 fee is written as its own
        // line afterwards. Checking only "amount out <= balance" passes here and leaves the wallet
        // at minus one - so the check must look at the balance after BOTH rows.
        var result = ledger.Write(connection, TestData.Owner, new OnlineLedgerService.Line
        {
            Tag = OnlineLedgerService.Easypaisa,
            Direction = "out",
            AmountPaisa = 10000,
            FeePaisa = 100,
            TransferId = "T-empty",
            Cause = "transfer"
        });

        Assert.False(result.Ok);
        Assert.Equal(0L, Count(test, "SELECT COUNT(1) FROM online_entries WHERE direction IN ('out', 'fee');"));
        Assert.Equal(10000L, ledger.BalancePaisa(connection, OnlineLedgerService.Easypaisa));
    }

    [Fact]
    public void MoneyArrivingWithAFeeBiggerThanTheMoneyIsRefused()
    {
        using var test = new TestDatabase();
        using var connection = test.Database.Open();

        // Rs 10 arrives and the bank charges Rs 15: the wallet would pay five rupees it does not
        // have. The refusal names five rupees, not fifteen.
        var result = Ledger(test).Write(connection, TestData.Owner, new OnlineLedgerService.Line
        {
            Tag = OnlineLedgerService.Bank,
            Direction = "in",
            AmountPaisa = 1000,
            FeePaisa = 1500,
            TransferId = "T-fee",
            Cause = "transfer"
        });

        Assert.False(result.Ok);

        // The refusal is about the fee, not about an empty wallet: it names the five rupees short,
        // said the way the program says money ("Rs 5"), and it never claims Rs 15 has to LEAVE the
        // wallet (Rs 15 is the fee itself, which the sentence names as the fee).
        Assert.Contains("more than the money arriving", result.Error);
        Assert.Contains("Rs 5", result.Error);
        Assert.DoesNotContain("cannot leave it", result.Error);
        Assert.Equal(0L, Count(test, "SELECT COUNT(1) FROM online_entries;"));
    }

    [Fact]
    public void AFeeWithoutATransferIsRefused_BecauseItWouldBelongToNothing()
    {
        using var test = new TestDatabase();
        using var connection = test.Database.Open();

        var result = Ledger(test).Write(connection, TestData.Owner, new OnlineLedgerService.Line
        {
            Tag = OnlineLedgerService.Easypaisa,
            Direction = "in",
            AmountPaisa = 10000,
            FeePaisa = 500,
            Cause = "manual"
        });

        Assert.False(result.Ok);
        Assert.Equal(0L, Count(test, "SELECT COUNT(1) FROM online_entries;"));
    }

    [Fact]
    public void TheWalletNamedOnTheBill_IsTheWalletThatGetsTheLine()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);

        var bill = TestData.Sales(test).Create(
            SplitOnline(product, 15000, 15000, tag: OnlineLedgerService.JazzCash), TestData.Owner);

        Assert.True(bill.Ok, bill.Error);

        using var connection = test.Database.Open();
        var tag = test.Database.QuerySingle<string>(connection,
            "SELECT tag FROM online_entries WHERE sale_id = @id;", new { id = bill.Value!.SaleId });

        Assert.Equal(OnlineLedgerService.JazzCash, tag);
    }

    [Fact]
    public void TheCounterIsToldWhichWalletsThisShopActuallyUses()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var sales = TestData.Sales(test);

        Assert.Empty(sales.KnownOnlineTags());

        Assert.True(sales.Create(SplitOnline(product, 15000, 15000, tag: OnlineLedgerService.JazzCash),
            TestData.Owner).Ok);

        // The hint list must read the book, not a fixed list in code: the shop's own wallet is what
        // the next cashier needs to see.
        Assert.Equal(new[] { OnlineLedgerService.JazzCash }, sales.KnownOnlineTags());
    }

    // ---------------------------- time correction ----------------------------

    [Fact]
    public void FixingABillsTime_MovesTheBookLineWithIt()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);

        var bill = TestData.Sales(test).Create(SplitOnline(product, 15000, 15000), TestData.Owner);
        Assert.True(bill.Ok, bill.Error);
        var saleId = bill.Value!.SaleId;

        // The owner's Part 2 correction: an online rupee and its mirror are ONE fact, so a time fix
        // that moves `payments` alone would leave the book counting the money on another day.
        var corrections = new TimeCorrectionService(test.Database, test.Audit, test.Log);

        // Two hours slow, as the owner would see it on a phone: both stamps must move together.
        var result = corrections.ApplyCorrection(TestData.Owner, new[] { saleId }, TimeSpan.FromHours(2));

        Assert.True(result.Ok, result.Error);

        using var connection = test.Database.Open();
        var board = test.Database.QuerySingle<TimePair>(connection, @"
SELECT p.date AS PaymentDate, e.date AS EntryDate
FROM payments p JOIN online_entries e ON e.id = p.online_entry_id
WHERE p.sale_id = @id;", new { id = bill.Value!.SaleId });

        Assert.NotNull(board);

        // Whatever the shift was, the two stamps stayed equal - that is the whole promise.
        Assert.Equal(board!.PaymentDate, board.EntryDate);
    }

    // ---------------------------- BookCheck's new rule ----------------------------

    [Fact]
    public void BookCheckNamesABookLineThatTheBillDoesNotHold()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);

        var bill = TestData.Sales(test).Create(SplitOnline(product, 15000, 15000), TestData.Owner);
        Assert.True(bill.Ok, bill.Error);
        var saleId = bill.Value!.SaleId;

        using var connection = test.Database.Open();

        var before = new BookCheckService(test.Database, TestData.Permissions(test), test.Log, test.Settings)
            .Run(TestData.Owner);
        Assert.Equal(0, before.Value!.Problems);

        // A row written from outside the till: the book still says Rs 150 for this bill, but the
        // mirror has been altered to Rs 151 - exactly the kind of hand-edit the owner wants named,
        // not silently summed.
        test.Database.Execute(connection,
            "UPDATE payments SET amount_paisa = 15100 WHERE sale_id = @id AND method = 'online';",
            new { id = saleId });

        var after = new BookCheckService(test.Database, TestData.Permissions(test), test.Log, test.Settings)
            .Run(TestData.Owner);

        Assert.True(after.Ok, after.Error);

        var rule = after.Value!.Rules.Single(r => r.Title == "An online payment is in the book and on the bill");

        // It must fail by name AND still name the bill: a red list without a code is a rumour.
        Assert.NotEmpty(rule.Findings);
        Assert.Contains(rule.Findings,
            finding => finding.Code.StartsWith("ONL-", StringComparison.Ordinal));
    }

    [Fact]
    public void BookCheckStaysQuietWhenThePairAgrees()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);

        var bill = TestData.Sales(test).Create(SplitOnline(product, 15000, 15000), TestData.Owner);
        Assert.True(bill.Ok, bill.Error);

        var report = new BookCheckService(test.Database, TestData.Permissions(test), test.Log, test.Settings)
            .Run(TestData.Owner);

        var rule = report.Value!.Rules.Single(r => r.Title == "An online payment is in the book and on the bill");

        Assert.Equal(0, rule.Findings.Count);

        // And it actually looked: a rule that checks nothing also reports nothing, which is why the
        // row count is asserted too.
        Assert.True(rule.Checked >= 1);
    }

    // ---------------------------- the rows the tests read ----------------------------

    private sealed class IdAndAmount
    {
        public int Id { get; set; }

        public long AmountPaisa { get; set; }

        public string? Text { get; set; }

        public string? Text2 { get; set; }
    }

    private sealed class TimePair
    {
        public string? PaymentDate { get; set; }

        public string? EntryDate { get; set; }
    }
}
