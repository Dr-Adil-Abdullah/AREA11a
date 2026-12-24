using System.Linq;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// D-126 / حصہ ۶ — the Settings UI exposes one custom Brand/Accent colour; legacy Light/Dark theme
/// values remain readable for compatibility. These tests pin the old registry, safe custom shades,
/// owner-only persistence, read-only recovery from corrupt values, and WCAG AA contrast.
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
    public void DefaultIsChaiNaanLightWithTheReleaseBrandHexAndWordmark()
    {
        Assert.Equal("chai-naan-light", AppThemes.DefaultKey);
        Assert.Equal(AppThemes.DefaultKey, AppThemes.Default.Key);
        Assert.Equal("#9A3412", AppThemes.Default.Colors.Brand);
        Assert.Equal("#9A3412", BuildInfo.BrandHex);
        Assert.Equal(7.31d, AppThemes.ContrastRatio("#FFFFFF", BuildInfo.BrandHex), 2);
        Assert.Equal("#7C2D12", AppThemes.Default.Colors.BrandDark);
        Assert.Equal("#FFEDD5", AppThemes.Default.Colors.BrandSoft);
        Assert.Equal("Chai Naan POS", BuildInfo.WindowTitle);
        Assert.Equal("Chai Naan POS - Dashboard", BuildInfo.DashboardAutomationName);
        Assert.Equal("POS Version 15 — Chai Naan", BuildInfo.Label);
        Assert.Equal("POS Version 15 — Chai Naan (2026-12-18)", BuildInfo.FullLabel);
        Assert.Equal("15", BuildInfo.Version);
        Assert.Equal(AppThemes.Default, AppThemes.WithAccent(AppThemes.Default, AppThemes.DefaultAccentHex));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Area11 Lagoon")]
    [InlineData("FloraPOS")]
    [InlineData("Black Rose POS")]
    [InlineData("White Rose POS")]
    [InlineData("Black Window POS")]
    public void OldShippedAppNameResolvesToChaiNaanWithoutChangingCustomAliases(string? savedName)
    {
        Assert.Equal("Chai Naan POS", BuildInfo.ResolveAppDisplayName(savedName));
        Assert.Equal("Chai Naan POS", BuildInfo.ResolveAppDisplayName("Jasmine POS"));
        // OLD-HISTORY shipped-name compatibility case; not a current identity assertion.
        Assert.Equal("Chai Naan POS", BuildInfo.ResolveAppDisplayName("Green Mango POS"));
        Assert.Equal("Chai Naan POS", BuildInfo.ResolveAppDisplayName("Open Window POS"));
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
        // OLD-HISTORY compatibility cases: previous saved keys remain readable without a rewrite.
        Assert.Equal("chai-naan-light", AppThemes.Normalize("black-window-light", out var legacyBlackWindowLight).Key);
        Assert.Equal("chai-naan-dark", AppThemes.Normalize("black-window-dark", out var legacyBlackWindowDark).Key);
        Assert.Null(legacyBlackWindowLight);
        Assert.Null(legacyBlackWindowDark);
        Assert.Equal("chai-naan-light", AppThemes.Normalize("green-mango-light", out var legacyPreviousLight).Key);
        Assert.Equal("chai-naan-dark", AppThemes.Normalize("green-mango-dark", out var legacyPreviousDark).Key);
        Assert.Equal("chai-naan-light", AppThemes.Normalize("open-window-light", out var legacyOpenWindowLight).Key);
        Assert.Equal("chai-naan-dark", AppThemes.Normalize("open-window-dark", out var legacyOpenWindowDark).Key);
        Assert.Null(legacyOpenWindowLight);
        Assert.Null(legacyOpenWindowDark);
        Assert.Null(legacyPreviousLight);
        Assert.Null(legacyPreviousDark);
        Assert.Equal("chai-naan-light", AppThemes.Normalize("black-rose-light", out var legacyBlackRoseLight).Key);
        Assert.Equal("chai-naan-light", AppThemes.Normalize("white-rose-light", out var legacyWhiteRoseLight).Key);
        Assert.Null(legacyWhiteRoseLight);
        Assert.Null(legacyBlackRoseLight);
        Assert.Equal("chai-naan-dark", AppThemes.Normalize("black-rose-dark", out var legacyBlackRoseDark).Key);
        Assert.Equal("chai-naan-dark", AppThemes.Normalize("white-rose-dark", out var legacyWhiteRoseDark).Key);
        Assert.Null(legacyWhiteRoseDark);
        Assert.Null(legacyBlackRoseDark);
        Assert.Equal("chai-naan-light", AppThemes.Normalize("jasmine-light", out var legacyJasmineLight).Key);
        Assert.Null(legacyJasmineLight);
        Assert.Equal("chai-naan-light", AppThemes.Normalize("lagoon-light", out var legacyLagoonLight).Key);
        Assert.Null(legacyLagoonLight);
        Assert.Equal("chai-naan-dark", AppThemes.Normalize("jasmine-dark", out var legacyJasmineDark).Key);
        Assert.Null(legacyJasmineDark);
        Assert.Equal("chai-naan-dark", AppThemes.Normalize("lagoon-dark", out var legacyLagoonDark).Key);
        Assert.Null(legacyLagoonDark);
        Assert.Equal("chai-naan-light", AppThemes.Normalize("poppy-light", out var legacyPoppyLight).Key);
        Assert.Null(legacyPoppyLight);
        Assert.Equal("chai-naan-dark", AppThemes.Normalize("poppy-dark", out var legacyPoppyDark).Key);
        Assert.Null(legacyPoppyDark);
        Assert.Equal("chai-naan-light", AppThemes.Normalize("dogwood-light", out var legacyDogwoodLight).Key);
        Assert.Null(legacyDogwoodLight);
        Assert.Equal("chai-naan-dark", AppThemes.Normalize("dogwood-dark", out var legacyDogwoodDark).Key);
        Assert.Null(legacyDogwoodDark);
        Assert.Equal("chai-naan-light", AppThemes.Normalize("sodalite-light", out var legacySodaliteLight).Key);
        Assert.Null(legacySodaliteLight);
        Assert.Equal("chai-naan-dark", AppThemes.Normalize("sodalite-dark", out var legacySodaliteDark).Key);
        Assert.Null(legacySodaliteDark);
        Assert.Equal("chai-naan-light", AppThemes.Normalize("flora-light", out var legacyFloraLight).Key);
        Assert.Null(legacyFloraLight);
        Assert.Equal("chai-naan-dark", AppThemes.Normalize("flora-dark", out var legacyFloraDark).Key);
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
    public void CustomAccentDerivesContrastSafeShadesWithoutChangingSemanticOrNeutralColours()
    {
        foreach (var key in new[] { "chai-naan-light", "chai-naan-dark" })
        {
            var original = AppThemes.Find(key)!;
            var custom = AppThemes.WithAccent(original, "#FFFF00");
            var colors = custom.Colors;

            Assert.Equal(original.Colors.Canvas, colors.Canvas);
            Assert.Equal(original.Colors.Surface, colors.Surface);
            Assert.Equal(original.Colors.Danger, colors.Danger);
            Assert.Equal(original.Colors.DangerSoft, colors.DangerSoft);
            Assert.Equal(original.Colors.Success, colors.Success);
            Assert.Equal(original.Colors.SuccessSoft, colors.SuccessSoft);
            Assert.Equal(original.Colors.Warning, colors.Warning);
            Assert.Equal(original.Colors.WarningSoft, colors.WarningSoft);
            Assert.True(AppThemes.ContrastRatio("#FFFFFF", colors.Brand) >= 4.5d);
            Assert.True(AppThemes.ContrastRatio("#FFFFFF", colors.BrandDark) >= 4.5d);
            Assert.True(AppThemes.ContrastRatio(colors.BrandEmphasis, colors.BrandSoft) >= 4.5d);
            Assert.True(AppThemes.ContrastRatio(colors.SelectedRowText, colors.SelectedRow) >= 4.5d);
            Assert.NotEqual("#FFFF00", colors.Brand); // bright user input is safely darkened for white button text.
        }
    }

    [Fact]
    public void AccentHexNormalizesSixDigitsAndRejectsInvalidInput()
    {
        Assert.True(AppThemes.TryNormalizeAccent("  #a1B2c3  ", out var normalized));
        Assert.Equal("#A1B2C3", normalized);
        Assert.True(AppThemes.TryNormalizeAccent("abcdef", out normalized));
        Assert.Equal("#ABCDEF", normalized);
        Assert.False(AppThemes.TryNormalizeAccent("#12345", out _));
        Assert.False(AppThemes.TryNormalizeAccent("#12345G", out _));
        Assert.False(AppThemes.TryNormalizeAccent("transparent", out _));
    }

    [Fact]
    public void SettingsDefaultsKnowAppearanceThemeAsChaiNaanLight()
    {
        using var test = new TestDatabase();
        Assert.Contains("appearance.theme", SettingsService.KnownKeys);
        Assert.Equal("chai-naan-light", test.Settings.GetString("appearance.theme"));
        Assert.Contains(AppThemes.AccentKey, SettingsService.KnownKeys);
        Assert.Equal(AppThemes.DefaultAccentHex, test.Settings.GetString(AppThemes.AccentKey));
    }

    [Fact]
    public void OwnerCanSaveAndReloadATheme()
    {
        using var test = new TestDatabase();
        Assert.True(test.Settings.Set("appearance.theme", "neel-dark", Owner).Ok);
        test.Settings.Reload();
        Assert.Equal("neel-dark", test.Settings.GetString("appearance.theme"));
        Assert.True(test.Settings.Set("appearance.theme", "chai-naan-light", Owner).Ok);
        test.Settings.Reload();
        Assert.Equal("chai-naan-light", test.Settings.GetString("appearance.theme"));

        // A shipped White Rose dark choice is presented as Chai Naan Dark, but reading it never rewrites the DB.
        test.Database.Tx(connection => test.Database.Execute(connection,
            "UPDATE settings SET value='\"white-rose-dark\"' WHERE key='appearance.theme';"));
        test.Settings.Reload();
        var legacy = AppThemes.Normalize(test.Settings.GetString("appearance.theme"), out var warning);
        Assert.Equal("chai-naan-dark", legacy.Key);
        Assert.Null(warning);
        Assert.Equal("white-rose-dark", test.Settings.GetString("appearance.theme"));
    }

    [Fact]
    public void OwnerCanSaveAndReloadCanonicalCustomAccent()
    {
        using var test = new TestDatabase();

        Assert.True(test.Settings.Set(AppThemes.AccentKey, "#ff8800", Owner).Ok);
        test.Settings.Reload();
        Assert.Equal("#FF8800", test.Settings.GetString(AppThemes.AccentKey));
        Assert.True(test.Settings.Set(AppThemes.AccentKey, AppThemes.DefaultAccentHex, Owner).Ok);
        test.Settings.Reload();
        Assert.Equal(AppThemes.DefaultAccentHex, test.Settings.GetString(AppThemes.AccentKey));
    }

    [Fact]
    public void ManagerCashierAndStrangerCannotSaveATheme()
    {
        using var test = new TestDatabase();
        var manager = TestData.AddUser(test, "manager");
        Assert.False(test.Settings.Set("appearance.theme", "neem-light", manager).Ok);
        Assert.False(test.Settings.Set("appearance.theme", "neem-light", TestData.Cashier(test)).Ok);
        Assert.False(test.Settings.Set(AppThemes.AccentKey, "#2255AA", manager).Ok);
        Assert.False(test.Settings.Set(AppThemes.AccentKey, "#2255AA", TestData.Cashier(test)).Ok);
        Assert.Equal("chai-naan-light", test.Settings.GetString("appearance.theme"));
        Assert.Equal(AppThemes.DefaultAccentHex, test.Settings.GetString(AppThemes.AccentKey));
    }

    [Fact]
    public void JunkValuesAreRefusedAndTheStoredValueIsPreserved()
    {
        using var test = new TestDatabase();
        Assert.False(test.Settings.Set("appearance.theme", "banana", Owner).Ok);
        Assert.False(test.Settings.Set("appearance.theme", "MARIGOLD-DARK ", Owner).Ok);
        Assert.False(test.Settings.Set("appearance.theme", "popy-light", Owner).Ok);
        Assert.False(test.Settings.Set(AppThemes.AccentKey, "#12GG00", Owner).Ok);
        Assert.Equal("chai-naan-light", test.Settings.GetString("appearance.theme"));
        Assert.Equal(AppThemes.DefaultAccentHex, test.Settings.GetString(AppThemes.AccentKey));
    }

    [Fact]
    public void AppearanceThemeNeverTakesTheUiOnlyPath()
    {
        using var test = new TestDatabase();
        Assert.False(test.Settings.SetUiOnly("appearance.theme", "neem-dark").Ok);
        Assert.False(test.Settings.SetUiOnly(AppThemes.AccentKey, "#2255AA").Ok);
        Assert.Equal("chai-naan-light", test.Settings.GetString("appearance.theme"));
        Assert.Equal(AppThemes.DefaultAccentHex, test.Settings.GetString(AppThemes.AccentKey));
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

    [Fact]
    public void LegacyShippedAccentsReadAsWarmChaiWithoutRewritingTheRow()
    {
        using var test = new TestDatabase();
        foreach (var legacyHex in new[] { "#0369A1", "#BE185D" })
        {
            test.Database.Tx(connection => test.Database.Execute(connection,
                "UPDATE settings SET value=@value WHERE key=@key;",
                new { value = "\"" + legacyHex + "\"", key = AppThemes.AccentKey }));
            test.Settings.Reload();

            var accent = AppThemes.NormalizeAccent(test.Settings.GetString(AppThemes.AccentKey), out var warning);

            Assert.Equal(AppThemes.DefaultAccentHex, accent);
            Assert.Null(warning);
            Assert.Equal(legacyHex, test.Settings.GetString(AppThemes.AccentKey));
        }
        Assert.Equal("#FF8800", AppThemes.NormalizeAccent("#ff8800", out var customWarning));
        Assert.Null(customWarning);
    }

    [Fact]
    public void ACorruptAccentReadsAsDefaultWithoutRewritingTheRow()
    {
        using var test = new TestDatabase();
        test.Database.Tx(connection => test.Database.Execute(connection,
            "UPDATE settings SET value='\"#12GG00\"' WHERE key=@key;", new { key = AppThemes.AccentKey }));
        test.Settings.Reload();

        var accent = AppThemes.NormalizeAccent(test.Settings.GetString(AppThemes.AccentKey), out var warning);

        Assert.Equal(AppThemes.DefaultAccentHex, accent);
        Assert.NotNull(warning);
        Assert.Equal("#12GG00", test.Settings.GetString(AppThemes.AccentKey));
    }
}
