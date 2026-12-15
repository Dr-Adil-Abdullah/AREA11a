using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// No-bill (rush) returns, `PR-nnnn` (9.2.2, 15.5, U-33). The tests pin the four promises the
/// owner made for this feature:
///   • the goods go on the shelf **once**, and only once, even after the bill is attached (31.6);
///   • the entry keeps a permanent number and stays pending until the bill is attached;
///   • cancelling needs a reason and takes the same stock back out;
///   • only the owner or a manager can attach or cancel.
/// </summary>
public sealed class ProvisionalTests
{
    private static double StockOf(TestDatabase test, int productId)
    {
        using var connection = test.Database.Open();
        return test.Database.QuerySingle<double>(connection,
            "SELECT IFNULL(SUM(qty_base), 0) FROM batches WHERE product_id = @id AND active = 1;",
            new { id = productId });
    }

    [Fact]
    public void ARushReturn_GetsAPermanentNumber_AndTheGoodsGoOnTheShelf()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test, batchQty: 10);

        var result = TestData.Provisionals(test).Create(TestData.RushReturn(product), TestData.Owner);

        Assert.True(result.Ok, result.Error);
        Assert.Equal("PR-0001", result.Value!.Code);
        Assert.Equal(60000, result.Value.RefundPaisa);

        // 1 box = 2 strips x 10 tablets = 20 tablets, added to the shelf.
        Assert.Equal(30d, StockOf(test, product));
    }

    [Fact]
    public void TheSecondRushReturn_GetsTheNextNumber()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);

        var first = TestData.Provisionals(test).Create(TestData.RushReturn(product, qty: 1), TestData.Owner);
        var second = TestData.Provisionals(test).Create(TestData.RushReturn(product, qty: 1), TestData.Owner);

        Assert.Equal("PR-0001", first.Value!.Code);
        Assert.Equal("PR-0002", second.Value!.Code);
    }

    [Fact]
    public void TheEntry_StaysPending_WithNoBill()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);

        TestData.Provisionals(test).Create(TestData.RushReturn(product), TestData.Owner);

        var pending = TestData.Provisionals(test).Pending(TestData.Owner);

        Assert.Single(pending);
        Assert.True(pending[0].IsPending);
        Assert.Equal("bill MISSING", pending[0].StatusLabel);
        Assert.Contains("Ali Raza", pending[0].CustomerLabel);
    }

    [Fact]
    public void AnEmptyReturn_IsRefused()
    {
        using var test = new TestDatabase();

        var empty = new ProvisionalInput { RefundPaisa = 5000 };

        var result = TestData.Provisionals(test).Create(empty, TestData.Owner);

        Assert.False(result.Ok);
        Assert.Contains("at least one medicine", result.Error ?? string.Empty);
    }

    [Fact]
    public void ANegativeRefund_IsRefused()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);

        var result = TestData.Provisionals(test).Create(TestData.RushReturn(product, refundPaisa: -100), TestData.Owner);

        Assert.False(result.Ok);
        Assert.Contains("minus", result.Error ?? string.Empty);
    }

    [Fact]
    public void ConfiguredNoBillCapsAreEnforcedPerReturnAndPerCashierDay()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        Assert.True(test.Settings.Set("returns.prMaxPerReturnRupees", 2, TestData.Owner).Ok);
        Assert.True(test.Settings.Set("returns.prDailyPerCashierRupees", 3, TestData.Owner).Ok);
        var service = TestData.Provisionals(test);

        var overOneReturn = service.Create(
            TestData.RushReturn(product, unit: "base", refundPaisa: 201), TestData.Owner);
        Assert.False(overOneReturn.Ok);
        Assert.Contains("limited to", overOneReturn.Error ?? string.Empty);

        Assert.True(TestData.Shifts(test).Open(TestData.Owner, 0, "no-bill cap test").Ok);
        var atPerReturnLimit = service.Create(
            TestData.RushReturn(product, unit: "base", refundPaisa: 200), TestData.Owner);
        Assert.True(atPerReturnLimit.Ok, atPerReturnLimit.Error);

        var overDaily = service.Create(
            TestData.RushReturn(product, unit: "base", refundPaisa: 101), TestData.Owner);
        Assert.False(overDaily.Ok);
        Assert.Contains("daily no-bill refund limit", overDaily.Error ?? string.Empty);

        using var connection = test.Database.Open();
        Assert.Equal(1, test.Database.QuerySingle<int>(connection,
            "SELECT COUNT(1) FROM provisional_returns;"));
        Assert.Equal(-200L, test.Database.QuerySingle<long>(connection,
            "SELECT SUM(amount_paisa) FROM payments WHERE provisional_return_id IS NOT NULL;"));
    }

    [Fact]
    public void AttachingTheBill_DoesNotAddTheStockTwice()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test, batchQty: 10);

        var sale = TestData.Sales(test).Create(TestData.Cart(product, qty: 2), TestData.Owner);
        Assert.True(sale.Ok, sale.Error);

        var rush = TestData.Provisionals(test).Create(
            TestData.RushReturn(product, qty: 2, unit: "base", refundPaisa: 60000), TestData.Owner);
        var afterRush = StockOf(test, product);
        Assert.Equal(10d, afterRush);   // 10 - 2 sold + the same 2 returned

        var linked = TestData.Provisionals(test).Link(rush.Value!.Id, sale.Value!.Code, TestData.Owner);

        Assert.True(linked.Ok, linked.Error);
        Assert.Equal(afterRush, StockOf(test, product));   // 31.6: no double addition

        var row = TestData.Provisionals(test).Get(rush.Value.Code, TestData.Owner)!;
        Assert.True(row.IsLinked);
        Assert.Equal(sale.Value.Code, row.LinkedCode);
    }

    [Fact]
    public void AnUnknownBill_IsRefused()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);

        var rush = TestData.Provisionals(test).Create(TestData.RushReturn(product), TestData.Owner);

        var linked = TestData.Provisionals(test).Link(rush.Value!.Id, "INV-9999", TestData.Owner);

        Assert.False(linked.Ok);
        Assert.Contains("No bill found", linked.Error ?? string.Empty);
    }

    [Fact]
    public void Cancelling_NeedsAReason_AndTakesTheStockBackOut()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test, batchQty: 10);

        var rush = TestData.Provisionals(test).Create(TestData.RushReturn(product, qty: 1), TestData.Owner);

        Assert.False(TestData.Provisionals(test).Cancel(rush.Value!.Id, string.Empty, TestData.Owner).Ok);
        Assert.False(TestData.Provisionals(test).Cancel(rush.Value.Id, "no", TestData.Owner).Ok);
        Assert.Equal(30d, StockOf(test, product));

        var cancelled = TestData.Provisionals(test).Cancel(rush.Value.Id, "typed twice by mistake", TestData.Owner);

        Assert.True(cancelled.Ok, cancelled.Error);
        Assert.Equal(10d, StockOf(test, product));

        var row = TestData.Provisionals(test).Get(rush.Value.Code, TestData.Owner)!;
        Assert.True(row.IsCancelled);
        Assert.Contains("typed twice", row.CancelReason ?? string.Empty);
    }

    [Fact]
    public void ACancelledEntry_CannotBeCancelledAgain()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);

        var rush = TestData.Provisionals(test).Create(TestData.RushReturn(product), TestData.Owner);
        Assert.True(TestData.Provisionals(test).Cancel(rush.Value!.Id, "mistake", TestData.Owner).Ok);

        var again = TestData.Provisionals(test).Cancel(rush.Value.Id, "mistake again", TestData.Owner);

        Assert.False(again.Ok);
        Assert.Contains("already cancelled", again.Error ?? string.Empty);
    }

    [Fact]
    public void OnlyTheOwnerOrAManager_CanAttachOrCancel()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var sale = TestData.Sales(test).Create(TestData.Cart(product), TestData.Owner);
        var rush = TestData.Provisionals(test).Create(
            TestData.RushReturn(product, qty: 1, unit: "base", refundPaisa: 30000), TestData.Owner);

        var cashier = TestData.Cashier(test);

        Assert.False(TestData.Provisionals(test).Link(rush.Value!.Id, sale.Value!.Code, cashier).Ok);
        Assert.False(TestData.Provisionals(test).Cancel(rush.Value.Id, "wrong entry", cashier).Ok);

        var manager = TestData.AddUser(test, "manager");
        Assert.True(TestData.Provisionals(test).Link(rush.Value.Id, sale.Value.Code, manager).Ok);
    }

    [Fact]
    public void ARushReturn_RaisesAnAlert_ThatTurnsAmberWhenTheBillArrives()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var sale = TestData.Sales(test).Create(TestData.Cart(product), TestData.Owner);
        var rush = TestData.Provisionals(test).Create(
            TestData.RushReturn(product, qty: 1, unit: "base", refundPaisa: 30000), TestData.Owner);

        var alerts = TestData.Alerts(test);

        var report = alerts.Report();
        Assert.Equal(1, report.ProvisionalCount);
        Assert.Contains("missing the bill", report.SummaryText);

        Assert.True(TestData.Provisionals(test).Link(rush.Value!.Id, sale.Value!.Code, TestData.Owner).Ok);

        var afterLink = alerts.Report();
        Assert.Equal(0, afterLink.ProvisionalCount);
        Assert.Equal(1, afterLink.LinkedCount);
        Assert.Contains("confirmation pending", afterLink.SummaryText);

        // Even after the bill is attached the alert stays until the owner writes a reason (15.5.4).
        Assert.True(afterLink.HasLive);
        var linkedAlert = afterLink.Live.First(alert => alert.Type == "provisional_linked");
        Assert.Contains(sale.Value.Code, linkedAlert.Detail);       // the INV, not the PR number
        Assert.True(alerts.Dismiss(TestData.Owner, linkedAlert.Key, "checked against the bill").Ok);
        Assert.False(alerts.Report().HasLive);
    }

    [Fact]
    public void TheSlip_SaysTheBillIsMissing_AndPrintsTheNumber()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var rush = TestData.Provisionals(test).Create(TestData.RushReturn(product), TestData.Owner);

        var receipt = TestData.ProvisionalReceipts(test).Build(rush.Value!.Code, TestData.Owner);

        Assert.True(receipt.Ok, receipt.Error);
        var text = receipt.Value!.PlainText;

        Assert.Contains("PR-0001", text);
        Assert.Contains("NO-BILL RETURN", text);
        Assert.Contains("Paper bill missing", text);
        Assert.Contains("Panadol", text);
        Assert.Contains("600.00", text);
    }

    [Fact]
    public void SmartLookup_FindsABill_ByMedicinePhoneOrDate()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var customer = TestData.AddCreditCustomer(test);
        var sale = TestData.Sales(test).Create(TestData.Cart(product, qty: 3, method: "credit", customerId: customer), TestData.Owner);
        Assert.True(sale.Ok, sale.Error);

        var service = TestData.Provisionals(test);

        Assert.Equal(sale.Value!.Code, service.SearchBills("Panadol", user: TestData.Owner).Value![0].Code);
        Assert.Equal(sale.Value.Code, service.SearchBills("0300-1234567", user: TestData.Owner).Value![0].Code);
        Assert.Equal(sale.Value.Code, service.SearchBills("Ali Raza", user: TestData.Owner).Value![0].Code);
        Assert.Equal(sale.Value.Code, service.SearchBills(sale.Value.Code, user: TestData.Owner).Value![0].Code);

        Assert.False(service.SearchBills("P", user: TestData.Owner).Ok);      // one letter is not a search
        Assert.Empty(service.SearchBills("Nothing-matches-this", user: TestData.Owner).Value!);
    }

    [Fact]
    public void MultiLineRefund_IsAllocatedExactly_AndCostIsSnapshotted()
    {
        using var test = new TestDatabase();
        var first = TestData.AddProduct(test, costPaisa: 500, retailPaisa: 800, name: "First");
        var second = TestData.AddProduct(test, costPaisa: 700, retailPaisa: 1600, name: "Second");
        var input = new ProvisionalInput
        {
            RefundPaisa = 10001,
            Lines = new List<ProvisionalLineInput>
            {
                new() { ProductId = first, QtyEntered = 1, Unit = "base" },
                new() { ProductId = second, QtyEntered = 2, Unit = "base" }
            }
        };

        var saved = TestData.Provisionals(test).Create(input, TestData.Owner);

        Assert.True(saved.Ok, saved.Error);
        using var connection = test.Database.Open();
        var lines = test.Database.Query<ProvisionalMoneyRow>(connection, @"
SELECT product_id AS productId, refund_paisa AS refundPaisa, cost_paisa_at_return AS costPaisa
FROM provisional_items WHERE provisional_id = @id ORDER BY id;", new { id = saved.Value!.Id });

        Assert.Equal(2, lines.Count);
        Assert.Equal(5001L, lines[0].RefundPaisa);   // equal shares; first line gets the extra paisa
        Assert.Equal(5000L, lines[1].RefundPaisa);   // no invented line-price weighting
        Assert.Equal(10001L, lines.Sum(line => line.RefundPaisa));
        Assert.Equal(500L, lines[0].CostPaisa);
        Assert.Equal(700L, lines[1].CostPaisa);
        Assert.All(lines, line => Assert.True(line.RefundPaisa >= 0));

        var cash = Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT SUM(amount_paisa) FROM payments WHERE provisional_return_id = @id;",
            new { id = saved.Value.Id }) ?? 0L);
        Assert.Equal(-10001L, cash);
    }

    [Fact]
    public void LinkedProvisionalPayment_CannotBeUsedAsKhataMoney()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var customer = TestData.AddCustomer(test, name: "Not a refund customer");
        var saved = TestData.Provisionals(test).Create(TestData.RushReturn(product), TestData.Owner);
        Assert.True(saved.Ok, saved.Error);

        using var connection = test.Database.Open();
        var paymentId = test.Database.QuerySingle<int>(connection,
            "SELECT id FROM payments WHERE provisional_return_id = @id;", new { id = saved.Value!.Id });

        // Simulate an old/imported row with both foreign keys. Ownership is exclusive: the PR
        // marker wins, so neither khata receipt path may reinterpret this cash-out as a collection.
        test.Database.Execute(connection,
            "UPDATE payments SET customer_id = @customer WHERE id = @paymentId;",
            new { customer, paymentId });

        var receipt = TestData.Ledger(test).PaymentReceipt(TestData.Owner, paymentId);
        var slip = TestData.Recovery(test).Slip(paymentId, TestData.Owner);

        Assert.False(receipt.Ok);
        Assert.False(slip.Ok);
    }

    [Fact]
    public void CashRefund_StaysOutAfterCancellation_AndEarlierShiftIsUnchanged()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var shifts = TestData.Shifts(test);
        var firstShift = shifts.Open(TestData.Owner, 100000, "first");
        Assert.True(firstShift.Ok, firstShift.Error);

        var rush = TestData.Provisionals(test).Create(TestData.RushReturn(product), TestData.Owner);
        Assert.True(rush.Ok, rush.Error);

        var beforeClose = shifts.Page(TestData.Owner).Value!.Current!;
        Assert.Equal(60000L, beforeClose.CashRefundsPaisa);
        Assert.Equal(40000L, beforeClose.ExpectedPaisa);
        Assert.True(shifts.Close(TestData.Owner, 40000, "counted").Ok);

        var secondShift = shifts.Open(TestData.Owner, 0, "second");
        Assert.True(secondShift.Ok, secondShift.Error);

        // Give the second shift its own later second. Otherwise a fast run puts the refund on both
        // inclusive normal-shift boundaries and tests timestamp overlap instead of cancellation.
        test.Database.Tx(connection =>
        {
            test.Database.Execute(connection, @"
UPDATE shifts SET opened_at = datetime('now','localtime','-20 seconds'),
                  closed_at = datetime('now','localtime','-10 seconds') WHERE id = @id;",
                new { id = firstShift.Value!.Id });
            test.Database.Execute(connection,
                "UPDATE shifts SET opened_at = datetime('now','localtime','-5 seconds') WHERE id = @id;",
                new { id = secondShift.Value!.Id });
            test.Database.Execute(connection,
                "UPDATE payments SET date = datetime('now','localtime','-10 seconds') WHERE provisional_return_id = @id;",
                new { id = rush.Value!.Id });
        });

        var cancelled = TestData.Provisionals(test).Cancel(rush.Value!.Id, "typed twice by mistake", TestData.Owner);
        Assert.True(cancelled.Ok, cancelled.Error);

        var current = shifts.Page(TestData.Owner).Value!.Current!;
        Assert.Equal(0L, current.CashRefundsPaisa);
        Assert.Equal(0L, current.ExpectedPaisa);  // no customer cash came back: cancelling is not cash-in

        var firstRow = shifts.Page(TestData.Owner).Value!.History.Single(row => row.Id == firstShift.Value!.Id);
        Assert.Equal(40000L, firstRow.ExpectedPaisa);  // the later cancellation did not rewrite history

        using var connection = test.Database.Open();
        var payments = test.Database.Query<long>(connection,
            "SELECT amount_paisa FROM payments WHERE provisional_return_id = @id ORDER BY id;",
            new { id = rush.Value.Id });
        Assert.Equal(-60000L, Assert.Single(payments));
    }

    [Fact]
    public void CreatingAndLinking_AreWrittenToTheBlackBox()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var sale = TestData.Sales(test).Create(TestData.Cart(product), TestData.Owner);
        var rush = TestData.Provisionals(test).Create(
            TestData.RushReturn(product, qty: 1, unit: "base", refundPaisa: 30000), TestData.Owner);

        Assert.True(TestData.Provisionals(test).Link(rush.Value!.Id, sale.Value!.Code, TestData.Owner).Ok);

        using var connection = test.Database.Open();
        var actions = test.Database.Query<string>(connection,
            "SELECT action FROM audit_logs WHERE action LIKE 'provisional_%' ORDER BY id;");

        Assert.Equal(new[] { "provisional_create", "provisional_link" }, actions);
    }

    private sealed class ProvisionalMoneyRow
    {
        public int ProductId { get; set; }

        public long RefundPaisa { get; set; }

        public long CostPaisa { get; set; }
    }
}
