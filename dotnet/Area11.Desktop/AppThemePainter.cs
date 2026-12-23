using System.Windows;
using System.Windows.Media;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop;

/// <summary>
/// D-126 / حصہ ۶ — applies the owner-chosen appearance by mutating the shared SolidColorBrush
/// instances in Theme.xaml. Every brush is looked up by its long-standing x:Key, so open
/// windows, dialogs and grids follow instantly. A resource that is missing or frozen is logged
/// and skipped — the rest of the theme still applies; the shop never fails to open over a tint.
/// </summary>
internal static class AppThemePainter
{
    private static readonly (string Key, Func<AppThemeColors, string> Pick)[] Slots =
    {
        ("CanvasBrush", c => c.Canvas), ("SurfaceBrush", c => c.Surface),
        ("SidebarBrush", c => c.Sidebar), ("SidebarItemBrush", c => c.SidebarItem),
        ("TextBrush", c => c.Text), ("MutedBrush", c => c.Muted), ("LineBrush", c => c.Line),
        ("BrandBrush", c => c.Brand), ("BrandDarkBrush", c => c.BrandDark), ("BrandEmphasisBrush", c => c.BrandEmphasis), ("BrandSoftBrush", c => c.BrandSoft),
        ("FieldBrush", c => c.Field),
        ("GridHeaderBrush", c => c.GridHeader), ("GridHeaderTextBrush", c => c.GridHeaderText),
        ("GridHoverBrush", c => c.GridHover),
        ("DangerBrush", c => c.Danger), ("DangerSoftBrush", c => c.DangerSoft),
        ("SuccessBrush", c => c.Success), ("SuccessSoftBrush", c => c.SuccessSoft),
        ("WarningBrush", c => c.Warning), ("WarningSoftBrush", c => c.WarningSoft),
        ("GhostHoverBrush", c => c.GhostHover), ("ScrimBrush", c => c.Scrim),
        ("SelectedRowBrush", c => c.SelectedRow), ("SelectedRowTextBrush", c => c.SelectedRowText),
    };

    /// <summary>Startup path: tolerate a missing row, junk data and even a broken brush.</summary>
    public static void ApplySaved(SettingsService settings, LogService log)
    {
        string? raw;
        string? rawAccent;
        try
        {
            raw = settings.GetRaw(AppThemes.ThemeKey);
            rawAccent = settings.GetRaw(AppThemes.AccentKey);
        }
        catch (Exception exception)
        {
            // Settings are additive: an unreadable row must never stop the till from opening.
            log.Error("The saved application appearance could not be read; the default is used.", exception);
            Apply(AppThemes.Default, AppThemes.DefaultAccentHex, log);
            return;
        }

        var variant = AppThemes.Normalize(raw, out var warning);
        if (warning is not null)
        {
            // The row itself is never rewritten by a read; the owner fixes it by saving in Settings.
            log.Warn(warning);
        }
        var accent = AppThemes.NormalizeAccent(rawAccent, out var accentWarning);
        if (accentWarning is not null) log.Warn(accentWarning);

        Apply(variant, accent, log);
    }

    /// <summary>Applies one known appearance with the release-default accent.</summary>
    public static bool Apply(AppThemeVariant variant, LogService? log) =>
        Apply(variant, AppThemes.DefaultAccentHex, log);

    /// <summary>Applies one known appearance and a custom accent by mutating shared brushes.</summary>
    public static bool Apply(AppThemeVariant variant, string? accentHex, LogService? log) =>
        ApplyColors(AppThemes.WithAccent(variant, accentHex), log);

    private static bool ApplyColors(AppThemeVariant variant, LogService? log)
    {
        if (Application.Current is null)
        {
            return false;
        }

        var problems = 0;
        foreach (var (key, pick) in Slots)
        {
            var hex = pick(variant.Colors);
            if (!TryParseColor(hex, out var color))
            {
                log?.Error($"The appearance palette for '{key}' carries an invalid colour ({hex}).");
                problems++;
                continue;
            }

            if (Application.Current.TryFindResource(key) is not SolidColorBrush brush)
            {
                log?.Error($"The appearance resource '{key}' is missing from Theme.xaml.");
                problems++;
                continue;
            }

            try
            {
                brush.Color = color;
            }
            catch (InvalidOperationException exception)
            {
                // A frozen brush is a dev mistake, not something the shop can fix at 9 AM.
                log?.Error($"The appearance resource '{key}' could not be re-tinted.", exception);
                problems++;
            }
        }

        return problems == 0;
    }

    private static bool TryParseColor(string hex, out Color color)
    {
        try
        {
            color = (Color)ColorConverter.ConvertFromString(hex)!;
            return true;
        }
        catch (Exception)
        {
            color = default;
            return false;
        }
    }
}
