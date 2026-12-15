using System.Collections.ObjectModel;
using System.Windows.Controls;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

/// <summary>
/// The alert board (F-24, reshaped by D-50). Two lists:
///   • live alerts - what is wrong right now, each row marked **Reminder** (anybody may put it away
///     with one click) or **Owner only** (money or stock is wrong; the owner writes the reason);
///   • ended alerts - every reason the owner ever wrote, with a button to bring one back.
///
/// Only the owner sees the reason box and the buttons: everybody else is told, in plain words, that
/// the owner has to end it (U-31). The rule itself is enforced in <see cref="AlertService"/>, so a
/// hidden button is never the security.
/// </summary>
public sealed class AlertsViewModel : ObservableObject, IEmptyPage
{
    /// <summary>
    /// Why this page has nothing on it, in the shop's words (v0.33.0, D-89). **Null when it
    /// has rows**, so nothing in this page has to keep a second flag in step with its list.
    /// Uses the full live list, not the filtered view, so a filter that hides everything
    /// never claims the board itself is empty.
    /// </summary>
    public EmptyHint? EmptyHint => EmptyPage.When(SelectedTab == 0 && _allLive.Count + Ended.Count == 0, "Alerts");

    private readonly AppServices _services;
    private readonly User _user;
    private readonly Action? _onChanged;
    private readonly Action<AlertRow>? _openShift;
    private readonly Action<AlertRow>? _openAudit;
    private readonly Action<AlertRow>? _openStock;
    private readonly Action<AlertRow>? _openStockTake;

    private readonly List<AlertRow> _allLive = new();

    private string _statusText = "Every alert stays until the owner ends it with a written reason.";
    private bool _isStatusError;
    private string _reasonText = string.Empty;
    private AlertRow? _selected;
    private int _selectedFilterIndex;

    /// <param name="onChanged">
    /// Called after an alert is ended or brought back, so the red bar in the window frame updates
    /// immediately instead of waiting for the next page change.
    /// </param>
    /// <param name="openShift">
    /// Portion 14: walks to the drawer's page for a shift alert. Passed by the shell, the way the
    /// dashboard's links travel - this page never reaches for the frame itself.
    /// </param>
    /// <param name="openAudit">
    /// Cash/shift alerts open the black box (audit page) when the user has audit access.
    /// </param>
    /// <param name="openStock">
    /// Existing Stock/expiry alerts open the Products page with the same medicine selected.
    /// </param>
    /// <param name="openStockTake">
    /// A Stock Take mismatch opens its exact open session and the counted product line.
    /// </param>
    public AlertsViewModel(AppServices services, User user, Action? onChanged = null, Action<AlertRow>? openShift = null,
        Action<AlertRow>? openAudit = null, Action<AlertRow>? openStock = null, Action<AlertRow>? openStockTake = null)
    {
        _services = services;
        _user = user;
        _onChanged = onChanged;
        _openShift = openShift;
        _openAudit = openAudit;
        _openStock = openStock;
        _openStockTake = openStockTake;

        RefreshCommand = new RelayCommand(() => { Load(); _onChanged?.Invoke(); });
        DismissCommand = new RelayCommand(Dismiss);
        DismissLightCommand = new RelayCommand(DismissLight);
        RestoreCommand = new RelayCommand(Restore);
        OpenShiftCommand = new RelayCommand(OpenShiftRow);
        OpenRowCommand = new RelayCommand<AlertRow>(OpenRow);
        RowMenu = BuildRowMenu();
        EndedMenu = BuildEndedMenu();

        Load();
    }

    public ObservableCollection<AlertRow> Live { get; } = new();

    public ObservableCollection<AlertRow> Ended { get; } = new();

    /// <summary>
    /// The board's one right-click menu. It is built here, not in XAML, so it is the page's own
    /// object: WPF instantiates a ContextMenu outside the tree (its DataContext is never inherited),
    /// and a menu declared in the page therefore cannot reach Refresh/Dismiss. This menu keeps a
    /// plain reference to the page, and the grid selects the clicked line before the menu opens.
    /// </summary>
    public ContextMenu RowMenu { get; }

    /// <summary>The ended list's menu: one door, "bring it back" - the same button as the card below.</summary>
    public ContextMenu EndedMenu { get; }

    public RelayCommand RefreshCommand { get; }

    public RelayCommand DismissCommand { get; }

    /// <summary>Puts a reminder away - no reason, any signed-in person (D-50).</summary>
    public RelayCommand DismissLightCommand { get; }

    public RelayCommand RestoreCommand { get; }

    /// <summary>Portion 14: shift alerts open the drawer's page; the rest stay put, and say so.</summary>
    public RelayCommand OpenShiftCommand { get; }

    /// <summary>
    /// Double-click / right-click on ONE named row. The grid's right click selects the row first,
    /// and this door takes the row it was given - so a menu can never act on a line that was picked
    /// a minute earlier. Passing no row means "the selected line", which the menus use.
    /// </summary>
    public RelayCommand<AlertRow> OpenRowCommand { get; }

    /// <summary>Filter box index: 0 = All, 1 = Cash / Shift, 2 = Stock / Expiry, 3 = Other.</summary>
    public int SelectedFilterIndex
    {
        get => _selectedFilterIndex;
        set
        {
            var wanted = value < 0 || value > InformationFilter ? 0 : value;

            if (SetProperty(ref _selectedFilterIndex, wanted))
            {
                ApplyFilter();
                OnPropertyChanged(nameof(IsAllFilter));
                OnPropertyChanged(nameof(IsCashShiftFilter));
                OnPropertyChanged(nameof(IsStockFilter));
                OnPropertyChanged(nameof(IsRestFilter));
                OnPropertyChanged(nameof(IsUrgentFilter));
                OnPropertyChanged(nameof(IsInformationFilter));
            }
        }
    }

    /// <summary>True when the "All" chip is the chosen filter.</summary>
    public bool IsAllFilter
    {
        get => _selectedFilterIndex == 0;
        set { if (value) SelectedFilterIndex = 0; }
    }

    public bool IsCashShiftFilter
    {
        get => _selectedFilterIndex == 1;
        set { if (value) SelectedFilterIndex = 1; }
    }

    public bool IsStockFilter
    {
        get => _selectedFilterIndex == 2;
        set { if (value) SelectedFilterIndex = 2; }
    }

    public bool IsRestFilter
    {
        get => _selectedFilterIndex == 3;
        set { if (value) SelectedFilterIndex = 3; }
    }

    public const int UrgentFilter = 4;
    public const int InformationFilter = 5;
    public bool IsUrgentFilter
    {
        get => SelectedFilterIndex == UrgentFilter;
        set { if (value) SelectedFilterIndex = UrgentFilter; }
    }
    public bool IsInformationFilter
    {
        get => SelectedFilterIndex == InformationFilter;
        set { if (value) SelectedFilterIndex = InformationFilter; }
    }

    private int _selectedTab;
    public int SelectedTab
    {
        get => _selectedTab;
        set
        {
            if (!SetProperty(ref _selectedTab, value)) return;
            if (value == 1) LoadExpiryDiary();
            OnPropertyChanged(nameof(EmptyHint));
        }
    }
    public IReadOnlyList<ExpiryDiaryRow> ExpiryDiary { get; private set; } = Array.Empty<ExpiryDiaryRow>();
    public string ExpiryMessage { get; private set; } = string.Empty;
    private void LoadExpiryDiary()
    {
        var result = _services.Stock.ExpiryDiary(_user);
        ExpiryDiary = result.Value is { } rows && result.Ok ? rows : Array.Empty<ExpiryDiaryRow>();
        ExpiryMessage = !result.Ok ? result.Error ?? "Expiry dates unavailable."
            : ExpiryDiary.Count == 0 ? "No dated batches on the shelf." : "Dated batches on the shelf, earliest expiry first.";
        OnPropertyChanged(nameof(ExpiryDiary));
        OnPropertyChanged(nameof(ExpiryMessage));
    }

    public bool IsOwner => _user.IsOwner;

    /// <summary>
    /// Who sees the "end an alert" panel (D-150): the owner, or a person the owner has ticked the
    /// "End alerts" permission for in Staff. Deliberately not <c>CanManage</c> - a manager without the
    /// tick must not be shown a button the service will refuse. The service still decides; this only
    /// keeps the screen from lying.
    /// </summary>
    public bool CanDismissAlerts => _user.IsOwner || _services.Permissions.Can(_user, Modules.AlertsDismiss);

    public bool IsNotDismisser => !CanDismissAlerts;

    public bool IsNotOwner => !_user.IsOwner;

    public string SummaryText { get; private set; } = "Nothing needs attention.";

    public string ReasonText
    {
        get => _reasonText;
        set => SetProperty(ref _reasonText, value);
    }

    public bool ShowSnooze => Selected is { IsEnded: false, ExpiryBatches.Count: > 0 };
    public IReadOnlyList<int> SnoozeChoices { get; } = new[] { 1, 5, 7 };
    private int _snoozeDays = AlertService.DefaultSnoozeDays;
    public int SnoozeDays { get => _snoozeDays; set => SetProperty(ref _snoozeDays, value); }
    private ExpiryAlertBatch? _batch;
    public ExpiryAlertBatch? SelectedBatch { get => _batch; set => SetProperty(ref _batch, value); }

    public AlertRow? Selected
    {
        get => _selected;
        set
        {
            if (SetProperty(ref _selected, value))
            {
                OnPropertyChanged(nameof(SelectedCaption));
                OnPropertyChanged(nameof(CanPutAway));
                OnPropertyChanged(nameof(ShowSnooze));
                SelectedBatch = value?.ExpiryBatches.Count == 1 ? value.ExpiryBatches[0] : null;
                SnoozeDays = AlertService.DefaultSnoozeDays;
            }
        }
    }

    public string SelectedCaption => _selected is null
        ? "Pick an alert above. A reminder can be put away by anyone; anything else needs the owner and a reason."
        : _selected.IsLight
            ? $"{_selected.TypeLabel}: {_selected.Title} - a reminder, so anybody may put it away."
            : $"{_selected.TypeLabel}: {_selected.Title}";

    /// <summary>True when the picked row is a reminder, so "Put away" is the right button for it.</summary>
    public bool CanPutAway => _selected is { IsLight: true, IsEnded: false };

    /// <summary>
    /// The chosen box has nothing in it, but the board does. The grid is empty then, and an empty
    /// grid with no words is the thing the owner reads as "the alerts are gone".
    /// </summary>
    public bool ShowFilterEmpty => Live.Count == 0 && _allLive.Count > 0;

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

    public void Load()
    {
        if (SelectedTab == 1) LoadExpiryDiary();
        var report = _services.Alert.Report(_user);

        _allLive.Clear();
        foreach (var alert in report.Live)
        {
            _allLive.Add(new AlertRow(alert));
        }

        Ended.Clear();
        foreach (var alert in _services.Alert.Ended(_user))
        {
            Ended.Add(new AlertRow(alert));
        }

        ApplyFilter();

        // The sentence comes from the model, so the board and the bell can never word it differently.
        SummaryText = report.LiveCount == 0
            ? "Nothing needs attention. Ended alerts stay on record below."
            : report.SummaryText + $" ({report.SeriousCount} for the owner, {report.LightCount} reminder(s))";

        OnPropertyChanged(nameof(SummaryText));
        OnPropertyChanged(nameof(SelectedCaption));
        OnPropertyChanged(nameof(EmptyHint));
    }

    /// <summary>
    /// One door only: "End this alert". The owner's second correction (Point 2) took BOTH the
    /// "put this reminder away" box and the "open" box out of this menu - its words were "only
    /// 'end, with a reason' is left". Opening still has its own doors: a double-click on the row
    /// and the button on the right; the ended list keeps its own "bring it back" menu.
    /// </summary>
    private ContextMenu BuildRowMenu()
    {
        var menu = new ContextMenu();
        menu.Items.Add(new MenuItem { Header = "End this alert (with a reason)", Command = DismissCommand });
        return menu;
    }

    private ContextMenu BuildEndedMenu()
    {
        var menu = new ContextMenu();
        menu.Items.Add(new MenuItem { Header = "Bring this alert back", Command = RestoreCommand });
        return menu;
    }

    /// <summary>Rebuilds the visible live list from the full list according to the filter box.</summary>
    private void ApplyFilter()
    {
        Live.Clear();
        foreach (var row in _allLive)
        {
            if (_selectedFilterIndex == 1 && !IsCashShift(row)) continue;
            if (_selectedFilterIndex == 2 && !IsStockExpiry(row)) continue;
            if (_selectedFilterIndex == 3 && (IsCashShift(row) || IsStockExpiry(row))) continue;
            if (_selectedFilterIndex == UrgentFilter && !row.IsUrgentBell) continue;
            if (_selectedFilterIndex == InformationFilter && row.IsUrgentBell) continue;
            Live.Add(row);
        }

        Selected = Live.FirstOrDefault();
        OnPropertyChanged(nameof(EmptyHint));
        OnPropertyChanged(nameof(ShowFilterEmpty));
    }

    /// <summary>Cash and drawer alerts - the list itself lives in AlertItem, one list only.</summary>
    internal static bool IsCashShift(AlertRow row) => AlertItem.IsCashShiftType(row.Type);

    /// <summary>Everything the shelf is about - the list itself lives in AlertItem.</summary>
    internal static bool IsStockExpiry(AlertRow row) => AlertItem.IsStockType(row.Type);

    private string? SelectedActionKey()
    {
        if (Selected is not { IsEnded: false } row) return null;
        if (!ShowSnooze) return row.Key;
        return SelectedBatch != null && row.ExpiryBatches.Contains(SelectedBatch) ? SelectedBatch.Key : null;
    }

    private void Dismiss()
    {
        // The role check lives in AlertService, not here: the owner may end any alert, and a manager
        // may end exactly one - the drawer somebody walked away from (owner's answer 6A). A second
        // copy of that rule in the window would drift from the first one.

        if (Selected is null)
        {
            SetStatus("Pick the alert you want to end.", true);
            return;
        }

        if (SelectedActionKey() is not string key)
        {
            SetStatus("Select a live alert and, for expiry, one batch to snooze.", true);
            return;
        }
        var snoozeMessage = ShowSnooze
            ? $"{SelectedBatch!.Label} selected — this product's {Selected.TypeLabel.ToLowerInvariant()} alert is snoozed on this computer for {SnoozeDays} day(s)."
            : null;
        var result = _services.Alert.Dismiss(_user, key, ReasonText, SnoozeDays);

        if (!result.Ok)
        {
            SetStatus(result.Error ?? "The alert could not be ended.", true);
            return;
        }

        var caption = $"{Selected.TypeLabel}: {Selected.Title}";
        ReasonText = string.Empty;
        Load();
        _onChanged?.Invoke();
        SetStatus(snoozeMessage ?? $"{caption} - ended. Your reason is on record.", false);
    }

    /// <summary>
    /// The light door. It is on the board as well as in the bell, because a cashier who opens the
    /// board should not be sent away to find the bell for a reminder. The service still decides:
    /// a serious key is refused here exactly as it is there.
    /// </summary>
    private void DismissLight()
    {
        if (Selected is null)
        {
            SetStatus("Pick the reminder you want to put away.", true);
            return;
        }

        var caption = $"{Selected.TypeLabel}: {Selected.Title}";
        if (SelectedActionKey() is not string key)
        {
            SetStatus("Select a live alert and, for expiry, one batch to snooze.", true);
            return;
        }
        var snoozeMessage = ShowSnooze
            ? $"{SelectedBatch!.Label} selected — this product's {Selected.TypeLabel.ToLowerInvariant()} alert is snoozed on this computer for {SnoozeDays} day(s)."
            : null;
        var result = _services.Alert.DismissLight(_user, key, SnoozeDays);

        if (!result.Ok)
        {
            SetStatus(result.Error ?? "The reminder could not be closed.", true);
            return;
        }

        Load();
        _onChanged?.Invoke();
        SetStatus(snoozeMessage ?? $"{caption} - put away. The problem itself is unchanged.", false);
    }

    /// <summary>
    /// Portion 14: a shift alert travels to the Shift page, where the drawer differences are kept.
    /// Any other alert has no drawer to show, so the link says so instead of walking nowhere.
    /// </summary>
    private void OpenShiftRow()
    {
        if (Selected is null)
        {
            SetStatus("Pick the alert you want to open.", true);
            return;
        }

        if (!IsShiftAlert(Selected))
        {
            SetStatus("Only shift alerts open the Shift page; this one has no drawer to show.", false);
            return;
        }

        _openShift?.Invoke(Selected);
    }

    internal static bool IsShiftAlert(AlertRow row) => AlertItem.IsCashShiftType(row.Type);

    /// <summary>
    /// Double-click / right-click Open. Cash/shift goes to the black box when the user has audit
    /// access; Stock Take mismatches go to the exact counted session/line; existing Stock/expiry
    /// alerts still go to Products with the same medicine. Everything else stays put.
    /// </summary>
    private void OpenRow(AlertRow? row)
    {
        // A double-click hands over the row under the pointer; a right-click menu has no row to
        // pass, so it uses the line the menu was opened on - the grid selected it first.
        row ??= Selected;

        if (row is null)
        {
            SetStatus("Pick the alert you want to open.", true);
            return;
        }

        if (IsCashShift(row))
        {
            var access = _services.AuditHistory.CheckAccess(_user);
            if (!access.Ok || !access.Value)
            {
                SetStatus("You do not have access to this section.", false);
                return;
            }

            _openAudit?.Invoke(row);
            return;
        }

        if (row.Type == AlertService.TypeStockMismatch)
        {
            if (!_services.Permissions.Can(_user, Modules.StockTake))
            {
                SetStatus("You do not have permission to review Stock Takes.", false);
                return;
            }

            if (row.StockTakeSessionId <= 0 || row.StockTakeLineId <= 0 || row.ProductId <= 0 || _openStockTake is null)
            {
                SetStatus("This mismatch no longer identifies its exact open Stock Take line. Refresh the alert board.", true);
                return;
            }

            _openStockTake.Invoke(row);
            return;
        }

        if (IsStockExpiry(row))
        {
            if (!_services.Permissions.Can(_user, Modules.Products))
            {
                SetStatus("You do not have access to this section.", false);
                return;
            }

            // Each product-based Stock/expiry item names one medicine; its batch choices remain
            // beneath that stable product identity. A line with no medicine has nothing to highlight.
            if (row.ProductIds.Count == 0)
            {
                SetStatus("This line does not name one medicine, so there is no shelf to show.", false);
                return;
            }

            _openStock?.Invoke(row);
            return;
        }

        SetStatus("This alert has no direct page; it stays on the board.", false);
    }

    private void Restore()
    {
        if (Selected is null || !Selected.IsEnded)
        {
            SetStatus("Pick an ended alert from the lower list first.", true);
            return;
        }

        var result = _services.Alert.Restore(_user, Selected.Key, Selected.DismissalId);

        if (!result.Ok)
        {
            SetStatus(result.Error ?? "The alert could not be brought back.", true);
            return;
        }

        var caption = $"{Selected.TypeLabel}: {Selected.Title}";
        Load();
        _onChanged?.Invoke();
        SetStatus($"{caption} is back on the board.", false);
    }

    private void SetStatus(string message, bool isError)
    {
        StatusText = message;
        IsStatusError = isError;
    }
}

/// <summary>One alert line. Read-only: every action is a command on the page, not on the row.</summary>
public sealed class AlertRow
{
    public AlertRow(AlertItem alert)
    {
        Key = alert.Key;
        Type = alert.Type;
        EntityId = alert.EntityId;
        DismissalId = alert.DismissalId;
        ProductId = alert.ProductId;
        ProductIds = alert.ProductIds.ToList();
        StockTakeSessionId = alert.StockTakeSessionId;
        StockTakeLineId = alert.StockTakeLineId;
        ExpiryBatches = alert.ExpiryBatches;
        IsUrgentBell = alert.IsUrgentBell;
        StockLevel = alert.StockLevel;
        TypeLabel = StockLevel switch
        {
            1 => "L1 · Low stock", 2 => "L2 · Out of stock", 3 => "L3 · Minus stock", _ => alert.TypeLabel
        };
        Title = alert.Title;
        Detail = alert.Detail;
        IsEnded = alert.Ended;
        Reason = alert.Reason ?? string.Empty;
        EndedBy = alert.EndedBy ?? string.Empty;
        EndedAt = alert.EndedAt ?? string.Empty;
        IsCritical = alert.IsCritical;
        IsAmber = alert.IsAmber;
        IsGreen = alert.IsGreen;
        IsLight = alert.IsLight;
    }

    public string Key { get; }

    public string Type { get; }

    /// <summary>Representative shop entity id. Stable alert identity is <see cref="Key"/>.</summary>
    public int EntityId { get; }

    /// <summary>Stable row identity used only to restore one ended dismissal when history keys collide.</summary>
    public long DismissalId { get; }

    /// <summary>The medicine behind this alert, 0 when there is none. Point 2 opens it.</summary>
    public int ProductId { get; }

    /// <summary>One product id for a product-based Stock item; empty for a cash or non-product line.</summary>
    public IReadOnlyList<int> ProductIds { get; }

    /// <summary>The open Stock Take session to review for a mismatch; zero for other alert types.</summary>
    public int StockTakeSessionId { get; }

    /// <summary>The exact counted line to verify in that session; zero for other alert types.</summary>
    public int StockTakeLineId { get; }

    public IReadOnlyList<ExpiryAlertBatch> ExpiryBatches { get; }
    public bool IsUrgentBell { get; }
    public int StockLevel { get; }
    public string TypeLabel { get; }

    public string Title { get; }

    public string Detail { get; }

    public bool IsEnded { get; }

    public string Reason { get; }

    public string EndedBy { get; }

    public string EndedAt { get; }

    public bool IsCritical { get; }

    public bool IsAmber { get; }

    public bool IsGreen { get; }

    /// <summary>True = a reminder (anybody may close it). False = only the owner ends it.</summary>
    public bool IsLight { get; }

    /// <summary>The word in the Kind column: who is allowed to touch it.</summary>
    public string KindLabel => IsLight ? "Reminder" : "Owner only";
}
