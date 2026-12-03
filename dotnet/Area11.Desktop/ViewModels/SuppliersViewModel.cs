using System.Collections.ObjectModel;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

/// <summary>
/// Suppliers (F-28, Spec 9.3, 17.4): what the shop owes, and the goods that go back.
///
/// Left: every supplier with the payable. Middle: one supplier - the payable, the three totals and
/// every purchase, payment and return with a running balance, plus the line that matters most:
/// **"Books match"**. Right: the two things a person actually does here - pay money, and send goods
/// back under `SR-nnnn`.
///
/// No rule lives here. SupplierLedgerService refuses a payment bigger than the debt, lowers the
/// payable by a credit note, and refuses stock below zero under D-93.
/// D-114 keeps accounting amounts readable under the Supplier module, not direct cost previews.
/// </summary>
public sealed class SuppliersViewModel : ObservableObject, IEmptyPage
{    /// <summary>
    /// Why this tab has nothing on it, in the shop's words (v0.33.0, D-89). **Null when it has
    /// rows** - the container page shows whichever tab is open.
    /// </summary>
    public EmptyHint? EmptyHint => EmptyPage.When(Suppliers.Count == 0, "Suppliers");

    /// <summary>
    /// Point C (owner, 2026-12-03): the second Add door - the one above the list - appears only
    /// while the list is genuinely empty. A search that finds nothing is not an empty shop, so it
    /// does not bring the door back. Recomputed from the list, never a stored flag.
    /// </summary>
    public bool ShowEmptyListDoor =>
        OneNewButton.OnlyWhenNothingMatches(Suppliers.Count, SearchText.Trim().Length > 0 || OnlyOwing);


    private readonly AppServices _services;
    private readonly User _user;
    private readonly Action? _onChanged;

    private string _searchText = string.Empty;
    private string _amountText = string.Empty;
    private string _method = "cash";
    private string _payNote = string.Empty;
    private bool _payInProgress;
    private readonly PostingAttemptGuard _paymentPosting = new();

    /// <summary>Portion 4: durable identity of the supplier payment attempt this form state represents.</summary>
    private string _paymentOperationId = Guid.NewGuid().ToString("N");
    private bool _returnInProgress;
    private bool _lastSupplierLoadSucceeded;
    private string _productSearch = string.Empty;
    private string _qtyText = string.Empty;
    private string _unit = "unit";
    private string _reason = SupplierLedgerService.ReasonExpired;
    private string _lineNote = string.Empty;
    private string _srNote = string.Empty;
    private bool _onlyOwing;
    private bool _isAddingSupplier;
    private string _newSupplierName = string.Empty;
    private string _newSupplierPhone = string.Empty;
    private string _newSupplierAgency = string.Empty;
    private readonly PostingAttemptGuard _newSupplierSave = new();
    private bool _cashReceived;
    private bool _hasSupplier;
    private bool _booksMatch = true;
    private string _booksLabel = "Pick a supplier to see the account.";
    private string _statusText = "Pick a supplier, or search by name, agency or phone.";
    private bool _isStatusError;
    private string _nameText = string.Empty;
    private string? _headerPhoto;
    private string _agencyText = "-";
    private string _phoneText = "-";
    private string _payableText = "Rs 0";
    private string _payableLabel = "settled";
    private string _purchasesText = "Rs 0";
    private string _paidText = "Rs 0";
    private string _creditedText = "Rs 0";
    private string _activityText = "-";
    private string _lastPurchaseText = "-";
    private string _trayTotalText = "Rs 0";
    private string _batchHint = "Search a medicine, then pick a batch.";
    private SupplierSummary? _selected;
    private List<SupplierSummary> _printSelection = new();
    private bool _canPrintSelection;
    private bool _accessAllowed = true;
    private bool? _lastCostKnown;
    private Product? _selectedProduct;
    private BatchRow? _selectedBatch;
    private ExpiredBatchRow? _selectedExpired;
    private ReturnTrayRow? _selectedTrayRow;

    public SuppliersViewModel(AppServices services, User user, Action? onChanged = null)
    {
        _services = services;
        _user = user;
        _onChanged = onChanged;

        RefreshCommand = new RelayCommand(Load);
        PhotosCommand = new RelayCommand(OpenPhotos);

        Editor = new CustomFieldsEditorViewModel(services, user, CustomFieldEntity.Supplier);
        PayCommand = new RelayCommand(Pay);
        StatementCommand = new RelayCommand(PrintStatement);
        PrintSelectionCommand = new RelayCommand(PrintSelection);
        PreviewCommand = new RelayCommand(Preview);
        WhatsAppStatementCommand = new RelayCommand(SendStatementOnWhatsApp);
        WhatsAppProfileCommand = new RelayCommand(SendProfileOnWhatsApp);
        ProductSearchCommand = new RelayCommand(SearchProducts);
        AddLineCommand = new RelayCommand(AddLine);
        RemoveLineCommand = new RelayCommand(RemoveLine);
        ClearTrayCommand = new RelayCommand(ClearTray);
        PostReturnCommand = new RelayCommand(PostReturn);
        AddExpiredCommand = new RelayCommand(AddExpired);

        // B1 (owner, 2026-12-02): creating a supplier lived only inside the dense Purchase row, so a
        // person entering the Suppliers page found no "add" at all. The same form now lives here, and
        // the rule stays where it already was: PartnerService.CreateSupplier decides who may create.
        BeginAddSupplierCommand = new RelayCommand(BeginAddSupplier);
        SaveNewSupplierCommand = new RelayCommand(SaveNewSupplier);
        CancelAddSupplierCommand = new RelayCommand(CancelAddSupplier);
        NewSupplierEditor = new CustomFieldsEditorViewModel(services, user, CustomFieldEntity.Supplier);

        Load();
    }

    public ObservableCollection<SupplierSummary> Suppliers { get; } = new();

    public ObservableCollection<SupplierMovement> Movements { get; } = new();

    public ObservableCollection<Product> Found { get; } = new();

    public ObservableCollection<BatchRow> Batches { get; } = new();

    public ObservableCollection<ReturnTrayRow> Tray { get; } = new();

    public ObservableCollection<ExpiredBatchRow> Expired { get; } = new();

    public IReadOnlyList<string> Units { get; } = new[] { "unit", "strip", "box" };

    public IReadOnlyList<string> Reasons { get; } = SupplierLedgerService.ReturnReasons;

    public IReadOnlyList<string> Methods { get; } = SupplierLedgerService.PaymentMethods;

    public RelayCommand RefreshCommand { get; }

    /// <summary>The photo gallery of the supplier on the page (F-41, D-21) - the licence, the card.</summary>
    public RelayCommand PhotosCommand { get; }

    /// <summary>The owner's own questions for a supplier (F-42) - drawn only if he made any.</summary>
    public CustomFieldsEditorViewModel Editor { get; }

    public RelayCommand PayCommand { get; }

    public RelayCommand StatementCommand { get; }

    /// <summary>Portion 11: the ticked suppliers, as one bulk job (the "Print selected" button).</summary>
    public RelayCommand PrintSelectionCommand { get; }

    /// <summary>Portion 11: the exact paper text on the screen before anything prints.</summary>
    public RelayCommand PreviewCommand { get; }

    /// <summary>Portion 12: the open statement as WhatsApp text plus a PDF the owner attaches by hand.</summary>
    public RelayCommand WhatsAppStatementCommand { get; }

    /// <summary>Portion 12: the short payable note (what the shop owes) as WhatsApp text, no file.</summary>
    public RelayCommand WhatsAppProfileCommand { get; }

    public RelayCommand ProductSearchCommand { get; }

    public RelayCommand AddLineCommand { get; }

    public RelayCommand RemoveLineCommand { get; }

    public RelayCommand ClearTrayCommand { get; }

    public RelayCommand PostReturnCommand { get; }

    public RelayCommand AddExpiredCommand { get; }

    /// <summary>The big "+ Add supplier" door on the suppliers page (B1).</summary>
    public RelayCommand BeginAddSupplierCommand { get; }

    public RelayCommand SaveNewSupplierCommand { get; }

    public RelayCommand CancelAddSupplierCommand { get; }

    /// <summary>Owner-made extra questions for the new supplier; the same editor Purchases uses.</summary>
    public CustomFieldsEditorViewModel NewSupplierEditor { get; }

    public bool CanWork => _accessAllowed;

    public bool IsNotAllowed => !CanWork;

    public string SearchText
    {
        get => _searchText;
        set
        {
            // Point C: typing narrows the list; an empty answer is "nothing matches" and must not
            // make the second Add door reappear as if the shop had no suppliers.
            if (SetProperty(ref _searchText, value)) OnPropertyChanged(nameof(ShowEmptyListDoor));
        }
    }

    public bool OnlyOwing
    {
        get => _onlyOwing;
        set
        {
            if (SetProperty(ref _onlyOwing, value))
            {
                Load();
            }
        }
    }

    public string AmountText
    {
        get => _amountText;
        set => SetProperty(ref _amountText, value);
    }

    public string Method
    {
        get => _method;
        set => SetProperty(ref _method, value);
    }

    public string PayNote
    {
        get => _payNote;
        set => SetProperty(ref _payNote, value);
    }

    public string ProductSearch
    {
        get => _productSearch;
        set => SetProperty(ref _productSearch, value);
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

    public string Reason
    {
        get => _reason;
        set => SetProperty(ref _reason, value);
    }

    public string LineNote
    {
        get => _lineNote;
        set => SetProperty(ref _lineNote, value);
    }

    public string SrNote
    {
        get => _srNote;
        set => SetProperty(ref _srNote, value);
    }

    public bool CashReceived
    {
        get => _cashReceived;
        set => SetProperty(ref _cashReceived, value);
    }

    public SupplierSummary? Selected
    {
        get => _selected;
        set
        {
            // A tray belongs to one supplier: moving to another person clears it, a refresh of the
            // same person keeps it (otherwise paying a bill would silently throw away a return).
            var differentSupplier = _selected?.Id != value?.Id;

            if (SetProperty(ref _selected, value))
            {
                if (differentSupplier)
                {
                    ClearTray();
                }

                ShowSupplier();
            }
        }
    }

    public Product? SelectedProduct
    {
        get => _selectedProduct;
        set
        {
            if (SetProperty(ref _selectedProduct, value))
            {
                LoadBatches();
            }
        }
    }

    public BatchRow? SelectedBatch
    {
        get => _selectedBatch;
        set
        {
            if (SetProperty(ref _selectedBatch, value))
            {
                BatchHint = value is null
                    ? "Pick a batch."
                    : "Batch " + value.BatchNo + ": " + value.QtyLabel + " on the shelf, "
                      + value.ValueLabel + " at cost, " + value.ExpiryLabel;
            }
        }
    }

    public ExpiredBatchRow? SelectedExpired
    {
        get => _selectedExpired;
        set => SetProperty(ref _selectedExpired, value);
    }

    public ReturnTrayRow? SelectedTrayRow
    {
        get => _selectedTrayRow;
        set => SetProperty(ref _selectedTrayRow, value);
    }

    /// <summary>
    /// A supplier can only be created by the owner or a manager (PartnerService.CreateSupplier says
    /// so in one place). The button is therefore hidden - not merely disabled - for everyone else,
    /// so no cashier is told "no" by a form that was never theirs to use.
    /// </summary>
    public bool CanAddSupplier => _user.CanManage && CanWork;

    /// <summary>True while the new-supplier card is on the page; the account panel steps aside.</summary>
    public bool IsAddingSupplier
    {
        get => _isAddingSupplier;
        private set
        {
            if (SetProperty(ref _isAddingSupplier, value))
            {
                OnPropertyChanged(nameof(CanOpenAddForm));
                OnPropertyChanged(nameof(CanWorkOnSupplier));
            }
        }
    }

    /// <summary>The list can open the form only when it is not already open.</summary>
    public bool CanOpenAddForm => CanAddSupplier && !IsAddingSupplier;

    /// <summary>Pay/return/statement all sit on a supplier - never on the empty add-form page.</summary>
    public bool CanWorkOnSupplier => CanWork && !IsAddingSupplier;

    public string NewSupplierName
    {
        get => _newSupplierName;
        set => SetProperty(ref _newSupplierName, value);
    }

    public string NewSupplierPhone
    {
        get => _newSupplierPhone;
        set => SetProperty(ref _newSupplierPhone, value);
    }

    public string NewSupplierAgency
    {
        get => _newSupplierAgency;
        set => SetProperty(ref _newSupplierAgency, value);
    }

    public bool HasSupplier
    {
        get => _hasSupplier;
        private set => SetProperty(ref _hasSupplier, value);
    }

    public bool BooksMatch
    {
        get => _booksMatch;
        private set
        {
            if (SetProperty(ref _booksMatch, value))
            {
                OnPropertyChanged(nameof(BooksMismatch));
            }
        }
    }

    public bool BooksMismatch => !_booksMatch;

    public string BooksLabel
    {
        get => _booksLabel;
        private set => SetProperty(ref _booksLabel, value);
    }

    /// <summary>The cover photo of the shown supplier, or null for initials (D-127 person card).</summary>
    public string? HeaderPhoto
    {
        get => _headerPhoto;
        private set => SetProperty(ref _headerPhoto, value);
    }

    public string NameText
    {
        get => _nameText;
        private set => SetProperty(ref _nameText, value);
    }

    public string AgencyText
    {
        get => _agencyText;
        private set => SetProperty(ref _agencyText, value);
    }

    public string PhoneText
    {
        get => _phoneText;
        private set => SetProperty(ref _phoneText, value);
    }

    public string PayableText
    {
        get => _payableText;
        private set => SetProperty(ref _payableText, value);
    }

    public string PayableLabel
    {
        get => _payableLabel;
        private set => SetProperty(ref _payableLabel, value);
    }

    public string PurchasesText
    {
        get => _purchasesText;
        private set => SetProperty(ref _purchasesText, value);
    }

    public string PaidText
    {
        get => _paidText;
        private set => SetProperty(ref _paidText, value);
    }

    public string CreditedText
    {
        get => _creditedText;
        private set => SetProperty(ref _creditedText, value);
    }

    public string ActivityText
    {
        get => _activityText;
        private set => SetProperty(ref _activityText, value);
    }

    public string LastPurchaseText
    {
        get => _lastPurchaseText;
        private set => SetProperty(ref _lastPurchaseText, value);
    }

    public string TrayTotalText
    {
        get => _trayTotalText;
        private set => SetProperty(ref _trayTotalText, value);
    }

    public string BatchHint
    {
        get => _batchHint;
        private set => SetProperty(ref _batchHint, value);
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

    // ------------------------------------------------------------------- loading

    public void Load()
    {
        _lastSupplierLoadSucceeded = false;
        if (!UpdateAccess()) return;
        var keep = Selected?.Id;

        var result = _services.SupplierLedger.List(_user, SearchText, OnlyOwing);

        Suppliers.Clear();

        if (!result.Ok || result.Value is null)
        {
            ClearSensitiveData();
            SetStatus(result.Error ?? "The suppliers could not be loaded.", true);
            return;
        }

        foreach (var row in result.Value!)
        {
            Suppliers.Add(row);
        }

        _lastSupplierLoadSucceeded = true;
        Selected = Suppliers.FirstOrDefault(row => row.Id == keep) ?? Suppliers.FirstOrDefault();
        OnPropertyChanged(nameof(ShowEmptyListDoor));

        if (Suppliers.Count == 0)
        {
            SetStatus(OnlyOwing ? "Every supplier is settled." : "No supplier matches that search.", false);
        }

        LoadExpired();
    }

    private bool LoadExpired()
    {
        SelectedExpired = null;
        Expired.Clear();

        var result = _services.SupplierLedger.ExpiredBatches(_user);

        if (!result.Ok || result.Value is null) return false;
        foreach (var row in result.Value) Expired.Add(row);
        return true;
    }

    private void ShowSupplier()
    {
        Movements.Clear();
        Editor.Load(Selected?.Id ?? 0);

        ClearAccount();
        if (Selected is null) return;
        var page = _services.SupplierLedger.Page(_user, Selected.Id);
        if (!page.Ok || page.Value is null)
        {
            ClearSensitiveData();
            BooksMatch = false;
            BooksLabel = page.Error ?? "The account could not be loaded.";
            return;
        }
        var data = page.Value;
        HasSupplier = true;
        NameText = data.Summary.Name;
        AgencyText = data.Summary.AgencyLabel;
        PhoneText = data.Summary.PhoneLabel;
        PayableText = data.Summary.PayableText;
        PayableLabel = data.Summary.PayableLabel;
        PurchasesText = data.Summary.PurchasesText;
        PaidText = data.Summary.PaidText;
        CreditedText = data.Summary.CreditedText;
        ActivityText = data.Summary.ActivityText;
        LastPurchaseText = "Last purchase: " + data.Summary.LastPurchaseLabel;

        var covers = _services.Photos.CoversFor(_user, PhotoEntity.Supplier, new[] { Selected.Id });
        HeaderPhoto = covers.TryGetValue(Selected.Id, out var cover) ? cover : null;

        foreach (var line in data.Lines)
        {
            Movements.Add(line);
        }

        PayableText = Money.Format(data.StoredPaisa);
        BooksMatch = data.BooksMatch;
        BooksLabel = data.BooksLabel;
    }

    // ------------------------------------------------------------------- actions

    private void Pay()
    {
        if (_payInProgress) return;
        if (!_paymentPosting.Ready)
        {
            SetStatus("Previous supplier payment needs verification. Do not pay again; check payment history/account/drawer before reopening the page.", true);
            return;
        }
        _payInProgress = true;
        try
        {
            if (!UpdateAccess()) return;
            if (Selected is null)
            {
                SetStatus("Pick a supplier first.", true);
                return;
            }

            if (!Money.TryParse(AmountText, out var rupees) || rupees <= 0)
            {
                SetStatus("Type the money paid, for example 5000.", true);
                return;
            }

            var supplierId = Selected.Id;
            var name = Selected.Name;

            if (!_paymentPosting.TryBegin()) return;
            var result = _services.SupplierLedger.Pay(_user, supplierId, Money.ToPaisa(rupees), Method, PayNote, _paymentOperationId);

            if (!result.Ok)
            {
                _paymentPosting.ObserveFailure(result);
                if (!UpdateAccess()) return;
                SetStatus(result.Error ?? "The payment could not be recorded.", true);
                return;
            }

            _paymentPosting.AcknowledgeCommit(); // Before any UI callback or cleanup.
            // The committed identity is consumed; the next payment is a fresh request.
            _paymentOperationId = Guid.NewGuid().ToString("N");
            var savedWarnings = result.Warnings.Count > 0 ? " " + string.Join(" ", result.Warnings) : string.Empty;
            var payment = result.Value!;
            try
            {
                if (payment is null) throw new InvalidOperationException("Acknowledged payment has no result.");
                AmountText = string.Empty;
                PayNote = string.Empty;
                ReloadKeeping(supplierId);
                if (!_lastSupplierLoadSucceeded)
                {
                    SetStatus("SAVED. Supplier payment was stored, but the account could not refresh. Do not pay again; refresh and check the payment history.", true);
                    return;
                }
                AmountText = string.Empty;
                PayNote = string.Empty;
                _onChanged?.Invoke();
                if (!UpdateAccess())
                {
                    SetStatus("SAVED. Supplier payment was stored, but current access changed. Do not pay again; sign in or refresh to check the payment history.", true);
                    return;
                }
                SetStatus("SAVED. " + name + ": " + Money.Format(payment.AmountPaisa) + " paid (" + payment.Code + "). Payable now "
                          + Money.Format(payment.NewBalancePaisa) + "." + savedWarnings, false);
                AmountText = string.Empty;
                PayNote = string.Empty;
                _paymentPosting.CompleteReset();
            }
            catch (Exception exception)
            {
                _services.Log.Error("Supplier payment was committed but its page or callback could not finish.", exception);
                ClearSensitiveData();
                SetStatus("SAVED. Supplier payment was stored, but the page could not finish. Do not pay again; refresh and check the payment history.", true);
            }
        }
        catch (Exception exception)
        {
            var started = !_paymentPosting.Ready;
            _paymentPosting.ObserveException();
            _services.Log.Error("Supplier payment attempt or UI callback failed.", exception);
            SetStatus(!started
                ? "No new payment was recorded. The input or access check could not finish; refresh before retrying."
                : _paymentPosting.WasAcknowledged
                ? "SAVED. Supplier payment was stored, but the page could not finish. Do not pay again; verify history/account/drawer before reopening."
                : "The supplier payment outcome is unconfirmed. Do not pay again; verify history/account/drawer before reopening.", true);
        }
        finally { _payInProgress = false; }
    }

    /// <summary>True when two or more suppliers are ticked for the bulk buttons.</summary>
    public bool CanPrintSelection
    {
        get => _canPrintSelection;
        private set => SetProperty(ref _canPrintSelection, value);
    }

    /// <summary>
    /// The list's ticked rows, carried over by the code-behind (a list cannot bind its own
    /// multi-selection). Only ids are kept: the paper is rebuilt from the database at print time.
    /// </summary>
    public void SetPrintSelection(IEnumerable<SupplierSummary> rows)
    {
        _printSelection = (rows ?? Enumerable.Empty<SupplierSummary>()).Where(row => row is not null).Distinct().ToList();
        CanPrintSelection = _printSelection.Count > 1;
    }

    private void PrintStatement()
    {
        if (!UpdateAccess()) return;
        if (_printSelection.Count > 1 && _services.Settings.GetBool("printer.defaultBulk", false))
        {
            PrintBulk(_printSelection.Select(row => row.Id).ToList());
            return;
        }
        if (Selected is null) { SetStatus("Pick an account first.", true); return; }
        var result = ExternalDocumentDoor.PrintAccounts(_services, _user, new[] { Selected.Id }, supplier: true);
        SetStatus(result.Message, !result.Ok);
    }

    /// <summary>The explicit bulk button: always the ticked suppliers, whatever the setting says.</summary>
    private void PrintSelection()
    {
        if (!UpdateAccess()) return;
        if (_printSelection.Count < 2)
        {
            SetStatus("Tick two or more suppliers first (hold Ctrl and click).", true);
            return;
        }

        PrintBulk(_printSelection.Select(row => row.Id).ToList());
    }

    private void PrintBulk(List<int> ids)
    {
        if (!UpdateAccess()) return;
        var result = ExternalDocumentDoor.PrintAccounts(_services, _user, ids, supplier: true);
        SetStatus(result.Message, !result.Ok);
    }

    /// <summary>
    /// The paper text on the screen first: the ticked set when several are ticked, else the open
    /// supplier's statement.
    /// </summary>
    private void Preview()
    {
        if (!UpdateAccess()) return;
        var ids = _printSelection.Count > 1 ? _printSelection.Select(row => row.Id).ToArray()
            : Selected is not null ? new[] { Selected.Id } : Array.Empty<int>();
        if (ids.Length == 0) { SetStatus("Pick an account first.", true); return; }
        var result = ExternalDocumentDoor.PrintAccounts(_services, _user, ids, supplier: true, preview: true);
        SetStatus(result.Message, !result.Ok);
    }

    /// <summary>
    /// The open supplier's statement to WhatsApp: the statement text in the message, the same
    /// statement as a PDF file. The supplier's own phone is dialled when the book has one.
    /// </summary>
    private void SendStatementOnWhatsApp()
    {
        if (!UpdateAccess()) return;
        if (Selected is null) { SetStatus("Pick an account first.", true); return; }
        var result = ExternalDocumentDoor.ShareAccount(_services, _user, Selected.Id, supplier: true);
        SetStatus(result.Message, !result.Ok);
    }

    /// <summary>The short payable note to WhatsApp: what the shop owes, in one message, no file.</summary>
    private void SendProfileOnWhatsApp()
    {
        if (!UpdateAccess()) return;
        if (Selected is null) { SetStatus("Pick an account first.", true); return; }
        var result = ExternalDocumentDoor.ShareAccount(_services, _user, Selected.Id, supplier: true);
        SetStatus(result.Message, !result.Ok);
    }

    private void SearchProducts()
    {
        if (!UpdateAccess()) return;
        var result = _services.Products.Search(_user, ProductSearch, purpose: ProductReadPurpose.SupplierReturn);

        Found.Clear();
        Batches.Clear();

        if (!result.Ok)
        {
            SetStatus(result.Error ?? "The medicines could not be searched.", true);
            return;
        }

        foreach (var product in result.Value!.Take(30))
        {
            Found.Add(product);
        }

        if (Found.Count == 0)
        {
            SetStatus("No medicine matches that search.", false);
        }
    }

    private void LoadBatches()
    {
        Batches.Clear();
        SelectedBatch = null;

        if (SelectedProduct is null)
        {
            BatchHint = "Search a medicine, then pick a batch.";
            return;
        }

        var result = _services.Stock.Batches(_user, SelectedProduct.Id, ProductReadPurpose.SupplierReturn);

        if (!result.Ok)
        {
            SetStatus(result.Error ?? "The batches could not be loaded.", true);
            return;
        }

        foreach (var batch in result.Value!)
        {
            Batches.Add(batch);
        }

        BatchHint = Batches.Count == 0
            ? SelectedProduct.Name + " has no live batch on the shelf."
            : "Pick the batch that is going back.";
    }

    private void AddLine()
    {
        if (!UpdateAccess()) return;
        if (SelectedBatch is null || SelectedProduct is null)
        {
            SetStatus("Pick a medicine and a batch first.", true);
            return;
        }

        if (!Qty.TryParse(QtyText, out var qty) || qty <= 0)
        {
            SetStatus("Type how much is going back, for example 2.", true);
            return;
        }

        var prepared = _services.SupplierLedger.PrepareReturnLine(_user, SelectedProduct.Id, SelectedBatch.Id);
        if (!prepared.Ok || prepared.Value is null)
        {
            SetStatus(prepared.Error ?? "The current batch could not be prepared. No tray values were changed.", true);
            return;
        }
        var fresh = prepared.Value;
        var perUnit = Packs.PerUnit(fresh.BoxStrips, fresh.StripTablets, Unit);
        var qtyBase = Calc.ToBase(qty, perUnit);
        var cost = fresh.CostPaisa;

        // The same batch twice would make the tray lie about the stock, so the second entry replaces
        // the first - one line per batch, like the service expects.
        var existing = Tray.FirstOrDefault(row => row.BatchId == SelectedBatch.Id);
        if (existing is not null)
        {
            Tray.Remove(existing);
        }

        Tray.Add(new ReturnTrayRow
        {
            ProductId = SelectedProduct.Id,
            BatchId = SelectedBatch.Id,
            ProductName = fresh.ProductName,
            BatchNo = fresh.BatchNo ?? string.Empty,
            QtyEntered = qty,
            Unit = Unit,
            QtyBase = qtyBase,
            CostPaisa = cost,
            CostKnown = fresh.CostKnown
        });

        QtyText = string.Empty;
        RefreshTrayTotal();
        SetStatus("Added: " + SelectedProduct.Name + " (" + SelectedBatch.BatchNo + ").", false);
    }

    private void RemoveLine()
    {
        if (SelectedTrayRow is null)
        {
            SetStatus("Pick a line in the tray first.", true);
            return;
        }

        Tray.Remove(SelectedTrayRow);
        RefreshTrayTotal();
    }

    private void ClearTray()
    {
        Tray.Clear();
        RefreshTrayTotal();
    }

    private void AddExpired()
    {
        if (!UpdateAccess()) return;
        if (SelectedExpired is null)
        {
            SetStatus("Pick an expired batch in the list first.", true);
            return;
        }

        // Re-read on use: the displayed object may predate a permission/account/stock change.
        var selectedBatchId = SelectedExpired.BatchId;
        var current = _services.SupplierLedger.ExpiredBatches(_user, 500);
        var row = current.Value?.FirstOrDefault(item => item.BatchId == selectedBatchId);
        if (!current.Ok || row is null)
        {
            SetStatus(current.Error ?? "That batch is no longer in the current expired-stock selection. Refresh and try again.", true);
            return;
        }
        var prepared = _services.SupplierLedger.PrepareReturnLine(_user, row.ProductId, row.BatchId);
        if (!prepared.Ok || prepared.Value is null)
        {
            SetStatus(prepared.Error ?? "The expired return line could not be prepared.", true);
            return;
        }
        var fresh = prepared.Value;

        var existing = Tray.FirstOrDefault(line => line.BatchId == row.BatchId);
        if (existing is not null)
        {
            Tray.Remove(existing);
        }

        // The whole batch goes back at purchase cost - the one-click path of Spec 9.3.3.
        Tray.Add(new ReturnTrayRow
        {
            ProductId = row.ProductId,
            BatchId = row.BatchId,
            ProductName = row.ProductName,
            BatchNo = row.BatchNo,
            QtyEntered = fresh.QtyBase,
            Unit = "unit",
            QtyBase = fresh.QtyBase,
            CostPaisa = fresh.CostPaisa,
            CostKnown = fresh.CostKnown
        });

        RefreshTrayTotal();
        SetStatus("Added the whole expired batch: " + row.Caption + ".", false);
    }

    private void RefreshTrayTotal()
    {
        var total = Tray.Sum(row => row.ValuePaisa);
        TrayTotalText = Tray.Any(row => !row.CostKnown)
            ? "Cost hidden — quantity-only tray (" + Tray.Count + " batch(es)); settlement calculated on save"
            : Money.Format(total) + " in " + Tray.Count + " batch(es)";
    }

    private void PostReturn()
    {
        if (_returnInProgress) return;
        _returnInProgress = true;
        try
        {
            if (!UpdateAccess()) return;
            if (Selected is null)
            {
                SetStatus("Pick a supplier first.", true);
                return;
            }

            if (Tray.Count == 0)
            {
                SetStatus("Add at least one batch to the tray.", true);
                return;
            }

            var supplierId = Selected.Id;
            var name = Selected.Name;

            var input = new SupplierReturnInput
            {
                SupplierId = supplierId,
                Reason = Reason,
                Note = string.IsNullOrWhiteSpace(SrNote) ? LineNote : SrNote,
                CashReceived = CashReceived
            };

            foreach (var row in Tray)
            {
                input.Lines.Add(new SupplierReturnLineInput
                {
                    ProductId = row.ProductId,
                    BatchId = row.BatchId,
                    QtyEntered = row.QtyEntered,
                    Unit = row.Unit
                });
            }

            var result = _services.SupplierLedger.Return(_user, input);

            if (!result.Ok)
            {
                if (!UpdateAccess()) return;
                SetStatus(result.Error ?? "The return could not be saved.", true);
                return;
            }

            var saved = result.Value!;
            try
            {
                ClearTray();
                SrNote = string.Empty;
                CashReceived = false;
                ReloadKeeping(supplierId);
                if (!_lastSupplierLoadSucceeded)
                {
                    SetStatus("SAVED. Supplier return was stored, but the account could not refresh. Do not return these goods again; refresh and check return history.", true);
                    return;
                }
                if (!LoadExpired())
                {
                    SetStatus("SAVED. Supplier return was stored, but the expired-stock list could not refresh. Do not return these goods again; refresh and check return history.", true);
                    return;
                }
                _onChanged?.Invoke();
                if (!UpdateAccess())
                {
                    SetStatus("SAVED. Supplier return was stored, but current access changed. Do not return these goods again; sign in or refresh to check return history.", true);
                    return;
                }
                var message = "SAVED. " + saved.Code + ": " + name + " took back " + saved.TotalText + " ("
                              + saved.SettlementLabel.ToLowerInvariant() + "). Payable now "
                              + Money.Format(saved.NewPayablePaisa) + ".";
                foreach (var warning in saved.Warnings) message += " " + warning;
                SetStatus(message, false);
            }
            catch (Exception exception)
            {
                _services.Log.Error("Supplier return was committed but its page or callback could not finish.", exception);
                ClearSensitiveData();
                SetStatus("SAVED. Supplier return was stored, but the page could not finish. Do not return these goods again; refresh and check return history.", true);
            }
        }
        finally { _returnInProgress = false; }
    }

    /// <summary>Reloads the list but keeps the same supplier open on the right.</summary>
    private void ReloadKeeping(int supplierId)
    {
        _lastSupplierLoadSucceeded = false;
        if (!UpdateAccess()) return;
        var result = _services.SupplierLedger.List(_user, SearchText, OnlyOwing);
        if (!result.Ok || result.Value is null)
        {
            ClearSensitiveData();
            SetStatus(result.Error ?? "The suppliers could not be loaded.", true);
            return;
        }
        Suppliers.Clear();
        foreach (var row in result.Value) Suppliers.Add(row);
        _lastSupplierLoadSucceeded = true;
        Selected = Suppliers.FirstOrDefault(row => row.Id == supplierId) ?? Suppliers.FirstOrDefault();
        ShowSupplier();
    }

    /// <summary>Opens the photo window for the supplier whose account is on the screen.</summary>
    private void OpenPhotos()
    {
        if (Selected is null)
        {
            SetStatus("Choose a supplier first.", true);
            return;
        }

        PhotoWindow.Show(_services, _user, PhotoEntity.Supplier, Selected.Id, Selected.Name);
    }

    public void RefreshAccess()
    {
        var wasAllowed = _accessAllowed;
        if (!UpdateAccess()) return;
        if (!wasAllowed) Load();
    }

    // ---------------------------- adding a supplier (B1) ----------------------------

    private void BeginAddSupplier()
    {
        if (!_newSupplierSave.Ready)
        {
            SetStatus("Verify the previous supplier creation before reopening this form. Do not add it again.", true);
            return;
        }
        if (!_user.CanManage)
        {
            SetStatus("Only the owner or a manager can add suppliers.", true);
            return;
        }
        if (!UpdateAccess()) return;

        NewSupplierEditor.LoadNew();
        NewSupplierName = string.Empty;
        NewSupplierPhone = string.Empty;
        NewSupplierAgency = string.Empty;
        IsAddingSupplier = true;
        SetStatus("Type the name (agency and phone if they give them) and press Add supplier.", false);
    }

    private void CancelAddSupplier()
    {
        IsAddingSupplier = false;
        SetStatus(_newSupplierSave.Ready
            ? "No supplier was added."
            : "The previous supplier save needs verification. Cancel did not undo it; do not add it again.",
            !_newSupplierSave.Ready);
    }

    private void SaveNewSupplier()
    {
        if (!_user.CanManage)
        {
            SetStatus("Only the owner or a manager can add suppliers.", true);
            return;
        }
        if (!UpdateAccess()) return;
        if (!IsAddingSupplier)
        {
            SetStatus("Open the new supplier form first.", true);
            return;
        }
        if (!NewSupplierEditor.LoadedSuccessfully)
        {
            SetStatus("Supplier extra fields could not be loaded. Reopen the form.", true);
            return;
        }
        if (!_newSupplierSave.TryBegin())
        {
            SetStatus("Verify the previous supplier creation before reopening this page. Do not add it again.", true);
            return;
        }

        try
        {
            var result = _services.Partners.CreateSupplier(_user, NewSupplierName, NewSupplierPhone, NewSupplierAgency,
                NewSupplierEditor.AnswerValues(), NewSupplierEditor.StagedPhotoForSave());
            if (!result.Ok)
            {
                _newSupplierSave.ObserveFailure(result);
                SetStatus(result.Error ?? "The supplier save outcome is unconfirmed. Verify before retrying.", true);
                return;
            }

            _newSupplierSave.AcknowledgeCommit();
            var newId = result.Value;
            IsAddingSupplier = false;
            NewSupplierName = NewSupplierPhone = NewSupplierAgency = string.Empty;
            NewSupplierEditor.LoadNew();

            // The new supplier must be visible even if a filter was on, or the owner reads success and
            // cannot find them. The search is cleared on purpose; "only owing" is left as he set it.
            SearchText = string.Empty;
            Load();
            Selected = Suppliers.FirstOrDefault(row => row.Id == newId);

            if (Selected?.Id != newId)
            {
                SetStatus("SAVED. Supplier #" + newId + " was created, but could not be selected. Verify the list before reopening this page; do not add it again.", true);
                return;
            }

            _onChanged?.Invoke();
            SetStatus("Added: " + NameText + ". Nothing is owed yet.", false);
            _newSupplierSave.CompleteReset();
        }
        catch (Exception exception)
        {
            _newSupplierSave.ObserveException();
            _services.Log.Error("Supplier creation from the Suppliers page did not finish its UI flow.", exception);
            SetStatus(_newSupplierSave.WasAcknowledged
                ? "SAVED. The supplier was created, but the page did not finish. Verify the list before reopening this page; do not add it again."
                : "Supplier save outcome is unconfirmed. Verify records and gallery before reopening this page; do not add it again.", true);
        }
    }

    private bool UpdateAccess()
    {
        var access = _services.SupplierLedger.CheckReadAccess(_user);
        if (!access.Ok || access.Value is null)
        {
            SetAccessAllowed(false);
            _lastCostKnown = null;
            ClearSensitiveData();
            SetStatus(access.Error ?? "Current Supplier access is required.", true);
            return false;
        }
        SetAccessAllowed(true);
        if (_lastCostKnown != access.Value.CostKnown)
        {
            _lastCostKnown = access.Value.CostKnown;
            MaskDirectCosts();
            LoadExpired();
        }
        return true;
    }

    private void SetAccessAllowed(bool allowed)
    {
        if (SetProperty(ref _accessAllowed, allowed, nameof(CanWork)))
        {
            OnPropertyChanged(nameof(IsNotAllowed));
            OnPropertyChanged(nameof(CanAddSupplier));
            OnPropertyChanged(nameof(CanOpenAddForm));
            OnPropertyChanged(nameof(CanWorkOnSupplier));
        }
    }

    private void MaskDirectCosts()
    {
        Found.Clear();
        SelectedProduct = null;
        Batches.Clear();
        SelectedBatch = null;
        SelectedExpired = null;
        SelectedTrayRow = null;
        BatchHint = "Choose a fresh batch. Direct costs require Cost permission and main ON.";
        var rows = Tray.ToList();
        Tray.Clear();
        foreach (var row in rows)
        {
            row.CostKnown = false;
            row.CostPaisa = 0;
            Tray.Add(row); // rebind computed labels; quantities/IDs remain intact
        }
        RefreshTrayTotal();
    }

    private void ClearAccount()
    {
        HasSupplier = false;
        Movements.Clear();
        NameText = string.Empty;
        HeaderPhoto = null;
        AgencyText = PhoneText = ActivityText = LastPurchaseText = "—";
        PayableText = PayableLabel = PurchasesText = PaidText = CreditedText = "hidden";
        BooksLabel = "Select a supplier with current Supplier access.";
        BooksMatch = false;
    }

    private void ClearSensitiveData()
    {
        AmountText = PayNote = string.Empty;
        _lastSupplierLoadSucceeded = false;
        StatusText = string.Empty;
        IsStatusError = false;
        Suppliers.Clear();
        Selected = null;
        ClearAccount();
        Expired.Clear();
        MaskDirectCosts();
        ClearTray();
        _printSelection.Clear();
        CanPrintSelection = false;
    }

    private void SetStatus(string message, bool isError)
    {
        StatusText = message;
        IsStatusError = isError;
    }

    /// <summary>One batch waiting to go back: what the tray shows and what `SR-nnnn` will save.</summary>
    public sealed class ReturnTrayRow
    {
        public int ProductId { get; set; }

        public int BatchId { get; set; }

        public string ProductName { get; set; } = string.Empty;

        public string BatchNo { get; set; } = string.Empty;

        public double QtyEntered { get; set; }

        public string Unit { get; set; } = "unit";

        public double QtyBase { get; set; }

        public long CostPaisa { get; set; }

        public bool CostKnown { get; set; }

        public long ValuePaisa => CostKnown ? Calc.Round(QtyBase * CostPaisa) : 0;

        public string QtyLabel => Qty.Format(QtyEntered) + " " + Unit;

        public string ValueLabel => CostKnown ? Money.Format(ValuePaisa) : "hidden";

        public string Caption => ProductName + " - " + BatchNo;
    }
}
