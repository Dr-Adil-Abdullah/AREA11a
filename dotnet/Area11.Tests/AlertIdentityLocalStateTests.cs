using System.Globalization;
using System.IO;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

public sealed class AlertIdentityLocalStateTests
{
    [Fact]
    public void StockIdentity_IsTypeAndProduct_NotRecordCount()
    {
        Assert.Equal("lowstock:12", AlertIdentityKeys.StockProduct("lowstock", 12));
        Assert.Equal("lowstock:12", AlertIdentityKeys.StockProduct("lowstock", 12));
        Assert.NotEqual(AlertIdentityKeys.StockProduct("lowstock", 12),
            AlertIdentityKeys.StockProduct("quarantine", 12));
        Assert.NotEqual(AlertIdentityKeys.StockProduct("lowstock", 12),
            AlertIdentityKeys.StockProduct("lowstock", 13));
    }

    [Fact]
    public void StockGroupCount_IsDistinctTypeAndProductKeys_NotUnderlyingRecordCount()
    {
        var records = new[]
        {
            (Type: "quarantine", ProductId: 12),
            (Type: "quarantine", ProductId: 12),
            (Type: "quarantine", ProductId: 12),
            (Type: "lowstock", ProductId: 12),
            (Type: "quarantine", ProductId: 13)
        };

        var itemCount = records
            .Select(record => AlertIdentityKeys.StockProduct(record.Type, record.ProductId))
            .Distinct(StringComparer.Ordinal)
            .Count();

        Assert.Equal(3, itemCount);
    }

    [Fact]
    public void ExpiryIdentity_IsTypeAndProduct_AndNearOrExpiredRemainSeparate()
    {
        var expired = AlertIdentityKeys.ExpiryProduct("expired", 12);
        var near = AlertIdentityKeys.ExpiryProduct("expiry_soon", 12);

        Assert.Equal("expired:12", expired);
        Assert.Equal("expiry_soon:12", near);
        Assert.NotEqual(expired, near);
        Assert.Equal(expired, AlertIdentityKeys.ExpiryProduct("expired", 12));
        Assert.NotEqual(expired, AlertIdentityKeys.ExpiryProduct("expired", 13));
        Assert.Equal("expiry:12", AlertIdentityKeys.LegacyExpiryFamilyProduct(12));
        Assert.NotEqual(expired, AlertIdentityKeys.StockProduct("lowstock", 12));
    }

    [Theory]
    [InlineData("expired")]
    [InlineData("expiry_soon")]
    [InlineData("expiry")]
    public void ExpiryStatesCannotAccidentallyUseASeparateGenericStockIdentity(string type)
    {
        Assert.Throws<ArgumentException>(() => AlertIdentityKeys.StockProduct(type, 12));
    }

    [Fact]
    public void IdentityBuilders_RejectMissingProductsAndNonCanonicalTypes()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => AlertIdentityKeys.StockProduct("lowstock", 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => AlertIdentityKeys.ExpiryProduct("expired", -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => AlertIdentityKeys.ExpiryProduct("expiry_soon", 0));
        Assert.Throws<ArgumentException>(() => AlertIdentityKeys.ExpiryProduct("lowstock", 12));
        Assert.Throws<ArgumentException>(() => AlertIdentityKeys.StockProduct("LowStock", 12));
        Assert.Throws<ArgumentException>(() => AlertIdentityKeys.StockProduct("low:stock", 12));
        Assert.Throws<ArgumentException>(() => AlertIdentityKeys.StockProduct("provisional", 12));
        var supplierProduct = AlertIdentityKeys.StockProduct("supplier_cutoff", 12);
        Assert.Equal("supplier_cutoff:product:12", supplierProduct);
        Assert.NotEqual("supplier_cutoff:12", supplierProduct); // legacy supplier batch key
        Assert.Equal("stock_mismatch:12", AlertIdentityKeys.StockProduct("stock_mismatch", 12));
    }

    [Fact]
    public void ReadAndSnoozePersistIndependentlyAcrossLocalStoreReopen()
    {
        var folder = NewFolder();
        var path = Path.Combine(folder, AlertLocalStateStore.FileName);
        var now = new DateTime(2030, 1, 1, 12, 30, 0);
        var key = AlertIdentityKeys.ExpiryProduct("expiry_soon", 44);

        try
        {
            var first = new AlertLocalStateStore(path, () => now);
            first.MarkRead(key);
            first.SetSnoozeUntil(key, now.AddDays(5));

            var beforeRestart = first.Get(key);
            Assert.NotNull(beforeRestart);
            Assert.True(beforeRestart!.IsRead);
            Assert.Equal(now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), beforeRestart.ReadAt);
            Assert.Equal(now.AddDays(5).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), beforeRestart.SnoozeUntil);

            var reopened = new AlertLocalStateStore(path, () => now);
            var afterRestart = reopened.Get(key);
            Assert.NotNull(afterRestart);
            Assert.True(afterRestart!.IsRead);
            Assert.Equal(beforeRestart.ReadAt, afterRestart.ReadAt);
            Assert.Equal(beforeRestart.SnoozeUntil, afterRestart.SnoozeUntil);

            // Clearing notification snooze leaves the independent read state intact.
            reopened.SetSnoozeUntil(key, null);
            var afterClear = reopened.Get(key);
            Assert.NotNull(afterClear);
            Assert.True(afterClear!.IsRead);
            Assert.Null(afterClear.SnoozeUntil);
        }
        finally
        {
            TryDelete(folder);
        }
    }

    [Fact]
    public void TwoLocalFilesKeepTheSameAlertIdentitySeparate()
    {
        var folder = NewFolder();
        var firstPath = Path.Combine(folder, "counter-one.db");
        var secondPath = Path.Combine(folder, "counter-two.db");
        var now = new DateTime(2030, 1, 1, 12, 30, 0);
        const string key = "expiry_soon:44";

        try
        {
            var firstCounter = new AlertLocalStateStore(firstPath, () => now);
            var secondCounter = new AlertLocalStateStore(secondPath, () => now);

            firstCounter.MarkRead(key);
            firstCounter.SetSnoozeUntil(key, now.AddDays(5));
            Assert.Null(secondCounter.Get(key));

            secondCounter.SetSnoozeUntil(key, now.AddDays(1));
            var firstState = firstCounter.Get(key);
            var secondState = secondCounter.Get(key);

            Assert.NotNull(firstState);
            Assert.True(firstState!.IsRead);
            Assert.Equal(now.AddDays(5).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), firstState.SnoozeUntil);
            Assert.NotNull(secondState);
            Assert.False(secondState!.IsRead);
            Assert.Equal(now.AddDays(1).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), secondState.SnoozeUntil);
        }
        finally
        {
            TryDelete(folder);
        }
    }

    [Fact]
    public void SnoozeStateRequiresAFutureTime()
    {
        var folder = NewFolder();
        var now = new DateTime(2030, 1, 1, 12, 30, 0);

        try
        {
            var store = new AlertLocalStateStore(Path.Combine(folder, AlertLocalStateStore.FileName), () => now);
            Assert.Throws<ArgumentOutOfRangeException>(() => store.SetSnoozeUntil("lowstock:12", now));
        }
        finally
        {
            TryDelete(folder);
        }
    }

    [Fact]
    public void LocalStateDatabaseIsOutsideTheShopDatabaseAndCloudTableList()
    {
        using var shop = new TestDatabase();
        var folder = NewFolder();
        var localPath = Path.Combine(folder, AlertLocalStateStore.FileName);

        try
        {
            var store = new AlertLocalStateStore(localPath, () => new DateTime(2030, 1, 1));
            store.MarkRead("expiry:12");

            Assert.NotEqual(Path.GetFullPath(shop.Database.FilePath), Path.GetFullPath(localPath));
            Assert.DoesNotContain(AlertLocalStateStore.TableName, SyncTables.Order);

            using var shopConnection = shop.Database.Open();
            var tableInShopDatabase = Convert.ToInt64(shop.Database.Scalar(shopConnection, @"
SELECT COUNT(1) FROM sqlite_master WHERE type = 'table' AND name = @name;",
                new { name = AlertLocalStateStore.TableName }) ?? 0L);
            Assert.Equal(0L, tableInShopDatabase);
        }
        finally
        {
            TryDelete(folder);
        }
    }

    [Fact]
    public void DefaultStatePathIsProfileLocal_NotTheConfigurableShopDatabasePath()
    {
        var localRoot = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        var stateFile = Path.GetFullPath(AppPaths.LocalAlertStateDatabaseFile);
        var relative = Path.GetRelativePath(localRoot, stateFile);

        Assert.False(Path.IsPathRooted(relative));
        Assert.DoesNotContain("..", relative.Split(Path.DirectorySeparatorChar));
        Assert.True(stateFile.EndsWith(AlertLocalStateStore.FileName, StringComparison.OrdinalIgnoreCase));
    }

    private static string NewFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "area11-alert-local-state-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static void TryDelete(string folder)
    {
        try { Directory.Delete(folder, recursive: true); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
    }
}
