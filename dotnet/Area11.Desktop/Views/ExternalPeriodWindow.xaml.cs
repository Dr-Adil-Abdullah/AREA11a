using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Desktop.Views;

/// <summary>Fresh explicit confirmation every time; no remembered/all-time/disabled-warning option.</summary>
public partial class ExternalPeriodWindow : Window
{
    public ExternalPeriodWindow(string? seedMonth = null)
    {
        InitializeComponent();
        var today = DateTime.ParseExact(Clock.Today(), "yyyy-MM-dd", CultureInfo.InvariantCulture);
        StartPicker.SelectedDate = EndPicker.SelectedDate = today;
        StartPicker.DisplayDateEnd = EndPicker.DisplayDateEnd = today;
        UpdateStart();
        if (seedMonth is not null)
        {
            ChoiceBox.SelectedIndex = 2;
            if (!DateTime.TryParseExact(seedMonth.Trim(), "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var month))
            {
                StartPicker.SelectedDate = EndPicker.SelectedDate = null;
                ErrorLabel.Text = "مہینہ درست نہیں؛ نیچے مکمل آغاز اور اختتام منتخب کریں۔";
            }
            else if (month > today)
            {
                StartPicker.SelectedDate = EndPicker.SelectedDate = null;
                ErrorLabel.Text = "آج کے بعد کا مہینہ نہیں؛ درست آغاز اور اختتام منتخب کریں۔";
            }
            else
            {
                var last = new DateTime(month.Year, month.Month, DateTime.DaysInMonth(month.Year, month.Month));
                StartPicker.SelectedDate = month;
                EndPicker.SelectedDate = last < today ? last : today;
            }
        }
    }
    public ExternalDocumentPeriod? Period { get; private set; }
    private void DatesChanged(object sender, RoutedEventArgs e) => UpdateStart();
    private void UpdateStart()
    {
        if (StartPicker is null || EndPicker is null || ChoiceBox is null) return;
        StartPicker.IsEnabled = ChoiceBox.SelectedIndex == 2;
        if (EndPicker.SelectedDate is not DateTime end || ChoiceBox.SelectedIndex == 2) return;
        StartPicker.SelectedDate = ChoiceBox.SelectedIndex == 1 && end >= DateTime.MinValue.AddDays(6) ? end.AddDays(-6) : end;
    }
    private static bool ReadDate(DatePicker picker, out DateTime value)
    {
        // Reject invalid/uncommitted typed text; never silently use its previous SelectedDate.
        return DateTime.TryParse(picker.Text, picker.Language.GetSpecificCulture(), DateTimeStyles.AllowWhiteSpaces, out value)
            && picker.SelectedDate is DateTime selected && value.Date == selected.Date;
    }
    private void ConfirmClick(object sender, RoutedEventArgs e)
    {
        if (!ReadDate(EndPicker, out var end) || !ReadDate(StartPicker, out var start))
        { ErrorLabel.Text = "دونوں درست تاریخیں منتخب کریں۔"; return; }
        var today = DateOnly.ParseExact(Clock.Today(), "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var result = ExternalDocumentPeriod.Choose((ExternalPeriodChoice)ChoiceBox.SelectedIndex,
            DateOnly.FromDateTime(start), DateOnly.FromDateTime(end), today);
        if (!result.Ok || result.Value is null)
        { ErrorLabel.Text = "مدت درست نہیں؛ آغاز اختتام کے بعد نہ ہو اور کوئی تاریخ آج کے بعد نہ ہو۔"; return; }
        Period = result.Value;
        DialogResult = true;
    }
}
