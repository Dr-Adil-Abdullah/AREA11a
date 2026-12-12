using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// The supplier-return cutoff window (Spec §15.2.1, §9.3.6). The promises that must hold:
///   • a batch inside the window is **on the alert board**, with the last day the supplier takes it;
///   • the window edges are inclusive and the numbers come from Settings, not from the code;
///   • a batch with no stock, or a switched-off batch, is not a reminder;
///   • the owner ends it with a written reason and it stays ended; a cashier cannot;
///   • a reminder that starts after the cutoff is refused, because that alert could never appear.
/// </summary>
public sealed class SupplierCutoffTests
{
    private static AlertService Alerts(TestDatabase test) => TestData.Alerts(test);

    private static string InDays(int days) =>
        DateTime.Today.AddDays(days).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Moves a product's only batch to a chosen expiry date and returns the batch id.</summary>
    private static int BatchExpiringIn(TestDatabase test, int productId, int days)
    {
        var date = InDays(days);

        using var connection = test.Database.Open();

        test.Database.Execute(connection, @"
UPDATE batches SET expiry_date = @date, expiry_ym = @ym WHERE product_id = @productId;",
            new { date, ym = date.Substring(0, 7), productId });

        return test.Database.QuerySingle<int>(connection,
            "SELECT id FROM batches WHERE product_id = @productId;", new { productId });
    }

    private static List<AlertItem> Cutoffs(AlertReport report) =>
        report.Live.Where(alert => alert.Type == AlertService.TypeSupplierCutoff).ToList();

    [Fact]
    public void ABatchInTheWindow_IsOnTheBoard_WithItsLastReturnDay()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test, batchQty: 40);
        BatchExpiringIn(test, product, 120);

        var report = Alerts(test).Report();

        var alert = Assert.Single(Cutoffs(report));
        Assert.Equal(product, alert.EntityId);
        Assert.Equal("supplier_cutoff:product:" + product, alert.Key); // one namespaced item per product.
        Assert.Equal(product, alert.ProductId);
        Assert.Equal(new[] { product }, alert.ProductIds);
        Assert.Contains("B-1", alert.Detail); // the source batch remains visible as detail.
        Assert.Equal("Return to supplier", alert.TypeLabel);
        Assert.True(alert.IsAmber);
        Assert.False(alert.IsCritical);

        // 120 days away, cutoff 90: the supplier must receive it within 30 days.
        Assert.Contains(InDays(120), alert.Detail);
        Assert.Contains(InDays(30), alert.Detail);
        Assert.Contains("120 days", alert.Detail);
    }

    [Fact]
    public void MultipleCutoffBatchesForOneProductShareAnAlertAndKeepBatchDetails()
    {
        using var test = new TestDatabase();
        var productId = TestData.AddProduct(test, batchQty: 40);
        BatchExpiringIn(test, productId, 120);
        var secondDate = InDays(150);
        test.Database.Tx(connection => test.Database.Execute(connection, @"
INSERT INTO batches(product_id,batch_no,expiry_date,expiry_ym,qty_base,cost_paisa,retail_paisa,is_sample,active,created_at)
VALUES(@productId,'B-2',@date,@ym,15,20000,30000,0,1,datetime('now','localtime'));",
            new { productId, date = secondDate, ym = secondDate[..7] }));

        var report = Alerts(test).Report();
        var alert = Assert.Single(Cutoffs(report));

        Assert.Equal("supplier_cutoff:product:" + productId, alert.Key);
        Assert.Equal(productId, alert.EntityId);
        Assert.Equal(1, alert.Count);
        Assert.Equal(1, report.CutoffCount);
        Assert.Contains("B-1", alert.Detail);
        Assert.Contains("B-2", alert.Detail);
        Assert.Contains(InDays(120), alert.Detail);
        Assert.Contains(secondDate, alert.Detail);
    }

    [Fact]
    public void HistoricalBatchKeyStaysSeparateFromNamespacedProductAlert()
    {
        using var test = new TestDatabase();
        var productId = TestData.AddProduct(test, batchQty: 40);
        var batchId = BatchExpiringIn(test, productId, 120);
        Assert.Equal(productId, batchId); // Equal numeric ids must still produce different identities.
        var legacyBatchKey = "supplier_cutoff:" + batchId;
        var productKey = "supplier_cutoff:product:" + productId;
        Assert.NotEqual(legacyBatchKey, productKey);

        test.Database.Tx(connection =>
        {
            test.Database.Execute(connection, @"
INSERT INTO alert_dismissals(alert_key,alert_type,entity_id,reason,user_name,created_at)
VALUES(@key,'supplier_cutoff',@batchId,'old batch decision','Owner','2026-11-29 10:00:00');",
                new { key = legacyBatchKey, batchId });
            var dismissalId = test.Database.NextId(connection);
            test.Database.Execute(connection, @"
INSERT INTO alert_dismissal_legacy_identity(dismissal_id,identity_kind)
VALUES(@dismissalId,'supplier_cutoff_batch');", new { dismissalId });
        });

        var current = Assert.Single(Cutoffs(Alerts(test).Report()));
        Assert.Equal(productKey, current.Key);
        Assert.Equal(productId, current.EntityId);
        var legacy = Assert.Single(Alerts(test).Ended(), item => item.Key == legacyBatchKey);
        Assert.Contains("legacy cutoff", legacy.Title, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("old batch decision", legacy.Reason);

        // The legacy batch row and the current product row keep their own keys and history titles.
        // Restoring the old decision must not restore or dismiss the product alert.
        Assert.True(Alerts(test).Dismiss(TestData.Owner, current.Key, "current product checked").Ok);
        var history = Alerts(test).Ended()
            .Where(item => item.Key == legacyBatchKey || item.Key == productKey).ToList();
        Assert.Equal(2, history.Count);
        legacy = Assert.Single(history.Where(item => item.Key == legacyBatchKey));
        var product = Assert.Single(history.Where(item => item.Key == productKey));
        Assert.Contains("legacy cutoff", legacy.Title, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Panadol 500mg", product.Title);
        Assert.NotEqual(legacy.DismissalId, product.DismissalId);

        Assert.True(Alerts(test).Restore(TestData.Owner, legacy.Key, legacy.DismissalId).Ok);
        var remaining = Assert.Single(Alerts(test).Ended(), item => item.Key == productKey);
        Assert.Equal(product.DismissalId, remaining.DismissalId);
        Assert.Equal("Panadol 500mg", remaining.Title);
        Assert.DoesNotContain(Alerts(test).Report().Live, item => item.Key == productKey);
    }

    [Fact]
    public void TheWindowEdges_AreInclusive()
    {
        using var test = new TestDatabase();

        var inside120 = TestData.AddProduct(test, batchQty: 10);
        var inside180 = TestData.AddProduct(test, batchQty: 10);
        var inside90 = TestData.AddProduct(test, batchQty: 10);
        var outside181 = TestData.AddProduct(test, batchQty: 10);
        var outside89 = TestData.AddProduct(test, batchQty: 10);
        BatchExpiringIn(test, inside120, 120);
        BatchExpiringIn(test, inside180, 180);
        BatchExpiringIn(test, inside90, 90);
        BatchExpiringIn(test, outside181, 181);
        BatchExpiringIn(test, outside89, 89);

        var reported = Cutoffs(Alerts(test).Report()).Select(alert => alert.ProductId).ToList();

        Assert.Contains(inside120, reported);
        Assert.Contains(inside180, reported);          // the reminder starts here
        Assert.Contains(inside90, reported);           // the supplier's last day is still today
        Assert.DoesNotContain(outside181, reported);
        Assert.DoesNotContain(outside89, reported);    // past the cutoff: no longer returnable
    }

    [Fact]
    public void AShortOrSwitchedOffBatch_IsNotAReminder()
    {
        using var test = new TestDatabase();

        var soldOutProduct = TestData.AddProduct(test, batchQty: 0);
        var switchedOffProduct = TestData.AddProduct(test, batchQty: 20);
        BatchExpiringIn(test, soldOutProduct, 120);
        var switchedOffBatch = BatchExpiringIn(test, switchedOffProduct, 120);

        using var connection = test.Database.Open();
        test.Database.Execute(connection, "UPDATE batches SET active = 0 WHERE id = @id;", new { id = switchedOffBatch });

        var reported = Cutoffs(Alerts(test).Report()).Select(alert => alert.ProductId).ToList();
        Assert.DoesNotContain(soldOutProduct, reported);
        Assert.DoesNotContain(switchedOffProduct, reported);
    }

    [Fact]
    public void TheOwnerEndsItWithAReason_AndItStaysEnded()
    {
        using var test = new TestDatabase();
        var productId = TestData.AddProduct(test, batchQty: 30);
        BatchExpiringIn(test, productId, 120);
        var key = AlertIdentityKeys.StockProduct(AlertService.TypeSupplierCutoff, productId);

        var cashier = new User { Id = 2, Name = "Cashier", Role = "cashier" };

        Assert.False(Alerts(test).Dismiss(cashier, key, "we will sell it").Ok);
        Assert.False(Alerts(test).Dismiss(TestData.Owner, key, "no").Ok);   // reason too short

        Assert.True(Alerts(test).Dismiss(TestData.Owner, key, "we will sell it before the cutoff").Ok);

        var after = Alerts(test).Report();

        Assert.DoesNotContain(after.Live, alert => alert.Key == key);
        var ended = Assert.Single(after.Ended, alert => alert.Key == key);
        Assert.Contains("Panadol", ended.Title);
        Assert.Equal("we will sell it before the cutoff", ended.Reason);
    }

    [Fact]
    public void ChangingTheSettings_MovesTheWindow()
    {
        using var test = new TestDatabase();
        var productId = TestData.AddProduct(test, batchQty: 30);
        BatchExpiringIn(test, productId, 200);

        Assert.DoesNotContain(productId, Cutoffs(Alerts(test).Report()).Select(alert => alert.ProductId));

        var saved = test.Settings.SetMany(new Dictionary<string, object?>
        {
            ["supplier.returnAlertDays"] = 270,
            ["supplier.returnCutoffDays"] = 120
        }, TestData.Owner);

        Assert.True(saved.Ok, saved.Error);
        Assert.Contains(productId, Cutoffs(Alerts(test).Report()).Select(alert => alert.ProductId));
    }

    [Fact]
    public void AReminderThatStartsTooLate_IsRefused()
    {
        using var test = new TestDatabase();

        // The cutoff is 90 days; a reminder that starts at 60 could never appear before it.
        var refused = test.Settings.SetMany(
            new Dictionary<string, object?> { ["supplier.returnAlertDays"] = 60 }, TestData.Owner);

        Assert.False(refused.Ok);
        Assert.Contains("earlier", refused.Error!, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(180, test.Settings.GetInt("supplier.returnAlertDays", 0));

        var zero = test.Settings.SetMany(
            new Dictionary<string, object?> { ["supplier.returnCutoffDays"] = 0 }, TestData.Owner);

        Assert.False(zero.Ok);
    }

    [Fact]
    public void TheTopBar_SaysHowManyProductsHaveBatchesNearTheCutoff()
    {
        using var test = new TestDatabase();
        BatchExpiringIn(test, TestData.AddProduct(test, batchQty: 12), 150);
        BatchExpiringIn(test, TestData.AddProduct(test, batchQty: 8), 120);

        var report = Alerts(test).Report();

        Assert.Equal(2, report.CutoffCount);
        Assert.Contains("product(s) with batches near the supplier return cutoff", report.SummaryText);
    }
}
