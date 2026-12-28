using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

/// <summary>
/// The counter. The total on the screen is always produced by SaleService.Quote — the same
/// calculation that saves the bill — so what the cashier reads is what is stored.
/// </summary>
public sealed class PosViewModel : ObservableObject, IEmptyPage
{
    /// <summary>
    /// Why this page has nothing on it, in the shop's words (v0.33.0, D-89). **Null when it
    /// has rows**, so nothing in this page has to keep a second flag in step with its list.
    /// </summary>
    public EmptyHint? EmptyHint => EmptyPage.When(
        _catalog.Count == 0 || (SearchText.Length > 0 && Products.Count == 0),
        "Counter (POS)",
        searched: SearchText.Length > 0);

    private readonly PostingAttemptGuard _newCustomerSave = new();
    private readonly AppServices _services;
    private readonly User _user;
    private readonly List<Product> _catalog = new();
    // One availability popup per live bill, never on the customer receipt.
    private bool _availabilityWarningShown;

    // Every live barcode of every medicine, grouped by product, so one keystroke filters without a
    // database call (the scanner types a whole code in a few milliseconds).
    private readonly Dictionary<int, List<string>> _codesByProduct = new();

    private string _searchText = string.Empty;
    private string _searchHint = string.Empty;
    private bool _isSearchGuessing;
    private bool _isSearchResultsOpen;
    private bool _showCheckoutDetails;
    private bool _showParkedCarts;
    private Product? _selectedProduct;
    private string _unit = "strip";
    private string _quantity = "1";
    private Customer? _selectedCustomer;
    private string _customerSearchText = string.Empty;
    private bool _isCustomerSearchOpen;
    private bool _settingCustomerSearchText;
    private bool _preservingCustomerSearchText;
    private Customer? _selectedDoctor;
    private string _doctorSearchText = string.Empty;
    private bool _isDoctorSearchOpen;
    private bool _settingDoctorSearchText;
    private bool _preservingDoctorSearchText;
    private string _redeemPointsText = string.Empty;
    private string _pointsUsedText = string.Empty;
    private bool _hasPointsUsed;
    private long _appliedExtraDiscount;
    private string _extraDiscountEntry = "0";
    private string _preExtraTotalText = "Rs 0";
    private string _extraDiscountText = "Rs 0";
    private string _discountPercent = "0";
    private string _billDiscountBasis = "profit";
    private string _paymentMethod = "cash";
    private string _tenderedText = string.Empty;
    private string _onlineTag = string.Empty;

    private string _onlineTxnRef = string.Empty;
    private readonly List<SalePaymentInput> _splitPaymentEntries = new();
    private string _splitPaymentMethod = "cash";
    private string _splitPaymentAmountText = string.Empty;
    private long _splitPaymentRemainingPaisa;
    private string _splitPaymentEntryError = string.Empty;
    private bool _isAddingCustomer;
    private bool _isAddingDoctor;
    private string _newCustomerName = string.Empty;
    private string _newCustomerPhone = string.Empty;
    private string _newCustomerAddress = string.Empty;

    private string _subtotalText = "Rs 0";
    private string _shelfReductionText = string.Empty;
    private string _discountText = "Rs 0";
    private string _totalText = "Rs 0";
    private string _changeText = "Rs 0";
    private string _cashPartText = "Rs 0";
    private string _onlinePartText = "Rs 0";
    private string _creditPartText = "Rs 0";
    private string _statusMessage = "Ready.";
    private bool _isStatusError;
    private string _lastBill = string.Empty;
    private int _lastSaleId;
    private int _openDraftId;
    private EditVersion? _openDraftVersion;
    private string? _savedDraftNotes;
    private bool _autoPrint;
    private SettingsEditForm? _autoPrintEdit;
    private readonly PostingAttemptGuard _autoPrintAttempt = new();
    private bool _savingAutoPrint;
    private bool _autoPrintNeedsReview;
    private string _autoPrintHint = string.Empty;
    private bool _isCompletingSale;
    private bool _committedCartNeedsReset;
    private bool _draftReconstructionFailed;
    private bool _draftSaveNeedsVerification;
    private bool _parkedCartNeedsReset;
    private bool _holdOutcomeUnknown;
    private bool _lastLookupsSucceeded;
    private bool _lastBarcodeLoadSucceeded;
    private bool _counterAccessAllowed = true;
    private bool _checkingCounterAccess;
    private bool _counterNeedsRequote;
    private int _restoreCustomerId;
    private bool _restoreCustomerWasOwner;
    private int _restoreDoctorId;
    private bool _shiftClosed;
    private string _handoverNote = string.Empty;
    private string _blockedText = string.Empty;

    public PosViewModel(AppServices services, User user)
    {
        _services = services;
        _user = user;
        // Any saved setting may carry the POS layout - re-read on every notification, so the
        // counter re-layouts itself without a restart (the cart is never rebuilt).
        services.SettingsSaved += OnSettingsSaved;
        NewCustomerEditor = new CustomFieldsEditorViewModel(services, user, CustomFieldEntity.Customer, saveWithParent: true);
        DocEditor = new CustomFieldsEditorViewModel(services, user, CustomFieldEntity.Sale, saveWithParent: true);
        DocEditor.LoadNew();

        ApplyExtraDiscountCommand = new RelayCommand(ApplyExtraDiscount);
        RemoveExtraDiscountCommand = new RelayCommand(RemoveExtraDiscount);
        AddCommand = new RelayCommand(AddToCart);
        ScanCommand = new RelayCommand(ScanBarcode);
        CloseSearchResultsCommand = new RelayCommand(() => IsSearchResultsOpen = false);
        ClearSearchCommand = new RelayCommand(ClearSearch);
        SelectCustomerCommand = new RelayCommand<Customer>(SelectCustomer);
        ClearCustomerCommand = new RelayCommand(ClearCustomer);
        CloseCustomerSearchResultsCommand = new RelayCommand(() => IsCustomerSearchOpen = false);
        ToggleCheckoutDetailsCommand = new RelayCommand(() => ShowCheckoutDetails = !ShowCheckoutDetails);
        ToggleParkedCartsCommand = new RelayCommand(() =>
        {
            ShowParkedCarts = !ShowParkedCarts;
            if (ShowParkedCarts) LoadHeldCarts();
        });
        RemoveCommand = new RelayCommand<PosCartLine>(RemoveSelected);
        ClearCommand = new RelayCommand(ClearCart);
        CompleteCommand = new RelayCommand(CompleteSale);
        ContinuePaymentCommand = new RelayCommand(ContinuePayment, () => IsSplit || IsDirectOnline);
        UndoSplitPaymentCommand = new RelayCommand(UndoLastSplitPayment, () => _splitPaymentEntries.Count > 0);
        ClearSplitPaymentCommand = new RelayCommand(ClearSplitPayments);
        PrintLastCommand = new RelayCommand(PrintLast, () => _lastSaleId > 0);
        RefreshCommand = new RelayCommand(RefreshCounter);
        OpenProductPhotoCommand = new RelayCommand<int>(OpenProductPhoto);
        OpenProductDetailCommand = new RelayCommand<int>(OpenProductDetail);
        HoldCommand = new RelayCommand(HoldCart);
        SaveDraftCommand = new RelayCommand(SaveSaleDraft);
        DraftsCommand = new RelayCommand(OpenDrafts);
        RefreshHeldCommand = new RelayCommand(LoadHeldCarts);
        OwnerKhataCommand = new RelayCommand(UseOwnerKhata);
        BeginAddCustomerCommand = new RelayCommand(BeginAddCustomer);
        BeginAddDoctorCommand = new RelayCommand(BeginAddDoctor);
        SelectDoctorCommand = new RelayCommand<Customer>(SelectDoctor);
        AddDoctorFromSearchCommand = new RelayCommand(AddDoctorFromSearch, () => CanAddDoctorFromSearch);
        ClearDoctorCommand = new RelayCommand(ClearDoctor);
        CancelAddCustomerCommand = new RelayCommand(CancelAddCustomer);
        SaveCustomerCommand = new RelayCommand(SaveNewCustomer);
        OpenShiftCommand = new RelayCommand(() => OpenShiftRequested?.Invoke());

        _billDiscountBasis = _services.Settings.GetString("discount.billBasis");

        LoadLookups();
        LoadHeldCarts();
        LoadAutoPrintChoice();
    }

    public CustomFieldsEditorViewModel NewCustomerEditor { get; }

    /// <summary>The owner's own bill questions (Portion 18). Saved with the bill, cleared after it.</summary>
    public CustomFieldsEditorViewModel DocEditor { get; }

    private static readonly IReadOnlyDictionary<int, double> NoMargins = new Dictionary<int, double>();
    public IReadOnlyDictionary<int, double> GridMargins { get; private set; } = NoMargins;

    private void SetGridMargins(IReadOnlyDictionary<int, double> next)
    {
        if (next.Count == GridMargins.Count && next.All(pair => GridMargins.TryGetValue(pair.Key, out var value) && value == pair.Value)) return;
        GridMargins = next;
        OnPropertyChanged(nameof(GridMargins));
    }

    private void RefreshGridMargins() => SetGridMargins(CounterAccessAllowed && IsSearchResultsOpen
        && Products.Count > 0 && SearchLayout == "fullscreen"
        ? _services.Products.CounterGridMargins(_user, Products.Select(p => p.Id)) : NoMargins);

    public ObservableCollection<Product> Products { get; } = new();

    public ObservableCollection<PosCartLine> Cart { get; } = new();

    public ObservableCollection<Customer> Customers { get; } = new();

    /// <summary>Live name/phone matches for the customer field visible on the counter.</summary>
    public ObservableCollection<Customer> CustomerSearchMatches { get; } = new();

    /// <summary>The doctors a bill may name (F-44); the first row is "(no prescription)".</summary>
    public ObservableCollection<Customer> Doctors { get; } = new();

    /// <summary>Live POS matches, restricted to active Doctor-category contacts.</summary>
    public ObservableCollection<Customer> DoctorSearchMatches { get; } = new();

    public ObservableCollection<string> Units { get; } = new() { "unit", "strip", "box" };

    public ObservableCollection<string> PaymentMethods { get; } = new() { "cash", "online", "credit", "split" };

    /// <summary>Methods available for each staged part of a split payment.</summary>
    public ObservableCollection<string> SplitPaymentMethods { get; } = new() { "cash", "online", "credit" };

    /// <summary>
    /// The wallets the counter may name when part of a bill is paid online (owner, point 5). The
    /// shop's own tags are added to this list when the online book is read, so a new wallet the
    /// owner starts using appears without a code change; these three are the names his examples use.
    /// </summary>
    public ObservableCollection<string> OnlineTags { get; } = new() { string.Empty, "easypaisa", "jazzcash", "bank" };

    public ObservableCollection<HeldCartRow> HeldCarts { get; } = new();

    public RelayCommand AddCommand { get; }

    /// <summary>A scan (or Enter after typing a code): find the pack, add one of it (F-43).</summary>
    public RelayCommand ScanCommand { get; }

    public RelayCommand CloseSearchResultsCommand { get; }

    /// <summary>The clear (×) symbol on the search box - portable for a scan gun or a mouse.</summary>
    public RelayCommand ClearSearchCommand { get; }
    public RelayCommand ToggleCheckoutDetailsCommand { get; }
    public RelayCommand ToggleParkedCartsCommand { get; }

    public bool IsSearchResultsOpen
    {
        get => _isSearchResultsOpen;
        private set { if (SetProperty(ref _isSearchResultsOpen, value) && !value) SetGridMargins(NoMargins); }
    }

    /// <summary>
    /// How the counter search is placed: "side" (reserved side pane - the shipping default),
    /// "dropdown" (full-width cart with a half-screen detail overlay) or "fullscreen"
    /// (full-screen results grid over the cart). Owner-selected in Settings -> App name & icon ->
    /// POS layout; corrupt/missing values fall back to "side".
    /// </summary>
    public string SearchLayout
    {
        get
        {
            var preview = _services.PosSearchLayoutOverride;
            if (preview is "side" or "dropdown" or "fullscreen")
            {
                // The Settings picker is being tried right now; restart returns to the saved choice.
                return preview;
            }

            var value = _services.Settings.GetString("pos.searchLayout");
            return value is "dropdown" or "fullscreen" ? value : "side";
        }
    }

    /// <summary>Internal hook for the view: the owner saved settings; re-read the layout.</summary>
    internal event Action? SearchLayoutChanged;

    private void OnSettingsSaved()
    {
        RefreshGridMargins();
        SearchLayoutChanged?.Invoke();
    }

    /// <summary>Called when the view unloads; the view is recreated on every navigation.</summary>
    internal void DetachSearchLayout()
    {
        SetGridMargins(NoMargins);
        _services.SettingsSaved -= OnSettingsSaved;
        SearchLayoutChanged = null;
    }

    public bool ShowCheckoutDetails
    {
        get => _showCheckoutDetails;
        set
        {
            if (SetProperty(ref _showCheckoutDetails, value) && value)
            {
                ShowParkedCarts = false;
                IsSearchResultsOpen = false;
            }
        }
    }

    public bool ShowParkedCarts
    {
        get => _showParkedCarts;
        set
        {
            if (SetProperty(ref _showParkedCarts, value) && value)
            {
                ShowCheckoutDetails = false;
                IsSearchResultsOpen = false;
            }
        }
    }

    public RelayCommand<PosCartLine> RemoveCommand { get; }

    public RelayCommand ClearCommand { get; }

    public RelayCommand CompleteCommand { get; }

    /// <summary>Moves from online/split payment details to the final sale-review action; never posts.</summary>
    public RelayCommand ContinuePaymentCommand { get; }

    public RelayCommand PrintLastCommand { get; }

    public RelayCommand RefreshCommand { get; }

    public RelayCommand<int> OpenProductPhotoCommand { get; }

    /// <summary>Read-only product, batch and current-location detail for a counter search row.</summary>
    public RelayCommand<int> OpenProductDetailCommand { get; }

    public RelayCommand HoldCommand { get; }

    public RelayCommand SaveDraftCommand { get; }

    public RelayCommand DraftsCommand { get; }

    /// <summary>True while the cart shows an open draft; completing it posts the draft.</summary>
    public bool HasOpenDraft => _openDraftId > 0;

    public RelayCommand RefreshHeldCommand { get; }

    /// <summary>Takes the operator to the Shift (galla) page when the drawer is closed (D-92).</summary>
    public RelayCommand OpenShiftCommand { get; }

    /// <summary>The frame listens, so this page does not need to know how the menu works.</summary>
    public event Action? OpenShiftRequested;

    /// <summary>Requests keyboard focus on the explicit Complete sale button after payment review.</summary>
    public event Action? PaymentReviewRequested;

    /// <summary>Requests focus on Cash received when an incomplete cash entry blocks posting.</summary>
    public event Action? CashReceivedRequested;

    /// <summary>
    /// True while no shift is open (v0.35.0, D-92). The owner's rule: **no work happens before the
    /// drawer is counted** - a bill made outside a drawer is money nobody counted at closing time,
    /// and the difference looks like theft. The page says so and offers one button, instead of
    /// letting the cashier fill a cart and be refused at the end.
    /// </summary>
    public bool ShiftClosed
    {
        get => _shiftClosed;
        private set => SetProperty(ref _shiftClosed, value);
    }

    /// <summary>The sentence on the card. Built in one place, so the screen cannot drift.</summary>
    public string BlockedText
    {
        get => _blockedText;
        private set => SetProperty(ref _blockedText, value);
    }

    /// <summary>
    /// True while a bill is impossible: no drawer open, or a drawer that a forgotten session left
    /// uncounted (v0.35.0, D-92). One flag for the card, so the page has one thing to bind to.
    /// </summary>
    public bool IsBlocked => !_counterAccessAllowed || ShiftClosed || _handoverNote.Length > 0;
    public bool CounterAccessAllowed => _counterAccessAllowed;
    public bool CounterAccessDenied => !_counterAccessAllowed;

    /// <summary>Owner-only explicit selection of the separate owner-marked customer account.</summary>
    public RelayCommand OwnerKhataCommand { get; }

    public RelayCommand<Customer> SelectCustomerCommand { get; }
    public RelayCommand ClearCustomerCommand { get; }
    public RelayCommand CloseCustomerSearchResultsCommand { get; }
    public RelayCommand UndoSplitPaymentCommand { get; }
    public RelayCommand ClearSplitPaymentCommand { get; }

    /// <summary>Open the small "new customer" card under the customer box (F-11).</summary>
    public RelayCommand BeginAddCustomerCommand { get; }

    public RelayCommand BeginAddDoctorCommand { get; }

    public RelayCommand<Customer> SelectDoctorCommand { get; }

    public RelayCommand AddDoctorFromSearchCommand { get; }

    public RelayCommand ClearDoctorCommand { get; }

    public RelayCommand CancelAddCustomerCommand { get; }

    public RelayCommand SaveCustomerCommand { get; }

    public string CashierName => _user.Name;

    private PricingAllowance CurrentAllowance
    {
        get
        {
            if (!_counterAccessAllowed) return new PricingAllowance();
            try { return _services.Pricing.ForUser(_user); }
            catch (Exception) { return new PricingAllowance(); } // Unknown never becomes an Owner allowance.
        }
    }
    public decimal MaxDiscountPercent
    {
        get
        {
            var allowance = CurrentAllowance;
            return BillDiscountBasis == "profit"
                ? allowance.ProfitDiscount ? allowance.ProfitPercent : 0
                : allowance.RetailDiscount ? allowance.RetailPercent : 0;
        }
    }
    public bool CanEditRates => CurrentAllowance.EditRate;
    public IReadOnlyList<string> DiscountBases { get; } = new[] { "profit", "retail" };
    public string BillDiscountBasis
    {
        get => _billDiscountBasis;
        set
        {
            if (value is not ("profit" or "retail") || value == _billDiscountBasis) return;
            if (!EnsureCounterAccess()) { RefreshBasisSelection(); return; }
            var configured = _services.Settings.GetString("discount.billBasis");
            if (value != configured && !CurrentAllowance.OverrideBasis)
            {
                SetStatus("You are not allowed to change this bill's discount basis.", true);
                RefreshBasisSelection();
                return;
            }
            if (MessageBox.Show($"Change THIS bill from {_billDiscountBasis} to {value}?\n\nprofit = percentage of gross profit; retail = percentage of selling total.\nThe next bill returns to the owner's Settings default.",
                    "One-bill discount basis", MessageBoxButton.YesNo, MessageBoxImage.Warning,
                    MessageBoxResult.No) != MessageBoxResult.Yes)
            { RefreshBasisSelection(); return; }
            if (!EnsureCounterAccess()
                || (value != _services.Settings.GetString("discount.billBasis") && !CurrentAllowance.OverrideBasis))
            { RefreshBasisSelection(); return; }
            RestoreBillBasis(value);
        }
    }
    private void RefreshBasisSelection()
    {
        // WPF may still be completing SelectedItem's source update. Restore the rejected choice
        // after that transfer, so Cancel/denial cannot leave a visually different basis selected.
        Application.Current?.Dispatcher.BeginInvoke(new Action(() => OnPropertyChanged(nameof(BillDiscountBasis))));
    }
    private void RestoreBillBasis(string? basis)
    {
        _billDiscountBasis = basis ?? _services.Settings.GetString("discount.billBasis");
        OnPropertyChanged(nameof(BillDiscountBasis));
        OnPropertyChanged(nameof(MaxDiscountPercent));
        Recalculate();
    }
    private void ResetBillBasis() => RestoreBillBasis(null);
    public void RefreshPricingDefaults()
    {
        if (Cart.Count == 0) ResetBillBasis();
        OnPropertyChanged(nameof(MaxDiscountPercent));
        OnPropertyChanged(nameof(CanEditRates));
    }


    public void EditCartLine(PosCartLine line)
    {
        if (IsBlocked || _isCompletingSale) return;
        var index = Cart.IndexOf(line);
        if (index < 0) return;
        var product = _catalog.FirstOrDefault(item => item.Id == line.ProductId);
        // The shelf price belongs to the owner/manager; a cashier may change THIS bill's rate but
        // must not rewrite the medicine. The reason is shown, never guessed at the counter.
        var canSaveShelf = _user.CanManage && CurrentAllowance.EditRate;
        var editor = new LinePricingViewModel(_services.Settings.GetString("brand.appName"), line.Name + " · " + line.UnitLabel + " · Qty " + line.QuantityText,
            "Reference rate per selected unit: " + Money.Format(line.GuideRatePaisa),
            line.PricingMode, line.LineDiscountBasis, line.RateText, line.LineDiscountPercent,
            (mode, rate, percent, basis) =>
            {
                var proposal = BuildInput();
                var proposedLine = proposal.Lines[index];
                proposedLine.PricingMode = mode;
                proposedLine.UnitPricePaisa = rate;
                proposedLine.LineDiscountPercent = percent;
                proposedLine.DiscountBasis = basis;
                var quote = _services.Sales.Quote(proposal, _user);
                return quote.Ok && quote.Value is not null
                    ? ServiceResult<SaleLinePricing>.Success(quote.Value.Lines[index])
                    : ServiceResult<SaleLinePricing>.Fail(quote.Error ?? "Cannot quote this change.");
            }, line.SavedRatePaisa, line.Quantity,
            line.MasterRetailPaisa,
            canSaveShelf,
            canSaveShelf ? null : "Only the owner or a manager can change a medicine's saved shelf price. This bill can still use the new rate.")
        {
            // The dialog's conversion needs the pack size to turn a per-strip rate back into a
            // per-tablet shelf price; without it, the permanent tick is refused rather than guessed.
            PerUnit = Packs.PerUnit(product?.BoxStrips ?? 0, product?.StripTablets ?? 0, line.Unit)
        };
        var window = new Area11.Desktop.Views.LinePricingWindow(editor)
        {
            Owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(candidate => candidate.IsActive)
                ?? Application.Current?.MainWindow,
            MaxHeight = Math.Max(1, SystemParameters.WorkArea.Height - 24),
            MaxWidth = Math.Max(1, SystemParameters.WorkArea.Width - 24)
        };
        window.ShowDialog();
        if (!editor.Accepted) return;

        // The counter's change always lands on THIS bill. The shelf price is a separate, deliberate
        // decision (checkbox OFF by default) and it is taken BEFORE the cart is touched, so a refused
        // shelf save never leaves the bill half-edited.
        if (editor.SavePermanentlyAccepted)
        {
            var saved = _services.Products.SetRetailPrice(_user, line.ProductId, editor.MasterPriceAfterPaisa);
            if (!saved.Ok)
            {
                SetStatus("The shelf price was not saved; this bill was not changed either. " + (saved.Error ?? string.Empty), true);
                return;
            }

            // Same value the Products page would show now: the next bill reads the new shelf price.
            line.MasterRetailPaisa = editor.MasterPriceAfterPaisa;
            SetStatus("Shelf price saved permanently: " + Money.Format(editor.MasterPriceAfterPaisa) + " per unit.", false);
        }

        line.PricingMode = editor.Mode;
        line.LineDiscountBasis = editor.Basis;
        line.LineDiscountPercent = editor.DiscountPercent;
        line.RateText = editor.Mode == "manual" ? Money.Edit(editor.RatePaisa) : Money.Edit(line.GuideRatePaisa);
        line.NotifyPricing();
        Recalculate();
    }

    /// <summary>
    /// The sentence under the search box (F-50). Empty for an exact search; a "did you mean" line
    /// when the list below is a guess, so no cashier ever reads a suggestion as an answer.
    /// </summary>
    public string SearchHint
    {
        get => _searchHint;
        private set => SetProperty(ref _searchHint, value);
    }

    /// <summary>True while the list below is a typo suggestion - the hint turns amber to say so.</summary>
    /// <summary>True while the search box has text - the × symbol is shown exactly then.</summary>
    public bool HasSearchText => SearchText.Length > 0;

    public bool IsSearchGuessing
    {
        get => _isSearchGuessing;
        private set => SetProperty(ref _isSearchGuessing, value);
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                OnPropertyChanged(nameof(HasSearchText));
                FilterProducts();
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
                OnPropertyChanged(nameof(PriceHint));
            }
        }
    }

    public string Unit
    {
        get => _unit;
        set
        {
            if (SetProperty(ref _unit, value))
            {
                OnPropertyChanged(nameof(PriceHint));
            }
        }
    }

    public string Quantity
    {
        get => _quantity;
        set => SetProperty(ref _quantity, value);
    }

    public Customer? SelectedCustomer
    {
        get => _selectedCustomer;
        set
        {
            if (SetProperty(ref _selectedCustomer, value))
            {
                // Points belong to the person, so a new customer starts with an empty box - otherwise
                // the second customer in the queue would pay with the first one's loyalty.
                RedeemPointsText = string.Empty;
                if (!_preservingCustomerSearchText) SetCustomerSearchText(string.Empty);
                OnPropertyChanged(nameof(CustomerHint));
                OnPropertyChanged(nameof(SelectedCustomerName));
                OnPropertyChanged(nameof(CanClearCustomer));
                OnPropertyChanged(nameof(CanRedeem));
                OnPropertyChanged(nameof(RedeemHint));
                Recalculate();
            }
        }
    }

    /// <summary>Type customer-name letters to filter the current customer list.</summary>
    public string CustomerSearchText
    {
        get => _customerSearchText;
        set
        {
            var text = value ?? string.Empty;
            if (!SetProperty(ref _customerSearchText, text)) return;
            if (!_settingCustomerSearchText && text.Trim().Length > 0 && SelectedCustomer is { Id: > 0 })
            {
                // Starting a new lookup clears the old buyer immediately; a sale cannot quietly stay
                // attached to the previous person's khata while the cashier is searching.
                _preservingCustomerSearchText = true;
                SelectedCustomer = Customers.FirstOrDefault(row => row.Id == 0);
                _preservingCustomerSearchText = false;
            }
            OnPropertyChanged(nameof(HasCustomerSearchText));
            RefreshCustomerSearchResults(open: !_settingCustomerSearchText);
        }
    }

    public bool IsCustomerSearchOpen
    {
        get => _isCustomerSearchOpen;
        private set
        {
            if (SetProperty(ref _isCustomerSearchOpen, value))
            {
                OnPropertyChanged(nameof(HasNoCustomerSearchMatches));
                OnPropertyChanged(nameof(CustomerSearchSummary));
            }
        }
    }

    public bool HasCustomerSearchText => CustomerSearchText.Length > 0;
    public bool HasNoCustomerSearchMatches => IsCustomerSearchOpen && CustomerSearchMatches.Count == 0;
    public bool CanClearCustomer => SelectedCustomer is { Id: > 0 };
    public string SelectedCustomerName => SelectedCustomer?.Name ?? "Walk-in customer";
    public string CustomerSearchSummary => CustomerSearchMatches.Count == 0
        ? "No matching customer. Try another name or phone number."
        : CustomerSearchMatches.Count == 1 ? "One matching customer." : $"{CustomerSearchMatches.Count} matching customers.";

    private void SetCustomerSearchText(string value)
    {
        _settingCustomerSearchText = true;
        try { CustomerSearchText = value; }
        finally { _settingCustomerSearchText = false; }
        IsCustomerSearchOpen = false;
    }

    private void RefreshCustomerSearchResults(bool open)
    {
        var term = CustomerSearchText.Trim();
        CustomerSearchMatches.Clear();
        if (term.Length > 0)
        {
            var matches = Customers
                .Where(customer => ContainsCustomerSearchText(customer.Name, term)
                    || ContainsCustomerSearchText(customer.Phone, term)
                    || ContainsCustomerSearchText(customer.Phone2, term))
                .OrderBy(customer => string.Equals(customer.Name.Trim(), term, StringComparison.OrdinalIgnoreCase) ? 0
                    : customer.Name.StartsWith(term, StringComparison.OrdinalIgnoreCase) ? 1 : 2)
                .ThenBy(customer => customer.Name, StringComparer.OrdinalIgnoreCase);
            foreach (var customer in matches) CustomerSearchMatches.Add(customer);
        }

        IsCustomerSearchOpen = open && term.Length > 0;
        OnPropertyChanged(nameof(HasNoCustomerSearchMatches));
        OnPropertyChanged(nameof(CustomerSearchSummary));
    }

    private static bool ContainsCustomerSearchText(string? value, string term) =>
        !string.IsNullOrWhiteSpace(value) && value.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;

    private void SelectCustomer(Customer? candidate)
    {
        var customer = candidate is null ? null : Customers.FirstOrDefault(row => row.Id == candidate.Id);
        if (customer is null)
        {
            SetStatus("That customer is no longer in the current list. Refresh the counter and search again.", true);
            return;
        }

        SelectedCustomer = customer;
        SetCustomerSearchText(string.Empty);
        SetStatus(customer.Id == 0 ? "Walk-in customer selected." : customer.Name + " selected for this bill.", false);
    }

    private void ClearCustomer()
    {
        SelectedCustomer = Customers.FirstOrDefault(row => row.Id == 0);
        SetCustomerSearchText(string.Empty);
        SetStatus("Walk-in customer selected; no customer khata will be used.", false);
    }

    /// <summary>
    /// On whose prescription this bill is being sold (F-44). Optional and reset with each bill, so a
    /// doctor never follows the next customer by accident.
    /// </summary>
    public Customer? SelectedDoctor
    {
        get => _selectedDoctor;
        set
        {
            if (SetProperty(ref _selectedDoctor, value))
            {
                if (!_preservingDoctorSearchText)
                    SetDoctorSearchText(value is { Id: > 0 } && IsDoctorContact(value) ? value.Name : string.Empty);
                OnPropertyChanged(nameof(HasSelectedDoctor));
                OnPropertyChanged(nameof(DoctorHint));
            }
        }
    }

    /// <summary>Typing here filters only saved Doctor-category contacts, with their phone and clinic visible.</summary>
    public string DoctorSearchText
    {
        get => _doctorSearchText;
        set
        {
            var text = value ?? string.Empty;
            if (!SetProperty(ref _doctorSearchText, text)) return;
            if (!_settingDoctorSearchText && SelectedDoctor is { Id: > 0 })
            {
                // Editing a selected name starts a new search; never keep posting the previous Doctor
                // while the visible text points at someone else.
                _preservingDoctorSearchText = true;
                SelectedDoctor = Doctors.FirstOrDefault(row => row.Id == 0);
                _preservingDoctorSearchText = false;
            }
            RefreshDoctorSearchResults(open: !_settingDoctorSearchText);
        }
    }

    public bool IsDoctorSearchOpen
    {
        get => _isDoctorSearchOpen;
        private set
        {
            if (SetProperty(ref _isDoctorSearchOpen, value))
            {
                OnPropertyChanged(nameof(HasNoDoctorSearchMatches));
                OnPropertyChanged(nameof(DoctorSearchSummary));
            }
        }
    }

    public bool HasSelectedDoctor => SelectedDoctor is { Id: > 0 };

    public bool HasNoDoctorSearchMatches => IsDoctorSearchOpen && DoctorSearchMatches.Count == 0;

    public bool CanAddDoctorFromSearch => CanAddCustomer && DoctorSearchText.Trim().Length >= 2;

    public bool IsDoctorPopupSearchOpen => IsAddingDoctor && NewCustomerName.Trim().Length > 0;

    public bool HasNoDoctorPopupSearchMatches => IsDoctorPopupSearchOpen && DoctorSearchMatches.Count == 0;

    public string DoctorSearchSummary => DoctorSearchMatches.Count == 0
        ? "No saved Doctor matches this search."
        : DoctorSearchMatches.Count == 1
            ? "One possible Doctor match. Check the phone and clinic/address before adding another."
            : DoctorSearchMatches.Count + " possible Doctor matches. Check phone and clinic/address before adding another.";

    public string DoctorHint => SelectedDoctor is { Id: > 0 }
        ? "Selected for this bill: " + SelectedDoctor.Name
        : "No prescription - most bills.";

    private void SetDoctorSearchText(string value)
    {
        _settingDoctorSearchText = true;
        try { DoctorSearchText = value; }
        finally { _settingDoctorSearchText = false; }
        IsDoctorSearchOpen = false;
    }

    private void RefreshDoctorSearchResults(bool open)
    {
        var popupSearch = IsAddingDoctor;
        var term = (popupSearch ? NewCustomerName : DoctorSearchText).Trim();
        DoctorSearchMatches.Clear();
        if (term.Length > 0)
        {
            var matches = Doctors
                .Where(IsDoctorContact)
                .Where(doctor => ContainsDoctorSearchText(doctor.Name, term)
                    || ContainsDoctorSearchText(doctor.Phone, term)
                    || ContainsDoctorSearchText(doctor.Phone2, term)
                    || ContainsDoctorSearchText(doctor.Address, term))
                .OrderBy(doctor => string.Equals(doctor.Name.Trim(), term, StringComparison.OrdinalIgnoreCase) ? 0
                    : doctor.Name.StartsWith(term, StringComparison.OrdinalIgnoreCase) ? 1 : 2)
                .ThenBy(doctor => doctor.Name, StringComparer.OrdinalIgnoreCase);
            foreach (var doctor in matches) DoctorSearchMatches.Add(doctor);
        }

        IsDoctorSearchOpen = !popupSearch && open && term.Length > 0;
        OnPropertyChanged(nameof(HasNoDoctorSearchMatches));
        OnPropertyChanged(nameof(IsDoctorPopupSearchOpen));
        OnPropertyChanged(nameof(HasNoDoctorPopupSearchMatches));
        OnPropertyChanged(nameof(DoctorSearchSummary));
        OnPropertyChanged(nameof(CanAddDoctorFromSearch));
        AddDoctorFromSearchCommand.RaiseCanExecuteChanged();
    }

    private static bool ContainsDoctorSearchText(string? value, string term) =>
        !string.IsNullOrWhiteSpace(value) && value.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;

    private static bool IsDoctorContact(Customer? customer) => customer is { Id: > 0, IsOwner: false }
        && string.Equals(customer.Category, "doctor", StringComparison.OrdinalIgnoreCase);

    public string DiscountPercent
    {
        get => _discountPercent;
        set
        {
            if (SetProperty(ref _discountPercent, value))
            {
                Recalculate();
            }
        }
    }

    public string PaymentMethod
    {
        get => _paymentMethod;
        set
        {
            // Keep a cleared/unknown value visible so Core can reject it; never turn it into cash.
            var next = value ?? string.Empty;
            var nextIsSplit = string.Equals(next, "split", StringComparison.OrdinalIgnoreCase);
            var wasSplit = IsSplit;
            var wasCash = IsCash;
            if (wasSplit && !nextIsSplit && HasSplitPaymentWork)
            {
                SetStatus("Undo or clear the staged split parts before changing this payment method.", true);
                RefreshPaymentMethodSelection();
                return;
            }
            if (nextIsSplit && !IsSplit && wasCash
                && !string.IsNullOrWhiteSpace(TenderedText)
                && !TryParsePaymentPaisa(TenderedText, out _))
            {
                SetStatus("Cash received must be a valid amount before changing to Split.", true);
                RefreshPaymentMethodSelection();
                return;
            }
            if (!SetProperty(ref _paymentMethod, next)) return;
            if (wasSplit && !nextIsSplit) ResetSplitPaymentState();

            if (nextIsSplit && _splitPaymentEntries.Count == 0
                && string.IsNullOrWhiteSpace(SplitPaymentAmountText))
            {
                _splitPaymentMethod = "cash";
                OnPropertyChanged(nameof(SplitPaymentMethod));
            }
            if (nextIsSplit && wasCash && TryParsePaymentPaisa(TenderedText, out var cashPaisa) && cashPaisa > 0)
            {
                _splitPaymentEntries.Add(new SalePaymentInput
                {
                    Method = "cash",
                    AmountPaisa = cashPaisa
                });
                TenderedText = string.Empty;
                NotifySplitPaymentsChanged();
            }

            OnPropertyChanged(nameof(IsCash));
            OnPropertyChanged(nameof(IsSplit));
            OnPropertyChanged(nameof(IsDirectOnline));
            OnPropertyChanged(nameof(IsCashOrSplit));
            OnPropertyChanged(nameof(IsOnlinePart));
            OnPropertyChanged(nameof(SplitCashReceivedText));
            OnPropertyChanged(nameof(SplitPaymentPartsText));
            OnPropertyChanged(nameof(SplitPaymentButtonText));
            ContinuePaymentCommand.RaiseCanExecuteChanged();
            if (IsSplit || IsDirectOnline) ShowCheckoutDetails = true;
            Recalculate();
        }
    }

    private bool HasSplitPaymentWork => _splitPaymentEntries.Count > 0
        || !string.IsNullOrWhiteSpace(SplitPaymentAmountText);

    private void RefreshPaymentMethodSelection() =>
        Application.Current?.Dispatcher.BeginInvoke(new Action(() => OnPropertyChanged(nameof(PaymentMethod))));

    public bool IsCash => string.Equals(PaymentMethod, "cash", StringComparison.OrdinalIgnoreCase);

    public bool IsDirectOnline => string.Equals(PaymentMethod, "online", StringComparison.OrdinalIgnoreCase);

    /// <summary>Part cash, part online or khata (Spec 13.3); Card is no longer a selectable tender.</summary>
    public bool IsSplit => string.Equals(PaymentMethod, "split", StringComparison.OrdinalIgnoreCase);

    public bool IsCashOrSplit => IsCash || IsSplit;

    /// <summary>The method for the next staged payment part; a method may be selected again later.</summary>
    public string SplitPaymentMethod
    {
        get => _splitPaymentMethod;
        set
        {
            var next = string.IsNullOrWhiteSpace(value) ? "cash" : value;
            if (!SplitPaymentMethods.Contains(next)) return;
            if (SetProperty(ref _splitPaymentMethod, next))
            {
                OnPropertyChanged(nameof(IsOnlinePart));
                OnPropertyChanged(nameof(SplitPaymentAmountLabel));
                OnPropertyChanged(nameof(SplitPaymentButtonText));
                Recalculate();
            }
        }
    }

    public string SplitPaymentAmountText
    {
        get => _splitPaymentAmountText;
        set
        {
            if (SetProperty(ref _splitPaymentAmountText, value)) Recalculate();
        }
    }

    public string SplitPaymentAmountLabel => string.Equals(SplitPaymentMethod, "cash", StringComparison.OrdinalIgnoreCase)
        ? "Cash received (Rs)"
        : string.Equals(SplitPaymentMethod, "online", StringComparison.OrdinalIgnoreCase)
            ? "Online amount (Rs)"
            : "Credit amount (Rs)";

    public string SplitPaymentEntryError => _splitPaymentEntryError;
    public bool HasSplitPaymentEntryError => _splitPaymentEntryError.Length > 0;
    public bool HasSplitPaymentEntries => _splitPaymentEntries.Count > 0;
    public long SplitPaymentRemainingPaisa => _splitPaymentRemainingPaisa;
    public string SplitPaymentButtonText => Cart.Count == 0
        ? "Add items first"
        : !HasSplitPaymentEntryError && _splitPaymentRemainingPaisa == 0
            ? "OK — Review bill"
            : "Next part";
    public string SplitPaymentBalanceText => Cart.Count == 0
        ? "Add items to see the balance."
        : _splitPaymentRemainingPaisa > 0
            ? "Balance remaining: " + Money.Format(_splitPaymentRemainingPaisa)
            : HasSplitPaymentEntryError
                ? "Correct this part before continuing."
                : "Covered — review the bill; any cash change is shown below.";
    public string SplitCashReceivedText => Money.Format(SplitCashTenderedPaisa(includeCurrent: true));
    public string SplitPaymentPartsText => DescribeSplitPaymentParts(includeCurrent: true);

    /// <summary>Which wallet the online part went through; only read when the part is online.</summary>
    public string OnlineTag
    {
        get => _onlineTag;
        set
        {
            if (SetProperty(ref _onlineTag, value))
            {
                SetStatus(string.IsNullOrWhiteSpace(value)
                    ? "Select an explicit wallet for this online part; no default wallet is used."
                    : "Online part will be recorded in " + value.Trim() + ".", false);
            }
        }
    }

    /// <summary>
    /// The wallet's transaction id, as the cashier reads it from the wallet's message (Part 3).
    /// Two ids go in joined ("600+400"). Typing is never refused, exactly as the owner asked - the
    /// warning appears below the field the moment the same id is typed twice.
    /// </summary>
    public string OnlineTxnRef
    {
        get => _onlineTxnRef;
        set
        {
            if (SetProperty(ref _onlineTxnRef, value))
            {
                OnPropertyChanged(nameof(OnlineTxnRefWarning));
                OnPropertyChanged(nameof(HasOnlineTxnRefWarning));
            }
        }
    }

    /// <summary>The one warning the owner named (Part 3): the same transaction id twice.</summary>
    public string OnlineTxnRefWarning
    {
        get
        {
            var reading = OnlineReference.Read(OnlineTxnRef);
            return reading.HasRepeat ? OnlineReference.RepeatedMessage(reading) : string.Empty;
        }
    }

    public bool HasOnlineTxnRefWarning => OnlineTxnRefWarning.Length > 0;

    public bool IsOnlinePart =>
        (IsSplit && string.Equals(SplitPaymentMethod, "online", StringComparison.OrdinalIgnoreCase))
        || string.Equals(PaymentMethod, "online", StringComparison.OrdinalIgnoreCase);

    private long SplitCashTenderedPaisa(bool includeCurrent)
    {
        var total = _splitPaymentEntries
            .Where(entry => string.Equals(entry.Method, "cash", StringComparison.OrdinalIgnoreCase))
            .Sum(entry => entry.AmountPaisa);
        if (includeCurrent && IsSplit
            && string.Equals(SplitPaymentMethod, "cash", StringComparison.OrdinalIgnoreCase)
            && TryParsePaymentPaisa(SplitPaymentAmountText, out var current) && current > 0)
        {
            total += current;
        }
        return total;
    }

    private static bool TryParsePaymentPaisa(string? text, out long paisa)
    {
        paisa = 0;
        if (!Money.TryParse(text, out var rupees) || rupees < 0 || rupees > long.MaxValue / 100m)
            return false;
        paisa = Money.ToPaisa(rupees);
        return true;
    }

    private string DescribeSplitPaymentParts(bool includeCurrent)
    {
        var totals = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase)
        {
            ["cash"] = 0,
            ["online"] = 0,
            ["credit"] = 0
        };
        foreach (var entry in _splitPaymentEntries)
        {
            if (totals.ContainsKey(entry.Method)) totals[entry.Method] += entry.AmountPaisa;
        }
        if (includeCurrent && IsSplit && TryParsePaymentPaisa(SplitPaymentAmountText, out var current) && current > 0)
            totals[SplitPaymentMethod] += current;

        var parts = new List<string>();
        if (totals["cash"] > 0) parts.Add("Cash received " + Money.Format(totals["cash"]));
        if (totals["online"] > 0) parts.Add("Online " + Money.Format(totals["online"]));
        if (totals["credit"] > 0) parts.Add("Credit " + Money.Format(totals["credit"]));
        return parts.Count == 0 ? "No payment parts entered yet." : "Entered: " + string.Join(" · ", parts);
    }

    private void UpdateSplitPaymentPreview(long remainingPaisa, string error)
    {
        if (_splitPaymentRemainingPaisa != remainingPaisa)
        {
            _splitPaymentRemainingPaisa = remainingPaisa;
            OnPropertyChanged(nameof(SplitPaymentRemainingPaisa));
            OnPropertyChanged(nameof(SplitPaymentBalanceText));
            OnPropertyChanged(nameof(SplitPaymentButtonText));
        }
        error ??= string.Empty;
        if (SetProperty(ref _splitPaymentEntryError, error))
        {
            OnPropertyChanged(nameof(SplitPaymentEntryError));
            OnPropertyChanged(nameof(HasSplitPaymentEntryError));
        }
        OnPropertyChanged(nameof(SplitPaymentBalanceText));
        OnPropertyChanged(nameof(SplitPaymentButtonText));
        OnPropertyChanged(nameof(SplitCashReceivedText));
        OnPropertyChanged(nameof(SplitPaymentPartsText));
    }

    private void NotifySplitPaymentsChanged()
    {
        OnPropertyChanged(nameof(HasSplitPaymentEntries));
        OnPropertyChanged(nameof(SplitPaymentPartsText));
        OnPropertyChanged(nameof(SplitCashReceivedText));
        OnPropertyChanged(nameof(SplitPaymentButtonText));
        UndoSplitPaymentCommand.RaiseCanExecuteChanged();
    }

    private static string NextSplitMethod(string current) =>
        current.ToLowerInvariant() switch
        {
            "cash" => "online",
            "online" => "credit",
            _ => "cash"
        };

    /// <summary>
    /// Auto or manual printing - the owner asked for this to be a setting, not a hard-coded
    /// behaviour (D-26). It is stored in `printer.autoPrint`, so the choice survives a restart and
    /// will appear on the Settings screen (F-17) without any further work.
    /// </summary>
    public bool AutoPrint
    {
        get => _autoPrint;
        set => SaveAutoPrintChoice(value);
    }

    // Enabled state describes the available choice, not a progress notification. The synchronous
    // entry guards also block reentrant binding/property callbacks until all notifications finish.
    public bool CanEditAutoPrint => _autoPrintEdit is not null && !_autoPrintNeedsReview;
    public string AutoPrintHint => _autoPrintHint;
    public bool HasAutoPrintHint => _autoPrintHint.Length > 0;

    private void LoadAutoPrintChoice(bool showStatus = false)
    {
        if (_savingAutoPrint || !_autoPrintAttempt.Ready) return;
        _savingAutoPrint = true;
        try
        {
            // This reads ONLY the print preference;never refresh/reselect/requote the cart.
            var access = CheckAutoPrintAccess();
            var loaded = access.Ok
                ? _services.Settings.LoadEditForm(_user, new[] { "printer.autoPrint" })
                : ServiceResult<SettingsEditForm>.Fail(access.Error ?? "Counter access is unavailable.");
            _autoPrintEdit = loaded.Ok ? loaded.Value : null;
            _autoPrintNeedsReview = _autoPrintEdit is null;
            _autoPrint = _autoPrintEdit?.GetBool("printer.autoPrint", true) ?? false;
            _autoPrintHint = _autoPrintEdit is null
                ? "Print choice could not be read. Automatic printing is off here; check access and press Refresh to retry. " + loaded.Error
                : showStatus
                    ? "Current print choice: " + (_autoPrint ? "Automatic printing is ON." : "Printing is manual (automatic printing is OFF).")
                    : string.Empty;
            NotifyAutoPrintChoice();
            if (_autoPrintEdit is null) SetStatus(_autoPrintHint, true);
            else if (showStatus) SetStatus(_autoPrintHint, false);
        }
        catch (Exception exception)
        {
            _services.Log.Error("Counter print choice read/notification failed.", exception);
            InvalidateAutoPrintChoice("Print choice could not be read. Automatic printing is off here; press Refresh to retry.");
        }
        finally { _savingAutoPrint = false; }
    }

    private void SaveAutoPrintChoice(bool wanted)
    {
        if (_savingAutoPrint || !_autoPrintAttempt.Ready) return;
        if (!CanEditAutoPrint || _autoPrintEdit is not { } form)
        { SetStatus("Use Refresh to read the current print choice before changing it.", true); return; }
        if (wanted == _autoPrint) return;
        if (!_autoPrintAttempt.TryBegin()) return;
        _savingAutoPrint = true;
        try
        {
            // Use the originally displayed baseline. Do not SetProperty or reload before the write.
            var access = CheckAutoPrintAccess();
            var saved = access.Ok ? _services.Settings.SaveEditForm(
                new Dictionary<string, object?> { ["printer.autoPrint"] = wanted }, _user, form) : new ServiceResult { Error = access.Error, NoCommitConfirmed = true };
            if (!saved.Ok)
            {
                _autoPrintAttempt.ObserveFailure(saved);
                if (!_autoPrintAttempt.Ready)
                    InvalidateAutoPrintChoice("Print choice needs verification. Automatic printing is off here; do not repeat the change. " + saved.Error);
                else
                {
                    _autoPrintNeedsReview = true; // Definite no-commit: keep the previous displayed/runtime choice.
                    _autoPrintHint = "Print choice was not changed here. The previous choice remains in use; press Refresh to review before retrying. " + saved.Error;
                    NotifyAutoPrintChoice();
                    SetStatus(_autoPrintHint, true);
                }
                return;
            }
            _autoPrintAttempt.AcknowledgeCommit();
            var receipt = saved.SettingsEdit;
            if (receipt is null || receipt.GetRaw("printer.autoPrint") != (wanted ? "true" : "false"))
                throw new InvalidOperationException("The saved print choice receipt is missing or mismatched.");
            _autoPrintEdit = receipt;
            _autoPrint = wanted;
            _autoPrintNeedsReview = false;
            _autoPrintHint = string.Empty;
            NotifyAutoPrintChoice();
            SetStatus(wanted ? "SAVED. The receipt will print automatically after each sale." : "SAVED. Printing is manual now.", false);
            if (!ReferenceEquals(_autoPrintEdit, receipt) || _autoPrint != wanted || _autoPrintNeedsReview || _autoPrintHint.Length != 0)
                throw new InvalidOperationException("The saved print choice handoff was not retained.");
            _autoPrintAttempt.CompleteReset();
        }
        catch (Exception exception)
        {
            _autoPrintAttempt.ObserveException();
            _services.Log.Error("Counter print choice save/handoff failed.", exception);
            InvalidateAutoPrintChoice(_autoPrintAttempt.WasAcknowledged
                ? "SAVED. Print choice stored, but this counter could not refresh it. Automatic printing is off here; verify before reopening and do not repeat the change."
                : "Print choice is unconfirmed. Automatic printing is off here; verify before reopening or retrying.");
        }
        finally { _savingAutoPrint = false; }
    }

    private ServiceResult CheckAutoPrintAccess() => _services.CheckInteractiveSession()
        ? _services.Sales.CheckPostingAccess(_user)
        : ServiceResult.Fail("Sign in again before changing the print choice.");

    private void NotifyAutoPrintChoice()
    {
        OnPropertyChanged(nameof(AutoPrint)); OnPropertyChanged(nameof(CanEditAutoPrint));
        OnPropertyChanged(nameof(AutoPrintHint)); OnPropertyChanged(nameof(HasAutoPrintHint));
    }

    private void InvalidateAutoPrintChoice(string message)
    {
        // Only this preference is invalidated. Cart/payment/draft/posting state and manual Reprint stay untouched.
        _autoPrint = false;
        _autoPrintEdit = null;
        _autoPrintNeedsReview = true;
        _autoPrintHint = message;
        try { NotifyAutoPrintChoice(); SetStatus(message, true); }
        catch (Exception exception) { _services.Log.Error("Counter print choice failure notification did not finish.", exception); }
    }

    public string TenderedText
    {
        get => _tenderedText;
        set
        {
            if (SetProperty(ref _tenderedText, value))
            {
                Recalculate();
            }
        }
    }

    public string SubtotalText
    {
        get => _subtotalText;
        private set => SetProperty(ref _subtotalText, value);
    }

    /// <summary>
    /// What the cart gave away by typing rates BELOW the shelf price, e.g. "−Rs 50".
    ///
    /// This is deliberately kept apart from the bill's Discount cell: a typed-down rate lowers the
    /// line's own price (it is not a bill discount, and the books must not call it one), but if the
    /// two cells disagreed on screen the counter would look wrong - Discount 0 beside a line reading
    /// −50. So the bill states the shelf reduction separately and honestly. Empty when nothing was
    /// typed down, so ordinary bills look exactly as they did.
    /// </summary>
    public string ShelfReductionText
    {
        get => _shelfReductionText;
        private set
        {
            if (SetProperty(ref _shelfReductionText, value))
            {
                OnPropertyChanged(nameof(HasShelfReduction));
            }
        }
    }

    public bool HasShelfReduction => !string.IsNullOrEmpty(_shelfReductionText);

    public string DiscountText
    {
        get => _discountText;
        private set => SetProperty(ref _discountText, value);
    }

    public string TotalText
    {
        get => _totalText;
        private set => SetProperty(ref _totalText, value);
    }

    public string ChangeText
    {
        get => _changeText;
        private set => SetProperty(ref _changeText, value);
    }

    /// <summary>How much of a split bill is allocated to cash.</summary>
    public string CashPartText
    {
        get => _cashPartText;
        private set => SetProperty(ref _cashPartText, value);
    }

    /// <summary>How much of a split bill is allocated to online payment.</summary>
    public string OnlinePartText
    {
        get => _onlinePartText;
        private set => SetProperty(ref _onlinePartText, value);
    }

    /// <summary>How much of a split bill goes on the customer's khata.</summary>
    public string CreditPartText
    {
        get => _creditPartText;
        private set => SetProperty(ref _creditPartText, value);
    }

    private bool _heldLoadSucceeded;
    public string HeldCartsCaption => !_heldLoadSucceeded
        ? "Parked carts are not loaded. Refresh with current Counter access."
        : HeldCarts.Count == 0
        ? "No parked carts. Parked carts survive a restart."
        : $"{HeldCarts.Count} parked cart(s) - press 'Bring back' to serve that customer again.";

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

    public string LastBill
    {
        get => _lastBill;
        private set => SetProperty(ref _lastBill, value);
    }

    /// <summary>
    /// Quick creation at the counter (F-11, D-50). A customer walks in with no khata in the shop and
    /// still wants the bill on credit: without this card the cashier has to abandon the cart, open
    /// Customers, add the person and start again - and on a busy evening the bill goes through as
    /// walk-in cash instead. The rules are PartnerService's, the same ones the Customers page uses.
    /// </summary>
    public bool IsAddingCustomer
    {
        get => _isAddingCustomer;
        private set => SetProperty(ref _isAddingCustomer, value);
    }

    public bool IsAddingDoctor
    {
        get => _isAddingDoctor;
        private set
        {
            if (SetProperty(ref _isAddingDoctor, value))
            {
                OnPropertyChanged(nameof(NewCustomerPrompt));
                OnPropertyChanged(nameof(NewCustomerSaveLabel));
                OnPropertyChanged(nameof(IsDoctorPopupSearchOpen));
                OnPropertyChanged(nameof(HasNoDoctorPopupSearchMatches));
                RefreshDoctorSearchResults(open: false);
            }
        }
    }

    public string NewCustomerPrompt => IsAddingDoctor
        ? "The cart stays as it is. Search matches appear below the name. The Doctor is only prescription attribution; the buyer and loyalty points owner do not change."
        : "The cart stays as it is. Only the customer on the bill changes.";

    public string NewCustomerSaveLabel => IsAddingDoctor ? "Save doctor" : "Save customer";

    public string NewCustomerName
    {
        get => _newCustomerName;
        set
        {
            if (SetProperty(ref _newCustomerName, value ?? string.Empty) && IsAddingDoctor)
            {
                OnPropertyChanged(nameof(IsDoctorPopupSearchOpen));
                OnPropertyChanged(nameof(HasNoDoctorPopupSearchMatches));
                RefreshDoctorSearchResults(open: false);
            }
        }
    }

    public string NewCustomerPhone
    {
        get => _newCustomerPhone;
        set => SetProperty(ref _newCustomerPhone, value ?? string.Empty);
    }

    public string NewCustomerAddress
    {
        get => _newCustomerAddress;
        set => SetProperty(ref _newCustomerAddress, value ?? string.Empty);
    }

    /// <summary>Only a person who may see the khata book may add a name to it.</summary>
    public bool CanAddCustomer => _services.Permissions.Can(_user, Modules.Customers);

    /// <summary>Only the signed-in owner sees the explicit owner-khata action.</summary>
    public bool IsOwner => _user.IsOwner;

    public string CustomerHint => SelectedCustomer is null || SelectedCustomer.Id == 0
        ? "Cash customer"
        : $"{SelectedCustomer.Category} · balance {Money.Format(SelectedCustomer.BalancePaisa)}";

    /// <summary>
    /// True when the points box is worth showing: loyalty is switched on in Settings and **this**
    /// customer has points. A walk-in customer has no khata and therefore no points.
    /// </summary>
    public bool CanRedeem => _services.Settings.GetBool("loyalty.enabled", false)
        && SelectedCustomer is { Id: > 0, LoyaltyPoints: > 0 };

    public string RedeemHint => CanRedeem && SelectedCustomer is not null
        ? SelectedCustomer.LoyaltyPoints + " point(s) available = "
          + Loyalty.ValueText(SelectedCustomer.LoyaltyPoints) + " off this bill"
        : string.Empty;

    /// <summary>How many points the cashier wants to spend; the Core caps it (never refuses).</summary>
    public string RedeemPointsText
    {
        get => _redeemPointsText;
        set
        {
            if (SetProperty(ref _redeemPointsText, value))
            {
                Recalculate();
            }
        }
    }

    /// <summary>"Points used -Rs 5" once the bill knows how many were really accepted.</summary>
    public string PointsUsedText
    {
        get => _pointsUsedText;
        private set => SetProperty(ref _pointsUsedText, value);
    }

    public bool HasPointsUsed
    {
        get => _hasPointsUsed;
        private set => SetProperty(ref _hasPointsUsed, value);
    }

    public string PriceHint
    {
        get
        {
            if (SelectedProduct is null)
            {
                return "Pick a medicine";
            }

            var units = SelectedProduct.QuantityPerSelectedUnit(Unit);
            var price = SelectedProduct.RetailPaisa * units;
            return $"{Unit}: {Money.Format(Calc.Round(price))}";
        }
    }

    private void RefreshCounter()
    {
        if (!EnsureCounterAccess()) return;
        LoadLookups();
        LoadAutoPrintChoice();
    }

    private void LoadLookups()
    {
        var previousOwner = SelectedCustomer is { IsOwner: true } selectedOwner ? selectedOwner : null;
        var restoreOwnerId = previousOwner?.Id ?? (_restoreCustomerWasOwner ? _restoreCustomerId : 0);
        _lastLookupsSucceeded = false;
        var products = _services.Products.Search(_user, purpose: ProductReadPurpose.Counter);
        _catalog.Clear();
        if (products.Ok && products.Value is not null)
        {
            foreach (var product in products.Value)
            {
                product.PhotoPath = ResolvePhotoPath(product);
            }
            _catalog.AddRange(products.Value);
        }

        RefreshUnitRules();
        LoadBarcodeMap();

        // The wallets the shop has actually used, added to the three names the owner's examples
        // use. A read-only hint list, so a new wallet appears on a till that was already open.
        foreach (var tag in _services.Sales.KnownOnlineTags())
        {
            if (OnlineTags.All(name => !string.Equals(name, tag, StringComparison.OrdinalIgnoreCase)))
            {
                OnlineTags.Add(tag);
            }
        }

        var customers = _services.Partners.GetCustomers(actor: _user);
        Customers.Clear();
        Customers.Add(new Customer { Id = 0, Name = "Walk-in customer", Category = "normal" });
        if (customers.Ok && customers.Value is not null)
        {
            foreach (var customer in customers.Value)
            {
                Customers.Add(customer);
            }
        }

        var ownerLookupSucceeded = true;
        Customer? ownerToRestore = null;
        if (restoreOwnerId > 0)
        {
            var owner = _services.Partners.GetOwnerCustomer(_user);
            if (owner.Ok && owner.Value is { } currentOwner && currentOwner.Id == restoreOwnerId)
            {
                ownerToRestore = currentOwner;
            }
            else if (previousOwner is not null && previousOwner.Id == restoreOwnerId)
            {
                // Keep the explicit target instead of silently switching to walk-in on a failed refresh.
                ownerToRestore = previousOwner;
                ownerLookupSucceeded = false;
            }
            else
            {
                ownerLookupSucceeded = false;
            }

            if (ownerToRestore is not null && Customers.All(row => row.Id != ownerToRestore.Id))
                Customers.Add(ownerToRestore);
        }

        SelectedCustomer = ownerToRestore ?? Customers[0];

        // The doctors come from the same customer list - one phone book, one rate tier (Spec 17.1).
        Doctors.Clear();
        Doctors.Add(new Customer { Id = 0, Name = "(no prescription)", Category = "normal" });

        foreach (var customer in Customers)
        {
            if (string.Equals(customer.Category, "doctor", StringComparison.OrdinalIgnoreCase))
            {
                Doctors.Add(customer);
            }
        }

        SelectedDoctor = Doctors[0];

        FilterProducts();
        CheckDrawer();
        Recalculate();
        _lastLookupsSucceeded = products.Ok && products.Value is not null
            && customers.Ok && customers.Value is not null && _lastBarcodeLoadSucceeded;
        _lastLookupsSucceeded = _lastLookupsSucceeded && ownerLookupSucceeded;
    }

    /// <summary>
    /// Reads whether a bill is possible. Called on every refresh, at the start of every bill and
    /// after every sign-out, so the card comes and goes with the real state rather than with a flag
    /// somebody has to remember (v0.35.0, D-92).
    /// </summary>
    private void CheckDrawer()
    {
        var state = _services.Shifts.DrawerState(_user);
        ShiftClosed = !state.Ok || !state.Value;
        _handoverNote = SessionHandover.Read(_services.Settings);

        // Roman point 1, second half (answer 4A): a drawer somebody walked away from is not this
        // person's drawer. The sentence names the door - the Shift (galla) page - so the counter is
        // never a dead end while the owner's rule keeps the shop honest.
        var leftOpen = _services.Shifts.OpenDrawerForAnyone();

        BlockedText = !state.Ok ? (state.Error ?? "Drawer state is unknown. Refresh before making a bill.")
            : leftOpen is not null && leftOpen.Open is { } drawer && drawer.UserId != _user.Id
            ? "The drawer was left open by " + leftOpen.OwnerName + " (" + leftOpen.ExpectedLabel +
              " expected). Count it and take it over on the Shift (galla) page - then the bill can be made."
            : _handoverNote.Length > 0
            ? _handoverNote
            : "The drawer (galla) is closed, so no bill can be made. Count the opening cash on the Shift " +
              "(galla) page and open the drawer - the counter works again the moment it is open.";

        OnPropertyChanged(nameof(IsBlocked));
    }

    private void ClearSearch()
    {
        // Empty text already clears the panel through FilterProducts; the guard only avoids a
        // redundant pass when the box is already empty.
        if (SearchText.Length > 0)
        {
            SearchText = string.Empty;
        }
    }

    private void FilterProducts()
    {
        var query = PackagingPolicy.ParseCounterSearch(SearchText);
        var term = query.Term;
        Products.Clear();
        // A truly empty box stays closed; a space or dot is an intentional all-products marker.
        if (!query.IsActive)
        {
            SelectedProduct = null;
            SearchHint = string.Empty;
            IsSearchGuessing = false;
            IsSearchResultsOpen = false;
            OnPropertyChanged(nameof(EmptyHint));
            return;
        }

        IsSearchResultsOpen = true;
        var shown = new List<Product>();

        foreach (var product in _catalog)
        {
            _codesByProduct.TryGetValue(product.Id, out var codes);
            if (PackagingPolicy.Matches(product, term, codes))
            {
                shown.Add(product);
            }
        }

        // F-50: nothing spells like that, so show the neighbourhood - and say so. A suggestion only
        // reaches the cart by a second, human press of "Add to cart"; Enter stays a barcode, never a guess.
        if (shown.Count == 0 && Fuzzy.Words(term).Length > 0)
        {
            var close = Fuzzy.Rank(term, _catalog, product => product.Name, product => product.Generic,
                limit: 12);

            foreach (var hit in close)
            {
                shown.Add(hit.Item);
            }

            SearchHint = close.Count == 0
                ? "No medicine is spelt like \"" + term + "\", and nothing close is on the shelf."
                : Fuzzy.SuggestionLabel(term, close[0].Item.Name);

            IsSearchGuessing = close.Count > 0;
        }
        else
        {
            SearchHint = string.Empty;
            IsSearchGuessing = false;
        }

        foreach (var product in shown)
        {
            Products.Add(product);
        }

        RefreshGridMargins();
        if (SelectedProduct is null || !Products.Contains(SelectedProduct))
        {
            SelectedProduct = Products.FirstOrDefault();
        }
        if (Products.Count == 0 && SearchHint.Length == 0)
        {
            SearchHint = "No matching medicine. Check the name or pack.";
        }
        OnPropertyChanged(nameof(EmptyHint));
    }

    /// <summary>
    /// A USB scanner types the code and presses Enter (R-09) - this is the Enter. The barcode says
    /// which pack was scanned, so a box code adds a box and a strip code adds a strip; the cashier
    /// does not have to remember which button to press after the beep.
    /// </summary>
    private void ScanBarcode()
    {
        if (!EnsureCounterAccess()) return;
        var code = PackagingPolicy.ParseCounterSearch(SearchText).Term;

        if (code.Length == 0)
        {
            return;
        }

        var found = _services.Barcodes.Find(_user, code);

        if (!found.Ok || found.Value is null)
        {
            SetStatus(found.Error ?? "That barcode is not in the shop.", true);
            return;
        }

        var match = found.Value;
        var product = _catalog.FirstOrDefault(item => item.Id == match.ProductId);

        if (product is null)
        {
            SetStatus("The medicine of this barcode is not in the active list any more.", true);
            return;
        }

        // Clearing the search first re-filters the list; setting the product after it stops the
        // filter from selecting somebody else at the last moment.
        SearchText = string.Empty;
        SelectedProduct = product;
        Unit = match.Pack is BarcodePack.Box or BarcodePack.Strip ? match.Pack : "unit";
        Quantity = "1";

        // AddToCart keeps its own success/refusal status; a failed add is never called added.
        AddToCart();
    }

    /// <summary>All live codes once, so the filter and the scan never disagree.</summary>
    private void LoadBarcodeMap()
    {
        _lastBarcodeLoadSucceeded = false;
        _codesByProduct.Clear();

        var all = _services.Barcodes.All(_user);

        if (!all.Ok || all.Value is null)
        {
            return;
        }

        foreach (var match in all.Value)
        {
            if (!_codesByProduct.TryGetValue(match.ProductId, out var codes))
            {
                codes = new List<string>();
                _codesByProduct[match.ProductId] = codes;
            }

            codes.Add(match.Barcode);
        }
        _lastBarcodeLoadSucceeded = true;
    }

    private string? ResolvePhotoPath(Product product) =>
        // Portion 17: the one formula lives on the service; this page only points at it.
        _services.Photos.CoverPath(product.PhotoFileName);

    private void OpenProductPhoto(int productId)
    {
        var product = _catalog.FirstOrDefault(row => row.Id == productId);
        if (product is null)
        {
            SetStatus("That medicine is no longer in the active catalog. Refresh and try again.", true);
            return;
        }
        PhotoWindow.Show(_services, _user, PhotoEntity.Product, product.Id, product.Name);
        LoadLookups();
    }

    private void OpenProductDetail(int productId)
    {
        if (!EnsureCounterAccess()) return;
        if (productId <= 0 || _catalog.All(row => row.Id != productId))
        {
            SetStatus("That medicine is no longer in the active catalog. Refresh and try again.", true);
            return;
        }
        // The counter has its own read permission. Do not accidentally require the Products
        // module just because the shared detail window also serves the stock page.
        ProductDetailDoor.Show(_services, _user, productId, ProductReadPurpose.Counter);
    }

    /// <summary>
    /// A cart always starts with the ordinary retail rate. An edited rate is passed to Core as the
    /// existing integer-paisa override; leaving it equal to retail keeps the VIP/Doctor choice open.
    /// </summary>
    private PosCartLine NewCartLine(int productId, string name, string unit, double quantity, long savedRate,
        string mode = "normal", string basis = "profit", decimal percent = 0, int? binId = null)
    {
        var product = _catalog.FirstOrDefault(item => item.Id == productId);
        var guideRate = product is null ? 0 : Calc.Round(product.RetailPaisa * product.QuantityPerSelectedUnit(unit));
        var rate = savedRate > 0 ? savedRate : guideRate;
        var line = new PosCartLine
        {
            ProductId = productId,
            Name = name,
            Unit = unit,
            Quantity = quantity,
            GuideRatePaisa = guideRate,
            // The shelf price at the moment of the add: the line's "original" for ever after.
            // A restored parked line whose product has since left the catalogue keeps the rate the
            // parking itself stored, so Original is never a misleading zero.
            SavedRatePaisa = guideRate > 0 ? guideRate : savedRate,
            // The medicine's own stored retail rate, unit multipliers excluded: the number the
            // Products page would show, and the only one a permanent save may write.
            MasterRetailPaisa = product?.RetailPaisa ?? 0,
            PricingMode = savedRate > 0 && mode == "normal" ? "manual" : mode,
            LineDiscountBasis = basis,
            LineDiscountPercent = percent,
            QuantityEditor = Qty.Edit(quantity),
            RateText = Money.Edit(rate),
            RateChanged = Recalculate
        };
        LoadLocationChoices(line, binId);
        return line;
    }

    private void LoadLocationChoices(PosCartLine line, int? selectedBinId)
    {
        var result = _services.Products.GetLocationChoices(_user, ProductReadPurpose.Counter, line.ProductId);
        var data = result.Ok ? result.Value : new ProductLocationEditorData { ProductId = line.ProductId };
        var options = LocationChoiceOptions.Build(data, currentLocationsOnly: true, selectedBinId);
        line.LocationChoices.Clear();
        foreach (var option in options) line.LocationChoices.Add(option);
        line.SelectedLocation = line.LocationChoices.FirstOrDefault(option => option.BinId == selectedBinId)
            ?? line.LocationChoices.First();
    }

    private static long RateOverride(PosCartLine line)
    {
        if (!Money.TryParse(line.RateText, out var rupees))
        {
            return 0;
        }

        return line.PricingMode == "manual" ? Money.ToPaisa(rupees) : 0;
    }

    private bool RatesAreValid()
    {
        foreach (var line in Cart)
        {
            if (!Money.TryParse(line.RateText, out var rupees) || Money.ToPaisa(rupees) <= 0)
            {
                SetStatus($"{line.Name}: selling rate must be a number above zero.", true);
                return false;
            }

        }

        return true;
    }

    private void AddToCart()
    {
        if (!EnsureCounterAccess()) return;
        if (IsBlocked)
        {
            SetStatus("No bill can be made until the drawer is opened - see the card above.", true);
            return;
        }

        if (SelectedProduct is null)
        {
            SetStatus("Pick a medicine first.", true);
            return;
        }

        if (!Qty.TryParse(Quantity, out var quantity) || quantity <= 0)
        {
            SetStatus("Quantity must be greater than zero.", true);
            return;
        }

            var existing = Cart.FirstOrDefault(line => line.ProductId == SelectedProduct.Id && line.Unit == Unit
                && line.PricingMode == "normal" && line.BinId is null);
        if (existing is not null)
        {
            existing.Quantity += quantity;
            existing.QuantityEditor = Qty.Edit(existing.Quantity);
            Recalculate();
        }
        else
        {
            Cart.Add(NewCartLine(SelectedProduct.Id, SelectedProduct.Name, Unit, quantity, 0));
        }

        var addedName = SelectedProduct.Name;
        Quantity = "1";
        SearchText = string.Empty;
        SelectedProduct = null;
        IsSearchResultsOpen = false;
        SetStatus($"{addedName} added.", false);
        Recalculate();
    }

    /// <summary>
    /// Removes only the row passed by the cart selection. Null/stale selections never fall back
    /// to another line. This edits the unposted cart only; saved drafts and stock stay untouched.
    /// </summary>
    private void RemoveSelected(PosCartLine? line)
    {
        if (_isCompletingSale || !EnsureCounterAccess() || IsBlocked) return;
        if (line is null || !Cart.Contains(line))
        {
            SetStatus("Select a cart row to remove.", true);
            return;
        }

        Cart.Remove(line);
        Recalculate();
    }

    private void ClearCart()
    {
        if (_isCompletingSale) return;
        if ((_openDraftId > 0 || _draftSaveNeedsVerification || _parkedCartNeedsReset) && MessageBox.Show(
                "Leave saved work on disk and clear only the counter? Unsaved edits will be lost. Verify shared Drafts and parked carts before starting another copy.",
                "Keep saved draft", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        _availabilityWarningShown = false;
        Cart.Clear();
        TenderedText = string.Empty;
        ResetSplitPaymentState();
        _appliedExtraDiscount = 0;
        ExtraDiscountEntry = "0";
        DiscountPercent = "0";
        ResetBillBasis();
        _openDraftId = 0;
        _openDraftVersion = null;
        _savedDraftNotes = null;
        OnPropertyChanged(nameof(HasOpenDraft));
        DocEditor.LoadNew();
        SetStatus("Cart cleared.", false);
        Recalculate();
        _committedCartNeedsReset = false;
        _draftReconstructionFailed = false;
        _draftSaveNeedsVerification = false;
        _parkedCartNeedsReset = false;
        _holdOutcomeUnknown = false;
    }

    private void ContinuePayment()
    {
        if (IsBlocked)
        {
            SetStatus("The counter is blocked. Open the drawer or refresh access before reviewing this payment.", true);
            return;
        }
        if (Cart.Count == 0)
        {
            SetStatus("The cart is empty. Add a medicine before continuing to sale review.", true);
            return;
        }

        if (IsSplit)
        {
            ContinueSplitPayment();
            return;
        }

        if (IsDirectOnline && string.IsNullOrWhiteSpace(OnlineTag))
        {
            SetStatus("Select an explicit wallet before reviewing an online sale; no default wallet is used.", true);
            return;
        }
        var paymentSummary = "full online via " + OnlineTag;
        SetStatus($"Review payment: {paymentSummary}. Total {TotalText}. Choose Complete sale (F4) to post; Next does not save the bill.", false);
        PaymentReviewRequested?.Invoke();
    }

    private void ContinueSplitPayment()
    {
        if (HasSplitPaymentEntryError)
        {
            SetStatus(SplitPaymentEntryError, true);
            return;
        }

        var hasPendingAmount = TryParsePaymentPaisa(SplitPaymentAmountText, out var amountPaisa)
            && amountPaisa > 0;
        var method = SplitPaymentMethod;
        if (string.Equals(method, "online", StringComparison.OrdinalIgnoreCase)
            && string.IsNullOrWhiteSpace(OnlineTag))
        {
            SetStatus("Select an explicit wallet for this online part; no default wallet is used.", true);
            return;
        }
        if (hasPendingAmount)
        {
            _splitPaymentEntries.Add(new SalePaymentInput
            {
                Method = method,
                AmountPaisa = amountPaisa,
                Tag = string.Equals(method, "online", StringComparison.OrdinalIgnoreCase) ? OnlineTag : null,
                TransactionRef = string.Equals(method, "online", StringComparison.OrdinalIgnoreCase)
                    ? OnlineTxnRef
                    : null
            });
            if (string.Equals(method, "online", StringComparison.OrdinalIgnoreCase))
                OnlineTxnRef = string.Empty;
            NotifySplitPaymentsChanged();
        }

        SplitPaymentAmountText = string.Empty;
        if (_splitPaymentRemainingPaisa == 0 && !HasSplitPaymentEntryError)
        {
            SetStatus("Payment covered. Review the bill; Complete sale (F4) is the explicit posting action. This step did not save the sale.", false);
            PaymentReviewRequested?.Invoke();
            return;
        }

        var nextMethod = NextSplitMethod(method);
        SplitPaymentMethod = nextMethod;
        SetStatus(hasPendingAmount
            ? $"Balance remaining: {Money.Format(_splitPaymentRemainingPaisa)}. Enter the next {nextMethod} part; nothing has been posted."
            : $"No amount added. Balance remaining: {Money.Format(_splitPaymentRemainingPaisa)}. Choose a method and enter the next part.", false);
    }

    private void UndoLastSplitPayment()
    {
        if (_splitPaymentEntries.Count == 0)
        {
            SetStatus("There is no staged payment part to undo.", true);
            return;
        }

        var removed = _splitPaymentEntries[^1];
        _splitPaymentEntries.RemoveAt(_splitPaymentEntries.Count - 1);
        NotifySplitPaymentsChanged();
        Recalculate();
        SetStatus("Last " + removed.Method + " part removed from this bill; nothing was posted.", false);
    }

    private void ClearSplitPayments()
    {
        if (!HasSplitPaymentWork)
        {
            SetStatus("There are no staged payment parts to clear.", false);
            return;
        }
        if (MessageBox.Show("Clear all staged payment parts for this bill? The sale is not posted.",
                "Clear split payment", MessageBoxButton.YesNo, MessageBoxImage.Warning,
                MessageBoxResult.No) != MessageBoxResult.Yes) return;

        ResetSplitPaymentState();
        Recalculate();
        SetStatus("Staged payment parts cleared. The bill remains open.", false);
    }

    private void ResetSplitPaymentState()
    {
        _splitPaymentEntries.Clear();
        _splitPaymentAmountText = string.Empty;
        _splitPaymentMethod = "cash";
        _splitPaymentRemainingPaisa = 0;
        _splitPaymentEntryError = string.Empty;
        if (_onlineTxnRef.Length > 0)
        {
            _onlineTxnRef = string.Empty;
            OnPropertyChanged(nameof(OnlineTxnRef));
            OnPropertyChanged(nameof(OnlineTxnRefWarning));
            OnPropertyChanged(nameof(HasOnlineTxnRefWarning));
        }
        OnPropertyChanged(nameof(SplitPaymentAmountText));
        OnPropertyChanged(nameof(SplitPaymentMethod));
        OnPropertyChanged(nameof(SplitPaymentAmountLabel));
        OnPropertyChanged(nameof(SplitPaymentRemainingPaisa));
        OnPropertyChanged(nameof(SplitPaymentEntryError));
        OnPropertyChanged(nameof(HasSplitPaymentEntryError));
        OnPropertyChanged(nameof(SplitPaymentBalanceText));
        OnPropertyChanged(nameof(SplitPaymentButtonText));
        NotifySplitPaymentsChanged();
    }

    private void RestoreSplitPaymentEntries(SaleInput input)
    {
        var rows = input.Payments ?? new List<SalePaymentInput>();
        foreach (var entry in rows.Where(entry =>
                     !string.Equals(entry.Method, "cash", StringComparison.OrdinalIgnoreCase)))
        {
            _splitPaymentEntries.Add(new SalePaymentInput
            {
                Method = entry.Method,
                AmountPaisa = entry.AmountPaisa,
                Tag = entry.Tag,
                TransactionRef = entry.TransactionRef
            });
        }

        var cashRows = rows
            .Where(entry => string.Equals(entry.Method, "cash", StringComparison.OrdinalIgnoreCase))
            .Sum(entry => entry.AmountPaisa);
        var cashTendered = input.TenderedPaisa;
        if (input.PaymentPlanIsExplicit)
        {
            // New staged drafts store cash in TenderedPaisa. The max also repairs an explicit draft
            // from an older counter build that serialized a cash row instead.
            cashTendered = Math.Max(cashTendered, cashRows);
        }
        else
        {
            // Legacy split drafts assumed the uncovered balance was cash. Preserve that exact plan
            // when reopening, without applying that fallback to new staged payments.
            var legacyQuote = _services.Sales.Quote(input, _user);
            if (cashTendered <= 0 && legacyQuote.Ok && legacyQuote.Value is not null)
                cashTendered = legacyQuote.Value.CashPartPaisa;
        }
        if (cashTendered != 0)
            _splitPaymentEntries.Add(new SalePaymentInput { Method = "cash", AmountPaisa = cashTendered });

        NotifySplitPaymentsChanged();
    }

    private void CompleteSale()
    {
        // The guard covers special-rate dialogs, printing and the success modal as well as save.
        if (_isCompletingSale) return;
        _isCompletingSale = true;
        try
        {
            CompleteSaleOnce();
        }
        finally
        {
            _isCompletingSale = false;
        }
    }

    private void CompleteSaleOnce()
    {
        if (RefuseCommittedCart()) return;
        var access = _services.Sales.CheckPostingAccess(_user);
        if (!access.Ok)
        {
            SetStatus(access.Error ?? "Current Counter access is required.", true);
            return;
        }
        // Asked again here even though the page shows a card: the drawer can be closed from another
        // window while this cart is open, and the bill is the last place it may be discovered.
        CheckDrawer();

        if (IsBlocked)
        {
            SetStatus("No bill can be made until the drawer is opened - see the card above.", true);
            return;
        }

        if (Cart.Count == 0)
        {
            SetStatus("The cart is empty.", true);
            return;
        }

        if (!RatesAreValid())
        {
            return;
        }

        if (IsSplit)
        {
            if (HasSplitPaymentEntryError)
            {
                SetStatus(SplitPaymentEntryError, true);
                return;
            }
            if (_splitPaymentRemainingPaisa > 0)
            {
                SetStatus("Payment is short by " + Money.Format(_splitPaymentRemainingPaisa)
                    + ". Add another part before completing the sale.", true);
                ShowCheckoutDetails = true;
                return;
            }
        }
        else if (IsCash && !Money.TryParse(TenderedText, out _))
        {
            SetStatus("Cash received must be a number.", true);
            CashReceivedRequested?.Invoke();
            return;
        }
        else if (IsCash && Money.TryParse(TenderedText, out var tendered) && tendered <= 0)
        {
            const string message = "Cash received is not entered. It is treated as Rs 0; enter the amount before completing the sale. If no cash was received, choose Credit or Split instead.";
            SetStatus(message, true);
            MessageBox.Show(message, "Cash received required", MessageBoxButton.OK, MessageBoxImage.Warning);
            CashReceivedRequested?.Invoke();
            return;
        }

        if (!RequireAppliedExtraEntry()) return;

        var useSpecialRate = false;
        if (!TryGetDiscount(out var discount))
        {
            SetStatus("Discount must be a number between 0 and " + MaxDiscountPercent + ".", true);
            return;
        }

        // PRICE-01: with no explicit discount, an applicable special rate is a question, never a
        // default. No keeps retail; Yes quotes and commits the customer's VIP/Doctor rate. Editing
        // a line's actual rate remains the final explicit override inside SaleService.
        var customerCategory = SelectedCustomer?.Category?.Trim().ToLowerInvariant();
        if (discount == 0 && SelectedCustomer is { Id: > 0 } && customerCategory is "vip" or "doctor")
        {
            var specialQuote = _services.Sales.Quote(BuildInput(useSpecialRate: true), _user);
            var normalQuote = _services.Sales.Quote(BuildInput(), _user);
            if (specialQuote.Ok && specialQuote.Value is not null &&
                normalQuote.Ok && normalQuote.Value is not null &&
                specialQuote.Value.SubtotalPaisa != normalQuote.Value.SubtotalPaisa)
            {
                var categoryLabel = customerCategory == "doctor" ? "Doctor" : "VIP";
                var answer = MessageBox.Show(
                    $"{categoryLabel} special rate is available for {SelectedCustomer.Name}.\n\n" +
                    $"Retail subtotal: {Money.Format(normalQuote.Value.SubtotalPaisa)}\n" +
                    $"Special subtotal: {Money.Format(specialQuote.Value.SubtotalPaisa)}\n\n" +
                    "Yes = apply the special rate.  No = keep ordinary retail.",
                    "Special selling rate", MessageBoxButton.YesNo, MessageBoxImage.Question,
                    MessageBoxResult.No);
                useSpecialRate = answer == MessageBoxResult.Yes;
            }
        }

        if (!EnsureCounterAccess()) return; // A special-rate modal may have outlived the login.
        var input = BuildInput(useSpecialRate);
        if (BillDiscountBasis == "retail" && discount > 5)
        {
            if (MessageBox.Show($"This bill gives {discount:0.##}% off the SELLING TOTAL, not profit.\nConfirm before saving this bill?",
                    "Confirm total-based discount", MessageBoxButton.YesNo, MessageBoxImage.Warning,
                    MessageBoxResult.No) != MessageBoxResult.Yes) return;
            input.RetailDiscountConfirmed = true;
        }
        if (!EnsureCounterAccess()) return; // Recheck after the retail-confirmation modal,too.
        var wasDraft = _openDraftId > 0;
        // Persist and link before calling a creator. An unacknowledged save never reaches Post.
        if (_openDraftId <= 0 && !StoreSaleDraft(input)) return;
        var result = _services.Drafts.PostSale(_user, _openDraftId, input, _openDraftVersion);
        if (!result.Ok)
        {
            if (result.EditVersion is not null) _openDraftVersion = result.EditVersion;
            SetStatus(result.Error ?? "The bill could not be saved.", true);
            return;
        }

        var sale = result.Value;
        // Block reuse even if a binding exception prevents clearing the committed collection.
        _committedCartNeedsReset = true;
        // Core acknowledged success: no posted draft/cart may survive into nested print/modal work.
        _openDraftId = 0;
        _openDraftVersion = null;
        _savedDraftNotes = null;
        _lastSaleId = 0;
        try
        {
            _availabilityWarningShown = false;
            Cart.Clear();
            TenderedText = string.Empty;
            ResetSplitPaymentState();
            _appliedExtraDiscount = 0;
            ExtraDiscountEntry = "0";
            DiscountPercent = "0";
            ResetBillBasis();
            OnPropertyChanged(nameof(HasOpenDraft));
            if (sale is null) throw new InvalidOperationException("Acknowledged sale has no result document.");
            _lastSaleId = sale.SaleId;
            LastBill = $"{sale.Code} · total {Money.Format(sale.TotalPaisa)}" +
                       (sale.ChangePaisa > 0 ? $" · change {Money.Format(sale.ChangePaisa)}" : string.Empty) +
                       (sale.DuePaisa > 0 ? $" · due {Money.Format(sale.DuePaisa)}" : string.Empty);
            PrintLastCommand.RaiseCanExecuteChanged();
            DocEditor.LoadNew();
            // A committed bill must never leave the same customer selected for the next queue entry.
            SelectedCustomer = Customers.FirstOrDefault(row => row.Id == 0);
            LoadLookups();
            if (!_lastLookupsSucceeded || !DocEditor.LoadedSuccessfully)
            {
                SetStatus("SAVED. Bill was stored, but the counter could not refresh. Do not bill or collect this sale again; refresh and check bill history before reprinting.", true);
                return;
            }
            _committedCartNeedsReset = false;
            var printOk = !AutoPrint || Print(_lastSaleId);
            var printStatus = !AutoPrint ? "Automatic printing is off. Use Print last bill again if needed."
                : printOk ? "Receipt sent to the printer."
                : "Receipt could not be printed. The bill is saved; use Print last bill again.";
            var warnings = sale.Warnings.Count > 0 ? "  ⚠ " + string.Join(" ", sale.Warnings) : string.Empty;

            // Part 3: a warning is a WARNING, never a red "could not". The owner's words were "only a
            // warning", and painting the saved bill as a failure teaches the cashier to ignore the
            // red line - which is how a real fault gets missed. A failed print stays red because it
            // really did fail.
            SetStatus($"SAVED. {sale.Code}.{(wasDraft ? " Its draft is posted." : string.Empty)} {printStatus}{warnings}", !printOk);
            var showSuccess = _services.Settings.GetBool("sale.successPopup", true);
            if (showSuccess && !SaleSuccessDoor.Show(_services, sale, printStatus))
                SetStatus("SAVED. Bill was stored, but the confirmation could not open. Do not bill or collect this sale again; check bill history. " + printStatus, true);
        }
        catch (Exception exception)
        {
            _services.Log.Error("Sale was committed but its counter, receipt or confirmation could not finish.", exception);
            SetStatus("SAVED. Bill was stored, but the page or receipt could not finish. Do not bill or collect this sale again; refresh and check bill history before reprinting.", true);
        }
    }

    private bool RefuseCommittedCart()
    {
        if (_draftSaveNeedsVerification)
        {
            SetStatus("Draft saving is unconfirmed. No posting was started. Check shared Drafts before saving or posting another copy; clear only the counter after verification.", true);
            return true;
        }
        if (_parkedCartNeedsReset)
        {
            SetStatus(_holdOutcomeUnknown
                ? "Parking is unconfirmed. Check parked carts before any new sale, draft or parked copy; clear only the counter after verification."
                : "PARKED. The cart was stored but could not reset. Do not sell or park this copy again; check parked carts, then Clear cart.", true);
            return true;
        }
        if (_draftReconstructionFailed)
        {
            SetStatus("Draft reconstruction failed. Do not save, park or post a partial cart. Clear only the counter, then recover the saved work from Drafts.", true);
            return true;
        }
        if (!_committedCartNeedsReset) return false;
        SetStatus("SAVED. The previous bill was stored, but its cart could not reset. Do not bill or collect this sale again; check bill history, then Clear cart before starting a new bill.", true);
        return true;
    }

    private bool TryGetDiscount(out decimal percent)
    {
        return decimal.TryParse(DiscountPercent, NumberStyles.Number, CultureInfo.InvariantCulture, out percent) &&
               percent >= 0 && percent <= MaxDiscountPercent;
    }

    public RelayCommand ApplyExtraDiscountCommand { get; }
    public RelayCommand RemoveExtraDiscountCommand { get; }
    public string ExtraDiscountEntry { get => _extraDiscountEntry; set => SetProperty(ref _extraDiscountEntry, value); }
    public string PreExtraTotalText { get => _preExtraTotalText; private set => SetProperty(ref _preExtraTotalText, value); }
    public string ExtraDiscountText { get => _extraDiscountText; private set => SetProperty(ref _extraDiscountText, value); }

    private bool RequireAppliedExtraEntry()
    {
        if (!Money.TryParse(ExtraDiscountEntry, out var extraEntry) || extraEntry < 0
            || extraEntry > long.MaxValue / 100m || decimal.Round(extraEntry, 2) != extraEntry
            || Money.ToPaisa(extraEntry) != _appliedExtraDiscount)
        {
            SetStatus("Extra Discount entry is not applied. Open Add Doctor / More and Apply it, or Remove Extra Discount, before completing, parking or saving a draft.", true);
            ShowCheckoutDetails = true;
            return false;
        }
        return true;
    }

    private void ApplyExtraDiscount()
    {
        if (!EnsureCounterAccess()) return;
        if (_isCompletingSale || Cart.Count == 0 || IsBlocked) return;
        if (!Money.TryParse(ExtraDiscountEntry, out var rupees) || rupees < 0
            || rupees > long.MaxValue / 100m || decimal.Round(rupees, 2) != rupees)
        { SetStatus("Extra Discount must be zero or a positive rupee amount with up to two decimals.", true); return; }
        var input = BuildInput();
        input.ExtraDiscountPaisa = Money.ToPaisa(rupees); // replaces WHOLE allowance; never adds to it
        var result = _services.Sales.Quote(input, _user);
        if (!result.Ok || result.Value is null)
        { SetStatus(result.Error ?? "Extra Discount is not allowed.", true); return; }
        var quote = result.Value;
        var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(window => window.IsActive)
            ?? Application.Current?.MainWindow;
        if (owner is null) { SetStatus("The counter window is not ready. Try again.", true); return; }
        if (MessageBox.Show(owner, $"Before Extra Discount: {Money.Format(quote.PreExtraTotalPaisa)}\n" +
                $"Extra Discount for the whole bill: {Money.Format(quote.ExtraDiscountPaisa)}\n" +
                $"Final payable: {Money.Format(quote.TotalPaisa)}\n\n" +
                "Product prices and earlier discounts stay unchanged. Applying again replaces the amount, not adds to it. Apply?",
                "Extra Discount", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        if (!EnsureCounterAccess()) return;
        var currentQuote = _services.Sales.Quote(input, _user);
        if (!currentQuote.Ok) { SetStatus(currentQuote.Error ?? "Current Extra Discount access is required.", true); return; }
        _appliedExtraDiscount = input.ExtraDiscountPaisa;
        Recalculate();
        SetStatus("Extra Discount applied to this bill only. Check final payable and cash received.", false);
    }

    private void RemoveExtraDiscount()
    {
        if (!EnsureCounterAccess()) return;
        if (_isCompletingSale) return;
        _appliedExtraDiscount = 0;
        ExtraDiscountEntry = "0";
        Recalculate();
        SetStatus("Extra Discount removed; product prices and previous discounts unchanged.", false);
    }

    private SaleInput BuildInput(bool useSpecialRate = false, bool includePendingSplitPart = true)
    {
        decimal.TryParse(DiscountPercent, NumberStyles.Number, CultureInfo.InvariantCulture, out var percent);

        var tendered = 0L;
        var payments = new List<SalePaymentInput>();
        if (IsSplit)
        {
            payments.AddRange(_splitPaymentEntries
                .Where(entry => !string.Equals(entry.Method, "cash", StringComparison.OrdinalIgnoreCase))
                .Select(entry => new SalePaymentInput
                {
                    Method = entry.Method,
                    AmountPaisa = entry.AmountPaisa,
                    Tag = entry.Tag,
                    TransactionRef = entry.TransactionRef
                }));
            tendered = SplitCashTenderedPaisa(includeCurrent: includePendingSplitPart);

            if (includePendingSplitPart && TryParsePaymentPaisa(SplitPaymentAmountText, out var partPaisa)
                && partPaisa > 0
                && !string.Equals(SplitPaymentMethod, "cash", StringComparison.OrdinalIgnoreCase))
            {
                var online = string.Equals(SplitPaymentMethod, "online", StringComparison.OrdinalIgnoreCase);
                payments.Add(new SalePaymentInput
                {
                    Method = SplitPaymentMethod,
                    AmountPaisa = partPaisa,
                    Tag = online ? OnlineTag : null,
                    TransactionRef = online ? OnlineTxnRef : null
                });
            }
        }
        else if (IsCash && Money.TryParse(TenderedText, out var rupees) && rupees > 0)
        {
            tendered = Money.ToPaisa(rupees);
        }

        // A whole number of points, never more than the customer has; the Core caps again, so a
        // typed 9999 cannot spend more than the khata owns.
        var redeem = 0;
        if (CanRedeem && int.TryParse((RedeemPointsText ?? string.Empty).Trim(), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var typed))
        {
            redeem = Math.Max(0, Math.Min(typed, SelectedCustomer?.LoyaltyPoints ?? 0));
        }

        return new SaleInput
        {
            Notes = _savedDraftNotes,
            CustomerId = SelectedCustomer is { Id: > 0 } ? SelectedCustomer.Id : null,
            DoctorId = SelectedDoctor is { Id: > 0 } ? SelectedDoctor.Id : null,
            DiscountPercent = percent,
            ExtraDiscountPaisa = _appliedExtraDiscount,
            DiscountBasis = BillDiscountBasis,
            UseSpecialRate = useSpecialRate,
            PaymentMethod = PaymentMethod,
            OnlineWalletTag = IsDirectOnline ? OnlineTag : null,
            OnlineTransactionRef = IsDirectOnline ? OnlineTxnRef : null,
            Payments = payments,
            PaymentPlanIsExplicit = IsSplit,
            RedeemPoints = redeem,
            TenderedPaisa = tendered,
            Lines = Cart.Select(line => new SaleLineInput
            {
                ProductId = line.ProductId,
                Unit = line.Unit,
                Quantity = line.Quantity,
                BinId = line.BinId,
                UnitPricePaisa = RateOverride(line),
                PricingMode = line.PricingMode,
                DiscountBasis = line.LineDiscountBasis,
                LineDiscountPercent = line.LineDiscountPercent
            }).ToList(),
            CustomAnswers = DocEditor.AnswerValues().ToDictionary(pair => pair.Key, pair => pair.Value)
        };
    }

    private string ValidateSplitPaymentEntry(SaleQuote baseQuote)
    {
        if (_splitPaymentEntries.Any(entry => string.Equals(entry.Method, "online", StringComparison.OrdinalIgnoreCase)
                                             && string.IsNullOrWhiteSpace(entry.Tag)))
            return "An earlier online part has no wallet. Select its explicit wallet before posting.";
        if (string.Equals(SplitPaymentMethod, "online", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(SplitPaymentAmountText) && string.IsNullOrWhiteSpace(OnlineTag))
            return "Select an explicit wallet for this online part; no default wallet is used.";
        if (_splitPaymentEntries.Any(entry => string.Equals(entry.Method, "credit", StringComparison.OrdinalIgnoreCase)
                                               && entry.AmountPaisa > 0)
            && SelectedCustomer is not { Id: > 0 })
            return "Select a customer before adding a Credit part.";

        if (string.IsNullOrWhiteSpace(SplitPaymentAmountText)) return string.Empty;
        if (!Money.TryParse(SplitPaymentAmountText, out var rupees))
            return "Enter a valid amount for this payment part.";
        if (rupees < 0) return "A payment amount cannot be negative.";
        if (rupees > long.MaxValue / 100m) return "This payment amount is too large.";
        var amountPaisa = Money.ToPaisa(rupees);
        if (amountPaisa <= 0) return string.Empty;

        if (string.Equals(SplitPaymentMethod, "credit", StringComparison.OrdinalIgnoreCase)
            && SelectedCustomer is not { Id: > 0 })
            return "Select a customer before adding a Credit part.";

        if (!string.Equals(SplitPaymentMethod, "cash", StringComparison.OrdinalIgnoreCase)
            && amountPaisa > baseQuote.PaymentRemainingPaisa)
        {
            var excess = amountPaisa - baseQuote.PaymentRemainingPaisa;
            return $"This {SplitPaymentMethod} part is over the remaining bill by {Money.Format(excess)}. Online and Credit parts cannot exceed the balance; correct the amount before continuing.";
        }
        return string.Empty;
    }

    private void Recalculate()
    {
        if (_checkingCounterAccess) return;
        if (!EnsureCounterAccess()) { MaskCounterTotals(); return; }
        if (Cart.Count == 0)
        {
            _availabilityWarningShown = false;
            foreach (var row in Cart) row.MaskLineAmounts();
            SubtotalText = "Rs 0";
            ShelfReductionText = string.Empty;
            DiscountText = "Rs 0";
            PreExtraTotalText = "Rs 0";
            ExtraDiscountText = "Rs 0";
            TotalText = "Rs 0";
            ChangeText = "Rs 0";
            CashPartText = OnlinePartText = CreditPartText = "Rs 0";
            PointsUsedText = string.Empty;
            HasPointsUsed = false;
            UpdateSplitPaymentPreview(0, string.Empty);
            OnPropertyChanged(nameof(SplitCashReceivedText));
            OnPropertyChanged(nameof(SplitPaymentPartsText));
            return;
        }

        var input = BuildInput(includePendingSplitPart: !IsSplit);
        var availability = _services.Sales.CounterWarnings(input, _user);
        if (availability.Ok && availability.Value is { Count: > 0 } warnings
            && !_availabilityWarningShown)
        {
            // Set before opening the modal: focus changes can cause another recalculation.
            _availabilityWarningShown = true;
            MessageBox.Show(string.Join("\n\n", warnings), "Counter availability",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        var quote = _services.Sales.Quote(input, _user);
        if (!quote.Ok || quote.Value is null)
        {
            if (IsSplit) UpdateSplitPaymentPreview(0, quote.Error ?? "The payment parts could not be checked.");
            else UpdateSplitPaymentPreview(0, string.Empty);
            foreach (var row in Cart) row.MaskLineAmounts();
            SubtotalText = "—";
            ShelfReductionText = string.Empty;
            DiscountText = "—";
            PreExtraTotalText = "—";
            ExtraDiscountText = Money.Format(_appliedExtraDiscount);
            TotalText = "—";
            ChangeText = "—";
            CashPartText = OnlinePartText = CreditPartText = "—";
            PointsUsedText = string.Empty;
            HasPointsUsed = false;
            SetStatus(quote.Error ?? "The total could not be calculated.", true);
            return;
        }

        if (IsSplit)
        {
            var entryError = ValidateSplitPaymentEntry(quote.Value);
            var hasPendingAmount = TryParsePaymentPaisa(SplitPaymentAmountText, out var pendingPaisa)
                && pendingPaisa > 0;
            if (entryError.Length == 0 && hasPendingAmount)
            {
                var stagedQuote = _services.Sales.Quote(BuildInput(), _user);
                if (stagedQuote.Ok && stagedQuote.Value is not null)
                {
                    quote = stagedQuote;
                }
                else
                {
                    entryError = stagedQuote.Error ?? "This payment part could not be checked.";
                }
            }
            UpdateSplitPaymentPreview(quote.Value.PaymentRemainingPaisa, entryError);
        }
        else
        {
            UpdateSplitPaymentPreview(0, string.Empty);
        }

        var shelfReduction = 0L;
        for (var i = 0; i < Cart.Count && i < quote.Value.Lines.Count; i++)
        {
            var priced = quote.Value.Lines[i];
            var line = Cart[i];

            // Original comes from the SHELF price the line was added at, never from the typed rate:
            // Rs 300 saved, typed down to 250, must read Original 300 · Discount 50 · 16.7% · Final 250.
            // Final is the quote's own line total, so a line that was split over two batches cannot
            // make the four cells disagree with the bill.
            var original = LineMoneyDisplay.OriginalPaisa(line.Quantity, line.SavedRatePaisa);
            line.SetLineAmounts(original, priced.NetPaisa);

            // The honest bridge between Original and Final, summed for the bill below.
            shelfReduction += line.FinalPaisa < original ? original - line.FinalPaisa : 0;
        }

        ShelfReductionText = shelfReduction == 0 ? string.Empty : "−" + Money.Format(shelfReduction);

        SubtotalText = Money.Format(quote.Value.SubtotalPaisa);
        DiscountText = Money.Format(quote.Value.DiscountPaisa);
        PreExtraTotalText = Money.Format(quote.Value.PreExtraTotalPaisa);
        ExtraDiscountText = Money.Format(quote.Value.ExtraDiscountPaisa);
        TotalText = Money.Format(quote.Value.TotalPaisa);

        HasPointsUsed = quote.Value.RedeemPoints > 0;
        PointsUsedText = HasPointsUsed
            ? quote.Value.RedeemPoints + " point(s): -" + Money.Format(quote.Value.RedeemPaisa)
            : string.Empty;
        ChangeText = Money.Format(quote.Value.ChangePaisa);
        CashPartText = Money.Format(quote.Value.CashPartPaisa);
        OnlinePartText = Money.Format(quote.Value.OnlinePartPaisa);
        CreditPartText = Money.Format(quote.Value.CreditPartPaisa);
    }

    private void PrintLast()
    {
        if (_lastSaleId <= 0)
        {
            SetStatus("There is no bill to print yet.", true);
            return;
        }

        Print(_lastSaleId);
    }

    private bool Print(int saleId)
    {
        var access = _services.Sales.CheckPostingAccess(_user);
        if (!access.Ok)
        {
            SetStatus(access.Error ?? "Current Counter access is required before printing.", true);
            return false;
        }
        var document = _services.Receipts.Build(saleId, _user);
        if (!document.Ok || document.Value is null)
        {
            SetStatus(document.Error ?? "The receipt could not be prepared.", true);
            return false;
        }

        var printed = _services.Printer.Print(document.Value);
        if (!printed.Ok)
        {
            SetStatus(printed.Error ?? "The receipt could not be printed.", true);
            return false;
        }

        SetStatus($"Receipt sent to the printer ({document.Value.Width} characters wide).", false);
        return true;
    }

    // ------------------------------ Held carts ------------------------------

    /// <summary>
    /// Parks the cart as a shared draft. Unlike Hold, a draft may be incomplete (no customer, no
    /// tendered cash) and anyone with the counter permission can open and post it.
    /// </summary>
    private void SaveSaleDraft()
    {
        if (!EnsureCounterAccess()) return;
        if (!RefreshParkedAccess()) return;
        if (RefuseCommittedCart()) return;
        if (_isCompletingSale) return;
        if (Cart.Count == 0)
        {
            SetStatus("The cart is empty - nothing to save.", true);
            return;
        }

        if (!RequireAppliedExtraEntry()) return;
        if (StoreSaleDraft(BuildInput()))
            SetStatus("Draft saved. The counter remains linked to the same shared draft.", false);
    }

    /// <summary>Arm before the call: a thrown/unknown initial save cannot silently create a new copy.</summary>
    private bool StoreSaleDraft(SaleInput input)
    {
        _draftSaveNeedsVerification = true;
        try
        {
            var saved = _openDraftId > 0
                ? _services.Drafts.SaveSaleDraft(_user, input, _openDraftId, _openDraftVersion)
                : _services.Drafts.SaveSaleDraft(_user, input);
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
            _services.Log.Error("Draft saving/linking failed; no sale posting was started by this call.", exception);
            SetStatus("Draft saving/linking could not finish. No posting was started. Check shared Drafts before making another copy.", true);
            return false;
        }
    }

    private void OpenDrafts() =>
        DraftsWindowDoor.Show(_services, _user, DraftType.Sale, OpenSaleDraft);

    /// <summary>
    /// Loads a draft into the cart for review. Nothing is posted by opening; completing the sale
    /// posts the draft through the same guarded path, with rates re-read where untouched.
    /// </summary>
    public void OpenSaleDraft(int draftId)
    {
        if (!RefreshParkedAccess()) return;
        if (Cart.Count > 0 || _openDraftId > 0 || _draftSaveNeedsVerification || _parkedCartNeedsReset)
        {
            SetStatus("Complete or clear the current cart before opening a draft.", true);
            return;
        }

        var opened = _services.Drafts.OpenSale(_user, draftId);
        if (!opened.Ok || opened.Value is null)
        {
            SetStatus(opened.Error ?? "The draft could not be opened.", true);
            return;
        }

        var input = opened.Value;
        var draftCustomer = input.CustomerId is > 0
            ? ResolveCounterCustomer(input.CustomerId.Value)
            : null;
        if (input.CustomerId is > 0 && draftCustomer is null)
        {
            SetStatus("The draft's customer is no longer available. Nothing was posted; refresh or review the saved draft before completing it.", true);
            return;
        }
        var draftDoctor = input.DoctorId is > 0
            ? Doctors.FirstOrDefault(doctor => doctor.Id == input.DoctorId)
            : null;
        if (input.DoctorId is > 0 && draftDoctor is null)
        {
            SetStatus("The draft's prescription Doctor is no longer available. Nothing was posted; refresh the Doctor list or review the saved draft before completing it.", true);
            return;
        }

        _openDraftId = draftId;
        _openDraftVersion = opened.EditVersion;
        _savedDraftNotes = input.Notes;
        _draftReconstructionFailed = true;
        try
        {
            SelectedCustomer = draftCustomer;
            SelectedDoctor = draftDoctor;
            _appliedExtraDiscount = input.ExtraDiscountPaisa;
            ExtraDiscountEntry = Money.Edit(_appliedExtraDiscount);
            RestoreBillBasis(input.DiscountBasis);
            DiscountPercent = input.DiscountPercent.ToString("0.##", CultureInfo.InvariantCulture);
            ResetSplitPaymentState();
            TenderedText = string.Empty;
            PaymentMethod = string.IsNullOrWhiteSpace(input.PaymentMethod) ? "cash" : input.PaymentMethod;
            var split = input.Payments.FirstOrDefault(part =>
                string.Equals(part.Method, "online", StringComparison.OrdinalIgnoreCase));
            if (IsSplit) RestoreSplitPaymentEntries(input);
            else TenderedText = input.TenderedPaisa > 0 ? Money.Edit(input.TenderedPaisa) : string.Empty;
            var savedOnlineTag = IsDirectOnline
                ? input.OnlineWalletTag
                : split?.Tag;
            if (!string.IsNullOrWhiteSpace(savedOnlineTag)
                && OnlineTags.All(tag => !string.Equals(tag, savedOnlineTag, StringComparison.OrdinalIgnoreCase)))
            {
                OnlineTags.Add(savedOnlineTag.Trim().ToLowerInvariant());
            }
            OnlineTag = string.IsNullOrWhiteSpace(savedOnlineTag) ? string.Empty : savedOnlineTag.Trim().ToLowerInvariant();
            OnlineTxnRef = IsDirectOnline ? input.OnlineTransactionRef ?? string.Empty : string.Empty;
            RedeemPointsText = input.RedeemPoints > 0
                ? input.RedeemPoints.ToString(CultureInfo.InvariantCulture)
                : string.Empty;

            var skipped = 0;
            _availabilityWarningShown = false;
            Cart.Clear();
            foreach (var line in input.Lines)
            {
                var product = _catalog.FirstOrDefault(item => item.Id == line.ProductId);
                if (product is null)
                {
                    skipped++;
                    continue;
                }
                Cart.Add(NewCartLine(line.ProductId, product.Name, line.Unit, line.Quantity, line.UnitPricePaisa,
                    line.PricingMode, line.DiscountBasis, line.LineDiscountPercent, line.BinId));
            }

            OnPropertyChanged(nameof(HasOpenDraft));
            DocEditor.SetAnswers(input.CustomAnswers);
            Recalculate();
            SetStatus(skipped == 0
                ? "Draft opened. Review and complete the sale."
                : "Draft opened, but " + skipped + " line(s) skipped - product no longer available. Partial-cart save/post/park is blocked; the saved draft is unchanged.",
                skipped > 0);
            // Never replace the durable original with a silently shortened draft.
            _draftReconstructionFailed = skipped > 0;
        }
        catch (Exception exception)
        {
            _services.Log.Error("Draft counter reconstruction failed; saved work remains linked.", exception);
            SetStatus("Draft reconstruction failed. The saved draft remains in Drafts; clear only the counter and recover it there.", true);
        }
    }

    /// <summary>Parks the cart so the next customer can be served (Spec 8.5.1). Nothing is sold.</summary>
    private void HoldCart()
    {
        if (!EnsureCounterAccess()) return;
        if (!RefreshParkedAccess()) return;
        if (RefuseCommittedCart()) return;
        if (_isCompletingSale) return;
        if (_openDraftId > 0)
        {
            SetStatus("An open draft cannot be parked as another copy. Save or complete the same draft instead.", true);
            return;
        }
        if (Cart.Count == 0)
        {
            SetStatus("The cart is empty - there is nothing to park.", true);
            return;
        }

        if (!RatesAreValid())
        {
            return;
        }

        if (!RequireAppliedExtraEntry()) return;
        _parkedCartNeedsReset = true;
        _holdOutcomeUnknown = true;
        try
        {
            var result = _services.Holds.Hold(BuildInput(), _user, _openDraftId);
            if (!result.Ok || string.IsNullOrEmpty(result.Value))
            {
                _parkedCartNeedsReset = !result.NoCommitConfirmed;
                _holdOutcomeUnknown = _parkedCartNeedsReset;
                SetStatus(result.Error ?? "The cart could not be parked.", true);
                return;
            }

            var code = result.Value;
            _parkedCartNeedsReset = true;
            _holdOutcomeUnknown = false;
            _availabilityWarningShown = false;
            Cart.Clear();
            TenderedText = string.Empty;
            ResetSplitPaymentState();
            _appliedExtraDiscount = 0;
            ExtraDiscountEntry = "0";
            DiscountPercent = "0";
            ResetBillBasis();
            // A parked cart keeps lines, rates, customer and discount - but not the bill's own answers:
            // those ride with drafts, the durable vehicle. Clearing here stops them leaking into the
            // next customer's bill.
            DocEditor.LoadNew();
            Recalculate();
            LoadHeldCarts();
            SetStatus($"{code} parked. The counter is free for the next customer.", false);
            _parkedCartNeedsReset = false;
        }
        catch (Exception exception)
        {
            _services.Log.Error("Parking or its counter cleanup failed; verify parked work before reuse.", exception);
            SetStatus(_holdOutcomeUnknown
                ? "Parking could not be confirmed. Check parked carts before selling or parking another copy; clear only the counter after verification."
                : "PARKED. The cart was stored, but the counter could not reset. Do not sell or park this copy again; check parked carts, then Clear cart.", true);
        }
    }

    /// <summary>Loaded-view timer and next actions. Allowed ticks never overwrite authored input.
    /// Denied outputs/extra answers are discarded;cart lines and all posting/draft guards survive.</summary>
    public void RefreshCurrentAccess()
    {
        _services.CheckInteractiveSession();
        if (!EnsureCounterAccess()) return;
        RefreshGridMargins();
        OnPropertyChanged(nameof(CanEditRates));
        OnPropertyChanged(nameof(MaxDiscountPercent));
        OnPropertyChanged(nameof(CanAddCustomer));
        if (_counterNeedsRequote)
        {
            _counterNeedsRequote = false;
            Recalculate();
        }
    }

    public bool CheckCounterInputAccess() => EnsureCounterAccess();

    private bool EnsureCounterAccess()
    {
        if (_checkingCounterAccess) return _counterAccessAllowed;
        _checkingCounterAccess = true;
        try
        {
            var access = _services.CheckInteractiveSession()
                ? _services.Sales.CheckPostingAccess(_user)
                : ServiceResult.Fail("Sign in again before using Counter.");
            if (!access.Ok)
            {
                if (_counterAccessAllowed)
                {
                    _restoreCustomerId = SelectedCustomer?.Id ?? 0;
                    _restoreCustomerWasOwner = SelectedCustomer?.IsOwner == true;
                    _restoreDoctorId = SelectedDoctor?.Id ?? 0;
                }
                _counterAccessAllowed = false;
                OnPropertyChanged(nameof(CounterAccessAllowed)); OnPropertyChanged(nameof(CounterAccessDenied)); OnPropertyChanged(nameof(IsBlocked));
                HideCounterOutputs();
                SetStatus(access.Error + " Counter outputs are hidden. Cart lines were retained; unsaved extra answers were discarded. Refresh after access returns and review before saving.", true);
                return false;
            }
            if (!_counterAccessAllowed)
            {
                _counterAccessAllowed = true;
                LoadLookups();
                DocEditor.LoadNew();
                // Customer editor permission is independent of a legitimate POS-only picker.
                if (CanAddCustomer) NewCustomerEditor.LoadNew();
                else NewCustomerEditor.Load(0);
                SelectedCustomer = Customers.FirstOrDefault(row => row.Id == _restoreCustomerId);
                SelectedDoctor = Doctors.FirstOrDefault(row => row.Id == _restoreDoctorId);
                if (!_lastLookupsSucceeded || !DocEditor.LoadedSuccessfully
                    || (CanAddCustomer && !NewCustomerEditor.LoadedSuccessfully))
                {
                    _counterAccessAllowed = false;
                    HideCounterOutputs();
                    SetStatus("Counter access returned, but fresh data could not load. Outputs remain hidden; refresh and review before saving.", true);
                    return false;
                }
                _restoreCustomerId = 0;
                _restoreCustomerWasOwner = false;
                _restoreDoctorId = 0;
                _counterNeedsRequote = true;
                SetStatus("Counter access returned. Lists were read afresh;review retained lines,customer and extra answers before saving.", false);
            }
            return true;
        }
        catch (Exception exception)
        {
            _counterAccessAllowed = false;
            HideCounterOutputs();
            _services.Log.Error("Counter access refresh failed.", exception);
            SetStatus("Counter data could not be verified. Outputs remain hidden;refresh before billing.", true);
            return false;
        }
        finally
        {
            _checkingCounterAccess = false;
            OnPropertyChanged(nameof(CounterAccessAllowed)); OnPropertyChanged(nameof(CounterAccessDenied)); OnPropertyChanged(nameof(IsBlocked));
        }
    }

    private void HideCounterOutputs()
    {
        _catalog.Clear(); Products.Clear(); _codesByProduct.Clear(); Customers.Clear(); Doctors.Clear();
        HeldCarts.Clear(); _heldLoadSucceeded = false; _lastLookupsSucceeded = false;
        SelectedProduct = null; SelectedCustomer = null; SelectedDoctor = null;
        SearchText = string.Empty; SearchHint = string.Empty; IsSearchResultsOpen = false;
        IsAddingCustomer = false; IsAddingDoctor = false; NewCustomerName = NewCustomerPhone = NewCustomerAddress = string.Empty;
        DoctorSearchText = string.Empty; DoctorSearchMatches.Clear(); IsDoctorSearchOpen = false;
        DocEditor.Load(0); NewCustomerEditor.Load(0);
        LastBill = string.Empty; _lastSaleId = 0;
        MaskCounterTotals();
    }

    private void MaskCounterTotals()
    {
        foreach (var row in Cart) row.MaskLineAmounts();
        SubtotalText = DiscountText = TotalText = ChangeText = "—";
        PreExtraTotalText = ExtraDiscountText = CashPartText = OnlinePartText = CreditPartText = "—";
        PointsUsedText = string.Empty; HasPointsUsed = false;
    }

    /// <summary>Only parked-list authority; deliberately does not erase an authored unsaved cart.</summary>
    public bool RefreshParkedAccess()
    {
        if (!EnsureCounterAccess()) return false;
        var access = _services.Sales.CheckPostingAccess(_user);
        if (access.Ok) return true;
        _heldLoadSucceeded = false;
        HeldCarts.Clear();
        OnPropertyChanged(nameof(HeldCartsCaption));
        SetStatus(access.Error ?? "Current Counter access is required.", true);
        return false;
    }

    private void LoadHeldCarts()
    {
        _heldLoadSucceeded = false;
        if (!RefreshParkedAccess()) return;
        var result = _services.Holds.List(_user);

        HeldCarts.Clear();

        if (result.Ok && result.Value is not null)
        {
            _heldLoadSucceeded = true;
            foreach (var summary in result.Value)
            {
                HeldCarts.Add(new HeldCartRow(summary, ResumeHeld, DiscardHeld));
            }
        }
        else if (result.Error is not null)
        {
            SetStatus(result.Error, true);
        }

        OnPropertyChanged(nameof(HeldCartsCaption));
    }

    private void ResumeHeld(HeldCartRow row)
    {
        if (!RefreshParkedAccess()) return;
        if (!_heldLoadSucceeded || !HeldCarts.Contains(row))
        {
            SetStatus("Refresh parked carts and choose a current row.", true);
            return;
        }
        if (Cart.Count > 0 || _openDraftId > 0 || _draftSaveNeedsVerification || _parkedCartNeedsReset)
        {
            SetStatus("The current cart is not empty or has a linked draft. Complete it or clear only the counter first.", true);
            return;
        }

        var result = _services.Holds.Resume(_user, row.Id);
        if (!result.Ok || result.Value is null)
        {
            SetStatus(result.Error ?? "The cart could not be brought back.", true);
            LoadHeldCarts();
            return;
        }

        var cart = result.Value;
        _openDraftId = cart.RecoveryDraftId;
        _openDraftVersion = cart.EditVersion;
        _savedDraftNotes = cart.Notes;
        _draftReconstructionFailed = true;
        try
        {
            if (_openDraftId <= 0) throw new InvalidOperationException("Resumed cart has no recovery draft.");
            OnPropertyChanged(nameof(HasOpenDraft));
            var parkedCustomer = cart.CustomerId is int customerId
                ? ResolveCounterCustomer(customerId)
                : null;
            if (cart.CustomerId is > 0 && parkedCustomer is null)
            {
                LoadHeldCarts();
                SetStatus("The parked customer's account could not be verified for this operator. Its recovery draft remains saved; nothing was posted. Clear only the counter, then reopen the draft with the authorized account.", true);
                return;
            }
            var parkedDoctor = cart.DoctorId is > 0
                ? Doctors.FirstOrDefault(doctor => doctor.Id == cart.DoctorId)
                : null;
            if (cart.DoctorId is > 0 && parkedDoctor is null)
            {
                LoadHeldCarts();
                SetStatus("The parked prescription Doctor is no longer available. Its recovery draft remains saved; refresh the Doctor list before posting.", true);
                return;
            }
            SelectedDoctor = parkedDoctor;
            foreach (var line in cart.Lines)
            {
                // The parked cart already stores integer-paisa custom rates; do not silently replace
                // them with retail when the customer returns to the counter.
                Cart.Add(NewCartLine(line.ProductId, line.Name, line.Unit, line.Quantity, line.UnitPricePaisa,
                    line.PricingMode, line.DiscountBasis, line.LineDiscountPercent, line.BinId));
            }

            _appliedExtraDiscount = cart.ExtraDiscountPaisa;
            ExtraDiscountEntry = Money.Edit(_appliedExtraDiscount);
            RestoreBillBasis(cart.DiscountBasis);
            DiscountPercent = cart.DiscountPercent.ToString("0.##", CultureInfo.InvariantCulture);

            var walkIn = Customers.Count > 0 ? Customers[0] : null;
            SelectedCustomer = parkedCustomer ?? walkIn;

            Recalculate();
            LoadHeldCarts();
            ShowParkedCarts = false;
            SetStatus($"{cart.Code} is back on the counter ({cart.Lines.Count} line(s)), linked to its recovery draft. Save or complete it; restart recovery is in Drafts.", false);
            _draftReconstructionFailed = false;
        }
        catch (Exception exception)
        {
            _services.Log.Error("Held cart counter reconstruction failed; its recovery draft remains on disk.", exception);
            SetStatus("Resume was saved, but counter reconstruction failed. Do not post this partial cart. Clear only the counter, then open its recovery draft in Drafts.", true);
        }
    }

    private void DiscardHeld(HeldCartRow row)
    {
        if (!RefreshParkedAccess()) return;
        if (!_heldLoadSucceeded || !HeldCarts.Contains(row))
        {
            SetStatus("Refresh parked carts and choose a current row.", true);
            return;
        }
        var result = _services.Holds.Discard(_user, row.Id);
        if (!result.Ok)
        {
            SetStatus(result.Error ?? "The parked cart could not be thrown away.", true);
            return;
        }

        LoadHeldCarts();
        SetStatus($"{row.Code} thrown away - nothing was sold.", false);
    }

    private void UseOwnerKhata()
    {
        if (_isCompletingSale || !EnsureCounterAccess()) return;
        if (!_user.IsOwner)
        {
            SetStatus("Only the owner can select the owner's khata.", true);
            return;
        }
        if (!_lastLookupsSucceeded)
        {
            SetStatus("The counter lists could not be verified. Refresh before selecting an account.", true);
            return;
        }

        var result = _services.Partners.EnsureOwnerCustomer(_user);
        if (!result.Ok || result.Value is null)
        {
            SetStatus(result.Error ?? "The owner's khata could not be selected. Verify before retrying.", true);
            return;
        }

        var existing = Customers.FirstOrDefault(row => row.Id == result.Value.Id);
        if (existing is not null) Customers.Remove(existing);
        Customers.Add(result.Value);
        SelectedCustomer = result.Value;
        SetStatus("Owner's khata selected. This bill uses the normal customer ledger, not VIP pricing.", false);
    }

    /// <summary>Resolve an ordinary picker row, or explicitly load the hidden owner row for its owner.</summary>
    private Customer? ResolveCounterCustomer(int customerId)
    {
        var customer = Customers.FirstOrDefault(row => row.Id == customerId);
        if (customer is not null) return customer;
        if (!_user.IsOwner) return null;

        var owner = _services.Partners.GetOwnerCustomer(_user);
        if (!owner.Ok || owner.Value is null || owner.Value.Id != customerId) return null;
        Customers.Add(owner.Value);
        return owner.Value;
    }

    private void BeginAddCustomer() => BeginAddNewPartner(isDoctor: false);

    private void BeginAddDoctor() => BeginAddNewPartner(isDoctor: true);

    private void AddDoctorFromSearch()
    {
        var name = DoctorSearchText.Trim();
        if (name.Length < 2)
        {
            SetStatus("Type at least two letters in the Doctor search before adding a new Doctor.", true);
            return;
        }
        BeginAddNewPartner(isDoctor: true, presetName: name);
    }

    private void SelectDoctor(Customer? candidate)
    {
        if (candidate is null || !IsDoctorContact(candidate))
        {
            SetStatus("Choose a saved contact whose category is Doctor.", true);
            return;
        }

        var doctor = Doctors.FirstOrDefault(row => row.Id == candidate.Id && IsDoctorContact(row));
        if (doctor is null)
        {
            SetStatus("That Doctor is no longer in the current list. Refresh the counter before selecting it.", true);
            return;
        }

        if (IsAddingDoctor)
        {
            IsAddingCustomer = false;
            IsAddingDoctor = false;
            NewCustomerName = NewCustomerPhone = NewCustomerAddress = string.Empty;
            NewCustomerEditor.LoadNew();
        }

        SelectedDoctor = doctor;
        IsDoctorSearchOpen = false;
        SetStatus("Selected " + doctor.Name + " for prescription attribution. The buyer and buyer-loyalty account stay separate.", false);
    }

    private void ClearDoctor()
    {
        SelectedDoctor = Doctors.FirstOrDefault(row => row.Id == 0);
        DoctorSearchText = string.Empty;
        IsDoctorSearchOpen = false;
        SetStatus("No Doctor selected; this bill has no prescription attribution.", false);
    }

    private void BeginAddNewPartner(bool isDoctor, string? presetName = null)
    {
        if (!EnsureCounterAccess()) return;
        if (!_newCustomerSave.Ready)
        {
            SetStatus("Verify the previous customer creation before reopening Counter. Do not add it again.", true);
            return;
        }
        if (!CanAddCustomer)
        {
            SetStatus("You are not allowed to add customers or Doctors.", true);
            return;
        }

        NewCustomerEditor.LoadNew();
        NewCustomerName = isDoctor ? (presetName ?? string.Empty) : string.Empty;
        NewCustomerPhone = string.Empty;
        NewCustomerAddress = string.Empty;
        IsAddingDoctor = isDoctor;
        IsDoctorSearchOpen = false;
        ShowCheckoutDetails = true;
        IsAddingCustomer = true;

        SetStatus(isDoctor
            ? "Check the matching Doctors shown below the name. Add the Name, Phone and Clinic / Address; the buyer and loyalty points stay unchanged."
            : "Type the customer's name (and phone, if they give it) and press Save customer.", false);
    }

    private void CancelAddCustomer()
    {
        var cancelledDoctor = IsAddingDoctor;
        IsAddingCustomer = false;
        IsAddingDoctor = false;
        if (cancelledDoctor && DoctorSearchText.Trim().Length > 0)
            RefreshDoctorSearchResults(open: true);
        SetStatus(_newCustomerSave.Ready ? "No customer or Doctor was added - the cart was not touched."
            : "The previous customer save needs verification. Cancel did not undo it; the cart was not cleared.", !_newCustomerSave.Ready);
    }

    private static Customer? FindPossibleDuplicateDoctor(IEnumerable<Customer> doctors,
        string name, string? phone, string? address) =>
        doctors.FirstOrDefault(doctor => IsPossibleDoctorDuplicate(doctor, name, phone, address));

    private static bool IsPossibleDoctorDuplicate(Customer doctor, string name, string? phone, string? address)
    {
        if (!IsDoctorContact(doctor)
            || !string.Equals(DoctorIdentityText(doctor.Name), DoctorIdentityText(name), StringComparison.OrdinalIgnoreCase))
            return false;

        var phoneKey = DoctorIdentityText(phone);
        var addressKey = DoctorIdentityText(address);
        if (phoneKey.Length > 0)
            return string.Equals(phoneKey, DoctorIdentityText(doctor.Phone), StringComparison.OrdinalIgnoreCase);
        if (addressKey.Length > 0)
            return string.Equals(addressKey, DoctorIdentityText(doctor.Address), StringComparison.OrdinalIgnoreCase);
        return true;
    }

    private static string DoctorIdentityText(string? value) =>
        string.Join(" ", (value ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private bool RefreshAndSelectPossibleDuplicateDoctor(string name, string? phone, string? address)
    {
        var lookup = _services.Partners.GetCustomers(actor: _user);
        if (!lookup.Ok || lookup.Value is null) return false;
        var source = FindPossibleDuplicateDoctor(lookup.Value, name, phone, address);
        if (source is null) return false;

        var customerRow = Customers.FirstOrDefault(person => person.Id == source.Id);
        if (customerRow is null)
        {
            customerRow = source;
            Customers.Add(customerRow);
        }
        var doctorRow = Doctors.FirstOrDefault(person => person.Id == source.Id && IsDoctorContact(person));
        if (doctorRow is null)
        {
            // If this counter held a stale non-Doctor version of the row, keep the buyer collection
            // intact and use the freshly verified Doctor record for prescription attribution.
            doctorRow = IsDoctorContact(customerRow) ? customerRow : source;
            Doctors.Add(doctorRow);
        }

        if (IsAddingDoctor)
        {
            IsAddingCustomer = false;
            IsAddingDoctor = false;
            NewCustomerName = NewCustomerPhone = NewCustomerAddress = string.Empty;
            NewCustomerEditor.LoadNew();
        }
        SelectedDoctor = doctorRow;
        IsDoctorSearchOpen = false;
        SetStatus("A matching Doctor already exists and has been selected. No duplicate record was created.", false);
        return true;
    }

    private void SaveNewCustomer()
    {
        if (!EnsureCounterAccess()) return;
        if (!CanAddCustomer || !IsAddingCustomer)
        {
            SetStatus("Open the new customer form with current Customer access first.", true);
            return;
        }
        if (!NewCustomerEditor.LoadedSuccessfully)
        {
            SetStatus("Extra fields could not be loaded. Reopen the new customer form.", true);
            return;
        }

        var name = NewCustomerName.Trim();
        var isDoctor = IsAddingDoctor;
        var phone = NewCustomerPhone;
        var address = isDoctor ? NewCustomerAddress : null;
        var previousBuyerId = SelectedCustomer?.Id ?? 0;
        if (!_newCustomerSave.TryBegin())
        {
            SetStatus("Verify the previous customer creation before reopening Counter. Do not add it again.", true);
            return;
        }
        try
        {
            if (isDoctor && FindPossibleDuplicateDoctor(Doctors, name, phone, address) is { } duplicate)
            {
                SelectDoctor(duplicate);
                _newCustomerSave.CancelBeforeWrite();
                SetStatus("A matching Doctor is already listed and has been selected. If this is another Doctor with the same name, enter a distinct phone, or a distinct clinic/address when no phone is available.", false);
                return;
            }

            var saved = _services.Partners.CreateCustomer(_user, name, phone,
                isDoctor ? "doctor" : "normal", NewCustomerEditor.AnswerValues(), NewCustomerEditor.StagedPhotoForSave(),
                address: address);
            if (!saved.Ok)
            {
                _newCustomerSave.ObserveFailure(saved);
                if (isDoctor && saved.NoCommitConfirmed
                    && RefreshAndSelectPossibleDuplicateDoctor(name, phone, address)) return;
                SetStatus(saved.Error ?? "The customer/Doctor save outcome is unconfirmed. Verify before retrying.", true);
                return;
            }
            _newCustomerSave.AcknowledgeCommit();
            IsAddingCustomer = false;
            IsAddingDoctor = false;
            NewCustomerName = NewCustomerPhone = NewCustomerAddress = string.Empty;
            NewCustomerEditor.LoadNew();
            int? selectedId;
            var buyerRestored = !isDoctor || SelectedCustomer?.Id == previousBuyerId;
            if (isDoctor)
            {
                // Do not call LoadLookups here: it resets the selected buyer and clears the typed
                // redemption amount. A Doctor is only prescription attribution, so refresh just the
                // customer book and append the new Doctor without changing the cart's checkout state.
                var customerLookup = _services.Partners.GetCustomers(actor: _user);
                var doctor = customerLookup.Ok && customerLookup.Value is not null
                    ? customerLookup.Value.FirstOrDefault(person => person.Id == saved.Value
                        && string.Equals(person.Category, "doctor", StringComparison.OrdinalIgnoreCase))
                    : null;
                if (doctor is not null)
                {
                    var customerRow = Customers.FirstOrDefault(person => person.Id == doctor.Id);
                    if (customerRow is null)
                    {
                        customerRow = doctor;
                        Customers.Add(customerRow);
                    }

                    var doctorRow = Doctors.FirstOrDefault(person => person.Id == doctor.Id);
                    if (doctorRow is null)
                    {
                        doctorRow = customerRow;
                        Doctors.Add(doctorRow);
                    }
                    SelectedDoctor = doctorRow;
                }
                selectedId = SelectedDoctor?.Id;
                buyerRestored = SelectedCustomer?.Id == previousBuyerId;
            }
            else
            {
                LoadLookups();
                SelectedCustomer = Customers.FirstOrDefault(person => person.Id == saved.Value);
                selectedId = SelectedCustomer?.Id;
            }

            var selectionSucceeded = isDoctor
                ? selectedId == saved.Value && buyerRestored
                : _lastLookupsSucceeded && selectedId == saved.Value;
            if (!selectionSucceeded || !NewCustomerEditor.LoadedSuccessfully)
            {
                SetStatus(isDoctor
                    ? "SAVED. Doctor #" + saved.Value + " was created, but the Doctor picker or add form could not be confirmed. Verify the Doctor list; do not add it again. The buyer, points and cart were not changed."
                    : "SAVED. Customer #" + saved.Value + " was created, but could not be selected. Verify the list and select the correct customer; do not add it again. The cart was not cleared.", true);
                return;
            }
            SetStatus(isDoctor
                ? "Added " + name + " as a Doctor and selected for prescription only. Buyer, loyalty points and cart remain unchanged."
                : "Added " + name + " - the khata starts at zero. Pick them on a credit bill.", false);
            _newCustomerSave.CompleteReset();
        }
        catch (Exception exception)
        {
            _newCustomerSave.ObserveException();
            _services.Log.Error("Counter customer creation did not finish its UI flow.", exception);
            SetStatus(_newCustomerSave.WasAcknowledged
                ? "SAVED. The customer was created, but Counter did not finish refreshing. Verify before reopening; do not add it again. The cart was not cleared."
                : "Customer save outcome is unconfirmed. Verify records and gallery before reopening; do not add it again. The cart was not cleared.", true);
        }
    }

    private void SetStatus(string message, bool isError)
    {
        StatusMessage = message;
        IsStatusError = isError;
    }

    /// <summary>D-125: the managed unit row owns the counter step. Unknown/missing units keep the 0.25 default.</summary>
    private readonly Dictionary<string, (bool WholeOnly, double Step)> _unitRules = new(StringComparer.OrdinalIgnoreCase);

    private static string NormalizeUnitKey(string? value) =>
        string.Join(" ", (value ?? string.Empty).Trim()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .ToLowerInvariant();

    private void RefreshUnitRules()
    {
        _unitRules.Clear();
        // The counter reads its rules from the managed list; if the read fails, the counter keeps the
        // documented defaults (0.25, fractions allowed) and every stock/sale guard still applies.
        var result = _services.Products.GetUnits(activeOnly: false);
        if (result.Ok && result.Value is not null)
        {
            foreach (var unit in result.Value)
            {
                _unitRules[NormalizeUnitKey(unit.Name)] = (unit.WholeOnly, unit.QtyStep);
            }
        }
    }

    private bool IsWholeBaseUnit(Product? product)
        => product is not null && _unitRules.TryGetValue(NormalizeUnitKey(product.BaseUnit), out var rule) && rule.WholeOnly;

    private double StepFor(PosCartLine line, Product? product)
    {
        var selected = NormalizeUnitKey(line.Unit);
        if (selected is "box" or "strip")
        {
            return 1d; // packs always move as whole packs
        }

        if (product is not null && _unitRules.TryGetValue(NormalizeUnitKey(product.BaseUnit), out var rule))
        {
            return QuantityStep.Effective(rule.Step, rule.WholeOnly);
        }

        return QuantityStep.DefaultStep;
    }

    private double DemandBase(Product product, PosCartLine line, double quantity)
        => quantity * product.QuantityPerSelectedUnit(line.Unit);

    private double OthersDemandBase(Product product, PosCartLine line)
        => Cart.Where(other => !ReferenceEquals(other, line) && other.ProductId == line.ProductId)
            .Sum(other => DemandBase(product, other, other.Quantity));

    private bool TryAcceptQuantity(PosCartLine line, Product product, double quantity, double othersBase, out string error)
    {
        error = string.Empty;
        if (!double.IsFinite(quantity) || quantity <= 0d)
        {
            error = $"{product.Name}: the quantity must be a number above zero.";
            return false;
        }

        if (quantity > QuantityStep.MaxQuantity)
        {
            error = $"{product.Name}: that quantity is far above any pharmacy stock.";
            return false;
        }

        var demand = DemandBase(product, line, quantity);
        if (IsWholeBaseUnit(product) && !QuantityStep.IsWholeNumber(demand))
        {
            error = $"{product.Name}: only whole {Packs.Display(product.BaseUnit)} quantities are allowed for this unit.";
            return false;
        }

        if (!QuantityStep.WithinStock(othersBase + demand, product.StockBase))
        {
            var perUnit = product.QuantityPerSelectedUnit(line.Unit);
            var room = Math.Max(0d, (product.StockBase - othersBase) / Math.Max(1d, perUnit));
            error = $"{product.Name}: not enough stock. What is left for this line: {Qty.Edit(room)} {Packs.Display(line.Unit)}.";
            return false;
        }

        return true;
    }

    /// <summary>Commits the typed quantity (Enter / lost focus / before a step button). Never silently zeroes a line.</summary>
    private bool CommitLineQuantity(PosCartLine line, bool interactive, out bool removedLine)
    {
        removedLine = false;
        var product = _catalog.FirstOrDefault(p => p.Id == line.ProductId);
        if (product is null)
        {
            SetStatus($"{line.Name}: the product is no longer on the counter list; refresh before changing quantities.", true);
            line.QuantityEditor = Qty.Edit(line.Quantity);
            return false;
        }

        var othersBase = OthersDemandBase(product, line);
        var evaluated = QuantityStep.Evaluate(line.QuantityEditor);
        switch (evaluated.Status)
        {
            case QuantityEditStatus.Ok:
                if (!TryAcceptQuantity(line, product, evaluated.Value, othersBase, out var error))
                {
                    SetStatus(error, true);
                    if (!interactive)
                    {
                        line.QuantityEditor = Qty.Edit(line.Quantity);
                    }

                    return false;
                }

                line.Quantity = evaluated.Value;
                line.QuantityEditor = Qty.Edit(evaluated.Value);
                Recalculate();
                return true;
            case QuantityEditStatus.Zero:
                if (!interactive)
                {
                    line.QuantityEditor = Qty.Edit(line.Quantity);
                    SetStatus($"{line.Name}: a typed 0 never removes a row by itself — press Enter and confirm, or press − to step down.", true);
                    return false;
                }

                if (MessageBox.Show($"This sets the quantity to zero. Remove {line.Name} from the cart?",
                        "Quantity 0", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
                {
                    RemoveSelected(line);
                    removedLine = true;
                    SetStatus($"{line.Name} removed from the cart.", false);
                    return true;
                }

                line.QuantityEditor = Qty.Edit(line.Quantity);
                return false;
            case QuantityEditStatus.Empty:
                line.QuantityEditor = Qty.Edit(line.Quantity);
                SetStatus($"{line.Name}: type a quantity first. An empty box never becomes zero.", true);
                return false;
            case QuantityEditStatus.TooLarge:
                line.QuantityEditor = Qty.Edit(line.Quantity);
                SetStatus($"{line.Name}: that quantity is far above any pharmacy stock.", true);
                return false;
            default:
                line.QuantityEditor = Qty.Edit(line.Quantity);
                SetStatus($"{line.Name}: enter a decimal like 0.75 or 2. A negative quantity is not allowed.", true);
                return false;
        }
    }

    /// <summary>One press of + or −: the line steps by the managed unit's step, never by an arbitrary amount.</summary>
    private bool StepLine(PosCartLine? line, int direction)
    {
        if (_isCompletingSale || !EnsureCounterAccess() || IsBlocked)
        {
            SetStatus("The counter is not ready right now.", true);
            return false;
        }

        if (line is null || !Cart.Contains(line))
        {
            SetStatus("Select a cart row to change its quantity.", true);
            return false;
        }

        var product = _catalog.FirstOrDefault(p => p.Id == line.ProductId);
        if (product is null)
        {
            SetStatus($"{line.Name}: the product is no longer on the counter list; refresh before changing quantities.", true);
            return false;
        }

        // A dirty editor is committed (or refused) before the button moves anything.
        var typed = (line.QuantityEditor ?? string.Empty).Trim();
        if (!string.Equals(typed, Qty.Edit(line.Quantity), StringComparison.Ordinal))
        {
            if (!CommitLineQuantity(line, interactive: true, out _))
            {
                return false;
            }

            if (!Cart.Contains(line))
            {
                return true; // the typed zero was confirmed as a removal
            }
        }

        var step = StepFor(line, product);
        var next = QuantityStep.Advance(line.Quantity, step, direction);
        if (next <= 0d)
        {
            if (MessageBox.Show($"This reaches zero. Remove {line.Name} from the cart?",
                    "Quantity 0", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
            {
                RemoveSelected(line);
                SetStatus($"{line.Name} removed from the cart.", false);
            }

            return true;
        }

        var othersBase = OthersDemandBase(product, line);
        if (!TryAcceptQuantity(line, product, next, othersBase, out var error))
        {
            SetStatus(error, true);
            line.QuantityEditor = Qty.Edit(line.Quantity);
            return false;
        }

        line.Quantity = next;
        line.QuantityEditor = Qty.Edit(next);
        Recalculate();
        return true;
    }

    /// <summary>Enter / lost focus: commit the typed quantity. An empty or invalid box never becomes a quantity.</summary>
    public bool CommitLineQuantityFromEditor(PosCartLine? line, bool interactive)
    {
        if (_isCompletingSale || !EnsureCounterAccess() || IsBlocked) return false;
        if (line is null || !Cart.Contains(line)) return false;
        return CommitLineQuantity(line, interactive, out _);
    }

    /// <summary>Escape: put the committed quantity back on screen.</summary>
    public void RevertLineQuantityEditor(PosCartLine? line)
    {
        if (line is null) return;
        line.QuantityEditor = Qty.Edit(line.Quantity);
    }

    /// <summary>+ press on a cart row.</summary>
    public bool IncreaseLineQuantity(PosCartLine? line) => StepLine(line, +1);

    /// <summary>− press on a cart row.</summary>
    public bool DecreaseLineQuantity(PosCartLine? line) => StepLine(line, -1);


}

/// <summary>One cart line. Quantities are double because the schema stores REAL.</summary>
public sealed class PosCartLine : ObservableObject
{
    private double _quantity;
    private string _quantityEditor = "1";
    private string _rateText = "0";
    private string _grossText = "—";
    private string _discountText = "—";
    private string _discountPercentText = "—";
    private string _netText = "—";

    public int ProductId { get; init; }

    public string Name { get; init; } = string.Empty;

    public string Unit { get; init; } = "unit";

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

    /// <summary>Ordinary retail in paisa, used only to distinguish untouched and custom rates.</summary>
    public long GuideRatePaisa { get; init; }

    /// <summary>
    /// The medicine's **own saved selling rate** for this line's unit at the moment the line was
    /// added (before any counter edit). This is the reference the owner means by "original price":
    /// a 5 g item saved at Rs 300 and typed down to Rs 250 must still show 300 as the original -
    /// never 500, and never a number that moves with the edit. It is a copy, so changing the rate
    /// later cannot rewrite it.
    /// </summary>
    public long SavedRatePaisa { get; init; }

    /// <summary>
    /// The product's own **master** retail rate in paisa, as stored on the products row (one base
    /// unit). This is what "save this price permanently" would change, and what the counter reads
    /// to warn when the item's saved rate is already lower than the typed one. Kept separately
    /// from <see cref="SavedRatePaisa"/> because the guide rate is per the selected unit/loyalty
    /// tier while the master price is one number per medicine.
    /// </summary>
    public long MasterRetailPaisa { get; set; }

    /// <summary>Editable rupees per selected unit; SaleService converts and verifies the final rate.</summary>
    public string RateText
    {
        get => _rateText;
        set
        {
            if (SetProperty(ref _rateText, value))
            {
                RateChanged?.Invoke();
            }
        }
    }

    public string PricingMode { get; set; } = "normal";
    public string LineDiscountBasis { get; set; } = "profit";
    public decimal LineDiscountPercent { get; set; }
    public string PricingLabel => PricingMode == "normal" ? "Bill discount" : PricingMode == "manual"
        ? "Final rate · no bill discount" : $"{LineDiscountPercent:0.##}% {LineDiscountBasis} · no bill discount";
    public void NotifyPricing() => OnPropertyChanged(nameof(PricingLabel));

    public Action? RateChanged { get; init; }

    public double Quantity
    {
        get => _quantity;
        set
        {
            if (SetProperty(ref _quantity, value))
            {
                OnPropertyChanged(nameof(QuantityText));
            }
        }
    }

    /// <summary>Inline editor text; committing is owned by the view-model, never by the binding.</summary>
    public string QuantityEditor
    {
        get => _quantityEditor;
        set => SetProperty(ref _quantityEditor, value);
    }

    public string QuantityText => Qty.Format(Quantity);

    /// <summary>
    /// **Original Rs**: Qty × the medicine's saved rate - what the shelf price says the line is
    /// worth before the counter touches anything. A typed-down rate lowers Final, never this.
    /// </summary>
    public string GrossText { get => _grossText; private set => SetProperty(ref _grossText, value); }

    /// <summary>
    /// **Discount Rs**: original − final. It therefore combines a typed-down rate and this line's
    /// own discount, which is exactly the money taken off the shelf price on this line.
    /// </summary>
    public string DiscountText { get => _discountText; private set => SetProperty(ref _discountText, value); }

    /// <summary>**Discount %**: that same amount as a percentage of Original Rs.</summary>
    public string DiscountPercentText { get => _discountPercentText; private set => SetProperty(ref _discountPercentText, value); }

    /// <summary>**Final Rs**: what this line actually costs the customer (after its own discount, before bill-level extras).</summary>
    public string NetText { get => _netText; private set => SetProperty(ref _netText, value); }

    /// <summary>The final amount of this line in paisa, exactly as the quote stated it.</summary>
    public long FinalPaisa { get; private set; }

    public string UnitLabel => Packs.Display(Unit);

    /// <summary>
    /// Fills the four money cells from ONE pair of integers - the shelf value and the line's real
    /// total - so the four numbers can never disagree with each other or with the subtotal.
    /// </summary>
    public void SetLineAmounts(long originalPaisa, long finalPaisa)
    {
        // All three derive from one pair of integers, in Core, where the tests can see them.
        var (original, discount, percent) = LineMoneyDisplay.Texts(originalPaisa, finalPaisa);
        GrossText = original;
        DiscountText = discount;
        DiscountPercentText = percent;
        NetText = Money.Format(finalPaisa);
        FinalPaisa = finalPaisa;
    }

    /// <summary>Access loss / quote failure: the money cells show dashes, never stale numbers.</summary>
    public void MaskLineAmounts()
    {
        GrossText = "—";
        DiscountText = "—";
        DiscountPercentText = "—";
        NetText = "—";
        FinalPaisa = 0;
    }
}

/// <summary>
/// One row of the "parked carts" list. It owns its two buttons so the DataTemplate stays dumb; the
/// real work is in PosViewModel, because a row must not talk to a service on its own.
/// </summary>
public sealed class HeldCartRow
{
    public HeldCartRow(HeldCartSummary summary, Action<HeldCartRow> resume, Action<HeldCartRow> discard)
    {
        Id = summary.Id;
        Code = summary.Code;
        TotalLabel = summary.TotalLabel;
        ItemsLabel = summary.ItemsLabel;
        WhenLabel = summary.WhenLabel;
        CustomerLabel = summary.CustomerLabel;

        ResumeCommand = new RelayCommand(() => resume(this));
        DiscardCommand = new RelayCommand(() => discard(this));
    }

    public int Id { get; }

    public string Code { get; }

    public string TotalLabel { get; }

    public string ItemsLabel { get; }

    public string WhenLabel { get; }

    public string CustomerLabel { get; }

    public RelayCommand ResumeCommand { get; }

    public RelayCommand DiscardCommand { get; }
}
