using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

public sealed class PurchaseCashReviewTests
{
    private static PurchaseInput Delivery(TestDatabase t, long paid, string method) => new()
    {
        // This test exercises the cash-review rules, not the supplier credit ceiling. Keep the
        // unrelated ceiling warning out of its warning-only assertions.
        SupplierId = TestData.AddSupplier(t, creditLimitPaisa: long.MaxValue), PaidPaisa = paid, PaidMethod = method,
        WalletTag = method == "online" ? OnlineLedgerService.Bank : null,
        Lines = new() { new PurchaseLineInput { ProductId = TestData.AddProduct(t), Unit = "unit", Quantity = 1, CostPaisa = 1000000, Expiry = "2099-12" } }
    };

    private static string Snapshot(TestDatabase t) => t.Database.Read(connection =>
        string.Join("\n", new[]
        {
            "SELECT COUNT(*) FROM purchases;",
            "SELECT COUNT(*) FROM purchase_items;",
            "SELECT COUNT(*) FROM payments;",
            "SELECT COALESCE(SUM(amount_paisa), 0) FROM payments;",
            "SELECT COUNT(*) FROM stock_movements;",
            "SELECT COALESCE(SUM(qty_base), 0) FROM stock_movements;",
            "SELECT COUNT(*) FROM document_drafts;",
            "SELECT COUNT(*) FROM audit_logs;",
            "SELECT COUNT(*) FROM batches;",
            "SELECT COALESCE(SUM(qty_base), 0) FROM batches;",
            "SELECT COUNT(*) FROM suppliers;",
            "SELECT COALESCE(SUM(balance_paisa), 0) FROM suppliers;",
            "SELECT COUNT(*) FROM shifts;"
        }.Select(sql => t.Database.Scalar(connection, sql)?.ToString() ?? string.Empty)));

    [Theory]
    [InlineData("cash", 700000, "short by Rs 3,000")]
    [InlineData("cash", 500000, "short by Rs 5,000")]
    [InlineData("cash", 0, "short by Rs 10,000")]
    [InlineData("card", 700000, "Card is no longer accepted")]
    [InlineData("online", 700000, "short by Rs 3,000")]
    public void ReviewRejectsInvalidDirectPaymentsWithoutPosting(string method, long paid, string expected)
    {
        using var t = new TestDatabase();
        var delivery = Delivery(t, paid, method);
        var shifts = TestData.Shifts(t);
        Assert.True(shifts.Open(TestData.Owner, 500000, "start").Ok);
        var review = TestData.Purchases(t).CheckCashBeforePosting(TestData.Owner, delivery, shifts);
        Assert.False(review.Ok);
        Assert.Contains(expected, review.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(review.Warnings);
        if (method != "card")
        {
            Assert.Contains("Split", review.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Credit", review.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
            Assert.EndsWith(". For part credit use Split. For full credit use Credit. Nothing was saved.", review.Error);
        }
        using var db = t.Database.Open();
        Assert.Equal(0L, Convert.ToInt64(t.Database.Scalar(db, "SELECT COUNT(*) FROM purchases;")));
        Assert.Equal(0L, Convert.ToInt64(t.Database.Scalar(db, "SELECT COUNT(*) FROM purchase_items;")));
        Assert.Equal(0L, Convert.ToInt64(t.Database.Scalar(db, "SELECT COUNT(*) FROM payments;")));
        Assert.Equal(0L, Convert.ToInt64(t.Database.Scalar(db, "SELECT COUNT(*) FROM stock_movements;")));
        Assert.Equal(0L, Convert.ToInt64(t.Database.Scalar(db, "SELECT COUNT(*) FROM document_drafts;")));
        Assert.Single(delivery.Lines);
        Assert.Equal("2099-12", delivery.Lines[0].Expiry);
        Assert.Equal(500000L, shifts.Page(TestData.Owner).Value!.Current!.ExpectedPaisa);
    }

    [Theory]
    [InlineData(400000, 594000, "short by Rs 60")]
    [InlineData(1400000, 0, "over by Rs 4,000")]
    public void SplitMismatchNamesShortOrOverWithoutPosting(long paid, long credit, string expected)
    {
        using var t = new TestDatabase();
        var delivery = Delivery(t, paid, "split");
        delivery.PaymentParts = new List<PaymentPart>
        {
            new() { Route = "cash", AmountPaisa = paid }
        };
        if (credit > 0) delivery.PaymentParts.Add(new PaymentPart { Route = "credit", AmountPaisa = credit });
        var shifts = TestData.Shifts(t);
        Assert.True(shifts.Open(TestData.Owner, 500000, "start").Ok);

        var review = TestData.Purchases(t).CheckCashBeforePosting(TestData.Owner, delivery, shifts);

        Assert.False(review.Ok);
        Assert.Contains(expected, review.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0L, t.Database.Read(connection => Convert.ToInt64(t.Database.Scalar(connection,
            "SELECT COUNT(*) FROM purchases;"))));
        Assert.Equal(0L, t.Database.Read(connection => Convert.ToInt64(t.Database.Scalar(connection,
            "SELECT COUNT(*) FROM payments;"))));
    }

    [Fact]
    public void ReadOnlyReviewDoesNotSaveADraftPostOrChangeTheInput()
    {
        using var t = new TestDatabase();
        var delivery = Delivery(t, 700000, "split");
        delivery.PaymentParts = new List<PaymentPart>
        {
            new() { Route = "cash", AmountPaisa = 700000 },
            new() { Route = "credit", AmountPaisa = 300000 }
        };
        var shifts = TestData.Shifts(t);
        Assert.True(shifts.Open(TestData.Owner, 700000, "start").Ok);
        var before = Snapshot(t);
        var inputBefore = System.Text.Json.JsonSerializer.Serialize(delivery);

        var review = TestData.Purchases(t).CheckCashBeforePosting(TestData.Owner, delivery, shifts);

        Assert.True(review.Ok, review.Error);
        Assert.Empty(review.Warnings);
        Assert.Equal(before, Snapshot(t));
        Assert.Equal(inputBefore, System.Text.Json.JsonSerializer.Serialize(delivery));
        Assert.Equal(0L, t.Database.Read(connection => Convert.ToInt64(t.Database.Scalar(connection,
            "SELECT COUNT(*) FROM purchases;"))));
        Assert.Equal(0L, t.Database.Read(connection => Convert.ToInt64(t.Database.Scalar(connection,
            "SELECT COUNT(*) FROM purchase_items;"))));
        Assert.Equal(0L, t.Database.Read(connection => Convert.ToInt64(t.Database.Scalar(connection,
            "SELECT COUNT(*) FROM payments;"))));
        Assert.Equal(0L, t.Database.Read(connection => Convert.ToInt64(t.Database.Scalar(connection,
            "SELECT COUNT(*) FROM stock_movements;"))));
        Assert.Equal(0L, t.Database.Read(connection => Convert.ToInt64(t.Database.Scalar(connection,
            "SELECT COUNT(*) FROM document_drafts;"))));
        Assert.Equal(700000L, shifts.Page(TestData.Owner).Value!.Current!.ExpectedPaisa);
    }

    [Fact]
    public void ReviewKeepsOverpaymentAndNamesTheAdvance()
    {
        using var t = new TestDatabase();
        var delivery = Delivery(t, 900000, "cash");
        delivery.Lines[0].CostPaisa = 400000;
        delivery.Lines.Add(new PurchaseLineInput { ProductId = delivery.Lines[0].ProductId, Unit = "unit",
            Quantity = 1, CostPaisa = 800000, Expiry = "2099-12", IsSample = true });
        var shifts = TestData.Shifts(t);
        Assert.True(shifts.Open(TestData.Owner, 900000, "start").Ok);
        var check = TestData.Purchases(t).CheckCashBeforePosting(TestData.Owner, delivery, shifts);
        Assert.True(check.Ok, check.Error);
        Assert.Contains(check.Warnings, warning => warning.Contains("advance", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(check.Warnings, warning => warning.Contains("drawer has", StringComparison.OrdinalIgnoreCase));
        // “Nothing was clamped” is a truthful warning, not evidence of clamping.
        Assert.DoesNotContain(check.Warnings, warning => warning.Contains("clamped to", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ReviewRejectsInsufficientCashWithBalanceAndRequiredAmount()
    {
        using var t = new TestDatabase();
        var delivery = Delivery(t, 900000, "split");
        delivery.PaymentParts = new List<PaymentPart>
        {
            new() { Route = "cash", AmountPaisa = 900000 },
            new() { Route = "credit", AmountPaisa = 100000 }
        };
        var shifts = TestData.Shifts(t);
        Assert.True(shifts.Open(TestData.Owner, 500000, "start").Ok);

        var check = TestData.Purchases(t).CheckCashBeforePosting(TestData.Owner, delivery, shifts);

        Assert.False(check.Ok);
        Assert.Contains("Cash wallet", check.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(Money.Format(500000), check.Error ?? string.Empty);
        Assert.Contains(Money.Format(900000), check.Error ?? string.Empty);
        Assert.Contains(Money.Format(400000), check.Error ?? string.Empty);
        Assert.Empty(check.Warnings);
        Assert.Equal(500000L, shifts.Page(TestData.Owner).Value!.Current!.ExpectedPaisa);
        Assert.Equal(0L, t.Database.Read(connection => Convert.ToInt64(t.Database.Scalar(connection,
            "SELECT COUNT(*) FROM purchases;"))));
    }

    [Fact]
    public void CreateRejectsInsufficientCashBeforeSupplierCreditAndWritesNothing()
    {
        using var t = new TestDatabase();
        var delivery = Delivery(t, 900000, "split");
        delivery.PaymentParts = new List<PaymentPart>
        {
            new() { Route = "cash", AmountPaisa = 900000 },
            new() { Route = "credit", AmountPaisa = 100000 }
        };
        t.Database.Tx(connection => t.Database.Execute(connection,
            "UPDATE suppliers SET credit_limit_paisa=0 WHERE id=@id;", new { id = delivery.SupplierId }));
        var shifts = TestData.Shifts(t);
        Assert.True(shifts.Open(TestData.Owner, 500000, "start").Ok);
        var before = Snapshot(t);

        var saved = TestData.Purchases(t).Create(delivery, TestData.Owner);

        Assert.False(saved.Ok);
        Assert.Contains("Cash wallet", saved.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("credit limit", saved.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(before, Snapshot(t));
        Assert.Equal(0L, t.Database.Read(connection => Convert.ToInt64(t.Database.Scalar(connection,
            "SELECT COUNT(*) FROM operation_identity;"))));
        Assert.Equal(500000L, shifts.Page(TestData.Owner).Value!.Current!.ExpectedPaisa);
    }

    [Theory]
    [InlineData(400000)]
    [InlineData(0)]
    [InlineData(1000000)]
    public void OnlyImmediatePaymentIsListedAndStockPurchaseIsNotAnOperatingExpense(long paid)
    {
        using var t = new TestDatabase();
        var delivery = Delivery(t, paid, paid == 1000000 ? "cash" : "split");
        if (paid < 1000000)
        {
            delivery.PaymentParts = new List<PaymentPart>();
            if (paid > 0) delivery.PaymentParts.Add(new PaymentPart { Route = "cash", AmountPaisa = paid });
            delivery.PaymentParts.Add(new PaymentPart { Route = "credit", AmountPaisa = 1000000 - paid });
        }
        var shifts = TestData.Shifts(t);
        Assert.True(shifts.Open(TestData.Owner, 1200000, "start").Ok);
        var posted = TestData.Purchases(t).Create(delivery, TestData.Owner);
        Assert.True(posted.Ok, posted.Error);
        var expenses = TestData.CashOut(t);
        var ledger = new SupplierLedgerService(t.Database, t.Audit, new NumberingService(t.Settings), t.Settings, TestData.Permissions(t), t.Log);
        var due = 1000000L - paid;
        using var db = t.Database.Open();
        long Payable() => Convert.ToInt64(t.Database.Scalar(db, "SELECT balance_paisa FROM suppliers WHERE id=@id;", new { id = delivery.SupplierId }));
        Assert.Equal(due, Payable());
        Assert.Equal(1200000L - paid, shifts.Page(TestData.Owner).Value!.Current!.ExpectedPaisa);
        if (due > 0) Assert.True(ledger.Pay(TestData.Owner, delivery.SupplierId, due, "cash", "balance").Ok);
        Assert.Equal(0L, Payable());
        Assert.Equal(200000L, shifts.Page(TestData.Owner).Value!.Current!.ExpectedPaisa);
        var rows = expenses.List(TestData.Owner);
        if (paid == 0) Assert.Empty(rows);
        else
        {
            var row = Assert.Single(rows);
            Assert.Equal("purchase_paid", row.Kind);
            Assert.Equal(posted.Value!.PurchaseId, row.Id);
            Assert.Equal(paid, row.AmountPaisa);
        }
        Assert.Equal(0L, expenses.Today(TestData.Owner).ExpensePaisa);
        Assert.Equal(0L, TestData.Reports(t).PeriodTotals(ReportRange.Today, TestData.Owner).Value!.NetPaisa);
    }
}
