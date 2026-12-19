using System.Collections.ObjectModel;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

/// <summary>
/// The sales history (F-52, Spec 12.3): find a bill, open it, print it again.
///
/// No rule lives here. <see cref="Area11.Core.Services.SaleHistoryService"/> decides what may be seen,
/// builds the paper with the same <c>ReceiptService</c> that printed the original, and writes the
/// reprint into the black box; this class carries the list, the filters, the preview and the buttons.
///
/// Why the preview is on this page: paper costs money and a wrong paper width loses the last column.
/// The owner sees the exact text that will print - at 32 or 48 characters - before he spends a slip.
/// </summary>
public sealed class SaleHistoryViewModel : ObservableObject, IEmptyPage
{
    /// <summary>
    /// Why this page has nothing on it, in the shop's words (v0.33.0, D-89). **Null when it
    /// has rows**, so nothing in this page has to keep a second flag in step with its list.
    /// </summary>
    public EmptyHint? EmptyHint => EmptyPage.When(Rows.Count == 0, "Bills", searched: SearchText.Trim().Length > 0);

    private readonly AppServices _services;
    private readonly User _user;

    private SaleHistoryRow? _selected;
    private SaleHistoryReturn? _selectedReturn;
    private List<SaleHistoryRow> _printSelection = new();
    private bool _canPrintSelection;
    private string _searchText = string.Empty;
    private string _fromText = string.Empty;
    private string _toText = string.Empty;
    private string _selectedMethod = AllMethods;
    private string _countText = "0 bills";
    private string _totalText = "Rs 0";
    private string _dueText = "Rs 0";
    private string _selectedTitle = "Open a bill to see its lines.";
    private string _previewText = string.Empty;
    private bool _hasSelection;
    private bool _canPrint;
    private string _subtotalLabel = "-";
    private string _discountLabel = "-";
    private string _taxLabel = "-";
    private string _roundOffLabel = "-";
    private string _totalLabel = "-";
    private string _paidLabel = "-";
    private string _dueLabel = "-";
    private string _extraFieldsText = string.Empty;
    private bool _hasDiscount;
    private bool _hasExtraDiscount;
    private bool _hasTax;
    private bool _hasRoundOff;
    private bool _hasReturns;
    private bool _hasPayments;
    private string _statusText = "Pick a range and press Search. Every bill in it can be printed again.";
    private bool _isStatusError;
    private bool _hasDriftHint;
    private string _driftHintText = string.Empty;
    private bool _onlyDisputed;
    private bool _showExceptionReport;
    private string _exceptionReportStatus = string.Empty;
    private SaleDisputeDetail? _disputeDetail;
    private SaleVoidRequestRow? _pendingVoidRequest;
    private string _disputeReasonCode = SaleExceptionService.DisputeReasonCodes[^1];
    private string _disputeReasonText = string.Empty;
    private string _disputeNoteKind = SaleExceptionService.NoteKind;
    private string _disputeNoteText = string.Empty;
    private string _resolutionChoice = SaleExceptionService.ResolutionValid;
    private string _resolutionReasonText = string.Empty;
    private string _writeoffAmountText = string.Empty;
    private string _voidReasonCode = SaleExceptionService.VoidReasonCodes[^1];
    private string _voidReasonText = string.Empty;

    private const string AllMethods = "All methods";

    public SaleHistoryViewModel(AppServices services, User user)
    {
        _services = services;
        _user = user;

        // The range the owner almost always wants: the last month, ending today.
        _fromText = Clock.DateDaysAgo(30);
        _toText = Clock.Today();

        RefreshCommand = new RelayCommand(Load);
        TodayCommand = new RelayCommand(() => SetRange(0));
        WeekCommand = new RelayCommand(() => SetRange(6));
        MonthCommand = new RelayCommand(() => SetRange(30));
        ClearCommand = new RelayCommand(Clear);
        PrintCommand = new RelayCommand(PrintAgain);
        PrintSelectionCommand = new RelayCommand(PrintSelection);
        PreviewCommand = new RelayCommand(Preview);
        WhatsAppCommand = new RelayCommand(SendOnWhatsApp);
        PrintReturnCommand = new RelayCommand(PrintSelectedReturn);
        PrintReturnWindowsCommand = new RelayCommand(PrintReturnWindows);
        FixTimeCommand = new RelayCommand(FixTime);
        DisputedFilterCommand = new RelayCommand(ToggleDisputedFilter);
        ExceptionReportCommand = new RelayCommand(ToggleExceptionReport);
        RaiseDisputeCommand = new RelayCommand(RaiseDispute, () => CanRaiseDispute);
        AddDisputeNoteCommand = new RelayCommand(AddDisputeNote, () => CanAddDisputeNote);
        ResolveDisputeCommand = new RelayCommand(ResolveDispute, () => CanResolveDispute);
        ApproveOverdueDisputeCommand = new RelayCommand(ApproveOverdueDispute, () => CanApproveOverdueDispute);
        RequestVoidCommand = new RelayCommand(RequestVoid, () => CanRequestVoid);
        ApproveVoidCommand = new RelayCommand(ApproveVoid, () => CanApproveVoid);

        Load();
    }

    public ObservableCollection<SaleHistoryRow> Rows { get; } = new();

    public ObservableCollection<SaleHistoryLine> Lines { get; } = new();

    public ObservableCollection<SaleHistoryPayment> Payments { get; } = new();

    public ObservableCollection<SaleHistoryReturn> Returns { get; } = new();

    public ObservableCollection<SaleExceptionReportRow> ExceptionRows { get; } = new();

    public ObservableCollection<SaleDisputeNote> DisputeNotes { get; } = new();

    public ObservableCollection<SaleDisputeApprovalRow> DisputeApprovals { get; } = new();

    public ObservableCollection<SaleDisputeResolutionRow> DisputeResolutions { get; } = new();

    public IReadOnlyList<string> DisputeReasons { get; } = SaleExceptionService.DisputeReasonCodes;
    public IReadOnlyList<string> VoidReasons { get; } = SaleExceptionService.VoidReasonCodes;
    public IReadOnlyList<string> DisputeNoteKinds { get; } = new[] { SaleExceptionService.NoteKind, SaleExceptionService.EvidenceKind };
    public IReadOnlyList<string> DisputeResolutionChoices { get; } = new[]
    {
        SaleExceptionService.ResolutionVoided, SaleExceptionService.ResolutionValid,
        SaleExceptionService.ResolutionWriteoff, SaleExceptionService.ResolutionEscalated
    };

    /// <summary>What the method drop-down offers; the first entry means "do not filter".</summary>
    public IReadOnlyList<string> Methods { get; } = new[]
    {
        AllMethods, "Cash", "Khata", "Online", "Card", "Split"
    };

    public RelayCommand RefreshCommand { get; }

    public RelayCommand TodayCommand { get; }

    public RelayCommand WeekCommand { get; }

    public RelayCommand MonthCommand { get; }

    public RelayCommand ClearCommand { get; }

    public RelayCommand PrintCommand { get; }

    /// <summary>Portion 11: the ticked bills, as one bulk job (the "Print selected" button).</summary>
    public RelayCommand PrintSelectionCommand { get; }

    /// <summary>Portion 11: the exact paper text on the screen before anything prints.</summary>
    public RelayCommand PreviewCommand { get; }

    /// <summary>Portion 12: the open bill as WhatsApp text plus a PDF the owner attaches by hand.</summary>
    public RelayCommand WhatsAppCommand { get; }

    /// <summary>Prints the return receipt of the row picked in the returns list.</summary>
    public RelayCommand PrintReturnCommand { get; }

    public RelayCommand PrintReturnWindowsCommand { get; }

    /// <summary>The owner-only modal that lists the wrongly-stamped bills and fixes them in one press.</summary>
    public RelayCommand FixTimeCommand { get; }

    public RelayCommand DisputedFilterCommand { get; }

    public RelayCommand ExceptionReportCommand { get; }

    public bool IsOwner => _user.IsOwner;
    public bool OnlyDisputed => _onlyDisputed;
    public string DisputedFilterLabel => _onlyDisputed ? "Show all bills" : "Open disputes";
    public bool CanReadExceptionReport => _services.Permissions.Can(_user, Modules.Sales)
        || _services.Permissions.Can(_user, Modules.Reports);
    public bool ShowExceptionReport
    {
        get => _showExceptionReport;
        set
        {
            if (SetProperty(ref _showExceptionReport, value) && value)
                LoadExceptionReport();
        }
    }
    public string ExceptionReportStatus
    {
        get => _exceptionReportStatus;
        private set => SetProperty(ref _exceptionReportStatus, value);
    }
    public bool HasDisputeRecord => _disputeDetail is not null || _selected?.HasDisputeHistory == true;
    public bool IsSelectedDisputed => _disputeDetail?.Dispute.IsOpen == true || _selected?.IsDisputed == true;
    public string DisputeBannerText => _disputeDetail is not null
        ? "DISPUTED · " + _disputeDetail.Dispute.AgingNotice + " · " + _disputeDetail.Dispute.ReasonCode + ": " + _disputeDetail.Dispute.ReasonText
        : _selected?.IsDisputed == true ? "DISPUTED · Refresh this bill to load its linked reason and history." : string.Empty;
    public string PendingVoidText => _pendingVoidRequest is null ? "No pending void request."
        : "Request " + _pendingVoidRequest.Id + " · " + _pendingVoidRequest.ApprovalLabel
          + " · " + _pendingVoidRequest.AmountLabel + " · by " + _pendingVoidRequest.RequestedByName
          + " · " + _pendingVoidRequest.RequestedAt + " · " + _pendingVoidRequest.ReasonCode + ": " + _pendingVoidRequest.ReasonText;
    public bool IsWriteoffResolution => _resolutionChoice == SaleExceptionService.ResolutionWriteoff;
    public bool CanRaiseDispute => _selected is not null && IsActiveSelected && !IsSelectedDisputed
        && _services.Permissions.Can(_user, Modules.Sales) && _services.Permissions.Can(_user, Modules.SalesDisputeRaise);
    public bool CanAddDisputeNote => _disputeDetail?.Dispute.IsOpen == true
        && _services.Permissions.Can(_user, Modules.Sales) && _services.Permissions.Can(_user, Modules.SalesDisputeRaise);
    public bool CanRequestVoid => _selected is not null && IsActiveSelected && !IsSelectedDisputed
        && _services.Permissions.Can(_user, Modules.Sales) && _services.Permissions.Can(_user, Modules.SalesVoidRequest);
    public bool CanApproveVoid => _pendingVoidRequest is not null
        && _pendingVoidRequest.SaleUserId is int sellerId && sellerId != _user.Id
        && _services.Permissions.Can(_user, Modules.Sales)
        && (_pendingVoidRequest.ApprovalMode == "same"
            ? HasSaleSupervisorAuthority && _services.Permissions.Can(_user, Modules.SalesVoidApproveSame)
            : _pendingVoidRequest.ApprovalMode == "large"
                ? (_user.IsOwner || HasSaleSupervisorAuthority) && _services.Permissions.Can(_user, Modules.SalesVoidApproveLarge)
                : _user.IsOwner && _services.Permissions.Can(_user, Modules.SalesVoidApproveCross));
    public bool CanResolveDispute => _disputeDetail?.Dispute.IsOpen == true && _user.IsOwner
        && _services.Permissions.Can(_user, Modules.Sales) && _services.Permissions.Can(_user, Modules.SalesDisputeResolve);
    public bool CanApproveOverdueDispute => IsSelectedDisputed && _disputeDetail?.Dispute.RequiresDualApproval == true
        && _disputeDetail.Dispute.SaleUserId is int disputeSellerId && disputeSellerId != _user.Id
        && HasSaleSupervisorAuthority && _services.Permissions.Can(_user, Modules.Sales)
        && _services.Permissions.Can(_user, Modules.SalesDisputeResolve);
    private bool HasSaleSupervisorAuthority => !_user.IsOwner
        && _services.Permissions.Can(_user, Modules.SalesSupervisor);
    private bool IsActiveSelected => _selected?.Status is "paid" or "partial" or "credit";

    public string DisputeReasonCode { get => _disputeReasonCode; set => SetProperty(ref _disputeReasonCode, value); }
    public string DisputeReasonText { get => _disputeReasonText; set => SetProperty(ref _disputeReasonText, value); }
    public string DisputeNoteKind { get => _disputeNoteKind; set => SetProperty(ref _disputeNoteKind, value); }
    public string DisputeNoteText { get => _disputeNoteText; set => SetProperty(ref _disputeNoteText, value); }
    public string ResolutionChoice
    {
        get => _resolutionChoice;
        set { if (SetProperty(ref _resolutionChoice, value)) OnPropertyChanged(nameof(IsWriteoffResolution)); }
    }
    public string ResolutionReasonText { get => _resolutionReasonText; set => SetProperty(ref _resolutionReasonText, value); }
    public string WriteoffAmountText { get => _writeoffAmountText; set => SetProperty(ref _writeoffAmountText, value); }
    public string VoidReasonCode { get => _voidReasonCode; set => SetProperty(ref _voidReasonCode, value); }
    public string VoidReasonText { get => _voidReasonText; set => SetProperty(ref _voidReasonText, value); }

    public RelayCommand RaiseDisputeCommand { get; }
    public RelayCommand AddDisputeNoteCommand { get; }
    public RelayCommand ResolveDisputeCommand { get; }
    public RelayCommand ApproveOverdueDisputeCommand { get; }
    public RelayCommand RequestVoidCommand { get; }
    public RelayCommand ApproveVoidCommand { get; }

    /// <summary>True when the computer clock stands far enough from true time to warn about.</summary>
    public bool HasDriftHint
    {
        get => _hasDriftHint;
        private set => SetProperty(ref _hasDriftHint, value);
    }

    public string DriftHintText
    {
        get => _driftHintText;
        private set => SetProperty(ref _driftHintText, value);
    }

    // ------------------------------ the filters ------------------------------

    public string SearchText
    {
        get => _searchText;
        set => SetProperty(ref _searchText, value);
    }

    public string FromText
    {
        get => _fromText;
        set => SetProperty(ref _fromText, value);
    }

    public string ToText
    {
        get => _toText;
        set => SetProperty(ref _toText, value);
    }

    public string SelectedMethod
    {
        get => _selectedMethod;
        set => SetProperty(ref _selectedMethod, value);
    }

    // ------------------------------ the list ------------------------------

    public SaleHistoryRow? Selected
    {
        get => _selected;
        set
        {
            if (!SetProperty(ref _selected, value))
            {
                return;
            }

            HasSelection = value is not null;
            CanPrint = value is not null;
            NotifyWorkflowState();
            Open();
        }
    }

    public bool CanPrint
    {
        get => _canPrint;
        private set => SetProperty(ref _canPrint, value);
    }

    /// <summary>True when two or more bills are ticked for the bulk buttons.</summary>
    public bool CanPrintSelection
    {
        get => _canPrintSelection;
        private set => SetProperty(ref _canPrintSelection, value);
    }

    /// <summary>
    /// The grid's ticked rows, carried over by the code-behind (a grid cannot bind its own
    /// multi-selection). Only ids are kept: the paper is rebuilt from the database at print time.
    /// </summary>
    public void SetPrintSelection(IEnumerable<SaleHistoryRow> rows)
    {
        if (!RefreshReadAccess()) return;
        _printSelection = (rows ?? Enumerable.Empty<SaleHistoryRow>()).Where(row => row is not null).Distinct().ToList();
        CanPrintSelection = _printSelection.Count > 1;
    }

    /// <summary>The return picked in the bill's return list; null when the bill has none.</summary>
    public SaleHistoryReturn? SelectedReturn
    {
        get => _selectedReturn;
        set
        {
            if (SetProperty(ref _selectedReturn, value))
            {
                OnPropertyChanged(nameof(CanPrintReturn));
            }
        }
    }

    public bool CanPrintReturn => SelectedReturn is { CanPrint: true };

    public string CountText
    {
        get => _countText;
        private set => SetProperty(ref _countText, value);
    }

    public string TotalText
    {
        get => _totalText;
        private set => SetProperty(ref _totalText, value);
    }

    public string DueText
    {
        get => _dueText;
        private set => SetProperty(ref _dueText, value);
    }

    // ------------------------------ the opened bill ------------------------------

    public bool HasSelection
    {
        get => _hasSelection;
        private set => SetProperty(ref _hasSelection, value);
    }

    public string SelectedTitle
    {
        get => _selectedTitle;
        private set => SetProperty(ref _selectedTitle, value);
    }

    public string PreviewText
    {
        get => _previewText;
        private set => SetProperty(ref _previewText, value);
    }

    private string _preExtraTotalText = "-", _extraDiscountText = "-";
    public string PreExtraTotalText { get => _preExtraTotalText; private set => SetProperty(ref _preExtraTotalText, value); }
    public string ExtraDiscountText { get => _extraDiscountText; private set => SetProperty(ref _extraDiscountText, value); }
    public string SubtotalLabel
    {
        get => _subtotalLabel;
        private set => SetProperty(ref _subtotalLabel, value);
    }

    public string DiscountLabel
    {
        get => _discountLabel;
        private set => SetProperty(ref _discountLabel, value);
    }

    public string TaxLabel
    {
        get => _taxLabel;
        private set => SetProperty(ref _taxLabel, value);
    }

    public string RoundOffLabel
    {
        get => _roundOffLabel;
        private set => SetProperty(ref _roundOffLabel, value);
    }

    public string TotalLabel
    {
        get => _totalLabel;
        private set => SetProperty(ref _totalLabel, value);
    }

    public string PaidLabel
    {
        get => _paidLabel;
        private set => SetProperty(ref _paidLabel, value);
    }

    public string DueLabel
    {
        get => _dueLabel;
        private set => SetProperty(ref _dueLabel, value);
    }

    /// <summary>The owner's answered bill questions, one per line. Empty when the bill has none.</summary>
    public string ExtraFieldsText
    {
        get => _extraFieldsText;
        private set
        {
            if (SetProperty(ref _extraFieldsText, value))
            {
                OnPropertyChanged(nameof(HasExtraFields));
            }
        }
    }

    public bool HasExtraFields => ExtraFieldsText.Length > 0;

    public bool HasDiscount
    {
        get => _hasDiscount;
        private set => SetProperty(ref _hasDiscount, value);
    }

    public bool HasExtraDiscount
    {
        get => _hasExtraDiscount;
        private set => SetProperty(ref _hasExtraDiscount, value);
    }

    public bool HasTax
    {
        get => _hasTax;
        private set => SetProperty(ref _hasTax, value);
    }

    public bool HasRoundOff
    {
        get => _hasRoundOff;
        private set => SetProperty(ref _hasRoundOff, value);
    }

    public bool HasReturns
    {
        get => _hasReturns;
        private set => SetProperty(ref _hasReturns, value);
    }

    public bool HasPayments
    {
        get => _hasPayments;
        private set => SetProperty(ref _hasPayments, value);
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

    // ============================== the commands ==============================

    /// <summary>Dashboard drill-down: the card means today's bills, not the default last month.</summary>
    public void ShowToday()
    {
        _onlyDisputed = false;
        OnPropertyChanged(nameof(OnlyDisputed));
        OnPropertyChanged(nameof(DisputedFilterLabel));
        FromText = Clock.Today();
        ToText = Clock.Today();
        SearchText = string.Empty;
        SelectedMethod = AllMethods;
        Load();
    }

    public void ShowOpenDisputes()
    {
        _onlyDisputed = true;
        OnPropertyChanged(nameof(OnlyDisputed));
        OnPropertyChanged(nameof(DisputedFilterLabel));
        SearchText = string.Empty;
        SelectedMethod = AllMethods;
        FromText = "1900-01-01";
        ToText = Clock.Today();
        Load();
    }

    private bool _checkingReadAccess;
    private bool _clearingHistoryPayload;

    /// <summary>Refresh authority, not data. Stable allowed ticks preserve the current selection.</summary>
    public bool RefreshReadAccess()
    {
        if (_checkingReadAccess || _clearingHistoryPayload) return false;
        _checkingReadAccess = true;
        try
        {
            var access = _services.History.CheckReadAccess(_user);
            if (access.Ok) return true;
            ClearHistoryPayload();
            SetStatus(access.Error ?? "Current sales history access could not be checked.", true);
            return false;
        }
        finally { _checkingReadAccess = false; }
    }

    private void ClearHistoryPayload()
    {
        if (_clearingHistoryPayload) return;
        _clearingHistoryPayload = true;
        try
        {
            _printSelection = new List<SaleHistoryRow>();
            CanPrintSelection = false;
            Selected = null;
            Rows.Clear();
            ClearDetail();
            CountText = "-";
            TotalText = "-";
            DueText = "-";
            HasSelection = false;
        }
        finally { _clearingHistoryPayload = false; }
    }


    public void Load()
    {
        if (!RefreshReadAccess()) return;
        RefreshDriftHint();

        var page = _services.History.Search(_user, new SaleHistoryFilter
        {
            Search = SearchText,
            From = FromText,
            To = ToText,
            Method = MethodValue(),
            OnlyDisputed = _onlyDisputed
        });

        if (!page.Ok || page.Value is null)
        {
            ClearHistoryPayload();
            SetStatus(page.Error ?? "The bill history could not be read.", true);
            return;
        }

        var value = page.Value;

        ClearHistoryPayload();

        foreach (var row in value.Rows)
        {
            Rows.Add(row);
        }

        CountText = value.CountLabel;
        TotalText = value.TotalLabel;
        DueText = value.DueLabel;

        Selected = null;
        ClearDetail();

        if (value.FilterProblem is { Length: > 0 } problem)
        {
            SetStatus(problem, true);
            return;
        }

        SetStatus(
            value.IsEmpty
                ? "No bills in this range."
                : "Pick a bill on the left. The paper is shown here before it prints, and nothing is changed by looking.",
            false);
    }

    /// <summary>
    /// Minutes matter (v0.68.0): when the computer clock stands far enough from true time, the Bills
    /// page says so under its heading - so no sale hides in the wrong day unnoticed.
    /// </summary>
    private void RefreshDriftHint()
    {
        if (TimeSource.IsOnline && TimeSource.Offset.Duration() >= TimeCorrectionService.SuspectThreshold)
        {
            HasDriftHint = true;
            DriftHintText = "This computer's clock is " + TimeSource.Describe(TimeSource.Offset) +
                            " away from true time - bills stamped before the fix may carry the wrong day. " +
                            "Press 'Fix wrong time…'.";
        }
        else
        {
            HasDriftHint = false;
            DriftHintText = string.Empty;
        }
    }

    /// <summary>Opens the fix modal, then reloads: the fix may have moved bills across the range.</summary>
    private void FixTime()
    {
        if (!RefreshReadAccess()) return;
        TimeCorrectionDoor.Show(_services, _user);
        Load();
    }

    private void Open()
    {
        if (!RefreshReadAccess()) return;
        if (Selected is null)
        {
            ClearDetail();
            return;
        }

        var opened = _services.History.Open(_user, Selected.Id);

        if (!opened.Ok || opened.Value is null)
        {
            ClearHistoryPayload();
            ClearDetail();
            SetStatus(opened.Error ?? "That bill could not be opened.", true);
            return;
        }

        var detail = opened.Value;

        Lines.Clear();
        Payments.Clear();
        Returns.Clear();

        foreach (var line in detail.Lines)
        {
            Lines.Add(line);
        }

        foreach (var payment in detail.Payments)
        {
            Payments.Add(payment);
        }

        foreach (var item in detail.Returns)
        {
            Returns.Add(item);
        }

        SelectedReturn = Returns.FirstOrDefault(row => row.CanPrint);
        OnPropertyChanged(nameof(CanPrintReturn));

        SelectedTitle = detail.TitleLabel;
        PreExtraTotalText = detail.Sale.PreExtraTotalText;
        ExtraDiscountText = detail.Sale.ExtraDiscountText;
        SubtotalLabel = detail.SubtotalLabel;
        DiscountLabel = detail.DiscountLabel;
        TaxLabel = detail.TaxLabel;
        RoundOffLabel = detail.RoundOffLabel;
        TotalLabel = detail.TotalLabel;
        PaidLabel = detail.PaidLabel;
        DueLabel = detail.DueLabel;
        HasDiscount = detail.HasDiscount;
        HasExtraDiscount = detail.Sale.ExtraDiscountPaisa > 0;
        HasTax = detail.HasTax;
        HasRoundOff = detail.HasRoundOff;
        HasReturns = detail.HasReturns;
        HasPayments = detail.HasPayments;

        // The owner's own answers travel with the bill (Portion 18). A read failure hides the
        // section instead of blocking the paper: the bill itself is already on screen.
        var extras = _services.CustomFields.DescribeValues(_user, CustomFieldEntity.Sale, Selected!.Id);
        ExtraFieldsText = extras.Ok && extras.Value is not null
            ? string.Join("\n", extras.Value.Select(line => line.Display))
            : string.Empty;

        PreviewText = BuildPreview();
        LoadSaleExceptionState();
    }

    private void LoadSaleExceptionState()
    {
        _disputeDetail = null;
        _pendingVoidRequest = null;
        DisputeNotes.Clear();
        DisputeApprovals.Clear();
        DisputeResolutions.Clear();
        if (Selected is not null)
        {
            var dispute = _services.SaleExceptions.Dispute(_user, Selected.Id);
            if (dispute.Ok && dispute.Value is not null)
            {
                _disputeDetail = dispute.Value;
                foreach (var note in dispute.Value.Notes) DisputeNotes.Add(note);
                foreach (var approval in dispute.Value.Approvals) DisputeApprovals.Add(approval);
                foreach (var resolution in dispute.Value.Resolutions) DisputeResolutions.Add(resolution);
            }
            var request = _services.SaleExceptions.PendingVoidRequest(_user, Selected.Id);
            if (request.Ok && request.Value is not null) _pendingVoidRequest = request.Value;
        }
        NotifyWorkflowState();
    }

    private void NotifyWorkflowState()
    {
        OnPropertyChanged(nameof(HasDisputeRecord));
        OnPropertyChanged(nameof(IsSelectedDisputed));
        OnPropertyChanged(nameof(DisputeBannerText));
        OnPropertyChanged(nameof(PendingVoidText));
        OnPropertyChanged(nameof(CanRaiseDispute));
        OnPropertyChanged(nameof(CanAddDisputeNote));
        OnPropertyChanged(nameof(CanRequestVoid));
        OnPropertyChanged(nameof(CanApproveVoid));
        OnPropertyChanged(nameof(CanResolveDispute));
        OnPropertyChanged(nameof(CanApproveOverdueDispute));
        OnPropertyChanged(nameof(DisputeNotes));
        RaiseDisputeCommand?.RaiseCanExecuteChanged();
        AddDisputeNoteCommand?.RaiseCanExecuteChanged();
        ResolveDisputeCommand?.RaiseCanExecuteChanged();
        ApproveOverdueDisputeCommand?.RaiseCanExecuteChanged();
        RequestVoidCommand?.RaiseCanExecuteChanged();
        ApproveVoidCommand?.RaiseCanExecuteChanged();
    }

    private void RefreshSelectedBill()
    {
        var saleId = Selected?.Id;
        Load();
        if (saleId is int id)
        {
            var row = Rows.FirstOrDefault(item => item.Id == id);
            if (row is not null) Selected = row;
        }
        if (ShowExceptionReport) LoadExceptionReport();
    }

    private void RaiseDispute()
    {
        if (Selected is null) return;
        var result = _services.SaleExceptions.RaiseDispute(_user, Selected.Id, DisputeReasonCode, DisputeReasonText);
        if (!result.Ok || result.Value is null)
        {
            SetStatus(result.Error ?? "The dispute could not be raised.", true);
            return;
        }
        DisputeReasonText = string.Empty;
        RefreshSelectedBill();
        SetStatus("Dispute " + result.Value.Id + " saved. The bill is frozen until Owner resolution; its amount still counts toward credit limits.", false);
    }

    private void AddDisputeNote()
    {
        if (_disputeDetail is null) return;
        var result = _services.SaleExceptions.AddDisputeNote(_user, _disputeDetail.Dispute.Id, DisputeNoteKind, DisputeNoteText);
        if (!result.Ok)
        {
            SetStatus(result.Error ?? "The dispute note could not be saved.", true);
            return;
        }
        DisputeNoteText = string.Empty;
        RefreshSelectedBill();
        SetStatus("The note/evidence was appended to the dispute history.", false);
    }

    private void ApproveOverdueDispute()
    {
        if (_disputeDetail is null) return;
        var result = _services.SaleExceptions.ApproveOverdueDisputeResolution(_user, _disputeDetail.Dispute.Id);
        SetStatus(result.Ok ? "Supervisor approval saved. The Owner must still resolve the dispute." : result.Error ?? "The overdue approval failed.", !result.Ok);
        if (result.Ok) RefreshSelectedBill();
    }

    private void ResolveDispute()
    {
        if (_disputeDetail is null) return;
        long amount = 0;
        if (IsWriteoffResolution)
        {
            if (!Money.TryParse(WriteoffAmountText, out var rupees) || rupees <= 0)
            {
                SetStatus("Enter a positive write-off amount in rupees. It is non-cash; no money leaves a drawer or wallet.", true);
                return;
            }
            try { amount = Money.ToPaisa(rupees); }
            catch (OverflowException)
            {
                SetStatus("That write-off amount is too large to record. Enter a smaller rupee amount.", true);
                return;
            }
        }
        var result = _services.SaleExceptions.ResolveDispute(_user, _disputeDetail.Dispute.Id,
            ResolutionChoice, ResolutionReasonText, amount);
        if (!result.Ok || result.Value is null)
        {
            SetStatus(result.Error ?? "The dispute could not be resolved.", true);
            return;
        }
        ResolutionReasonText = string.Empty;
        WriteoffAmountText = string.Empty;
        RefreshSelectedBill();
        var note = result.Warnings.FirstOrDefault() ?? "Owner resolution saved.";
        SetStatus(note, false);
    }

    private void RequestVoid()
    {
        if (Selected is null) return;
        var result = _services.SaleExceptions.RequestVoid(_user, Selected.Id,
            VoidReasonCode, VoidReasonText, Guid.NewGuid().ToString("N"));
        if (!result.Ok || result.Value is null)
        {
            SetStatus(result.Error ?? "The void request could not be saved.", true);
            return;
        }
        VoidReasonText = string.Empty;
        RefreshSelectedBill();
        SetStatus(result.Value.Message, false);
    }

    private void ApproveVoid()
    {
        if (_pendingVoidRequest is null) return;
        var result = _services.SaleExceptions.ApproveVoid(_user, _pendingVoidRequest.Id);
        if (!result.Ok || result.Value is null)
        {
            SetStatus(result.Error ?? "The void approval could not be saved.", true);
            return;
        }
        RefreshSelectedBill();
        SetStatus(result.Value.Message, false);
    }

    private string BuildPreview()
    {
        if (Selected is null)
        {
            return string.Empty;
        }

        var document = _services.History.BuildReceipt(_user, Selected.Id);

        if (!document.Ok || document.Value is null)
        {
            ClearHistoryPayload();
            SetStatus(document.Error ?? "The paper could not be prepared.", true);
            return string.Empty;
        }
        return document.Value.PlainText;
    }

    private void PrintAgain()
    {
        if (!RefreshReadAccess()) return;
        // Portion 11: with `printer.defaultBulk` on and several bills ticked, the main button prints
        // the whole ticked set; otherwise it prints the one open bill, as it always has.
        if (_printSelection.Count > 1 && _services.Settings.GetBool("printer.defaultBulk", false))
        {
            PrintBulk(_printSelection.Select(row => row.Id).ToList());
            return;
        }

        // A modal printer can pump the access timer and clear the bound selection.
        var selected = Selected;
        if (selected is null)
        {
            SetStatus("Pick a bill first.", true);
            return;
        }

        var document = _services.History.BuildReceipt(_user, selected.Id);

        if (!document.Ok || document.Value is null)
        {
            ClearHistoryPayload();
            SetStatus(document.Error ?? "The bill could not be prepared.", true);
            return;
        }

        var printed = _services.Printer.Print(document.Value);

        if (!printed.Ok)
        {
            SetStatus(printed.Error ?? "The printer did not answer.", true);
            return;
        }

        // The paper is out, so the black box may say so. If that line cannot be written the owner is told,
        // because an unrecorded reprint is exactly the copy nobody can trace.
        var noted = _services.History.RecordReprint(_user, selected.Id);

        var stillAllowed = RefreshReadAccess();
        SetStatus(
            (stillAllowed ? "Printed " + selected.Code + " again (" + selected.TotalLabel + ")." : "Printed the bill again.")
            + (noted.Ok ? string.Empty : " The black box did not record it: " + noted.Error),
            !noted.Ok);
    }

    /// <summary>The explicit bulk button: always the ticked bills, whatever the setting says.</summary>
    private void PrintSelection()
    {
        if (!RefreshReadAccess()) return;
        if (_printSelection.Count < 2)
        {
            SetStatus("Tick two or more bills first (hold Ctrl and click).", true);
            return;
        }

        PrintBulk(_printSelection.Select(row => row.Id).ToList());
    }

    private void PrintBulk(List<int> ids)
    {
        var job = _services.History.BuildBulkBills(_user, ids);
        if (!job.Ok || job.Value is null)
        {
            ClearHistoryPayload();
            SetStatus(job.Error ?? "The bills could not be prepared.", true);
            return;
        }

        var printed = PrintPreviewDoor.PrintBulk(_services, job.Value, () => _services.History.BuildBulkBills(_user, ids));
        if (!printed.Ok)
        {
            SetStatus(printed.Error ?? "The printer did not answer.", true);
            return;
        }

        // Every copy in the set is a reprint of its own bill, so every one is written to the black
        // box; a paper that went out unrecorded is the copy nobody can trace.
        var unrecorded = new List<string>();
        foreach (var id in ids)
        {
            var noted = _services.History.RecordReprint(_user, id);
            if (!noted.Ok)
            {
                unrecorded.Add(id.ToString());
            }
        }

        SetStatus("Printed " + ids.Count + " bills."
            + (unrecorded.Count == 0 ? string.Empty : " The black box did not record: " + string.Join(", ", unrecorded) + "."),
            unrecorded.Count > 0);
    }

    /// <summary>
    /// The paper text on the screen first: the ticked set when several are ticked, else the open bill.
    /// </summary>
    private void Preview()
    {
        if (!RefreshReadAccess()) return;
        if (_printSelection.Count > 1)
        {
            var ids = _printSelection.Select(row => row.Id).ToList();
            var job = _services.History.BuildBulkBills(_user, ids);
            if (!job.Ok || job.Value is null)
            {
                ClearHistoryPayload();
                SetStatus(job.Error ?? "The bills could not be prepared.", true);
                return;
            }

            PrintPreviewDoor.ShowBulk(_services, job.Value, () => _services.History.BuildBulkBills(_user, ids));
            return;
        }

        if (Selected is null)
        {
            SetStatus("Pick a bill first.", true);
            return;
        }

        var document = _services.History.BuildReceipt(_user, Selected.Id);
        if (!document.Ok || document.Value is null)
        {
            ClearHistoryPayload();
            SetStatus(document.Error ?? "The bill could not be prepared.", true);
            return;
        }

        var selected = Selected; // Pin this exact bill across the modal Windows printer dialog.
        PrintPreviewDoor.Show(_services, document.Value, () => _services.History.BuildReceipt(_user, selected.Id));
    }

    /// <summary>
    /// The open bill to WhatsApp: the receipt text in the message, the same bill as a PDF file.
    /// No phone is known here, so the owner picks the contact after the app opens.
    /// </summary>
    private void SendOnWhatsApp()
    {
        if (!RefreshReadAccess()) return;
        if (Selected is null)
        {
            SetStatus("Pick a bill first.", true);
            return;
        }

        var document = _services.History.BuildReceipt(_user, Selected.Id);
        if (!document.Ok || document.Value is null)
        {
            ClearHistoryPayload();
            SetStatus(document.Error ?? "The bill could not be prepared.", true);
            return;
        }

        var sent = WhatsAppFlow.Send(_services, null, document.Value.PlainText,
            document.Value);
        SetStatus(sent.Message, !sent.Ok);
    }

    private void PrintReturnWindows()
    {
        if (!RefreshReadAccess()) return;
        var row = SelectedReturn;
        var code = row?.CanPrint == true ? row.Code : string.Empty;
        if (code.Length == 0) { SetStatus("Pick a saved return with a permanent number.", true); return; }
        var printed = WindowsDocumentPrinter.PrintSingle(_services,
            () => _services.History.BuildReturnReceipt(_user, code));
        if (!printed.Ok) { SetStatus(WindowsDocumentPrinter.ResultMessage(printed), true); return; }
        var noted = _services.History.RecordReturnReprint(_user, code);
        SetStatus(WindowsDocumentPrinter.ResultMessage(printed)
            + (noted.Ok ? string.Empty : " Reprint audit could not be recorded; check history before retrying."), !noted.Ok);
    }

    private void PrintSelectedReturn()
    {
        if (!RefreshReadAccess()) return;
        var row = SelectedReturn;

        if (row is null || !row.CanPrint)
        {
            SetStatus("That return has no number, so there is no receipt to print.", true);
            return;
        }

        var document = _services.History.BuildReturnReceipt(_user, row.Code);

        if (!document.Ok || document.Value is null)
        {
            ClearHistoryPayload();
            SetStatus(document.Error ?? "The return receipt could not be prepared.", true);
            return;
        }

        var printed = _services.Printer.Print(document.Value);

        if (!printed.Ok)
        {
            SetStatus(printed.Error ?? "The printer did not answer.", true);
            return;
        }

        var noted = _services.History.RecordReturnReprint(_user, row.Code);

        SetStatus(
            "Printed the return receipt " + row.Code + " again."
            + (noted.Ok ? string.Empty : " The black box did not record it: " + noted.Error),
            !noted.Ok);
    }

    private void Clear()
    {
        SearchText = string.Empty;
        SelectedMethod = AllMethods;
        _onlyDisputed = false;
        OnPropertyChanged(nameof(OnlyDisputed));
        OnPropertyChanged(nameof(DisputedFilterLabel));
        FromText = Clock.DateDaysAgo(30);
        ToText = Clock.Today();
        Load();
    }

    private void SetRange(int daysBack)
    {
        _onlyDisputed = false;
        OnPropertyChanged(nameof(OnlyDisputed));
        OnPropertyChanged(nameof(DisputedFilterLabel));
        FromText = Clock.DateDaysAgo(daysBack);
        ToText = Clock.Today();
        Load();
    }

    /// <summary>"All methods" -> "" so the SQL does not filter; the rest travels as the stored word.</summary>
    private void ToggleDisputedFilter()
    {
        _onlyDisputed = !_onlyDisputed;
        OnPropertyChanged(nameof(OnlyDisputed));
        OnPropertyChanged(nameof(DisputedFilterLabel));
        if (_onlyDisputed)
        {
            FromText = "1900-01-01";
            ToText = Clock.Today();
        }
        else
        {
            FromText = Clock.DateDaysAgo(30);
            ToText = Clock.Today();
        }
        Load();
    }

    private void ToggleExceptionReport() => ShowExceptionReport = !ShowExceptionReport;

    private void LoadExceptionReport()
    {
        if (!CanReadExceptionReport)
        {
            ExceptionRows.Clear();
            ShowExceptionReport = false;
            ExceptionReportStatus = "Current Sales/Reports access is required.";
            OnPropertyChanged(nameof(CanReadExceptionReport));
            return;
        }
        var report = _services.SaleExceptions.ExceptionReport(_user);
        ExceptionRows.Clear();
        if (!report.Ok || report.Value is null)
        {
            ExceptionReportStatus = report.Error ?? "The exception report could not be read.";
            return;
        }
        foreach (var row in report.Value) ExceptionRows.Add(row);
        ExceptionReportStatus = ExceptionRows.Count == 0
            ? "No void, dispute or resolution records yet."
            : ExceptionRows.Count + " linked event(s). 15+ day open disputes are marked red.";
    }

    private string MethodValue() => SelectedMethod switch
    {
        "Cash" => "cash",
        "Khata" => "credit",
        "Online" => "online",
        "Card" => "card",
        "Split" => "split",
        _ => string.Empty
    };

    private void ClearDetail()
    {
        Lines.Clear();
        Payments.Clear();
        Returns.Clear();
        PreviewText = string.Empty;
        SelectedTitle = "Open a bill to see its lines.";
        PreExtraTotalText = "-";
        ExtraDiscountText = "-";
        SubtotalLabel = "-";
        DiscountLabel = "-";
        TaxLabel = "-";
        RoundOffLabel = "-";
        TotalLabel = "-";
        PaidLabel = "-";
        DueLabel = "-";
        ExtraFieldsText = string.Empty;
        HasDiscount = false;
        HasExtraDiscount = false;
        HasTax = false;
        HasRoundOff = false;
        HasReturns = false;
        HasPayments = false;
        _disputeDetail = null;
        _pendingVoidRequest = null;
        DisputeNotes.Clear();
        DisputeApprovals.Clear();
        DisputeResolutions.Clear();
        NotifyWorkflowState();
        CanPrint = false;
        SelectedReturn = null;
        OnPropertyChanged(nameof(CanPrintReturn));
    }

    private void SetStatus(string text, bool isError)
    {
        StatusText = text;
        IsStatusError = isError;
    }
}
