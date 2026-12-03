using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Desktop.Views;

/// <summary>
/// Fresh explicit confirmation every time; no remembered/all-time/disabled-warning option.
///
/// Part H (owner, 2026-12-03) fixed three things here:
///   1. **the stale-box bug** - the start box used to be DISABLED for day/week, and Confirm still
///      read its old text. Switching custom-dates back to "one day" could therefore refuse a
///      perfectly good period with "choose both dates". The start box is now always readable and
///      is rewritten from the end date whenever the period is a day or a week;
///   2. **the defaults** - a day is today, a week is the last seven days ending today, and a month
///      (its own button) is the 1st of this month through today;
///   3. **three different sentences** - an empty box, a reversed range and a period with no
///      records are never the same message. The words live in <see cref="ExternalPeriodWords"/>
///      so a test holds them, not just this window.
/// </summary>
public partial class ExternalPeriodWindow : Window
{
    private bool _adjusting;

    public ExternalPeriodWindow(string? seedMonth = null)
    {
        InitializeComponent();
        var today = Today();
        StartPicker.DisplayDateEnd = EndPicker.DisplayDateEnd = today;
        StartPicker.DisplayDateStart = EndPicker.DisplayDateStart = new DateTime(2020, 1, 1);
        // Start in the owner's first default: one day, today. Both boxes filled, never blank.
        StartPicker.SelectedDate = EndPicker.SelectedDate = today;
        UpdateStart(writeIfFixed: true);
        if (seedMonth is not null)
        {
            SeedMonth(seedMonth, today);
        }
    }

    public ExternalDocumentPeriod? Period { get; private set; }

    /// <summary>Today as the shop's clock says it - the one date the whole app agrees on.</summary>
    private static DateTime Today() =>
        DateTime.ParseExact(Clock.Today(), "yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>The "whole month so far" door fills both boxes and keeps the choice on custom.</summary>
    private void MonthClick(object sender, RoutedEventArgs e)
    {
        var (start, end) = ExternalDocumentPeriod.MonthDefaults(DateOnly.FromDateTime(Today()));
        _adjusting = true;
        try
        {
            ChoiceBox.SelectedIndex = 2;
            StartPicker.SelectedDate = start.ToDateTime(TimeOnly.MinValue);
            EndPicker.SelectedDate = end.ToDateTime(TimeOnly.MinValue);
        }
        finally { _adjusting = false; }
        ErrorLabel.Text = string.Empty;
        UpdateStart(writeIfFixed: false);
    }

    private void DatesChanged(object sender, RoutedEventArgs e) => UpdateStart(writeIfFixed: true);

    private void StartChanged(object sender, RoutedEventArgs e)
    {
        // A typed custom start is the person's own date; only clear a complaint, never rewrite it.
        if (!_adjusting && ChoiceBox?.SelectedIndex == 2) ErrorLabel.Text = string.Empty;
    }

    /// <summary>
    /// For a day the start is the end date; for a week it is six days earlier. Those two are FIXED,
    /// so the start box is rewritten from the end date every time - it was the stale text in a
    /// disabled box that produced the false "choose both dates" the owner reported.
    /// </summary>
    private void UpdateStart(bool writeIfFixed)
    {
        if (StartPicker is null || EndPicker is null || ChoiceBox is null) return;
        var custom = ChoiceBox.SelectedIndex == 2;

        if (!custom)
        {
            // Day/week: the start is computed, not typed. It is still SHOWN so nothing is hidden.
            if (!writeIfFixed) return;
            if (EndPicker.SelectedDate is not DateTime end) return;
            var perUnit = ChoiceBox.SelectedIndex == 1 && end >= DateTime.MinValue.AddDays(6);
            var start = perUnit ? end.AddDays(-6) : end;
            _adjusting = true;
            try { StartPicker.SelectedDate = start; }
            finally { _adjusting = false; }
        }

        StartHint.Text = custom
            ? "دونوں تاریخیں خود منتخب کریں۔"
            : "ایک دن اور ہفتہ میں یہ تاریخ خود بخود بنتی ہے۔";
    }

    /// <summary>An old caller's "yyyy-MM" seed: the whole month up to today, or a clear sentence.</summary>
    private void SeedMonth(string seed, DateTime today)
    {
        _adjusting = true;
        try
        {
            ChoiceBox.SelectedIndex = 2;
            if (!DateTime.TryParseExact(seed.Trim(), "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var month))
            {
                StartPicker.SelectedDate = EndPicker.SelectedDate = null;
                ErrorLabel.Text = "مہینہ درست نہیں؛ نیچے مکمل آغاز اور اختتام منتخب کریں۔";
                return;
            }

            if (month > today)
            {
                StartPicker.SelectedDate = EndPicker.SelectedDate = null;
                ErrorLabel.Text = "آج کے بعد کا مہینہ نہیں؛ درست آغاز اور اختتام منتخب کریں۔";
                return;
            }

            var last = new DateTime(month.Year, month.Month, DateTime.DaysInMonth(month.Year, month.Month));
            StartPicker.SelectedDate = month;
            EndPicker.SelectedDate = last < today ? last : today;
        }
        finally { _adjusting = false; }
        UpdateStart(writeIfFixed: false);
    }

    /// <summary>
    /// A typed date that was never committed to a picker is refused, never silently replaced by the
    /// box's previous value - but only for a box the person can actually type in.
    /// </summary>
    private static bool ReadDate(DatePicker picker, out DateTime value)
    {
        if (picker.SelectedDate is DateTime selected)
        {
            value = selected;
            return true;
        }

        return DateTime.TryParse(picker.Text, CultureInfo.CurrentCulture, DateTimeStyles.AllowWhiteSpaces, out value);
    }

    private void ConfirmClick(object sender, RoutedEventArgs e)
    {
        var today = DateOnly.FromDateTime(Today());
        var choice = (ExternalPeriodChoice)Math.Max(0, ChoiceBox.SelectedIndex);

        // For day/week the boxes are filled by the window itself, so only the custom range can be
        // empty - and then it says exactly that, not "the dates are wrong".
        var start = ReadDate(StartPicker, out var startValue) ? DateOnly.FromDateTime(startValue) : (DateOnly?)null;
        var end = ReadDate(EndPicker, out var endValue) ? DateOnly.FromDateTime(endValue) : (DateOnly?)null;

        if (choice != ExternalPeriodChoice.Custom)
        {
            // The end date is the one the person chose; the start follows from it.
            if (end is null) { ErrorLabel.Text = ExternalPeriodWords.ChooseBothDates; return; }
            if (choice == ExternalPeriodChoice.SevenDays)
            {
                // Check the room BEFORE taking the six days back, or an absurdly early end date
                // would throw instead of showing a sentence.
                if (end.Value.DayNumber < 6)
                {
                    ErrorLabel.Text = ExternalPeriodWords.LastBeforeFirst;
                    return;
                }
                start = end.Value.AddDays(-6);
            }
            else
            {
                start = end;
            }
        }

        var result = ExternalDocumentPeriod.FromBoxes(choice, today, start, end);
        if (!result.Ok || result.Value is null)
        {
            ErrorLabel.Text = string.IsNullOrWhiteSpace(result.Error) ? ExternalPeriodWords.ChooseBothDates : result.Error;
            return;
        }

        Period = result.Value;
        DialogResult = true;
    }
}
