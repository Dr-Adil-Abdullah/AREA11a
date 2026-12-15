using System.Collections.ObjectModel;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

/// <summary>
/// Customers (F-27, Spec 17.3, 13.5): the khata book.
///
/// Left: every customer with their udhaar, searchable by name or phone. Right: one customer's page -
/// the balance, the limit, the stars, every bill, collection and return, and the box where money is
/// received.
///
/// The line at the bottom of the page is the one this screen exists for: **"Books match"** when the
/// stored khata equals its own history. When it does not, the page says so in red and prints the
/// difference - a balance the app cannot explain is worse than no balance at all.
///
/// No rule lives here. CustomerLedgerService explains an advance, writes the collection into
/// `payments`, and rebuilds the running balance with the same clamps the rest of the app uses.
/// </summary>
public sealed class CustomersViewModel : ObservableObject, IEmptyPage
{
    /// <summary>
    /// Why this page has nothing on it, in the shop's words (v0.33.0, D-89). **Null when it
    /// has rows**, so nothing in this page has to keep a second flag in step with its list.
    /// </summary>
    public EmptyHint? EmptyHint => EmptyPage.When(
        Customers.Count == 0,
        "Customers",
        searched: SearchText.Trim().Length > 0);

    /// <summary>
    /// Point C (owner, 2026-12-03): the second New door - the one inside the list box - is shown
    /// only while the list is genuinely empty. A search that finds nothing is NOT an empty shop,
    /// so it does not bring the door back. Recomputed from the list, never a stored flag.
    /// </summary>
    public bool ShowEmptyListDoor =>
        OneNewButton.OnlyWhenNothingMatches(Customers.Count, SearchText.Trim().Length > 0 || OnlyCredit);

    private readonly PostingAttemptGuard _newRecordSave = new();
    private readonly PostingAttemptGuard _editRecordSave = new();
    private readonly AppServices _services;
    private readonly User _user;
    private readonly Action? _onChanged;

    private string _searchText = string.Empty;
    private string _amountText = string.Empty;
    private string _note = string.Empty;

    // The month box starts at the month we are in: the commonest statement is "this month".
    private string _statementMonth = Clock.MonthKey();
    private int _lastPaymentId;
    private bool _canPrintReceipt;
    private string _statusText = "Search by name, either phone, address or area, or tick 'Only with udhaar' to see who owes money.";
    private bool _isStatusError;
    private bool _onlyCredit;
    private bool _hasCustomer;
    private bool _booksMatch = true;
    private string _booksLabel = "Pick a customer to see the khata.";
    private string _nameText = string.Empty;
    private string? _headerPhoto;
    private string _phoneText = string.Empty;
    private string _addressText = string.Empty;
    private string _categoryText = string.Empty;
    private string _balanceText = "Rs 0";
    private string _limitText = "-";
    private string _starsText = "-";
    private string _pointsText = "-";
    private string _billsText = "-";
    private string _lifetimeText = "Rs 0";
    private string _profitText = "Rs 0";
    private string _returnsText = "Rs 0";
    private string _lastBillText = "-";
    private CustomerSummary? _selected;
    private List<CustomerSummary> _printSelection = new();
    private bool _canPrintSelection;
    private bool _accessAllowed = true;
    private bool? _profitKnown;

    private bool _isAdding;
    private string _newName = string.Empty;
    private string _newPhone = string.Empty;
    private string _newPhone2 = string.Empty;
    private string _newAddress = string.Empty;
    private string _newCategory = "Normal";
    private Place? _newPlace;
    private string _newPlaceText = string.Empty;
    private string _newLimitText = string.Empty;
    private string _newNoteText = string.Empty;
    private string _newNoteMoreText = string.Empty;
    private bool _newNoteExpanded;

    private bool _isEditing;
    private int _editingCustomerId;
    private bool _lastCustomerLoadSucceeded;
    private bool _collectInProgress;
    private readonly PostingAttemptGuard _collectionPosting = new();

    /// <summary>Portion 4: durable identity of the collection attempt this form state represents.</summary>
    private string _collectionOperationId = Guid.NewGuid().ToString("N");
    private string _editName = string.Empty;
    private string _editPhone = string.Empty;
    private string _editPhone2 = string.Empty;
    private string _editAddress = string.Empty;
    private string _editCategory = "Normal";
    private string _editLimitText = string.Empty;
    // Point G: the note can be corrected too - it was typed on the new-customer card and there was
    // no way back to it. Split into "one line" + "the rest" exactly like the supplier's note.
    private string _editNoteText = string.Empty;
    private string _editNoteMoreText = string.Empty;
    private bool _editNoteExpanded;

    public CustomersViewModel(AppServices services, User user, Action? onChanged = null)
    {
        _services = services;
        _user = user;
        _onChanged = onChanged;

        RefreshCommand = new RelayCommand(Load);
        OwnerKhataCommand = new RelayCommand(OpenOwnerKhata, () => CanOpenOwnerKhata);
        PhotosCommand = new RelayCommand(OpenPhotos);

        Editor = new CustomFieldsEditorViewModel(services, user, CustomFieldEntity.Customer);
        NewEditor = new CustomFieldsEditorViewModel(services, user, CustomFieldEntity.Customer, saveWithParent: true);
        EditEditor = new CustomFieldsEditorViewModel(services, user, CustomFieldEntity.Customer, saveWithParent: true);
        CollectCommand = new RelayCommand(Collect);
        StatementCommand = new RelayCommand(PrintStatement);
        PrintSelectionCommand = new RelayCommand(PrintSelection);
        PreviewCommand = new RelayCommand(Preview);
        WhatsAppStatementCommand = new RelayCommand(SendStatementOnWhatsApp);
        WhatsAppProfileCommand = new RelayCommand(SendProfileOnWhatsApp);
        MonthStatementCommand = new RelayCommand(PrintMonthStatement);
        PrintWindowsCommand = new RelayCommand(PrintWindows);
        ReceiptCommand = new RelayCommand(PrintReceipt);
        EditCommand = new RelayCommand(BeginEdit);
        SaveEditCommand = new RelayCommand(SaveEdit);
        CancelEditCommand = new RelayCommand(CancelEdit);
        EditNoteMoreCommand = new RelayCommand(() => EditNoteExpanded = !EditNoteExpanded);
        AddNewCommand = new RelayCommand(BeginAdd);
        SaveNewCommand = new RelayCommand(SaveNew);
        CancelNewCommand = new RelayCommand(CancelAdd);
        AddPlaceCommand = new RelayCommand(AddNewPlace);
        MoreNoteCommand = new RelayCommand(ToggleNoteMore);

        Load();
    }

    public ObservableCollection<CustomerSummary> Customers { get; } = new();

    public ObservableCollection<LedgerLine> Lines { get; } = new();

    public RelayCommand PrintWindowsCommand { get; }

    public RelayCommand RefreshCommand { get; }

    /// <summary>Owner-only explicit route to the marked account; it is not an ordinary list entry.</summary>
    public RelayCommand OwnerKhataCommand { get; }

    public bool CanOpenOwnerKhata => _user.IsOwner && _accessAllowed;

    /// <summary>The photo gallery of the customer on the page (F-41, D-21).</summary>
    public RelayCommand PhotosCommand { get; }

    /// <summary>The owner's own questions for a customer (F-42) - drawn only if he made any.</summary>
    public CustomFieldsEditorViewModel Editor { get; }
    public CustomFieldsEditorViewModel NewEditor { get; }
    public CustomFieldsEditorViewModel EditEditor { get; }

    public RelayCommand CollectCommand { get; }

    public RelayCommand StatementCommand { get; }

    /// <summary>Portion 11: the ticked customers, as one bulk job (the "Print selected" button).</summary>
    public RelayCommand PrintSelectionCommand { get; }

    /// <summary>Portion 11: the exact paper text on the screen before anything prints.</summary>
    public RelayCommand PreviewCommand { get; }

    /// <summary>Portion 12: the open statement as WhatsApp text plus a PDF the owner attaches by hand.</summary>
    public RelayCommand WhatsAppStatementCommand { get; }

    /// <summary>Portion 12: the short khata nudge (who owes what) as WhatsApp text, no file.</summary>
    public RelayCommand WhatsAppProfileCommand { get; }

    public RelayCommand MonthStatementCommand { get; }

    /// <summary>Prints the slip of the money received most recently on this page (F-49).</summary>
    public RelayCommand ReceiptCommand { get; }

    public RelayCommand EditCommand { get; }

    public RelayCommand SaveEditCommand { get; }

    public RelayCommand CancelEditCommand { get; }

    /// <summary>«مزید» on the edit card: the rest of the note, kept as the same note.</summary>
    public RelayCommand EditNoteMoreCommand { get; }

    /// <summary>Opens the "new customer" card - the form the owner asked for (D-50).</summary>
    public RelayCommand AddNewCommand { get; }

    public RelayCommand SaveNewCommand { get; }

    public RelayCommand CancelNewCommand { get; }

    /// <summary>The three words the products table uses for rates - shown as typed, stored in lower case.</summary>
    public IReadOnlyList<string> Categories { get; } = new[] { "Normal", "VIP", "Doctor" };

    /// <summary>The limit is money: the owner or a specifically delegated user may change it.</summary>
    public bool CanEditLimit => _accessAllowed && _services.Permissions.Can(_user, Modules.CustomersCreditLimit);

    public bool CanCollect => _accessAllowed;

    public bool IsNotAllowed => !CanCollect;

    public string SearchText
    {
        get => _searchText;
        set
        {
            // Point C: typing narrows the list, so an empty answer is "nothing matches" and the
            // second New door must not appear as if the shop were new.
            if (SetProperty(ref _searchText, value)) OnPropertyChanged(nameof(ShowEmptyListDoor));
        }
    }

    public bool OnlyCredit
    {
        get => _onlyCredit;
        set
        {
            if (SetProperty(ref _onlyCredit, value))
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

    public AccountPaymentChoice PaymentChoice { get; } = new(CustomerLedgerService.CollectionMethods, "Receiving wallet");

    public string Note
    {
        get => _note;
        set => SetProperty(ref _note, value);
    }

    /// <summary>The month for the monthly statement, `2026-10`. Empty means every movement.</summary>
    public string StatementMonth
    {
        get => _statementMonth;
        set => SetProperty(ref _statementMonth, value);
    }

    /// <summary>The last collection on this page - what the Receipt button prints.</summary>
    public int LastPaymentId
    {
        get => _lastPaymentId;
        private set => SetProperty(ref _lastPaymentId, value);
    }

    public bool CanPrintReceipt
    {
        get => _canPrintReceipt;
        private set => SetProperty(ref _canPrintReceipt, value);
    }

    public CustomerSummary? Selected
    {
        get => _selected;
        set
        {
            var differentCustomer = _selected?.Id != value?.Id;
            if (SetProperty(ref _selected, value))
            {
                if (differentCustomer)
                {
                    PaymentChoice.Wallet = null;
                    LastPaymentId = 0;
                    CanPrintReceipt = false;
                }
                ShowCustomer();
            }
        }
    }

    /// <summary>True when two or more customers are ticked for the bulk buttons.</summary>
    public bool CanPrintSelection
    {
        get => _canPrintSelection;
        private set => SetProperty(ref _canPrintSelection, value);
    }

    /// <summary>
    /// The list's ticked rows, carried over by the code-behind (a list cannot bind its own
    /// multi-selection). Only ids are kept: the paper is rebuilt from the database at print time.
    /// </summary>
    public void SetPrintSelection(IEnumerable<CustomerSummary> rows)
    {
        _printSelection = (rows ?? Enumerable.Empty<CustomerSummary>()).Where(row => row is not null).Distinct().ToList();
        CanPrintSelection = _printSelection.Count > 1;
    }

    public bool HasCustomer
    {
        get => _hasCustomer;
        private set
        {
            if (SetProperty(ref _hasCustomer, value))
            {
                OnPropertyChanged(nameof(IsViewing));
            }
        }
    }

    /// <summary>
    /// True while the "new customer" card is open. Adding and correcting never show together, so a
    /// half-typed correction can never be saved as a new person by mistake.
    /// </summary>
    public bool IsAdding
    {
        get => _isAdding;
        private set
        {
            if (SetProperty(ref _isAdding, value))
            {
                OnPropertyChanged(nameof(IsViewing));
                OnPropertyChanged(nameof(CanOpenAddForm));
            }
        }
    }

    public RelayCommand AddPlaceCommand { get; }

    public RelayCommand MoreNoteCommand { get; }

    /// <summary>
    /// Owner's point D: the name typed beside the place dropdown becomes a real line in the list and
    /// is chosen immediately - "add a name on the spot, no second window". A name that already exists
    /// is reused (the service returns the existing row), so "lahore" never becomes a second Lahore.
    /// </summary>
    private void AddNewPlace()
    {
        if (!UpdateAccess()) return;
        var result = _services.Places.Ensure(_user, PlaceKind.Customer, NewPlaceText);
        if (!result.Ok || result.Value is null)
        {
            NewPlaceStatus = result.Error ?? "That place could not be saved.";
            return;
        }

        var place = result.Value;
        // Reload so the list is the database's answer, not a local guess, then keep the same line
        // chosen (Ensure may have returned a row that was already there).
        ReloadNewPlaces();
        NewPlace = NewPlaces.FirstOrDefault(row => row.Id == place.Id) ?? NewPlaces.FirstOrDefault();
        NewPlaceText = string.Empty;
        NewPlaceStatus = "Saved: " + place.Name + ". It is chosen below.";
    }

    private void ReloadNewPlaces()
    {
        NewPlaces.Clear();
        var list = _services.Places.List(PlaceKind.Customer);
        if (!list.Ok || list.Value is null) return;
        foreach (var place in list.Value) NewPlaces.Add(place);
        // Keep "no place" reachable AND visible: a person may genuinely not know the area, and a
        // blank box with nothing chosen is what handed the previous customer's area to the next one.
        PlaceWords.NoPlace(NewPlaces);
        var chosen = NewPlace?.Id ?? 0;
        NewPlace = NewPlaces.FirstOrDefault(row => row.Id == chosen) ?? NewPlaces[0];
    }

    /// <summary>"مزید" opens the long box; the short line above it is never hidden.</summary>
    private void ToggleNoteMore() => NewNoteExpanded = !NewNoteExpanded;

    /// <summary>The "+ New" button is dead while a card is already open - one card at a time.</summary>
    public bool CanOpenAddForm => !_isAdding && !_isEditing;

    /// <summary>True while the correction form is open; the khata book steps aside for it.</summary>
    public bool IsEditing
    {
        get => _isEditing;
        private set
        {
            if (SetProperty(ref _isEditing, value))
            {
                OnPropertyChanged(nameof(IsViewing));
                OnPropertyChanged(nameof(CanOpenAddForm));
            }
        }
    }

    public bool IsViewing => _hasCustomer && !_isEditing && !_isAdding;

    /// <summary>No card is open: the page shows the khata book and the history.</summary>
    public bool IsBrowsing => !_isAdding && !_isEditing;

    public string EditName
    {
        get => _editName;
        set => SetProperty(ref _editName, value);
    }

    public string EditPhone
    {
        get => _editPhone;
        set => SetProperty(ref _editPhone, value);
    }

    public string EditPhone2
    {
        get => _editPhone2;
        set => SetProperty(ref _editPhone2, value);
    }

    public string EditAddress
    {
        get => _editAddress;
        set => SetProperty(ref _editAddress, value);
    }

    public string EditCategory
    {
        get => _editCategory;
        set => SetProperty(ref _editCategory, value);
    }

    public string EditLimitText
    {
        get => _editLimitText;
        set => SetProperty(ref _editLimitText, value);
    }

    public string EditNoteText
    {
        get => _editNoteText;
        set => SetProperty(ref _editNoteText, value);
    }

    public string EditNoteMoreText
    {
        get => _editNoteMoreText;
        set => SetProperty(ref _editNoteMoreText, value);
    }

    public bool EditNoteExpanded
    {
        get => _editNoteExpanded;
        set
        {
            if (SetProperty(ref _editNoteExpanded, value)) OnPropertyChanged(nameof(EditNoteMoreLabel));
        }
    }

    public string EditNoteMoreLabel => EditNoteExpanded ? "کم کریں" : "مزید";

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

    /// <summary>The cover photo of the shown customer, or null for initials (D-127 person card).</summary>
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

    public string CategoryText
    {
        get => _categoryText;
        private set => SetProperty(ref _categoryText, value);
    }

    public string BalanceText
    {
        get => _balanceText;
        private set => SetProperty(ref _balanceText, value);
    }

    public string LimitText
    {
        get => _limitText;
        private set => SetProperty(ref _limitText, value);
    }

    public string StarsText
    {
        get => _starsText;
        private set => SetProperty(ref _starsText, value);
    }

    public string PointsText
    {
        get => _pointsText;
        private set => SetProperty(ref _pointsText, value);
    }

    public string BillsText
    {
        get => _billsText;
        private set => SetProperty(ref _billsText, value);
    }

    public string LifetimeText
    {
        get => _lifetimeText;
        private set => SetProperty(ref _lifetimeText, value);
    }

    public string ProfitText
    {
        get => _profitText;
        private set => SetProperty(ref _profitText, value);
    }

    public string ReturnsText
    {
        get => _returnsText;
        private set => SetProperty(ref _returnsText, value);
    }

    public string LastBillText
    {
        get => _lastBillText;
        private set => SetProperty(ref _lastBillText, value);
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

    // ----------------------------- the new customer card ------------------------------

    public string NewName
    {
        get => _newName;
        set => SetProperty(ref _newName, value);
    }

    public string NewPhone
    {
        get => _newPhone;
        set => SetProperty(ref _newPhone, value);
    }

    public string NewPhone2
    {
        get => _newPhone2;
        set => SetProperty(ref _newPhone2, value);
    }

    public string NewAddress
    {
        get => _newAddress;
        set => SetProperty(ref _newAddress, value);
    }

    public string NewCategory
    {
        get => _newCategory;
        set => SetProperty(ref _newCategory, value);
    }

    // ---------------- owner's point D: place, limit, note on the new-customer card ----------------

    /// <summary>The towns/areas offered by the list - customers only, never a supplier city.</summary>
    public ObservableCollection<Place> NewPlaces { get; } = new();

    /// <summary>The line chosen in the dropdown; null means "place not set".</summary>
    public Place? NewPlace
    {
        get => _newPlace;
        set
        {
            if (SetProperty(ref _newPlace, value)) OnPropertyChanged(nameof(NewPlaceChosen));
        }
    }

    /// <summary>A name typed beside the dropdown, added to the list without leaving the form.</summary>
    public string NewPlaceText
    {
        get => _newPlaceText;
        set => SetProperty(ref _newPlaceText, value);
    }

    private string _newPlaceStatus = string.Empty;

    /// <summary>What the Add button said, good or bad - never silent.</summary>
    public string NewPlaceStatus
    {
        get => _newPlaceStatus;
        private set => SetProperty(ref _newPlaceStatus, value);
    }

    public bool NewPlaceChosen => NewPlace is not null;

    /// <summary>
    /// The credit limit typed on the new card, in rupees as text. A positive value allows credit up
    /// to that ceiling; blank/0 blocks new net credit. An existing balance above a lowered limit is
    /// saved with a warning and is not changed.
    /// </summary>
    public string NewLimitText
    {
        get => _newLimitText;
        set => SetProperty(ref _newLimitText, value);
    }

    /// <summary>The owner's "note + مزید": a short line now, the rest behind More.</summary>
    public string NewNoteText
    {
        get => _newNoteText;
        set => SetProperty(ref _newNoteText, value);
    }

    public string NewNoteMoreText
    {
        get => _newNoteMoreText;
        set => SetProperty(ref _newNoteMoreText, value);
    }

    /// <summary>True when the long note box is open; the short line stays visible above it.</summary>
    public bool NewNoteExpanded
    {
        get => _newNoteExpanded;
        private set
        {
            if (SetProperty(ref _newNoteExpanded, value)) OnPropertyChanged(nameof(NewNoteMoreLabel));
        }
    }

    public string NewNoteMoreLabel => NewNoteExpanded ? "کم کریں" : "مزید";

    // ------------------------- the same place line on the editor -------------------------

    public ObservableCollection<Place> EditPlaces { get; } = new();

    public Place? EditPlace
    {
        get => _editPlace;
        set
        {
            if (SetProperty(ref _editPlace, value)) _editPlaceTouched = true;
        }
    }

    private Place? _editPlace;
    private bool _editPlaceTouched;
    private int _editPlaceId;

    private void ReloadEditPlaces()
    {
        EditPlaces.Clear();
        var list = _services.Places.List(PlaceKind.Customer);
        if (!list.Ok || list.Value is null) return;
        foreach (var place in list.Value) EditPlaces.Add(place);
    }

    public void Load()
    {
        _lastCustomerLoadSucceeded = false;
        if (!UpdateAccess()) return;
        var keep = Selected?.Id;
        var previousOwner = Selected is { IsOwner: true } selectedOwner ? selectedOwner : null;

        var result = _services.Ledger.List(_user, SearchText, OnlyCredit);

        Customers.Clear();

        if (!result.Ok)
        {
            ClearSensitiveData();
            SetStatus(result.Error ?? "The customers could not be loaded.", true);
            return;
        }

        foreach (var row in result.Value!)
        {
            Customers.Add(row);
        }

        var ownerLoadSucceeded = true;
        if (previousOwner is not null)
        {
            var owner = _services.Partners.GetOwnerCustomer(_user);
            if (owner.Ok && owner.Value is { } currentOwner && currentOwner.Id == previousOwner.Id)
            {
                Customers.Add(SummaryOf(currentOwner));
            }
            else
            {
                // Keep the displayed target instead of silently switching a refreshed account page
                // to an unrelated customer. The failed re-read blocks another collection.
                Customers.Add(previousOwner);
                ownerLoadSucceeded = false;
            }
        }

        PaymentChoice.Load(_services.Sales.KnownOnlineTags());
        _lastCustomerLoadSucceeded = ownerLoadSucceeded;
        Selected = Customers.FirstOrDefault(row => row.Id == keep) ?? Customers.FirstOrDefault();
        OnPropertyChanged(nameof(ShowEmptyListDoor));

        if (Customers.Count == 0)
        {
            SetStatus(OnlyCredit
                ? "Nobody owes money right now."
                : "No customer matches that search.", false);
        }
    }

    private void OpenOwnerKhata()
    {
        if (!_user.IsOwner)
        {
            SetStatus("Only the owner can open the owner's khata.", true);
            return;
        }
        if (_collectInProgress || IsAdding || IsEditing)
        {
            SetStatus("Finish or cancel the current customer form or collection before opening the owner's khata.", true);
            return;
        }
        if (!UpdateAccess()) return;

        var result = _services.Partners.EnsureOwnerCustomer(_user);
        if (!result.Ok || result.Value is null)
        {
            SetStatus(result.Error ?? "The owner's khata could not be opened. Refresh and verify before retrying.", true);
            return;
        }

        var summary = SummaryOf(result.Value);
        var previous = Customers.FirstOrDefault(row => row.Id == summary.Id);
        if (previous is not null) Customers.Remove(previous);
        Customers.Add(summary);
        Selected = summary;
        OnPropertyChanged(nameof(EmptyHint));
        OnPropertyChanged(nameof(ShowEmptyListDoor));
        SetStatus("Owner's khata is open in the regular customer ledger. Its mark does not apply VIP pricing.", false);
    }

    private static CustomerSummary SummaryOf(Customer customer) => new()
    {
        Id = customer.Id,
        Name = customer.Name,
        Phone = customer.Phone,
        Phone2 = customer.Phone2,
        Address = customer.Address,
        Category = "normal",
        CreditLimitPaisa = customer.CreditLimitPaisa,
        BalancePaisa = customer.BalancePaisa,
        LoyaltyPoints = customer.LoyaltyPoints,
        IsOwner = true
    };

    /// <summary>Fills the page from the service - the numbers and the whole history.</summary>
    private void PrintWindows()
    {
        if (_collectInProgress || !UpdateAccess()) return;
        var paymentId = LastPaymentId;
        if (Selected is null || paymentId <= 0) { SetStatus("Receive a collection first.", true); return; }
        var built = _services.Ledger.PaymentReceipt(_user, paymentId);
        if (!built.Ok || built.Value is null)
        {
            SetStatus(built.Error ?? "The receipt could not be rebuilt.", true);
            return;
        }
        PrintPreviewDoor.Show(_services, built.Value, () => _services.Ledger.PaymentReceipt(_user, paymentId));
        SetStatus("Print preview closed.", false);
    }

    private void ShowCustomer()
    {
        Lines.Clear();
        ClearEditForm();
        Editor.Load(Selected?.Id ?? 0);

        ClearAccount();
        if (Selected is null) return;
        var page = _services.Ledger.Page(_user, Selected.Id);
        if (!page.Ok || page.Value is null)
        {
            ClearSensitiveData();
            BooksLabel = page.Error ?? "The account could not be loaded.";
            return;
        }
        var data = page.Value;
        var summary = data.Summary;
        HasCustomer = true;
        NameText = summary.Name;
        PhoneText = summary.ContactLabel;
        AddressText = summary.AddressLabel;
        CategoryText = summary.CategoryLabel;
        LimitText = summary.LimitText;
        StarsText = summary.StarsLabel + " " + summary.TitleLabel;
        PointsText = summary.PointsLabel;
        BillsText = summary.BillsCount.ToString();
        LifetimeText = summary.LifetimeText;
        ProfitText = summary.ProfitText;
        ReturnsText = summary.ReturnsText;
        LastBillText = summary.LastBillLabel;

        foreach (var line in data.Lines)
        {
            Lines.Add(line);
        }

        BalanceText = Money.Format(data.StoredPaisa);
        BooksMatch = data.BooksMatch;
        BooksLabel = data.BooksLabel;

        var covers = _services.Photos.CoversFor(_user, PhotoEntity.Customer, new[] { Selected.Id });
        HeaderPhoto = covers.TryGetValue(Selected.Id, out var cover) ? cover : null;
    }

    /// <summary>Opens the photo window for the customer whose khata is on the screen.</summary>
    private void OpenPhotos()
    {
        if (Selected is null)
        {
            SetStatus("Choose a customer first.", true);
            return;
        }

        PhotoWindow.Show(_services, _user, PhotoEntity.Customer, Selected.Id, Selected.Name);
    }

    private void Collect()
    {
        if (_collectInProgress) return;
        if (!_collectionPosting.Ready)
        {
            SetStatus("Previous collection needs verification. Do not receive again; check payment history/account/drawer before reopening the page.", true);
            return;
        }
        _collectInProgress = true;
        try
        {
            if (!UpdateAccess()) return;
            if (Selected is null)
            {
                SetStatus("Pick a customer first.", true);
                return;
            }

            if (!Money.TryParse(AmountText, out var rupees) || rupees <= 0)
            {
                SetStatus("Type the money received, for example 500.", true);
                return;
            }

            var customerId = Selected.Id;
            var name = Selected.Name;

            if (PaymentChoice.IsOnline && PaymentChoice.Wallet is null)
            {
                SetStatus("Select the receiving wallet before recording this collection.", true);
                return;
            }
            if (!_collectionPosting.TryBegin()) return;
            var result = _services.Ledger.Collect(_user, customerId, Money.ToPaisa(rupees), PaymentChoice.Method, Note, _collectionOperationId, tag: PaymentChoice.Wallet);

            if (!result.Ok)
            {
                _collectionPosting.ObserveFailure(result);
                if (!UpdateAccess()) return;
                SetStatus(result.Error ?? "The money could not be recorded.", true);
                return;
            }

            _collectionPosting.AcknowledgeCommit(); // Before any UI callback or cleanup.
            // The committed identity is consumed; the next collection is a fresh request.
            _collectionOperationId = Guid.NewGuid().ToString("N");
            PaymentChoice.Wallet = null;
            var savedWarnings = result.Warnings.Count > 0 ? " " + string.Join(" ", result.Warnings) : string.Empty;
            var collection = result.Value!;
            // Clear the authored amount immediately after commit, before callbacks/printing.
            try
            {
                if (collection is null) throw new InvalidOperationException("Acknowledged payment has no result.");
                AmountText = string.Empty;
                Note = string.Empty;
                Load();
                ShowCustomer();
                if (!_lastCustomerLoadSucceeded)
                {
                    SetStatus("SAVED. Collection was stored, but the account could not refresh. Do not receive again; refresh and check the payment history.", true);
                    return;
                }
                AmountText = string.Empty;
                Note = string.Empty;
                _onChanged?.Invoke();
                if (!UpdateAccess())
                {
                    SetStatus("SAVED. Collection was stored, but current access changed. Do not receive again; sign in or refresh to check the payment history.", true);
                    return;
                }
                LastPaymentId = collection.PaymentId;
                CanPrintReceipt = true;
                (bool Ok, string Message) printed = _services.Settings.GetBool("printer.autoPrint", true)
                    ? PrintPaymentReceipt(collection.PaymentId)
                    : (true, "Press Receipt for the paper.");
                // Part 5: a negative khata is not a typo - it is the customer's own money with us, and
                // the sentence has to say so. "Khata now Rs -1" alone would look like a fault.
                var advanceSaid = collection.AdvanceNote is null ? string.Empty : " " + collection.AdvanceNote;
                SetStatus("SAVED. " + name + ": " + Money.Format(collection.AmountPaisa) + " received (" + collection.Code
                          + "). Khata now " + Money.Format(collection.NewBalancePaisa) + "." + advanceSaid + " "
                          + printed.Message + savedWarnings, !printed.Ok);
                AmountText = string.Empty;
                Note = string.Empty;
                _collectionPosting.CompleteReset();
            }
            catch (Exception exception)
            {
                _services.Log.Error("Collection was committed but its page, callback or receipt could not finish.", exception);
                ClearSensitiveData();
                SetStatus("SAVED. Collection was stored, but the page or receipt could not finish. Do not receive again; refresh and check the payment history before reprinting.", true);
            }
        }
        catch (Exception exception)
        {
            var started = !_collectionPosting.Ready;
            _collectionPosting.ObserveException();
            _services.Log.Error("Collection attempt or UI callback failed.", exception);
            SetStatus(!started
                ? "No new payment was recorded. The input or access check could not finish; refresh before retrying."
                : _collectionPosting.WasAcknowledged
                ? "SAVED. Collection was stored, but the page could not finish. Do not receive again; verify history/account/drawer before reopening."
                : "The collection outcome is unconfirmed. Do not receive again; verify history/account/drawer before reopening.", true);
        }
        finally { _collectInProgress = false; }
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
        var result = ExternalDocumentDoor.PrintAccounts(_services, _user, new[] { Selected.Id }, supplier: false);
        SetStatus(result.Message, !result.Ok);
    }

    /// <summary>The explicit bulk button: always the ticked customers, whatever the setting says.</summary>
    private void PrintSelection()
    {
        if (!UpdateAccess()) return;
        if (_printSelection.Count < 2)
        {
            SetStatus("Tick two or more customers first (hold Ctrl and click).", true);
            return;
        }

        PrintBulk(_printSelection.Select(row => row.Id).ToList());
    }

    private void PrintBulk(List<int> ids)
    {
        if (!UpdateAccess()) return;
        var result = ExternalDocumentDoor.PrintAccounts(_services, _user, ids, supplier: false);
        SetStatus(result.Message, !result.Ok);
    }

    /// <summary>
    /// The paper text on the screen first: the ticked set when several are ticked, else the open
    /// customer's statement.
    /// </summary>
    private void Preview()
    {
        if (!UpdateAccess()) return;
        var ids = _printSelection.Count > 1 ? _printSelection.Select(row => row.Id).ToArray()
            : Selected is not null ? new[] { Selected.Id } : Array.Empty<int>();
        if (ids.Length == 0) { SetStatus("Pick an account first.", true); return; }
        var result = ExternalDocumentDoor.PrintAccounts(_services, _user, ids, supplier: false, preview: true);
        SetStatus(result.Message, !result.Ok);
    }

    /// <summary>
    /// The open customer's statement to WhatsApp: the statement text in the message, the same
    /// statement as a PDF file. The customer's own phone is dialled when the book has one.
    /// </summary>
    private void SendStatementOnWhatsApp()
    {
        if (!UpdateAccess()) return;
        if (Selected is null) { SetStatus("Pick an account first.", true); return; }
        var result = ExternalDocumentDoor.ShareAccount(_services, _user, Selected.Id, supplier: false);
        SetStatus(result.Message, !result.Ok);
    }

    /// <summary>The profile action shares the same confirmed, bounded external account; no cached whole-account nudge.</summary>
    private void SendProfileOnWhatsApp()
    {
        if (!UpdateAccess()) return;
        if (Selected is null) { SetStatus("Pick an account first.", true); return; }
        var result = ExternalDocumentDoor.ShareAccount(_services, _user, Selected.Id, supplier: false);
        SetStatus(result.Message, !result.Ok);
    }

    /// <summary>The old month field seeds a fresh explicit external period confirmation.</summary>
    private void PrintMonthStatement()
    {
        if (!UpdateAccess()) return;
        if (Selected is null) { SetStatus("Pick a customer first.", true); return; }
        // The old month field seeds an explicit custom range; confirmation/warning is still mandatory.
        var result = ExternalDocumentDoor.PrintAccounts(_services, _user, new[] { Selected.Id }, supplier: false, seedMonth: StatementMonth);
        SetStatus(result.Message, !result.Ok);
    }

    /// <summary>Prints the slip of the last collection on this page.</summary>
    private void PrintReceipt()
    {
        if (!UpdateAccess()) return;
        if (Selected is null || LastPaymentId <= 0)
        {
            SetStatus("Receive money first - the receipt belongs to a collection.", true);
            return;
        }

        var printed = PrintPaymentReceipt(LastPaymentId);
        SetStatus(printed.Message, !printed.Ok);
    }

    /// <summary>
    /// Builds and prints the PAY slip. A failure is a sentence, never an exception: the money has
    /// already been saved, and the cashier must still see that it was.
    /// </summary>
    private (bool Ok, string Message) PrintPaymentReceipt(int paymentId)
    {
        var receipt = _services.Ledger.PaymentReceipt(_user, paymentId);

        if (!receipt.Ok || receipt.Value is null)
        {
            return (false, "The receipt could not be built: " + (receipt.Error ?? "no reason given"));
        }

        var printed = _services.Printer.Print(receipt.Value);

        return printed.Ok
            ? (true, "Receipt printed.")
            : (false, "The receipt did not print: " + (printed.Error ?? "the printer did not answer"));
    }

    // ---------------------------- adding a customer ----------------------------

    /// <summary>
    /// Opens the blank card. The search box is left alone: the cashier may have typed "Ali" to check
    /// that the person really is new before pressing the button.
    /// </summary>
    private void BeginAdd()
    {
        if (!_newRecordSave.Ready)
        {
            SetStatus("Verify the previous customer creation before reopening this page. Do not add it again.", true);
            return;
        }
        if (!UpdateAccess()) return;
        if (!CanCollect)
        {
            SetStatus("You are not allowed to add customers.", true);
            return;
        }

        NewEditor.LoadNew();
        NewName = string.Empty;
        NewPhone = NewPhone2 = NewAddress = string.Empty;
        NewCategory = "Normal";
        // The form opens with no typed limit or note; the database's zero limit blocks new credit.
        ReloadNewPlaces();
        // Point G: the dropdown needs a real "nothing chosen" line, or the next customer silently
        // inherits the previous customer's area (found while testing this point).
        NewPlace = PlaceWords.NoPlace(NewPlaces);
        NewPlaceText = string.Empty;
        NewPlaceStatus = string.Empty;
        NewLimitText = string.Empty;
        NewNoteText = string.Empty;
        NewNoteMoreText = string.Empty;
        NewNoteExpanded = false;
        IsEditing = false;
        IsAdding = true;

        SetStatus("Type the name (and the phone, if they give it) and press Add customer.", false);
    }

    private void CancelAdd()
    {
        IsAdding = false;
        SetStatus(_newRecordSave.Ready ? "No customer was added."
            : "The previous customer save needs verification. Cancel did not undo it; do not add it again.", !_newRecordSave.Ready);
    }

    /// <summary>
    /// Creates the customer and puts them on the page with an empty khata. Every rule - the name
    /// length, the category word, the "this phone already belongs to someone" guard - lives in
    /// PartnerService, so the counter page and this page can never refuse differently.
    /// </summary>
    private void SaveNew()
    {
        if (!UpdateAccess()) return;
        if (!CanCollect || !IsAdding)
        {
            SetStatus("Open the new customer form with current Customer access first.", true);
            return;
        }
        if (!NewEditor.LoadedSuccessfully)
        {
            SetStatus("Extra fields could not be loaded. Reopen the new customer form.", true);
            return;
        }
        if (!_newRecordSave.TryBegin())
        {
            SetStatus("Verify the previous customer creation before reopening this page. Do not add it again.", true);
            return;
        }
        // Point D: the limit is money, so only a user with credit-limit permission may set it. A cashier's form still creates the customer, without the limit.
        long? limit = null;
        if (CanEditLimit && !string.IsNullOrWhiteSpace(NewLimitText))
        {
            if (!Money.TryParse(NewLimitText, out var rupees) || rupees < 0)
            {
                SetStatus("The credit limit must be a number, for example 5000. Use 0 to block new credit.", true);
                return;
            }
            limit = Money.ToPaisa(rupees);
        }

        try
        {
            // The note is one text: the short line, then the long box when it was opened. Joined with
            // a blank line so the two read as two paragraphs, never as one run-on sentence.
            var note = string.Join("\n\n", new[] { NewNoteText, NewNoteExpanded ? NewNoteMoreText : string.Empty }
                .Where(part => !string.IsNullOrWhiteSpace(part))
                .Select(part => part.Trim()));

            var result = _services.Partners.CreateCustomer(_user, NewName, NewPhone, NewCategory,
                NewEditor.AnswerValues(), NewEditor.StagedPhotoForSave(),
                placeId: NewPlace?.Id, creditLimitPaisa: limit,
                notes: string.IsNullOrWhiteSpace(note) ? null : note,
                phone2: NewPhone2, address: NewAddress);
            if (!result.Ok)
            {
                _newRecordSave.ObserveFailure(result);
                SetStatus(result.Error ?? "The customer save outcome is unconfirmed. Verify before retrying.", true);
                return;
            }
            _newRecordSave.AcknowledgeCommit();
            var newId = result.Value;
            IsAdding = false;
            NewName = NewPhone = NewPhone2 = NewAddress = string.Empty;
            NewCategory = "Normal";
            NewPlace = PlaceWords.NoPlace(NewPlaces);
            NewPlaceText = string.Empty;
            NewPlaceStatus = string.Empty;
            NewLimitText = string.Empty;
            NewNoteText = string.Empty;
            NewNoteMoreText = string.Empty;
            NewNoteExpanded = false;
            NewEditor.LoadNew();
            SearchText = string.Empty;
            OnlyCredit = false;
            Load();
            Selected = Customers.FirstOrDefault(row => row.Id == newId);
            if (!_lastCustomerLoadSucceeded || Selected?.Id != newId || !NewEditor.LoadedSuccessfully)
            {
                SetStatus("SAVED. Customer #" + newId + " was created, but the form could not refresh. Verify the list before reopening this page; do not add it again.", true);
                return;
            }
            ShowCustomer();
            _onChanged?.Invoke();
            // Owner's point D: the limit is a warning, never a refusal. A new customer has no udhaar
            // yet, so this answers "will the very first credit bill be refused?" - and says so plainly.
            var limitWarning = limit is > 0
                ? " The limit " + Money.Format(limit.Value) + " is saved and the counter will enforce it on credit bills."
                : " Credit limit 0 means no new net credit; set a positive limit to allow credit bills.";
            SetStatus("Added: " + NameText + ". The khata starts at zero." + limitWarning, false);
            _newRecordSave.CompleteReset();
        }
        catch (Exception exception)
        {
            _newRecordSave.ObserveException();
            _services.Log.Error("Customer creation did not finish its UI flow.", exception);
            SetStatus(_newRecordSave.WasAcknowledged
                ? "SAVED. The customer was created, but the page did not finish. Verify the list before reopening this page; do not add it again."
                : "Customer save outcome is unconfirmed. Verify records and gallery before reopening this page; do not add it again.", true);
        }
    }

    // ---------------------------- correcting a customer ----------------------------

    private EditVersion? _editVersion;

    private void BeginEdit()
    {
        if (!_editRecordSave.Ready)
        {
            SetStatus("Verify the previous customer change before reopening this page. Do not repeat the save.", true);
            return;
        }
        if (!UpdateAccess()) return;
        if (Selected is null)
        {
            SetStatus("Pick a customer first.", true);
            return;
        }

        IsAdding = false;
        var prepared = _services.Partners.LoadCustomerEditForm(_user, Selected.Id);
        if (!prepared.Ok || prepared.Value is null)
        {
            ClearEditForm();
            SetStatus(prepared.Error ?? "The customer editor could not be loaded.", true);
            return;
        }
        var current = prepared.Value.Record;
        _editVersion = prepared.Value.Version;
        EditEditor.LoadPrepared(current.Id, prepared.Value.Extra);
        if (!EditEditor.LoadedSuccessfully)
        {
            ClearEditForm();
            SetStatus("Extra fields could not be loaded. Reopen the customer editor.", true);
            return;
        }
        _editingCustomerId = current.Id;
        EditName = current.Name;
        EditPhone = current.Phone ?? string.Empty;
        EditPhone2 = current.Phone2 ?? string.Empty;
        EditAddress = current.Address ?? string.Empty;
        EditCategory = current.Category?.Trim().ToLowerInvariant() switch { "vip" => "VIP", "doctor" => "Doctor", _ => "Normal" };
        EditLimitText = Money.Edit(current.CreditLimitPaisa);
        // Point G: the note the owner typed on the card is now on the correction card too.
        var noteParts = (current.Notes ?? string.Empty).Split("\n\n", StringSplitOptions.None);
        EditNoteText = noteParts.Length > 0 ? noteParts[0].Trim() : string.Empty;
        EditNoteMoreText = noteParts.Length > 1 ? string.Join("\n\n", noteParts.Skip(1)).Trim() : string.Empty;
        EditNoteExpanded = EditNoteMoreText.Length > 0;
        // Point D: the editor opens on the customer's own area; an unset place stays unset and is
        // SENT as 0 only when the person actually chooses "no place", so a phone fix cannot wipe it.
        ReloadEditPlaces();
        EditPlace = EditPlaces.FirstOrDefault(row => row.Id == current.PlaceId);
        _editPlaceTouched = false;
        _editPlaceId = current.PlaceId;
        IsEditing = true;

        SetStatus("Correct the name, phone, category or limit, then press Save.", false);
    }

    private void CancelEdit()
    {
        ClearEditForm();
        SetStatus("Nothing was changed.", false);
    }

    private void SaveEdit()
    {
        if (!UpdateAccess()) return;
        if (!IsEditing || _editingCustomerId <= 0 || Selected?.Id != _editingCustomerId)
        {
            ClearEditForm();
            SetStatus("Reopen the intended customer editor before saving.", true);
            return;
        }

        // A cashier's form does not send a limit at all: null means "leave the money alone".
        long? limit = null;

        if (CanEditLimit)
        {
            if (!Money.TryParse(EditLimitText, out var rupees) || rupees < 0)
            {
                SetStatus("The credit limit must be a number, for example 5000. Use 0 to block new credit.", true);
                return;
            }

            limit = Money.ToPaisa(rupees);
        }

        var edit = new CustomerEditInput
        {
            Id = _editingCustomerId,
            Name = EditName,
            Phone = EditPhone,
            Phone2 = EditPhone2,
            Address = EditAddress,
            Category = EditCategory,
            CreditLimitPaisa = limit,
            // null keeps the stored place - only a real choice (or "no place") sends a value.
            PlaceId = _editPlaceTouched ? (EditPlace?.Id ?? 0) : _editPlaceId,
            // Point G: the note is sent only because the card shows it; Core writes nothing else.
            Notes = string.Join("\n\n", new[] { EditNoteText, EditNoteExpanded ? EditNoteMoreText : string.Empty }
                .Where(part => !string.IsNullOrWhiteSpace(part))
                .Select(part => part.Trim()))
        };

        if (!EditEditor.LoadedSuccessfully)
        {
            SetStatus("Extra fields could not be loaded. Reopen the customer editor.", true);
            return;
        }
        if (!_editRecordSave.TryBegin())
        {
            SetStatus("Verify the previous customer change before reopening this page. Do not repeat the save.", true);
            return;
        }
        try
        {
            var result = _services.Partners.UpdateCustomer(_user, edit, EditEditor.AnswerValues(), _editVersion);

            if (!result.Ok || result.Value is null)
            {
                if (!result.Ok) _editRecordSave.ObserveFailure(result);
                else _editRecordSave.ObserveException();
                UpdateAccess();
                SetStatus(result.Error ?? "The customer could not be saved.", true);
                return;
            }

            _editRecordSave.AcknowledgeCommit();
            var saved = result.Value;
            ClearEditForm();
            try
            {
                Load();
                ShowCustomer();
                if (!_lastCustomerLoadSucceeded)
                {
                    SetStatus("SAVED. The customer change was stored, but the page could not refresh. Do not repeat the save; refresh to check.", true);
                    return;
                }
                _onChanged?.Invoke();
            }
            catch (Exception exception)
            {
                _services.Log.Error("Customer edit was saved but its page could not refresh.", exception);
                ClearSensitiveData();
                SetStatus("SAVED. The customer change was stored, but the page could not refresh. Do not repeat the save; refresh to check.", true);
                return;
            }

            var message = "Saved: " + saved.Name
                          + (saved.LimitChanged ? ", limit " + saved.LimitLabel : string.Empty) + ".";

            SetStatus(saved.HasWarning ? message + " " + saved.WarningText : message, false);
            _editRecordSave.CompleteReset();
        }
        catch (Exception exception)
        {
            _editRecordSave.ObserveException();
            _services.Log.Error("Customer edit did not finish its UI flow.", exception);
            SetStatus(_editRecordSave.WasAcknowledged
                ? "SAVED. Customer changes were stored, but the page did not finish. Verify before reopening this page; do not repeat the save."
                : "Customer save outcome is unconfirmed. Verify the record before reopening this page; do not repeat the save.", true);
        }
    }

    public void RefreshAccess()
    {
        var wasAllowed = _accessAllowed;
        if (UpdateAccess() && !wasAllowed) Load();
        OnPropertyChanged(nameof(CanEditLimit));
    }

    private bool UpdateAccess()
    {
        var access = _services.Ledger.CheckAccess(_user);
        if (!access.Ok)
        {
            SetAccessAllowed(false);
            _profitKnown = null;
            ClearSensitiveData();
            SetStatus(access.Error ?? "Current Customer access is required.", true);
            return false;
        }
        SetAccessAllowed(true);
        if (_profitKnown != access.Value)
        {
            _profitKnown = access.Value;
            ProfitText = "hidden";
            foreach (var row in Customers)
            {
                row.ProfitKnown = false;
                row.ProfitPaisa = 0;
            }
            // Re-read only the displayed profit on restoration; do not reset authored edit forms.
            if (access.Value && Selected is not null)
            {
                var page = _services.Ledger.Page(_user, Selected.Id);
                if (page.Ok && page.Value is not null) ProfitText = page.Value.Summary.ProfitText;
            }
        }
        return true;
    }

    private void SetAccessAllowed(bool allowed)
    {
        if (SetProperty(ref _accessAllowed, allowed, nameof(CanCollect)))
        {
            OnPropertyChanged(nameof(IsNotAllowed));
            OnPropertyChanged(nameof(CanOpenOwnerKhata));
            OwnerKhataCommand.RaiseCanExecuteChanged();
        }
    }

    private void ClearAccount()
    {
        HasCustomer = false;
        Lines.Clear();
        NameText = PhoneText = AddressText = CategoryText = string.Empty;
        HeaderPhoto = null;
        BalanceText = LimitText = LifetimeText = ProfitText = ReturnsText = "hidden";
        StarsText = PointsText = BillsText = LastBillText = "—";
        BooksMatch = false;
        BooksLabel = "Select a customer with current Customer access.";
    }

    private void ClearEditForm()
    {
        IsEditing = false;
        _editingCustomerId = 0;
        _editVersion = null;
        EditName = EditPhone = EditPhone2 = EditAddress = EditLimitText = string.Empty;
        EditNoteText = EditNoteMoreText = string.Empty;
        EditNoteExpanded = false;
        EditCategory = "Normal";
        EditEditor.Load(0);
    }

    private void ClearSensitiveData()
    {
        PaymentChoice.Clear();
        AmountText = Note = string.Empty;
        _lastCustomerLoadSucceeded = false;
        ClearEditForm();
        NewName = NewPhone = NewPhone2 = NewAddress = string.Empty;
        NewCategory = "Normal";
        NewEditor.Load(0);
        Editor.Load(0);
        StatusText = string.Empty;
        IsStatusError = false;
        Customers.Clear();
        Selected = null;
        ClearAccount();
        LastPaymentId = 0;
        CanPrintReceipt = false;
        _printSelection.Clear();
        CanPrintSelection = false;
        IsAdding = false;
        IsEditing = false;
        EditLimitText = string.Empty;
    }

    private void SetStatus(string message, bool isError)
    {
        StatusText = message;
        IsStatusError = isError;
    }
}
