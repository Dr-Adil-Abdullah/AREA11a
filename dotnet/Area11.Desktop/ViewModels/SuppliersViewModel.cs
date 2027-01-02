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
/// No rule lives here. SupplierLedgerService records a payment bigger than the debt as an advance, lowers the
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
    private Place? _newSupplierPlace;
    private string _newSupplierPlaceText = string.Empty;
    private string _newSupplierLimitText = string.Empty;
    private string _newSupplierNoteText = string.Empty;
    private string _newSupplierNoteMoreText = string.Empty;
    private bool _newSupplierNoteExpanded;
    private readonly PostingAttemptGuard _newSupplierSave = new();
    private readonly PostingAttemptGuard _editSupplierSave = new();
    private bool _isEditingSupplier;
    private int _editSupplierId;
    private EditVersion? _editSupplierVersion;
    private string _editSupplierName = string.Empty;
    private string _editSupplierPhone = string.Empty;
    private string _editSupplierAgency = string.Empty;
    // Point G: the address column existed from the first migration and no screen ever showed it.
    private string _editSupplierAddress = string.Empty;
    private string _newSupplierAddress = string.Empty;
    private Place? _editSupplierPlace;
    private bool _editSupplierPlaceTouched;
    private int _editSupplierStoredPlaceId;
    private string _editSupplierLimitText = string.Empty;
    private string _editSupplierNoteText = string.Empty;
    private string _editSupplierNoteMoreText = string.Empty;
    private bool _editSupplierNoteExpanded;
    private bool _cashReceived;
    private bool _useReturnOnline;
    private bool _useReturnSplit;
    private string _returnCashText = string.Empty;
    private string _returnOnlineText = string.Empty;
    private string _returnCreditText = string.Empty;
    private string _returnGoodsText = string.Empty;
    private bool _hasSupplier;
    private bool _booksMatch = true;
    private string _booksLabel = "Pick a supplier to see the account.";
    private string _statusText = "Pick a supplier, or search by name, agency, phone, address or city.";
    private bool _isStatusError;
    private string _nameText = string.Empty;
    private string? _headerPhoto;
    private string _agencyText = "-";
    private string _phoneText = "-";
    private string _addressText = string.Empty;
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
        AddSupplierPlaceCommand = new RelayCommand(AddNewSupplierPlace);
        MoreSupplierNoteCommand = new RelayCommand(ToggleSupplierNoteMore);
        EditSupplierCommand = new RelayCommand(BeginEditSupplier);
        SaveSupplierEditCommand = new RelayCommand(SaveSupplierEdit);
        CancelSupplierEditCommand = new RelayCommand(CancelSupplierEdit);

        Editor = new CustomFieldsEditorViewModel(services, user, CustomFieldEntity.Supplier);
        PayCommand = new RelayCommand(Pay);
        ReturnWalletChoice.Method = PaymentRoutes.Online;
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
        EditSupplierEditor = new CustomFieldsEditorViewModel(services, user, CustomFieldEntity.Supplier);
        MoreSupplierEditNoteCommand = new RelayCommand(ToggleSupplierEditNoteMore);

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

    public AccountPaymentChoice PaymentChoice { get; } = new(SupplierLedgerService.PaymentMethods, "Paying wallet");

    public AccountPaymentChoice ReturnWalletChoice { get; } = new(new[] { "online" }, "Return wallet");

    public bool CanChooseReturnCredit => _user.IsOwner;
    public bool IsReturnSplit => UseReturnSplit;
    public bool IsReturnOnline => UseReturnOnline;
    public bool ShowReturnWallet => IsReturnSplit || IsReturnOnline;
    public bool UseReturnOnline
    {
        get => _useReturnOnline;
        set
        {
            if (!SetProperty(ref _useReturnOnline, value)) return;
            if (value)
            {
                if (_cashReceived) CashReceived = false;
                if (_useReturnSplit) UseReturnSplit = false;
            }
            NotifyReturnModeChanged();
        }
    }
    public bool UseReturnSplit
    {
        get => _useReturnSplit;
        set
        {
            if (!SetProperty(ref _useReturnSplit, value)) return;
            if (value)
            {
                if (_cashReceived) CashReceived = false;
                if (_useReturnOnline) UseReturnOnline = false;
            }
            NotifyReturnModeChanged();
        }
    }

    private void NotifyReturnModeChanged()
    {
        OnPropertyChanged(nameof(IsReturnSplit));
        OnPropertyChanged(nameof(IsReturnOnline));
        OnPropertyChanged(nameof(ShowReturnWallet));
        OnPropertyChanged(nameof(ReturnStatusText));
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

    public string ReturnCashText
    {
        get => _returnCashText;
        set => SetProperty(ref _returnCashText, value);
    }

    public string ReturnOnlineText
    {
        get => _returnOnlineText;
        set => SetProperty(ref _returnOnlineText, value);
    }

    public string ReturnCreditText
    {
        get => _returnCreditText;
        set => SetProperty(ref _returnCreditText, value);
    }

    public string ReturnGoodsText
    {
        get => _returnGoodsText;
        set => SetProperty(ref _returnGoodsText, value);
    }

    public string ReturnStatusText => IsReturnSplit
        ? "Split total must equal this tray. Cash and Online are entered; only Credit may fill a remainder. Goods is a split part."
        : IsReturnOnline
            ? "Direct online return: choose a wallet. The supplier payable stays unchanged for this money part."
            : CashReceived
                ? "Direct cash return: the supplier payable stays unchanged; the drawer receives the cash."
                : "Direct credit note (Owner only): it lowers what the shop owes the supplier.";

    public bool CashReceived
    {
        get => _cashReceived;
        set
        {
            if (!SetProperty(ref _cashReceived, value)) return;
            if (value)
            {
                if (_useReturnSplit) UseReturnSplit = false;
                if (_useReturnOnline) UseReturnOnline = false;
            }
            NotifyReturnModeChanged();
        }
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
                    PaymentChoice.Wallet = null;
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
                OnPropertyChanged(nameof(IsEditingOrAdding));
            }
        }
    }

    /// <summary>The list can open the form only when it is not already open.</summary>
    public bool CanOpenAddForm => CanAddSupplier && !IsAddingSupplier && !IsEditingSupplier;

    /// <summary>Pay/return/statement all sit on a supplier - never on the empty add-form page.</summary>
    public bool CanWorkOnSupplier => CanWork && !IsAddingSupplier && !IsEditingSupplier;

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

    /// <summary>Point G: the street address on the new-supplier card too (optional).</summary>
    public string NewSupplierAddress
    {
        get => _newSupplierAddress;
        set => SetProperty(ref _newSupplierAddress, value);
    }

    // ------------- owner's point E: city, limit and note on the new-supplier card --------------

    /// <summary>The cities offered for a supplier - never a customer's area.</summary>
    public ObservableCollection<Place> NewSupplierPlaces { get; } = new();

    public Place? NewSupplierPlace
    {
        get => _newSupplierPlace;
        set => SetProperty(ref _newSupplierPlace, value);
    }

    public string NewSupplierPlaceText
    {
        get => _newSupplierPlaceText;
        set => SetProperty(ref _newSupplierPlaceText, value);
    }

    private string _newSupplierPlaceStatus = string.Empty;

    public string NewSupplierPlaceStatus
    {
        get => _newSupplierPlaceStatus;
        private set => SetProperty(ref _newSupplierPlaceStatus, value);
    }

    /// <summary>The owner's ceiling on this company's payable, in rupees as typed. Warns, never refuses.</summary>
    public string NewSupplierLimitText
    {
        get => _newSupplierLimitText;
        set => SetProperty(ref _newSupplierLimitText, value);
    }

    public string NewSupplierNoteText
    {
        get => _newSupplierNoteText;
        set => SetProperty(ref _newSupplierNoteText, value);
    }

    public string NewSupplierNoteMoreText
    {
        get => _newSupplierNoteMoreText;
        set => SetProperty(ref _newSupplierNoteMoreText, value);
    }

    public bool NewSupplierNoteExpanded
    {
        get => _newSupplierNoteExpanded;
        private set
        {
            if (SetProperty(ref _newSupplierNoteExpanded, value)) OnPropertyChanged(nameof(NewSupplierNoteMoreLabel));
        }
    }

    public string NewSupplierNoteMoreLabel => NewSupplierNoteExpanded ? "کم کریں" : "مزید";

    public RelayCommand AddSupplierPlaceCommand { get; }

    public RelayCommand MoreSupplierNoteCommand { get; }

    /// <summary>
    /// Owner's point E: the typed city is added to the same shared list (type 'supplier') and chosen
    /// at once. A name that already exists - as a city or as a customer area - is REUSED, so "Lahore"
    /// never becomes two rows with two ids.
    /// </summary>
    private void AddNewSupplierPlace()
    {
        if (!UpdateAccess()) return;
        var result = _services.Places.Ensure(_user, PlaceKind.Supplier, NewSupplierPlaceText);
        if (!result.Ok || result.Value is null)
        {
            NewSupplierPlaceStatus = result.Error ?? "That place could not be saved.";
            return;
        }

        var place = result.Value;
        ReloadNewSupplierPlaces();
        NewSupplierPlace = NewSupplierPlaces.FirstOrDefault(row => row.Id == place.Id);
        NewSupplierPlaceText = string.Empty;
        NewSupplierPlaceStatus = "Saved: " + place.Name + ". It is chosen below.";
    }

    private void ReloadNewSupplierPlaces()
    {
        var keep = NewSupplierPlace?.Id;
        NewSupplierPlaces.Clear();
        var list = _services.Places.List(PlaceKind.Supplier);
        if (!list.Ok || list.Value is null) return;
        foreach (var place in list.Value) NewSupplierPlaces.Add(place);
        if (keep is > 0) NewSupplierPlace = NewSupplierPlaces.FirstOrDefault(row => row.Id == keep);
    }

    private void ToggleSupplierNoteMore() => NewSupplierNoteExpanded = !NewSupplierNoteExpanded;

    // =============================== owner's point E: correcting a supplier ===============================

    /// <summary>True while the correction card is open; the new-supplier card and the account step aside.</summary>
    public bool IsEditingSupplier
    {
        get => _isEditingSupplier;
        private set
        {
            if (SetProperty(ref _isEditingSupplier, value))
            {
                OnPropertyChanged(nameof(CanOpenAddForm));
                OnPropertyChanged(nameof(CanWorkOnSupplier));
                OnPropertyChanged(nameof(IsEditingOrAdding));
            }
        }
    }

    /// <summary>True while either form is open - the two cards must never be read as one.</summary>
    public bool IsEditingOrAdding => IsEditingSupplier || IsAddingSupplier;

    /// <summary>The extra-fields editor of the correction card (the new card has its own).</summary>
    public CustomFieldsEditorViewModel EditSupplierEditor { get; }

    public bool CanEditSupplier => _user.CanManage && CanWork;

    public string EditSupplierName
    {
        get => _editSupplierName;
        set => SetProperty(ref _editSupplierName, value);
    }

    public string EditSupplierPhone
    {
        get => _editSupplierPhone;
        set => SetProperty(ref _editSupplierPhone, value);
    }

    public string EditSupplierAgency
    {
        get => _editSupplierAgency;
        set => SetProperty(ref _editSupplierAgency, value);
    }

    /// <summary>Point G: the street address, correctable like every other line on this card.</summary>
    public string EditSupplierAddress
    {
        get => _editSupplierAddress;
        set => SetProperty(ref _editSupplierAddress, value);
    }

    public ObservableCollection<Place> EditSupplierPlaces { get; } = new();

    public Place? EditSupplierPlace
    {
        get => _editSupplierPlace;
        set
        {
            if (SetProperty(ref _editSupplierPlace, value)) _editSupplierPlaceTouched = true;
        }
    }

    public string EditSupplierLimitText
    {
        get => _editSupplierLimitText;
        set => SetProperty(ref _editSupplierLimitText, value);
    }

    public string EditSupplierNoteText
    {
        get => _editSupplierNoteText;
        set => SetProperty(ref _editSupplierNoteText, value);
    }

    public string EditSupplierNoteMoreText
    {
        get => _editSupplierNoteMoreText;
        set => SetProperty(ref _editSupplierNoteMoreText, value);
    }

    public bool EditSupplierNoteExpanded
    {
        get => _editSupplierNoteExpanded;
        private set
        {
            if (SetProperty(ref _editSupplierNoteExpanded, value)) OnPropertyChanged(nameof(EditSupplierNoteMoreLabel));
        }
    }

    public string EditSupplierNoteMoreLabel => EditSupplierNoteExpanded ? "کم کریں" : "مزید";

    public RelayCommand EditSupplierCommand { get; }

    public RelayCommand SaveSupplierEditCommand { get; }

    public RelayCommand CancelSupplierEditCommand { get; }

    public RelayCommand MoreSupplierEditNoteCommand { get; }

    private void BeginEditSupplier()
    {
        if (!_user.CanManage)
        {
            SetStatus("Only the owner or a manager can correct a supplier.", true);
            return;
        }
        if (!UpdateAccess()) return;
        if (Selected is null || Selected.Id <= 0)
        {
            SetStatus("Pick the supplier to correct first.", true);
            return;
        }
        if (!_editSupplierSave.Ready)
        {
            SetStatus("Verify the previous supplier change before reopening this form. Do not repeat the save.", true);
            return;
        }

        var loaded = _services.Partners.LoadSupplierEditForm(_user, Selected.Id);
        if (!loaded.Ok || loaded.Value is null)
        {
            SetStatus(loaded.Error ?? "The supplier editor could not be loaded. Refresh before editing.", true);
            return;
        }

        var record = loaded.Value.Record;
        _editSupplierId = record.Id;
        _editSupplierVersion = loaded.Value.Version;
        EditSupplierName = record.Name;
        EditSupplierPhone = record.Phone ?? string.Empty;
        EditSupplierAgency = record.Agency ?? string.Empty;
        EditSupplierAddress = record.Address ?? string.Empty;
        EditSupplierLimitText = Money.Edit(record.CreditLimitPaisa);
        // The note is split back into "one line" and "the rest" the same way it was joined.
        var parts = (record.Notes ?? string.Empty).Split("\n\n", StringSplitOptions.None);
        EditSupplierNoteText = parts.Length > 0 ? parts[0].Trim() : string.Empty;
        EditSupplierNoteMoreText = parts.Length > 1 ? string.Join("\n\n", parts.Skip(1)).Trim() : string.Empty;
        EditSupplierNoteExpanded = EditSupplierNoteMoreText.Length > 0;

        var places = _services.Places.List(PlaceKind.Supplier);
        EditSupplierPlaces.Clear();
        if (places.Ok && places.Value is not null)
            foreach (var place in places.Value) EditSupplierPlaces.Add(place);
        EditSupplierPlace = EditSupplierPlaces.FirstOrDefault(row => row.Id == record.PlaceId);
        _editSupplierPlaceTouched = false;
        _editSupplierStoredPlaceId = record.PlaceId;

        // LoadPrepared returns nothing; success is read from the editor itself, the same way the
        // customer editor does it - a form with no loaded fields is not opened at all.
        EditSupplierEditor.LoadPrepared(record.Id, loaded.Value.Extra);
        if (!EditSupplierEditor.LoadedSuccessfully)
        {
            SetStatus("Extra fields could not be loaded. Reopen the supplier correction.", true);
            return;
        }
        IsEditingSupplier = true;
        SetStatus("Correct the name, phone, agency, city, limit or note, then press Save.", false);
    }

    private void CancelSupplierEdit()
    {
        IsEditingSupplier = false;
        _editSupplierId = 0;
        _editSupplierVersion = null;
        SetStatus("Nothing was changed.", false);
    }

    private void ToggleSupplierEditNoteMore() => EditSupplierNoteExpanded = !EditSupplierNoteExpanded;

    private void SaveSupplierEdit()
    {
        if (!UpdateAccess()) return;
        if (!IsEditingSupplier || _editSupplierId <= 0 || Selected?.Id != _editSupplierId)
        {
            IsEditingSupplier = false;
            SetStatus("Reopen the intended supplier before saving.", true);
            return;
        }

        if (!Money.TryParse(EditSupplierLimitText, out var limitRupees) || limitRupees < 0)
        {
            SetStatus("The credit limit must be a number, for example 50000. Use 0 to block new credit.", true);
            return;
        }

        var note = string.Join("\n\n", new[] { EditSupplierNoteText, EditSupplierNoteExpanded ? EditSupplierNoteMoreText : string.Empty }
            .Where(part => !string.IsNullOrWhiteSpace(part))
            .Select(part => part.Trim()));

        var edit = new SupplierEditInput
        {
            Id = _editSupplierId,
            Name = EditSupplierName,
            Phone = EditSupplierPhone,
            Agency = EditSupplierAgency,
            Notes = note,
            // Point G: the address goes with the same null-leaves / ""-clears rule.
            Address = EditSupplierAddress,
            // null keeps the stored city; only a real choice sends a value (0 = clear it).
            PlaceId = _editSupplierPlaceTouched ? (EditSupplierPlace?.Id ?? 0) : _editSupplierStoredPlaceId,
            CreditLimitPaisa = Money.ToPaisa(limitRupees),
            Expected = _editSupplierVersion
        };

        if (!_editSupplierSave.TryBegin())
        {
            SetStatus("Verify the previous supplier change before reopening this form. Do not repeat the save.", true);
            return;
        }

        try
        {
            var result = _services.Partners.UpdateSupplier(_user, edit, EditSupplierEditor.AnswerValues());
            if (!result.Ok || result.Value is null)
            {
                _editSupplierSave.ObserveFailure(result);
                SetStatus(result.Error ?? "The supplier could not be saved.", true);
                return;
            }

            _editSupplierSave.AcknowledgeCommit();
            IsEditingSupplier = false;
            _editSupplierId = 0;
            _editSupplierVersion = null;
            Load();
            if (Selected?.Id != result.Value.Id)
                Selected = Suppliers.FirstOrDefault(row => row.Id == result.Value.Id);
            _onChanged?.Invoke();

            var warnings = result.Value.Warnings.Count > 0
                ? " " + string.Join(" ", result.Value.Warnings)
                : string.Empty;
            SetStatus("Saved: " + result.Value.Name + "." + warnings, warnings.Length > 0);
            _editSupplierSave.CompleteReset();
        }
        catch (Exception exception)
        {
            _editSupplierSave.ObserveException();
            _services.Log.Error("Supplier edit did not finish its UI flow.", exception);
            SetStatus(_editSupplierSave.WasAcknowledged
                ? "SAVED. The supplier was corrected, but the page did not finish. Verify the list."
                : "Supplier save outcome is unconfirmed. Verify the list before retrying.", true);
        }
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

    public string AddressText
    {
        get => _addressText;
        private set => SetProperty(ref _addressText, value);
    }

    /// <summary>
    /// The supplier's city, on the person card (owner's point E). It reads "Place not set" rather
    /// than an empty space, so an old record looks unknown and not broken.
    /// </summary>
    public string PlaceText
    {
        get => _placeText;
        private set => SetProperty(ref _placeText, value);
    }

    private string _placeText = PlaceWords.NotSet;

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

        PaymentChoice.Load(_services.Sales.KnownOnlineTags());
        ReturnWalletChoice.Load(_services.Sales.KnownOnlineTags());
        _lastSupplierLoadSucceeded = true;
        Selected = Suppliers.FirstOrDefault(row => row.Id == keep) ?? Suppliers.FirstOrDefault();
        OnPropertyChanged(nameof(ShowEmptyListDoor));

        if (Suppliers.Count == 0)
        {
            SetStatus(OnlyOwing ? "No supplier has money to pay." : "No supplier matches that search.", false);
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
        AddressText = data.Summary.AddressLabel;
        PlaceText = string.IsNullOrWhiteSpace(data.Summary.PlaceText) ? PlaceWords.NotSet : data.Summary.PlaceText!;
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

        PayableText = data.Summary.PayableText;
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

            if (PaymentChoice.IsOnline && PaymentChoice.Wallet is null)
            {
                SetStatus("Select the paying wallet before recording this payment.", true);
                return;
            }
            if (!_paymentPosting.TryBegin()) return;
            var result = _services.SupplierLedger.Pay(_user, supplierId, Money.ToPaisa(rupees), PaymentChoice.Method, PayNote, _paymentOperationId, tag: PaymentChoice.Wallet);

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
            PaymentChoice.Wallet = null;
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
                // Part 5: paying ahead of the goods is allowed (spec 9.1.3); the sentence says the
                // difference is an advance so a negative payable is never read as a mistake.
                var aheadSaid = payment.AdvanceNote is null ? string.Empty : " " + payment.AdvanceNote;
                SetStatus("SAVED. " + name + ": " + Money.Format(payment.AmountPaisa) + " paid (" + payment.Code + "). Payable now "
                          + Money.Format(payment.NewBalancePaisa) + "." + aheadSaid + savedWarnings, false);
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

    private void AddTrayRow(ReturnTrayRow row)
    {
        var result = _services.Products.GetLocationChoices(_user, ProductReadPurpose.SupplierReturn, row.ProductId);
        var data = result.Ok ? result.Value! : new ProductLocationEditorData { ProductId = row.ProductId };
        var options = LocationChoiceOptions.Build(data, currentLocationsOnly: false, row.BinId);
        row.LocationChoices.Clear();
        foreach (var option in options) row.LocationChoices.Add(option);
        row.SelectedLocation = row.LocationChoices.FirstOrDefault(option => option.BinId == row.BinId)
            ?? row.LocationChoices.First();
        Tray.Add(row);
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

        AddTrayRow(new ReturnTrayRow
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
        AddTrayRow(new ReturnTrayRow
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
                CashReceived = CashReceived,
                RefundMethod = IsReturnSplit
                    ? PaymentRoutes.Split
                    : IsReturnOnline ? PaymentRoutes.Online : string.Empty,
                RefundTag = IsReturnOnline && !IsReturnSplit ? ReturnWalletChoice.Wallet : null
            };
            if (IsReturnOnline && !IsReturnSplit && string.IsNullOrWhiteSpace(ReturnWalletChoice.Wallet))
            {
                SetStatus("Choose the wallet that received the supplier's online money. Nothing was saved.", true);
                return;
            }
            if (IsReturnSplit)
            {
                if (!TryReturnPart(ReturnCashText, out var cashPaisa)
                    || !TryReturnPart(ReturnOnlineText, out var onlinePaisa)
                    || !TryReturnPart(ReturnCreditText, out var creditPaisa)
                    || !TryReturnPart(ReturnGoodsText, out var goodsPaisa))
                {
                    SetStatus("Each split amount must be a non-negative rupee amount. Leave unused parts at 0.", true);
                    return;
                }
                input.PaymentPlanIsExplicit = true;
                input.RefundMethod = PaymentRoutes.Split;
                input.CashReceived = false;
                AddReturnPart(input, PaymentRoutes.Cash, cashPaisa);
                AddReturnPart(input, PaymentRoutes.Online, onlinePaisa, ReturnWalletChoice.Wallet);
                AddReturnPart(input, PaymentRoutes.Credit, creditPaisa);
                AddReturnPart(input, ReturnPaymentRoutes.Goods, goodsPaisa);
            }

            foreach (var row in Tray)
            {
                input.Lines.Add(new SupplierReturnLineInput
                {
                    ProductId = row.ProductId,
                    BatchId = row.BatchId,
                    BinId = row.BinId,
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
                UseReturnOnline = false;
                UseReturnSplit = false;
                ReturnWalletChoice.Wallet = null;
                ReturnCashText = string.Empty;
                ReturnOnlineText = string.Empty;
                ReturnCreditText = string.Empty;
                ReturnGoodsText = string.Empty;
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

    private static bool TryReturnPart(string? text, out long paisa)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            paisa = 0;
            return true;
        }
        try
        {
            if (Money.TryParse(text, out var rupees) && rupees >= 0)
            {
                paisa = Money.ToPaisa(rupees);
                return paisa >= 0;
            }
        }
        catch (OverflowException)
        {
            // An amount outside the supported paisa range is a form error, not a crash.
        }
        paisa = 0;
        return false;
    }

    private static void AddReturnPart(SupplierReturnInput input, string route, long paisa, string? wallet = null)
    {
        if (paisa <= 0) return;
        input.PaymentParts.Add(new PaymentPart { Route = route, AmountPaisa = paisa, WalletId = wallet });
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
        NewSupplierAddress = string.Empty;
        // Point E: a clean card each time - no previous company's city, limit or note.
        ReloadNewSupplierPlaces();
        NewSupplierPlace = null;
        NewSupplierPlaceText = string.Empty;
        NewSupplierPlaceStatus = string.Empty;
        NewSupplierLimitText = string.Empty;
        NewSupplierNoteText = string.Empty;
        NewSupplierNoteMoreText = string.Empty;
        NewSupplierNoteExpanded = false;
        // Point E: a correction card and a creation card never sit on the page together.
        IsEditingSupplier = false;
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
            // The limit is money: only the owner/manager may set it (the same rule as the customer
            // form). A bad number is a refusal - an unreadable limit is not permission for new credit.
            long? limit = null;
            if (!string.IsNullOrWhiteSpace(NewSupplierLimitText))
            {
                if (!Money.TryParse(NewSupplierLimitText, out var rupees) || rupees < 0)
                {
                    _newSupplierSave.ObserveFailure(new ServiceResult { Error = "limit" });
                    SetStatus("The credit limit must be a number, for example 50000. Use 0 to block new credit.", true);
                    return;
                }
                limit = Money.ToPaisa(rupees);
            }

            // One note: the short line, then the long box when it was opened.
            var note = string.Join("\n\n", new[] { NewSupplierNoteText, NewSupplierNoteExpanded ? NewSupplierNoteMoreText : string.Empty }
                .Where(part => !string.IsNullOrWhiteSpace(part))
                .Select(part => part.Trim()));

            var result = _services.Partners.CreateSupplier(_user, NewSupplierName, NewSupplierPhone, NewSupplierAgency,
                NewSupplierEditor.AnswerValues(), NewSupplierEditor.StagedPhotoForSave(),
                placeId: NewSupplierPlace?.Id, creditLimitPaisa: limit,
                notes: string.IsNullOrWhiteSpace(note) ? null : note,
                address: NewSupplierAddress);
            if (!result.Ok)
            {
                _newSupplierSave.ObserveFailure(result);
                SetStatus(result.Error ?? "The supplier save outcome is unconfirmed. Verify before retrying.", true);
                return;
            }

            _newSupplierSave.AcknowledgeCommit();
            var newId = result.Value;
            IsAddingSupplier = false;
            NewSupplierName = NewSupplierPhone = NewSupplierAgency = NewSupplierAddress = string.Empty;
            NewSupplierPlace = null;
            NewSupplierPlaceText = string.Empty;
            NewSupplierPlaceStatus = string.Empty;
            NewSupplierLimitText = string.Empty;
            NewSupplierNoteText = string.Empty;
            NewSupplierNoteMoreText = string.Empty;
            NewSupplierNoteExpanded = false;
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
            AddTrayRow(row); // rebind computed labels; quantities/IDs remain intact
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
        AddressText = string.Empty;
        PlaceText = PlaceWords.NotSet;
        PayableText = PayableLabel = PurchasesText = PaidText = CreditedText = "hidden";
        BooksLabel = "Select a supplier with current Supplier access.";
        BooksMatch = false;
    }

    private void ClearSensitiveData()
    {
        PaymentChoice.Clear();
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
    public sealed class ReturnTrayRow : ObservableObject
    {
        public int ProductId { get; set; }

        public int BatchId { get; set; }

        public ObservableCollection<LocationChoiceOption> LocationChoices { get; } = new();

        private LocationChoiceOption? _selectedLocation;

        public LocationChoiceOption? SelectedLocation
        {
            get => _selectedLocation;
            set
            {
                if (SetProperty(ref _selectedLocation, value))
                {
                    BinId = value?.BinId;
                    OnPropertyChanged(nameof(LocationLabel));
                }
            }
        }

        public int? BinId { get; private set; }

        public string LocationLabel => SelectedLocation?.Label ?? "Automatic at posting";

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
