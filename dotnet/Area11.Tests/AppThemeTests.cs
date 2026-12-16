using System.Linq;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// D-126 / حصہ ۶ — the owner's four palettes × Light/Dark are the whole appearance surface.
/// These tests pin: the registry is exactly eight known choices, Green Mango is the current release
/// colour/wordmark, legacy Lagoon/Sodalite/Poppy/Dogwood settings keep their mode without a read-side rewrite,
/// junk in the DB falls back safely, and every painted text/background pair clears WCAG AA (4.5:1).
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
    public void DefaultIsGreenMangoLightWithTheReleaseBrandHexAndWordmark()
    {
        Assert.Equal("green-mango-light", AppThemes.DefaultKey);
        Assert.Equal(AppThemes.DefaultKey, AppThemes.Default.Key);
        Assert.Equal("#0B5D3B", AppThemes.Default.Colors.Brand);
        Assert.Equal("#0B5D3B", BuildInfo.BrandHex);
        Assert.Equal(7.95d, AppThemes.ContrastRatio("#FFFFFF", BuildInfo.BrandHex), 2);
        Assert.Equal("#073F29", AppThemes.Default.Colors.BrandDark);
        Assert.Equal("#E7F2EB", AppThemes.Default.Colors.BrandSoft);
        Assert.Equal("Green Mango POS", BuildInfo.WindowTitle);
        Assert.Equal("Green Mango POS - Dashboard", BuildInfo.DashboardAutomationName);
        Assert.Equal("POS Version 11 — Green Mango", BuildInfo.Label);
        Assert.Equal("POS Version 11 — Green Mango (2026-11-30)", BuildInfo.FullLabel);
        Assert.Equal("11", BuildInfo.Version);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Area11 Lagoon")]
    [InlineData("FloraPOS")]
    [InlineData("Black Rose POS")]
    [InlineData("White Rose POS")]
    public void OldShippedAppNameResolvesToGreenMangoWithoutChangingCustomAliases(string? savedName)
    {
        Assert.Equal("Green Mango POS", BuildInfo.ResolveAppDisplayName(savedName));
        Assert.Equal("Green Mango POS", BuildInfo.ResolveAppDisplayName("Jasmine POS"));
        Assert.Equal("My Pharmacy", BuildInfo.ResolveAppDisplayName(" My Pharmacy "));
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
        Assert.Equal("green-mango-light", AppThemes.Normalize("black-rose-light", out var legacyBlackRoseLight).Key);
        Assert.Equal("green-mango-light", AppThemes.Normalize("white-rose-light", out var legacyWhiteRoseLight).Key);
        Assert.Null(legacyWhiteRoseLight);
        Assert.Null(legacyBlackRoseLight);
        Assert.Equal("green-mango-dark", AppThemes.Normalize("black-rose-dark", out var legacyBlackRoseDark).Key);
        Assert.Equal("green-mango-dark", AppThemes.Normalize("white-rose-dark", out var legacyWhiteRoseDark).Key);
        Assert.Null(legacyWhiteRoseDark);
        Assert.Null(legacyBlackRoseDark);
        Assert.Equal("green-mango-light", AppThemes.Normalize("jasmine-light", out var legacyJasmineLight).Key);
        Assert.Null(legacyJasmineLight);
        Assert.Equal("green-mango-light", AppThemes.Normalize("lagoon-light", out var legacyLagoonLight).Key);
        Assert.Null(legacyLagoonLight);
        Assert.Equal("green-mango-dark", AppThemes.Normalize("jasmine-dark", out var legacyJasmineDark).Key);
        Assert.Null(legacyJasmineDark);
        Assert.Equal("green-mango-dark", AppThemes.Normalize("lagoon-dark", out var legacyLagoonDark).Key);
        Assert.Null(legacyLagoonDark);
        Assert.Equal("green-mango-light", AppThemes.Normalize("poppy-light", out var legacyPoppyLight).Key);
        Assert.Null(legacyPoppyLight);
        Assert.Equal("green-mango-dark", AppThemes.Normalize("poppy-dark", out var legacyPoppyDark).Key);
        Assert.Null(legacyPoppyDark);
        Assert.Equal("green-mango-light", AppThemes.Normalize("dogwood-light", out var legacyDogwoodLight).Key);
        Assert.Null(legacyDogwoodLight);
        Assert.Equal("green-mango-dark", AppThemes.Normalize("dogwood-dark", out var legacyDogwoodDark).Key);
        Assert.Null(legacyDogwoodDark);
        Assert.Equal("green-mango-light", AppThemes.Normalize("sodalite-light", out var legacySodaliteLight).Key);
        Assert.Null(legacySodaliteLight);
        Assert.Equal("green-mango-dark", AppThemes.Normalize("sodalite-dark", out var legacySodaliteDark).Key);
        Assert.Null(legacySodaliteDark);
        Assert.Equal("green-mango-light", AppThemes.Normalize("flora-light", out var legacyFloraLight).Key);
        Assert.Null(legacyFloraLight);
        Assert.Equal("green-mango-dark", AppThemes.Normalize("flora-dark", out var legacyFloraDark).Key);
        Assert.Null(legacyFloraDark);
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
    public void SettingsDefaultsKnowAppearanceThemeAsGreenMangoLight()
    {
        using var test = new TestDatabase();
        Assert.Contains("appearance.theme", SettingsService.KnownKeys);
        Assert.Equal("green-mango-light", test.Settings.GetString("appearance.theme"));
    }

    [Fact]
    public void OwnerCanSaveAndReloadATheme()
    {
        using var test = new TestDatabase();
        Assert.True(test.Settings.Set("appearance.theme", "neel-dark", Owner).Ok);
        test.Settings.Reload();
        Assert.Equal("neel-dark", test.Settings.GetString("appearance.theme"));
        Assert.True(test.Settings.Set("appearance.theme", "green-mango-light", Owner).Ok);
        test.Settings.Reload();
        Assert.Equal("green-mango-light", test.Settings.GetString("appearance.theme"));

        // A shipped White Rose dark choice is presented as Green Mango Dark, but reading it never rewrites the DB.
        test.Database.Tx(connection => test.Database.Execute(connection,
            "UPDATE settings SET value='\"white-rose-dark\"' WHERE key='appearance.theme';"));
        test.Settings.Reload();
        var legacy = AppThemes.Normalize(test.Settings.GetString("appearance.theme"), out var warning);
        Assert.Equal("green-mango-dark", legacy.Key);
        Assert.Null(warning);
        Assert.Equal("white-rose-dark", test.Settings.GetString("appearance.theme"));
    }

    [Fact]
    public void ManagerCashierAndStrangerCannotSaveATheme()
    {
        using var test = new TestDatabase();
        var manager = TestData.AddUser(test, "manager");
        Assert.False(test.Settings.Set("appearance.theme", "neem-light", manager).Ok);
        Assert.False(test.Settings.Set("appearance.theme", "neem-light", TestData.Cashier(test)).Ok);
        Assert.Equal("green-mango-light", test.Settings.GetString("appearance.theme"));
    }

    [Fact]
    public void JunkValuesAreRefusedAndTheStoredValueIsPreserved()
    {
        using var test = new TestDatabase();
        Assert.False(test.Settings.Set("appearance.theme", "banana", Owner).Ok);
        Assert.False(test.Settings.Set("appearance.theme", "MARIGOLD-DARK ", Owner).Ok);
        Assert.False(test.Settings.Set("appearance.theme", "popy-light", Owner).Ok);
        Assert.Equal("green-mango-light", test.Settings.GetString("appearance.theme"));
    }

    [Fact]
    public void AppearanceThemeNeverTakesTheUiOnlyPath()
    {
        using var test = new TestDatabase();
        Assert.False(test.Settings.SetUiOnly("appearance.theme", "neem-dark").Ok);
        Assert.Equal("green-mango-light", test.Settings.GetString("appearance.theme"));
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
