using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>Public per-open sidebar state and budget policy. Not WPF layout/focus/hit-testing proof.</summary>
public sealed class GuideSidebarTests
{
    private static GuideSidebar Open(bool pin = false)
    {
        var sidebar = new GuideSidebar(); sidebar.Toggle();
        if (pin) sidebar.TogglePin();
        return sidebar;
    }

    [Fact] public void NewGuideStartsClosedWithoutRememberingPin()
    {
        var sidebar = new GuideSidebar(); Assert.False(sidebar.IsOpen); Assert.False(sidebar.IsPinRequested);
    }

    [Fact] public void ClosedGuideReservesNoWidthEvenOnALargeScreen()
    {
        var layout = new GuideSidebar().Measure(1920, 1080);
        Assert.Equal(GuideSidebarMode.Closed, layout.Mode); Assert.Equal(0d, layout.Width); Assert.Equal(0d, layout.ReservedWidth);
    }

    [Fact] public void ArrowOpensAnOverlayEvenWithRoomToPin()
    {
        var sidebar = Open(); Assert.Equal(GuideSidebarMode.Overlay, sidebar.Measure(1920, 1080).Mode);
        Assert.False(sidebar.IsPinRequested);
    }

    [Fact] public void OverlayHasItsOwnWidthButDoesNotReserveContentSpace()
    {
        var layout = Open().Measure(1020, 740);
        Assert.Equal(260d, layout.Width); Assert.Equal(0d, layout.ReservedWidth); Assert.False(layout.IsPinned);
    }

    [Fact] public void CloseReturnsToClosed()
    {
        var sidebar = Open(); sidebar.Close(); Assert.Equal(GuideSidebarMode.Closed, sidebar.Measure(1020, 740).Mode);
    }

    [Fact] public void SecondArrowPressClosesInsteadOfCreatingAnotherPanel()
    {
        var sidebar = Open(); sidebar.Toggle(); Assert.False(sidebar.IsOpen);
    }

    [Fact] public void PinCannotOpenAClosedSidebar()
    {
        var sidebar = new GuideSidebar(); sidebar.TogglePin();
        Assert.False(sidebar.IsOpen); Assert.False(sidebar.IsPinRequested);
    }

    [Fact] public void PinReservesExactly260Plus16WhenThereIsSpace()
    {
        var layout = Open(true).Measure(1020, 740);
        Assert.True(layout.IsPinned); Assert.Equal(GuideSidebarMode.Pinned, layout.Mode);
        Assert.Equal(260d, layout.Width); Assert.Equal(276d, layout.ReservedWidth);
    }

    [Fact] public void PinWidthThresholdLeavesTheInitial544ContentBudget()
    {
        var sidebar = Open(true);
        Assert.Equal(GuideSidebarMode.Overlay, sidebar.Measure(819.99, 740).Mode);
        var layout = sidebar.Measure(820, 740);
        Assert.True(layout.IsPinned); Assert.Equal(544d, 820 - layout.ReservedWidth);
    }

    [Fact] public void RequestedPinFallsBackToOverlayOnANarrowBody()
    {
        var sidebar = Open(true); var layout = sidebar.Measure(760, 500);
        Assert.Equal(GuideSidebarMode.Overlay, layout.Mode); Assert.Equal(0d, layout.ReservedWidth);
        Assert.True(sidebar.IsPinRequested); Assert.True(sidebar.IsOpen);
    }

    [Fact] public void RequestedPinFallsBackOnAShortBodyAtTheHeightBoundary()
    {
        var sidebar = Open(true);
        Assert.Equal(GuideSidebarMode.Overlay, sidebar.Measure(1920, 239.99).Mode);
        Assert.Equal(GuideSidebarMode.Pinned, sidebar.Measure(1920, 240).Mode);
    }

    [Fact] public void MoreWidthRestoresPinWithoutOverwritingIntent()
    {
        var sidebar = Open(true); _ = sidebar.Measure(760, 500);
        Assert.Equal(GuideSidebarMode.Pinned, sidebar.Measure(1020, 500).Mode); Assert.True(sidebar.IsPinRequested);
    }

    [Fact] public void MoreHeightRestoresPinWithoutAnotherClick()
    {
        var sidebar = Open(true); _ = sidebar.Measure(1020, 100);
        Assert.Equal(GuideSidebarMode.Pinned, sidebar.Measure(1020, 500).Mode);
    }

    [Fact] public void UnpinIsOverlayNotClosed()
    {
        var sidebar = Open(true); sidebar.TogglePin();
        Assert.Equal(GuideSidebarMode.Overlay, sidebar.Measure(1020, 740).Mode);
        Assert.True(sidebar.IsOpen); Assert.False(sidebar.IsPinRequested);
    }

    [Fact] public void HidingClearsPinSoNextArrowAlwaysOpensOverlay()
    {
        var sidebar = Open(true); sidebar.Close(); sidebar.Toggle();
        Assert.Equal(GuideSidebarMode.Overlay, sidebar.Measure(1920, 1080).Mode); Assert.False(sidebar.IsPinRequested);
    }

    [Fact] public void ReopenedGuideUsesANewClosedStateNotAnotherViewsPin()
    {
        var first = Open(true); var second = new GuideSidebar();
        Assert.Equal(GuideSidebarMode.Pinned, first.Measure(1020, 740).Mode);
        Assert.Equal(GuideSidebarMode.Closed, second.Measure(1020, 740).Mode);
    }

    [Fact] public void InvalidWidthsAreSafeAndNeverPinOrAllocateNegativeWidth()
    {
        var sidebar = Open(true);
        foreach (var width in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity, -1d, 0d })
        {
            var layout = sidebar.Measure(width, 740);
            Assert.Equal(GuideSidebarMode.Overlay, layout.Mode); Assert.Equal(0d, layout.Width); Assert.Equal(0d, layout.ReservedWidth);
        }
    }

    [Fact] public void InvalidHeightsNeverPinOrChangeTheRequestedState()
    {
        var sidebar = Open(true);
        foreach (var height in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity, -1d, 0d })
        {
            Assert.Equal(GuideSidebarMode.Overlay, sidebar.Measure(1020, height).Mode);
            Assert.True(sidebar.IsPinRequested);
        }
    }

    [Fact] public void TinyOverlayIsClampedToAvailableBodyWidth()
    {
        var sidebar = Open(); Assert.Equal(80d, sidebar.Measure(80, 100).Width);
        Assert.Equal(260d, sidebar.Measure(300, 100).Width);
        Assert.Equal(0d, sidebar.Measure(80, 100).ReservedWidth);
    }

    [Fact] public void RepeatedMeasurementHasNoStateOrNavigationSideEffects()
    {
        var sidebar = Open(true);
        for (var index = 0; index < 50; index++)
        {
            Assert.Equal(GuideSidebarMode.Overlay, sidebar.Measure(300, 200).Mode);
            Assert.Equal(GuideSidebarMode.Pinned, sidebar.Measure(1366, 500).Mode);
        }
        Assert.True(sidebar.IsOpen); Assert.True(sidebar.IsPinRequested);
        sidebar.TogglePin(); _ = sidebar.Measure(1920, 1080);
        Assert.False(sidebar.IsPinRequested);
    }
}
