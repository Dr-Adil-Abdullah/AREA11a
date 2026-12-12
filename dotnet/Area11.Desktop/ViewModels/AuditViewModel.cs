using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

/// <summary>
/// The black box (F-35, Spec 22). Read-only by design: the page can search and export, and there is
/// no command here that could change or remove a line - a mistake in the shop is corrected by a
/// second line, not by editing history.
///
/// All the rules live in `AuditHistoryService`: it refuses anyone without the `audit` permission
/// (owner only by default) and it builds the CSV. This class only turns the answer into text.
/// </summary>
public sealed class AuditViewModel : ObservableObject, IEmptyPage
{
    /// <summary>
    /// Why this page has nothing on it, in the shop's words (v0.33.0, D-89). **Null when it
    /// has rows**, so nothing in this page has to keep a second flag in step with its list.
    /// </summary>
    public EmptyHint? EmptyHint => EmptyPage.When(
        Rows.Count == 0,
        "Black box",
        searched: SearchText.Trim().Length > 0);
    private const string AllTime = "All time";
    private const string Today = "Today";
    private const string Last7 = "Last 7 days";
    private const string Last30 = "Last 30 days";

    /// <summary>What the page opens with: the owner's third correction (Point 2) - the last 30 days.</summary>
    private const string DefaultRange = Last30;

    /// <summary>The word the range sentence uses once the owner picks the days himself.</summary>
    private const string OwnDates = "your own dates";

    /// <summary>The one date format the filter and the pickers read and write (`yyyy-MM-dd`).</summary>
    private const string DateFormat = "yyyy-MM-dd";

    private readonly AppServices _services;
    private readonly User _user;

    private string _searchText = string.Empty;
    private string _selectedModule = string.Empty;
    private string _selectedAction = string.Empty;
    private string _range = DefaultRange;
    private int _pageSize = 500;

    // The two visible dates. They are the page's real filter: pressing one of the four range
    // buttons fills them, and picking a date by hand sets the range to "your own dates". A cleared
    // box means "no limit on that side" - never a date the operator cannot see.
    private DateTime? _fromDate = TodayDate().AddDays(-29);
    private DateTime? _toDate = TodayDate();

    private string _countText = "0 line(s)";
    private string _statusText = string.Empty;
    private bool _isStatusError;
    private bool _canExport;
    private AuditPage? _page;
    private ShiftAuditTarget? _shiftTarget;
    private AuditRow? _selected;
    private AuditSnapshot? _snapshot;

    public AuditViewModel(AppServices services, User user)
    {
        _services = services;
        _user = user;

        RefreshCommand = new RelayCommand(Load);
        TodayCommand = new RelayCommand(() => SelectRange(Today));
        WeekCommand = new RelayCommand(() => SelectRange(Last7));
        MonthCommand = new RelayCommand(() => SelectRange(Last30));
        AllCommand = new RelayCommand(() => SelectRange(AllTime));
        // Typing a date and pressing Enter is the same door as picking it in the calendar.
        ApplyDatesCommand = new RelayCommand(Load);
        ClearCommand = new RelayCommand(Clear);
        ExportCommand = new RelayCommand(Export);

        Load();
    }

    public ObservableCollection<AuditRow> Rows { get; } = new();

    public ObservableCollection<string> Modules { get; } = new();

    public ObservableCollection<string> Actions { get; } = new();

    public ObservableCollection<int> PageSizes { get; } = new(AuditHistoryService.PageSizes);

    public RelayCommand RefreshCommand { get; }

    public RelayCommand TodayCommand { get; }

    public RelayCommand WeekCommand { get; }

    public RelayCommand MonthCommand { get; }

    public RelayCommand AllCommand { get; }

    /// <summary>Re-reads the page with the dates in the two boxes (Enter in a box, or the button).</summary>
    public RelayCommand ApplyDatesCommand { get; }

    public RelayCommand ClearCommand { get; }

    public RelayCommand ExportCommand { get; }

    /// <summary>The selected history line. Selecting never loads or changes a business record.</summary>
    public AuditRow? Selected
    {
        get => _selected;
        set
        {
            if (SetProperty(ref _selected, value))
            {
                Snapshot = null;
                if (value is not null)
                {
                    var fresh = _services.AuditHistory.ReadSnapshot(value.Id, _user);
                    if (fresh.Ok) Snapshot = fresh.Value;
                    else { StatusText = fresh.Error ?? "The audit detail could not be prepared."; IsStatusError = true; }
                }
            }
        }
    }

    /// <summary>Complete read-only before/after text and a safe correction route for Z-05.</summary>
    public AuditSnapshot? Snapshot
    {
        get => _snapshot;
        private set
        {
            if (SetProperty(ref _snapshot, value))
            {
                OnPropertyChanged(nameof(HasSnapshot));
            }
        }
    }

    public bool HasSnapshot => Snapshot is not null;

    public string SearchText
    {
        get => _searchText;
        set => SetProperty(ref _searchText, value);
    }

    /// <summary>Empty means "every module"; the item is called `(every module)` on the screen.</summary>
    public string SelectedModule
    {
        get => _selectedModule;
        set => SetProperty(ref _selectedModule, value ?? string.Empty);
    }

    public string SelectedAction
    {
        get => _selectedAction;
        set => SetProperty(ref _selectedAction, value ?? string.Empty);
    }

    public string Range
    {
        get => _range;
        private set
        {
            if (SetProperty(ref _range, value))
            {
                OnPropertyChanged(nameof(RangeLabel));
            }
        }
    }

    /// <summary>
    /// The visible sentence at the top of the page: the exact days being read. The owner's third
    /// correction asked for the range to be shown, not only chosen - "which days am I looking at"
    /// must never be a guess.
    /// </summary>
    public string RangeLabel
    {
        get
        {
            if (_fromDate is null && _toDate is null)
            {
                return "Every line ever kept - no date limit.";
            }

            if (BothDatesAreWrongWayRound)
            {
                return "Dates are the wrong way round: the first day is after the last day, so nothing is read.";
            }

            var from = _fromDate is null
                ? "the beginning"
                : _fromDate.Value.ToString(DateFormat, CultureInfo.InvariantCulture);
            var to = _toDate is null
                ? "today"
                : _toDate.Value.ToString(DateFormat, CultureInfo.InvariantCulture);

            return from + " to " + to + " (" + _range + ")";
        }
    }

    /// <summary>Both boxes filled and the first day after the last one.</summary>
    private bool BothDatesAreWrongWayRound =>
        _fromDate is { } from && _toDate is { } to && from > to;

    /// <summary>
    /// First day read by the page. Picking it by hand switches the four buttons to "your own
    /// dates"; it does not search until the owner asks (Enter or the button), so half-typed ranges
    /// never fire a query.
    /// </summary>
    public DateTime? FromDate
    {
        get => _fromDate;
        set
        {
            if (!SetProperty(ref _fromDate, value))
            {
                return;
            }

            MarkOwnDates();
            OnPropertyChanged(nameof(RangeLabel));
        }
    }

    /// <summary>Last day read by the page - inclusive, the same day the shop means by "today".</summary>
    public DateTime? ToDate
    {
        get => _toDate;
        set
        {
            if (!SetProperty(ref _toDate, value))
            {
                return;
            }

            MarkOwnDates();
            OnPropertyChanged(nameof(RangeLabel));
        }
    }

    public int PageSize
    {
        get => _pageSize;
        set
        {
            if (SetProperty(ref _pageSize, value <= 0 ? 500 : value))
            {
                Load();
            }
        }
    }

    public string CountText
    {
        get => _countText;
        private set => SetProperty(ref _countText, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public bool IsStatusError
    {
        get => _isStatusError;
        private set => SetProperty(ref _isStatusError, value);
    }

    public bool CanExport
    {
        get => _canExport;
        private set => SetProperty(ref _canExport, value);
    }

    private void SelectRange(string range)
    {
        Range = range;

        // The buttons fill the two visible dates; the page always reads the dates, never the button
        // word, so what the screen shows and what is searched can never disagree.
        var (from, to) = DatesFor(range);
        _fromDate = from;
        _toDate = to;
        OnPropertyChanged(nameof(FromDate));
        OnPropertyChanged(nameof(ToDate));
        OnPropertyChanged(nameof(RangeLabel));

        Load();
    }

    private void Clear()
    {
        _shiftTarget = null;
        SearchText = string.Empty;
        SelectedModule = string.Empty;
        SelectedAction = string.Empty;
        SelectRange(DefaultRange);
    }

    /// <summary>
    /// A date typed or picked by hand. The four buttons stop claiming a range they no longer
    /// describe, and nothing is read until the owner asks for it.
    /// </summary>
    private void MarkOwnDates()
    {
        if (Range == OwnDates)
        {
            return;
        }

        _range = OwnDates;
        OnPropertyChanged(nameof(Range));
        OnPropertyChanged(nameof(RangeLabel));
    }

    /// <summary>The two days a preset button means, as real dates (the page shows them).</summary>
    private static (DateTime? From, DateTime? To) DatesFor(string range)
    {
        var today = TodayDate();

        return range switch
        {
            Today => (today, today),
            Last7 => (today.AddDays(-6), today),
            Last30 => (today.AddDays(-29), today),
            _ => (null, null)   // All time: no date limit, and both boxes say so by being empty.
        };
    }

    private static DateTime TodayDate() =>
        DateTime.ParseExact(Clock.Today(), DateFormat, CultureInfo.InvariantCulture);

    // Ordinary entry still opens on the last 30 days. A linked event may be older: narrow
    // by its immutable source and clear BOTH visible date limits instead of guessing a day.
    public void ShowCashShiftEvent(ShiftAuditTarget target)
    {
        _shiftTarget = target;
        SearchText = string.Empty;
        SelectedModule = "Cash";
        SelectedAction = string.Empty;
        SelectRange(AllTime);
    }

    public void RefreshAccess()
    {
        var access = _services.AuditHistory.CheckAccess(_user);
        if (!access.Ok)
        {
            Selected = null;
            Rows.Clear();
            _page = null;
            CanExport = false;
            CountText = "0 line(s)";
            StatusText = access.Error ?? "Current Audit access is required.";
            IsStatusError = true;
            return;
        }
        CanExport = _page is not null && _page.Rows.Count > 0 && HasDownloadGrants;
        if (_page is not null && _page.Rows.Any(row => row.DetailKnown != access.Value)) Load();
    }

    private bool HasDownloadGrants => _services.Permissions.Can(_user, Area11.Core.Services.Modules.AuditExport)
        && _services.Permissions.Can(_user, Area11.Core.Services.Modules.Import);

    private void Load()
    {
        var filter = new AuditFilter
        {
            ShiftTarget = _shiftTarget,
            Search = SearchText,
            Module = SelectedModule,
            Action = SelectedAction,
            Limit = PageSize
        };

        var (from, to) = Dates();

        filter.FromDate = from;
        filter.ToDate = to;

        // A result from the previous filter must not remain visible beneath a new one. Clearing the
        // selection also hides its old/new values; nothing here writes back to the audit or business
        // tables, and the next explicit row selection builds a fresh read-only snapshot.
        Selected = null;

        var answer = _services.AuditHistory.Read(filter, _user);

        Rows.Clear();
        Modules.Clear();
        Actions.Clear();

        if (!answer.Ok)
        {
            _page = null;
            CanExport = false;
            CountText = "0 line(s)";
            IsStatusError = true;
            StatusText = answer.Error ?? "The black box could not be read.";
            return;
        }

        var page = answer.Value!;
        _page = page;

        foreach (var row in page.Rows)
        {
            Rows.Add(row);
        }

        foreach (var module in page.Modules)
        {
            Modules.Add(module);
        }

        foreach (var action in page.Actions)
        {
            Actions.Add(action);
        }

        CountText = page.CountLabel;
        CanExport = page.Rows.Count > 0 && HasDownloadGrants;
        IsStatusError = false;

        if (_shiftTarget is { } target)
        {
            StatusText = target.Label + (page.Total == 1 ? " — original event selected. See the recorded time and details below."
                : page.IsEmpty ? " — no matching audit event. No other line was selected."
                : " — several entries match; no single event can be selected with certainty.")
                + " Clear returns to the ordinary black box.";
            if (page.Total == 1 && Rows.Count == 1) Selected = Rows[0];
            return;
        }

        StatusText = page.IsEmpty
            ? "Nothing matches this search. Widen the dates or clear the boxes."
            : "Newest line first. Select a line for its complete before/after state and safe correction "
              + "route. No history line can be edited or deleted (Spec 22.1).";
    }

    /// <summary>
    /// The days the page reads. When the owner picked real dates they win; "All time" keeps its
    /// old meaning - an empty pair, which the service reads as "no date limit".
    /// </summary>
    private (string From, string To) Dates()
    {
        // The two boxes are the filter. An empty one means "no limit on that side"; both empty
        // means every line ever kept, which is what "All time" now shows by clearing them.
        return (_fromDate?.ToString(DateFormat, CultureInfo.InvariantCulture) ?? string.Empty,
                _toDate?.ToString(DateFormat, CultureInfo.InvariantCulture) ?? string.Empty);
    }

    /// <summary>
    /// Rereads the same bounded filter with current access after the file dialog. New records may
    /// change the page since it was displayed; cached raw rows must not bypass revocation.
    /// </summary>
    private void Export()
    {
        if (_page is null || _page.Rows.Count == 0)
        {
            return;
        }

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Save the black box",
            FileName = "Area11-audit-" + Clock.Today() + ".csv",
            DefaultExt = ".csv",
            Filter = "CSV file (*.csv)|*.csv|All files (*.*)|*.*",
            AddExtension = true,
            OverwritePrompt = true
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            // UTF-8 WITH a BOM: without it Excel reads Urdu names as gibberish, and an export the
            // owner cannot read is not an export.
            var fresh = _services.AuditHistory.BuildCsv(_page.Filter, _user);
            if (!fresh.Ok || fresh.Value is null)
            {
                Load();
                StatusText = fresh.Error ?? "The audit CSV could not be prepared.";
                IsStatusError = true;
                return;
            }
            File.WriteAllText(dialog.FileName, fresh.Value, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

            IsStatusError = false;
            StatusText = "Current audit page saved to " + dialog.FileName;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            IsStatusError = true;
            StatusText = "The file could not be written. Close it if it is open in Excel, then try again. ("
                         + exception.Message + ")";
        }
    }
}
