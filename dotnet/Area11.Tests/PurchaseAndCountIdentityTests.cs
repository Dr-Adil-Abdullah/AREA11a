using System.Text.Json;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

public sealed class PurchaseAndCountIdentityTests
{
    private static PurchaseInput Delivery(TestDatabase t)
    {
        TestData.EnsureDrawerOpen(t, 500);
        return new PurchaseInput
        {
            SupplierId = TestData.AddSupplier(t), PaidPaisa = 250, PaidMethod = "split",
            PaymentParts = new List<PaymentPart>
            {
                new() { Route = "cash", AmountPaisa = 250 },
                new() { Route = "credit", AmountPaisa = 150 }
            },
            Lines = new() { new() { ProductId = TestData.AddProduct(t, batchQty: 0), Unit = "unit",
                Quantity = 4, CostPaisa = 100, RetailPaisa = 200, BatchNo = "Delivery-A", Expiry = "2099-12" } }
        };
    }

    private static PurchaseService Reopen(TestDatabase t)
    {
        var db = new Database(t.Database.FilePath, pooling: false);
        var audit = new AuditService(db, t.Log);
        var permissions = new PermissionService(db, t.Log, audit);
        var settings = new SettingsService(db, audit, t.Log, permissions);
        settings.Reload();
        return new PurchaseService(db, audit, new NumberingService(settings), settings, permissions, t.Log);
    }
    private static StockTakeService Counts(TestDatabase t) => new(t.Database, t.Audit, new NumberingService(t.Settings),
        t.Settings, TestData.Permissions(t), t.Log);
    private static int Number(TestDatabase t, string sql) => t.Database.Read(c => t.Database.QuerySingle<int>(c, sql));
    private static void Sql(TestDatabase t, string sql) => t.Database.Tx(c => { t.Database.Execute(c, sql); });
    private const string StopReceipt = @"CREATE TRIGGER stop_receipt BEFORE UPDATE OF status ON operation_identity
WHEN NEW.status='committed' BEGIN SELECT RAISE(ABORT,'receipt failure'); END;";

    [Fact]
    public void LostPurchaseAnswerReplaysOriginalAcrossConnectionsButNotDifferentContent()
    {
        using var t = new TestDatabase(); var input = Delivery(t);
        var packed = JsonSerializer.Serialize(input);
        var saved = TestData.Purchases(t).Create(input, TestData.Owner); Assert.True(saved.Ok, saved.Error);
        var reopened = Reopen(t); var retry = JsonSerializer.Deserialize<PurchaseInput>(packed)!;
        var replay = reopened.Create(retry, TestData.Owner); Assert.True(replay.Ok, replay.Error);
        Assert.Equal(saved.Value!.PurchaseId, replay.Value!.PurchaseId); Assert.Equal(saved.Value.Code, replay.Value.Code);
        Assert.Equal(input.Lines[0].ProductId, replay.Value.Lines.Single().ProductId);
        var legacy = JsonSerializer.Deserialize<PurchaseResult>(
            "{\"PurchaseId\":1,\"Code\":\"PINV-0001\",\"CostKnown\":true,\"Lines\":[{\"ProductName\":\"Legacy product\"}]}");
        Assert.NotNull(legacy);
        Assert.Equal(0, legacy!.Lines.Single().ProductId);
        Assert.Equal(400, replay.Value.TotalPaisa);
        retry.PaidPaisa++; Assert.False(reopened.Create(retry, TestData.Owner).Ok);
        Assert.Equal(1, Number(t, "SELECT COUNT(*) FROM purchases"));
        Assert.Equal(4, Number(t, "SELECT SUM(qty_base) FROM batches"));
        Assert.Equal(250, Number(t, "SELECT SUM(amount_paisa) FROM payments"));
        Assert.Equal(150, Number(t, "SELECT SUM(balance_paisa) FROM suppliers"));
        Assert.False(reopened.Create(input, TestData.Cashier(t)).Ok);
    }

    [Fact]
    public async Task TwoCountersPostingOneRequestGetOneInvoice()
    {
        using var t = new TestDatabase(); var input = Delivery(t);
        var counters = new[] { Reopen(t), Reopen(t) };
        using var start = new ManualResetEventSlim();
        var attempts = counters.Select(s => Task.Run(() => { start.Wait(); return s.Create(input, TestData.Owner); })).ToArray();
        start.Set(); var results = await Task.WhenAll(attempts);
        Assert.All(results, r => Assert.True(r.Ok, r.Error));
        Assert.Equal(results[0].Value!.PurchaseId, results[1].Value!.PurchaseId);
        Assert.Equal(1, Number(t, "SELECT COUNT(*) FROM stock_movements"));
    }

    [Fact]
    public void IdenticalNewDeliveriesHaveDistinctIdsAndBothCanPost()
    {
        using var t = new TestDatabase(); var first = Delivery(t);
        var second = new PurchaseInput { SupplierId = first.SupplierId, Lines = first.Lines, PaidPaisa = first.PaidPaisa,
            PaidMethod = first.PaidMethod, PaymentParts = first.PaymentParts };
        Assert.NotEqual(first.RequestId, second.RequestId);
        Assert.True(TestData.Purchases(t).Create(first, TestData.Owner).Ok);
        Assert.True(TestData.Purchases(t).Create(second, TestData.Owner).Ok);
        Assert.Equal(2, Number(t, "SELECT COUNT(*) FROM purchases"));
    }

    [Fact]
    public void ReceiptFailureRestoresDraftAndRollsBackPurchaseMoneyAndStockTogether()
    {
        using var t = new TestDatabase(); var input = Delivery(t); var drafts = TestData.Drafts(t);
        var draft = drafts.SavePurchaseDraft(TestData.Owner, input).Value!;
        Sql(t, StopReceipt);
        var failed = drafts.PostPurchase(TestData.Owner, draft.Id);
        Assert.False(failed.Ok); Assert.True(failed.NoCommitConfirmed);
        foreach (var table in new[] { "purchases", "payments", "stock_movements", "operation_identity" })
            Assert.Equal(0, Number(t, "SELECT COUNT(*) FROM " + table));
        Sql(t, "DROP TRIGGER stop_receipt;");
        var posted = drafts.PostPurchase(TestData.Owner, draft.Id); Assert.True(posted.Ok, posted.Error);
        Assert.False(drafts.PostPurchase(TestData.Owner, draft.Id).Ok);
        Assert.Equal(1, Number(t, $"SELECT COUNT(*) FROM operation_identity WHERE operation_id='purchase.post.{draft.Id}' AND status='committed'"));
    }

    [Fact]
    public void SheetIdentityAndAdjustmentsCommitTogetherAndApplyCannotRepeat()
    {
        using var t = new TestDatabase(); TestData.AddProduct(t, batchQty: 10); var s = Counts(t);
        var owner = TestData.Owner; var id = s.Open(owner).Value!.Id;
        Assert.True(s.Count(owner, s.Sheet(owner,id).Single().Id, 8, "unit", null).Ok);
        var review = s.LoadSessionEdit(owner, id).Value!.ApplyVersion;
        Sql(t, StopReceipt);
        var failed = s.ApplyChecked(owner, id, "Counted twice", review); Assert.False(failed.Ok); Assert.True(failed.NoCommitConfirmed);
        Assert.Equal(0, Number(t, "SELECT COUNT(*) FROM operation_identity"));
        Assert.Equal(0, Number(t, "SELECT COUNT(*) FROM stock_movements WHERE type='adjust'"));
        Assert.Equal(10, Number(t, "SELECT SUM(qty_base) FROM batches"));
        Sql(t, "DROP TRIGGER stop_receipt;");
        Assert.True(s.ApplyChecked(owner, id, "Counted twice", review).Ok);
        Assert.False(Counts(t).ApplyChecked(owner, id, "Counted twice", review).Ok);
        Assert.Equal(8, Number(t, "SELECT SUM(qty_base) FROM batches"));
        Assert.Equal(1, Number(t, "SELECT COUNT(*) FROM stock_movements WHERE type='adjust'"));
        Assert.Equal(1, Number(t, $"SELECT COUNT(*) FROM operation_identity WHERE operation_id='stocktake.apply.{id}' AND status='committed'"));
    }
}
