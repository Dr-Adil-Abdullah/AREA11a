using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// Settings are the shop's rules, so a wrong number here is worse than a wrong click: three copies
/// of every bill, or a 5% cashier limit above the manager's, would quietly cost money. These tests
/// pin the guards that live in <see cref="SettingsService"/> (the screen is only one doorway) and the
/// printing defaults the owner agreed to (D-26).
/// </summary>
public sealed class SettingsTests
{
    private static readonly User Owner = new() { Id = 1, Name = "Owner", Role = "owner" };

    [Fact]
    public void ProductPhotoSizeAcceptsOnlyMediumAndLargeAndRequiresSettingsPermission()
    {
        using var test = new TestDatabase();
        Assert.Equal("medium", test.Settings.GetString("appearance.productPhotoSize"));
        Assert.False(test.Settings.Set("appearance.productPhotoSize", "huge", Owner).Ok);
        Assert.Equal("medium", test.Settings.GetString("appearance.productPhotoSize"));
        Assert.False(test.Settings.Set("appearance.productPhotoSize", "large", TestData.Cashier(test)).Ok);
        Assert.True(test.Settings.Set("appearance.productPhotoSize", "large", Owner).Ok);
        test.Settings.Reload();
        Assert.Equal("large", test.Settings.GetString("appearance.productPhotoSize"));
        Assert.True(test.Settings.Set("appearance.productPhotoSize", "medium", Owner).Ok);
    }

    [Fact]
    public void IconSettingRequiresOwnerAndGeneratedSafeFileName()
    {
        using var test = new TestDatabase();
        var safe = "area11-icon-" + Guid.NewGuid().ToString("N") + ".ico";
        var manager = TestData.AddUser(test, "manager");
        Assert.False(test.Settings.Set("appearance.iconFileName", safe, manager).Ok);
        Assert.False(test.Settings.Set("appearance.iconFileName", "../other.ico", Owner).Ok);
        Assert.False(test.Settings.SetUiOnly("appearance.iconFileName", safe).Ok);
        Assert.False(test.Settings.SetUiOnly("appearance.productPhotoSize", "large").Ok);
        Assert.True(test.Settings.Set("appearance.iconFileName", safe, Owner).Ok);
        Assert.Equal(safe, test.Settings.GetString("appearance.iconFileName"));
        Assert.True(test.Settings.Set("appearance.iconFileName", "", Owner).Ok);
    }

    [Fact]
    public void AppNameRequiresOwnerAndOneToFortyLetters()
    {
        using var test = new TestDatabase();
        Assert.Equal("Black Window POS", test.Settings.GetString("brand.appName"));
        Assert.False(test.Settings.Set("brand.appName", "MediCare", TestData.Cashier(test)).Ok);
        Assert.False(test.Settings.Set("brand.appName", "   ", Owner).Ok);
        Assert.False(test.Settings.Set("brand.appName", new string('A', 41), Owner).Ok);
        Assert.False(test.Settings.SetUiOnly("brand.appName", "MediCare").Ok);
        Assert.True(test.Settings.Set("brand.appName", "MediCare", Owner).Ok);
        test.Settings.EnsureDefaults();
        test.Settings.Reload();
        Assert.Equal("MediCare", test.Settings.GetString("brand.appName"));
    }

    [Fact]
    public void BothPaperWidths_AreAccepted()
    {
        using var test = new TestDatabase();

        Assert.True(test.Settings.Set("printer.width", 58, Owner).Ok);

        var eighty = test.Settings.Set("printer.width", 80, Owner);
        Assert.True(eighty.Ok, eighty.Error);
        Assert.Equal(80, test.Settings.GetInt("printer.width"));
    }

    [Theory]
    [InlineData(57)]
    [InlineData(76)]
    [InlineData(0)]
    public void AnotherPaperWidth_IsRefused(int millimetres)
    {
        using var test = new TestDatabase();

        var result = test.Settings.Set("printer.width", millimetres, Owner);

        Assert.False(result.Ok);
        Assert.Equal(58, test.Settings.GetInt("printer.width"));   // the old value survives
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(0, false)]
    [InlineData(4, false)]
    public void Copies_AreOneTwoOrThree(int copies, bool accepted)
    {
        using var test = new TestDatabase();

        var result = test.Settings.Set("printer.copies", copies, Owner);

        Assert.Equal(accepted, result.Ok);
        Assert.Equal(accepted ? copies : 1, test.Settings.GetInt("printer.copies"));
    }

    [Fact]
    public void DiscountLimit_StaysBetweenZeroAndHundred()
    {
        using var test = new TestDatabase();

        Assert.False(test.Settings.Set("discount.maxPercentManager", 101, Owner).Ok);
        Assert.False(test.Settings.Set("discount.maxPercentManager", -1, Owner).Ok);
        Assert.True(test.Settings.Set("discount.maxPercentManager", 25, Owner).Ok);
    }

    [Fact]
    public void CashierLimit_CannotBeHigherThanTheManager()
    {
        using var test = new TestDatabase();

        var result = test.Settings.Set("discount.maxPercentCashier", 40, Owner);

        Assert.False(result.Ok);
        Assert.NotNull(result.Error);
        Assert.Equal(5, test.Settings.GetInt("discount.maxPercentCashier"));
    }

    [Fact]
    public void ReturnAndNoBillRefundSettings_ExposeCurrentDefaultsAndRejectInvalidValues()
    {
        using var test = new TestDatabase();

        Assert.Equal(0, test.Settings.GetInt("returns.maxDays", -1));
        Assert.Equal(5000d, test.Settings.GetDouble("returns.prMaxPerReturnRupees"));
        Assert.Equal(20000d, test.Settings.GetDouble("returns.prDailyPerCashierRupees"));
        Assert.Equal(7, test.Settings.GetInt("returns.prSameCustomerDays", -1));

        Assert.False(test.Settings.Set("returns.maxDays", -1, Owner).Ok);
        Assert.False(test.Settings.Set("returns.maxDays", 7.5, Owner).Ok);
        Assert.True(test.Settings.Set("returns.maxDays", 7, Owner).Ok);
        Assert.Equal(7, test.Settings.GetInt("returns.maxDays"));

        Assert.False(test.Settings.Set("returns.prMaxPerReturnRupees", -1, Owner).Ok);
        Assert.False(test.Settings.Set("returns.prMaxPerReturnRupees", 5.555, Owner).Ok);
        Assert.True(test.Settings.Set("returns.prMaxPerReturnRupees", 5000.25m, Owner).Ok);
        Assert.Equal(5000.25d, test.Settings.GetDouble("returns.prMaxPerReturnRupees"));

        Assert.False(test.Settings.Set("returns.prDailyPerCashierRupees", 20_000.001m, Owner).Ok);
        Assert.True(test.Settings.Set("returns.prDailyPerCashierRupees", 0, Owner).Ok);
        Assert.Equal(0d, test.Settings.GetDouble("returns.prDailyPerCashierRupees"));

        Assert.False(test.Settings.Set("returns.prSameCustomerDays", -1, Owner).Ok);
        Assert.False(test.Settings.Set("returns.prSameCustomerDays", 7.5, Owner).Ok);
        Assert.True(test.Settings.Set("returns.prSameCustomerDays", 0, Owner).Ok);
        Assert.Equal(0, test.Settings.GetInt("returns.prSameCustomerDays"));
    }

    [Fact]
    public void CustomerAndSupplierAdvanceSettingsHaveIndependentSwitchesAndCaps()
    {
        using var test = new TestDatabase();

        Assert.True(test.Settings.GetBool("advance.customer.enabled", false));
        Assert.True(test.Settings.GetBool("advance.supplier.enabled", false));
        Assert.Equal(5000d, test.Settings.GetDouble("advance.customer.maxRupees"));
        Assert.Equal(5000d, test.Settings.GetDouble("advance.supplier.maxRupees"));

        Assert.False(test.Settings.Set("advance.customer.maxRupees", -1, Owner).Ok);
        Assert.False(test.Settings.Set("advance.customer.maxRupees", 1.001m, Owner).Ok);
        Assert.False(test.Settings.Set("advance.supplier.maxRupees", 1_000_000_000_001m, Owner).Ok);
        Assert.False(test.Settings.Set("advance.supplier.enabled", "sometimes", Owner).Ok);

        Assert.True(test.Settings.Set("advance.customer.maxRupees", 2500.25m, Owner).Ok);
        Assert.True(test.Settings.Set("advance.customer.enabled", false, Owner).Ok);
        Assert.True(test.Settings.Set("advance.supplier.enabled", true, Owner).Ok);
        test.Settings.Reload();

        Assert.Equal(2500.25d, test.Settings.GetDouble("advance.customer.maxRupees"));
        Assert.False(test.Settings.GetBool("advance.customer.enabled", true));
        Assert.True(test.Settings.GetBool("advance.supplier.enabled", false));
        Assert.Equal(5000d, test.Settings.GetDouble("advance.supplier.maxRupees"));
    }

    [Fact]
    public void SetMany_IsAllOrNothing()
    {
        using var test = new TestDatabase();
        var before = test.Settings.GetString("store.name");

        var result = test.Settings.SetMany(new Dictionary<string, object?>
        {
            ["store.name"] = "New Name Pharmacy",
            ["store.phone"] = "0300-1234567",
            ["printer.copies"] = 9                // impossible - the whole save must be refused
        }, Owner);

        Assert.False(result.Ok);
        Assert.Equal(before, test.Settings.GetString("store.name"));
        Assert.Equal(string.Empty, test.Settings.GetString("store.phone"));
    }

    [Fact]
    public void AGoodSave_IsKeptAndWrittenToTheAuditLog()
    {
        using var test = new TestDatabase();

        var result = test.Settings.SetMany(new Dictionary<string, object?>
        {
            ["store.name"] = "Al-Shifa Pharmacy",
            ["printer.width"] = 80,
            ["printer.autoPrint"] = false,
            ["sale.successPopup"] = false
        }, Owner);

        Assert.True(result.Ok, result.Error);
        Assert.Equal("Al-Shifa Pharmacy", test.Settings.GetString("store.name"));
        Assert.Equal(80, test.Settings.GetInt("printer.width"));
        Assert.False(test.Settings.GetBool("printer.autoPrint"));
        Assert.False(test.Settings.GetBool("sale.successPopup", true));

        using var connection = test.Database.Open();
        var audits = Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT COUNT(1) FROM audit_logs WHERE action = 'settings_change' AND entity_id = 'printer.width';") ?? 0L);

        Assert.Equal(1L, audits);
    }

    // ---------------------------- Cloud sync (F-48) ----------------------------

    [Fact]
    public void ACloudAddressWithoutHttps_IsRefused()
    {
        using var test = new TestDatabase();

        var refused = test.Settings.Set("sync.url", "abcdxyz.supabase.co", Owner);

        Assert.False(refused.Ok);
        Assert.Contains("https://", refused.Error!);
        Assert.Equal(string.Empty, test.Settings.GetString("sync.url"));
    }

    [Fact]
    public void ACloudAddressWithHttps_IsKept()
    {
        using var test = new TestDatabase();

        var saved = test.Settings.Set("sync.url", "https://abcdxyz.supabase.co", Owner);

        Assert.True(saved.Ok, saved.Error);
        Assert.Equal("https://abcdxyz.supabase.co", test.Settings.GetString("sync.url"));
    }

    [Fact]
    public void AShopIdWithASpace_IsRefusedBecauseItIsAPartOfTheRequest()
    {
        using var test = new TestDatabase();

        var refused = test.Settings.Set("sync.shopId", "shop 1", Owner);

        Assert.False(refused.Ok);
        Assert.Contains("no spaces", refused.Error!);
        Assert.Equal("shop-1", test.Settings.GetString("sync.shopId"));
    }

    [Fact]
    public void ATableNameWithADash_IsRefusedAndTheUnderscoreOneIsKept()
    {
        using var test = new TestDatabase();

        Assert.False(test.Settings.Set("sync.table", "area11-sync", Owner).Ok);
        Assert.Equal("area11_sync", test.Settings.GetString("sync.table"));

        var good = test.Settings.Set("sync.table", "area11_sync", Owner);
        Assert.True(good.Ok, good.Error);
    }

    [Fact]
    public void TheCloudSwitch_StartsOffAndCanBeTurnedOn()
    {
        using var test = new TestDatabase();

        Assert.False(test.Settings.GetBool("sync.enabled"));

        Assert.True(test.Settings.Set("sync.enabled", true, Owner).Ok);
        Assert.True(test.Settings.GetBool("sync.enabled"));
    }

    [Fact]
    public void PrintingDefaults_MatchTheAgreedBehaviour()
    {
        using var test = new TestDatabase();

        Assert.Equal(58, test.Settings.GetInt("printer.width"));       // 58 mm unless changed
        Assert.True(test.Settings.GetBool("printer.autoPrint"));       // auto, until the owner chooses manual
        Assert.True(test.Settings.GetBool("printer.autoCut"));
        Assert.Equal(1, test.Settings.GetInt("printer.copies"));
        Assert.Equal(string.Empty, test.Settings.GetString("printer.name")); // Windows default printer
    }
}
