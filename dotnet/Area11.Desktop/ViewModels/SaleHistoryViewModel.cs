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
    private bool _hasTax;
    private bool _hasRoundOff;
    private bool _hasReturns;
    private bool _hasPayments;
    private string _statusText = "Pick a range and press Search. Every bill in it can be printed again.";
    private bool _isStatusError;
    private bool _hasDriftHint;
    private string _driftHintText = string.Empty;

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

        Load();
    }

    public ObservableCollection<SaleHistoryRow> Rows { get; } = new();

    public ObservableCollection<SaleHistoryLine> Lines { get; } = new();

    public ObservableCollection<SaleHistoryPayment> Payments { get; } = new();

    public ObservableCollection<SaleHistoryReturn> Returns { get; } = new();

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

    public bool IsOwner => _user.IsOwner;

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
        FromText = Clock.Today();
        ToText = Clock.Today();
        SearchText = string.Empty;
        SelectedMethod = AllMethods;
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
            Method = MethodValue()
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
            document.Value.Title, document.Value.Lines.Select(line => line.Text),
            "bill-" + Selected.Code + ".pdf");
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
        FromText = Clock.DateDaysAgo(30);
        ToText = Clock.Today();
        Load();
    }

    private void SetRange(int daysBack)
    {
        FromText = Clock.DateDaysAgo(daysBack);
        ToText = Clock.Today();
        Load();
    }

    /// <summary>"All methods" -> "" so the SQL does not filter; the rest travels as the stored word.</summary>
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
        HasTax = false;
        HasRoundOff = false;
        HasReturns = false;
        HasPayments = false;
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
