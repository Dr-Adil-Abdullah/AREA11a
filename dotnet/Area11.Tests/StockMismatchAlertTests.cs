using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

public sealed class StockMismatchAlertTests
{
    private static StockTakeService Takes(TestDatabase test) =>
        new(test.Database, test.Audit, new NumberingService(test.Settings), test.Settings,
            TestData.Permissions(test), test.Log);

    private static AlertService Alerts(TestDatabase test) => TestData.Alerts(test);

    private static StockTakeLine Line(StockTakeService service, int sessionId, int productId) =>
        service.Sheet(TestData.Owner, sessionId).Single(line => line.ProductId == productId);

    private static List<AlertItem> Mismatches(TestDatabase test) =>
        Alerts(test).Report().Live.Where(item => item.Type == AlertService.TypeStockMismatch).ToList();

    [Fact]
    public void OpenSessionsGroupByTypeAndProduct_KeepAllDetails_AndNavigateToNewestSession()
    {
        using var test = new TestDatabase();
        var productId = TestData.AddProduct(test, batchQty: 100, name: "Mismatch medicine");
        Assert.Empty(Mismatches(test)); // Live stock alone is not a Stock Take mismatch.
        test.Database.Tx(connection => test.Database.Execute(connection, @"
INSERT INTO batches(product_id,batch_no,expiry_date,expiry_ym,qty_base,cost_paisa,retail_paisa,is_sample,active,created_at)
VALUES(@productId,'B-2','2027-06-30','2027-06',20,20000,30000,0,1,@at);",
            new { productId, at = Clock.Now() }));
        var takes = Takes(test);

        var older = takes.Open(TestData.Owner).Value!;
        var olderLines = takes.Sheet(TestData.Owner, older.Id).Where(line => line.ProductId == productId)
            .OrderBy(line => line.Id).ToList();
        Assert.Equal(2, olderLines.Count);
        Assert.Contains(olderLines, line => line.BatchNo == "B-1");
        Assert.Contains(olderLines, line => line.BatchNo == "B-2");
        Assert.True(takes.Count(TestData.Owner, olderLines[0].Id, olderLines[0].SystemQtyBase - 10,
            "unit", "older mismatch line one").Ok);
        Assert.True(takes.Count(TestData.Owner, olderLines[1].Id, olderLines[1].SystemQtyBase - 10,
            "unit", "older mismatch line two").Ok);

        // Stock Take permits multiple open sessions, and a medicine can have multiple counted batch
        // lines in one session. Details aggregate by product; navigation pins the first qualifying
        // line in the newest qualifying session rather than guessing by product alone.
        var newer = takes.Open(TestData.Owner).Value!;
        var newerLines = takes.Sheet(TestData.Owner, newer.Id).Where(line => line.ProductId == productId)
            .OrderBy(line => line.Id).ToList();
        Assert.Equal(2, newerLines.Count);
        Assert.Contains(newerLines, line => line.BatchNo == "B-1");
        Assert.Contains(newerLines, line => line.BatchNo == "B-2");
        Assert.True(takes.Count(TestData.Owner, newerLines[0].Id, newerLines[0].SystemQtyBase - 20,
            "unit", "newer mismatch line one").Ok);
        Assert.True(takes.Count(TestData.Owner, newerLines[1].Id, newerLines[1].SystemQtyBase - 20,
            "unit", "newer mismatch line two").Ok);

        var mismatch = Assert.Single(Mismatches(test));
        var key = AlertIdentityKeys.StockProduct(AlertService.TypeStockMismatch, productId);
        Assert.Equal("stock_mismatch:" + productId, key);
        Assert.Equal(key, mismatch.Key);
        Assert.Equal(productId, mismatch.EntityId);
        Assert.Equal(productId, mismatch.ProductId);
        Assert.Equal(new[] { productId }, mismatch.ProductIds);
        Assert.Equal(newer.Id, mismatch.StockTakeSessionId);
        Assert.Equal(newerLines[0].Id, mismatch.StockTakeLineId);
        Assert.Equal(1, mismatch.Count);
        Assert.Contains(older.Code, mismatch.Detail);
        Assert.Contains(newer.Code, mismatch.Detail);
        Assert.Contains("B-1", mismatch.Detail);
        Assert.Contains("B-2", mismatch.Detail);
        Assert.True(mismatch.IsCritical);
        Assert.True(mismatch.IsSerious);
        Assert.True(mismatch.IsUrgentBell);
        Assert.True(mismatch.IsStock);
        Assert.Equal("Stock Take mismatch", mismatch.TypeLabel);
        Assert.Contains("Stock Take count mismatch", Alerts(test).Report().SummaryText);

        var explicitReview = takes.LoadReview(TestData.Owner, mismatch.StockTakeSessionId);
        Assert.True(explicitReview.Ok, explicitReview.Error);
        Assert.Equal(newer.Id, explicitReview.Value!.Current!.SessionId);
        var targetLine = explicitReview.Value.Current.Lines.Single(line => line.Id == mismatch.StockTakeLineId
            && line.Id == newerLines[0].Id && line.ProductId == productId);
        Assert.True(targetLine.DiffQtyBase.HasValue);
        Assert.True(Math.Abs(targetLine.DiffQtyBase!.Value) > AlertService.StockMismatchThreshold);

        // Fix both newest-session lines. The older session still supplies the same product alert/key.
        Assert.True(takes.Count(TestData.Owner, newerLines[0].Id, newerLines[0].SystemQtyBase,
            "unit", "recounted").Ok);
        Assert.True(takes.Count(TestData.Owner, newerLines[1].Id, newerLines[1].SystemQtyBase,
            "unit", "recounted").Ok);
        var remaining = Assert.Single(Mismatches(test));
        Assert.Equal(key, remaining.Key);
        Assert.Equal(older.Id, remaining.StockTakeSessionId);
        Assert.Equal(olderLines[0].Id, remaining.StockTakeLineId);
        Assert.Contains(older.Code, remaining.Detail);
        Assert.DoesNotContain(newer.Code, remaining.Detail);

        // Once both remaining lines match their frozen book, the alert disappears.
        Assert.True(takes.Count(TestData.Owner, olderLines[0].Id, olderLines[0].SystemQtyBase,
            "unit", "recounted").Ok);
        Assert.True(takes.Count(TestData.Owner, olderLines[1].Id, olderLines[1].SystemQtyBase,
            "unit", "recounted").Ok);
        Assert.Empty(Mismatches(test));
    }

    [Fact]
    public void MismatchUsesStrictHalfThousandthThreshold_AndDisappearsWhenCountIsClearedOrMatched()
    {
        using var test = new TestDatabase();
        var productId = TestData.AddProduct(test, batchQty: 0, name: "Threshold medicine");
        var takes = Takes(test);
        var session = takes.Open(TestData.Owner).Value!;
        var line = Line(takes, session.Id, productId);

        // The alert contract is the stored diff_qty_base, not a fresh counted-minus-book calculation.
        // Deliberately make the stored evidence disagree with those two display quantities so this
        // regression fails if the query recalculates the difference.
        test.Database.Tx(connection => test.Database.Execute(connection, @"
UPDATE stock_take_items
SET counted_qty_base = 0.001, diff_qty_base = 0.0005, counted_at = @at
WHERE id = @lineId;",
            new { at = Clock.Now(), lineId = line.Id }));
        Assert.Empty(Mismatches(test)); // stored diff equals the strict boundary even though count differs more.

        test.Database.Tx(connection => test.Database.Execute(connection, @"
UPDATE stock_take_items
SET counted_qty_base = 0.0005, diff_qty_base = 0.001, counted_at = @at
WHERE id = @lineId;",
            new { at = Clock.Now(), lineId = line.Id }));
        Assert.Equal("stock_mismatch:" + productId, Assert.Single(Mismatches(test)).Key);

        // A real recount writes diff_qty_base from the new count and frozen book; matching removes it.
        Assert.True(takes.Count(TestData.Owner, line.Id, line.SystemQtyBase, "unit", "recounted").Ok);
        Assert.Empty(Mismatches(test));

        // Clearing leaves no counted quantity and no mismatch evidence.
        Assert.True(takes.ClearCount(TestData.Owner, line.Id).Ok);
        Assert.Empty(Mismatches(test));
    }

    [Fact]
    public void MismatchStopsWhenItsSessionIsCancelledOrApplied()
    {
        using var test = new TestDatabase();
        var cancelledProduct = TestData.AddProduct(test, batchQty: 100, name: "Cancelled mismatch");
        var appliedProduct = TestData.AddProduct(test, batchQty: 100, name: "Applied mismatch");
        var takes = Takes(test);

        var cancelled = takes.Open(TestData.Owner).Value!;
        var cancelledLine = Line(takes, cancelled.Id, cancelledProduct);
        var cancelledKey = AlertIdentityKeys.StockProduct(AlertService.TypeStockMismatch, cancelledProduct);
        Assert.True(takes.Count(TestData.Owner, cancelledLine.Id, 90, "unit", null).Ok);
        Assert.Contains(Mismatches(test), item => item.Key == cancelledKey && item.StockTakeSessionId == cancelled.Id);
        Assert.True(takes.Cancel(TestData.Owner, cancelled.Id, "cancel this review").Ok);
        Assert.DoesNotContain(Mismatches(test), item => item.Key == cancelledKey);

        var applied = takes.Open(TestData.Owner).Value!;
        var appliedLine = Line(takes, applied.Id, appliedProduct);
        var appliedKey = AlertIdentityKeys.StockProduct(AlertService.TypeStockMismatch, appliedProduct);
        Assert.True(takes.Count(TestData.Owner, appliedLine.Id, 80, "unit", null).Ok);
        Assert.Contains(Mismatches(test), item => item.Key == appliedKey && item.StockTakeSessionId == applied.Id);
        Assert.True(takes.Apply(TestData.Owner, applied.Id).Ok);
        Assert.DoesNotContain(Mismatches(test), item => item.Key == appliedKey);
    }
}
