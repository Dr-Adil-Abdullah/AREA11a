using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop.ViewModels;

/// <summary>
/// The window frame for the Phase-1 shell: one expanded dark header and no left sidebar.
///
/// The first row carries only the fixed **Area11** wordmark, permission-filtered modules, the signed-
/// in person and a large bell at the top-right. The second row is contextual: it shows the open
/// module's pages, Settings sections when Settings is open, and the category picker on Products.
/// The shop name remains receipt/settings data, not a second application title.
///
/// Navigation still uses the same stable label keys, lazy page factories and PageGuard path. Hiding
/// a module is never the security boundary - every service checks permission again (Spec 7.2.5).
/// </summary>
public sealed class ShellViewModel : ObservableObject
{
    private readonly AppServices _services;

    /// <summary>Portion 16: the frame needs the startup policy for the protected-close prompt.</summary>
    public AppServices Services => _services;
    private readonly User _user;
    private readonly List<NavGroup> _groups = new();

    private NavItem? _selectedNav;
    private ObservableObject? _currentViewModel;
    private SettingsViewModel? _settingsPage;
    private AlertsViewModel? _alertsPage;
    private bool _isShowingAlerts;
    private string _currentPageTitle = string.Empty;
    private bool _showingDrawingFault;
    private bool _userMenuOpen;
    private string _faultBanner = string.Empty;
    private bool _hasFaultBanner;
    private readonly DispatcherTimer _sessionTimer;
    private string _sessionNotice = string.Empty;
    private HeaderCategoryItem? _selectedProductCategory;
    private bool _syncingProductCategory;

    public ShellViewModel(AppServices services, User user)
    {
        _services = services;
        _user = user;

        LogoutCommand = new RelayCommand(Logout);
        // "My settings" opens the Staff & permissions tab (owner's word, Nov 2026): the number is
        // a true SettingsView tab index - kept in step with the section list below, tab for tab.
        OpenOwnerSettingsCommand = new RelayCommand(() => ShowSettings(5));
        OpenAlertsCommand = new RelayCommand(() => OpenAlertBoard(AlertsViewModel.UrgentFilter, false));
        OpenInformationAlertsCommand = new RelayCommand(() => OpenAlertBoard(AlertsViewModel.InformationFilter, false));
        GoHomeCommand = new RelayCommand(GoHome);
        OpenModuleCommand = new RelayCommand<NavItem>(OpenModule);
        OpenPageCommand = new RelayCommand<NavItem>(OpenContextPage);
        OpenSettingsTabCommand = new RelayCommand<SettingsTabItem>(OpenSettingsTab);
        OpenUserMenuCommand = new RelayCommand(() => UserMenuOpen = true);
        CloseUserMenuCommand = new RelayCommand(() => UserMenuOpen = false);
        DismissFaultCommand = new RelayCommand(DismissFault);

        // A button that fails reports here, once, and the page it was on stays exactly as it was
        // (v0.34.0, D-90). Subscribed in the constructor and released in Detach(), because a window
        // that closes must not keep answering for a shell nobody is looking at.
        CommandGuard.Failed += OnCommandFailed;

        ApplyProductPhotoSize();
        RefreshUserPhoto();
        BuildSettingsTabs();
        BuildNavigation();
        RefreshAlerts();

        // The first sign-in of the day makes the daily copy if it is switched on. It never throws
        // without aborting sign-in. Synchronous backup I/O may take time; failures are shown explicitly.
        _services.Backup.RunAutomaticIfDue();
        if (!string.IsNullOrWhiteSpace(_services.Backup.LastFailure))
            System.Windows.MessageBox.Show(_services.Backup.LastFailure, "Automatic backup FAILED",
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);

        // Counter is preferred only if already permitted. Never grant a permission for startup:
        // otherwise use Dashboard, or a permitted page only if Dashboard is unavailable.
        var startKey = StartPagePolicy.Choose(NavItems.Where(item => item.IsPage).Select(item => item.LabelKey));
        SelectedNav = NavItems.FirstOrDefault(item => item.IsPage && item.LabelKey == startKey);

        // The two clocks of the session (v0.35.0, D-92). Started here, at the sign-in, and stopped
        // when this window goes - a timer that outlives its window is a timer that signs somebody
        // out twice.
        SessionWatch.Start();
        _sessionTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _sessionTimer.Tick += (_, _) =>
        {
            CheckSession();
            // CheckSession may have signed out/closed this frame during the same tick.
            if (!SessionWatch.Running || !ReferenceEquals(_services.CurrentUser, _user)) return;
            // Bell counts are live shell state, not only a snooze timer. Refresh every session tick
            // even when nothing is snoozed, so a sale/stock/shift change while this page stays open
            // appears without waiting for the next navigation.
            var snoozeExpired = _nextSnoozeUntil is not null
                                && string.CompareOrdinal(Clock.Now(), _nextSnoozeUntil) >= 0;
            RefreshAlerts();
            if (snoozeExpired && CurrentViewModel is AlertsViewModel board) board.Load();
            TryAutomaticSync();
            if (!SessionWatch.Running || !ReferenceEquals(_services.CurrentUser, _user)) return;

            // Synchronous best-effort shared stamps can wait for SQLite. Not kill/PC proof.
            var heartbeat = _services.Focus.HeartbeatChecked(_user.Name);
            if (!heartbeat.Ok) RunTrail.Step("heartbeat telemetry: " + heartbeat.Error);
            foreach (var warning in heartbeat.Warnings) RunTrail.Step(warning);
        };
        _services.AuthenticationLost += OnAuthenticationLost;
        _sessionTimer.Start();
    }

    public event Action? LoggedOut;

    /// <summary>
    /// Raised when the idle limit or the 12-hour limit ended the session. App shows the sign-in
    /// window; the drawer is **not** closed here, because closing it means counting the cash and a
    /// program must never invent that number (D-92).
    /// </summary>
    public event Action? SessionExpired;

    /// <summary>
    /// Lockdown chrome (v0.67.0): re-raised when the settings page saves the guard tick, so the
    /// frame re-reads it at once. A re-raise, because a page must never reach the window directly.
    /// </summary>
    public event Action? LockdownChromeChanged;

    /// <summary>Any click or key press on the frame counts as work - the idle clock starts again.</summary>
    public void TouchSession()
    {
        // Do not revive an already expired idle session by touching the screen first.
        if (_services.CheckInteractiveSession()) SessionWatch.Touch();
    }

    /// <summary>The warning line in the top bar, or empty when there is no hurry.</summary>
    public string SessionNotice
    {
        get => _sessionNotice;
        private set
        {
            if (SetProperty(ref _sessionNotice, value))
            {
                OnPropertyChanged(nameof(HasSessionNotice));
            }
        }
    }

    public bool HasSessionNotice => _sessionNotice.Length > 0;

    /// <summary>
    /// Reads both clocks once every 30 seconds (v0.35.0, D-92). The rule is in `SessionPolicy`, so
    /// the tests can prove it without a window; this method only carries out the verdict.
    /// </summary>
    /// <summary>
    /// Portion 15: the automatic cloud push, once per timer tick when it is due. The due check is
    /// cheap (settings only, no network); the push itself runs on a background thread, so the counter
    /// never freezes for the cloud. Nothing here can throw out: the service swallows everything, and
    /// this method keeps its own catch for the handoff itself. Only while signed in - the shell and
    /// its timer die on sign-out, and the tick quietly does nothing when automatic is off.
    /// </summary>
    private void TryAutomaticSync()
    {
        try
        {
            if (!_services.Cloud.IsAutomaticDue())
            {
                return;
            }

            Task.Run(() =>
            {
                try
                {
                    _services.Cloud.RunAutomaticIfDue();
                }
                catch (Exception exception)
                {
                    _services.Log.Error("The automatic push did not run.", exception);
                }
            });
        }
        catch (Exception exception)
        {
            _services.Log.Error("The automatic push did not run.", exception);
        }
    }

    private void CheckSession()
    {
        if (!SessionWatch.Running)
        {
            return;
        }

        if (!_services.CheckInteractiveSession()) { OnAuthenticationLost(); return; }
        var hours = _services.Settings.GetInt("session.idleHours", 2);
        var check = SessionPolicy.Check(
            SessionWatch.SignedInAt, SessionWatch.LastActivityAt, TimeSource.Now, hours);

        if (check.Expired)
        {
            ExpireSession(check);
            return;
        }

        SessionNotice = !check.Warning
            ? string.Empty
            : check.Next == SessionEnd.HardCap
                ? "Signed out in " + SessionPolicy.MinutesLeft(check) +
                  " minutes: the 12-hour limit cannot be extended by touching the screen."
                : "Signed out in " + SessionPolicy.MinutesLeft(check) +
                  " minutes because the counter is idle - touch the screen to stay signed in.";
    }

    private void OnAuthenticationLost()
    {
        // A command may be inside a modal;close through the existing ordered sign-out path on
        // the dispatcher,not re-entrantly inside a binding/property/Closing callback.
        Application.Current.Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!SessionWatch.Running || !ReferenceEquals(_services.CurrentUser, _user)) return;
            _sessionTimer.Stop();
            SessionWatch.Stop();
            SessionNotice = "Sign in again: the account/password/PIN changed, the session expired, or verification failed.";
            SessionHandover.Mark(_services.Settings, _user.Name);
            _services.Auth.Logout(_user);
            _services.SignOut();
            SessionExpired?.Invoke();
        }));
    }

    /// <summary>Carries out an expired session: a note if the drawer is open, then the sign-in window.</summary>
    private void ExpireSession(SessionCheck check)
    {
        if (!SessionWatch.Running)
        {
            return;
        }

        _sessionTimer.Stop();
        SessionWatch.Stop();
        SessionNotice = string.Empty;

        var reason = check.End == SessionEnd.HardCap ? "the 12-hour limit" : "the idle limit";
        RunTrail.Step("session ended by " + reason + " for " + _user.RoleLabel);
        _services.Log.Info("Signed out automatically by " + reason + " for " + _user.Name + ".");

        // A drawer that is still open must be counted by a person, so it stays open and a note is
        // left where the next sign-in will find it (SessionHandover).
        var drawer = _services.Shifts.DrawerState(_user);
        if (!drawer.Ok) _services.Log.Info("Drawer state was unknown during session expiry; sign-out continues without claiming it is closed.");
        if (!drawer.Ok || drawer.Value)
        {
            SessionHandover.Mark(_services.Settings, _user.Name);
        }

        _services.Auth.Logout(_user);
        _services.SignOut();
        SessionExpired?.Invoke();
    }

    /// <summary>Closes the user's own menu and stops listening to the command guard.</summary>
    public void Detach()
    {
        CommandGuard.Failed -= OnCommandFailed;
        _services.AuthenticationLost -= OnAuthenticationLost;
        // Equivalent to null-conditional event removal, also readable by the static C# grammar.
        if (_settingsPage is not null)
        {
            _settingsPage.LockdownChromeChanged -= ForwardChromeChanged;
        }
        _sessionTimer.Stop();
        SessionWatch.Stop();
        UserMenuOpen = false;
    }

    private void ForwardChromeChanged() => LockdownChromeChanged?.Invoke();

    /// <summary>
    /// The line above the page after a button failed, or empty when nothing has failed
    /// (v0.34.0, D-90). It names the button, says the page is still open, and names the report file
    /// when one was written - the owner is asked to send a file, so the file has to be findable.
    /// </summary>
    public string FaultBanner
    {
        get => _faultBanner;
        private set => SetProperty(ref _faultBanner, value);
    }

    public bool HasFaultBanner
    {
        get => _hasFaultBanner;
        private set => SetProperty(ref _hasFaultBanner, value);
    }

    public RelayCommand DismissFaultCommand { get; }

    private void OnCommandFailed(CommandOutcome outcome)
    {
        // The trail is what makes "no file" readable later (D-90): the button, the time and the
        // exact fault, in the same small file the report tool prints.
        RunTrail.Step("FAILED button \"" + outcome.Name + "\": " + outcome.Detail);

        FaultBanner = outcome.Sentence
                      + (outcome.HasReport ? " The whole detail was written to: " + outcome.ReportPath : string.Empty);
        HasFaultBanner = true;
    }

    private void DismissFault()
    {
        FaultBanner = string.Empty;
        HasFaultBanner = false;
    }

    /// <summary>Every permitted destination, retained for stable-key navigation and existing drill-downs.</summary>
    public ObservableCollection<NavItem> NavItems { get; } = new();

    /// <summary>Permission-filtered top-level destinations; Dashboard is reached through the Area11 wordmark.</summary>
    public ObservableCollection<NavItem> ModuleItems { get; } = new();

    /// <summary>Pages belonging to the open module in the contextual second row.</summary>
    public ObservableCollection<NavItem> SubNavItems { get; } = new();

    /// <summary>The eight existing Settings sections, presented by the shell instead of a tab strip.</summary>
    public ObservableCollection<SettingsTabItem> SettingsTabItems { get; } = new();

    /// <summary>All/categories for the open Products page; the id is the only filter identity.</summary>
    public ObservableCollection<HeaderCategoryItem> ProductCategories { get; } = new();

    public RelayCommand LogoutCommand { get; }

    public RelayCommand OpenOwnerSettingsCommand { get; }

    /// <summary>The bell: it opens the alerts PAGE, not a side panel (D-51).</summary>
    public RelayCommand OpenAlertsCommand { get; }
    public RelayCommand OpenInformationAlertsCommand { get; }

    /// <summary>The small logo: back to the dashboard from anywhere.</summary>
    public RelayCommand GoHomeCommand { get; }

    /// <summary>Opens a module's current page, or its first page when entering that module.</summary>
    public ICommand OpenModuleCommand { get; }

    /// <summary>Opens the clicked contextual page through the same guarded SelectedNav route.</summary>
    public ICommand OpenPageCommand { get; }

    /// <summary>Opens Settings and selects the clicked existing Settings section.</summary>
    public ICommand OpenSettingsTabCommand { get; }

    public RelayCommand OpenUserMenuCommand { get; }

    public RelayCommand CloseUserMenuCommand { get; }

    /// <summary>True while the alerts page is on the screen; it lights the bell up.</summary>
    public bool IsShowingAlerts
    {
        get => _isShowingAlerts;
        private set
        {
            if (SetProperty(ref _isShowingAlerts, value))
            {
                NotifyContextVisibility();
            }
        }
    }

    public bool IsShowingSettings =>
        !IsShowingAlerts && string.Equals(_selectedNav?.LabelKey, "settings", StringComparison.Ordinal);

    public bool IsShowingProducts =>
        !IsShowingAlerts && CurrentViewModel is ProductsViewModel
        && string.Equals(_selectedNav?.LabelKey, "products", StringComparison.Ordinal);

    public bool IsShowingPeopleHub =>
        !IsShowingAlerts && string.Equals(_selectedNav?.LabelKey, "partners", StringComparison.Ordinal);

    public bool HasSubNavigation => SubNavItems.Count > 0 && !IsShowingAlerts;

    public bool ShowSubNavigation => HasSubNavigation && !IsShowingPeopleHub;

    public bool HasContextNavigation => HasSubNavigation || IsShowingSettings;

    /// <summary>True while the small "me" menu (settings / sign out) is open.</summary>
    public bool UserMenuOpen
    {
        get => _userMenuOpen;
        set => SetProperty(ref _userMenuOpen, value);
    }

    public int UrgentCount { get; private set; }
    public int InformationCount { get; private set; }

    private BitmapImage? _userPhoto;

    public BitmapImage? UserPhoto
    {
        get => _userPhoto;
        private set
        {
            if (SetProperty(ref _userPhoto, value)) OnPropertyChanged(nameof(HasUserPhoto));
        }
    }

    public bool HasUserPhoto => UserPhoto is not null;

    private void RefreshUserPhoto()
    {
        var result = _services.Photos.OwnAvatar(_user);
        try
        {
            UserPhoto = result.Ok && result.Value is not null
                ? PhotoGalleryViewModel.Decode(result.Value, 96) : null;
        }
        catch (Exception exception)
        {
            _services.Log.Warn("The profile photo could not be shown: " + exception.Message);
            UserPhoto = null;
        }
    }

    public string UserName => _user.Name;

    /// <summary>The operator on this screen - the frame names them in black-box episodes.</summary>
    public User CurrentUser => _user;

    public string RoleText => _user.RoleLabel;

    public string Initials => string.IsNullOrWhiteSpace(_user.Name)
        ? "A"
        : _user.Name.Trim()[..1].ToUpperInvariant();

    /// <summary>
    /// True when this person may open Settings at all - the shop's page or the staff page. The two
    /// entries that lead there are disabled otherwise, so nobody is offered a click that does
    /// nothing.
    /// </summary>
    public bool CanOpenSettings =>
        _services.Permissions.Can(_user, Modules.Settings)
        || _services.Permissions.Can(_user, Modules.Staff);

    /// <summary>
    /// The header category choice. Collection refreshes set the backing field under a guard so WPF
    /// cannot accidentally clear a real filter while the dropdown is being rebuilt.
    /// </summary>
    public HeaderCategoryItem? SelectedProductCategory
    {
        get => _selectedProductCategory;
        set
        {
            if (!SetProperty(ref _selectedProductCategory, value)
                || _syncingProductCategory || value is null)
            {
                return;
            }

            if (CurrentViewModel is ProductsViewModel products)
            {
                products.ApplyFilter(categoryId: value.Id);
            }
        }
    }

    public NavItem? SelectedNav
    {
        get => _selectedNav;
        set
        {
            // A module heading is not a page: only a concrete page can become the selection.
            if (value is { IsHeader: true })
            {
                return;
            }

            if (!SetProperty(ref _selectedNav, value))
            {
                return;
            }

            IsShowingAlerts = false;
            UpdateHeaderNavigation();
            CurrentViewModel = value is null ? null : OpenPage(value);

            // Move around the app and the bell refreshes itself; no timer, no background thread.
            RefreshAlerts();
        }
    }

    public ObservableObject? CurrentViewModel
    {
        get => _currentViewModel;
        private set
        {
            var previous = _currentViewModel;

            if (!SetProperty(ref _currentViewModel, value))
            {
                return;
            }

            // The "why is this page empty?" card belongs to the page on the screen, so the frame
            // listens to that page and asks it again whenever it says something changed (D-89).
            // Unsubscribing the old page matters: a page that is gone must not keep this window
            // alive, and two pages must never both refresh the same card.
            if (previous is not null)
            {
                previous.PropertyChanged -= OnPageChanged;

                if (previous is PosViewModel oldCounter)
                {
                    oldCounter.OpenShiftRequested -= GoToShift;
                }

                if (previous is ProductsViewModel oldProducts)
                {
                    oldProducts.Categories.CollectionChanged -= OnProductCategoriesChanged;
                    oldProducts.PurchaseRequested -= OnProductPurchaseRequested;
                }
            }

            if (value is not null)
            {
                value.PropertyChanged += OnPageChanged;
            }

            if (value is ProductsViewModel products)
            {
                products.Categories.CollectionChanged += OnProductCategoriesChanged;
                products.PurchaseRequested += OnProductPurchaseRequested;
                RebuildProductCategories(products);
            }
            else
            {
                ClearProductCategories();
            }

            if (value is SettingsViewModel)
            {
                SyncSettingsTabSelection();
            }

            OnPropertyChanged(nameof(IsShowingProducts));
            OnPropertyChanged(nameof(EmptyHint));
        }
    }

    /// <summary>
    /// Why the page on the screen has nothing on it, or **null** when it has rows (v0.33.0, D-89).
    ///
    /// The question is asked of the page itself, not kept here: a page knows what fills it, and a
    /// copy of that answer in the frame is a second truth that drifts the first time a page is
    /// changed. A page that does not implement <see cref="IEmptyPage"/> simply has no card.
    /// </summary>
    public EmptyHint? EmptyHint => (CurrentViewModel as IEmptyPage)?.EmptyHint;

    /// <summary>Walks to the Shift (galla) page - the one place a drawer may be opened (D-92).</summary>
    private void GoToShift()
    {
        var shift = NavItems.FirstOrDefault(item => item.IsPage && item.LabelKey == "shift");

        if (shift is not null)
        {
            SelectedNav = shift;
        }
    }

    /// <summary>Carry a saved product into the existing PINV page without asking staff to search for it.</summary>
    private void OnProductPurchaseRequested(int productId)
    {
        var purchase = NavItems.FirstOrDefault(item => item.IsPage && item.LabelKey == "purchases");
        if (purchase is null)
        {
            throw new InvalidOperationException("The Stock-in (PINV) page is not available with the current permissions.");
        }

        SelectedNav = purchase;
        if (CurrentViewModel is PurchasesViewModel purchases)
        {
            purchases.SelectProductForPurchase(productId);
        }
    }

    /// <summary>A page changed something - a search, a save, a list reloaded - so ask it again.</summary>
    private void OnPageChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (sender is SettingsViewModel && e.PropertyName == nameof(SettingsViewModel.SelectedTabIndex))
        {
            SyncSettingsTabSelection();
        }

        if (sender is ProductsViewModel
            && (e.PropertyName == nameof(ProductsViewModel.FilterText)
                || e.PropertyName == nameof(ProductsViewModel.CategoryFilterId)))
        {
            SyncSelectedProductCategory();
        }

        OnPropertyChanged(nameof(EmptyHint));
    }

    /// <summary>
    /// The menu, short and grouped. Only the owner sees the owner's pages, and a heading is drawn
    /// only when at least one page follows it - a cashier must never read "MONEY" over nothing.
    ///
    /// The permissions are read once, at the top, because the same answer decides both the heading
    /// and the rows under it. Reading them twice is how a menu grows a heading with no pages.
    /// </summary>
    private void BuildNavigation()
    {
        var permissions = _services.Permissions;

        var canSell = permissions.Can(_user, Modules.Pos);
        var canBills = permissions.Can(_user, Modules.Sales);
        var canReturn = permissions.Can(_user, Modules.Returns);
        var canProducts = permissions.Can(_user, Modules.Products);
        var canPurchase = permissions.Can(_user, Modules.Purchases);
        var canWriteOff = permissions.Can(_user, Modules.Stock);
        var canCount = permissions.Can(_user, Modules.StockTake);
        var canReorder = permissions.Can(_user, Modules.Reorder);
        var canCustomers = permissions.Can(_user, Modules.Customers);
        var canSuppliers = permissions.Can(_user, Modules.Suppliers);
        var canCash = permissions.Can(_user, Modules.Cash);
        // Safe counts are explicitly available to Cashier/Supervisor roles; moving drawer cash still
        // requires the separate Cash permission inside SafeCashService.
        var canSafeCount = _user.Kind is UserRole.Owner or UserRole.Manager or UserRole.Cashier;
        var canReports = permissions.Can(_user, Modules.Reports);
        // D-115: show Black box only with current Audit + Cost + Profit + main ON.
        var canAudit = _services.AuditHistory.CheckAccess(_user) is { Ok: true, Value: true };
        var canBackup = permissions.Can(_user, Modules.Backup);
        var canImport = permissions.Can(_user, Modules.Import);
        var canSettings = CanOpenSettings;

        // The books check reads the whole shop's arithmetic: the same permission as its page (F-54).
        var canBooks = _services.Books.CanRun(_user);

        // Moving the shop's database changes every counter at once, so only the owner sees it (F-45).
        var canLan = _user.IsOwner;

        // Cloud sync copies the whole shop out of the building: it follows the Sync permission, which
        // the owner grants one person at a time (F-48, D-66).
        var canSync = _services.Cloud.CanSync(_user);

        var dashboard = new NavItem(_services.AppLabels.Get("dashboard"), "Today at a glance",
            () => new DashboardViewModel(_services, _user, NavigateDashboard))
        {
            LabelKey = "dashboard"
        };
        // Keep the route for the Area11 wordmark without offering a separate Dashboard tab.
        NavItems.Add(dashboard);

        // ---- SELL: the counter and what comes back from it ----
        if (canSell || canReturn || canBills)
        {
            AddGroup("sell");

            if (canSell)
            {
                AddPage("sell", "counter", "Make a bill", () => new PosViewModel(_services, _user));
            }

            if (canBills)
            {
                // Beside the counter: the same bills, seen after the customer has gone home - and the
                // only place a copy can be printed (F-52).
                AddPage("sell", "bills", "Find one, print it again", () => new SaleHistoryViewModel(_services, _user));
            }

            if (canReturn)
            {
                AddPage("sell", "returns", "Money back, quarantine", () => new ReturnsViewModel(_services, _user));
                AddPage("sell", "provisional", "Rush return, bill later", () => new ProvisionalViewModel(_services, _user));
            }
        }

        // ---- STOCK: what is on the shelf and how it got there ----
        if (canProducts || canPurchase || canWriteOff || canCount || canReorder)
        {
            AddGroup("stock");

            if (canProducts)
            {
                AddPage("stock", "products", "Medicines and items", () => new ProductsViewModel(_services, _user));
            }

            if (canReorder)
            {
                // Right under Products: the owner opens this page when he notices a shelf is thin,
                // and the answer he wants is the message to the supplier.
                AddPage("stock", "reorder", "What is running out, WhatsApp text",
                    () => new ReorderViewModel(_services, _user));
            }

            if (canPurchase)
            {
                AddPage("stock", "purchases", "Stock-in (PINV)", () => new PurchasesViewModel(_services, _user));
                AddPage("stock", "purchaseBills", "Saved purchase bills, newest first",
                    () => new PurchaseHistoryViewModel(_services, _user));
            }

            if (canWriteOff)
            {
                AddPage("stock", "writeOff", "Expired, broken, lost", () => new WriteOffViewModel(_services, _user));

                // The other side of the same coin: the shelves that are below zero and the owner's
                // monthly look at them (F-39).
                AddPage("stock", "stockMinus", "Below zero, monthly review",
                    () => new StockMinusViewModel(_services, _user));
            }

            if (canCount)
            {
                AddPage("stock", "stockTake", "Count the shelves", () => new StockTakeViewModel(_services, _user));
                AddPage("stock", "physicalAudit", "Visual cabinets, audit history and reports",
                    () => new PhysicalAuditViewModel(_services, _user));
            }
        }

        // ---- PEOPLE: one page, five permission-filtered sections (D-50, expanded v0.175.2) ----
        if (canCustomers || canSuppliers || canProducts)
        {
            AddGroup("people");

            if (canCustomers || canSuppliers)
            {
                // Customers, recovery, suppliers, doctors/prescriptions and lifetime profit share
                // one destination. Each child view still checks its own live permission in Core.
                AddPage("people", "partners", "Customers, recovery, suppliers, doctors and lifetime profit",
                    () => new PartnersViewModel(_services, _user, RefreshAlerts));
            }
            else if (canProducts)
            {
                // A products-only login still needs the existing medical-rep page; it has no
                // Customers/Suppliers tabs to combine, so keep its standalone route.
                AddPage("people", "doctors", "Medical reps",
                    () => new DoctorsViewModel(_services, _user));
            }
        }

        // ---- MONEY: the drawer and what it must explain ----
        if (canCash || canReports || canSafeCount)
        {
            AddGroup("money");

            if (canCash)
            {
                AddPage("money", "shift", "Open and close the drawer", () => new ShiftViewModel(_services, _user));
                AddPage("money", "expenses", "Money out, owner drawings", () => new ExpensesViewModel(_services, _user));
            }

            if (canSafeCount)
            {
                AddPage("money", "safeCash", "Verified Safe opening, cash movements and variance counts",
                    () => new SafeCashViewModel(_services, _user, () => OpenNavPage("shift")));
            }

            if (canReports)
            {
                AddPage("money", "moneyFlow", "Confirmed cash and wallet movements",
                    () => new MoneyFlowViewModel(_services, _user));
                AddPage("money", "reports", "Day, week, dead stock", () => new ReportsViewModel(_services, _user));
                AddPage("money", "tax", "The month for the accountant", () => new TaxViewModel(_services, _user));
            }
        }

        // ---- SYSTEM: the shop's own settings, its memory and its safety net ----
        if (canAudit || canBackup || canImport || canSettings || canLan || canSync || canBooks)
        {
            AddGroup("system");

            if (canAudit)
            {
                AddPage("system", "audit", "Every change, who made it", () => new AuditViewModel(_services, _user));
            }

            if (canImport)
            {
                // Import sits above backup: a new shop needs it on day one, before it needs a copy.
                AddPage("system", "importExport", "Import, export, prices",
                    () => new ImportExportViewModel(_services, _user));
            }

            if (canBackup)
            {
                // The one page that can bring a dead shop back. It sits above Settings on purpose:
                // it is the first thing to open after an update and the first thing to open after
                // a bad day, and both happen more often than a change of printer paper.
                AddPage("system", "backup", "ZIP of database + photos", CreateBackupPage);
            }

            if (canLan)
            {
                AddPage("system", "lan", "Two PCs, one database",
                    () => new LanViewModel(_services, _user));
            }

            if (canSync)
            {
                // Beside the second counter: both are about the shop's data leaving this PC, and both
                // are the owner's decision alone (F-48).
                AddPage("system", "cloud", "A copy at home", () => new CloudSyncViewModel(_services, _user));
            }

            if (canSettings)
            {
                // The owner's own questions sit beside Settings: both are his, both are about how the
                // shop's forms look, and neither is a day-to-day page (F-42).
                AddPage("system", "customFields", "Your own questions", () => new CustomFieldsViewModel(_services, _user));

                // The printer and the scanner are tested on the shop's own paper, once, by the owner
                // (F-46) - so the page that proves it sits next to the page that configures it.
                AddPage("system", "hardware", "Test it on this PC",
                    () => new HardwareViewModel(_services, _user));
            }

            if (canBooks)
            {
                // Read-only, so it sits beside the black box: both answer "is the shop's record
                // itself sound?" rather than "what shall we do next?" (F-54).
                AddPage("system", "books", "Do the totals add up?", CreateBookCheckPage);
            }
        }

        // Settings is a top-level destination immediately after System, not a System child. Keep
        // the same permission gate, cached page and eight section indices; only its navigation
        // placement changes.
        if (canSettings)
        {
            AddPage("settings", "settings", "Shop, printing, staff", CreateSettingsPage, topLevel: true);
        }

        RefreshLabels();
    }

    /// <summary>Applies the saved words without rebuilding pages, selections or open windows.</summary>
    private void RefreshLabels()
    {
        foreach (var item in NavItems.Where(item => item.LabelKey.Length > 0))
        {
            item.SetTitle(_services.AppLabels.Get(item.LabelKey));
        }

        foreach (var tab in SettingsTabItems.Where(item => item.LabelKey.Length > 0))
        {
            tab.SetTitle(_services.AppLabels.Get(tab.LabelKey));
        }

        // Fault cards and the run trail must follow the same visible page without using that text
        // as its identity. The selected NavItem/alert flag remains the stable source of truth.
        if (IsShowingAlerts)
        {
            _currentPageTitle = _services.AppLabels.Get("alerts");
        }
        else if (_selectedNav is { IsPage: true } selected)
        {
            _currentPageTitle = selected.Title;
        }
    }

    /// <summary>
    /// Repair (owner's word, Nov 2026): every section opened its NEIGHBOUR's tab - the numbers
    /// below are true SettingsView tab indices. Include identity at 0: the headerless view
    /// has no other clickable tab strip. Shop stays 1 through Fields at 7.
    /// </summary>
    private void BuildSettingsTabs()
    {
        SettingsTabItems.Add(new SettingsTabItem(0, "App name & icon"));
        SettingsTabItems.Add(new SettingsTabItem(1, "Shop"));
        SettingsTabItems.Add(new SettingsTabItem(2, "Printing"));
        SettingsTabItems.Add(new SettingsTabItem(3, "Sales rules"));
        SettingsTabItems.Add(new SettingsTabItem(4, _services.AppLabels.Get("cloud"), "cloud"));
        SettingsTabItems.Add(new SettingsTabItem(5, "Staff & permissions"));
        SettingsTabItems.Add(new SettingsTabItem(6, "App words"));
        SettingsTabItems.Add(new SettingsTabItem(7, "Fields"));
    }

    /// <summary>Adds a top-row module heading only when at least one permitted page follows it.</summary>
    private void AddGroup(string key)
    {
        var header = NavItem.Header(_services.AppLabels.Get(key));
        header.GroupKey = key;
        header.LabelKey = key;

        _groups.Add(new NavGroup(key));
        NavItems.Add(header);
        ModuleItems.Add(header);
    }

    /// <summary>
    /// Adds one page under an existing heading, or as a top-level destination when requested.
    /// Display text never identifies the page; stable keys remain unchanged.
    /// </summary>
    private void AddPage(string key, string labelKey, string subtitle, Func<ObservableObject> resolve,
        bool topLevel = false)
    {
        var page = new NavItem(_services.AppLabels.Get(labelKey), subtitle, resolve)
        {
            // A top-level page owns its stable group key but has no NavGroup, so it opens itself
            // and does not add an ordinary module page row beneath itself.
            GroupKey = topLevel ? labelKey : key,
            LabelKey = labelKey
        };

        if (topLevel)
        {
            NavItems.Add(page);
            ModuleItems.Add(page);
            return;
        }

        var group = _groups.First(item => item.Key == key);
        group.Pages.Add(page);
        NavItems.Add(page);
    }

    /// <summary>
    /// Builds the page for a menu row, and **never lets its failure reach the dispatcher** (D-88).
    ///
    /// Why: every page's constructor reads the shop's database. One failed read used to throw out
    /// of `Resolve()` - inside a property setter, on the UI thread - and on 22 Oct 2026 that is how
    /// the window died. A page is not the program: if it cannot be built, the operator gets a card
    /// that names it, and the counter stays one click away.
    /// </summary>
    private ObservableObject OpenPage(NavItem page)
    {
        // Its name, so a fault raised later - while WPF is drawing this page - can still say which
        // page it was (v0.33.0, D-89). The window frame is the only place that knows.
        // The banner belongs to the page it was raised on (v0.34.0, D-90): once another page is on
        // the screen, its button is no longer the one the operator is looking at.
        DismissFault();
        _currentPageTitle = page.Title;
        RunTrail.Step("page: " + page.Title);

        var opened = PageGuard.Open<ObservableObject>(
            page.Title, () => page.Resolve(), _services.Log, RecordPageFault);

        if (opened.Ok && opened.Page is PosViewModel counter)
        {
            // The counter cannot open a drawer itself (it is a page, and opening a drawer is a money
            // action with a counted float), so its card asks the frame to walk to the shift page
            // (v0.35.0, D-92). Detached in CurrentViewModel when another page arrives.
            counter.OpenShiftRequested += GoToShift;
        }

        return opened.Ok ? opened.Page! : new PageFaultViewModel(opened.Fault!);
    }

    /// <summary>
    /// A fault that arrived **after** the page was built - WPF fell over while drawing it, and the
    /// exception reached the dispatcher (v0.33.0, D-89).
    ///
    /// Why the frame takes it: the dispatcher's handler in `App` already writes the crash file, but
    /// writing a file is not an explanation. Without this the operator is left looking at a
    /// half-drawn page with no words on it, and the honest-looking thing to do is to close the
    /// program. The page is replaced by the same card a construction fault gets, saying that the
    /// screen stopped being drawn - which is a different sentence from "could not be opened",
    /// because the data was read and the drawing is what failed.
    ///
    /// It never throws and it cannot loop: a fault raised while showing the card is ignored here.
    /// </summary>
    public void ShowDrawingFault(Exception? exception)
    {
        if (_showingDrawingFault)
        {
            return;
        }

        _showingDrawingFault = true;

        try
        {
            var title = string.IsNullOrWhiteSpace(_currentPageTitle) ? "page" : _currentPageTitle;
            var fault = PageGuard.Drawing(title, exception, _services.Log, RecordPageFault);

            CurrentViewModel = new PageFaultViewModel(fault);
        }
        catch (Exception)
        {
            // The crash file is already written by the caller; a card that fails must not become a
            // second fault on the dispatcher.
        }
        finally
        {
            _showingDrawingFault = false;
        }
    }

    /// <summary>
    /// Writes the page's fault where the owner can send it from: the crash report (which the batch
    /// files already know how to print and collect). Silently does nothing if it cannot be written -
    /// the card on the screen is the message that matters.
    /// </summary>
    private static string RecordPageFault(string pageTitle, Exception exception) =>
        CrashLog.Write("opening the " + pageTitle + " page", exception,
            "The page could not be opened. The rest of the program kept working.");

    /// <summary>Opens a top-row module without discarding the page already open inside it.</summary>
    private void OpenModule(NavItem? module)
    {
        if (module is null)
        {
            return;
        }

        if (module.IsPage)
        {
            SelectedNav = module;
            return;
        }

        var group = _groups.FirstOrDefault(item => item.Key == module.GroupKey);
        if (group is null || group.Pages.Count == 0)
        {
            return;
        }

        var current = _selectedNav is { IsPage: true } page
                      && string.Equals(page.GroupKey, module.GroupKey, StringComparison.Ordinal)
            ? _selectedNav
            : null;

        SelectedNav = current ?? group.Pages[0];
    }

    private void OpenContextPage(NavItem? page)
    {
        if (page is { IsPage: true })
        {
            SelectedNav = page;
        }
    }

    private void OpenSettingsTab(SettingsTabItem? tab)
    {
        if (tab is not null)
        {
            ShowSettings(tab.Index);
        }
    }

    /// <summary>
    /// Keeps the two header rows on the same stable navigation state. Collection changes never open
    /// a page; only an explicit button/command or an existing drill-down can do that.
    /// </summary>
    private void UpdateHeaderNavigation()
    {
        var selected = _selectedNav;

        foreach (var module in ModuleItems)
        {
            module.IsCurrentModule = selected is not null
                                     && (module.IsPage
                                         ? ReferenceEquals(module, selected)
                                         : selected.IsPage && string.Equals(
                                             selected.GroupKey, module.GroupKey, StringComparison.Ordinal));
        }

        foreach (var page in NavItems.Where(item => item.IsPage))
        {
            page.IsCurrentPage = ReferenceEquals(page, selected);
        }

        var group = selected is { IsPage: true }
            ? _groups.FirstOrDefault(item => item.Key == selected.GroupKey)
            : null;

        SubNavItems.Clear();
        if (group is not null)
        {
            // A grouped module keeps its ordinary pages available while its own page is open.
            // Settings is top-level and has no NavGroup, so its existing section row is the only
            // contextual row shown for it.
            foreach (var page in group.Pages)
            {
                SubNavItems.Add(page);
            }
        }

        SyncSettingsTabSelection();
        NotifyContextVisibility();
    }

    private void NotifyContextVisibility()
    {
        OnPropertyChanged(nameof(IsShowingSettings));
        OnPropertyChanged(nameof(IsShowingProducts));
        OnPropertyChanged(nameof(IsShowingPeopleHub));
        OnPropertyChanged(nameof(HasSubNavigation));
        OnPropertyChanged(nameof(ShowSubNavigation));
        OnPropertyChanged(nameof(HasContextNavigation));
    }

    private void SyncSettingsTabSelection()
    {
        var selectedIndex = _settingsPage?.SelectedTabIndex ?? 0;
        foreach (var tab in SettingsTabItems)
        {
            tab.IsCurrent = IsShowingSettings && tab.Index == selectedIndex;
        }
    }

    private void OnProductCategoriesChanged(
        object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        if (CurrentViewModel is ProductsViewModel products)
        {
            RebuildProductCategories(products);
        }
    }

    /// <summary>Rebuilds only the header choices; it never reloads products or changes their filter.</summary>
    private void RebuildProductCategories(ProductsViewModel products)
    {
        _syncingProductCategory = true;
        try
        {
            ProductCategories.Clear();
            ProductCategories.Add(new HeaderCategoryItem(null, "All categories"));

            foreach (var category in products.Categories)
            {
                var displayName = string.IsNullOrWhiteSpace(category.ParentName)
                    ? category.Name
                    : category.ParentName + "  ›  " + category.Name;
                ProductCategories.Add(new HeaderCategoryItem(category.Id, displayName));
            }

            var selected = ProductCategories.FirstOrDefault(item => item.Id == products.CategoryFilterId)
                           ?? ProductCategories.First();
            SetProperty(ref _selectedProductCategory, selected, nameof(SelectedProductCategory));
        }
        finally
        {
            _syncingProductCategory = false;
        }
    }

    private void ClearProductCategories()
    {
        _syncingProductCategory = true;
        try
        {
            ProductCategories.Clear();
            SetProperty<HeaderCategoryItem?>(ref _selectedProductCategory, null, nameof(SelectedProductCategory));
        }
        finally
        {
            _syncingProductCategory = false;
        }
    }

    /// <summary>Reflects dashboard/row drill-downs in the header without applying the filter twice.</summary>
    private void SyncSelectedProductCategory()
    {
        if (CurrentViewModel is not ProductsViewModel products || ProductCategories.Count == 0)
        {
            return;
        }

        _syncingProductCategory = true;
        try
        {
            var selected = ProductCategories.FirstOrDefault(item => item.Id == products.CategoryFilterId)
                           ?? ProductCategories.First();
            SetProperty(ref _selectedProductCategory, selected, nameof(SelectedProductCategory));
        }
        finally
        {
            _syncingProductCategory = false;
        }
    }

    private void OpenNavPage(string labelKey)
    {
        var page = NavItems.FirstOrDefault(item => item.IsPage && item.LabelKey == labelKey);
        if (page is null)
        {
            return;
        }
        SelectedNav = page;
    }

    private void ShowProducts(
        int? categoryId = null,
        int? companyId = null,
        bool lowStockOnly = false,
        string? strength = null)
    {
        OpenNavPage("products");
        if (CurrentViewModel is ProductsViewModel products)
        {
            products.ApplyFilter(categoryId, companyId, lowStockOnly, strength);
        }
    }

    private void NavigateDashboard(DashboardLink link)
    {
        switch (link)
        {
            case DashboardLink.LayoutSettings:
                ShowSettings(0);
                break;
            case DashboardLink.Audit:
                OpenNavPage("audit");
                break;
            case DashboardLink.Counter:
                OpenNavPage("counter");
                break;
            case DashboardLink.Bills:
                OpenNavPage("bills");
                if (CurrentViewModel is SaleHistoryViewModel bills)
                {
                    bills.ShowToday();
                }
                break;
            case DashboardLink.OpenDisputes:
                OpenNavPage("bills");
                if (CurrentViewModel is SaleHistoryViewModel disputes)
                {
                    disputes.ShowOpenDisputes();
                }
                break;
            case DashboardLink.Sales:
            case DashboardLink.Profit:
                OpenNavPage("reports");
                if (CurrentViewModel is ReportsViewModel reports)
                {
                    reports.ShowToday();
                }
                break;
            case DashboardLink.Credit:
                OpenNavPage("partners");
                if (CurrentViewModel is PartnersViewModel customers)
                {
                    customers.SelectedTab = 0;
                    if (customers.Customers is not null)
                    {
                        customers.Customers.OnlyCredit = true;
                    }
                }
                break;
            case DashboardLink.Shift:
                // The "Cash drawer" button opens the drawer page itself - one click from the home
                // screen to the count, which is what the owner asked for on 2026-11-30.
                OpenNavPage("shift");
                break;
            case DashboardLink.Payable:
                OpenNavPage("partners");
                if (CurrentViewModel is PartnersViewModel suppliers)
                {
                    suppliers.SelectedTab = 2;
                    if (suppliers.Suppliers is not null)
                    {
                        suppliers.Suppliers.OnlyOwing = true;
                    }
                }
                break;
            case DashboardLink.Products:
                ShowProducts();
                break;
            case DashboardLink.LowStock:
                ShowProducts(lowStockOnly: true);
                break;
            case DashboardLink.StockMinus:
                OpenNavPage("stockMinus");
                break;
            case DashboardLink.Expiry:
                OpenAlertBoard(0, true);
                break;
        }
    }

    private void GoHome()
    {
        SelectedNav = NavItems.FirstOrDefault(item => item.IsPage && item.GroupKey.Length == 0);
    }

    /// <summary>
    /// One Settings page for the whole session: it keeps the staff selection and raises Saved, so a
    /// new shop name appears in the menu the moment the owner presses Save.
    /// </summary>
    private ObservableObject CreateSettingsPage()
    {
        // Settings reads the whole settings table twice (once to build the page, once to refresh
        // it), so it is the page most able to fail on a half-written file. It is opened by the
        // shell's Settings destination or the signed-in person's own settings shortcut (D-88).
        DismissFault();
        _currentPageTitle = _services.AppLabels.Get("settings");
        RunTrail.Step("page: " + _currentPageTitle);

        var opened = PageGuard.Open<SettingsViewModel>(_currentPageTitle, () =>
        {
            // Written out rather than `??=` inside a lambda: the compiler's own type of `??=` on a
            // nullable field is `SettingsViewModel?`, and a nullable type argument does not satisfy
            // this method's `where T : class`. The explicit T removes the guess entirely.
            if (_settingsPage is null)
            {
                _settingsPage = new SettingsViewModel(_services, _user, RefreshHeader);
                _settingsPage.LockdownChromeChanged += ForwardChromeChanged;
            }

            var page = _settingsPage;
            page.Refresh();
            return page;
        }, _services.Log, RecordPageFault);

        return opened.Ok ? opened.Page! : new PageFaultViewModel(opened.Fault!);
    }

    /// <summary>The read-only check of the shop's own arithmetic (F-54).</summary>
    private ObservableObject CreateBookCheckPage() => new BookCheckViewModel(_services, _user);

    /// <summary>
    /// The backup page. A restore replaces the database file, so the whole program is started again
    /// afterwards - one of these pages would otherwise keep showing numbers from a file that is gone.
    /// </summary>
    private ObservableObject CreateBackupPage() =>
        new BackupViewModel(_services, _user, AppRestart.Restart);

    /// <summary>
    /// Opens Settings on a section: 0 = App name &amp; icon, 5 = Staff &amp; permissions (the person's shortcut).
    /// The page is created on the way, because the Settings destination may not have been opened yet
    /// in this session.
    /// </summary>
    private void ShowSettings(int tab)
    {
        UserMenuOpen = false;

        if (!CanOpenSettings)
        {
            return;
        }

        var page = NavItems.FirstOrDefault(item => item.IsPage && item.LabelKey == "settings");

        if (page is null)
        {
            return;
        }

        SelectedNav = page;
        _settingsPage?.ShowTab(tab);
        SyncSettingsTabSelection();
    }

    /// <summary>
    /// The bell. Alerts are an ordinary page now (D-51): nothing slides in over the work, and the
    /// owner can read the reason, the history and the two kinds side by side.
    /// </summary>
    private void ShowAlerts() => OpenAlertBoard(0, false);

    private void OpenAlertBoard(int filter, bool expiryDiary)
    {
        UserMenuOpen = false;
        RefreshAlerts();

        DismissFault();
        _currentPageTitle = _services.AppLabels.Get("alerts");
        RunTrail.Step("page: " + _currentPageTitle);

        var opened = PageGuard.Open<AlertsViewModel>(_currentPageTitle, () =>
        {
            if (_alertsPage is null)
            {
                _alertsPage = new AlertsViewModel(
                    _services, _user, RefreshAlerts,
                    row => GoToShift(),
                    row => GoToAudit(row),
                    row => GoToAlertedProduct(row),
                    row => GoToAlertedStockTake(row));
            }

            var page = _alertsPage;
            page.SelectedTab = 0;
            page.SelectedFilterIndex = filter;
            page.Load();
            if (expiryDiary) page.SelectedTab = 1;
            return page;
        }, _services.Log, RecordPageFault);

        // No module owns Alerts: the two navigation rows clear while the large bell stays lit.
        SetProperty(ref _selectedNav, null, nameof(SelectedNav));
        UpdateHeaderNavigation();
        CurrentViewModel = opened.Ok ? opened.Page! : new PageFaultViewModel(opened.Fault!);
        IsShowingAlerts = true;
    }

    /// <summary>
    /// Point 2: a cash/shift alert opens the black box, already narrowed to the cash module. The
    /// page's own service reads the permission again, so a hidden menu is never the security.
    /// </summary>
    private void GoToAudit(AlertRow row)
    {
        var target = ShiftAuditTarget.FromAlert(row.Type, row.EntityId);
        if (target is null) return;
        OpenNavPage("audit");

        if (CurrentViewModel is AuditViewModel audit)
        {
            audit.ShowCashShiftEvent(target);
        }
    }

    /// <summary>
    /// A product-based Stock/expiry item opens the Products page on its one identified medicine and
    /// hangs a "Back to alert" button at the top only while that page was reached this way. A cash
    /// line carries no medicine and never comes here.
    /// </summary>
    private void GoToAlertedProduct(AlertRow row)
    {
        OpenNavPage("products");

        if (CurrentViewModel is ProductsViewModel products)
        {
            products.FocusProductGroup(row.ProductIds, ShowAlerts);
        }
    }

    /// <summary>
    /// A mismatch is evidence in a particular open Stock Take, not a general Products problem. The
    /// alert carries the newest open session and exact counted line for this product; the page verifies
    /// that session, line ID, product and threshold without substituting another line or session.
    /// </summary>
    private void GoToAlertedStockTake(AlertRow row)
    {
        OpenNavPage("stockTake");

        if (CurrentViewModel is StockTakeViewModel stockTake)
        {
            stockTake.OpenAlertedMismatch(row.StockTakeSessionId, row.StockTakeLineId, row.ProductId);
        }
    }

    /// <summary>
    /// Reads the alert board for the bell. Called when the page changes, when the bell opens and
    /// after anything that could change a number, so the badge never shows a problem that was just
    /// dealt with.
    /// </summary>
    private string? _nextSnoozeUntil;

    private void RefreshAlerts()
    {
        var report = _services.Alert.Report(_user);

        _nextSnoozeUntil = report.NextSnoozeUntil;
        UrgentCount = report.UrgentCount;
        InformationCount = report.InformationCount;
        OnPropertyChanged(nameof(UrgentCount));
        OnPropertyChanged(nameof(InformationCount));
    }

    /// <summary>Owner's word (Nov 2026, reverses D-77): the window title carries his app name.</summary>
    public string AppDisplayName
    {
        get
        {
            return BuildInfo.ResolveAppDisplayName(_services.Settings.GetString("brand.appName"));
        }
    }

    public string WindowTitle => AppDisplayName + " — " + BuildInfo.Label;

    private void ApplyProductPhotoSize()
    {
        if (Application.Current is { } app)
        {
            app.Resources["ProductThumbnailSize"] =
                _services.Settings.GetString("appearance.productPhotoSize") == "large" ? 72d : 54d;
        }
    }

    private void RefreshHeader()
    {
        OnPropertyChanged(nameof(AppDisplayName));
        OnPropertyChanged(nameof(WindowTitle));
        ApplyProductPhotoSize();
        RefreshUserPhoto();
        LabelResources.Apply(_services.AppLabels);
        RefreshLabels();
        UpdateHeaderNavigation();
    }

    private void Logout()
    {
        // Roman point 1, second half (answers 1A/2A/3A/7A): signing out with your own drawer open is
        // the first door, and it asks before anything is stopped. The box counts and closes the
        // drawer, or writes the leave down; a failed write keeps the person signed in (answer 7A),
        // so it runs BEFORE the timer stops and before the menu closes - nothing may have happened
        // yet if he is told to stay.
        if (!WarnAboutOpenDrawer())
        {
            return;
        }

        UserMenuOpen = false;
        _sessionTimer.Stop();
        SessionWatch.Stop();
        SessionNotice = string.Empty;
        _services.Auth.Logout(_user);
        _services.SignOut();
        LoggedOut?.Invoke();
    }

    /// <summary>
    /// The leave box for this person's own drawer. Returns true when the sign-out may continue -
    /// including when there was nothing to warn about.
    ///
    /// The window is the shell's own, so the box centres on the thing the person is looking at. A
    /// drawer that cannot be read never traps anybody here (answer 1A: the shop never stops).
    /// </summary>
    private bool WarnAboutOpenDrawer()
    {
        var pending = _services.Shifts.PendingLeave(_user);

        if (!pending.Ok || pending.Value is not { HasWarning: true } view)
        {
            return true;
        }

        var dialog = new Area11.Desktop.Views.DrawerLeaveWindow(_services, _user, view,
            Area11.Core.Models.ShiftLeaveRecord.DoorLogout)
        {
            Owner = System.Windows.Application.Current?.MainWindow,
            WindowStartupLocation = System.Windows.WindowStartupLocation.CenterOwner
        };

        return dialog.ShowDialog() == true;
    }

    /// <summary>One module's stable key and its permitted lazy page destinations.</summary>
    private sealed class NavGroup
    {
        public NavGroup(string key)
        {
            Key = key;
        }

        public string Key { get; }

        public List<NavItem> Pages { get; } = new();
    }
}
