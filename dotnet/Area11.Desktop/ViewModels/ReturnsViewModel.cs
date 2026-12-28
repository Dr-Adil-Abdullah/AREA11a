using System.Collections.ObjectModel;
using System.Globalization;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

/// <summary>
/// Returns (F-21, F-23): find the bill, type how many came back, and take the return. Three tabs:
///   • Take a return - the bill, its lines, refund method, reason and goods destination.
///   • Quarantine    - goods waiting for a decision, with the three outcomes of U-34.
///   • Online refunds - wallet payouts owed, with an aging threshold and explicit sent-money confirmation.
///
/// Every rule lives in Core (ReturnService / QuarantineService): this class only moves text between
/// the screen and those services, and shows the refund the service calculated.
/// </summary>
public sealed class ReturnsViewModel : ObservableObject, IEmptyPage
{
    /// <summary>
    /// Why this page has nothing on it, in the shop's words (v0.33.0, D-89). **Null when it
    /// has rows**, so nothing in this page has to keep a second flag in step with its list.
    /// </summary>
    public EmptyHint? EmptyHint => EmptyPage.When(History.Count == 0, "Returns");

    private readonly AppServices _services;
    private readonly User _user;

    private string _lastWindowsReturnCode = string.Empty;
    private string _billCode = string.Empty;
    private string _reason = ReturnService.ReasonChangedMind;
    private string _note = string.Empty;
    private bool _restock = true;
    private bool _confirmKhataOffset;
    private string _refundText = "Rs 0";
    private string _cashText = "Rs 0";
    private string _creditText = "Rs 0";
    private string _onlineText = "Rs 0";
    private string _goodsText = "Rs 0";
    private string _splitCashText = string.Empty;
    private string _splitOnlineText = string.Empty;
    private string _splitGoodsText = string.Empty;
    private string? _splitInputError;
    private ReturnRefundMethodOption? _selectedRefundMethod;
    private string? _selectedRefundWallet;
    private bool _cashAccess;
    private bool _splitAccess;
    private bool _splitRevocationPending;
    private bool _pendingRefundsLoaded;
    private string _pendingRefundsCaption = "Pending online refunds have not been loaded.";
    private int _pendingDays = 30;
    private string _statusText = "Type the bill number (for example INV-0001) and press Find.";
    private bool _isStatusError;
    private int _saleId;
    private string _billSummary = string.Empty;
    // ---- "Which bill was it?" (F-20): a list, never a guess ----
    private string _searchText = string.Empty;
    private string _fromDate = string.Empty;
    private string _toDate = string.Empty;
    private SaleLookupRow? _selectedMatch;
    private string _searchCaption =
        "Type a bill number, a phone, a name or a medicine - or choose a date range.";

    private string _quarantineCaption = "No goods are waiting for a decision.";
    private bool _busy;
    private bool _returnInProgress;

    /// <summary>Portion 4: durable identity of the return save attempt this form state represents.</summary>
    private string _returnOperationId = Guid.NewGuid().ToString("N");
    private bool _postingAllowed = true;
    private bool _checkingPostingAccess;
    private bool _lastQuarantineLoadSucceeded;
    private int _selectedTab;

    public ReturnsViewModel(AppServices services, User user)
    {
        _services = services;
        _user = user;

        FindCommand = new RelayCommand(Find);
        SearchCommand = new RelayCommand(SearchBills);
        OpenMatchCommand = new RelayCommand(OpenMatch);
        PrintWindowsCommand = new RelayCommand(PrintWindows);
        TakeCommand = new RelayCommand(TakeReturn);
        RefreshQuarantineCommand = new RelayCommand(LoadQuarantine);
        RefreshPendingRefundsCommand = new RelayCommand(LoadPendingOnlineRefunds);
        ClearCommand = new RelayCommand(Clear);
        _splitAccess = _services.Permissions.Can(user, Modules.ReturnsSplit);
        _selectedRefundMethod = RefundMethods.First(option => option.Method == "cash");

        LoadQuarantine();
        LoadPendingOnlineRefunds();
    }

    public ObservableCollection<ReturnLineRow> Lines { get; } = new();

    /// <summary>Bills that match the search, newest first.</summary>
    public ObservableCollection<SaleLookupRow> Matches { get; } = new();

    public ObservableCollection<QuarantineRow> Pending { get; } = new();

    public ObservableCollection<QuarantineItem> History { get; } = new();

    public ObservableCollection<PendingOnlineRefundRow> PendingOnlineRefunds { get; } = new();

    public ObservableCollection<string> RefundWallets { get; } = new();

    private static readonly ReturnRefundMethodOption[] AllRefundMethods =
    {
        new("cash", "Cash from the drawer"),
        new("online", "Online wallet (owed until payout)"),
        new("product", "Product exchange (no money moves)"),
        new("split", "Split (Cash / Online / Credit / Goods)")
    };

    private static readonly ReturnRefundMethodOption[] DirectRefundMethods =
        AllRefundMethods.Where(option => option.Method != "split").ToArray();

    /// <summary>Split is an owner-ticked action grant, not a role-default or a Credit/Advance grant.</summary>
    public IReadOnlyList<ReturnRefundMethodOption> RefundMethods =>
        _splitAccess ? AllRefundMethods : DirectRefundMethods;

    public IReadOnlyList<string> Reasons { get; } = ReturnService.Reasons;

    public RelayCommand PrintWindowsCommand { get; }

    public RelayCommand FindCommand { get; }

    /// <summary>Finds a bill by anything the customer remembers (F-20).</summary>
    public RelayCommand SearchCommand { get; }

    /// <summary>Opens the bill chosen in that list, exactly as if its number had been typed.</summary>
    public RelayCommand OpenMatchCommand { get; }

    public RelayCommand TakeCommand { get; }

    public RelayCommand RefreshQuarantineCommand { get; }

    public RelayCommand RefreshPendingRefundsCommand { get; }

    public RelayCommand ClearCommand { get; }

    /// <summary>Returns opens on "Take a return"; Quarantine and Online refunds remain selectable in the shell header.</summary>
    public int SelectedTab
    {
        get => _selectedTab;
        set => SetProperty(ref _selectedTab, value is 0 or 1 or 2 ? value : 0);
    }

    public string BillCode
    {
        get => _billCode;
        set => SetProperty(ref _billCode, value);
    }

    public string Reason
    {
        get => _reason;
        set => SetProperty(ref _reason, value);
    }

    public string Note
    {
        get => _note;
        set => SetProperty(ref _note, value);
    }

    /// <summary>True = the goods go straight back on the shelf (U-32).</summary>
    public bool Restock
    {
        get => _restock;
        set
        {
            if (SetProperty(ref _restock, value))
            {
                OnPropertyChanged(nameof(ToQuarantine));
            }
        }
    }

    /// <summary>Customer Khata stays untouched unless the operator confirms this offset for the current return.</summary>
    public bool ConfirmKhataOffset
    {
        get => _confirmKhataOffset;
        set
        {
            if (SetProperty(ref _confirmKhataOffset, value) && _saleId > 0) Recalculate();
        }
    }

    /// <summary>False = the goods go to quarantine with a Q-number (U-34).</summary>
    public bool ToQuarantine
    {
        get => !_restock;
        set => Restock = !value;
    }

    public ReturnRefundMethodOption? SelectedRefundMethod
    {
        get => _selectedRefundMethod;
        set
        {
            if (value?.Method == "split" && !CanUseSplit)
            {
                SetStatus("Return split access is required. Ask the owner to tick Split a customer return for this person.", true);
                return;
            }
            // A combo-box may change ItemsSource during the access refresh. Only an operator's
            // explicit choice outside that refresh clears the revocation guard.
            if (!_checkingPostingAccess) _splitRevocationPending = false;
            if (!SetProperty(ref _selectedRefundMethod, value)) return;
            SelectedRefundWallet = null;
            OnPropertyChanged(nameof(IsOnlineRefund));
            OnPropertyChanged(nameof(IsSplitRefund));
            OnPropertyChanged(nameof(ShowSplitRefund));
            OnPropertyChanged(nameof(CanChooseRefundWallet));
            OnPropertyChanged(nameof(RefundWalletLabel));
            if (_saleId > 0) Recalculate();
        }
    }

    public string? SelectedRefundWallet
    {
        get => _selectedRefundWallet;
        set
        {
            var selected = value is not null && RefundWallets.Contains(value) ? value : null;
            if (SetProperty(ref _selectedRefundWallet, selected) && _saleId > 0) Recalculate();
        }
    }

    public bool IsOnlineRefund => SelectedRefundMethod?.Method == "online";
    public bool IsSplitRefund => SelectedRefundMethod?.Method == "split";
    public bool CanUseSplit => _splitAccess && _postingAllowed;
    public bool ShowSplitRefund => CanUseSplit && IsSplitRefund;
    public bool CanChooseRefundWallet => HasBill && (IsOnlineRefund || ShowSplitRefund);
    public string RefundWalletLabel => ShowSplitRefund ? "Wallet for the online split part" : "Refund wallet";
    public bool CanConfirmKhataOffset => HasBill && _postingAllowed && _user.IsOwner;
    public bool CanPayOnlineRefunds => _postingAllowed && _cashAccess && _pendingRefundsLoaded;
    public bool HasPendingOnlineRefunds => PendingOnlineRefunds.Count > 0;
    public bool ShowNoPendingOnlineRefunds => _pendingRefundsLoaded && !HasPendingOnlineRefunds;

    public string PendingRefundsCaption
    {
        get => _pendingRefundsCaption;
        private set => SetProperty(ref _pendingRefundsCaption, value);
    }

    public string PendingDaysText => _pendingDays > 0
        ? "Aging alert after " + _pendingDays.ToString(CultureInfo.InvariantCulture) + " days"
        : "Pending-refund aging alert is disabled in Settings";

    public string RefundText
    {
        get => _refundText;
        private set => SetProperty(ref _refundText, value);
    }

    public string CashText
    {
        get => _cashText;
        private set => SetProperty(ref _cashText, value);
    }

    public string CreditText
    {
        get => _creditText;
        private set => SetProperty(ref _creditText, value);
    }

    public string OnlineText
    {
        get => _onlineText;
        private set => SetProperty(ref _onlineText, value);
    }

    public string GoodsText
    {
        get => _goodsText;
        private set => SetProperty(ref _goodsText, value);
    }

    public string SplitCashText
    {
        get => _splitCashText;
        set
        {
            if (SetProperty(ref _splitCashText, value ?? string.Empty) && _saleId > 0 && IsSplitRefund)
                Recalculate();
        }
    }

    public string SplitOnlineText
    {
        get => _splitOnlineText;
        set
        {
            if (SetProperty(ref _splitOnlineText, value ?? string.Empty) && _saleId > 0 && IsSplitRefund)
                Recalculate();
        }
    }

    public string SplitGoodsText
    {
        get => _splitGoodsText;
        set
        {
            if (SetProperty(ref _splitGoodsText, value ?? string.Empty) && _saleId > 0 && IsSplitRefund)
                Recalculate();
        }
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

    public string BillSummary
    {
        get => _billSummary;
        private set => SetProperty(ref _billSummary, value);
    }

    public string QuarantineCaption
    {
        get => _quarantineCaption;
        private set => SetProperty(ref _quarantineCaption, value);
    }

    public bool HasBill => _saleId > 0;

    // -------------------------------------------------------------- the bill

    public bool CanWork => _postingAllowed;

    private bool _decisionAllowed;
    public bool CanDecideQuarantine => _postingAllowed && _decisionAllowed && _lastQuarantineLoadSucceeded;

    /// <summary>Next interaction/nominal timer; revoked history is not a certified empty page.</summary>
    public bool RefreshPostingAccess()
    {
        if (_checkingPostingAccess) return _postingAllowed;
        _checkingPostingAccess = true;
        try
        {
            var access = _services.Returns.CheckPostingAccess(_user);
            var wasAllowed = _postingAllowed;
            var splitWasSelected = IsSplitRefund;
            _postingAllowed = access.Ok;
            _cashAccess = access.Ok && _services.Permissions.Can(_user, Modules.Cash);
            _splitAccess = access.Ok && _services.Permissions.Can(_user, Modules.ReturnsSplit);
            var splitRevoked = splitWasSelected && !_splitAccess;
            if (splitRevoked) _splitRevocationPending = true;
            OnPropertyChanged(nameof(CanWork));
            OnPropertyChanged(nameof(CanPayOnlineRefunds));
            OnPropertyChanged(nameof(RefundMethods));
            OnPropertyChanged(nameof(CanUseSplit));
            OnPropertyChanged(nameof(ShowSplitRefund));
            OnPropertyChanged(nameof(CanChooseRefundWallet));
            OnPropertyChanged(nameof(RefundWalletLabel));
            OnPropertyChanged(nameof(CanConfirmKhataOffset));
            foreach (var pending in PendingOnlineRefunds) pending.RefreshCommandState();
            if (!access.Ok)
            {
                _saleId = 0;
                Clear();
                Pending.Clear();
                History.Clear();
                PendingOnlineRefunds.Clear();
                _pendingRefundsLoaded = false;
                OnPropertyChanged(nameof(HasPendingOnlineRefunds));
                OnPropertyChanged(nameof(ShowNoPendingOnlineRefunds));
                _lastQuarantineLoadSucceeded = false;
                QuarantineCaption = "Returns are not loaded. Current account and Returns access are required.";
                PendingRefundsCaption = "Pending online refunds are hidden until current Returns access is confirmed.";
                SetStatus(access.Error ?? "Current Returns access is required.", true);
            }
            else if (splitRevoked)
                SetStatus("Return split access was revoked. Choose another refund method before taking the return; split was not converted to cash.", true);
            else if (!wasAllowed)
                SetStatus("Returns access is available. Find the bill or refresh quarantine again; old selections were cleared.", false);
            _decisionAllowed = access.Ok && _services.Quarantine.CheckDecisionAccess(_user).Ok;
            OnPropertyChanged(nameof(CanDecideQuarantine));
            return access.Ok;
        }
        finally { _checkingPostingAccess = false; }
    }

    private void PrintWindows()
    {
        if (_returnInProgress) { SetStatus("Wait for the current return to finish. Do not refund again.", true); return; }
        var code = _lastWindowsReturnCode;
        if (code.Length == 0) { SetStatus("No completed return number is remembered on this page. Use return history to pick an exact return.", true); return; }
        var built = _services.ReturnReceipts.Build(code, _user);
        if (!built.Ok || built.Value is null)
        {
            SetStatus(built.Error ?? "The return receipt could not be rebuilt.", true);
            return;
        }
        PrintPreviewDoor.Show(_services, built.Value, () => _services.ReturnReceipts.Build(code, _user));
        SetStatus("Print preview closed.", false);
    }

    private void Find()
    {
        if (!RefreshPostingAccess()) return;
        var found = _services.Returns.FindSale(BillCode, _user);

        // `ServiceResult<int>.Value` is a plain `int`, not `int?`: the `T?` in the model is only a
        // nullable annotation, and a value type stays non-nullable. So the answer is checked with
        // `Ok` and `<= 0`, never with `is null` (that was CS0037 and stopped the first Desktop build).
        if (!found.Ok || found.Value <= 0)
        {
            ResetBill();
            SetStatus(found.Error ?? "That bill was not found.", true);
            return;
        }

        var saleId = found.Value;

        var lines = _services.Returns.Lines(saleId, _user);
        if (!lines.Ok || lines.Value is null)
        {
            ResetBill();
            SetStatus(lines.Error ?? "The bill could not be loaded.", true);
            return;
        }

        ResetBill();
        _saleId = saleId;
        Lines.Clear();

        // Portion 17: one cover query for the whole bill, so each line shows its medicine.
        var covers = _services.Photos.CoversFor(_user, PhotoEntity.Product,
            lines.Value.Select(line => line.ProductId));

        foreach (var line in lines.Value)
        {
            var row = new ReturnLineRow(line, Recalculate)
            {
                PhotoPath = covers.TryGetValue(line.ProductId, out var path) ? path : null
            };
            Lines.Add(row);
            LoadLocationChoices(row);
        }

        // The line total is not a cash promise: part may be khata, and later recoveries decide the
        // split. The exact cash/khata amounts come from ReturnService.Quote for the chosen quantity.
        BillSummary = $"{BillCode.Trim().ToUpperInvariant()} · {Lines.Count} line(s) · " +
                      "enter quantities for the exact cash / khata refund";
        OnPropertyChanged(nameof(HasBill));
        OnPropertyChanged(nameof(CanChooseRefundWallet));

        SetStatus(Lines.Count == 0
            ? "This bill has nothing left to return."
            : "Type the quantity coming back on the lines that apply, then press Take the return.", false);

        Recalculate();
    }

    // ------------------------------------------------- "which bill was it?" (F-20)

    /// <summary>Anything the customer remembers: bill number, phone, name, medicine.</summary>
    public string SearchText
    {
        get => _searchText;
        set => SetProperty(ref _searchText, value);
    }

    public string FromDate
    {
        get => _fromDate;
        set => SetProperty(ref _fromDate, value);
    }

    public string ToDate
    {
        get => _toDate;
        set => SetProperty(ref _toDate, value);
    }

    public SaleLookupRow? SelectedMatch
    {
        get => _selectedMatch;
        set => SetProperty(ref _selectedMatch, value);
    }

    /// <summary>What the list is showing, in words - never a silent zero.</summary>
    public string SearchCaption
    {
        get => _searchCaption;
        private set => SetProperty(ref _searchCaption, value);
    }

    public bool HasMatches => Matches.Count > 0;

    private void SearchBills()
    {
        if (!RefreshPostingAccess()) return;
        var found = _services.Returns.Search(new SaleLookupInput
        {
            Text = SearchText,
            FromDate = FromDate,
            ToDate = ToDate
        }, _user);

        if (!found.Ok || found.Value is null)
        {
            Matches.Clear();
            SelectedMatch = null;
            OnPropertyChanged(nameof(HasMatches));
            SearchCaption = found.Error ?? "The bills could not be searched.";
            return;
        }

        Matches.Clear();

        foreach (var row in found.Value)
        {
            Matches.Add(row);
        }

        SelectedMatch = Matches.FirstOrDefault();
        OnPropertyChanged(nameof(HasMatches));

        SearchCaption = Matches.Count switch
        {
            0 => "No bill matches that. Try fewer letters, or another day.",
            100 => "Showing the newest 100 bills. Narrow it down with a date if the bill is not here.",
            _ => Matches.Count == 1
                ? "One bill found."
                : Matches.Count.ToString(CultureInfo.InvariantCulture) + " bills found - pick the right one."
        };
    }

    /// <summary>
    /// Opens the chosen bill: sets the number box and runs the same <see cref="Find"/> the typed
    /// number runs, so there is one way into a bill and one set of checks behind it.
    /// </summary>
    private void OpenMatch()
    {
        var row = SelectedMatch;

        if (row is null)
        {
            SetStatus("Pick a bill in the list first.", true);
            return;
        }

        BillCode = row.Code;
        Find();
    }

    private void ResetBill()
    {
        _saleId = 0;
        SelectedRefundMethod = RefundMethods.First(option => option.Method == "cash");
        SelectedRefundWallet = null;
        Lines.Clear();
        BillSummary = string.Empty;
        _confirmKhataOffset = false;
        OnPropertyChanged(nameof(ConfirmKhataOffset));
        OnPropertyChanged(nameof(HasBill));
        OnPropertyChanged(nameof(CanChooseRefundWallet));
        OnPropertyChanged(nameof(ShowSplitRefund));
        OnPropertyChanged(nameof(CanConfirmKhataOffset));
        RefundText = "Rs 0";
        CashText = "Rs 0";
        CreditText = "Rs 0";
        OnlineText = "Rs 0";
        GoodsText = "Rs 0";
        _splitCashText = string.Empty;
        _splitOnlineText = string.Empty;
        _splitGoodsText = string.Empty;
        _splitInputError = null;
        OnPropertyChanged(nameof(SplitCashText));
        OnPropertyChanged(nameof(SplitOnlineText));
        OnPropertyChanged(nameof(SplitGoodsText));
    }

    private void Clear()
    {
        BillCode = string.Empty;
        SearchText = string.Empty;
        FromDate = string.Empty;
        ToDate = string.Empty;
        Matches.Clear();
        SelectedMatch = null;
        OnPropertyChanged(nameof(HasMatches));
        SearchCaption = "Type a bill number, a phone, a name or a medicine - or choose a date range.";
        Note = string.Empty;
        Reason = ReturnService.ReasonChangedMind;
        Restock = true;
        ResetBill();
        SetStatus("Ready for the next bill.", false);
    }

    // ------------------------------------------------------------- the refund

    private void LoadLocationChoices(ReturnLineRow row)
    {
        var result = _services.Products.GetLocationChoices(_user, ProductReadPurpose.ProvisionalReturn, row.ProductId);
        var data = result.Ok ? result.Value! : new ProductLocationEditorData { ProductId = row.ProductId };
        var options = LocationChoiceOptions.Build(data, currentLocationsOnly: false, row.BinId);
        row.LocationChoices.Clear();
        foreach (var option in options) row.LocationChoices.Add(option);
        row.SelectedLocation = row.LocationChoices.FirstOrDefault(option => option.BinId == row.BinId)
            ?? row.LocationChoices.First();
    }

    private void LoadLocationChoices(QuarantineRow row)
    {
        var result = _services.Products.GetLocationChoices(_user, ProductReadPurpose.ProvisionalReturn, row.ProductId);
        var data = result.Ok ? result.Value! : new ProductLocationEditorData { ProductId = row.ProductId };
        var options = LocationChoiceOptions.Build(data, currentLocationsOnly: false, row.BinId);
        row.LocationChoices.Clear();
        foreach (var option in options) row.LocationChoices.Add(option);
        row.SelectedLocation = row.LocationChoices.FirstOrDefault(option => option.BinId == row.BinId)
            ?? row.LocationChoices.First();
    }

    private ReturnInput BuildInput()
    {
        _splitInputError = null;
        var isSplit = IsSplitRefund;
        var input = new ReturnInput
        {
            SaleId = _saleId,
            Reason = Reason,
            Note = Note,
            Restock = Restock,
            RefundMethod = SelectedRefundMethod?.Method ?? "cash",
            RefundTag = isSplit ? null : SelectedRefundWallet,
            ConfirmCustomerKhataOffset = ConfirmKhataOffset,
            PaymentPlanIsExplicit = isSplit,
            PaymentParts = new List<PaymentPart>(),
            Lines = new List<ReturnLineInput>()
        };

        foreach (var row in Lines)
        {
            if (Qty.TryParse(row.QtyText, out var qty) && qty > 0)
            {
                input.Lines.Add(new ReturnLineInput { SaleItemId = row.SaleItemId, QtyBase = qty, BinId = row.BinId });
            }
        }

        if (isSplit)
        {
            input.PaymentParts = BuildSplitParts();
        }

        return input;
    }

    private List<PaymentPart> BuildSplitParts()
    {
        var parts = new List<PaymentPart>();
        if (!TrySplitAmount(SplitCashText, "Cash", out var cash)
            || !TrySplitAmount(SplitOnlineText, "Online", out var online)
            || !TrySplitAmount(SplitGoodsText, "Goods", out var goods))
        {
            return parts;
        }

        if (cash > 0)
            parts.Add(new PaymentPart { Route = PaymentRoutes.Cash, AmountPaisa = cash });
        if (online > 0)
        {
            if (string.IsNullOrWhiteSpace(SelectedRefundWallet))
            {
                _splitInputError = "Select an explicit wallet for the online split part; no default wallet is used.";
                return new List<PaymentPart>();
            }
            parts.Add(new PaymentPart
            {
                Route = PaymentRoutes.Online,
                AmountPaisa = online,
                WalletId = SelectedRefundWallet
            });
        }
        if (goods > 0)
            parts.Add(new PaymentPart { Route = ReturnPaymentRoutes.Goods, AmountPaisa = goods });

        // Credit is deliberately not an input here: the Core planner fills only its remainder.
        return parts;
    }

    private bool TrySplitAmount(string? text, string label, out long amount)
    {
        amount = 0;
        if (!Money.TryParse(text, out var rupees) || rupees < 0 || rupees > long.MaxValue / 100m)
        {
            _splitInputError = label + " must be a valid non-negative amount.";
            return false;
        }

        try
        {
            amount = Money.ToPaisa(rupees);
            return true;
        }
        catch (OverflowException)
        {
            _splitInputError = label + " is too large.";
            return false;
        }
    }

    private void Recalculate()
    {
        if (!RefreshPostingAccess()) return;
        if (_saleId <= 0)
        {
            return;
        }
        if (_splitRevocationPending || (IsSplitRefund && !CanUseSplit))
        {
            RefundText = "—";
            CashText = "—";
            CreditText = "—";
            OnlineText = "—";
            GoodsText = "—";
            SetStatus("Return split access is required. Choose another refund method; split was not converted to cash.", true);
            return;
        }

        var input = BuildInput();
        if (_splitInputError is not null)
        {
            SetStatus(_splitInputError, true);
            return;
        }

        if (input.Lines.Count == 0)
        {
            RefundText = "Rs 0";
            CashText = "Rs 0";
            CreditText = "Rs 0";
            OnlineText = "Rs 0";
            GoodsText = "Rs 0";
            return;
        }

        var quote = _services.Returns.Quote(input, _user);

        if (!quote.Ok || quote.Value is null)
        {
            RefundText = "—";
            CashText = "—";
            CreditText = "—";
            OnlineText = "—";
            GoodsText = "—";
            SetStatus(quote.Error ?? "The refund could not be calculated.", true);
            return;
        }

        RefundText = Money.Format(quote.Value.RefundPaisa);
        CashText = Money.Format(quote.Value.CashPaisa);
        CreditText = Money.Format(quote.Value.CreditReducedPaisa);
        OnlineText = Money.Format(quote.Value.OnlinePaisa);
        GoodsText = Money.Format(quote.Value.GoodsPaisa);
        SetStatus("Refund calculated from this bill. "
            + (IsSplitRefund ? "Credit fills only the remaining amount; short or over splits are refused. " : string.Empty)
            + (quote.Value.OnlinePaisa > 0 ? "Online amount stays owed until it is actually sent and recorded in Pending online refunds. " : string.Empty)
            + "Press Take the return to save it. " + string.Join(" ", quote.Value.Warnings), false);
    }

    private void TakeReturn()
    {
        if (_returnInProgress) return;
        _returnInProgress = true;
        try
        {
            if (!RefreshPostingAccess()) return;
            if (_saleId <= 0)
            {
                SetStatus("Find the bill first.", true);
                return;
            }
            if (_splitRevocationPending || (IsSplitRefund && !CanUseSplit))
            {
                SetStatus("Return split access is required. Choose another refund method; split was not converted to cash.", true);
                return;
            }
            var input = BuildInput();
            if (_splitInputError is not null)
            {
                SetStatus(_splitInputError, true);
                return;
            }
            if (input.Lines.Count == 0)
            {
                SetStatus("Type how many units are coming back.", true);
                return;
            }
            var result = _services.Returns.Create(input, _user, _returnOperationId);
            if (!result.Ok)
            {
                if (!RefreshPostingAccess()) return;
                SetStatus(result.Error ?? "The return could not be saved.", true);
                return;
            }
            var saved = result.Value;
            // The committed identity is consumed; the next return is a fresh request.
            _returnOperationId = Guid.NewGuid().ToString("N");
            // Invalidate the consumed bill before binding callbacks can enter another return.
            _saleId = 0;
            try
            {
                ResetBill();
                BillCode = string.Empty;
                Note = string.Empty;
                Reason = ReturnService.ReasonChangedMind;
                Restock = true;
                if (saved is null) throw new InvalidOperationException("Acknowledged return has no result document.");
                var where = saved.QuarantineCodes.Count > 0
                    ? " In quarantine: " + string.Join(", ", saved.QuarantineCodes) + "." : " Back in stock.";
                var methodLabel = saved.RefundMethod switch
                {
                    "online" => "online payout pending",
                    "product" => "product exchange",
                    "split" => "split return",
                    _ => "cash refund"
                };
                var message = $"SAVED. {saved.Code} · return value {Money.Format(saved.RefundPaisa)} · {methodLabel}"
                    + (saved.CashPaisa > 0 ? $" · cash {Money.Format(saved.CashPaisa)}" : string.Empty)
                    + (saved.OnlinePaisa > 0 ? $" · online owed {Money.Format(saved.OnlinePaisa)}" : string.Empty)
                    + (saved.CreditReducedPaisa > 0 ? $" · khata reduced {Money.Format(saved.CreditReducedPaisa)}" : string.Empty)
                    + (saved.GoodsPaisa > 0 ? $" · goods exchange {Money.Format(saved.GoodsPaisa)}" : string.Empty)
                    + "." + where;
                LoadQuarantine();
                LoadPendingOnlineRefunds();
                if (!_lastQuarantineLoadSucceeded)
                {
                    SetStatus("SAVED. Return was stored, but quarantine history could not refresh. Do not return or refund these goods again; refresh and check return history.", true);
                    return;
                }
                SetStatus(message + " " + string.Join(" ", saved.Warnings), false);
                Print(saved.Code); // Expected print failure must not be overwritten by success.
            }
            catch (Exception exception)
            {
                _services.Log.Error("Customer return was committed but its page or receipt could not finish.", exception);
                SetStatus("SAVED. Return was stored, but the page or receipt could not finish. Do not return or refund these goods again; refresh and check return history.", true);
            }
        }
        finally { _returnInProgress = false; }
    }

    private void Print(string returnCode)
    {
        _lastWindowsReturnCode = returnCode; // Remember the committed identity only; never the draft or receipt data.
        var access = _services.Returns.CheckPostingAccess(_user);
        if (!access.Ok)
        {
            SetStatus("SAVED. " + returnCode + ". Do not refund again. Current Returns access is required before printing.", true);
            return;
        }
        if (!_services.Settings.GetBool("printer.autoPrint", true)) return;
        var document = _services.ReturnReceipts.Build(returnCode, _user);
        if (!document.Ok || document.Value is null)
        {
            SetStatus("SAVED. " + returnCode + ". Do not refund again. Its receipt could not be prepared: " + (document.Error ?? "unknown reason"), true);
            return;
        }
        var printed = _services.Printer.Print(document.Value);
        if (!printed.Ok)
            SetStatus($"SAVED. {returnCode}. Do not refund again. The printer did not answer: {printed.Error}", true);
    }

    // ---------------------------------------------------- online refund queue

    public void LoadPendingOnlineRefunds()
    {
        _pendingRefundsLoaded = false;
        PendingOnlineRefunds.Clear();
        OnPropertyChanged(nameof(HasPendingOnlineRefunds));
        OnPropertyChanged(nameof(ShowNoPendingOnlineRefunds));
        OnPropertyChanged(nameof(CanPayOnlineRefunds));
        if (!RefreshPostingAccess()) return;

        LoadRefundWalletChoices();
        _pendingDays = Math.Max(0, _services.Settings.GetInt("refund.pendingDays", 30));
        OnPropertyChanged(nameof(PendingDaysText));

        var result = _services.Returns.PendingOnlineRefunds(_user);
        if (!result.Ok || result.Value is null)
        {
            PendingRefundsCaption = "Pending refund history could not be confirmed. Refresh before recording a wallet payout.";
            return;
        }

        _pendingRefundsLoaded = true;
        foreach (var item in result.Value)
            PendingOnlineRefunds.Add(new PendingOnlineRefundRow(item, _pendingDays, PayOnlineRefund, () => CanPayOnlineRefunds));

        var overdue = result.Value.Count(item => item.IsPastPendingDays(_pendingDays));
        PendingRefundsCaption = result.Value.Count == 0
            ? "No online refunds are waiting for a wallet payout."
            : $"{result.Value.Count} pending return(s) · {overdue} at or beyond the {_pendingDays}-day aging threshold. "
                + (_cashAccess ? "Confirm only after the money has actually left the selected wallet." : "Cash permission is required to record a payout.");
        OnPropertyChanged(nameof(HasPendingOnlineRefunds));
        OnPropertyChanged(nameof(ShowNoPendingOnlineRefunds));
        OnPropertyChanged(nameof(CanPayOnlineRefunds));
    }

    private void LoadRefundWalletChoices()
    {
        var selected = _selectedRefundWallet;
        IEnumerable<string> shopTags = _cashAccess
            ? _services.Sales.KnownOnlineTags()
            : Array.Empty<string>();
        var tags = new[] { OnlineLedgerService.Easypaisa, OnlineLedgerService.JazzCash, OnlineLedgerService.Bank }
            .Concat(shopTags).Where(tag => !string.IsNullOrWhiteSpace(tag))
            .Select(tag => tag.Trim().ToLowerInvariant()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        RefundWallets.Clear();
        foreach (var tag in tags) RefundWallets.Add(tag);
        _selectedRefundWallet = selected is not null && tags.Contains(selected, StringComparer.OrdinalIgnoreCase) ? selected : null;
        OnPropertyChanged(nameof(SelectedRefundWallet));
        if (_saleId > 0 && (IsOnlineRefund || ShowSplitRefund)) Recalculate();
    }

    private void PayOnlineRefund(PendingOnlineRefundRow row)
    {
        if (!PendingOnlineRefunds.Contains(row))
        {
            SetStatus("Refresh the pending-refund list and select a current row.", true);
            return;
        }
        if (!RefreshPostingAccess()) return;
        if (!_cashAccess)
        {
            SetStatus("Current Cash permission is required to record an online-wallet payout.", true);
            return;
        }
        if (!row.Refund.IsReadyToPay)
        {
            SetStatus(row.Refund.DataWarning.Length == 0
                ? "This refund is not ready to pay. Refresh and check the books."
                : row.Refund.DataWarning, true);
            return;
        }
        if (!row.ConfirmSent)
        {
            SetStatus("Confirm that the money has already left the selected wallet before recording the payout.", true);
            return;
        }

        row.IsBusy = true;
        try
        {
            var result = _services.Returns.WriteOnlineRefund(row.ReturnId, _user, row.TransactionReferenceText);
            if (!result.Ok || result.Value is null)
            {
                row.ConfirmSent = false;
                LoadPendingOnlineRefunds();
                SetStatus(result.Error ?? "The wallet payout outcome could not be confirmed. Check the wallet and return history before retrying.", true);
                return;
            }

            row.ConfirmSent = false;
            var saved = result.Value;
            LoadPendingOnlineRefunds();
            SetStatus(_pendingRefundsLoaded
                ? "PAYOUT RECORDED. " + saved.Code + " · " + Money.Format(saved.OnlinePaisa)
                    + " left " + row.WalletTag + " and was written once to the wallet ledger."
                : "PAYOUT RECORDED. " + saved.Code + ". Do not record it again; pending history could not refresh.",
                !_pendingRefundsLoaded);
        }
        catch (Exception exception)
        {
            _services.Log.Error("Online refund payout or its refresh failed.", exception);
            row.ConfirmSent = false;
            LoadPendingOnlineRefunds();
            SetStatus("The payout outcome could not be confirmed. Check the wallet and return history before trying again.", true);
        }
        finally { row.IsBusy = false; }
    }

    // --------------------------------------------------------- quarantine

    public void LoadQuarantine()
    {
        _lastQuarantineLoadSucceeded = false;
        OnPropertyChanged(nameof(CanDecideQuarantine));
        if (!RefreshPostingAccess()) return;
        Pending.Clear();
        History.Clear();

        var pending = _services.Quarantine.Pending(_user);
        if (pending.Ok && pending.Value is not null)
        {
            foreach (var item in pending.Value)
            {
                var row = new QuarantineRow(item, Decide);
                Pending.Add(row);
                LoadLocationChoices(row);
            }
        }

        var history = _services.Quarantine.History(_user);
        if (history.Ok && history.Value is not null)
        {
            foreach (var item in history.Value)
            {
                History.Add(item);
            }
        }

        if (!pending.Ok || pending.Value is null || !history.Ok || history.Value is null)
        {
            Pending.Clear();
            History.Clear();
            QuarantineCaption = "Quarantine was not loaded. Refresh before reviewing goods.";
            return;
        }
        _lastQuarantineLoadSucceeded = true;
        OnPropertyChanged(nameof(CanDecideQuarantine));
        QuarantineCaption = Pending.Count == 0
            ? "No goods are waiting for a decision."
            : $"{Pending.Count} item(s) waiting. Goods stay here (and the alert stays on) until you decide.";
    }

    private void Decide(QuarantineRow row, string outcome)
    {
        if (!RefreshPostingAccess()) return;
        if (_busy) return;
        if (!CanDecideQuarantine || !Pending.Contains(row))
        {
            row.NoteText = string.Empty;
            SetStatus("Refresh quarantine and use a current row. Only an allowed owner or manager can decide.", true);
            return;
        }
        _busy = true;
        var saved = false;
        var description = row.QCode + ": " + row.OutcomeLabel(outcome) + ".";
        try
        {
            var result = _services.Quarantine.Dispose(_user, row.ReturnId, outcome, row.NoteText, row.BinId);
            if (!result.Ok)
            {
                LoadQuarantine();
                SetStatus(result.Error ?? "The decision could not be saved. Refresh before trying again.", true);
                return;
            }
            saved = true;
            // Consume the committed row/note before a reload that can fail or pump UI events.
            row.NoteText = string.Empty;
            Pending.Remove(row);
            LoadQuarantine();
            SetStatus("SAVED. " + description + " Do not decide these goods again."
                + (_lastQuarantineLoadSucceeded ? string.Empty : " Quarantine was not reloaded; refresh to see current goods."),
                !_lastQuarantineLoadSucceeded);
        }
        catch (Exception exception)
        {
            _lastQuarantineLoadSucceeded = false;
            Pending.Clear();
            History.Clear();
            OnPropertyChanged(nameof(CanDecideQuarantine));
            QuarantineCaption = "Quarantine was not loaded. Refresh before reviewing goods.";
            _services.Log.Error("Quarantine decision or post-decision refresh failed.", exception);
            SetStatus(saved
                ? "SAVED. " + description + " Do not decide these goods again; refresh quarantine."
                : "The decision outcome could not be confirmed. Refresh quarantine before trying again.", true);
        }
        finally { _busy = false; }
    }

    private void SetStatus(string message, bool isError)
    {
        StatusText = message;
        IsStatusError = isError;
    }
}

public sealed class ReturnRefundMethodOption
{
    public ReturnRefundMethodOption(string method, string label)
    {
        Method = method;
        Label = label;
    }

    public string Method { get; }
    public string Label { get; }
    public override string ToString() => Label;
}

/// <summary>One returnable line of the bill. The quantity box is the only input.</summary>
public sealed class ReturnLineRow : ObservableObject
{
    private readonly Action _changed;
    private string _qtyText = string.Empty;

    public ReturnLineRow(ReturnLineOption line, Action changed)
    {
        _changed = changed;

        SaleItemId = line.SaleItemId;
        ProductId = line.ProductId;
        Name = line.Name;
        UnitLabel = Packs.Display(line.UnitSold);
        SoldLabel = line.SoldLabel;
        ReturnedLabel = line.ReturnedLabel;
        RemainingLabel = line.RemainingLabel;
        MoneyLabel = line.RemainingMoneyLabel;
        MaxUnits = line.RemainingUnits;
        CanReturn = line.CanReturn;
        BinId = line.BinId;
    }

    public int SaleItemId { get; }

    /// <summary>Portion 17: which medicine this bill line was, for its cover thumbnail.</summary>
    public int ProductId { get; }

    /// <summary>Portion 17: the cover path, filled by the page - display only.</summary>
    public string? PhotoPath { get; set; }

    public bool HasNoPhoto => string.IsNullOrWhiteSpace(PhotoPath);

    public string Name { get; }

    public string UnitLabel { get; }

    public string SoldLabel { get; }

    public string ReturnedLabel { get; }

    public string RemainingLabel { get; }

    public string MoneyLabel { get; }

    public double MaxUnits { get; }

    public bool CanReturn { get; }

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

    /// <summary>Quantity coming back, in base units (tablets). Empty = this line is not returned.</summary>
    public string QtyText
    {
        get => _qtyText;
        set
        {
            if (SetProperty(ref _qtyText, value))
            {
                _changed();
            }
        }
    }
}

/// <summary>One item in quarantine, with its note box and the three decisions.</summary>
public sealed class QuarantineRow : ObservableObject
{
    private string _noteText = string.Empty;

    public QuarantineRow(QuarantineItem item, Action<QuarantineRow, string> decide)
    {
        ReturnId = item.ReturnId;
        ProductId = item.ProductId;
        BatchId = item.BatchId;
        BinId = item.BinId;
        QCode = string.IsNullOrWhiteSpace(item.QCode) ? "Q-?" : item.QCode!;
        ProductName = string.IsNullOrWhiteSpace(item.ProductName) ? "(unknown item)" : item.ProductName!;
        QuantityLabel = item.QuantityLabel;
        ReasonLabel = string.IsNullOrWhiteSpace(item.Reason) ? "—" : item.Reason!;
        DateLabel = string.IsNullOrWhiteSpace(item.Date) ? string.Empty : item.Date![..Math.Min(16, item.Date.Length)];

        RestockCommand = new RelayCommand(() => decide(this, QuarantineService.Restocked));
        ExpiredCommand = new RelayCommand(() => decide(this, QuarantineService.Expired));
        SoldCommand = new RelayCommand(() => decide(this, QuarantineService.Sold));
    }

    public int ReturnId { get; }

    public int ProductId { get; }

    public int? BatchId { get; }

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

    public string QCode { get; }

    public string ProductName { get; }

    public string QuantityLabel { get; }

    public string ReasonLabel { get; }

    public string DateLabel { get; }

    public RelayCommand RestockCommand { get; }

    public RelayCommand ExpiredCommand { get; }

    public RelayCommand SoldCommand { get; }

    public string NoteText
    {
        get => _noteText;
        set => SetProperty(ref _noteText, value);
    }

    public string OutcomeLabel(string outcome) => outcome switch
    {
        QuarantineService.Restocked => "back in stock",
        QuarantineService.Expired => "destroyed as damaged/expired",
        QuarantineService.Sold => "sold on",
        _ => outcome
    };
}
