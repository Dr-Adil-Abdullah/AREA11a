using System.Linq;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// D-126 / حصہ ۶ — the owner's four palettes × Light/Dark are the whole appearance surface.
/// These tests pin: the registry is exactly eight known choices, Dogwood is the current release
/// colour/wordmark, legacy Poppy settings keep their mode without a read-side rewrite, junk in the DB
/// falls back safely, and every painted text/background pair clears WCAG AA (4.5:1).
/// </summary>
public sealed class AppThemeTests
{
    private static readonly User Owner = new() { Id = 1, Name = "Owner", Role = "owner" };

    [Fact]
    public void RegistryHasExactlyEightUniqueCanonicalChoices()
    {
        Assert.Equal(8, AppThemes.All.Count);
        Assert.Equal(8, AppThemes.All.Select(v => v.Key).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(new[] { "dark", "light" }, AppThemes.All.Select(v => v.Mode.ToLowerInvariant()).Distinct().OrderBy(v => v, StringComparer.Ordinal));
        foreach (var variant in AppThemes.All)
        {
            Assert.Equal(variant.Key, variant.Key.ToLowerInvariant());
            Assert.EndsWith("-" + variant.Mode.ToLowerInvariant(), variant.Key, StringComparison.Ordinal);
            Assert.StartsWith(variant.PaletteId + "-", variant.Key, StringComparison.Ordinal);
            Assert.True(AppThemes.IsKnownKey(variant.Key));
        }
    }

    [Fact]
    public void DefaultIsDogwoodLightWithTheReleaseBrandHexAndWordmark()
    {
        Assert.Equal("dogwood-light", AppThemes.DefaultKey);
        Assert.Equal(AppThemes.DefaultKey, AppThemes.Default.Key);
        Assert.Equal("#6C3483", AppThemes.Default.Colors.Brand);
        Assert.Equal("#6C3483", BuildInfo.BrandHex);
        Assert.Equal("#4C225E", AppThemes.Default.Colors.BrandDark);
        Assert.Equal("#F3EBF6", AppThemes.Default.Colors.BrandSoft);
        Assert.Equal("Area11 Dogwood", BuildInfo.WindowTitle);
        Assert.Equal("Area11 Dogwood - Dashboard", BuildInfo.DashboardAutomationName);
    }

    [Fact]
    public void NormalizeMissingMeansFreshInstallAndNeverThrows()
    {
        foreach (var raw in new[] { null, string.Empty, "   ", "\"\"", "null" })
        {
            var variant = AppThemes.Normalize(raw, out var warning);
            Assert.Equal(AppThemes.DefaultKey, variant.Key);
            Assert.Null(warning);
        }
    }

    [Fact]
    public void NormalizeJunkFallsBackToDefaultWithAWarning()
    {
        foreach (var raw in new[] { "banana", "\"marigold\"", "Marigold", "poppy-light-extra", "\"-\"", "{}" })
        {
            var variant = AppThemes.Normalize(raw, out var warning);
            Assert.Equal(AppThemes.DefaultKey, variant.Key);
            Assert.NotNull(warning);
        }
    }

    [Fact]
    public void NormalizeTrimsWhitespaceAndJsonQuotesCaseInsensitively()
    {
        Assert.Equal("marigold-dark", AppThemes.Normalize("  \"marigold-dark\" ", out var a).Key);
        Assert.Null(a);
        Assert.Equal("neel-light", AppThemes.Normalize("NEEL-LIGHT", out var b).Key);
        Assert.Null(b);
        Assert.Equal("neem-dark", AppThemes.Normalize("neem-dark", out var c).Key);
        Assert.Null(c);
        Assert.Equal("dogwood-light", AppThemes.Normalize("poppy-light", out var legacyLight).Key);
        Assert.Null(legacyLight);
        Assert.Equal("dogwood-dark", AppThemes.Normalize("poppy-dark", out var legacyDark).Key);
        Assert.Null(legacyDark);
    }

    [Fact]
    public void EveryPairingMeetsWcagAa()
    {
        foreach (var variant in AppThemes.All)
        {
            var c = variant.Colors;
            // White text on the accent buttons (and their hover shade)...
            Assert.True(AppThemes.ContrastRatio("#FFFFFF", c.Brand) >= 4.5d, variant.Key + " Brand vs white");
            Assert.True(AppThemes.ContrastRatio("#FFFFFF", c.BrandDark) >= 4.5d, variant.Key + " BrandDark vs white");
            // ...accent emphasis text on the soft tint (the selected-chip / status-line foreground)...
            Assert.True(AppThemes.ContrastRatio(c.BrandEmphasis, c.BrandSoft) >= 4.5d, variant.Key + " emphasis on soft");
            // ...body text on canvas and surface...
            Assert.True(AppThemes.ContrastRatio(c.Text, c.Canvas) >= 4.5d, variant.Key + " Text on Canvas");
            Assert.True(AppThemes.ContrastRatio(c.Text, c.Surface) >= 4.5d, variant.Key + " Text on Surface");
            // ...secondary text...
            Assert.True(AppThemes.ContrastRatio(c.Muted, c.Canvas) >= 4.5d, variant.Key + " Muted on Canvas");
            Assert.True(AppThemes.ContrastRatio(c.Muted, c.Surface) >= 4.5d, variant.Key + " Muted on Surface");
            // ...grid chrome and selected row...
            Assert.True(AppThemes.ContrastRatio(c.GridHeaderText, c.GridHeader) >= 4.5d, variant.Key + " GridHeader");
            Assert.True(AppThemes.ContrastRatio(c.SelectedRowText, c.SelectedRow) >= 4.5d, variant.Key + " SelectedRow");
            // ...semantic text on its own soft panel...
            Assert.True(AppThemes.ContrastRatio(c.Danger, c.DangerSoft) >= 4.5d, variant.Key + " Danger on DangerSoft");
            Assert.True(AppThemes.ContrastRatio(c.Success, c.SuccessSoft) >= 4.5d, variant.Key + " Success on SuccessSoft");
            Assert.True(AppThemes.ContrastRatio(c.Warning, c.WarningSoft) >= 4.5d, variant.Key + " Warning on WarningSoft");
            // ...rail text...
            Assert.True(AppThemes.ContrastRatio("#E2E8F0", c.Sidebar) >= 4.5d, variant.Key + " rail text");
            Assert.True(AppThemes.ContrastRatio("#94A3B8", c.Sidebar) >= 4.5d, variant.Key + " rail muted");
            // ...the field text sits on the field...
            Assert.True(AppThemes.ContrastRatio(c.Text, c.Field) >= 4.5d, variant.Key + " Text on Field");
        }
    }

    [Fact]
    public void SettingsDefaultsKnowAppearanceThemeAsDogwoodLight()
    {
        using var test = new TestDatabase();
        Assert.Contains("appearance.theme", SettingsService.KnownKeys);
        Assert.Equal("dogwood-light", test.Settings.GetString("appearance.theme"));
    }

    [Fact]
    public void OwnerCanSaveAndReloadATheme()
    {
        using var test = new TestDatabase();
        Assert.True(test.Settings.Set("appearance.theme", "neel-dark", Owner).Ok);
        test.Settings.Reload();
        Assert.Equal("neel-dark", test.Settings.GetString("appearance.theme"));
        Assert.True(test.Settings.Set("appearance.theme", "dogwood-light", Owner).Ok);
        test.Settings.Reload();
        Assert.Equal("dogwood-light", test.Settings.GetString("appearance.theme"));
    }

    [Fact]
    public void ManagerCashierAndStrangerCannotSaveATheme()
    {
        using var test = new TestDatabase();
        var manager = TestData.AddUser(test, "manager");
        Assert.False(test.Settings.Set("appearance.theme", "neem-light", manager).Ok);
        Assert.False(test.Settings.Set("appearance.theme", "neem-light", TestData.Cashier(test)).Ok);
        Assert.Equal("dogwood-light", test.Settings.GetString("appearance.theme"));
    }

    [Fact]
    public void JunkValuesAreRefusedAndTheStoredValueIsPreserved()
    {
        using var test = new TestDatabase();
        Assert.False(test.Settings.Set("appearance.theme", "banana", Owner).Ok);
        Assert.False(test.Settings.Set("appearance.theme", "MARIGOLD-DARK ", Owner).Ok);
        Assert.False(test.Settings.Set("appearance.theme", "popy-light", Owner).Ok);
        Assert.Equal("dogwood-light", test.Settings.GetString("appearance.theme"));
    }

    [Fact]
    public void AppearanceThemeNeverTakesTheUiOnlyPath()
    {
        using var test = new TestDatabase();
        Assert.False(test.Settings.SetUiOnly("appearance.theme", "neem-dark").Ok);
        Assert.Equal("dogwood-light", test.Settings.GetString("appearance.theme"));
    }

    [Fact]
    public void ACorruptStoredThemeReadsAsDefaultWithoutRewritingTheRow()
    {
        using var test = new TestDatabase();
        test.Database.Tx(connection => test.Database.Execute(connection,
            "UPDATE settings SET value='\"banana\"' WHERE key='appearance.theme';"));
        test.Settings.Reload();
        var variant = AppThemes.Normalize(test.Settings.GetString("appearance.theme"), out var warning);
        Assert.Equal(AppThemes.DefaultKey, variant.Key);
        Assert.NotNull(warning);
        Assert.Equal("banana", test.Settings.GetString("appearance.theme"));
    }

    [Fact]
    public void ABareCorruptJsonStringStillReadsAsDefaultAndKeepsTheRow()
    {
        using var test = new TestDatabase();
        test.Database.Tx(connection => test.Database.Execute(connection,
            "UPDATE settings SET value='banana' WHERE key='appearance.theme';"));
        test.Settings.Reload();
        var variant = AppThemes.Normalize(test.Settings.GetString("appearance.theme"), out var warning);
        Assert.Equal(AppThemes.DefaultKey, variant.Key);
        Assert.NotNull(warning);
        Assert.Equal("banana", test.Settings.GetString("appearance.theme"));
    }
}
