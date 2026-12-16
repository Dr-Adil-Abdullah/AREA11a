namespace Area11.Core.Utils;

/// <summary>
/// Which build the shop is running.
///
/// The owner tests downloads side by side, so every feature/test release has a new version, visible
/// release wordmark, and brand colour. The editable shop alias remains a separate setting: an
/// existing owner's chosen alias is never overwritten by a release change. The release wordmark is
/// shown in the shell and the build label is shown on the sign-in screen.
///
/// Release checklist (AGENTS.md): bump Version, CodeName, WindowTitle, and brand colours together;
/// update the theme, icon, assembly product/version, script banners, appearance default, and
/// docs/VERSIONS.md. `tools/check_repo.py` checks that these agree.
///
/// White text sits on the brand colour, so it must maintain at least 4.5:1 contrast against white.
/// </summary>
public static class BuildInfo
{
    /// <summary>Version shown in the sign-in label, window title, and build reports.</summary>
    public const string Version = "11";

    /// <summary>The release's short identity, also used in the visible product wordmark.</summary>
    public const string CodeName = "Green Mango";

    /// <summary>The deep mango-leaf green brand shade (white-text contrast is 7.95:1).</summary>
    public const string BrandHex = "#0B5D3B";

    /// <summary>Hover / pressed shade of the same colour.</summary>
    public const string BrandDarkHex = "#073F29";

    /// <summary>Very light green tint used for stripes and badges.</summary>
    public const string BrandSoftHex = "#E7F2EB";

    public const string ReleasedOn = "2026-11-30";

    /// <summary>The compact release identifier the owner can read on the sign-in screen and shell.</summary>
    public static string Label => $"POS Version {Version} — {CodeName}";

    /// <summary>The visible release-specific product wordmark; distinct from the shop's editable alias.</summary>
    public const string WindowTitle = "Green Mango POS";

    /// <summary>Accessible name for the wordmark button that routes to the dashboard.</summary>
    public static string DashboardAutomationName => WindowTitle + " - Dashboard";

    /// <summary>Resolves the display name without overwriting a shop-specific saved alias.
    /// Former shipped names are upgraded in memory; no database write happens on read.</summary>
    public static string ResolveAppDisplayName(string? savedName)
    {
        var name = savedName?.Trim() ?? string.Empty;
        return name.Length == 0
            || string.Equals(name, "FloraPOS", StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "Area11 Lagoon", StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "Jasmine POS", StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "Black Rose POS", StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "White Rose POS", StringComparison.OrdinalIgnoreCase)
            ? WindowTitle : name;
    }

    /// <summary>Full release label for sign-in and tooltips: version, code name and date.</summary>
    public static string FullLabel => $"{Label} ({ReleasedOn})";
}
