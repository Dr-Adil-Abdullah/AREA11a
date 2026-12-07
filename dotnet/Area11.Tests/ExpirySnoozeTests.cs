using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

public sealed class ExpirySnoozeTests
{
    // Two batches of ONE product. Neither a group count nor a product id can identify the target.
    private static void Shelf(TestDatabase t)
    {
        int id = TestData.AddProduct(t, name: "Diary medicine");
        t.Database.Tx(c =>
        {
            t.Database.Execute(c, "UPDATE batches SET expiry_date='2030-01-28' WHERE product_id=@id;", new { id });
            t.Database.Execute(c, @"INSERT INTO batches(product_id,batch_no,expiry_date,qty_base,cost_paisa,active)
VALUES(@id,'B-2','2030-01-29',40,10,1);", new { id });
        });
    }

    [Fact]
    public void FiveDayAndSevenDaySnoozesSurviveReopenAndWakeIndependently()
    {
        using var t = new TestDatabase();
        Shelf(t);
        var now = new DateTime(2030, 1, 1, 12, 30, 0);
        AlertService Open() => new(t.Database, t.Settings, t.Audit, TestData.Permissions(t), t.Log, () => now);
        var alerts = Open();
        var group = alerts.Report().Live.Single(a => a.Type == "expiry_soon");
        var first = group.ExpiryBatches[0].Key;
        var second = group.ExpiryBatches[1].Key;
        var cashier = TestData.Cashier(t);
        Assert.False(alerts.DismissLight(cashier, group.Key).Ok);
        Assert.True(alerts.DismissLight(cashier, first).Ok);
        Assert.False(alerts.DismissLight(cashier, first, 7).Ok);
        Assert.Equal(second, alerts.Report().Live.Single(a => a.Type == "expiry_soon").Key);
        Assert.True(alerts.DismissLight(cashier, second, 7).Ok);
        alerts = Open();
        Assert.Equal(0, alerts.Report().ExpirySoonCount);
        var stock = new StockService(t.Database, t.Audit, t.Settings, TestData.Permissions(t), t.Log);
        Assert.Equal(2, stock.ExpiryDiary(TestData.Owner).Value!.Count(r => r.Medicine == "Diary medicine"));
        now = now.AddDays(5).AddSeconds(-1);
        Assert.Equal(0, alerts.Report().ExpirySoonCount);
        now = now.AddSeconds(1);
        Assert.Equal(first, alerts.Report().Live.Single(a => a.Type == "expiry_soon").Key);
        Assert.DoesNotContain(alerts.Ended(), a => a.Key == first);
        Assert.Contains(alerts.Ended(), a => a.Key == second);
        Assert.True(alerts.DismissLight(cashier, first, 1).Ok);
        now = now.AddDays(1);
        Assert.Equal(first, alerts.Report().Live.Single(a => a.Type == "expiry_soon").Key);
        now = now.AddDays(1);
        Assert.Equal(2, alerts.Report().Live.Single(a => a.Type == "expiry_soon").Count);
        using var c = t.Database.Open();
        Assert.Equal(2, t.Database.QuerySingle<int>(c, "SELECT COUNT(*) FROM alert_dismissals WHERE alert_key=@first", new { first }));
    }

    [Fact]
    public void ChangedOrExpiredBatchCannotBeHiddenThroughTheReminderDoor()
    {
        using var t = new TestDatabase();
        Shelf(t);
        var now = new DateTime(2030, 1, 28);
        var a = new AlertService(t.Database, t.Settings, t.Audit, TestData.Permissions(t), t.Log, () => now);
        var first = a.Report().Live.Single(r => r.Type == "expiry_soon").ExpiryBatches[0].Key;
        var staff = TestData.Cashier(t);
        Assert.False(a.DismissLight(staff, first, 3).Ok);
        Assert.False(a.DismissLight(staff, "expiry_soon:1").Ok); // old key was a count, never a batch
        Assert.True(a.DismissLight(staff, first, 7).Ok);
        now = now.AddDays(1);
        Assert.False(a.DismissLight(staff, first).Ok);
        var expired = a.Report().Live.Single(r => r.Type == "expired").Key;
        Assert.False(a.DismissLight(staff, expired).Ok);
        Assert.False(a.Dismiss(staff, expired, "checked").Ok);
        Assert.False(a.Dismiss(TestData.Owner, expired, "").Ok);
        Assert.True(a.Dismiss(TestData.Owner, expired, "shelf checked", 1).Ok);
        Assert.Equal(0, a.Report().ExpiredCount);
        Assert.True(a.Restore(TestData.Owner, expired).Ok);
        Assert.Equal(1, a.Report().ExpiredCount);
    }
}
