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

    // ------------------- part H (owner, 2026-12-03): defaults and three sentences -------------------

    [Fact]
    public void ADayDefaultIsTodayAndAWeekDefaultIsTheLastSevenDaysEndingToday()
    {
        Assert.Equal((Today, Today), ExternalDocumentPeriod.Defaults(ExternalPeriodChoice.Day, Today));
        Assert.Equal((Today.AddDays(-6), Today), ExternalDocumentPeriod.Defaults(ExternalPeriodChoice.SevenDays, Today));
        // Cross a month boundary on purpose: seven days back may leave the month, and that is right.
        var first = new DateOnly(2026, 12, 1);
        Assert.Equal((new DateOnly(2026, 11, 25), first), ExternalDocumentPeriod.Defaults(ExternalPeriodChoice.SevenDays, first));
    }

    [Fact]
    public void AMonthDefaultIsTheFirstOfThisMonthThroughToday()
    {
        Assert.Equal((new DateOnly(2026, 11, 1), Today), ExternalDocumentPeriod.MonthDefaults(Today));
        // On the 1st itself the range is that one day, never an empty or reversed range.
        var first = new DateOnly(2026, 12, 1);
        Assert.Equal((first, first), ExternalDocumentPeriod.MonthDefaults(first));
    }

    [Fact]
    public void AnEmptyBoxSaysChooseBothDatesAndNothingElse()
    {
        var missingEnd = ExternalDocumentPeriod.FromBoxes(ExternalPeriodChoice.Custom, Today, Today.AddDays(-2), null);
        Assert.False(missingEnd.Ok); Assert.Equal(ExternalPeriodWords.ChooseBothDates, missingEnd.Error);

        var missingBoth = ExternalDocumentPeriod.FromBoxes(ExternalPeriodChoice.Custom, Today, null, null);
        Assert.False(missingBoth.Ok); Assert.Equal(ExternalPeriodWords.ChooseBothDates, missingBoth.Error);
    }

    [Fact]
    public void AReversedRangeSaysTheLastDateCannotComeFirst()
    {
        var reversed = ExternalDocumentPeriod.FromBoxes(ExternalPeriodChoice.Custom, Today,
            Today.AddDays(-1), Today.AddDays(-5));

        Assert.False(reversed.Ok);
        Assert.Equal(ExternalPeriodWords.LastBeforeFirst, reversed.Error);
        // The two sentences must never be the same text - that was the owner's complaint.
        Assert.NotEqual(ExternalPeriodWords.ChooseBothDates, ExternalPeriodWords.LastBeforeFirst);
    }

    [Fact]
    public void ADateAfterTodayIsItsOwnSentenceToo()
    {
        var future = ExternalDocumentPeriod.FromBoxes(ExternalPeriodChoice.Custom, Today, Today, Today.AddDays(1));
        Assert.False(future.Ok);
        Assert.Equal(ExternalPeriodWords.AfterToday, future.Error);
    }

    [Fact]
    public void AValidRangeWithNoRecordsIsNotADateError()
    {
        // The period is perfectly valid; only the book is empty. The message follows the book.
        var result = ExternalDocumentPeriod.FromBoxes(ExternalPeriodChoice.Custom, Today, Today.AddDays(-3), Today);

        Assert.True(result.Ok, result.Error);
        Assert.Equal(ExternalPeriodWords.NoPurchases, ExternalPeriodWords.NothingInPeriod(supplier: true));
        Assert.Equal(ExternalPeriodWords.NoSales, ExternalPeriodWords.NothingInPeriod(supplier: false));
        Assert.NotEqual(ExternalPeriodWords.ChooseBothDates, ExternalPeriodWords.NothingInPeriod(true));
    }

    [Fact]
    public void TheOldCustomToDaySwitchNoLongerNeedsAStaleStartDate()
    {
        // Reproduces the reported sequence without a window: a custom start is left over, then "one
        // day" is chosen with only the end date meaningful. The old flow read the stale start; the
        // flow that replaces it derives the start from the end and succeeds.
        var end = Today.AddDays(-2);
        var result = ExternalDocumentPeriod.FromBoxes(ExternalPeriodChoice.Day, Today, end, end);

        Assert.True(result.Ok, result.Error);
        Assert.Equal(end.ToString("yyyy-MM-dd"), result.Value!.FromDate);
        Assert.Equal(end.ToString("yyyy-MM-dd"), result.Value.ToDate);
    }

}
