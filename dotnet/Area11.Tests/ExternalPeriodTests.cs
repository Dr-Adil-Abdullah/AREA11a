using Area11.Core.Models;
using Xunit;

namespace Area11.Tests;

public sealed class ExternalPeriodTests
{
    private static readonly DateOnly Today = new(2026, 11, 20);

    [Fact]
    public void OneDayUsesOnlyTheChosenDate()
    {
        var result = ExternalDocumentPeriod.Choose(ExternalPeriodChoice.Day, Today.AddDays(-10), Today.AddDays(-3), Today);
        Assert.True(result.Ok, result.Error);
        Assert.Equal("2026-11-17", result.Value!.FromDate); Assert.Equal("2026-11-17", result.Value.ToDate);
        Assert.Equal("2026-11-18", result.Value.UntilDate);
    }

    [Theory]
    [InlineData(2026, 11, 20, "2026-11-14")]
    [InlineData(2026, 11, 3, "2026-10-28")]
    [InlineData(2026, 1, 3, "2025-12-28")]
    [InlineData(2024, 3, 2, "2024-02-25")]
    public void WeekIsChosenEndPlusTheSixPreviousDays(int year, int month, int day, string expected)
    {
        var end = new DateOnly(year, month, day);
        var result = ExternalDocumentPeriod.Choose(ExternalPeriodChoice.SevenDays, end, end, end);
        Assert.True(result.Ok, result.Error); Assert.Equal(expected, result.Value!.FromDate);
        Assert.Equal(6, result.Value.End.DayNumber - result.Value.Start.DayNumber);
    }

    [Fact]
    public void CustomRangeIncludesBothDatesAndPinsTheAsOfDate()
    {
        var result = ExternalDocumentPeriod.Choose(ExternalPeriodChoice.Custom, Today.AddDays(-10), Today.AddDays(-2), Today);
        Assert.True(result.Ok, result.Error);
        Assert.Equal("2026-11-10", result.Value!.FromDate); Assert.Equal("2026-11-18", result.Value.ToDate);
        Assert.Equal("2026-11-20", result.Value.AsOfDate); Assert.Equal("2026-11-21", result.Value.AfterToday);
    }

    [Theory]
    [InlineData(ExternalPeriodChoice.Day)]
    [InlineData(ExternalPeriodChoice.SevenDays)]
    [InlineData(ExternalPeriodChoice.Custom)]
    public void FutureEndIsRefused(ExternalPeriodChoice choice)
    { Assert.False(ExternalDocumentPeriod.Choose(choice, Today, Today.AddDays(1), Today).Ok); }

    [Fact]
    public void ReversedCustomRangeIsRefused()
    { Assert.False(ExternalDocumentPeriod.Choose(ExternalPeriodChoice.Custom, Today, Today.AddDays(-1), Today).Ok); }

    [Fact]
    public void UnknownChoiceHasNoAllTimeFallback()
    { Assert.False(ExternalDocumentPeriod.Choose((ExternalPeriodChoice)99, Today, Today, Today).Ok); }

    [Fact]
    public void MinimumWeekAndMaximumAsOfCannotOverflow()
    {
        Assert.False(ExternalDocumentPeriod.Choose(ExternalPeriodChoice.SevenDays, DateOnly.MinValue, DateOnly.MinValue, Today).Ok);
        Assert.False(ExternalDocumentPeriod.Choose(ExternalPeriodChoice.Day, DateOnly.MaxValue, DateOnly.MaxValue, DateOnly.MaxValue).Ok);
        Assert.True(ExternalDocumentPeriod.Choose(ExternalPeriodChoice.SevenDays, DateOnly.MinValue, DateOnly.MinValue.AddDays(6), Today).Ok);
    }
}
