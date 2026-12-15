using System.Globalization;

namespace Area11.Core.Utils;

/// <summary>
/// D-126 / حصہ ۶ — the ONE safe way to pick the application appearance.
///
/// Four palettes × two modes (light / dark) = eight choices. Green Mango is this release's default;
/// Marigold, Neem and Neel remain available. Previous White Rose, Black Rose, Jasmine, Flora, Lagoon,
/// Sodalite, Poppy and Dogwood keys resolve to Green Mango in the same mode without a database rewrite. Receipt / PDF
/// output, the guide's own theme and the fixed dark sidebar are deliberately out of scope.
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

    /// <summary>The shipped default: this release's Green Mango palette in Light mode.</summary>
    public const string DefaultKey = "green-mango-light";

    // Shared light neutrals (every palette; WCAG AA ≥ 4.5 for all documented pairs).
    private static AppThemeColors Light(AppThemeAccent accent) => new(
        Canvas: "#F3F5F7", Surface: "#FFFFFF", Sidebar: "#0F172A", SidebarItem: "#1E293B",
        Text: "#111827", Muted: "#5F6873", Line: "#E5E7EB",
        Brand: accent.Brand, BrandDark: accent.BrandDark, BrandEmphasis: accent.BrandDark, BrandSoft: accent.SoftLight,
        Field: "#FFFFFF", GridHeader: "#F8FAFC", GridHeaderText: "#111827", GridHover: "#EDF0F4",
        Danger: "#B91C1C", DangerSoft: "#FEF2F2", Success: "#047857", SuccessSoft: "#ECFDF5",
        Warning: "#B45309", WarningSoft: "#FFFBEB",
        GhostHover: "#F8FAFC", Scrim: "#B3FFFFFF",
        SelectedRow: accent.SoftLight, SelectedRowText: accent.BrandDark);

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
    private static readonly AppThemeAccent GreenMango = new(
        "green-mango", "Green Mango", "#0B5D3B", "#073F29", "#E7F2EB", "#A7D9B4", "#193426");
    private static readonly AppThemeAccent Neem = new(
        "neem", "Neem", "#047857", "#065F46", "#E9F6EF", "#6EE7B7", "#122E24");
    private static readonly AppThemeAccent Neel = new(
        "neel", "Neel", "#1D4ED8", "#1E40AF", "#E8EEFD", "#93C5FD", "#16224A");

    private static readonly AppThemeVariant[] Registry =
    {
        new("green-mango-light", "green-mango", "Green Mango — Light", "Light", Light(GreenMango)),
        new("green-mango-dark", "green-mango", "Green Mango — Dark", "Dark", Dark(GreenMango)),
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
        if (normalised is "white-rose-light" or "black-rose-light" or "jasmine-light" or "flora-light" or "lagoon-light" or "poppy-light" or "dogwood-light" or "sodalite-light") return Find("green-mango-light")!;
        if (normalised is "white-rose-dark" or "black-rose-dark" or "jasmine-dark" or "flora-dark" or "lagoon-dark" or "poppy-dark" or "dogwood-dark" or "sodalite-dark") return Find("green-mango-dark")!;

        var found = Find(normalised);
        if (found is not null)
        {
            return found;
        }

        warning = "The saved appearance value is not one of the available themes; the default (Green Mango Light) is shown until the owner saves a theme in Settings.";
        return Default;
    }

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
