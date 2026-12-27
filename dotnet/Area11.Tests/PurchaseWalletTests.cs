using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

public sealed class PurchaseWalletTests
{
    private static PurchaseInput Delivery(TestDatabase t, long paid = 25000) => new()
    {
        SupplierId = TestData.AddSupplier(t), PaidPaisa = paid, PaidMethod = "online", WalletTag = "bank",
        Lines = new() { new() { ProductId = TestData.AddProduct(t, batchQty: 0), Unit = "unit", Quantity = 4,
            CostPaisa = 10000, RetailPaisa = 15000, BatchNo = "TEST-W", Expiry = "2099-12" } }
    };
    private static PurchaseInput SplitDelivery(TestDatabase t, long paid = 25000)
    {
        var input = Delivery(t, paid);
        if (paid < 40000) TestData.ExplicitSplit(input, 40000);
        return input;
    }
    private static long Number(TestDatabase t, string sql) => t.Database.Read(c => Convert.ToInt64(t.Database.Scalar(c, sql)));
    private static long Balance(TestDatabase t, string tag) => t.Database.Read(c =>
        new OnlineLedgerService(t.Database, t.Audit, t.Log).BalancePaisa(c, tag));

    [Fact]
    public void ReopenedDraftPaysSelectedWalletOnceAndNeverSpendsDrawerCash()
    {
        using var t = new TestDatabase(); var input = SplitDelivery(t); TestData.FundWallet(t, 100000);
        var shifts = TestData.Shifts(t); Assert.True(shifts.Open(TestData.Owner, 40000, "test").Ok);
        var id = TestData.Drafts(t).SavePurchaseDraft(TestData.Owner, input).Value!.Id;
        var drafts = TestData.Drafts(t);
        Assert.Equal("bank", drafts.OpenPurchase(TestData.Owner, id).Value!.PaymentParts
            .Single(part => part.Route == "online").WalletId);
        var posted = drafts.PostPurchase(TestData.Owner, id); Assert.True(posted.Ok, posted.Error);
        Assert.False(drafts.PostPurchase(TestData.Owner, id).Ok);
        Assert.Equal(75000L, Balance(t, "bank"));
        var shift = shifts.Page(TestData.Owner).Value!.Current!;
        Assert.Equal(40000L, shift.ExpectedPaisa);
        var purchase = posted.Value!.PurchaseId;
        Assert.Equal(1L, Number(t, $"SELECT COUNT(*) FROM online_entries WHERE cause='purchase' AND direction='out' AND amount_paisa=25000 AND purchase_id={purchase} AND supplier_id={input.SupplierId} AND shift_id={shift.Id}"));
        Assert.Equal(1L, Number(t, $"SELECT COUNT(*) FROM payments WHERE purchase_id={purchase} AND method='online' AND amount_paisa=25000"));
        Assert.Equal(15000L, Number(t, "SELECT balance_paisa FROM suppliers"));
        Assert.Equal(4L, Number(t, "SELECT SUM(qty_base) FROM batches"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("other")]
    public void NoWalletOrInsufficientSelectedWalletLeavesWholeDeliveryUnposted(string? wallet)
    {
        using var t = new TestDatabase(); var input = SplitDelivery(t); TestData.FundWallet(t, 100000);
        input.PaymentParts.Single(part => part.Route == "online").WalletId = wallet;
        var drafts = TestData.Drafts(t);
        var id = drafts.SavePurchaseDraft(TestData.Owner, input).Value!.Id;
        var failed = drafts.PostPurchase(TestData.Owner, id);
        Assert.False(failed.Ok); Assert.True(failed.NoCommitConfirmed);
        if (wallet is null)
        {
            Assert.Contains("explicitly selected wallet", failed.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        }
        else
        {
            Assert.Contains("other", failed.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Rs 0", failed.Error ?? string.Empty);
            Assert.Contains("Rs 250", failed.Error ?? string.Empty);
            Assert.Contains("available", failed.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("required", failed.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        }
        foreach (var table in new[] { "purchases", "payments", "stock_movements", "operation_identity" })
            Assert.Equal(0L, Number(t, "SELECT COUNT(*) FROM " + table));
        Assert.Equal(0L, Number(t, "SELECT balance_paisa FROM suppliers"));
        Assert.Equal(0L, Number(t, "SELECT COUNT(*) FROM online_entries WHERE direction='out'"));
        Assert.Equal(100000L, Balance(t, "bank"));
        var reopened = drafts.OpenPurchase(TestData.Owner, id); Assert.True(reopened.Ok, reopened.Error);
        reopened.Value!.PaymentParts.Single(part => part.Route == "online").WalletId = "bank";
        var corrected = drafts.PostPurchase(TestData.Owner, id, reopened.Value, reopened.EditVersion);
        Assert.True(corrected.Ok, corrected.Error); Assert.Equal(75000L, Balance(t, "bank"));
    }

    [Fact]
    public void PaymentRowFailureAlsoUndoesTheWalletWithdrawalAndItsAudit()
    {
        using var t = new TestDatabase(); var input = SplitDelivery(t); TestData.FundWallet(t, 100000);
        t.Database.Tx(c => t.Database.Execute(c, "CREATE TRIGGER fail_pay BEFORE INSERT ON payments BEGIN SELECT RAISE(ABORT,'test'); END;"));
        var service = TestData.Purchases(t); var failed = service.Create(input, TestData.Owner);
        Assert.False(failed.Ok); Assert.True(failed.NoCommitConfirmed);
        Assert.Equal(100000L, Balance(t, "bank"));
        Assert.Equal(0L, Number(t, "SELECT COUNT(*) FROM audit_logs WHERE action='online_entry'"));
        Assert.Equal(0L, Number(t, "SELECT COUNT(*) FROM purchases"));
        t.Database.Tx(c => t.Database.Execute(c, "DROP TRIGGER fail_pay;"));
        Assert.True(service.Create(input, TestData.Owner).Ok); Assert.Equal(75000L, Balance(t, "bank"));
    }

    [Fact]
    public void FullPaymentReplaysButSameRequestCannotChangeItsWallet()
    {
        using var t = new TestDatabase(); var input = Delivery(t, paid: 99999); TestData.FundWallet(t, 99999);
        TestData.FundWallet(t, 40000, "second"); var service = TestData.Purchases(t);
        var saved = service.Create(input, TestData.Owner); Assert.True(saved.Ok, saved.Error);
        Assert.Equal(99999L, saved.Value!.PaidPaisa);
        Assert.Equal(59999L, saved.Value.AdvancePaisa);
        Assert.Equal(-59999L, Number(t, "SELECT balance_paisa FROM suppliers"));
        input.WalletTag = " BANK "; var replay = TestData.Purchases(t).Create(input, TestData.Owner);
        Assert.True(replay.Ok, replay.Error); Assert.Equal(saved.Value!.PurchaseId, replay.Value!.PurchaseId);
        input.WalletTag = "second"; Assert.False(service.Create(input, TestData.Owner).Ok);
        Assert.Equal(0L, Balance(t, "bank")); Assert.Equal(40000L, Balance(t, "second"));
        Assert.Equal(1L, Number(t, "SELECT COUNT(*) FROM payments"));
    }

    [Theory]
    [InlineData("cash", 25000)]
    [InlineData("card", 25000)]
    [InlineData("online", 0)]
    public void NonWalletPurchaseDoesNotNeedAWalletAndCardIsRefused(string method, long paid)
    {
        using var t = new TestDatabase(); var input = Delivery(t, paid); input.PaidMethod = method; input.WalletTag = null;
        if ((method == "cash" || method == "online") && paid < 40000)
            TestData.ExplicitSplit(input, 40000);
        if (method == "cash") TestData.EnsureDrawerOpen(t, paid);
        var saved = TestData.Purchases(t).Create(input, TestData.Owner);
        if (method == "card")
        {
            Assert.False(saved.Ok);
            Assert.True(saved.NoCommitConfirmed);
            Assert.Contains("Card is no longer accepted", saved.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(0L, Number(t, "SELECT COUNT(*) FROM purchases"));
            Assert.Equal(0L, Number(t, "SELECT COUNT(*) FROM payments"));
            Assert.Equal(0L, Number(t, "SELECT COUNT(*) FROM online_entries"));
            return;
        }
        Assert.True(saved.Ok, saved.Error);
        Assert.Equal(0L, Number(t, "SELECT COUNT(*) FROM online_entries"));
        Assert.Equal(paid == 0 ? 0L : 1L, Number(t, "SELECT COUNT(*) FROM payments"));
    }
}
