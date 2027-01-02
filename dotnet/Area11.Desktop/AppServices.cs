using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop;

/// <summary>
/// The composition root. It is the only place that constructs the Core services, so the views
/// only ever see interfaces of behaviour, never a database connection (Spec 4.4.3).
/// </summary>
public sealed class AppServices
{
    private AppServices()
    {
        Log = new LogService();

        // Read before the database is opened: on a second counter this file is the only thing that
        // knows where the shop's database even is (F-45).
        Config = ShopConfig.Current;
        Database = new Database();
        Database.Sessions.Enable();
        CommandGuard.CaptureAuthorization = CaptureCommandAuthorization;
        // Runs before routed keyboard/mouse events and TwoWay source updates,including modals.
        // Movement is not an action;do not issue database reads on every mouse move.
        System.Windows.Input.InputManager.Current.PreProcessInput += (_, e) =>
        {
            var input = e.StagingItem.Input;
            if (CurrentUser is not null
                && (input is System.Windows.Input.KeyEventArgs
                    || input is System.Windows.Input.TextCompositionEventArgs
                    || input is System.Windows.Input.MouseButtonEventArgs
                    || input is System.Windows.Input.MouseWheelEventArgs)
                && !CheckInteractiveSession()) e.Cancel();
        };
        Audit = new AuditService(Database, Log);
        Permissions = new PermissionService(Database, Log, Audit);
        PermissionInspector = new PermissionInspectionService(Database, Log);
        Settings = new SettingsService(Database, Audit, Log, Permissions);
        PartnerAccess = new PartnerAccessService(Database, Permissions, Log);
        Auth = new AuthService(Database, Audit, Settings, Log);
        DefaultPassword = new OwnerDefaultPasswordService(Database, Audit, Settings, Log);
        OperationIdentity = new OperationIdentityService(Database, Audit, Log);
        AppLabels = new AppLabelService(Settings, Permissions);
        Numbering = new NumberingService(Settings);
        Products = new ProductService(Database, Audit, Log, permissions: Permissions, settings: Settings, identity: OperationIdentity);
        LocationManagement = new LocationManagementService(Database, Audit, Log);
        Places = new PlaceService(Database, Audit, Log);
        Partners = new PartnerService(Database, Audit, Log);
        Ledger = new CustomerLedgerService(Database, Audit, Settings, Permissions, Log, identity: OperationIdentity);
        SupplierLedger = new SupplierLedgerService(Database, Audit, Numbering, Settings, Permissions, Log, identity: OperationIdentity);
        Pricing = new PricingAllowanceService(Database, Audit, Log);
        Sales = new SaleService(Database, Audit, Numbering, Settings, Permissions, Log, identity: OperationIdentity);
        Purchases = new PurchaseService(Database, Audit, Numbering, Settings, Permissions, Log, OperationIdentity);
        PurchaseHistory = new PurchaseHistoryService(Database, Settings, Permissions, Log);
        Holds = new HoldCartService(Database, Audit, Numbering, Permissions, Sales, Log);
        Drafts = new DraftService(Database, Audit, Sales, Purchases, Permissions, Log);
        Returns = new ReturnService(Database, Audit, Numbering, Settings, Permissions, Log, identity: OperationIdentity);
        Quarantine = new QuarantineService(Database, Audit, Permissions, Log);
        ReturnReceipts = new ReturnReceiptService(Database, Settings, Log, Permissions);
        // The paper two people sign when the drawer changes hands (F-55).
        HandoverSlips = new HandoverSlipService(Settings);
        try
        {
            AlertLocalState = new AlertLocalStateStore();
        }
        catch (Exception exception)
        {
            // Local acknowledgement storage must never prevent the shared shop board from starting.
            Log.Error("The PC-local alert-state file is unavailable; local read/snooze actions will be disabled.", exception);
        }
        Alert = new AlertService(Database, Settings, Audit, Permissions, Log, localState: AlertLocalState);
        Provisional = new ProvisionalReturnService(Database, Audit, Numbering, Permissions, Log, Settings);
        Stock = new StockService(Database, Audit, Settings, Permissions, Log);
        StockTake = new StockTakeService(Database, Audit, Numbering, Settings, Permissions, Log, OperationIdentity);
        PhysicalAudit = new PhysicalAuditService(Database, Audit, Settings, Permissions, Log);
        Shifts = new ShiftService(Database, Audit, Permissions, Log, Auth, Settings);
        SafeCash = new SafeCashService(Database, Audit, Permissions, Log, OperationIdentity);
        WalletTransfers = new OnlineTransferService(Database, Audit, Log,
            new OnlineLedgerService(Database, Audit, Log), OperationIdentity);
        // Built AFTER the drawer service: the dashboard's "cash drawer" line asks it for the
        // figure the counter will count against, instead of inventing a second formula.
        Dashboard = new DashboardService(Database, Settings, Permissions, Log, Shifts);
        // Roman point 1, second half: the written record of a drawer left open - written by the
        // three doors (sign-out, app close, sign-in window) before they let anybody go.
        ShiftsLeave = new ShiftLeaveService(Database, Audit, Shifts, Log);
        CashOut = new ExpenseService(Database, Audit, Settings, Permissions, Log, identity: OperationIdentity);
        ExpenseCategories = new ExpenseCategoryService(Database, Audit, Permissions, Log);
        Recovery = new RecoveryService(Database, Audit, Settings, Permissions, Log);
        Reports = new ReportService(Database, Settings, Permissions, Log);
        MoneyFlow = new MoneyFlowService(Database, Permissions, Log, Shifts, Audit);
        Tax = new TaxService(Database, Settings, Permissions, Log);
        AuditHistory = new AuditHistoryService(Database, Permissions, Log, Settings);
        ProvisionalReceipts = new ProvisionalReceiptService(Provisional, Settings, Log);
        Receipts = new ReceiptService(Database, Settings, Log, Permissions);
        Printer = new PrinterService(Settings, Log);
        WhatsApp = new WhatsAppService(Settings, Log);
        ExternalDocuments = new ExternalDocumentService(Database, Settings, Permissions, Log);
        Backup = new BackupService(Database, Settings, Audit, Permissions, Log,
            passwordStore: new WindowsBackupPasswordStore(Database.FilePath));
        Import = new ImportService(Database, Audit, Permissions, Log, Settings);
        Workbooks = new WorkbookService(Database, Audit, Permissions, Settings, Log, Import);
        LocationWorkbooks = new LocationStockWorkbookService(Database, Audit, Log);
        Reorder = new ReorderService(Database, Audit, Settings, Permissions, Log);
        ProductHistory = new ProductHistoryService(Database, Settings, Permissions, Log);
        StockMinus = new StockMinusService(Database, Audit, Permissions, Log, Settings);
        Photos = new PhotoService(Database, Audit, Permissions, Log);
        CustomFields = new CustomFieldService(Database, Audit, Permissions, Log);
        NativeFields = new NativeFieldPolicyService(Database, Audit, Log);
        Barcodes = new BarcodeService(Database, Audit, Permissions, Log);
        Reps = new RepService(Database, Audit, Settings, Permissions, Log);
        DoctorPoints = new DoctorPointsService(Database, Audit, Permissions, Log);
        Hardware = new HardwareService(Settings, Audit, Permissions, Log);
        // The one service that talks to the internet. Its rules are in Core; the wire is a
        // replaceable piece so every test runs without a network (F-48).
        Cloud = new SyncService(Database, Settings, Audit, Permissions, Log, Backup, new SupabaseTransport());
        // Startup and protected close: the policy is Core, the registry entry is Windows-only, so
        // the store is constructed here at the composition root (Portion 16).
        IAutoStartStore machineStart = TestDataRuntime.IsActive
            ? (IAutoStartStore)new TestDataAutoStartStore()
            : new HklmRunStore();
        IAutoStartStore userStart = TestDataRuntime.IsActive
            ? (IAutoStartStore)new TestDataAutoStartStore()
            : new HkcuRunStore();
        Startup = new StartupService(Settings, Auth, Permissions, Audit, Log, machineStart, userStart);
        // The bill history and its reprint: the same ReceiptService that printed the original (F-52).
        History = new SaleHistoryService(Database, Receipts, ReturnReceipts, Audit, Permissions, Log);
        SaleExceptions = new SaleExceptionService(Database, Audit, Permissions, Log);
        TimeCorrection = new TimeCorrectionService(Database, Audit, Log);
        // Do the books add up? A read-only check over the shop's own rows (F-54).
        Books = new BookCheckService(Database, Permissions, Log, Settings);
        Lan = new LanService(Database, Audit, Log, Config);
        Focus = new FocusGuardService(Settings, Audit, Log);
    }

    public Database Database { get; }

    /// <summary>The one line that decides where this PC keeps the shop's database (F-45).</summary>
    public ShopConfig Config { get; }

    /// <summary>The second counter: prepare the main PC, join from the other one.</summary>
    public LanService Lan { get; }

    public LogService Log { get; }

    public AuditService Audit { get; }

    public SettingsService Settings { get; }

    /// <summary>Editable application section names (E-12/S-05), backed by the same settings table.</summary>
    public AppLabelService AppLabels { get; }

    public AuthService Auth { get; }

    /// <summary>Portion 2: the first-start mandatory change of the factory owner password.</summary>
    public OwnerDefaultPasswordService DefaultPassword { get; }

    public OperationIdentityService OperationIdentity { get; }

    public PermissionService Permissions { get; }

    public PartnerAccessService PartnerAccess { get; }

    public PermissionInspectionService PermissionInspector { get; }

    public NumberingService Numbering { get; }

    public ProductService Products { get; }

    public LocationManagementService LocationManagement { get; }

    public DashboardService Dashboard { get; }

    public PlaceService Places { get; }

    public PartnerService Partners { get; }

    public CustomerLedgerService Ledger { get; }

    public SupplierLedgerService SupplierLedger { get; }

    public PricingAllowanceService Pricing { get; }

    public SaleService Sales { get; }

    public PurchaseService Purchases { get; }

    /// <summary>Read-only Stock → Purchase Bills history; it never posts or settles a supplier.</summary>
    public PurchaseHistoryService PurchaseHistory { get; }

    public HoldCartService Holds { get; }
    public DraftService Drafts { get; }

    public ReturnService Returns { get; }

    public QuarantineService Quarantine { get; }

    public ReturnReceiptService ReturnReceipts { get; }

    public AlertService Alert { get; }

    /// <summary>This PC's profile-local alert acknowledgement and snooze store.</summary>
    public AlertLocalStateStore? AlertLocalState { get; }

    public ProvisionalReturnService Provisional { get; }

    public StockService Stock { get; }

    public StockTakeService StockTake { get; }

    public PhysicalAuditService PhysicalAudit { get; }

    public OnlineTransferService WalletTransfers { get; }
    public ShiftService Shifts { get; }

    public SafeCashService SafeCash { get; }

    public ShiftLeaveService ShiftsLeave { get; }

    public ExpenseService CashOut { get; }

    public ExpenseCategoryService ExpenseCategories { get; }

    public RecoveryService Recovery { get; }

    public ReportService Reports { get; }

    /// <summary>One authorized read-only snapshot of cash and wallet movement, with confirmed totals.</summary>
    public MoneyFlowService MoneyFlow { get; }

    /// <summary>The month's tax for the accountant (F-49).</summary>
    public TaxService Tax { get; }

    /// <summary>The printer and scanner test the owner runs on his own PC (F-46).</summary>
    public HardwareService Hardware { get; }

    /// <summary>The Supabase mirror: push, look, bring (F-48).</summary>
    public SyncService Cloud { get; }

    public StartupService Startup { get; }

    /// <summary>The screen lockdown's memory: away-episodes and killed runs (owner, Nov 2026).</summary>
    public FocusGuardService Focus { get; }

    /// <summary>Find any bill and print it again (F-52).</summary>
    public SaleHistoryService History { get; }

    public SaleExceptionService SaleExceptions { get; }

    public TimeCorrectionService TimeCorrection { get; }

    /// <summary>The read-only "do the books add up?" check (F-54) - it never writes a row.</summary>
    public BookCheckService Books { get; }

    public AuditHistoryService AuditHistory { get; }

    public ProvisionalReceiptService ProvisionalReceipts { get; }

    public ReceiptService Receipts { get; }

    public PrinterService Printer { get; }

    /// <summary>Portion 12: the native-app link and the prepared PDF, shared by every page.</summary>
    public WhatsAppService WhatsApp { get; }

    public ExternalDocumentService ExternalDocuments { get; }

    /// <summary>The handover slip - the same receipt object as the sale receipt, printed the same way.</summary>
    public HandoverSlipService HandoverSlips { get; }

    public BackupService Backup { get; }

    public ReorderService Reorder { get; }

    /// <summary>Portion 13: every purchase and sale of one medicine, with honest totals.</summary>
    public ProductHistoryService ProductHistory { get; }

    public StockMinusService StockMinus { get; }

    public PhotoService Photos { get; }

    public CustomFieldService CustomFields { get; }

    public BarcodeService Barcodes { get; }

    /// <summary>Medical reps, doctors and lifetime profit (F-44).</summary>
    public RepService Reps { get; }

    /// <summary>Separate prescription Doctor points, monthly activity and Owner-approved bonuses.</summary>
    public DoctorPointsService DoctorPoints { get; }

    public ImportService Import { get; }

    /// <summary>Native .xlsx templates, all-data download and safe bulk update (T-10).</summary>
    public WorkbookService Workbooks { get; }

    /// <summary>Owner-only cabinet/bin/batch quantity reconstruction and relocation.</summary>
    public LocationStockWorkbookService LocationWorkbooks { get; }

    public NativeFieldPolicyService NativeFields { get; }

    public User? CurrentUser { get; private set; }

    public bool UsesDefaultOwnerPassword { get; private set; }

    /// <summary>Migrate, seed, load settings — in that order, and fail loudly if any step fails.</summary>
    public static AppServices Create()
    {
        var services = new AppServices();

        // First line in the log: if the next start dies, the file shows how far it got. The
        // Windows account name is deliberately not logged (portion 2) - the file travels.
        services.Log.Info($"Starting Area11 v{BuildInfo.Version} ({BuildInfo.CodeName}).");

        var migrations = new MigrationRunner(services.Database, services.Log);
        var applied = migrations.ApplyPending();
        services.Log.Info($"Database ready at {services.Database.FilePath} ({applied} migration(s) applied).");

        services.Settings.EnsureDefaults();
        new SeedService(services.Database, services.Log).Seed();
        if (TestDataRuntime.IsActive && TestDataRuntime.SeedRequested)
            TestDataFixture.Seed(services);
        var fieldDefaults = services.NativeFields.EnsureDefaults();
        if (!fieldDefaults.Ok) throw new InvalidOperationException(fieldDefaults.Error);
        services.Settings.Reload();

        services.UsesDefaultOwnerPassword =
            new SeedService(services.Database, services.Log).UsesDefaultOwnerPassword();

        return services;
    }

    /// <summary>
    /// Portion 2: re-read the factory-password state from the database. Called after a change that
    /// reported success - the window may only open business screens once the database agrees the
    /// factory word no longer opens the owner seat.
    /// </summary>
    public void RefreshDefaultOwnerPasswordState() =>
        UsesDefaultOwnerPassword = DefaultPassword.IsFactoryDefault();

    public void SignIn(User user)
    {
        var proof = Auth.CheckSession(user);
        if (!proof.Ok) throw new InvalidOperationException(proof.Error);
        if (!ReferenceEquals(CurrentUser, user)) Database.Sessions.Revoke(CurrentUser);
        CurrentUser = user;
        _authenticationLost = false;
        NotifyHistoryAccessChanged();

        // Roman point 1, second half (the spec's risk 2): the doors write the leave record, but a
        // killed app, a power cut or a Windows shutdown passes no door at all. Without this line the
        // next person could not take that drawer over (answer 4A needs evidence) and the shop would
        // stay stopped until the leaver returned. So the FIRST signed-in person is the witness: an
        // open drawer that is not his own and has no record gets one, marked 'crash'/'not_stated'.
        // It claims nothing that was not seen. Never throws: a record that cannot be written must
        // not stop a sign-in. Deliberately AFTER the history notice, which must never wait on a
        // database write this screen does not need.
        ShiftsLeave.RecordIfCrashed(user);
        Log.Info($"Signed in: {user.Name} ({user.RoleLabel}).");
    }

    public void SignOut()
    {
        Database.Sessions.Revoke(CurrentUser);
        CurrentUser = null;
        NotifyHistoryAccessChanged();
        SessionWatch.Stop();
    }

    // Local settings/staff writers notify open history without waiting for its remote-access timer.
    public event Action? HistoryAccessChanged;

    /// <summary>
    /// Raised when Settings are saved (any scope). Lightweight observers (the counter's search
    /// layout) re-read their own keys - the frame never pulls a page's strings in behind it.
    /// </summary>
    public event Action? SettingsSaved;

    /// <summary>
    /// Session-only POS layout preview (owner 2026-12-02): the open counter follows the Settings
    /// picker instantly, the database takes the choice on Save, and the saved choice is what
    /// returns on restart. Normalised on the way in; anything else reads as the shipping default.
    /// </summary>
    public string? PosSearchLayoutOverride { get; private set; }

    public void PreviewPosSearchLayout(string layout)
    {
        PosSearchLayoutOverride = layout is "side" or "dropdown" or "fullscreen" ? layout : null;
        NotifySettingsSaved();
    }

    /// <summary>Drops any session preview; the open counter falls back to the saved choice.</summary>
    public void ClearPosSearchLayoutPreview()
    {
        PosSearchLayoutOverride = null;
        NotifySettingsSaved();
    }

    /// <summary>Observers must never take the settings save down; a throwing handler is logged and skipped.</summary>
    public void NotifySettingsSaved()
    {
        var handlers = SettingsSaved;
        if (handlers is null)
        {
            return;
        }

        foreach (var handler in handlers.GetInvocationList())
        {
            try
            {
                ((Action)handler)();
            }
            catch (Exception exception)
            {
                Log.Error("A settings observer failed while applying the new settings.", exception);
            }
        }
    }

    public void NotifyHistoryAccessChanged()
    {
        if (HistoryAccessChanged is not { } handlers) return;
        foreach (Action handler in handlers.GetInvocationList())
        {
            try { handler(); }
            catch (Exception exception) { Log.Error("History access refresh failed.", exception); }
        }
    }

    private bool _authenticationLost;
    public event Action? AuthenticationLost;

    private Func<bool> CaptureCommandAuthorization()
    {
        var origin = CurrentUser;
        return () => origin is null ? CurrentUser is null
            : ReferenceEquals(CurrentUser, origin) && CheckInteractiveSession();
    }

    /// <summary>Next-action guard plus shell timer. Failure is not treated as a valid login.</summary>
    public bool CheckInteractiveSession()
    {
        if (CurrentUser is null || _authenticationLost) return false;
        var valid = Auth.CheckSession(CurrentUser).Ok;
        if (valid && SessionWatch.Running)
            valid = !SessionPolicy.Check(SessionWatch.SignedInAt, SessionWatch.LastActivityAt,
                TimeSource.Now, Settings.GetInt("session.idleHours", 2)).Expired;
        if (valid) return true;
        _authenticationLost = true;
        NotifyHistoryAccessChanged();
        AuthenticationLost?.Invoke();
        return false;
    }
}
