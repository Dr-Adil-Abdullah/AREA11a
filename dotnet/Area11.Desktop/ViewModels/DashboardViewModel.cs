using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

public enum DashboardLink
{
    LayoutSettings,
    Audit,
    Counter,
    Bills,
    OpenDisputes,
    Sales,
    Profit,
    Credit,
    Products,
    LowStock,
    StockMinus,
    Expiry,
    Payable,

    /// <summary>The drawer page itself - the "Cash drawer" button goes here (owner, 2026-11-30).</summary>
    Shift
}

public sealed class DashboardViewModel : ObservableObject, IEmptyPage
{
    /// <summary>
    /// Why this page has nothing on it, in the shop's words (v0.33.0, D-89).
    ///
    /// The dashboard is "empty" only for a shop that has not started: no medicine on the shelf and
    /// no bill today. A shop that has medicines but a quiet morning still has something to show
    /// (stock, khata, expiry), and calling that empty would be wrong.
    /// </summary>
    public EmptyHint? EmptyHint => EmptyPage.When(_isEmptyShop, "Dashboard");

    private readonly AppServices _services;
    private readonly User _user;
    private readonly Action<DashboardLink>? _navigate;
    private string _statusMessage = string.Empty;
    private bool _hasAlert;
    private bool _canSeeProfit;
    private bool _isEmptyShop;

    public DashboardViewModel(AppServices services, User user, Action<DashboardLink>? navigate = null)
    {
        _services = services;
        _user = user;
        _navigate = navigate;
        OpenLayoutSettingsCommand = new RelayCommand(() => Open(DashboardLink.LayoutSettings));
        OpenAuditCommand = new RelayCommand(() => Open(DashboardLink.Audit));
        OpenCounterCommand = new RelayCommand(() => Open(DashboardLink.Counter), () => _services.Permissions.Can(_user, Modules.Pos));
        RefreshCommand = new RelayCommand(Load);
        OpenBillsCommand = new RelayCommand(() => Open(DashboardLink.Bills));
        OpenSalesCommand = new RelayCommand(() => Open(DashboardLink.Sales));
        OpenProfitCommand = new RelayCommand(() => Open(DashboardLink.Profit));
        OpenCreditCommand = new RelayCommand(() => Open(DashboardLink.Credit));
        OpenProductsCommand = new RelayCommand(() => Open(DashboardLink.Products));
        OpenLowStockCommand = new RelayCommand(() => Open(DashboardLink.LowStock));
        OpenStockMinusCommand = new RelayCommand(() => Open(DashboardLink.StockMinus));
        OpenExpiryCommand = new RelayCommand(() => Open(DashboardLink.Expiry));
        OpenPayableCommand = new RelayCommand(() => Open(DashboardLink.Payable));
        OpenShiftCommand = new RelayCommand(() => Open(DashboardLink.Shift));
        Load();
    }

    public bool IsOwner => _user.IsOwner;
    public RelayCommand OpenLayoutSettingsCommand { get; }
    public RelayCommand OpenAuditCommand { get; }
    public bool CanSeeAudit => _services.AuditHistory.CheckAccess(_user) is { Ok: true, Value: true };
    public bool SnapshotLoaded { get; private set; }
    public bool CanSeeBills { get; private set; }
    public string RecentHint { get; private set; } = string.Empty;
    public IReadOnlyList<SaleHistoryRow> RecentBills { get; private set; } = Array.Empty<SaleHistoryRow>();
    public string ParkedText { get; private set; } = "—";
    public string TodayBilledCreditText { get; private set; } = "—";
    public IReadOnlyList<ReportItemRow> TopSellers { get; private set; } = Array.Empty<ReportItemRow>();
    public string TopSellersHint { get; private set; } = string.Empty;
    public string WalletText { get; private set; } = string.Empty;
    public string Layout => DashboardLayouts.Normalize(_services.Settings.GetString(DashboardLayouts.Key));
    public bool CanReadPeriods { get; private set; }
    public string ExpensesText { get; private set; } = "—";
    public ReportTotals? WeekTotals { get; private set; }
    public bool HasWeekTotals => WeekTotals is not null;
    public string WeekError { get; private set; } = string.Empty;
    public bool HasWeekError => WeekError.Length > 0;
    public ReportTotals? MonthTotals { get; private set; }
    public bool HasMonthTotals => MonthTotals is not null;
    public string MonthError { get; private set; } = string.Empty;
    public bool HasMonthError => MonthError.Length > 0;
    private bool _periodsLoaded;
    private bool _extended;
    public bool Extended
    {
        get => _extended;
        set { if (SetProperty(ref _extended, value)) { PeriodIndex = 0; if (value) ReadPeriods(); } }
    }
    private int _periodIndex;
    public int PeriodIndex
    {
        get => _periodIndex;
        set { if (SetProperty(ref _periodIndex, value) && value > 0) ReadPeriods(); }
    }
    private void ReadPeriods()
    {
        if (!CanReadPeriods || _periodsLoaded) return;
        _periodsLoaded = true;

        var week = _services.Reports.PeriodTotals(ReportRange.Last7, _user);
        WeekTotals = week.Ok ? week.Value : null;
        WeekError = WeekTotals is null ? week.Error ?? "Totals unavailable" : string.Empty;
        OnPropertyChanged(nameof(WeekTotals));
        OnPropertyChanged(nameof(HasWeekTotals));
        OnPropertyChanged(nameof(WeekError));
        OnPropertyChanged(nameof(HasWeekError));

        var month = _services.Reports.PeriodTotals(ReportRange.ThisMonth, _user);
        MonthTotals = month.Ok ? month.Value : null;
        MonthError = MonthTotals is null ? month.Error ?? "Totals unavailable" : string.Empty;
        OnPropertyChanged(nameof(MonthTotals));
        OnPropertyChanged(nameof(HasMonthTotals));
        OnPropertyChanged(nameof(MonthError));
        OnPropertyChanged(nameof(HasMonthError));
    }

    public RelayCommand OpenCounterCommand { get; }
    public RelayCommand RefreshCommand { get; }
    public RelayCommand OpenBillsCommand { get; }
    public RelayCommand OpenSalesCommand { get; }
    public RelayCommand OpenProfitCommand { get; }
    public RelayCommand OpenCreditCommand { get; }
    public RelayCommand OpenProductsCommand { get; }
    public RelayCommand OpenLowStockCommand { get; }
    public RelayCommand OpenStockMinusCommand { get; }
    public RelayCommand OpenExpiryCommand { get; }
    public RelayCommand OpenPayableCommand { get; }
    public RelayCommand OpenShiftCommand { get; }

    private void Open(DashboardLink link) => _navigate?.Invoke(link);

    public string StoreName => _services.Settings.GetString("store.name");

    public string TodayText => TimeSource.Now.ToString("dddd, dd MMMM yyyy");

    public string BillsText { get; private set; } = "0";

    public string SalesText { get; private set; } = "Rs 0";

    public string ProfitText { get; private set; } = "Rs 0";

    /// <summary>
    /// The profit card is shown only to a person who may see profit. A cashier standing at the
    /// counter can read the drawer; what the shop earns on the day is the owner's business (D-75).
    /// </summary>
    public bool CanSeeProfit
    {
        get => _canSeeProfit;
        private set => SetProperty(ref _canSeeProfit, value);
    }

    public string CreditText { get; private set; } = "Rs 0";

    public string PayableText { get; private set; } = "Rs 0";

    public string ProductsText { get; private set; } = "0";

    public string LowStockText { get; private set; } = "0";

    public string NegativeText { get; private set; } = "0";

    /// <summary>Batches inside the owner's nearest expiry band - the same band Settings changes.</summary>
    public string ExpiringText { get; private set; } = "0";

    /// <summary>Batches already past their date, with stock still on the shelf.</summary>
    public string ExpiryText { get; private set; } = "0";

    /// <summary>
    /// The "Cash drawer" button, in the owner's own words: whether a shift is open, and - when one
    /// is - the money the counter will count against at closing. A person who may not work the
    /// drawer is told the shift is open and that the figure is not theirs to read; the card never
    /// shows a confident "Rs 0" it did not read.
    /// </summary>
    public string ShiftText { get; private set; } = "No shift open";

    /// <summary>The supplier total button's second line: who the shop owes the most to.</summary>
    public string MostOwedText { get; private set; } = string.Empty;

    /// <summary>The total itself, so the button can show "Supplier payable" and the figure apart.</summary>
    public string PayableAmountText { get; private set; } = "Rs 0";

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public bool HasAlert
    {
        get => _hasAlert;
        private set => SetProperty(ref _hasAlert, value);
    }

    private void Load()
    {
        OnPropertyChanged(nameof(Layout));
        var result = _services.Dashboard.GetSnapshot(_user);
        SnapshotLoaded = result.Ok && result.Value is not null;
        OnPropertyChanged(nameof(SnapshotLoaded));
        if (!result.Ok || result.Value is null)
        {
            HasAlert = true;
            StatusMessage = result.Error ?? "The dashboard could not be loaded.";
            return;
        }

        var snapshot = result.Value;

        // A brand-new shop: nothing on the shelf and nothing billed. Set here, where the numbers
        // arrive, so the card cannot claim a shop is new after a single sale (D-89).
        _isEmptyShop = snapshot.Products == 0 && snapshot.TodayBills == 0;
        OnPropertyChanged(nameof(EmptyHint));

        var held = _services.Holds.Count(_user);
        ParkedText = held.Ok ? held.Value.ToString() : "—";
        WalletText = string.Join("   ·   ", snapshot.Wallets.Select(w => w.Tag + " " + w.BalanceText));
        RecentBills = snapshot.RecentBills;
        RecentHint = RecentBills.Count == 0 ? "No bills yet today" : "Latest bills today";
        CanSeeBills = snapshot.CanSeeBills;
        TodayBilledCreditText = Money.Format(snapshot.TodayBilledCreditPaisa);
        OnPropertyChanged(nameof(TodayBilledCreditText));
        OnPropertyChanged(nameof(RecentBills));
        OnPropertyChanged(nameof(RecentHint));
        OnPropertyChanged(nameof(CanSeeBills));
        OnPropertyChanged(nameof(ParkedText));
        OnPropertyChanged(nameof(WalletText));
        BillsText = snapshot.TodayBills.ToString();
        SalesText = Money.Format(snapshot.TodaySalesPaisa);
        ProfitText = Money.Format(snapshot.TodayProfitPaisa);
        CreditText = Money.Format(snapshot.CustomerCreditPaisa);
        PayableText = Money.Format(snapshot.SupplierPayablePaisa);
        ProductsText = snapshot.Products.ToString();
        LowStockText = snapshot.LowStock.ToString();
        NegativeText = snapshot.NegativeStock.ToString();
        ExpiringText = snapshot.ExpiringSoon.ToString();
        ExpiryText = snapshot.Expired.ToString();
        CanSeeProfit = snapshot.CanSeeProfit;
        CanReadPeriods = snapshot.TodayExpensesPaisa.HasValue;
        ExpensesText = snapshot.TodayExpensesPaisa is long expense ? Money.Format(expense) : "—";
        var sellers = CanReadPeriods ? _services.Reports.TopToday(_user) : null;
        TopSellers = sellers?.Value?.Take(4).ToArray() ?? Array.Empty<ReportItemRow>();
        TopSellersHint = sellers?.Error ?? (TopSellers.Count == 0 ? "No items sold today" : "Top sellers today");
        OnPropertyChanged(nameof(TopSellers));
        OnPropertyChanged(nameof(TopSellersHint));
        OnPropertyChanged(nameof(CanReadPeriods));
        OnPropertyChanged(nameof(ExpensesText));
        _periodsLoaded = false;
        WeekTotals = MonthTotals = null;
        WeekError = MonthError = string.Empty;
        OnPropertyChanged(nameof(WeekTotals));
        OnPropertyChanged(nameof(HasWeekTotals));
        OnPropertyChanged(nameof(WeekError));
        OnPropertyChanged(nameof(HasWeekError));
        OnPropertyChanged(nameof(MonthTotals));
        OnPropertyChanged(nameof(HasMonthTotals));
        OnPropertyChanged(nameof(MonthError));
        OnPropertyChanged(nameof(HasMonthError));
        if (Extended || PeriodIndex > 0) ReadPeriods();
        PayableAmountText = Money.Format(snapshot.SupplierPayablePaisa);

        ShiftText = !snapshot.ShiftOpen
            ? "No shift open - press to open one"
            : snapshot.CanSeeDrawer
                ? "Shift is open - drawer holds " + Money.Format(snapshot.DrawerExpectedPaisa)
                : "Shift is open - the drawer figure needs the cash permission";

        MostOwedText = snapshot.MostOwedSupplier.Length == 0
            ? "Nothing owed to any supplier"
            : "Most to " + snapshot.MostOwedSupplier + ": " + Money.Format(snapshot.MostOwedPaisa);
        StatusMessage = snapshot.NegativeStock > 0
            ? $"Stock is MINUS on {snapshot.NegativeStock} medicine(s). New decrements are blocked; reconcile by physical count or receive stock."
            : string.Empty;
        HasAlert = snapshot.NegativeStock > 0;

        OnPropertyChanged(nameof(BillsText));
        OnPropertyChanged(nameof(SalesText));
        OnPropertyChanged(nameof(ProfitText));
        OnPropertyChanged(nameof(CreditText));
        OnPropertyChanged(nameof(PayableText));
        OnPropertyChanged(nameof(ProductsText));
        OnPropertyChanged(nameof(LowStockText));
        OnPropertyChanged(nameof(NegativeText));
        OnPropertyChanged(nameof(ExpiringText));
        OnPropertyChanged(nameof(ExpiryText));
        OnPropertyChanged(nameof(ShiftText));
        OnPropertyChanged(nameof(MostOwedText));
        OnPropertyChanged(nameof(PayableAmountText));
    }
}
