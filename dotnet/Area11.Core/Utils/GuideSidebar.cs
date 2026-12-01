namespace Area11.Core.Utils;

/// <summary>Per-open guide UI state only. No saved preference, navigation, file or business access.</summary>
public sealed class GuideSidebar
{
    public const double PanelWidth = 260;
    public const double Gap = 16;
    // Initial safe pin budgets in WPF units, not a measured home-card fit guarantee.
    public const double MinimumContentWidth = 544;
    public const double MinimumBodyHeight = 240;

    public bool IsOpen { get; private set; }
    public bool IsPinRequested { get; private set; }

    public void Toggle()
    {
        if (IsOpen) Close();
        else IsOpen = true;
    }

    public void Close()
    {
        IsOpen = false;
        IsPinRequested = false;
    }

    public void TogglePin()
    {
        if (IsOpen) IsPinRequested = !IsPinRequested;
    }

    public GuideSidebarLayout Measure(double width, double height)
    {
        width = double.IsFinite(width) ? Math.Max(0, width) : 0;
        height = double.IsFinite(height) ? Math.Max(0, height) : 0;
        if (!IsOpen) return new GuideSidebarLayout(GuideSidebarMode.Closed, 0);
        var pinned = IsPinRequested && width >= PanelWidth + Gap + MinimumContentWidth && height >= MinimumBodyHeight;
        return new GuideSidebarLayout(pinned ? GuideSidebarMode.Pinned : GuideSidebarMode.Overlay, Math.Min(PanelWidth, width));
    }
}

public enum GuideSidebarMode { Closed, Overlay, Pinned }

/// <summary>Overlay never reserves space. Pin intent survives temporary insufficient space.</summary>
public sealed record GuideSidebarLayout(GuideSidebarMode Mode, double Width)
{
    public bool IsPinned => Mode == GuideSidebarMode.Pinned;
    public double ReservedWidth => IsPinned ? Width + GuideSidebar.Gap : 0;
}
