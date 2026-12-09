using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// The owner's point C (2026-12-03): the header carries ONE New door; a second big door is
/// allowed only while the list is genuinely empty, never when a search merely found nothing.
/// These facts hold the rule in Core so the window cannot drift from it.
/// </summary>
public sealed class OneNewButtonTests
{
    [Fact]
    public void AnEmptyListShowsTheBottomDoor()
    {
        Assert.True(OneNewButton.ShowsBottomDoor(0));
        Assert.True(OneNewButton.OnlyWhenNothingMatches(0, narrowed: false));
    }

    [Fact]
    public void OneRowIsEnoughToRemoveTheSecondDoor()
    {
        Assert.False(OneNewButton.ShowsBottomDoor(1));
        Assert.False(OneNewButton.OnlyWhenNothingMatches(1, narrowed: false));
    }

    [Fact]
    public void ASearchThatFindsNothingIsNotAnEmptyShop()
    {
        // The list is empty because of what was typed, so the second door must stay hidden.
        Assert.False(OneNewButton.OnlyWhenNothingMatches(0, narrowed: true));
        // ... and the plain "is the list empty" question still answers yes, which is why the two
        // questions are separate methods rather than one.
        Assert.True(OneNewButton.ShowsBottomDoor(0));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(7)]
    public void TheSecondDoorNeverAppearsBesideRows(int rows)
    {
        Assert.Equal(rows == 0, OneNewButton.OnlyWhenNothingMatches(rows, narrowed: false));
    }
}
