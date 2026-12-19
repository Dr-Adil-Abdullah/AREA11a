using System.Collections.ObjectModel;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

/// <summary>
/// No-bill (rush) returns, `PR-nnnn` (F-22, 15.5, U-33).
///
/// Left: the counter. Search a medicine, add what came back, confirm its suggested per-unit rate,
/// and save - the refund is calculated from the lines as the goods go back on the shelf.
/// Right: the paper trail. Every entry stays pending, red, until the real bill is attached; after
/// that it turns amber and waits for the owner. Attaching a bill never touches stock a second time.
///
/// The whole rule set (stock, numbering, who may attach/cancel, compulsory reason) is in
/// ProvisionalReturnService - this class only moves text and commands.
/// </summary>
public sealed class ProvisionalViewModel : ObservableObject, IEmptyPage
{
    /// <summary>
    /// Why this page has nothing on it, in the shop's words (v0.33.0, D-89). **Null when it
    /// has rows**, so nothing in this page has to keep a second flag in step with its list.
    /// </summary>
    public EmptyHint? EmptyHint => EmptyPage.When(_listLoaded && Pending.Count == 0 && History.Count == 0, "No bill (PR)");

    private readonly AppServices _services;
    private readonly User _user;
    private readonly PostingAttemptGuard _posting = new();
    private string _provisionalOperationId = Guid.NewGuid().ToString("N");
    private bool _postingInProgress;
    private bool _accessAllowed;
    private bool _decisionAllowed;
    private bool _listLoaded;
    private bool _lookupLoaded;
    private bool _checkingAccess;

    public bool CanWork => _accessAllowed;
    public bool CanDecide => _accessAllowed && _decisionAllowed && _listLoaded;

    private string _searchText = string.Empty;
    private string _qtyText = "1";
    private string _unit = "box";
    private string _refundTotalText = "Rs 0";
    private string _customerName = string.Empty;
    private string _phone = string.Empty;
    private string _reason = ReturnService.ReasonChangedMind;
    private string _notes = string.Empty;
    private string _statusText = "Type a medicine name, add its quantity and a positive rate per unit, then Save. The refund is calculated from the lines.";
    private bool _isStatusError;
    private string _totalText = "Rs 0";
    private string _billCode = string.Empty;
    private string _cancelReason = string.Empty;
    private string _lookupText = string.Empty;
    private string _pendingCaption = "Nothing is waiting for a bill.";
    private Product? _selectedProduct;
    private PrLine? _selectedLine;
    private ProvisionalRow? _selectedEntry;
    private BillSearchRow? _selectedLookup;

    public ProvisionalViewModel(AppServices services, User user)
    {
        _services = services;
        _user = user;

        SearchCommand = new RelayCommand(Search);
        AddCommand = new RelayCommand(AddLine);
        RemoveCommand = new RelayCommand(RemoveLine);
        SaveCommand = new RelayCommand(Save);
        RefreshCommand = new RelayCommand(Load);
        LinkCommand = new RelayCommand(LinkBill);
        PrintWindowsCommand = new RelayCommand(PrintWindows);
        ReprintCommand = new RelayCommand(Reprint);
        LookupCommand = new RelayCommand(SearchBills);
        PickBillCommand = new RelayCommand(PickBill);
        CancelCommand = new RelayCommand(CancelEntry);

        Load();
    }

    public ObservableCollection<Product> Results { get; } = new();

    public ObservableCollection<PrLine> Lines { get; } = new();

    public ObservableCollection<ProvisionalRow> Pending { get; } = new();

    public ObservableCollection<ProvisionalRow> History { get; } = new();

    public ObservableCollection<BillSearchRow> Lookup { get; } = new();

    public IReadOnlyList<string> Units { get; } = new[] { "box", "strip", "unit" };

    public IReadOnlyList<string> Reasons { get; } = ReturnService.Reasons;

    public RelayCommand PrintWindowsCommand { get; }

    public RelayCommand SearchCommand { get; }

    public RelayCommand AddCommand { get; }

    public RelayCommand RemoveCommand { get; }

    public RelayCommand SaveCommand { get; }

    public RelayCommand RefreshCommand { get; }

    public RelayCommand LinkCommand { get; }

    public RelayCommand ReprintCommand { get; }

    public RelayCommand LookupCommand { get; }

    public RelayCommand PickBillCommand { get; }

    public RelayCommand CancelCommand { get; }

    public bool IsOwnerOrManager => CanDecide;

    public bool IsNotOwnerOrManager => !IsOwnerOrManager;

    public string SearchText
    {
        get => _searchText;
        set => SetProperty(ref _searchText, value);
    }

    public string QtyText
    {
        get => _qtyText;
        set => SetProperty(ref _qtyText, value);
    }

    public string Unit
    {
        get => _unit;
        set => SetProperty(ref _unit, value);
    }

    public string CustomerName
    {
        get => _customerName;
        set => SetProperty(ref _customerName, value);
    }

    public string Phone
    {
        get => _phone;
        set => SetProperty(ref _phone, value);
    }

    public string Reason
    {
        get => _reason;
        set => SetProperty(ref _reason, value);
    }

    public string Notes
    {
        get => _notes;
        set => SetProperty(ref _notes, value);
    }

    public string BillCode
    {
        get => _billCode;
        set => SetProperty(ref _billCode, value);
    }

    public string CancelReason
    {
        get => _cancelReason;
        set => SetProperty(ref _cancelReason, value);
    }

    public string LookupText
    {
        get => _lookupText;
        set => SetProperty(ref _lookupText, value);
    }

    public Product? SelectedProduct
    {
        get => _selectedProduct;
        set => SetProperty(ref _selectedProduct, value);
    }

    public PrLine? SelectedLine
    {
        get => _selectedLine;
        set => SetProperty(ref _selectedLine, value);
    }

    public BillSearchRow? SelectedLookup
    {
        get => _selectedLookup;
        set => SetProperty(ref _selectedLookup, value);
    }

    public ProvisionalRow? SelectedEntry
    {
        get => _selectedEntry;
        set
        {
            if (SetProperty(ref _selectedEntry, value))
            {
                OnPropertyChanged(nameof(SelectedCaption));
            }
        }
    }

    public string SelectedCaption => _selectedEntry is null
        ? "Pick an entry from the list first."
        : _selectedEntry.Code + " · " + _selectedEntry.RefundText + " · " + _selectedEntry.StatusLabel
          + (string.IsNullOrWhiteSpace(_selectedEntry.ReconciliationLabel)
              ? string.Empty
              : " · " + _selectedEntry.ReconciliationLabel);

    public string TotalText
    {
        get => _totalText;
        private set => SetProperty(ref _totalText, value);
    }

    public string RefundTotalText
    {
        get => _refundTotalText;
        private set => SetProperty(ref _refundTotalText, value);
    }

    public string PendingCaption
    {
        get => _pendingCaption;
        private set => SetProperty(ref _pendingCaption, value);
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

    // ------------------------------------------------------------------ commands

    private void PrintWindows()
    {
        if (!RefreshAccess() || RefusePendingPosting()) return;
        if (!_listLoaded || SelectedEntry is null || !Pending.Concat(History).Contains(SelectedEntry))
        { SetStatus("Pick a current loaded entry first.", true); return; }
        var code = SelectedEntry.Code;
        var built = _services.ProvisionalReceipts.Build(code, _user);
        if (!built.Ok || built.Value is null)
        {
            SetStatus(built.Error ?? "The receipt could not be rebuilt.", true);
            return;
        }
        PrintPreviewDoor.Show(_services, built.Value, () => _services.ProvisionalReceipts.Build(code, _user));
        SetStatus("Print preview closed.", false);
    }

    private void Search()
    {
        if (!RefreshAccess()) return;
        var result = _services.Products.Search(_user, SearchText, purpose: ProductReadPurpose.ProvisionalReturn);

        Results.Clear();

        if (!result.Ok)
        {
            SetStatus(result.Error ?? "The medicines could not be searched.", true);
            return;
        }

        foreach (var product in result.Value!.Take(40))
        {
            Results.Add(product);
        }

        SetStatus(Results.Count == 0
            ? "No medicine found with that name."
            : Results.Count + " medicine(s) found - pick one and press Add.", false);
    }

    private void AddLine()
    {
        if (!RefreshAccess()) return;
        if (RefusePendingPosting()) return;
        if (SelectedProduct is null)
        {
            SetStatus("Pick a medicine from the list first.", true);
            return;
        }

        if (!Qty.TryParse(QtyText, out var qty) || !double.IsFinite(qty) || qty <= 0)
        {
            SetStatus("The quantity must be a finite number greater than zero.", true);
            return;
        }

        var quoteResult = _services.Provisional.QuoteRate(SelectedProduct.Id, Unit, _user);
        if (!quoteResult.Ok || quoteResult.Value is null)
        {
            SetStatus(quoteResult.Error ?? "The current rate and hard cap could not be checked.", true);
            return;
        }

        var quote = quoteResult.Value;
        var suggestedRate = quote.RatePaisa > 0 ? Money.Edit(quote.RatePaisa) : string.Empty;
        var rateHint = quote.Source + (quote.MaximumRatePaisa is long ceiling
            ? " · Maximum " + Money.Format(ceiling) + " per " + Packs.Display(Unit) + "."
            : " · No positive Product Master / active-batch cap is configured.");

        var existing = Lines.FirstOrDefault(line =>
            line.ProductId == SelectedProduct.Id
            && string.Equals(line.Unit, Unit, StringComparison.OrdinalIgnoreCase));

        if (existing is not null)
        {
            if (string.IsNullOrWhiteSpace(existing.RateText) && suggestedRate.Length > 0)
                existing.RateText = suggestedRate;
            existing.MaximumRatePaisa = quote.MaximumRatePaisa;
            existing.RateHint = rateHint;
            existing.Quantity += qty;
            RefreshTotal();
            SetStatus(existing.Name + " is now " + Qty.Format(existing.Quantity) + " " + existing.Unit + ".", false);
            return;
        }

        var line = new PrLine
        {
            ProductId = SelectedProduct.Id,
            Name = SelectedProduct.Name,
            PackLabel = SelectedProduct.PackLabel,
            Quantity = qty,
            Unit = Unit,
            RateText = suggestedRate,
            MaximumRatePaisa = quote.MaximumRatePaisa,
            RateHint = rateHint
        };
        line.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(PrLine.Quantity) or nameof(PrLine.RateText))
                RefreshTotal();
        };
        Lines.Add(line);

        RefreshTotal();
        SetStatus(SelectedProduct.Name + " added. " + quote.Source + ".", false);
    }

    private void RemoveLine()
    {
        if (!RefreshAccess()) return;
        if (RefusePendingPosting()) return;
        if (SelectedLine is null)
        {
            SetStatus("Pick a line in the list to remove it.", true);
            return;
        }

        Lines.Remove(SelectedLine);
        SelectedLine = null;
        RefreshTotal();
        SetStatus("Line removed.", false);
    }

    private void Save() => RunPosting(SaveOnce);

    private void SaveOnce()
    {
        if (!RefreshAccess()) return;
        if (Lines.Count == 0)
        {
            SetStatus("Add at least one medicine before saving.", true);
            return;
        }

        var inputLines = new List<ProvisionalLineInput>(Lines.Count);
        foreach (var line in Lines)
        {
            if (!double.IsFinite(line.Quantity) || line.Quantity <= 0)
            {
                SetStatus(line.Name + ": enter a finite quantity greater than zero.", true);
                return;
            }
            if (!Money.TryParse(line.RateText, out var rupees) || rupees <= 0)
            {
                SetStatus(line.Name + ": enter a positive rate per " + Packs.Display(line.Unit) + ".", true);
                return;
            }

            long ratePaisa;
            try { ratePaisa = Money.ToPaisa(rupees); }
            catch (OverflowException)
            {
                SetStatus(line.Name + ": the rate is too large to save safely.", true);
                return;
            }
            if (ratePaisa <= 0)
            {
                SetStatus(line.Name + ": a rate must be at least one paisa.", true);
                return;
            }

            var quote = _services.Provisional.QuoteRate(line.ProductId, line.Unit, _user);
            if (!quote.Ok || quote.Value is null)
            {
                SetStatus(quote.Error ?? "The current rate ceiling could not be checked.", true);
                return;
            }
            if (quote.Value.MaximumRatePaisa is long ceiling && ratePaisa > ceiling)
            {
                SetStatus(line.Name + ": rate " + Money.Format(ratePaisa) + " is above the current hard cap "
                    + Money.Format(ceiling) + " per " + Packs.Display(line.Unit) + ".", true);
                return;
            }

            inputLines.Add(new ProvisionalLineInput
            {
                ProductId = line.ProductId,
                QtyEntered = line.Quantity,
                RatePaisa = ratePaisa,
                Unit = line.Unit
            });
        }

        var input = new ProvisionalInput
        {
            CustomerName = CustomerName,
            Phone = Phone,
            Reason = Reason,
            Notes = Notes,
            Lines = inputLines
        };

        var result = _services.Provisional.Create(input, _user, _provisionalOperationId);

        if (!result.Ok)
        {
            if (result.NoCommitConfirmed) _provisionalOperationId = Guid.NewGuid().ToString("N");
            _posting.ObserveFailure(result);
            SetStatus(result.Error ?? "The no-bill return could not be saved.", true);
            return;
        }

        _posting.AcknowledgeCommit();
        _provisionalOperationId = Guid.NewGuid().ToString("N");
        if (result.Value is null) throw new InvalidOperationException("Acknowledged PR has no result.");
        var saved = result.Value;
        var code = saved.Code;

        // Fields are cleared by hand; Load() must not wipe the message (v0.3.0 lesson).
        ForgetPostingTarget();
        BillCode = string.Empty;
        CancelReason = string.Empty;
        LookupText = string.Empty;
        Lookup.Clear();
        Lines.Clear();
        Notes = string.Empty;
        CustomerName = string.Empty;
        Phone = string.Empty;
        SearchText = string.Empty;
        Results.Clear();
        SelectedProduct = null;
        SelectedLine = null;
        RefreshTotal();
        Load();
        if (!_listLoaded) throw new InvalidOperationException("Saved PR could not refresh its list.");
        // Load may choose another pending row; a completed action must not auto-target it.
        ForgetPostingTarget();

        _posting.CompleteReset();
        var printerProblem = Print(code);
        var extra = saved.Warnings.Count > 0 ? " " + saved.Warnings[0] : string.Empty;

        if (printerProblem is null)
        {
            SetStatus("SAVED. " + code + " saved - " + Money.Format(saved.RefundPaisa) + " paid back, goods on the shelf." + extra, false);
        }
        else
        {
            SetStatus("SAVED. " + code + " saved - " + Money.Format(saved.RefundPaisa) + " paid back. " + printerProblem + extra, true);
        }
    }

    private void LinkBill() => RunPosting(LinkBillOnce);

    private void LinkBillOnce()
    {
        if (!RefreshAccess() || !CanDecide)
        {
            SetStatus("Refresh PR entries with current Owner/Manager Returns access before deciding.", true);
            return;
        }
        if (SelectedEntry is null || !Pending.Concat(History).Contains(SelectedEntry))
        {
            SetStatus("Select a current PR row from the loaded list.", true);
            return;
        }
        if (SelectedEntry is null)
        {
            SetStatus("Pick a no-bill return first.", true);
            return;
        }

        var entryId = SelectedEntry.Id;
        var caption = SelectedEntry.Code;
        var result = _services.Provisional.Link(entryId, BillCode, _user);

        if (!result.Ok)
        {
            _posting.ObserveFailure(result);
            SetStatus(result.Error ?? "The bill could not be attached.", true);
            return;
        }

        _posting.AcknowledgeCommit();
        ForgetPostingTarget();
        BillCode = string.Empty;
        CancelReason = string.Empty;
        LookupText = string.Empty;
        Lookup.Clear();
        Load();
        if (!_listLoaded) throw new InvalidOperationException("Saved PR could not refresh its list.");
        // Load may choose another pending row; a completed action must not auto-target it.
        ForgetPostingTarget();
        _posting.CompleteReset();
        var warning = result.Warnings.Count == 0 ? string.Empty : " " + string.Join(" ", result.Warnings);
        SetStatus("SAVED. " + caption + ": bill attached; quantities and refund reconciled. " +
                  "Stock and payment were NOT created again; the alert waits for the owner." + warning,
            result.Warnings.Count > 0);
    }

    private void CancelEntry() => RunPosting(CancelEntryOnce);

    private void CancelEntryOnce()
    {
        if (!RefreshAccess() || !CanDecide)
        {
            SetStatus("Refresh PR entries with current Owner/Manager Returns access before deciding.", true);
            return;
        }
        if (SelectedEntry is null || !Pending.Concat(History).Contains(SelectedEntry))
        {
            SetStatus("Select a current PR row from the loaded list.", true);
            return;
        }
        if (SelectedEntry is null)
        {
            SetStatus("Pick a pending entry first.", true);
            return;
        }

        var entryId = SelectedEntry.Id;
        var caption = SelectedEntry.Code;
        var result = _services.Provisional.Cancel(entryId, CancelReason, _user);

        if (!result.Ok)
        {
            _posting.ObserveFailure(result);
            SetStatus(result.Error ?? "The entry could not be cancelled.", true);
            return;
        }

        _posting.AcknowledgeCommit();
        ForgetPostingTarget();
        BillCode = string.Empty;
        CancelReason = string.Empty;
        LookupText = string.Empty;
        Lookup.Clear();
        Load();
        if (!_listLoaded) throw new InvalidOperationException("Saved PR could not refresh its list.");
        // Load may choose another pending row; a completed action must not auto-target it.
        ForgetPostingTarget();
        _posting.CompleteReset();
        SetStatus("SAVED. " + caption + " cancelled - the stock that was added has been taken back out.", false);
    }

    // -------------------------------------------------------------------- loading

    public void Load()
    {
        if (!RefreshAccess()) return;
        var result = _services.Provisional.Page(_user);
        if (!result.Ok || result.Value is null)
        {
            ClearReadState();
            SetStatus(result.Error ?? "PR entries are not loaded; this is not a confirmed empty list.", true);
            return;
        }
        var keep = SelectedEntry?.Id;
        _listLoaded = false;
        _selectedEntry = null;
        RaiseAccess();
        Pending.Clear();
        History.Clear();
        foreach (var row in result.Value)
        {
            if (row.IsPending) Pending.Add(row);
            else History.Add(row);
        }
        SelectedEntry = Pending.Concat(History).FirstOrDefault(row => row.Id == keep);
        _listLoaded = true;
        RaiseAccess();
        PendingCaption = Pending.Count == 0
            ? "Nothing is waiting for a bill."
            : Pending.Count + " entr(y/ies) waiting for a bill - "
              + Money.Format(Pending.Sum(row => row.RefundPaisa)) + " paid out with no bill.";
    }

    /// <summary>Action/nominal timer check; stable granted ticks preserve typed input.</summary>
    public bool RefreshAccess()
    {
        if (_checkingAccess || _postingInProgress) return _accessAllowed;
        _checkingAccess = true;
        try
        {
            var access = _services.Provisional.CheckAccess(_user);
            var wasAllowed = _accessAllowed;
            _accessAllowed = access.Ok;
            var wasDecider = _decisionAllowed;
            _decisionAllowed = access.Ok && _services.Provisional.CheckAccess(_user, decision: true).Ok;
            if (!access.Ok)
            {
                // Invalidate backing selections before any callback can reuse a stale row.
                _selectedEntry = null; _selectedLookup = null; _selectedProduct = null; _selectedLine = null;
                ClearReadState();
                Results.Clear(); Lines.Clear();
                SearchText = string.Empty; QtyText = string.Empty;
                CustomerName = string.Empty; Phone = string.Empty; Notes = string.Empty;
                Unit = "box"; Reason = ReturnService.ReasonChangedMind;
                OnPropertyChanged(nameof(SelectedProduct)); OnPropertyChanged(nameof(SelectedLine));
                RefreshTotal();
                SetStatus(access.Error ?? "Current Returns access is required.", true);
            }
            else if (!wasAllowed)
                SetStatus("Returns access is available. Refresh and select entries again; old inputs were cleared.", false);
            if (wasDecider && !_decisionAllowed) ClearDecisionState();
            RaiseAccess();
            return access.Ok;
        }
        finally { _checkingAccess = false; }
    }

    private void ClearDecisionState()
    {
        _selectedLookup = null;
        Lookup.Clear(); _lookupLoaded = false;
        BillCode = string.Empty; CancelReason = string.Empty; LookupText = string.Empty;
        OnPropertyChanged(nameof(SelectedLookup));
    }

    private void ClearReadState()
    {
        _listLoaded = false;
        _selectedEntry = null;
        Pending.Clear(); History.Clear();
        ClearDecisionState();
        OnPropertyChanged(nameof(SelectedEntry)); OnPropertyChanged(nameof(SelectedCaption));
        PendingCaption = "PR entries are not loaded; an empty list has not been confirmed.";
        RaiseAccess();
    }

    private void RaiseAccess()
    {
        OnPropertyChanged(nameof(CanWork)); OnPropertyChanged(nameof(CanDecide));
        OnPropertyChanged(nameof(IsOwnerOrManager)); OnPropertyChanged(nameof(IsNotOwnerOrManager));
        OnPropertyChanged(nameof(EmptyHint));
    }

    /// <summary>Prints the slip of the selected entry - the manual-print path for PR.</summary>
    private void Reprint()
    {
        if (!RefreshAccess()) return;
        if (!_listLoaded || SelectedEntry is null || !Pending.Concat(History).Contains(SelectedEntry))
        {
            SetStatus("Pick a current loaded entry to print.", true);
            return;
        }

        var code = SelectedEntry.Code;
        var receipt = _services.ProvisionalReceipts.Build(code, _user);

        if (!receipt.Ok)
        {
            SetStatus(receipt.Error ?? "The slip could not be prepared.", true);
            return;
        }

        var printed = _services.Printer.Print(receipt.Value!);

        SetStatus(printed.Ok
            ? code + " sent to the printer."
            : "The printer did not answer: " + printed.Error, !printed.Ok);
    }

    /// <summary>Smart bill lookup for the selected entry (9.2.1): phone, name, medicine or date.</summary>
    public void SearchBills()
    {
        if (!RefreshAccess() || !CanDecide) return;
        _lookupLoaded = false;
        SelectedLookup = null;
        var result = _services.Provisional.SearchBills(LookupText, user: _user);

        Lookup.Clear();

        if (!result.Ok)
        {
            SetStatus(result.Error ?? "The bills could not be searched.", true);
            return;
        }

        _lookupLoaded = true;
        foreach (var row in result.Value!)
        {
            Lookup.Add(row);
        }

        SetStatus(Lookup.Count == 0 ? "No bill matches that." : Lookup.Count + " bill(s) found - double-click the right one.", false);
    }

    /// <summary>Fills the bill box from the lookup list (no database work, no side effects).</summary>
    private void PickBill()
    {
        if (!RefreshAccess()) return;
        var row = SelectedLookup;

        if (CanDecide && _lookupLoaded && row is not null && Lookup.Contains(row))
        {
            BillCode = row.Code;
            SetStatus(row.Code + " picked - press Attach this bill.", false);
        }
    }

    /// <summary>
    /// Prints the slip when the shop prints automatically. Manual mode leaves it to the Reprint
    /// button. Returns the printer's complaint, or null when there is nothing to report.
    /// </summary>
    private string? Print(string code)
    {
        if (!_services.Settings.GetBool("printer.autoPrint", true))
        {
            return null;
        }

        var receipt = _services.ProvisionalReceipts.Build(code, _user);

        if (!receipt.Ok)
        {
            return receipt.Error ?? "The slip could not be prepared.";
        }

        var printed = _services.Printer.Print(receipt.Value!);

        return printed.Ok ? null : "The printer did not answer: " + printed.Error;
    }

    private void RefreshTotal()
    {
        TotalText = Lines.Count == 0
            ? "No items yet"
            : Lines.Count + " item(s): " + string.Join(", ", Lines.Select(line => line.Label));

        if (Lines.Count == 0)
        {
            RefundTotalText = Money.Format(0);
            return;
        }
        if (Lines.Any(line => !line.HasPositiveRate || !double.IsFinite(line.Quantity) || line.Quantity <= 0))
        {
            RefundTotalText = "Enter a positive rate and quantity on every line";
            return;
        }
        if (Lines.Any(line => !line.IsRateWithinCap))
        {
            RefundTotalText = "One or more rates exceed the current hard cap";
            return;
        }
        if (Lines.Any(line => !line.CanCalculateRefund))
        {
            RefundTotalText = "Calculated refund is too large to save safely";
            return;
        }

        try
        {
            RefundTotalText = Money.Format(Lines.Aggregate(0L,
                (total, line) => checked(total + line.EstimatedRefundPaisa)));
        }
        catch (OverflowException)
        {
            RefundTotalText = "Calculated refund is too large";
        }
    }

    private void ForgetPostingTarget()
    {
        _selectedEntry = null;
        _selectedLookup = null;
        OnPropertyChanged(nameof(SelectedEntry));
        OnPropertyChanged(nameof(SelectedLookup));
        OnPropertyChanged(nameof(SelectedCaption));
    }

    private bool RefusePendingPosting()
    {
        if (!_postingInProgress && _posting.Ready) return false;
        SetStatus(_posting.WasAcknowledged
            ? "SAVED. The PR action was stored but its page could not reset. Do not refund, link or cancel again; verify history, then reopen the page."
            : "The earlier PR action is in progress or unconfirmed. Verify history, stock and payment before retrying; do not create another copy.", true);
        return true;
    }

    private void RunPosting(Action action)
    {
        if (!RefreshAccess()) return;
        if (RefusePendingPosting()) return;
        if (!_posting.TryBegin()) return;
        _postingInProgress = true;
        try { action(); }
        catch (Exception exception)
        {
            _posting.ObserveException();
            _services.Log.Error("PR action or its result cleanup failed; verify before reuse.", exception);
            SetStatus(_posting.WasAcknowledged
                ? "SAVED. The PR action was stored, but cleanup, refresh or printing failed. Do not refund, link or cancel again; verify history, then reopen the page."
                : "The PR outcome could not be confirmed. Verify history, stock and payment before retrying; do not create another copy.", true);
        }
        finally
        {
            if (_posting.InFlight) _posting.CancelBeforeWrite();
            _postingInProgress = false;
        }
    }

    private void SetStatus(string message, bool isError)
    {
        StatusText = message;
        IsStatusError = isError;
    }
}

/// <summary>One rate-bearing line of the no-bill return being typed.</summary>
public sealed class PrLine : ObservableObject
{
    private double _quantity;
    private string _rateText = string.Empty;
    private string _rateHint = string.Empty;
    private long? _maximumRatePaisa;

    public int ProductId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string PackLabel { get; set; } = string.Empty;

    public string Unit { get; set; } = "box";

    public double Quantity
    {
        get => _quantity;
        set
        {
            if (SetProperty(ref _quantity, value))
            {
                OnPropertyChanged(nameof(Label));
                NotifyAmountChanged();
            }
        }
    }

    public string RateText
    {
        get => _rateText;
        set
        {
            if (SetProperty(ref _rateText, value)) NotifyAmountChanged();
        }
    }

    public string RateHint
    {
        get => _rateHint;
        set => SetProperty(ref _rateHint, value);
    }

    public long? MaximumRatePaisa
    {
        get => _maximumRatePaisa;
        set
        {
            if (SetProperty(ref _maximumRatePaisa, value)) NotifyAmountChanged();
        }
    }

    public bool HasPositiveRate
    {
        get
        {
            if (!Money.TryParse(RateText, out var rupees) || rupees <= 0) return false;
            try { return Money.ToPaisa(rupees) > 0; }
            catch (OverflowException) { return false; }
        }
    }

    public bool IsRateWithinCap
    {
        get
        {
            if (!HasPositiveRate) return false;
            if (MaximumRatePaisa is not long maximum) return true;
            if (!Money.TryParse(RateText, out var rupees)) return false;
            try { return Money.ToPaisa(rupees) <= maximum; }
            catch (OverflowException) { return false; }
        }
    }

    public bool CanCalculateRefund
    {
        get
        {
            if (!HasPositiveRate || !double.IsFinite(Quantity) || Quantity <= 0
                || !Money.TryParse(RateText, out var rupees)) return false;
            long rate;
            try { rate = Money.ToPaisa(rupees); }
            catch (OverflowException) { return false; }
            var amount = rate * Quantity;
            return double.IsFinite(amount) && amount < long.MaxValue;
        }
    }

    public long EstimatedRefundPaisa
    {
        get
        {
            if (!CanCalculateRefund || !Money.TryParse(RateText, out var rupees)) return 0;
            var amount = Money.ToPaisa(rupees) * Quantity;
            return Calc.Round(amount);
        }
    }

    public string LineRefundText => !HasPositiveRate ? "Enter rate"
        : !double.IsFinite(Quantity) || Quantity <= 0 ? "Check qty"
        : !IsRateWithinCap ? "Above cap"
        : !CanCalculateRefund ? "Too large"
        : Money.Format(EstimatedRefundPaisa);

    public string Label => Qty.Format(Quantity) + " " + Unit + " - " + Name;

    private void NotifyAmountChanged()
    {
        OnPropertyChanged(nameof(HasPositiveRate));
        OnPropertyChanged(nameof(IsRateWithinCap));
        OnPropertyChanged(nameof(CanCalculateRefund));
        OnPropertyChanged(nameof(EstimatedRefundPaisa));
        OnPropertyChanged(nameof(LineRefundText));
    }
}
