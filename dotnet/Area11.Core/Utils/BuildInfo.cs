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
    public const string Version = "0.175.1";

    /// <summary>The release's short identity, also used in the visible product wordmark.</summary>
    public const string CodeName = "Sodalite";

    /// <summary>The exact brand colour of this release (must equal BrandBrush in Theme.xaml).</summary>
    public const string BrandHex = "#315D7F";

    /// <summary>Hover / pressed shade of the same colour.</summary>
    public const string BrandDarkHex = "#254860";

    /// <summary>Very light tint used for stripes and badges.</summary>
    public const string BrandSoftHex = "#E6EFF6";

    public const string ReleasedOn = "2026-11-30";

    /// <summary>The compact release identifier the owner can read on the screen.</summary>
    public static string Label => $"v{Version} · {CodeName}";

    /// <summary>The visible release-specific product wordmark; distinct from the shop's editable alias.</summary>
    public const string WindowTitle = "Area11 Sodalite";

    /// <summary>Accessible name for the wordmark button that routes to the dashboard.</summary>
    public static string DashboardAutomationName => WindowTitle + " - Dashboard";

    /// <summary>Full release label for sign-in and tooltips: version, code name and date.</summary>
    public static string FullLabel => $"{Label} ({ReleasedOn})";
}
