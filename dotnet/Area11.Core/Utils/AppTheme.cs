using System.Globalization;

namespace Area11.Core.Utils;

/// <summary>
/// D-126 / حصہ ۶ — the ONE safe way to pick the application appearance.
///
/// The old eight preset keys remain readable so existing shops retain their Light/Dark surfaces;
/// Settings now exposes only one custom Brand/Accent colour. Chai Naan Light stays the release
/// default, and old palette names resolve without a database rewrite. Receipts/PDF and the guide's
/// own theme are deliberately outside the custom accent.
///
/// The registry carries the hex colours as plain text so this file stays framework-free (Core has
/// no WPF). The desktop shell applies them by mutating the shared SolidColorBrush instances in
/// Theme.xaml — so every open window, dialog and grid follows the selection instantly.
/// </summary>
public sealed record AppThemeColors(
    string Canvas, string Surface, string Sidebar, string SidebarItem,
    string Text, string Muted, string Line,
    string Brand, string BrandDark, string BrandEmphasis, string BrandSoft,
    string Field, string GridHeader, string GridHeaderText, string GridHover,
    string Danger, string DangerSoft, string Success, string SuccessSoft, string Warning, string WarningSoft,
    string GhostHover, string Scrim,
    string SelectedRow, string SelectedRowText);

/// <summary>One selectable appearance (palette + mode).</summary>
public sealed record AppThemeVariant(
    string Key, string PaletteId, string DisplayName, string Mode, AppThemeColors Colors);

public static class AppThemes
{
    /// <summary>The settings key that stores the choice. Owner-only, audited (the Settings path).</summary>
    public const string ThemeKey = "appearance.theme";

    /// <summary>Stable, owner-only setting for the single custom Brand/Accent colour.</summary>
    public const string AccentKey = "appearance.accentHex";

    public const string DefaultAccentHex = BuildInfo.BrandHex;

    // Earlier shipped accents read as the current default in memory. Saved rows are deliberately
    // not rewritten, and other custom accents remain unchanged.
    private const string LegacyPinkWindowAccentHex = "#BE185D";
    private const string LegacyBlueWindowAccentHex = "#0369A1";

    /// <summary>The shipped default: this release's Chai Naan warm-chai palette in Light mode.</summary>
    public const string DefaultKey = "chai-naan-light";

    // Shared light neutrals (every palette; WCAG AA ≥ 4.5 for all documented pairs).
    private static AppThemeColors Light(AppThemeAccent accent)
    {
        var chaiNaan = accent.PaletteId == "chai-naan";
        return new(
            Canvas: chaiNaan ? "#FFF7ED" : "#F3F5F7", Surface: "#FFFFFF", Sidebar: "#0F172A", SidebarItem: "#1E293B",
            Text: "#111827", Muted: chaiNaan ? "#475569" : "#5F6873", Line: chaiNaan ? "#FED7AA" : "#E5E7EB",
            Brand: accent.Brand, BrandDark: accent.BrandDark, BrandEmphasis: accent.BrandDark, BrandSoft: accent.SoftLight,
            Field: "#FFFFFF", GridHeader: chaiNaan ? "#FFFBEB" : "#F8FAFC", GridHeaderText: "#111827", GridHover: chaiNaan ? "#FFEDD5" : "#EDF0F4",
            Danger: "#B91C1C", DangerSoft: "#FEF2F2", Success: "#047857", SuccessSoft: "#ECFDF5",
            Warning: "#B45309", WarningSoft: "#FFFBEB",
            GhostHover: chaiNaan ? "#FEF3C7" : "#F8FAFC", Scrim: "#B3FFFFFF",
            SelectedRow: accent.SoftLight, SelectedRowText: accent.BrandDark);
    }

    // Shared dark neutrals. The sidebar stays a fixed dark rail in both modes.
    private static AppThemeColors Dark(AppThemeAccent accent) => new(
        Canvas: "#0F172A", Surface: "#1E293B", Sidebar: "#0B1120", SidebarItem: "#263449",
        Text: "#F1F5F9", Muted: "#94A3B8", Line: "#263449",
        Brand: accent.Brand, BrandDark: accent.BrandDark, BrandEmphasis: accent.BrandLight, BrandSoft: accent.SoftDark,
        Field: "#111C30", GridHeader: "#263449", GridHeaderText: "#F1F5F9", GridHover: "#334155",
        Danger: "#F87171", DangerSoft: "#3B1D1D", Success: "#34D399", SuccessSoft: "#122E24",
        Warning: "#FBBF24", WarningSoft: "#33240E",
        GhostHover: "#334155", Scrim: "#B30B1220",
        SelectedRow: accent.Brand, SelectedRowText: "#FFFFFF");

    private sealed record AppThemeAccent(
        string PaletteId, string DisplayName,
        string Brand, string BrandDark, string SoftLight, string BrandLight, string SoftDark);

    private static readonly AppThemeAccent Marigold = new(
        "marigold", "Marigold", "#B45309", "#92400E", "#FBF0DF", "#FCD34D", "#33240E");
    private static readonly AppThemeAccent ChaiNaan = new(
        "chai-naan", "Chai Naan", "#9A3412", "#7C2D12", "#FFEDD5", "#FDBA74", "#431407");
    private static readonly AppThemeAccent Neem = new(
        "neem", "Neem", "#047857", "#065F46", "#E9F6EF", "#6EE7B7", "#122E24");
    private static readonly AppThemeAccent Neel = new(
        "neel", "Neel", "#1D4ED8", "#1E40AF", "#E8EEFD", "#93C5FD", "#16224A");

    private static readonly AppThemeVariant[] Registry =
    {
        new("chai-naan-light", "chai-naan", "Chai Naan — Light", "Light", Light(ChaiNaan)),
        new("chai-naan-dark", "chai-naan", "Chai Naan — Dark", "Dark", Dark(ChaiNaan)),
        new("marigold-light", "marigold", "Marigold — Light", "Light", Light(Marigold)),
        new("marigold-dark", "marigold", "Marigold — Dark", "Dark", Dark(Marigold)),
        new("neem-light", "neem", "Neem — Light", "Light", Light(Neem)),
        new("neem-dark", "neem", "Neem — Dark", "Dark", Dark(Neem)),
        new("neel-light", "neel", "Neel — Light", "Light", Light(Neel)),
        new("neel-dark", "neel", "Neel — Dark", "Dark", Dark(Neel)),
    };

    /// <summary>All eight choices, in display order.</summary>
    public static IReadOnlyList<AppThemeVariant> All => Registry;

    public static AppThemeVariant Default => Registry[0];

    public static AppThemeVariant? Find(string? key) =>
        key is null ? null : Registry.FirstOrDefault(v => string.Equals(v.Key, key, StringComparison.Ordinal));

    public static bool IsKnownKey(string? key) => Find(key) is not null;

    /// <summary>
    /// Normalises whatever the settings row holds (JSON-quoted string, bare string, junk, missing).
    /// Never throws. Missing/empty is the fresh-install case (no warning); junk gets the default
    /// AND a warning so the owner knows — but the row itself is never rewritten by a read.
    /// </summary>
    public static AppThemeVariant Normalize(string? raw, out string? warning)
    {
        warning = null;
        var value = raw?.Trim().Trim('"').Trim() ?? string.Empty;
        if (value.Length == 0 || string.Equals(value, "null", StringComparison.OrdinalIgnoreCase))
        {
            return Default;
        }

        var normalised = value.ToLowerInvariant();
        // Previous shipped defaults remain readable, preserving Light/Dark while showing the
        // current release palette. Reads are intentionally in-memory only; no settings row is rewritten.
        // OLD-HISTORY compatibility list (read-only saved keys; not current identity).
        // The current key is chai-naan-light; previous keys below remain readable without a DB rewrite.
        if (normalised is "open-window-light" or "black-window-light" or "green-mango-light") return Find("chai-naan-light")!;
        if (normalised is "white-rose-light" or "black-rose-light" or "jasmine-light" or "flora-light" or "lagoon-light" or "poppy-light" or "dogwood-light" or "sodalite-light") return Find("chai-naan-light")!;
        // OLD-HISTORY compatibility list (read-only saved keys; not current identity).
        // The current key is chai-naan-dark; previous keys below remain readable without a DB rewrite.
        if (normalised is "open-window-dark" or "black-window-dark" or "green-mango-dark") return Find("chai-naan-dark")!;
        if (normalised is "white-rose-dark" or "black-rose-dark" or "jasmine-dark" or "flora-dark" or "lagoon-dark" or "poppy-dark" or "dogwood-dark" or "sodalite-dark") return Find("chai-naan-dark")!;

        var found = Find(normalised);
        if (found is not null)
        {
            return found;
        }

        warning = "The saved appearance value is not one of the available themes; the default (Chai Naan Light) is shown until the owner saves a theme in Settings.";
        return Default;
    }

    /// <summary>Accepts a six-digit #RRGGBB colour and returns its canonical uppercase form.</summary>
    public static bool TryNormalizeAccent(string? raw, out string hex)
    {
        var value = (raw ?? string.Empty).Trim().Trim('"').Trim();
        if (value.StartsWith('#')) value = value[1..];
        if (value.Length != 6 || !value.All(Uri.IsHexDigit))
        {
            hex = DefaultAccentHex;
            return false;
        }

        hex = "#" + value.ToUpperInvariant();
        return true;
    }

    /// <summary>Reads a stored accent safely without rewriting a corrupt settings row.</summary>
    public static string NormalizeAccent(string? raw, out string? warning)
    {
        warning = null;
        var value = (raw ?? string.Empty).Trim().Trim('"').Trim();
        if (value.Length == 0 || string.Equals(value, "null", StringComparison.OrdinalIgnoreCase))
            return DefaultAccentHex;
        if (TryNormalizeAccent(value, out var hex))
        {
            return (string.Equals(hex, LegacyPinkWindowAccentHex, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(hex, LegacyBlueWindowAccentHex, StringComparison.OrdinalIgnoreCase))
                ? DefaultAccentHex : hex;
        }

        warning = "The saved Brand/Accent colour is invalid; the default is shown until the owner saves a valid #RRGGBB colour.";
        return DefaultAccentHex;
    }

    /// <summary>
    /// Builds the selected light/dark neutral theme with one custom accent. Only accent-derived
    /// supporting shades change; success, warning, error, surfaces and readable text colours stay
    /// semantic and fixed. Bright accents are darkened just enough for white button text to meet AA.
    /// </summary>
    public static AppThemeVariant WithAccent(AppThemeVariant variant, string? accentHex)
    {
        var requested = TryNormalizeAccent(accentHex, out var parsed) ? parsed : DefaultAccentHex;
        // Chai Naan has authored warm-chai support shades; keep them when its own accent is selected.
        // Other presets retain the existing custom-accent derivation behaviour.
        if (variant.PaletteId == "chai-naan"
            && string.Equals(requested, variant.Colors.Brand, StringComparison.OrdinalIgnoreCase)) return variant;
        var brand = DarkenForWhiteContrast(requested);
        var brandDark = Scale(brand, 0.82d);
        var softLight = Mix("#FFFFFF", brand, 0.10d);
        var softDark = Mix("#0F172A", brand, 0.28d);
        var isDark = string.Equals(variant.Mode, "Dark", StringComparison.OrdinalIgnoreCase);
        var brandEmphasis = isDark ? LightenForContrast(brand, softDark) : brandDark;
        var colors = variant.Colors with
        {
            Brand = brand,
            BrandDark = brandDark,
            BrandEmphasis = brandEmphasis,
            BrandSoft = isDark ? softDark : softLight,
            SelectedRow = isDark ? brand : softLight,
            SelectedRowText = isDark ? "#FFFFFF" : brandDark
        };
        return variant with { Colors = colors };
    }

    private static string DarkenForWhiteContrast(string hex)
    {
        if (ContrastRatio("#FFFFFF", hex) >= 4.5d) return hex;
        for (var percent = 99; percent >= 0; percent--)
        {
            var candidate = Scale(hex, percent / 100d);
            if (ContrastRatio("#FFFFFF", candidate) >= 4.5d) return candidate;
        }
        return "#000000";
    }

    private static string LightenForContrast(string foreground, string background)
    {
        if (ContrastRatio(foreground, background) >= 4.5d) return foreground;
        for (var percent = 1; percent <= 100; percent++)
        {
            var candidate = Mix(foreground, "#FFFFFF", percent / 100d);
            if (ContrastRatio(candidate, background) >= 4.5d) return candidate;
        }
        return "#FFFFFF";
    }

    private static string Scale(string hex, double amount)
    {
        var value = hex.TrimStart('#');
        var r = int.Parse(value.AsSpan(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var g = int.Parse(value.AsSpan(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var b = int.Parse(value.AsSpan(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return $"#{Channel(r * amount):X2}{Channel(g * amount):X2}{Channel(b * amount):X2}";
    }

    private static string Mix(string baseHex, string tintHex, double tintAmount)
    {
        var baseValue = baseHex.TrimStart('#');
        var tintValue = tintHex.TrimStart('#');
        var r = int.Parse(baseValue.AsSpan(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var g = int.Parse(baseValue.AsSpan(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var b = int.Parse(baseValue.AsSpan(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var tintR = int.Parse(tintValue.AsSpan(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var tintG = int.Parse(tintValue.AsSpan(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var tintB = int.Parse(tintValue.AsSpan(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return $"#{Channel(r + (tintR - r) * tintAmount):X2}"
             + $"{Channel(g + (tintG - g) * tintAmount):X2}"
             + $"{Channel(b + (tintB - b) * tintAmount):X2}";
    }

    private static int Channel(double value) =>
        Math.Clamp((int)Calc.Round(value), 0, 255);

    /// <summary>WCAG 2.x contrast ratio between two #RRGGBB colours. Public so tests can pin the guarantees.</summary>
    public static double ContrastRatio(string hexA, string hexB)
    {
        var a = RelativeLuminance(hexA);
        var b = RelativeLuminance(hexB);
        var hi = Math.Max(a, b);
        var lo = Math.Min(a, b);
        return (hi + 0.05d) / (lo + 0.05d);
    }

    private static double RelativeLuminance(string hex)
    {
        var value = hex.TrimStart('#');
        var r = int.Parse(value.AsSpan(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255d;
        var g = int.Parse(value.AsSpan(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255d;
        var b = int.Parse(value.AsSpan(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255d;
        return 0.2126d * Linearize(r) + 0.7152d * Linearize(g) + 0.0722d * Linearize(b);
    }

    private static double Linearize(double channel) =>
        channel <= 0.04045d ? channel / 12.92d : Math.Pow((channel + 0.055d) / 1.055d, 2.4d);
}
