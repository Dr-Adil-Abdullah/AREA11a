using System.Collections.ObjectModel;
using System.Globalization;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

// empty-page: none - the page is a form for the delivery being entered, with suppliers beside it;
// its only list is the draft lines of a purchase that has not been saved yet.
/// <summary>
/// Stock-in screen. Lines are built on the right and saved in one transaction by PurchaseService,
/// which also creates the batches and the supplier payable.
/// </summary>
public sealed class PurchasesViewModel : ObservableObject
{
    private readonly PostingAttemptGuard _newSupplierSave = new();
    private readonly AppServices _services;
    private readonly User _user;
    private readonly List<Product> _catalog = new();
    private readonly Dictionary<int, PurchaseRateDraft> _rateDrafts = new();
    private bool _loadingRates;
    private bool _suspendProductSelection;
    private bool _entryAllowed;
    private bool _saveInProgress;
    private bool _draftSaveNeedsVerification;
    private bool _draftReconstructionFailed;
    private bool _committedEntryNeedsReset;
    private bool _lastLookupsSucceeded;
    private string _entryAccessMessage = string.Empty;

    private Supplier? _selectedSupplier;
    private string _newSupplierName = string.Empty;
    private string _newSupplierPhone = string.Empty;
    private string _newSupplierAgency = string.Empty;
    private string _newSupplierAddress = string.Empty;
    private string _newSupplierLimitText = string.Empty;
    private string _newSupplierNoteText = string.Empty;
    private bool _isNewSupplierPopupOpen;
    private bool _isBillDetailsPopupOpen;
    private string _purchaseNotes = string.Empty;
    private string _billInvoiceNoBeforeEdit = string.Empty;
    private DateTime? _billInvoiceDateBeforeEdit;
    private string _billDiscountBeforeEdit = string.Empty;
    private string _purchaseNotesBeforeEdit = string.Empty;
    private Dictionary<int, string?>? _billCustomAnswersBeforeEdit;
    private string _newSupplierPlaceText = string.Empty;
    private string _newSupplierPlaceStatus = string.Empty;
    private Place? _newSupplierPlace;
    private string _productSearch = string.Empty;
    private Product? _selectedProduct;
    private string _unit = "unit";
    private string _quantity = "1";
    private string _batchNo = string.Empty;
    private string _expiry = string.Empty;
    private ExpiryMonth? _selectedExpiryMonth;
    private int? _selectedExpiryYear;
    private string _costText = string.Empty;
    private string _retailText = string.Empty;
    private bool _isSample;
    private string _supplierInvoiceNo = string.Empty;
    private DateTime? _supplierInvoiceDate = DateTime.Today;
    private string _discountText = string.Empty;
    private string _paidText = string.Empty;
    private string _paidMethod = "cash";
    private string? _walletTag;
    private string _splitCashText = string.Empty;
    private string _splitOnlineText = string.Empty;
    private string _splitCreditText = string.Empty;
    private string? _splitOnlineWalletTag;
    private string _splitOnlineTxnRef = string.Empty;
    private string _statusMessage = "Enter a delivery and add lines.";
    private bool _isStatusError;
    private int _openDraftId;
    private EditVersion? _openDraftVersion;
    private int _lastPurchaseId;
    private string _lastPurchaseCode = string.Empty;

    public PurchasesViewModel(AppServices services, User user)
    {
        _services = services;
        _user = user;
        NewSupplierEditor = new CustomFieldsEditorViewModel(services, user, CustomFieldEntity.Supplier, saveWithParent: true);
        NewSupplierEditor.LoadNew();
        DocEditor = new CustomFieldsEditorViewModel(services, user, CustomFieldEntity.Purchase, saveWithParent: true);
        DocEditor.LoadNew();
        DraftLocation = new PurchaseLineDraftViewModel(services, user);

        AddLineCommand = new RelayCommand(AddLine);
        NewProductCommand = new RelayCommand(OpenNewProduct);
        ClearLineLocationCommand = new RelayCommand(() => DraftLocation.ClearLocation());
        RemoveLineCommand = new RelayCommand(RemoveLast);
        ReviewCommand = new RelayCommand(Review);
        SelectCreditCommand = new RelayCommand(() => PaidMethod = "credit");
        SelectSplitCommand = new RelayCommand(() => PaidMethod = "split");
        SaveCommand = new RelayCommand(Save);
        SaveDraftCommand = new RelayCommand(SavePurchaseDraft);
        DraftsCommand = new RelayCommand(OpenDrafts);
        PrintWindowsCommand = new RelayCommand(PrintWindows);
        WhatsAppCommand = new RelayCommand(SendLastOnWhatsApp);
        AddSupplierCommand = new RelayCommand(AddSupplier);
        AddSupplierPlaceCommand = new RelayCommand(AddNewSupplierPlace);
        OpenNewSupplierPopupCommand = new RelayCommand(OpenNewSupplierPopup);
        CancelNewSupplierPopupCommand = new RelayCommand(CancelNewSupplierPopup);
        OpenBillDetailsPopupCommand = new RelayCommand(OpenBillDetailsPopup);
        SaveBillDetailsPopupCommand = new RelayCommand(SaveBillDetailsPopup);
        CancelBillDetailsPopupCommand = new RelayCommand(CancelBillDetailsPopup);
        RefreshCommand = new RelayCommand(LoadLookups);

        foreach (var month in Area11.Core.Utils.Expiry.MonthOptions()) ExpiryMonths.Add(month);
        foreach (var year in Area11.Core.Utils.Expiry.YearOptions(TimeSource.Now.Year, 13)) ExpiryYears.Add(year);

        LoadLookups();
    }

    public CustomFieldsEditorViewModel NewSupplierEditor { get; }

    /// <summary>The owner's own purchase questions (Portion 18). Saved with the purchase, cleared after it.</summary>
    public CustomFieldsEditorViewModel DocEditor { get; }

    public ObservableCollection<Supplier> Suppliers { get; } = new();

    public ObservableCollection<Product> FilteredProducts { get; } = new();

    public ObservableCollection<PurchaseLineRow> Lines { get; } = new();

    /// <summary>Cabinet → Bin draft for the line currently being entered; never a saved location row.</summary>
    public PurchaseLineDraftViewModel DraftLocation { get; }

    public RelayCommand NewProductCommand { get; }

    public RelayCommand ClearLineLocationCommand { get; }

    // New entry is pieces/goli. Old draft lines retain their stored box/strip token when opened.
    public ObservableCollection<string> Units { get; } = new() { "unit" };

    public RelayCommand PrintWindowsCommand { get; }

    public RelayCommand AddLineCommand { get; }

    public RelayCommand RemoveLineCommand { get; }

    /// <summary>Read-only purchase checks for the OK button; it never saves or posts.</summary>
    public RelayCommand ReviewCommand { get; }

    /// <summary>Visible shortcuts for full supplier credit and explicit partial-credit parts.</summary>
    public RelayCommand SelectCreditCommand { get; }

    public RelayCommand SelectSplitCommand { get; }

    public RelayCommand SaveCommand { get; }

    public RelayCommand SaveDraftCommand { get; }

    public RelayCommand DraftsCommand { get; }

    /// <summary>Portion 12: the just-saved invoice as WhatsApp text plus a PDF the owner attaches by hand.</summary>
    public RelayCommand WhatsAppCommand { get; }

    /// <summary>True while the page shows an open draft; saving it posts the draft.</summary>
    public bool HasOpenDraft => _openDraftId > 0;

    /// <summary>Portion 12: the just-saved purchase can go to WhatsApp until the next save.</summary>
    public bool CanSendLastOnWhatsApp => _lastPurchaseId > 0;

    public RelayCommand AddSupplierCommand { get; }

    public RelayCommand AddSupplierPlaceCommand { get; }

    public RelayCommand OpenNewSupplierPopupCommand { get; }
    public RelayCommand CancelNewSupplierPopupCommand { get; }
    public RelayCommand OpenBillDetailsPopupCommand { get; }
    public RelayCommand SaveBillDetailsPopupCommand { get; }
    public RelayCommand CancelBillDetailsPopupCommand { get; }

    // ------------- owner's point F: the supplier's city on the purchase page too -------------

    /// <summary>
    /// The cities offered here. This page creates suppliers as well (the counter cannot always wait
    /// for the Suppliers page), so a supplier born here must be able to carry a city - otherwise the
    /// owner's "the city comes from a list" would be true on one page and false on the other.
    /// </summary>
    public ObservableCollection<Place> SupplierPlaces { get; } = new();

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

    /// <summary>What the Add button said - the owner's «پرانا نام منتخب» answer, never silent.</summary>
    public string NewSupplierPlaceStatus
    {
        get => _newSupplierPlaceStatus;
        private set => SetProperty(ref _newSupplierPlaceStatus, value);
    }

    /// <summary>
    /// Adds the typed city to the shared list and chooses it. A name that already exists - as a
    /// supplier city or as a customer area - is REUSED; the message says which, because the owner's
    /// whole point was "pick the old name instead of typing a second spelling".
    /// </summary>
    private void AddNewSupplierPlace()
    {
        var typed = NewSupplierPlaceText;
        var existing = SupplierPlaces.FirstOrDefault(row =>
            string.Equals(PlaceService.CleanName(row.Name), PlaceService.CleanName(typed), StringComparison.OrdinalIgnoreCase));

        var result = _services.Places.Ensure(_user, PlaceKind.Supplier, typed);
        if (!result.Ok || result.Value is null)
        {
            NewSupplierPlaceStatus = result.Error ?? "That city could not be saved.";
            return;
        }

        ReloadSupplierPlaces();
        NewSupplierPlace = SupplierPlaces.FirstOrDefault(row => row.Id == result.Value.Id);
        NewSupplierPlaceText = string.Empty;
        NewSupplierPlaceStatus = existing is not null
            ? "پرانا نام منتخب: " + result.Value.Name + " - chosen for this supplier."
            : "Saved: " + result.Value.Name + " - chosen for this supplier.";
    }

    private void ReloadSupplierPlaces()
    {
        var keep = NewSupplierPlace?.Id;
        SupplierPlaces.Clear();
        var list = _services.Places.List(PlaceKind.Supplier);
        if (list.Ok && list.Value is not null)
            foreach (var place in list.Value) SupplierPlaces.Add(place);
        if (keep is > 0) NewSupplierPlace = SupplierPlaces.FirstOrDefault(row => row.Id == keep);
    }

    public RelayCommand RefreshCommand { get; }

    public Supplier? SelectedSupplier
    {
        get => _selectedSupplier;
        set
        {
            if (SetProperty(ref _selectedSupplier, value))
                OnPropertyChanged(nameof(PaymentPreviewText));
        }
    }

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

    public string NewSupplierAddress
    {
        get => _newSupplierAddress;
        set => SetProperty(ref _newSupplierAddress, value);
    }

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

    public bool IsNewSupplierPopupOpen
    {
        get => _isNewSupplierPopupOpen;
        private set => SetProperty(ref _isNewSupplierPopupOpen, value);
    }

    public bool IsBillDetailsPopupOpen
    {
        get => _isBillDetailsPopupOpen;
        private set => SetProperty(ref _isBillDetailsPopupOpen, value);
    }

    public string PurchaseNotes
    {
        get => _purchaseNotes;
        set => SetProperty(ref _purchaseNotes, value);
    }

    public string ProductSearch
    {
        get => _productSearch;
        set
        {
            if (SetProperty(ref _productSearch, value))
            {
                FilterProducts();
            }
        }
    }

    public Product? SelectedProduct
    {
        get => _selectedProduct;
        set
        {
            // The inline product door temporarily selects the committed id without running the
            // normal autofill path; the caller then restores the exact line-entry values.
            if (_suspendProductSelection)
            {
                SetProperty(ref _selectedProduct, value);
                return;
            }

            // A refresh can replace Product objects with the same id. It is not a new selection and
            // must not turn an autofill back into a manual edit (or erase one already typed).
            if (value is not null && _selectedProduct?.Id == value.Id)
            {
                SetProperty(ref _selectedProduct, value);
                return;
            }

            SaveRateDraft();
            if (!SetProperty(ref _selectedProduct, value)) return;
            if (value is null)
            {
                SetRateFields(string.Empty, string.Empty);
                DraftLocation.ClearLocation();
                return;
            }
            if (!RefreshEntryAccess())
            {
                DraftLocation.ClearLocation();
                return;
            }

            Unit = "unit";
            if (_rateDrafts.TryGetValue(value.Id, out var savedDraft))
            {
                ApplyRateDraft(savedDraft);
                DraftLocation.Load(value.Id, null);
                return;
            }

            // Never leave the previous medicine's rate visible if this selection cannot be read.
            SetRateFields(string.Empty, string.Empty);

            var fresh = _services.Products.Get(_user, value.Id, purpose: ProductReadPurpose.Purchase);
            if (!fresh.Ok || fresh.Value is null)
            {
                RefreshEntryAccess();
                SetStatus(fresh.Error ?? "The current product could not be prepared.", true);
                return;
            }

            var latest = _services.Purchases.GetLatestRates(_user, value.Id);
            if (!latest.Ok)
            {
                // The product master is still an explicit default for a new purchase. Do not hide
                // the failed history read or mistake the master for a genuine purchase rate.
                SetStatus("Latest purchase rates could not be read; the Product master default is shown. " +
                          (latest.Error ?? "Refresh before relying on an autofill."), true);
            }

            var rate = latest.Ok ? latest.Value : null;
            SetRateFields(Money.Edit(rate?.CostPaisa ?? fresh.Value.CostPaisa),
                Money.Edit(rate?.RetailPaisa ?? fresh.Value.RetailPaisa));
            DraftLocation.Load(value.Id, null);
        }
    }

    public string Unit
    {
        get => _unit;
        set => SetProperty(ref _unit, value);
    }

    public string Quantity
    {
        get => _quantity;
        set => SetProperty(ref _quantity, value);
    }

    public string BatchNo
    {
        get => _batchNo;
        set => SetProperty(ref _batchNo, value);
    }

    public string Expiry
    {
        get => _expiry;
        set
        {
            if (SetProperty(ref _expiry, value))
            {
                OnPropertyChanged(nameof(ExpiryHint));
                OnPropertyChanged(nameof(IsExpiryHintError));
                OnPropertyChanged(nameof(PickedExpiryDate));
            }
        }
    }

    /// <summary>
    /// The month and year drop-downs (Portion 6): medicine strips print a month, not a day.
    /// Choosing both writes "yyyy-MM" into the box; typing stays free, but a new purchase line
    /// must contain a valid expiry and cannot be added while the box is blank.
    /// </summary>
    public ObservableCollection<ExpiryMonth> ExpiryMonths { get; } = new();

    public ObservableCollection<int> ExpiryYears { get; } = new();

    public ExpiryMonth? SelectedExpiryMonth
    {
        get => _selectedExpiryMonth;
        set
        {
            if (SetProperty(ref _selectedExpiryMonth, value))
            {
                ApplyMonthYear();
            }
        }
    }

    public int? SelectedExpiryYear
    {
        get => _selectedExpiryYear;
        set
        {
            if (SetProperty(ref _selectedExpiryYear, value))
            {
                ApplyMonthYear();
            }
        }
    }

    /// <summary>
    /// The calendar aid for an exact printed day. Month forms and legacy text read back as null,
    /// so the calendar never fights what was typed - picking a day writes "yyyy-MM-dd".
    /// </summary>
    public DateTime? PickedExpiryDate
    {
        get
        {
            var formats = new[] { "yyyy-MM-dd", "yyyy/MM/dd", "dd-MM-yyyy", "dd/MM/yyyy" };
            return DateTime.TryParseExact(Expiry.Trim(), formats, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date) ? date : null;
        }
        set
        {
            if (value is null) return;
            SelectedExpiryMonth = null;
            SelectedExpiryYear = null;
            Expiry = value.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Live line under the box: what the text means and exactly what would be stored.</summary>
    public string ExpiryHint
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Expiry))
                return "Expiry is required. Use 2027-06, 06/27 or 2027-06-30.";
            return Area11.Core.Utils.Expiry.TryDescribe(Expiry, out var description)
                ? description
                : "Use 2027-06, 06/27 or 2027-06-30.";
        }
    }

    public bool IsExpiryHintError => string.IsNullOrWhiteSpace(Expiry)
        || !Area11.Core.Utils.Expiry.TryDescribe(Expiry, out _);

    private void PrintWindows()
    {
        if (_saveInProgress) { SetStatus("Wait for the current save to finish. Do not post again.", true); return; }
        var purchaseId = _lastPurchaseId;
        if (purchaseId <= 0) { SetStatus("Save a purchase first. This prints only the last saved invoice.", true); return; }
        var built = _services.Purchases.BuildInvoiceDocument(purchaseId, _user);
        if (!built.Ok || built.Value is null)
        {
            SetStatus(built.Error ?? "The purchase invoice could not be rebuilt.", true);
            return;
        }
        PrintPreviewDoor.Show(_services, built.Value, () => _services.Purchases.BuildInvoiceDocument(purchaseId, _user));
        SetStatus("Print preview closed.", false);
    }

    private void ApplyMonthYear()
    {
        if (SelectedExpiryMonth is null || SelectedExpiryYear is null) return;
        Expiry = SelectedExpiryYear.Value.ToString(CultureInfo.InvariantCulture) + "-"
            + SelectedExpiryMonth.Number.ToString("00", CultureInfo.InvariantCulture);
    }

    private void ClearExpiryPicks()
    {
        // Either pick on its own never writes the box (ApplyMonthYear needs both), so clearing
        // through the properties is safe and keeps the drop-downs in sync.
        SelectedExpiryMonth = null;
        SelectedExpiryYear = null;
    }

    public string CostText
    {
        get => CanPrepare ? _costText : string.Empty;
        set
        {
            if (!CanPrepare) return;
            if (SetProperty(ref _costText, value) && !_loadingRates) MarkRateEdited();
        }
    }

    public string RetailText
    {
        get => _retailText;
        set
        {
            if (SetProperty(ref _retailText, value) && !_loadingRates) MarkRateEdited();
        }
    }

    private sealed class PurchaseRateDraft
    {
        public string Cost { get; set; } = string.Empty;
        public string Retail { get; set; } = string.Empty;
    }

    private void MarkRateEdited()
    {
        if (_selectedProduct is null) return;
        if (!_rateDrafts.TryGetValue(_selectedProduct.Id, out var draft))
        {
            draft = new PurchaseRateDraft();
            _rateDrafts.Add(_selectedProduct.Id, draft);
        }
        draft.Cost = _costText;
        draft.Retail = _retailText;
    }

    private void SaveRateDraft()
    {
        if (_selectedProduct is null || !_rateDrafts.TryGetValue(_selectedProduct.Id, out var draft)) return;
        draft.Cost = _costText;
        draft.Retail = _retailText;
    }

    private void ApplyRateDraft(PurchaseRateDraft draft) => SetRateFields(draft.Cost, draft.Retail);

    private void SetRateFields(string cost, string retail)
    {
        _loadingRates = true;
        try
        {
            CostText = cost;
            RetailText = retail;
        }
        finally { _loadingRates = false; }
    }

    public bool IsSample
    {
        get => _isSample;
        set => SetProperty(ref _isSample, value);
    }

    public string SupplierInvoiceNo
    {
        get => _supplierInvoiceNo;
        set => SetProperty(ref _supplierInvoiceNo, value);
    }

    public DateTime? SupplierInvoiceDate
    {
        get => _supplierInvoiceDate;
        set => SetProperty(ref _supplierInvoiceDate, value);
    }

    public string DiscountText
    {
        get => CanPrepare ? _discountText : string.Empty;
        set
        {
            if (CanPrepare && SetProperty(ref _discountText, value))
            {
                OnPropertyChanged(nameof(TotalText));
                OnPropertyChanged(nameof(NetTotalText));
                OnPropertyChanged(nameof(PaymentPreviewText));
            }
        }
    }

    public string PaidText
    {
        get => CanPrepare ? _paidText : string.Empty;
        set
        {
            if (CanPrepare && SetProperty(ref _paidText, value))
                OnPropertyChanged(nameof(PaymentPreviewText));
        }
    }

    /// <summary>Every money route is visible. Split is a plan of explicit parts, not a cash fallback.</summary>
    public IReadOnlyList<string> Methods { get; } = new[] { "cash", "online", "credit", "split" };

    public string PaidMethod
    {
        get => _paidMethod;
        set
        {
            if (!SetProperty(ref _paidMethod, value ?? string.Empty)) return;
            WalletTag = null;
            OnPropertyChanged(nameof(IsOnlinePayment));
            OnPropertyChanged(nameof(IsSplitPayment));
            OnPropertyChanged(nameof(IsCreditPayment));
            OnPropertyChanged(nameof(CanEditPaidAmount));
            OnPropertyChanged(nameof(PaymentPreviewText));
            OnPropertyChanged(nameof(SplitPaymentSummary));
        }
    }

    public bool IsOnlinePayment => PaidMethod == "online" && CanPrepare;
    public bool IsSplitPayment => PaidMethod == "split" && CanPrepare;
    public bool IsCreditPayment => PaidMethod == "credit" && CanPrepare;
    public bool CanEditPaidAmount => CanPrepare && !IsSplitPayment && !IsCreditPayment;

    public ObservableCollection<string> WalletTags { get; } = new()
        { string.Empty, OnlineLedgerService.Easypaisa, OnlineLedgerService.JazzCash, OnlineLedgerService.Bank };
    public string? WalletTag
    {
        get => _walletTag;
        set => SetProperty(ref _walletTag, value);
    }

    public string SplitCashText
    {
        get => _splitCashText;
        set { if (SetProperty(ref _splitCashText, value ?? string.Empty)) NotifySplitPaymentChanged(); }
    }

    public string SplitOnlineText
    {
        get => _splitOnlineText;
        set { if (SetProperty(ref _splitOnlineText, value ?? string.Empty)) NotifySplitPaymentChanged(); }
    }

    public string SplitCreditText
    {
        get => _splitCreditText;
        set { if (SetProperty(ref _splitCreditText, value ?? string.Empty)) NotifySplitPaymentChanged(); }
    }

    public string? SplitOnlineWalletTag
    {
        get => _splitOnlineWalletTag;
        set { if (SetProperty(ref _splitOnlineWalletTag, value)) NotifySplitPaymentChanged(); }
    }

    public string SplitOnlineTxnRef
    {
        get => _splitOnlineTxnRef;
        set { if (SetProperty(ref _splitOnlineTxnRef, value ?? string.Empty)) NotifySplitPaymentChanged(); }
    }

    public string SplitPaidText => TrySplitAmounts(out var cash, out var online, out _)
        ? Money.Format(cash + online) : "Check split amounts";

    public string SplitPaymentSummary
    {
        get
        {
            if (!IsSplitPayment) return string.Empty;
            if (!TryBuildPayment(out _, out var parts, out _)) return "Check split amounts";
            var cash = parts.Where(part => part.Route == PaymentRoutes.Cash).Sum(part => part.AmountPaisa);
            var online = parts.Where(part => part.Route == PaymentRoutes.Online).Sum(part => part.AmountPaisa);
            var credit = parts.Where(part => part.Route == PaymentRoutes.Credit).Sum(part => part.AmountPaisa);
            var automatic = string.IsNullOrWhiteSpace(SplitCreditText) && credit > 0;
            return "Cash " + Money.Format(cash) + " · Online " + Money.Format(online)
                + " · Credit " + Money.Format(credit) + (automatic ? " (automatic)" : string.Empty);
        }
    }

    private void NotifySplitPaymentChanged()
    {
        OnPropertyChanged(nameof(SplitPaidText));
        OnPropertyChanged(nameof(SplitPaymentSummary));
        OnPropertyChanged(nameof(PaymentPreviewText));
    }

    private static bool TryAmount(string? text, out long paisa)
    {
        paisa = 0;
        if (string.IsNullOrWhiteSpace(text)) return true;
        if (!Money.TryParse(text, out var rupees) || rupees < 0 || rupees > long.MaxValue / 100m)
            return false;
        paisa = Money.ToPaisa(rupees);
        return true;
    }

    private bool TrySplitAmounts(out long cash, out long online, out long credit)
    {
        cash = online = credit = 0;
        return TryAmount(SplitCashText, out cash)
               && TryAmount(SplitOnlineText, out online)
               && TryAmount(SplitCreditText, out credit);
    }

    private bool TryBillTotal(out long total)
    {
        total = 0;
        if (!Money.TryParse(DiscountText, out var discount) || discount < 0) return false;
        try
        {
            var subtotal = Lines.Where(line => !line.IsSample).Sum(line => line.LineTotalPaisa);
            var discountPaisa = Money.ToPaisa(discount);
            if (discountPaisa > subtotal) return false;
            total = subtotal - discountPaisa;
            return true;
        }
        catch (OverflowException)
        {
            return false;
        }
    }

    private static string DirectPartialPaymentError(string method, long shortPaisa) =>
        method + " payment is short by " + Money.Format(shortPaisa)
        + ". For part credit use Split. For full credit use Credit. Nothing was saved.";

    private static string SplitMismatchError(long totalPaisa, long partsTotalPaisa) =>
        partsTotalPaisa < totalPaisa
            ? "Split parts are short by " + Money.Format(totalPaisa - partsTotalPaisa)
              + ". Add Credit for the remainder; Cash and Online are not filled automatically."
            : "Split parts are over by " + Money.Format(partsTotalPaisa - totalPaisa)
              + ". Reduce the entered parts before saving.";

    /// <summary>Builds the exact input shared by Save and Save-as-draft using the same Split rules as Core.</summary>
    private bool TryBuildPayment(out long paid, out List<PaymentPart> parts, out string? error)
    {
        paid = 0;
        parts = new List<PaymentPart>();
        error = null;
        if (IsSplitPayment)
        {
            if (!TryBillTotal(out var splitTotal))
            {
                error = "Check the delivery lines and supplier discount before entering a split payment.";
                return false;
            }
            if (!TrySplitAmounts(out var cash, out var online, out var credit))
            {
                error = "Split cash, online and credit amounts must be valid non-negative numbers.";
                return false;
            }

            // A blank part is not an entered zero. In particular, blank Credit lets Core fill only
            // the missing remainder; an explicitly entered zero is rejected by the shared validator.
            var supplied = new List<PaymentPart>();
            if (!string.IsNullOrWhiteSpace(SplitCashText))
                supplied.Add(new PaymentPart { Route = PaymentRoutes.Cash, AmountPaisa = cash });
            if (!string.IsNullOrWhiteSpace(SplitOnlineText))
                supplied.Add(new PaymentPart
                {
                    Route = PaymentRoutes.Online,
                    AmountPaisa = online,
                    WalletId = SplitOnlineWalletTag?.Trim(),
                    TransactionRef = string.IsNullOrWhiteSpace(SplitOnlineTxnRef) ? null : SplitOnlineTxnRef.Trim()
                });
            if (!string.IsNullOrWhiteSpace(SplitCreditText))
                supplied.Add(new PaymentPart { Route = PaymentRoutes.Credit, AmountPaisa = credit });

            var validation = PaymentPlanValidator.Validate(new PaymentPlan
            {
                Route = PaymentRoutes.Split,
                TotalPaisa = splitTotal,
                Parts = supplied
            }, options: new PaymentPlanOptions { AutoFillCredit = true, SingleWallet = true });
            if (!validation.IsValid || !validation.CanPost)
            {
                var errors = new List<string>(validation.Errors);
                if (validation.RemainingPaisa < 0)
                    errors.Insert(0, SplitMismatchError(splitTotal, validation.PartsTotalPaisa));
                else if (validation.RemainingPaisa > 0 && supplied.Any(part => part.Route == PaymentRoutes.Credit))
                    errors.Insert(0, SplitMismatchError(splitTotal, validation.PartsTotalPaisa));
                error = string.Join(" ", errors);
                return false;
            }

            try
            {
                paid = validation.Parts
                    .Where(part => part.Route == PaymentRoutes.Cash || part.Route == PaymentRoutes.Online)
                    .Aggregate(0L, (sum, part) => checked(sum + part.AmountPaisa));
            }
            catch (OverflowException)
            {
                error = "The split payment total is too large.";
                return false;
            }
            parts = validation.Parts.Select(part => new PaymentPart
            {
                Route = part.Route,
                AmountPaisa = part.AmountPaisa,
                WalletId = part.WalletId,
                TransactionRef = part.TransactionRef
            }).ToList();
            return true;
        }

        if (IsCreditPayment)
        {
            // Credit is a payable projection, never a cash/online movement. Ignore any stale
            // direct-paid value left in the disabled field when the route was changed.
            paid = 0;
            return true;
        }

        if (!Money.TryParse(PaidText, out var directPaid) || directPaid < 0
            || directPaid > long.MaxValue / 100m)
        {
            error = "Paid amount must be a non-negative number within the supported range.";
            return false;
        }
        if (IsOnlinePayment && directPaid > 0 && string.IsNullOrWhiteSpace(WalletTag))
        {
            error = "Select an explicit wallet for the online payment; no default wallet is used.";
            return false;
        }
        paid = Money.ToPaisa(directPaid);
        if ((string.Equals(PaidMethod, "cash", StringComparison.OrdinalIgnoreCase) || IsOnlinePayment)
            && TryBillTotal(out var directTotal) && paid < directTotal)
        {
            error = DirectPartialPaymentError(PaidMethod, directTotal - paid);
            return false;
        }
        return true;
    }

    private PurchaseInput BuildPurchaseInput(int supplierId, long paid, List<PaymentPart> parts, long discountPaisa) => new()
    {
        SupplierId = supplierId,
        SupplierInvoiceNo = SupplierInvoiceNo,
        SupplierInvoiceDate = SupplierInvoiceDate,
        DiscountPaisa = discountPaisa,
        Notes = PurchaseNotes,
        PaidPaisa = paid,
        PaidMethod = PaidMethod,
        WalletTag = IsOnlinePayment ? WalletTag : null,
        PaymentParts = parts,
        CustomAnswers = DocEditor.AnswerValues().ToDictionary(pair => pair.Key, pair => pair.Value),
        Lines = Lines.Select(line => new PurchaseLineInput
        {
            ProductId = line.ProductId,
            Unit = line.Unit,
            Quantity = line.Quantity,
            BinId = line.BinId,
            BatchNo = line.BatchNo,
            Expiry = line.Expiry,
            CostPaisa = line.CostPaisa,
            RetailPaisa = line.RetailPaisa,
            IsSample = line.IsSample
        }).ToList()
    };

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public bool IsStatusError
    {
        get => _isStatusError;
        private set => SetProperty(ref _isStatusError, value);
    }

    public bool CanPrepare => _entryAllowed;

    public string EntryAccessMessage => _entryAccessMessage;

    public string TotalText => CanPrepare
        ? Money.Format(Lines.Where(line => !line.IsSample).Sum(line => line.LineTotalPaisa)) : "hidden";

    /// <summary>The gross total less the entered discount; invalid input is named, never silently clamped.</summary>
    public string NetTotalText
    {
        get
        {
            if (!CanPrepare) return "hidden";
            try
            {
                var subtotal = Lines.Where(line => !line.IsSample).Sum(line => line.LineTotalPaisa);
                if (!Money.TryParse(DiscountText, out var discount)
                    || discount < 0 || discount > subtotal / 100m)
                    return "Check discount";
                return Money.Format(subtotal - Money.ToPaisa(discount));
            }
            catch (OverflowException)
            {
                return "Check discount";
            }
        }
    }

    /// <summary>
    /// A read-only preview of the two different things an overpayment can do: pay above this bill,
    /// or leave money with the supplier after an older payable is settled. It is masked with the
    /// rest of the unsaved cost-bearing entry and never changes the values being edited.
    /// </summary>
    public string PaymentPreviewText
    {
        get
        {
            if (!CanPrepare) return "hidden";
            if (!TryPaymentPreview(out var due, out var billAdvance, out var supplierAdvance))
                return "Check amounts";

            var parts = new List<string> { "Due " + Money.Format(due) };
            if (billAdvance > 0) parts.Add("Paid above this bill " + Money.Format(billAdvance));
            if (supplierAdvance > 0) parts.Add("Supplier advance after saving " + Money.Format(supplierAdvance));
            if (billAdvance == 0 && supplierAdvance == 0) parts.Add("No supplier advance");
            return string.Join(" · ", parts);
        }
    }

    private bool TryPaymentPreview(out long due, out long billAdvance, out long supplierAdvance)
    {
        due = billAdvance = supplierAdvance = 0;
        if (!Money.TryParse(DiscountText, out var discount) || discount < 0
            || !TryBuildPayment(out var paidPaisa, out var parts, out _)) return false;

        try
        {
            var subtotal = Lines.Where(line => !line.IsSample).Sum(line => line.LineTotalPaisa);
            var discountPaisa = Money.ToPaisa(discount);
            if (discountPaisa > subtotal) return false;
            var total = subtotal - discountPaisa;
            if (IsSplitPayment)
            {
                var credit = parts.Where(part => part.Route == PaymentRoutes.Credit).Sum(part => part.AmountPaisa);
                // A split is complete only when its explicit parts equal the final bill.
                if (paidPaisa + credit != total) return false;
                due = credit;
            }
            else
            {
                due = Math.Max(0, total - paidPaisa);
                billAdvance = Math.Max(0, paidPaisa - total);
            }
            if (SelectedSupplier is not null)
            {
                var balance = (decimal)SelectedSupplier.BalancePaisa + total - paidPaisa;
                supplierAdvance = balance < 0 ? (long)Math.Min(long.MaxValue, -balance) : 0;
            }
            return true;
        }
        catch (OverflowException)
        {
            return false;
        }
    }

    /// <summary>Next-interaction/nominal timer mask. Keep unsaved amounts privately; never replace with0.</summary>
    public bool RefreshEntryAccess()
    {
        var access = _services.Purchases.CheckEntryAccess(_user);
        var wasAllowed = _entryAllowed;
        _entryAllowed = access.Ok;
        _entryAccessMessage = access.Ok ? string.Empty
            : "Purchase preparation is locked. Unsaved work is kept; restore View Purchase Cost, the main switch and page access, then review it.";
        foreach (var line in Lines) line.CostVisible = access.Ok;
        OnPropertyChanged(nameof(CanPrepare));
        OnPropertyChanged(nameof(EntryAccessMessage));
        OnPropertyChanged(nameof(IsOnlinePayment));
        OnPropertyChanged(nameof(IsSplitPayment));
        OnPropertyChanged(nameof(IsCreditPayment));
        OnPropertyChanged(nameof(CanEditPaidAmount));
        OnPropertyChanged(nameof(SplitPaidText));
        OnPropertyChanged(nameof(SplitPaymentSummary));
        OnPropertyChanged(nameof(CostText));
        OnPropertyChanged(nameof(DiscountText));
        OnPropertyChanged(nameof(PaidText));
        OnPropertyChanged(nameof(TotalText));
        OnPropertyChanged(nameof(NetTotalText));
        OnPropertyChanged(nameof(PaymentPreviewText));
        if (!access.Ok) SetStatus(access.Error ?? _entryAccessMessage, true);
        else if (!wasAllowed) SetStatus("Purchase preparation is available. Review any unsaved work before saving.", false);
        return access.Ok;
    }

    /// <summary>
    /// Portion 7 (D-127): related suppliers on top - the preferred ones first, then the ones with
    /// genuine purchase history (freshest first) - and everybody else underneath in the usual name
    /// order. **Nobody is hidden and nobody is refused.** A read problem leaves the ordinary
    /// alphabetical list untouched.
    /// </summary>
    private IEnumerable<Supplier> OrderForPurchasePicker(List<Supplier> alphabetical)
    {
        var ranks = _services.Products.GetSupplierDirectoryRanks();
        if (!ranks.Ok || ranks.Value is null)
        {
            return alphabetical;
        }

        var byId = ranks.Value.ToDictionary(row => row.SupplierId);

        return alphabetical
            .OrderBy(supplier => byId.TryGetValue(supplier.Id, out var rank)
                ? (rank.IsPreferred ? 0 : 1)
                : 2)
            .ThenByDescending(supplier => byId.TryGetValue(supplier.Id, out var rank) ? rank.LastPurchasedAt : null,
                StringComparer.Ordinal)
            .ThenBy(supplier => supplier.Name, StringComparer.OrdinalIgnoreCase);
    }

    private void LoadLookups()
    {
        _lastLookupsSucceeded = false;
        if (!RefreshEntryAccess()) return;
        foreach (var tag in _services.Sales.KnownOnlineTags())
            if (!WalletTags.Contains(tag)) WalletTags.Add(tag);
        // Point F: the city dropdown is filled from the shared list beside the suppliers.
        ReloadSupplierPlaces();
        var suppliers = _services.Partners.GetSuppliers(_user);
        Suppliers.Clear();
        if (!suppliers.Ok || suppliers.Value is null)
        {
            SelectedSupplier = null;
            _catalog.Clear();
            FilteredProducts.Clear();
            SelectedProduct = null;
            SetStatus(suppliers.Error ?? "Suppliers could not be loaded.", true);
            return;
        }
        if (suppliers.Ok && suppliers.Value is not null)
        {
            foreach (var supplier in OrderForPurchasePicker(suppliers.Value))
            {
                Suppliers.Add(supplier);
            }
        }

        var supplierId = SelectedSupplier?.Id;
        SelectedSupplier = Suppliers.FirstOrDefault(item => item.Id == supplierId) ?? Suppliers.FirstOrDefault();

        if (!LoadProductCatalog()) return;
        FilterProducts();
        _lastLookupsSucceeded = CanPrepare;
    }

    /// <summary>Refresh only the product catalog, leaving supplier, payment and saved lines untouched.</summary>
    private bool LoadProductCatalog(bool preserveSelectionOnFailure = false)
    {
        var products = _services.Products.Search(_user, purpose: ProductReadPurpose.Purchase);
        if (!products.Ok || products.Value is null)
        {
            if (!preserveSelectionOnFailure)
            {
                _catalog.Clear();
                FilteredProducts.Clear();
                SelectedProduct = null;
            }
            SetStatus(products.Error ?? "Products could not be loaded.", true);
            return false;
        }

        _catalog.Clear();
        _catalog.AddRange(products.Value);
        // Portion 17: the picker and the lines show the same covers as the Counter.
        foreach (var product in _catalog)
        {
            product.PhotoPath = _services.Photos.CoverPath(product.PhotoFileName);
        }
        return true;
    }

    private void FilterProducts()
    {
        if (!RefreshEntryAccess()) return;
        var term = ProductSearch.Trim();
        FilteredProducts.Clear();

        foreach (var product in _catalog)
        {
            if (PackagingPolicy.Matches(product, term))
            {
                FilteredProducts.Add(product);
            }
        }

        if (SelectedProduct is null || !FilteredProducts.Contains(SelectedProduct))
        {
            SelectedProduct = FilteredProducts.FirstOrDefault();
        }
    }

    private void OpenNewSupplierPopup()
    {
        if (!RefreshEntryAccess()) return;
        if (!_user.CanManage)
        {
            SetStatus("Only the owner or a manager can add suppliers.", true);
            return;
        }
        if (!_newSupplierSave.Ready)
        {
            SetStatus("Verify the previous supplier creation before reopening the form. Do not add it again.", true);
            return;
        }

        ResetNewSupplierForm();
        if (!NewSupplierEditor.LoadedSuccessfully)
        {
            SetStatus("Supplier extra fields could not be loaded. Reopen the purchase page.", true);
            return;
        }
        IsNewSupplierPopupOpen = true;
    }

    private void CancelNewSupplierPopup()
    {
        if (!_newSupplierSave.Ready)
        {
            SetStatus("The previous supplier save needs verification. Cancel did not undo it; do not add it again.", true);
            return;
        }
        IsNewSupplierPopupOpen = false;
        ResetNewSupplierForm();
        SetStatus("No supplier was added.", false);
    }

    private void ResetNewSupplierForm()
    {
        NewSupplierName = string.Empty;
        NewSupplierPhone = string.Empty;
        NewSupplierAgency = string.Empty;
        NewSupplierAddress = string.Empty;
        NewSupplierLimitText = Money.Edit(PartnerService.DefaultNewSupplierCreditLimitPaisa);
        NewSupplierNoteText = string.Empty;
        NewSupplierPlace = null;
        NewSupplierPlaceText = string.Empty;
        NewSupplierPlaceStatus = string.Empty;
        NewSupplierEditor.LoadNew();
    }

    private void OpenBillDetailsPopup()
    {
        if (!RefreshEntryAccess() || !CanPrepare)
        {
            SetStatus("Purchase entry is not available.", true);
            return;
        }

        _billInvoiceNoBeforeEdit = SupplierInvoiceNo;
        _billInvoiceDateBeforeEdit = SupplierInvoiceDate;
        _billDiscountBeforeEdit = DiscountText;
        _purchaseNotesBeforeEdit = PurchaseNotes;
        _billCustomAnswersBeforeEdit = DocEditor.AnswerValues().ToDictionary(pair => pair.Key, pair => pair.Value);
        IsBillDetailsPopupOpen = true;
    }

    private void SaveBillDetailsPopup()
    {
        if (!RefreshEntryAccess() || !CanPrepare)
        {
            SetStatus("Purchase entry is not available.", true);
            return;
        }
        IsBillDetailsPopupOpen = false;
        SetStatus("Bill details kept. Save the purchase to post them.", false);
    }

    private void CancelBillDetailsPopup()
    {
        SupplierInvoiceNo = _billInvoiceNoBeforeEdit;
        SupplierInvoiceDate = _billInvoiceDateBeforeEdit;
        DiscountText = _billDiscountBeforeEdit;
        PurchaseNotes = _purchaseNotesBeforeEdit;
        if (_billCustomAnswersBeforeEdit is not null) DocEditor.SetAnswers(_billCustomAnswersBeforeEdit);
        IsBillDetailsPopupOpen = false;
        SetStatus("Bill details changes cancelled.", false);
    }

    private void AddSupplier()
    {
        if (!RefreshEntryAccess()) return;
        if (!_user.CanManage)
        {
            SetStatus("Only the owner or a manager can add suppliers.", true);
            return;
        }
        if (!NewSupplierEditor.LoadedSuccessfully)
        {
            SetStatus("Supplier extra fields could not be loaded. Reopen the purchase page.", true);
            return;
        }
        if (!_newSupplierSave.TryBegin())
        {
            SetStatus("Verify the previous supplier creation before reopening Purchases. Do not add it again.", true);
            return;
        }
        try
        {
            long? limit = null;
            if (!string.IsNullOrWhiteSpace(NewSupplierLimitText))
            {
                if (!Money.TryParse(NewSupplierLimitText, out var rupees) || rupees < 0)
                {
                    _newSupplierSave.ObserveFailure(new ServiceResult { Error = "limit" });
                    SetStatus("The credit limit must be a non-negative number. Use 0 to block new credit.", true);
                    return;
                }
                limit = Money.ToPaisa(rupees);
            }

            var result = _services.Partners.CreateSupplier(_user, NewSupplierName, NewSupplierPhone, NewSupplierAgency,
                NewSupplierEditor.AnswerValues(), NewSupplierEditor.StagedPhotoForSave(),
                placeId: NewSupplierPlace?.Id, creditLimitPaisa: limit,
                notes: string.IsNullOrWhiteSpace(NewSupplierNoteText) ? null : NewSupplierNoteText.Trim(),
                address: NewSupplierAddress);
            if (!result.Ok)
            {
                _newSupplierSave.ObserveFailure(result);
                SetStatus(result.Error ?? "The supplier save outcome is unconfirmed. Verify before retrying.", true);
                return;
            }
            _newSupplierSave.AcknowledgeCommit();
            IsNewSupplierPopupOpen = false;
            LoadLookups();
            SelectedSupplier = Suppliers.FirstOrDefault(supplier => supplier.Id == result.Value);
            NewSupplierName = string.Empty;
            NewSupplierPhone = string.Empty;
            NewSupplierAgency = string.Empty;
            NewSupplierAddress = string.Empty;
            NewSupplierLimitText = Money.Edit(PartnerService.DefaultNewSupplierCreditLimitPaisa);
            NewSupplierNoteText = string.Empty;
            NewSupplierPlace = null;
            NewSupplierPlaceText = string.Empty;
            NewSupplierPlaceStatus = string.Empty;
            NewSupplierEditor.LoadNew();
            if (!_lastLookupsSucceeded || SelectedSupplier?.Id != result.Value || !NewSupplierEditor.LoadedSuccessfully)
            {
                SetStatus("SAVED. Supplier #" + result.Value + " was created, but could not be selected. Verify the list before reopening Purchases; do not add it again. Purchase lines were not cleared.", true);
                return;
            }
            SetStatus("Supplier added.", false);
            _newSupplierSave.CompleteReset();
        }
        catch (Exception exception)
        {
            _newSupplierSave.ObserveException();
            if (_newSupplierSave.WasAcknowledged) IsNewSupplierPopupOpen = false;
            _services.Log.Error("Purchase supplier creation did not finish its UI flow.", exception);
            SetStatus(_newSupplierSave.WasAcknowledged
                ? "SAVED. The supplier was created, but Purchases did not finish refreshing. Verify before reopening; do not add it again. Purchase lines were not cleared."
                : "Supplier save outcome is unconfirmed. Verify records and gallery before reopening; do not add it again. Purchase lines were not cleared.", true);
        }
    }

    private void OpenNewProduct()
    {
        if (!RefreshEntryAccess()) return;
        if (!_user.CanManage)
        {
            SetStatus("Only the owner or a manager can add products. The purchase line was not changed.", true);
            return;
        }
        var access = _services.Products.CheckEditorAccess(_user);
        if (!access.Ok)
        {
            SetStatus("New product could not be opened: " + (access.Error ?? "check product access.") + " The purchase line was not changed.", true);
            return;
        }

        // This editor owns its own unsaved form state. Nothing in the purchase line is reset until
        // the separate product save commits and invokes the callback below.
        var editor = new ProductsViewModel(_services, _user);
        editor.ShowNewProductForPurchase(productId => SelectProductForPurchase(productId, preserveLineEntry: true));
    }

    /// <summary>Open PINV with a saved product selected, for the Product editor handoff.</summary>
    public bool SelectProductForPurchase(int productId) => SelectProductForPurchase(productId, preserveLineEntry: false);

    private bool SelectProductForPurchase(int productId, bool preserveLineEntry)
    {
        if (productId <= 0 || !RefreshEntryAccess()) return false;

        // Capture the complete new-line state before any catalog/selection refresh. In particular,
        // a bin or a partially chosen cabinet is not silently replaced by the first dropdown item.
        var unit = Unit;
        var quantity = Quantity;
        var batchNo = BatchNo;
        var expiry = Expiry;
        var expiryMonth = SelectedExpiryMonth;
        var expiryYear = SelectedExpiryYear;
        var cost = CostText;
        var retail = RetailText;
        var costWasBlank = string.IsNullOrWhiteSpace(cost);
        var retailWasBlank = string.IsNullOrWhiteSpace(retail);
        var isSample = IsSample;
        var cabinetId = DraftLocation.SelectedCabinet?.Id;
        var binId = DraftLocation.SelectedBin?.Id;
        SaveRateDraft();

        _suspendProductSelection = true;
        try
        {
            if (!LoadProductCatalog(preserveSelectionOnFailure: true)) return false;
            var product = _catalog.FirstOrDefault(item => item.Id == productId);
            if (product is null)
            {
                var fresh = _services.Products.Get(_user, productId, purpose: ProductReadPurpose.Purchase);
                if (!fresh.Ok || fresh.Value is null)
                {
                    SetStatus(fresh.Error ?? "The saved product could not be selected. The purchase line was not changed.", true);
                    return false;
                }
                product = fresh.Value;
                product.PhotoPath = _services.Photos.CoverPath(product.PhotoFileName);
                _catalog.Add(product);
            }

            _productSearch = string.Empty;
            OnPropertyChanged(nameof(ProductSearch));
            SetProperty(ref _selectedProduct, product);
            FilterProducts();
            SetProperty(ref _selectedProduct, product);

            if (preserveLineEntry)
            {
                Unit = unit;
                Quantity = quantity;
                BatchNo = batchNo;
                // Restore the picks first and the exact typed expiry last, so an exact printed day
                // is not shortened to a month by the month/year setters.
                SelectedExpiryMonth = expiryMonth;
                SelectedExpiryYear = expiryYear;
                Expiry = expiry;
                SetRateFields(costWasBlank ? Money.Edit(product.CostPaisa) : cost,
                    retailWasBlank ? Money.Edit(product.RetailPaisa) : retail);
                IsSample = isSample;
                DraftLocation.Load(productId, binId, binId is null ? cabinetId : null);
                OnPropertyChanged(nameof(TotalText));
                OnPropertyChanged(nameof(NetTotalText));
                OnPropertyChanged(nameof(PaymentPreviewText));
                SetStatus("Product #" + productId + " was saved and selected on this same line. Quantity and rates were kept; choose Cabinet → Bin or leave Unassigned, then Add to delivery.", false);
                return true;
            }

            // A direct Product-editor handoff starts a fresh line; inline creation above is the
            // path that must preserve an already typed line.
            Unit = "unit";
            Quantity = "1";
            BatchNo = string.Empty;
            ClearExpiryPicks();
            Expiry = string.Empty;
            SetRateFields(Money.Edit(product.CostPaisa), Money.Edit(product.RetailPaisa));
            IsSample = false;
            DraftLocation.Load(productId, null);
            SetStatus("Product #" + productId + " is selected. Enter batch, expiry, quantity, rate and Cabinet → Bin; saving Purchase creates the batch.", false);
            return true;
        }
        finally
        {
            _suspendProductSelection = false;
        }
    }

    private void LoadLocationChoices(PurchaseLineRow line, int? selectedBinId)
    {
        var result = _services.Products.GetLocationChoices(_user, ProductReadPurpose.Purchase, line.ProductId);
        var data = result.Ok ? result.Value! : new ProductLocationEditorData { ProductId = line.ProductId };
        var options = LocationChoiceOptions.Build(data, currentLocationsOnly: false, selectedBinId);
        line.LocationChoices.Clear();
        foreach (var option in options) line.LocationChoices.Add(option);
        line.SelectedLocation = line.LocationChoices.FirstOrDefault(option => option.BinId == selectedBinId)
            ?? line.LocationChoices.First();
    }

    private void AddLine()
    {
        if (!RefreshEntryAccess()) return;
        if (SelectedProduct is null)
        {
            SetStatus("Select a product first.", true);
            return;
        }
        if (DraftLocation.ValidationError is { } locationError)
        {
            SetStatus(locationError + " Nothing was added to the delivery.", true);
            return;
        }

        if (!Qty.TryParse(Quantity, out var quantity) || quantity <= 0)
        {
            SetStatus("Quantity must be greater than zero.", true);
            return;
        }

        if (!Money.TryParse(CostText, out var cost) || !Money.TryParse(RetailText, out var retail))
        {
            SetStatus("Cost and retail must be numbers in rupees.", true);
            return;
        }

        if (string.IsNullOrWhiteSpace(Expiry) || !Area11.Core.Utils.Expiry.TryNormalize(Expiry, out _, out _))
        {
            SetStatus("A valid expiry is required. Use 2027-06, 06/27 or 2027-06-30; blank is not allowed.", true);
            return;
        }

        var currentProduct = _services.Products.Get(_user, SelectedProduct.Id, purpose: ProductReadPurpose.Purchase);
        if (!currentProduct.Ok || currentProduct.Value is null)
        {
            RefreshEntryAccess();
            SetStatus(currentProduct.Error ?? "The current product could not be prepared.", true);
            return;
        }
        // Add line is always the new pieces/goli entry, even if an old view-model state still has
        // a legacy box/strip token. Open draft lines use their own stored unit instead.
        const string entryUnit = "unit";
        Unit = entryUnit;
        var unitsPerSelected = currentProduct.Value.QuantityPerSelectedUnit(entryUnit);

        Lines.Add(new PurchaseLineRow
        {
            ProductId = SelectedProduct.Id,
            ProductName = SelectedProduct.Name,
            Unit = entryUnit,
            Quantity = quantity,
            QtyBase = quantity * unitsPerSelected,
            BatchNo = BatchNo.Trim(),
            Expiry = Expiry.Trim(),
            CostPaisa = Money.ToPaisa(cost),
            RetailPaisa = Money.ToPaisa(retail),
            IsSample = IsSample,
            PhotoPath = SelectedProduct.PhotoPath
        });
        var addedLine = Lines[^1];
        // Zero is an explicit Unassigned choice, never an automatic bin lookup. A restored old
        // draft still uses LoadLocationChoices(..., null) below and retains its original payload.
        LoadLocationChoices(addedLine, DraftLocation.SelectedBin?.Id ?? 0);
        // The batch now belongs to the added delivery row. Do not carry a cabinet/bin draft into
        // the next, not-yet-batched line.
        DraftLocation.ClearLocation();

        BatchNo = string.Empty;
        Expiry = string.Empty;
        ClearExpiryPicks();
        Quantity = "1";
        IsSample = false;
        OnPropertyChanged(nameof(TotalText));
        OnPropertyChanged(nameof(NetTotalText));
        OnPropertyChanged(nameof(PaymentPreviewText));
        SetStatus(addedLine.BinId is null or 0
            ? "Line added with quantity Unassigned — no cabinet/bin was assigned. Choose a bin before saving if needed."
            : "Line added with " + addedLine.LocationLabel + ".", addedLine.BinId is null or 0);
    }

    private void RemoveLast()
    {
        if (Lines.Count == 0)
        {
            return;
        }

        Lines.RemoveAt(Lines.Count - 1);
        OnPropertyChanged(nameof(TotalText));
        OnPropertyChanged(nameof(NetTotalText));
        OnPropertyChanged(nameof(PaymentPreviewText));
    }

    /// <summary>
    /// The OK button runs the same read-only purchase/cash checks as the posting preflight, then
    /// stops. It must not create or update a draft, post, print, clear lines, or reset the form.
    /// Actual posting remains exclusively in Save through Save purchase (PINV).
    /// </summary>
    private void Review()
    {
        if (_saveInProgress) return;
        if (!RefreshEntryAccess()) return;
        if (RefuseUnsafeEntry()) return;
        if (SelectedSupplier is null)
        {
            SetStatus("Select or add a supplier first. Nothing was saved or posted.", true);
            return;
        }

        if (Lines.Count == 0)
        {
            SetStatus("Add at least one line. Nothing was saved or posted.", true);
            return;
        }

        if (!Money.TryParse(DiscountText, out var discount) || discount < 0)
        {
            SetStatus("Supplier discount must be a non-negative number. Nothing was saved or posted.", true);
            return;
        }
        if (!TryBuildPayment(out var paid, out var paymentParts, out var paymentError))
        {
            SetStatus((paymentError ?? "Check the payment parts.") + " Nothing was saved or posted.", true);
            return;
        }

        var input = BuildPurchaseInput(SelectedSupplier.Id, paid, paymentParts, Money.ToPaisa(discount));
        var check = _services.Purchases.CheckCashBeforePosting(_user, input, _services.Shifts);
        if (!check.Ok)
        {
            SetStatus((check.Error ?? "Purchase checks failed.") + " Nothing was saved or posted.", true);
            return;
        }

        if (!RefreshEntryAccess() || RefuseUnsafeEntry()) return;

        var warnings = check.Warnings.Count > 0 ? " Warnings: " + string.Join(" ", check.Warnings) : string.Empty;
        SetStatus("Checks passed. Nothing was saved or posted. Save purchase (PINV) runs the final posting checks." + warnings,
            check.Warnings.Count > 0);
    }

    private void Save()
    {
        if (_saveInProgress) return;
        _saveInProgress = true;
        try
        {
            if (!RefreshEntryAccess()) return;
            if (RefuseUnsafeEntry()) return;
            if (SelectedSupplier is null)
            {
                SetStatus("Select or add a supplier first.", true);
                return;
            }

            if (Lines.Count == 0)
            {
                SetStatus("Add at least one line.", true);
                return;
            }

            if (!Money.TryParse(DiscountText, out var discount) || discount < 0)
            {
                SetStatus("Supplier discount must be a non-negative number.", true);
                return;
            }
            if (!TryBuildPayment(out var paid, out var paymentParts, out var paymentError))
            {
                SetStatus(paymentError ?? "Check the payment parts.", true);
                return;
            }

            var input = BuildPurchaseInput(SelectedSupplier.Id, paid, paymentParts, Money.ToPaisa(discount));
            var check = PurchaseCashConfirmation.Review(_services, _user, input);
            if (!check.Ok) { SetStatus(check.Error ?? "Purchase not posted.", true); return; }
            if (!RefreshEntryAccess() || RefuseUnsafeEntry()) return;

            var wasDraft = _openDraftId > 0;
            if (_openDraftId <= 0 && !StorePurchaseDraft(input)) return;
            var result = _services.Drafts.PostPurchase(_user, _openDraftId, input, _openDraftVersion);
            if (!result.Ok)
            {
                if (result.EditVersion is not null) _openDraftVersion = result.EditVersion;
                RefreshEntryAccess();
                SetStatus(result.Error ?? "The purchase could not be saved.", true);
                return;
            }

            var purchase = result.Value;
            _committedEntryNeedsReset = true;
            // Consume the committed draft ID before any binding/receipt callback can reenter.
            _openDraftId = 0;
            _openDraftVersion = null;
            _lastPurchaseId = 0;
            _lastPurchaseCode = string.Empty;
            if (purchase is null)
            {
                // The draft was consumed to prevent a duplicate, but no valid receipt came back.
                // Keep the visible work and rate drafts for verification instead of erasing them.
                SetStatus("SAVED. Purchase was stored, but its result document is missing. Do not post again; verify purchase history and refresh.", true);
                return;
            }

            try
            {
                // Never leave the committed delivery available to resubmit after printer failure.
                // Only an acknowledged save with a valid result clears manual rate drafts.
                Lines.Clear();
                _rateDrafts.Clear();
                SelectedProduct = null;
                SupplierInvoiceNo = string.Empty;
                SupplierInvoiceDate = DateTime.Today;
                DiscountText = string.Empty;
                PurchaseNotes = string.Empty;
                PaidText = string.Empty;
                PaidMethod = "cash";
                _lastPurchaseId = purchase.PurchaseId;
                _lastPurchaseCode = purchase.Code;
                OnPropertyChanged(nameof(HasOpenDraft));
                OnPropertyChanged(nameof(CanSendLastOnWhatsApp));
                OnPropertyChanged(nameof(TotalText));
                OnPropertyChanged(nameof(NetTotalText));
                OnPropertyChanged(nameof(PaymentPreviewText));
                DocEditor.LoadNew();
                LoadLookups();
                if (!_lastLookupsSucceeded || !DocEditor.LoadedSuccessfully || !RefreshEntryAccess())
                {
                    SetStatus("SAVED. Purchase was stored, but the entry page could not refresh. Do not receive or post this delivery again; refresh and check purchase history.", true);
                    return;
                }
                _committedEntryNeedsReset = false;

                var (printOk, printStatus) = PrintInvoice(purchase.PurchaseId, purchase.Code);
                var warnings = purchase.Warnings.Count > 0 ? "  ⚠ " + string.Join(" ", purchase.Warnings) : string.Empty;
                SetStatus($"SAVED. {purchase.Code}{(wasDraft ? " - its draft is posted" : string.Empty)} — {purchase.TotalLabel}. {printStatus}{warnings}",
                    purchase.Warnings.Count > 0 || !printOk);

                // Only a clean post-commit path opens the confirmation. A replay or an
                // unfinished draft marker is not a new completion, and a refresh/print
                // exception above must not produce a success dialog.
                if (PurchaseSuccessDoor.ShouldShow(purchase)
                    && !PurchaseSuccessDoor.Show(_services, purchase, printStatus))
                {
                    SetStatus("SAVED. Purchase was stored, but its confirmation could not open. Do not post again; check purchase history. " + printStatus, true);
                }
            }
            catch (Exception exception)
            {
                _services.Log.Error("Purchase was committed but its entry page or invoice could not finish.", exception);
                SetStatus("SAVED. Purchase was stored, but the page or invoice could not finish. Do not receive or post this delivery again; refresh and check purchase history before reprinting.", true);
            }
            // There is deliberately no popup finally here: it would run after a committed
            // refresh/cleanup failure and incorrectly present that failed path as complete.
        }
        finally { _saveInProgress = false; }
    }

    /// <summary>
    /// The just-saved invoice to WhatsApp: the invoice text in the message, the same invoice as a
    /// PDF file. The invoice is read back from the database, so it matches the black box.
    /// </summary>
    private void SendLastOnWhatsApp()
    {
        if (_lastPurchaseId <= 0)
        {
            SetStatus("Save a purchase first.", true);
            return;
        }

        var document = _services.Purchases.BuildInvoiceDocument(_lastPurchaseId, _user);
        if (!document.Ok || document.Value is null)
        {
            SetStatus(document.Error ?? "The invoice could not be prepared.", true);
            return;
        }

        var sent = WhatsAppFlow.Send(_services, null, document.Value.PlainText,
            document.Value);
        SetStatus(sent.Message, !sent.Ok);
    }

    private (bool Ok, string Text) PrintInvoice(int purchaseId, string code)
    {
        if (!_services.Settings.GetBool("printer.autoPrint", true))
            return (true, "Automatic printing is off. Use Last invoice if you need to print again.");

        var document = _services.Purchases.BuildInvoiceDocument(purchaseId, _user);
        if (!document.Ok || document.Value is null)
            return (false, "Invoice could not be prepared: " + (document.Error ?? "unknown reason")
                + ". Do not post the delivery again; use purchase history to reprint.");

        var printed = _services.Printer.Print(document.Value);
        return printed.Ok
            ? (true, "Receipt sent to the printer.")
            : (false, "Receipt could not be printed: " + printed.Error
                + ". The purchase is saved; use Last invoice again if needed.");
    }

    /// <summary>
    /// Parks the delivery as a shared draft. The supplier may be unchosen and quantities rough:
    /// finishing is the next person's job, not saving's.
    /// </summary>
    private void SavePurchaseDraft()
    {
        if (!RefreshEntryAccess()) return;
        if (_saveInProgress || RefuseUnsafeEntry()) return;
        if (Lines.Count == 0)
        {
            SetStatus("Add at least one line.", true);
            return;
        }

        if (!Money.TryParse(DiscountText, out var discount) || discount < 0)
        {
            SetStatus("Supplier discount must be a non-negative number.", true);
            return;
        }
        if (!TryBuildPayment(out var paid, out var paymentParts, out var paymentError))
        {
            SetStatus(paymentError ?? "Check the payment parts.", true);
            return;
        }

        var input = BuildPurchaseInput(SelectedSupplier?.Id ?? 0, paid, paymentParts, Money.ToPaisa(discount));

        if (StorePurchaseDraft(input))
            SetStatus("Draft saved. The delivery remains linked to the same shared draft.", false);
    }

    private bool RefuseUnsafeEntry()
    {
        if (!_draftSaveNeedsVerification && !_draftReconstructionFailed && !_committedEntryNeedsReset) return false;
        SetStatus(_committedEntryNeedsReset
            ? "SAVED. This delivery was stored but the page could not reset. Do not save it again. Verify purchase history, then reopen the page."
            : _draftReconstructionFailed
                ? "Draft reconstruction failed. Do not save a partial delivery. Reopen the page and recover the saved work from Drafts."
                : "Draft saving is unconfirmed. No posting was started. Check shared Drafts before creating another copy; reopen the page after verification.", true);
        return true;
    }

    private bool StorePurchaseDraft(PurchaseInput input)
    {
        _draftSaveNeedsVerification = true;
        try
        {
            var saved = _openDraftId > 0
                ? _services.Drafts.SavePurchaseDraft(_user, input, _openDraftId, _openDraftVersion)
                : _services.Drafts.SavePurchaseDraft(_user, input);
            if (!saved.Ok || saved.Value is not { Id: > 0 })
            {
                _draftSaveNeedsVerification = !saved.NoCommitConfirmed;
                SetStatus(saved.Error ?? "Draft saving could not be confirmed. Check shared Drafts before retrying.", true);
                return false;
            }
            _openDraftId = saved.Value.Id;
            _openDraftVersion = saved.Value.EditVersion;
            _draftSaveNeedsVerification = false;
            OnPropertyChanged(nameof(HasOpenDraft));
            return true;
        }
        catch (Exception exception)
        {
            _services.Log.Error("Draft saving/linking failed; no purchase posting was started by this call.", exception);
            SetStatus("Draft saving/linking could not finish. No posting was started. Check shared Drafts before making another copy.", true);
            return false;
        }
    }

    private void OpenDrafts() =>
        DraftsWindowDoor.Show(_services, _user, DraftType.Purchase, OpenPurchaseDraft);

    /// <summary>
    /// Loads a draft onto the page for review. Choosing the supplier and correcting lines happen
    /// here; saving posts the draft through the same guarded Create.
    /// </summary>
    public void OpenPurchaseDraft(int draftId)
    {
        if (!RefreshEntryAccess()) return;
        if (_saveInProgress || RefuseUnsafeEntry()) return;
        if (Lines.Count > 0 || _openDraftId > 0)
        {
            SetStatus("Save or remove the current lines before opening a draft.", true);
            return;
        }

        var opened = _services.Drafts.OpenPurchase(_user, draftId);
        if (!opened.Ok || opened.Value is null)
        {
            RefreshEntryAccess();
            SetStatus(opened.Error ?? "The draft could not be opened.", true);
            return;
        }

        var input = opened.Value;
        _openDraftId = draftId;
        _openDraftVersion = opened.EditVersion;
        _draftReconstructionFailed = true;
        try
        {
            SelectedSupplier = input.SupplierId > 0
                ? Suppliers.FirstOrDefault(supplier => supplier.Id == input.SupplierId)
                : null;
            SupplierInvoiceNo = input.SupplierInvoiceNo ?? string.Empty;
            SupplierInvoiceDate = input.SupplierInvoiceDate;
            DiscountText = input.DiscountPaisa > 0 ? Money.Edit(input.DiscountPaisa) : string.Empty;
            PurchaseNotes = input.Notes ?? string.Empty;
            var draftParts = input.PaymentParts ?? new List<PaymentPart>();
            var onlineParts = draftParts.Where(part => part.Route == PaymentRoutes.Online).ToList();
            if (onlineParts.Count > 1)
                throw new ValidationException("This draft has repeated online parts. Recover it in Drafts; the purchase screen will not merge wallets or references.");
            var cashPaisa = draftParts.Where(part => part.Route == PaymentRoutes.Cash).Sum(part => part.AmountPaisa);
            var creditPaisa = draftParts.Where(part => part.Route == PaymentRoutes.Credit).Sum(part => part.AmountPaisa);
            var onlinePaisa = onlineParts.Sum(part => part.AmountPaisa);

            // Keep an unknown/blank route visible for Core to reject; never rewrite it to cash.
            PaidMethod = input.PaidMethod ?? string.Empty;
            PaidText = !IsSplitPayment && !IsCreditPayment && input.PaidPaisa > 0
                ? Money.Edit(input.PaidPaisa) : string.Empty;
            SplitCashText = cashPaisa > 0 ? Money.Edit(cashPaisa) : string.Empty;
            SplitOnlineText = onlinePaisa > 0 ? Money.Edit(onlinePaisa) : string.Empty;
            SplitCreditText = creditPaisa > 0 ? Money.Edit(creditPaisa) : string.Empty;
            var splitTag = onlineParts.FirstOrDefault()?.WalletId?.Trim().ToLowerInvariant();
            SplitOnlineWalletTag = splitTag ?? string.Empty;
            SplitOnlineTxnRef = onlineParts.FirstOrDefault()?.TransactionRef ?? string.Empty;
            if (IsSplitPayment && !string.IsNullOrEmpty(splitTag) && !WalletTags.Contains(splitTag))
                WalletTags.Add(splitTag);

            var tag = input.WalletTag?.Trim().ToLowerInvariant();
            if (IsOnlinePayment && !string.IsNullOrEmpty(tag) && !WalletTags.Contains(tag)) WalletTags.Add(tag);
            WalletTag = IsOnlinePayment ? tag : null;

            var skipped = 0;
            Lines.Clear();
            foreach (var line in input.Lines)
            {
                var product = _catalog.FirstOrDefault(item => item.Id == line.ProductId);
                var name = product?.Name ?? "Unknown product";
                var unitsPerSelected = product is null ? 1 : product.QuantityPerSelectedUnit(line.Unit);
                if (product is null)
                {
                    skipped++;
                }
                Lines.Add(new PurchaseLineRow
                {
                    ProductId = line.ProductId,
                    ProductName = name,
                    Unit = line.Unit,
                    Quantity = line.Quantity,
                    QtyBase = line.Quantity * unitsPerSelected,
                    BatchNo = line.BatchNo,
                    Expiry = line.Expiry ?? string.Empty,
                    CostPaisa = line.CostPaisa,
                    RetailPaisa = line.RetailPaisa,
                    IsSample = line.IsSample,
                    PhotoPath = product?.PhotoPath
                });
                LoadLocationChoices(Lines[^1], line.BinId);
            }

            OnPropertyChanged(nameof(HasOpenDraft));
            DocEditor.SetAnswers(input.CustomAnswers);
            OnPropertyChanged(nameof(TotalText));
            OnPropertyChanged(nameof(NetTotalText));
            OnPropertyChanged(nameof(PaymentPreviewText));
            SetStatus(SelectedSupplier is null
                ? "Draft opened - choose a supplier, review the lines, then save."
                : skipped == 0
                    ? "Draft opened. Review the lines, then save."
                    : "Draft opened, but " + skipped + " line(s) carry an unknown product - check before saving.",
                skipped > 0);
            _draftReconstructionFailed = skipped > 0;
        }
        catch (Exception exception)
        {
            _services.Log.Error("Purchase draft reconstruction failed; its saved payload remains on disk.", exception);
            SetStatus("Draft reconstruction failed. Do not save a partial delivery; reopen the page and recover it from Drafts.", true);
        }
    }

    private void SetStatus(string message, bool isError)
    {
        StatusMessage = message;
        IsStatusError = isError;
    }
}

public sealed class PurchaseLineRow : ObservableObject
{
    private bool _costVisible = true;

    public bool CostVisible
    {
        get => _costVisible;
        set { if (SetProperty(ref _costVisible, value)) OnPropertyChanged(nameof(CostText)); }
    }

    public int ProductId { get; init; }

    public string ProductName { get; init; } = string.Empty;

    public string Unit { get; init; } = "box";

    public double Quantity { get; init; }

    public double QtyBase { get; init; }

    public string BatchNo { get; init; } = string.Empty;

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
                OnPropertyChanged(nameof(LocationStatus));
                OnPropertyChanged(nameof(HasMissingLocation));
            }
        }
    }

    public int? BinId { get; private set; }

    public string LocationLabel => SelectedLocation?.Label ?? "Automatic at posting";

    public string LocationStatus => BinId is > 0
        ? SelectedLocation?.Label ?? "Choose a bin"
        : "Unassigned — no location assigned";

    public bool HasMissingLocation => BinId is null or 0;

    public string Expiry { get; init; } = string.Empty;

    public long CostPaisa { get; init; }

    public long RetailPaisa { get; init; }

    public bool IsSample { get; init; }

    /// <summary>Portion 17: the cover copied from the picked catalog product - display only.</summary>
    public string? PhotoPath { get; init; }

    public bool HasNoPhoto => string.IsNullOrWhiteSpace(PhotoPath);

    public long LineTotalPaisa => IsSample ? 0 : Calc.Round(CostPaisa * QtyBase);

    public string QuantityText => $"{Qty.Format(Quantity)} {Packs.Display(Unit)}";

    public string CostText => !CostVisible ? "hidden" : IsSample ? "sample" : Money.Format(LineTotalPaisa);
}
