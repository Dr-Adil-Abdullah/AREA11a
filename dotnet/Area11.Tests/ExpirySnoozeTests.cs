using System.Globalization;
using System.IO;
using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

public sealed class ExpirySnoozeTests
{
    // Two batches of one product, used to verify type+product identity with batch detail.
    private static int Shelf(TestDatabase t)
    {
        int id = TestData.AddProduct(t, name: "Diary medicine");
        t.Database.Tx(c =>
        {
            t.Database.Execute(c, "UPDATE batches SET expiry_date='2030-01-28' WHERE product_id=@id;", new { id });
            t.Database.Execute(c, @"INSERT INTO batches(product_id,batch_no,expiry_date,qty_base,cost_paisa,active)
VALUES(@id,'B-2','2030-01-29',40,10,1);", new { id });
        });
        return id;
    }

    private static AlertLocalStateStore LocalState(TestDatabase t, string name, Func<DateTime> now) =>
        new(Path.Combine(Path.GetDirectoryName(t.Database.FilePath)!, name), now);

    private static AlertService Service(TestDatabase t, Func<DateTime> now, AlertLocalStateStore state) =>
        new(t.Database, t.Settings, t.Audit, TestData.Permissions(t), t.Log, now, state);

    [Fact]
    public void NearAndExpiredUseSeparateProductKeysAndSnoozeIndependently()
    {
        using var t = new TestDatabase();
        var productId = Shelf(t);
        var now = new DateTime(2030, 1, 1, 12, 30, 0);
        var state = LocalState(t, "counter-one-alerts.db", () => now);
        var alerts = Service(t, () => now, state);
        var first = Assert.Single(alerts.Report().Live);
        var nearKey = AlertIdentityKeys.ExpiryProduct("expiry_soon", productId);

        Assert.Equal("expiry_soon", first.Type);
        Assert.Equal(nearKey, first.Key);
        Assert.Equal(1, first.Count);
        Assert.Equal(2, first.ExpiryBatches.Count);
        Assert.Equal(1, alerts.Report().ExpirySoonCount);

        var cashier = TestData.Cashier(t);
        var selectedNearBatch = first.ExpiryBatches[0].Key;
        Assert.False(alerts.DismissLight(cashier, selectedNearBatch, 3).Ok);
        Assert.True(alerts.DismissLight(cashier, selectedNearBatch, 7).Ok);
        Assert.Empty(alerts.Report().Live);
        Assert.Equal(now.AddDays(7).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), state.Get(nearKey)!.SnoozeUntil);
        Assert.Null(state.Get(AlertIdentityKeys.LegacyExpiryFamilyProduct(productId)));
        Assert.Equal(now.AddDays(7).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), alerts.Report().NextSnoozeUntil);

        // The same shop database on a second counter has a separate local file and still sees the item.
        var secondCounter = Service(t, () => now, LocalState(t, "counter-two-alerts.db", () => now));
        var secondCounterItem = Assert.Single(secondCounter.Report().Live);
        Assert.Equal(nearKey, secondCounterItem.Key);
        Assert.Equal(2, secondCounterItem.ExpiryBatches.Count);

        using (var connection = t.Database.Open())
        {
            Assert.Equal(0, t.Database.QuerySingle<int>(connection,
                "SELECT COUNT(*) FROM alert_dismissals WHERE alert_key = @key;", new { key = nearKey }));
            Assert.Equal(0, t.Database.QuerySingle<int>(connection,
                "SELECT COUNT(*) FROM audit_logs WHERE module = 'Alerts' AND action LIKE 'alert_%';"));
        }

        // At the exact snooze deadline the near-expiry item wakes with the same type+product key.
        now = now.AddDays(7);
        var awakeNear = Assert.Single(alerts.Report().Live);
        Assert.Equal(nearKey, awakeNear.Key);
        Assert.Equal(1, awakeNear.Count);
        Assert.Equal(2, awakeNear.ExpiryBatches.Count);

        // One batch crosses into expired while its sibling remains near. The two conditions now have
        // distinct identities, detail choices and local snooze state for the same product.
        t.Database.Tx(c => t.Database.Execute(c,
            "UPDATE batches SET expiry_date='2030-01-07' WHERE product_id=@id AND batch_no='B-1';",
            new { id = productId }));
        var mixed = alerts.Report().Live.OrderBy(item => item.Type, StringComparer.Ordinal).ToList();
        Assert.Equal(2, mixed.Count);
        var expired = mixed.Single(item => item.Type == "expired");
        var near = mixed.Single(item => item.Type == "expiry_soon");
        var expiredKey = AlertIdentityKeys.ExpiryProduct("expired", productId);
        Assert.Equal(expiredKey, expired.Key);
        Assert.Equal(nearKey, near.Key);
        Assert.NotEqual(expired.Key, near.Key);
        Assert.Single(expired.ExpiryBatches);
        Assert.Single(near.ExpiryBatches);
        Assert.Equal(1, expired.Count);
        Assert.Equal(1, near.Count);
        Assert.Equal(1, alerts.Report().ExpiredCount);
        Assert.Equal(1, alerts.Report().ExpirySoonCount);

        // In the other counter, a reason-required expired snooze leaves the near type visible.
        // This is the reverse direction of the near-snooze assertion below.
        Assert.True(secondCounter.Dismiss(TestData.Owner, expiredKey, "checked expired stock", 1).Ok);
        Assert.Equal(nearKey, Assert.Single(secondCounter.Report().Live).Key);

        // Snoozing the near type leaves expired stock visible; a reason-required local snooze of
        // expired stock then hides only expired. Neither action writes shared ended history.
        Assert.True(alerts.DismissLight(cashier, near.ExpiryBatches[0].Key, 1).Ok);
        Assert.Equal(expiredKey, Assert.Single(alerts.Report().Live).Key);
        Assert.True(alerts.Dismiss(TestData.Owner, expiredKey, "checked the expired batch", 1).Ok);
        Assert.Empty(alerts.Report().Live);
        Assert.Empty(alerts.Ended());
        Assert.Equal(nearKey, Assert.Single(secondCounter.Report().Live).Key);

        now = now.AddDays(1);
        var awakeBoth = alerts.Report().Live.OrderBy(item => item.Type, StringComparer.Ordinal).ToList();
        Assert.Equal(new[] { "expired", "expiry_soon" }, awakeBoth.Select(item => item.Type));
        Assert.Equal(expiredKey, awakeBoth.Single(item => item.Type == "expired").Key);
        Assert.Equal(nearKey, awakeBoth.Single(item => item.Type == "expiry_soon").Key);
        Assert.Equal(2, secondCounter.Report().Live.Count); // Its expired snooze has reached its own deadline.
    }

    [Fact]
    public void ExpiredTypeCannotUseTheReminderDoorAndItsReasonPathStaysLocal()
    {
        using var t = new TestDatabase();
        var productId = Shelf(t);
        t.Database.Tx(c => t.Database.Execute(c,
            "UPDATE batches SET expiry_date='2030-02-15' WHERE product_id=@id AND batch_no='B-2';", new { id = productId }));
        var now = new DateTime(2030, 1, 29, 12, 30, 0);
        var state = LocalState(t, "counter-one-alerts.db", () => now);
        var alerts = Service(t, () => now, state);
        var items = alerts.Report().Live.OrderBy(item => item.Type, StringComparer.Ordinal).ToList();
        var expired = items.Single(item => item.Type == "expired");
        var near = items.Single(item => item.Type == "expiry_soon");
        var expiredKey = AlertIdentityKeys.ExpiryProduct("expired", productId);
        var nearKey = AlertIdentityKeys.ExpiryProduct("expiry_soon", productId);

        Assert.Equal(2, items.Count);
        Assert.Equal(expiredKey, expired.Key);
        Assert.Equal(nearKey, near.Key);
        Assert.Single(expired.ExpiryBatches);
        Assert.Single(near.ExpiryBatches);

        var cashier = TestData.Cashier(t);
        Assert.False(alerts.DismissLight(cashier, expired.Key).Ok);
        Assert.False(alerts.DismissLight(cashier, expired.ExpiryBatches[0].Key).Ok);
        Assert.True(alerts.DismissLight(cashier, near.ExpiryBatches[0].Key, 1).Ok);
        Assert.Equal(expiredKey, Assert.Single(alerts.Report().Live).Key);
        Assert.False(alerts.Dismiss(cashier, expired.Key, "checked").Ok);
        Assert.False(alerts.Dismiss(TestData.Owner, expired.Key, "").Ok);
        Assert.True(alerts.Dismiss(TestData.Owner, expired.Key, "shelf checked", 1).Ok);
        Assert.Empty(alerts.Report().Live);
        Assert.Empty(alerts.Ended());

        var otherCounter = Service(t, () => now, LocalState(t, "counter-two-alerts.db", () => now));
        Assert.Equal(2, otherCounter.Report().Live.Count);

        using (var connection = t.Database.Open())
        {
            Assert.Equal(0, t.Database.QuerySingle<int>(connection, "SELECT COUNT(*) FROM alert_dismissals;"));
            // The denied cashier's attempt is audit-only evidence, never a shared alert dismissal.
            Assert.Equal(1, t.Database.QuerySingle<int>(connection,
                "SELECT COUNT(*) FROM audit_logs WHERE module = 'Alerts' AND action = 'alert_dismiss_refused';"));
            Assert.Equal(0, t.Database.QuerySingle<int>(connection,
                "SELECT COUNT(*) FROM audit_logs WHERE module = 'Alerts' AND action IN ('alert_dismiss', 'alert_restore', 'alert_seen');"));
        }

        now = now.AddDays(1);
        var awake = alerts.Report().Live;
        Assert.Equal(2, awake.Count);
        Assert.Contains(awake, item => item.Key == expiredKey && item.Type == "expired");
        Assert.Contains(awake, item => item.Key == nearKey && item.Type == "expiry_soon");
    }

    [Fact]
    public void LegacyFamilySnoozeContinuesToCoverSplitExpiryTypesUntilItExpires()
    {
        using var t = new TestDatabase();
        var productId = Shelf(t);
        t.Database.Tx(c => t.Database.Execute(c,
            "UPDATE batches SET expiry_date='2030-01-31' WHERE product_id=@id AND batch_no='B-2';",
            new { id = productId }));
        // Seed both records while their deadlines are valid, then advance the test clock so the
        // type-specific deadline is stale while the legacy family deadline remains live.
        var now = new DateTime(2030, 1, 27, 12, 30, 0);
        var state = LocalState(t, "counter-upgraded-alerts.db", () => now);
        state.SetSnoozeUntil(AlertIdentityKeys.LegacyExpiryFamilyProduct(productId), now.AddDays(4));
        state.SetSnoozeUntil(AlertIdentityKeys.ExpiryProduct("expired", productId), now.AddDays(1));
        now = now.AddDays(2);
        var alerts = Service(t, () => now, state);

        Assert.Empty(alerts.Report().Live);
        Assert.Equal(now.AddDays(2).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), alerts.Report().NextSnoozeUntil);

        now = now.AddDays(1);
        Assert.Empty(alerts.Report().Live); // Legacy coverage survives the stale type-specific deadline.

        now = now.AddDays(1);
        var awake = alerts.Report().Live;
        Assert.Equal(2, awake.Count);
        Assert.Contains(awake, item => item.Key == AlertIdentityKeys.ExpiryProduct("expired", productId));
        Assert.Contains(awake, item => item.Key == AlertIdentityKeys.ExpiryProduct("expiry_soon", productId));
    }

    [Fact]
    public void ASelectedNearBatchThatExpiresBeforeTheClickCannotSnoozeTheExpiredType()
    {
        using var t = new TestDatabase();
        var now = new DateTime(2030, 1, 8, 12, 30, 0);
        var state = LocalState(t, "counter-stale-alerts.db", () => now);
        var alerts = Service(t, () => now, state);
        var staleProduct = TestData.AddProduct(t, name: "Stale near medicine");
        t.Database.Tx(c => t.Database.Execute(c,
            "UPDATE batches SET expiry_date='2030-01-20' WHERE product_id=@id;", new { id = staleProduct }));
        var staleNear = Assert.Single(alerts.Report().Live.Where(item => item.ProductId == staleProduct));
        Assert.Equal("expiry_soon", staleNear.Type);
        var staleBatchKey = Assert.Single(staleNear.ExpiryBatches).Key;

        t.Database.Tx(c => t.Database.Execute(c,
            "UPDATE batches SET expiry_date='2030-01-07' WHERE product_id=@id;", new { id = staleProduct }));

        Assert.False(alerts.DismissLight(TestData.Cashier(t), staleBatchKey, 1).Ok);
        Assert.Contains(alerts.Report().Live, item => item.Key == "expired:" + staleProduct && item.Type == "expired");
    }
}
