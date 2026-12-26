using System.Collections.ObjectModel;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

/// <summary>
/// Stock → Purchase Bills. The list and detail are read-only projections of saved deliveries;
/// purchasing, drafts, posting and supplier settlement remain in their existing pages/services.
/// </summary>
public sealed class PurchaseHistoryViewModel : ObservableObject, IEmptyPage
{
    /// <summary>The frame's empty state is computed from this page's own rows and search box.</summary>
    public EmptyHint? EmptyHint => EmptyPage.When(Rows.Count == 0, "Purchase Bills",
        searched: SearchText.Trim().Length > 0);

    private const string AllMethods = "All methods";
    private const string AllStatuses = "All statuses";

    private readonly AppServices _services;
    private readonly User _user;
    private bool _checkingReadAccess;
    private bool _clearingPayload;
    private bool _suppressSelection;

    private PurchaseHistoryRow? _selected;
    private string _searchText = string.Empty;
    private string _fromText = string.Empty;
    private string _toText = string.Empty;
    private string _selectedMethod = AllMethods;
    private string _selectedStatus = AllStatuses;
    private string _countText = "0 purchase bills";
    private string _totalText = "Rs 0";
    private string _dueText = "-";
    private bool _hasSelection;
    private bool _canSeeCost = true;
    private string _selectedTitle = "Open a purchase bill to see its lines.";
    private string _supplierText = string.Empty;
    private string _supplierInvoiceText = string.Empty;
    private string _dateText = string.Empty;
    private string _createdText = string.Empty;
    private string _notesText = string.Empty;
    private string _subtotalLabel = "-";
    private string _discountLabel = "-";
    private string _totalLabel = "-";
    private string _paidLabel = "-";
    private string _dueLabel = "-";
    private string _advanceLabel = "-";
    private string _methodLabel = "-";
    private string _statusLabel = "-";
    private string _paymentNote = string.Empty;
    private string _extraFieldsText = string.Empty;
    private string _statusText = "Choose a date range, then select a purchase bill.";
    private bool _isStatusError;
    private bool _hasNotes;
    private bool _hasExtraFields;
    private bool _hasDiscount;
    private bool _hasAdvance;

    public PurchaseHistoryViewModel(AppServices services, User user)
    {
        _services = services;
        _user = user;
        _fromText = Clock.DateDaysAgo(PurchaseHistoryService.DefaultDays);
        _toText = Clock.Today();

        RefreshCommand = new RelayCommand(Load);
        TodayCommand = new RelayCommand(() => SetRange(0));
        WeekCommand = new RelayCommand(() => SetRange(6));
        MonthCommand = new RelayCommand(() => SetRange(PurchaseHistoryService.DefaultDays));
        AllCommand = new RelayCommand(() =>
        {
            _fromText = "1900-01-01";
            _toText = Clock.Today();
            Load();
        });
        ClearCommand = new RelayCommand(Clear);
        Load();
    }

    public ObservableCollection<PurchaseHistoryRow> Rows { get; } = new();
    public ObservableCollection<PurchaseHistoryLine> Lines { get; } = new();
    public ObservableCollection<PurchaseHistoryPayment> Payments { get; } = new();

    public IReadOnlyList<string> Methods { get; } = new[]
    {
        AllMethods, "Cash", "Online", "Credit / khata", "Split", "Not recorded (older bills)"
    };

    public IReadOnlyList<string> Statuses { get; } = new[]
    {
        AllStatuses, "Paid", "Part paid", "Unpaid", "Advance", "Void"
    };

    public RelayCommand RefreshCommand { get; }
    public RelayCommand TodayCommand { get; }
    public RelayCommand WeekCommand { get; }
    public RelayCommand MonthCommand { get; }
    public RelayCommand AllCommand { get; }
    public RelayCommand ClearCommand { get; }

    public string SearchText { get => _searchText; set => SetProperty(ref _searchText, value); }
    public string FromText { get => _fromText; set => SetProperty(ref _fromText, value); }
    public string ToText { get => _toText; set => SetProperty(ref _toText, value); }
    public string SelectedMethod { get => _selectedMethod; set => SetProperty(ref _selectedMethod, value); }
    public string SelectedStatus { get => _selectedStatus; set => SetProperty(ref _selectedStatus, value); }

    public string CountText { get => _countText; private set => SetProperty(ref _countText, value); }
    public string TotalText { get => _totalText; private set => SetProperty(ref _totalText, value); }
    public string DueText { get => _dueText; private set => SetProperty(ref _dueText, value); }

    public PurchaseHistoryRow? Selected
    {
        get => _selected;
        set
        {
            if (!SetProperty(ref _selected, value)) return;
            HasSelection = value is not null;
            if (_suppressSelection) return;
            if (value is null) ClearDetail();
            else Open();
        }
    }

    public bool HasSelection { get => _hasSelection; private set => SetProperty(ref _hasSelection, value); }
    public bool CanSeeCost { get => _canSeeCost; private set => SetProperty(ref _canSeeCost, value); }
    public string FinancialVisibilityText => CanSeeCost
        ? "Amounts are the saved purchase-entry snapshot, not a later supplier settlement allocation."
        : "Amounts and payment details are hidden without View Purchase Cost and the main financial-visibility switch.";

    public string SelectedTitle { get => _selectedTitle; private set => SetProperty(ref _selectedTitle, value); }
    public string SupplierText { get => _supplierText; private set => SetProperty(ref _supplierText, value); }
    public string SupplierInvoiceText { get => _supplierInvoiceText; private set => SetProperty(ref _supplierInvoiceText, value); }
    public string DateText { get => _dateText; private set => SetProperty(ref _dateText, value); }
    public string CreatedText { get => _createdText; private set => SetProperty(ref _createdText, value); }
    public string NotesText { get => _notesText; private set { if (SetProperty(ref _notesText, value)) OnPropertyChanged(nameof(HasNotes)); } }
    public bool HasNotes { get => _hasNotes; private set => SetProperty(ref _hasNotes, value); }
    public string SubtotalLabel { get => _subtotalLabel; private set => SetProperty(ref _subtotalLabel, value); }
    public string DiscountLabel { get => _discountLabel; private set => SetProperty(ref _discountLabel, value); }
    public string TotalLabel { get => _totalLabel; private set => SetProperty(ref _totalLabel, value); }
    public string PaidLabel { get => _paidLabel; private set => SetProperty(ref _paidLabel, value); }
    public string DueLabel { get => _dueLabel; private set => SetProperty(ref _dueLabel, value); }
    public string AdvanceLabel { get => _advanceLabel; private set => SetProperty(ref _advanceLabel, value); }
    public string MethodLabel { get => _methodLabel; private set => SetProperty(ref _methodLabel, value); }
    public string StatusLabel { get => _statusLabel; private set => SetProperty(ref _statusLabel, value); }
    public string PaymentNote { get => _paymentNote; private set => SetProperty(ref _paymentNote, value); }
    public string ExtraFieldsText { get => _extraFieldsText; private set { if (SetProperty(ref _extraFieldsText, value)) OnPropertyChanged(nameof(HasExtraFields)); } }
    public bool HasExtraFields { get => _hasExtraFields; private set => SetProperty(ref _hasExtraFields, value); }
    public bool HasDiscount { get => _hasDiscount; private set => SetProperty(ref _hasDiscount, value); }
    public bool HasAdvance { get => _hasAdvance; private set => SetProperty(ref _hasAdvance, value); }
    public string StatusText { get => _statusText; private set => SetProperty(ref _statusText, value); }
    public bool IsStatusError { get => _isStatusError; private set => SetProperty(ref _isStatusError, value); }

    /// <summary>Re-checks the current stored account, not a forged role supplied by the UI.</summary>
    public bool RefreshReadAccess()
    {
        if (_checkingReadAccess || _clearingPayload) return false;
        _checkingReadAccess = true;
        try
        {
            var access = _services.PurchaseHistory.CheckReadAccess(_user);
            if (!access.Ok || access.Value is null)
            {
                CanSeeCost = false;
                OnPropertyChanged(nameof(FinancialVisibilityText));
                ClearHistoryPayload();
                SetStatus(access.Error ?? "Current purchase history access could not be checked.", true);
                return false;
            }
            var costKnown = access.Value.CostKnown;
            var visibilityChanged = CanSeeCost != costKnown;
            CanSeeCost = costKnown;
            OnPropertyChanged(nameof(FinancialVisibilityText));
            if (visibilityChanged)
            {
                // A row loaded under an earlier cost grant must never remain readable after the
                // grant or the main financial-visibility switch is revoked.
                ClearHistoryPayload();
                SetStatus("Financial visibility changed. Press Search to reload the permitted purchase bills.", true);
            }
            return true;
        }
        finally { _checkingReadAccess = false; }
    }

    public void Load()
    {
        if (!RefreshReadAccess()) return;
        var page = _services.PurchaseHistory.Search(_user, new PurchaseHistoryFilter
        {
            Search = SearchText,
            From = FromText,
            To = ToText,
            Method = MethodValue(),
            Status = StatusValue()
        });
        if (!page.Ok || page.Value is null)
        {
            ClearHistoryPayload();
            SetStatus(page.Error ?? "The purchase bill history could not be read.", true);
            return;
        }

        var value = page.Value;
        ClearHistoryPayload();
        foreach (var row in value.Rows) Rows.Add(row);
        CountText = value.CountLabel;
        TotalText = value.TotalLabel;
        DueText = value.DueLabel;
        CanSeeCost = value.CostKnown;
        OnPropertyChanged(nameof(FinancialVisibilityText));

        if (value.FilterProblem.Length > 0)
        {
            SetStatus(value.FilterProblem, true);
            return;
        }
        SetStatus(value.IsEmpty
            ? "No purchase bills in this range. Try All or widen the dates."
            : "Newest entries are first. Select a row for its complete bill-like detail.", false);
    }

    private void Open()
    {
        if (!RefreshReadAccess()) return;
        var selected = Selected;
        if (selected is null) { ClearDetail(); return; }

        var opened = _services.PurchaseHistory.Open(_user, selected.Id);
        if (!opened.Ok || opened.Value is null)
        {
            ClearDetail();
            SetStatus(opened.Error ?? "That purchase bill could not be opened.", true);
            return;
        }

        var detail = opened.Value;
        var purchase = detail.Purchase;
        Lines.Clear();
        Payments.Clear();
        foreach (var line in detail.Lines) Lines.Add(line);
        foreach (var payment in detail.Payments) Payments.Add(payment);

        SelectedTitle = detail.TitleLabel;
        SupplierText = purchase.SupplierLabel + (string.IsNullOrWhiteSpace(purchase.SupplierPhone)
            ? string.Empty : " · " + purchase.SupplierPhone);
        SupplierInvoiceText = purchase.SupplierInvoiceLabel;
        DateText = "Supplier bill date: " + purchase.SupplierDateLabel;
        CreatedText = "Entered: " + purchase.EnteredLabel;
        NotesText = purchase.Notes;
        HasNotes = purchase.HasNotes;
        SubtotalLabel = purchase.SubtotalLabel;
        DiscountLabel = purchase.DiscountLabel;
        TotalLabel = purchase.TotalLabel;
        PaidLabel = purchase.PaidLabel;
        DueLabel = purchase.DueLabel;
        AdvanceLabel = purchase.AdvanceLabel;
        MethodLabel = purchase.MethodLabel;
        StatusLabel = purchase.StatusLabel;
        PaymentNote = detail.PaymentNote;
        HasDiscount = purchase.HasDiscount;
        HasAdvance = purchase.HasAdvance;
        CanSeeCost = purchase.CostKnown;
        OnPropertyChanged(nameof(FinancialVisibilityText));

        var extras = _services.CustomFields.DescribeValues(_user, CustomFieldEntity.Purchase, selected.Id);
        ExtraFieldsText = extras.Ok && extras.Value is not null
            ? string.Join("\n", extras.Value.Select(line => line.Display)) : string.Empty;
        HasExtraFields = ExtraFieldsText.Length > 0;

        SetStatus("Read-only bill detail. No purchase, draft or supplier payment was changed.", false);
    }

    private void ClearHistoryPayload()
    {
        if (_clearingPayload) return;
        _clearingPayload = true;
        try
        {
            _suppressSelection = true;
            Selected = null;
            Rows.Clear();
            ClearDetail();
            CountText = "-";
            TotalText = "-";
            DueText = "-";
        }
        finally
        {
            _suppressSelection = false;
            _clearingPayload = false;
        }
    }

    private void ClearDetail()
    {
        Lines.Clear();
        Payments.Clear();
        SelectedTitle = "Open a purchase bill to see its lines.";
        SupplierText = string.Empty;
        SupplierInvoiceText = string.Empty;
        DateText = string.Empty;
        CreatedText = string.Empty;
        NotesText = string.Empty;
        HasNotes = false;
        SubtotalLabel = DiscountLabel = TotalLabel = PaidLabel = DueLabel = AdvanceLabel = "-";
        MethodLabel = StatusLabel = "-";
        PaymentNote = string.Empty;
        ExtraFieldsText = string.Empty;
        HasExtraFields = false;
        HasDiscount = HasAdvance = false;
    }

    private void Clear()
    {
        SearchText = string.Empty;
        SelectedMethod = AllMethods;
        SelectedStatus = AllStatuses;
        FromText = Clock.DateDaysAgo(PurchaseHistoryService.DefaultDays);
        ToText = Clock.Today();
        Load();
    }

    private void SetRange(int daysBack)
    {
        FromText = Clock.DateDaysAgo(daysBack);
        ToText = Clock.Today();
        Load();
    }

    private string MethodValue() => SelectedMethod switch
    {
        "Cash" => "cash",
        "Online" => "online",
        "Credit / khata" => "credit",
        "Split" => "split",
        "Not recorded (older bills)" => "legacy",
        _ => string.Empty
    };

    private string StatusValue() => SelectedStatus switch
    {
        "Paid" => "paid",
        "Part paid" => "partial",
        "Unpaid" => "unpaid",
        "Advance" => "advance",
        "Void" => "void",
        _ => string.Empty
    };

    private void SetStatus(string text, bool isError)
    {
        StatusText = text;
        IsStatusError = isError;
    }
}
