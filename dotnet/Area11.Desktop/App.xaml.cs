using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Area11.Desktop.ViewModels;
using Area11.Desktop.Views;

namespace Area11.Desktop;

public partial class App : Application
{
    private AppServices? _services;
    private LoginWindow? _loginWindow;
    private bool _loggingOut;
    private SingleInstanceGuard? _instance;

    /// <summary>
    /// Portion 16: true once Windows announced it is going down. The protected-close prompt must
    /// never block an OS shutdown - the honest limit is that it cannot, so it does not try.
    /// </summary>
    internal static bool IsSystemShutdown { get; private set; }

    /// <summary>
    /// The shop's app name for the boxes (v0.69.0): read once the services exist, the product name
    /// before that or when the settings cannot be read. A box caption is never worth an exception.
    /// </summary>
    private string ShopAppName()
    {
        try
        {
            var name = _services?.Settings.GetString("brand.appName")?.Trim() ?? string.Empty;
            return name.Length == 0 ? "Area11" : name;
        }
        catch (Exception)
        {
            return "Area11";
        }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // One shop, one copy (owner's word, Nov 2026): asked FIRST, before the database or any
        // window exists, so the refused copy leaves nothing behind - no window, no log line it
        // would have to explain, and no second writer on the shop's file.
        _instance = SingleInstanceGuard.TryAcquire(SingleInstanceGuard.CurrentApplicationName);

        if (!_instance.IsFirst)
        {
            _instance.Dispose();
            _instance = null;

            // De-workshop note (v0.69.0): this box keeps the product name on purpose - it is shown
            // BEFORE the database exists, and opening the shop's file from a refused copy just to
            // read its app name would risk a lock on the copy that is already selling.
            MessageBox.Show(
                BuildInfo.WindowTitle + " is already running on this Windows account. Use the open window - " +
                "a second copy is not allowed, because two copies would sell from the same shelf.",
                BuildInfo.WindowTitle, MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        // Kiosk login (owner's word, Nov 2026): only the first copy touches the taskbar. A Task
        // Manager kill during a previous kiosk login can orphan it hidden - this heals that on the
        // next start. A refused second copy must NOT run this: it would unhide the taskbar under
        // the first copy's fullscreen login. TEST DATA never changes the Windows taskbar.
        if (!TestDataRuntime.IsActive) TaskbarHider.EnsureVisible();

        // A WinExe has no console, so an exception that escapes would vanish. Both hooks write a
        // crash file and print the same text on the console the batch file is watching.
        DispatcherUnhandledException += OnDispatcherException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainException;
        SessionEnding += (_, _) => IsSystemShutdown = true;

        try
        {
            _services = AppServices.Create();
            CrashReporter.AppName = ShopAppName();
            LabelResources.Apply(_services.AppLabels);
            IconAssets.Apply(_services);
            // D-126 / حصہ ۶: the owner's saved appearance re-tints the shared brushes before the
            // first window exists, so nobody sees fallback colours before the saved Chai Naan palette.
            AppThemePainter.ApplySaved(_services.Settings, _services.Log);

            // The Shift-at-startup recovery (Portion 16, owner's word): protection off, back to
            // manual. Said out loud in a box, because a silent reset would read as a bug the next
            // time × closes without asking.
            var startupStatus = _services.Startup.ReadStatus();
            if (!TestDataRuntime.IsActive && (Keyboard.IsKeyDown(Key.LeftShift) || Keyboard.IsKeyDown(Key.RightShift))
                && startupStatus.Verified && startupStatus.IsProtected)
            {
                var recovery = _services.Startup.ResetToManual();
                var recoveryNote = recovery.Ok
                    ? "SAVED. Manual startup and its audit were stored. " + string.Join(" ", recovery.Warnings)
                    : recovery.Error ?? "Startup recovery is unconfirmed. Verify before retrying.";
                RunTrail.Step(recovery.Ok ? "startup recovery SAVED; review Windows cleanup warnings"
                    : "startup recovery did not finish; review the saved or unknown outcome before retrying");
                MessageBox.Show(
                    "A reset to manual startup was requested for " + ShopAppName() + ". " + recoveryNote + " " +
                    "Screen lock, if enabled, is unchanged. Verify the startup mode and Windows entries in Settings; " +
                    "a failed reset must not be treated as completed.",
                    ShopAppName(), MessageBoxButton.OK,
                    recovery.Ok && recovery.Warnings.Count == 0 ? MessageBoxImage.Information : MessageBoxImage.Warning);
            }

            // Every button that fails writes one line to the same log the rest of the program uses
            // (v0.34.0, D-90). Set once, here, because this is the first moment the log exists.
            CommandGuard.Sink = (message, exception) => _services!.Log.Error(message, exception);
            RunTrail.Step("database ready");

            // Portion 3: every write attempt that never reached a verified outcome (crash, killed
            // app, lost power) is recognized here, before anyone signs in. Pending rows are marked
            // unknown and never retried on their own; the owner or manager verifies them at the
            // shell door. Nothing is deleted.
            var interrupted = _services.OperationIdentity.MarkInterrupted();
            if (interrupted > 0) RunTrail.Step("operation identity: " + interrupted + " interrupted write(s) pending owner verification");

            // Best-effort shared markers: audit + startup stamps are atomic, but neither a
            // particular PC nor a forced close can be proved. Failure must not look like success.
            if (!TestDataRuntime.IsActive)
            {
                var previousRun = _services.Focus.CheckPreviousRunChecked();
                if (!previousRun.Ok) RunTrail.Step("startup telemetry: " + previousRun.Error);
                else if (!string.IsNullOrWhiteSpace(previousRun.Value))
                    RunTrail.Step("shared previous marker: " + previousRun.Value);
                foreach (var warning in previousRun.Warnings) RunTrail.Step(warning);
            }

            // The shop's time (v0.35.0, D-92): asked from the internet in the background, from this
            // moment and every 20 minutes after it. Nothing waits for the answer - if the line is
            // down the sign-in window opens at once on the computer's own clock.
            // The trail keeps one line per change of answer, not one every 20 minutes: the heartbeat
            // is read by a person and has 140 lines for the whole day (D-90), so thirty identical
            // "no time server answered" lines would bury the one page that failed.
            var lastClockNote = string.Empty;

            TimeSource.StartBackgroundSync(note =>
            {
                if (!string.Equals(note, lastClockNote, StringComparison.Ordinal))
                {
                    lastClockNote = note;
                    RunTrail.Step("clock: " + note);
                }

                _services!.Log.Info("Clock: " + note);
            });

            ShowLogin();
        }
        catch (Exception exception)
        {
            // A second counter that cannot reach the main PC must say so in the shop's own words
            // instead of a bare stack-trace box (F-45): switch the main PC on first.
            var note = ShopConfig.Current.Mode == ShopMode.Second
                ? "This PC is the second counter and could not open the main counter's database. "
                  + "Switch the main PC on, make sure its Area11 folder is shared, then start Area11 here again. "
                  + "Nothing on this PC was changed."
                : "The login window could not be opened.";

            CrashReporter.Report("starting the application", exception, note);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // Best-effort normal-exit marker, not kill/PC attribution. No shutdown retry on failure.
        try
        {
            var exit = TestDataRuntime.IsActive ? null : _services?.Focus.MarkCleanExitChecked();
            if (exit is { Ok: false }) RunTrail.Step("exit telemetry: " + exit.Error);
            if (exit is not null)
                foreach (var warning in exit.Warnings) RunTrail.Step(warning);
        }
        catch (Exception exception)
        {
            _services?.Log.Error("Exit telemetry handoff did not finish.", exception);
        }

        // The kiosk login restores the taskbar when it closes, but a crash-box survival or a late
        // exit path can skip that - leaving the PC with no taskbar. The exit forces it back. Only
        // the first copy: a refused second copy never hid anything. Never throws (see the class).
        if (_instance is not null && !TestDataRuntime.IsActive)
        {
            TaskbarHider.EnsureVisible();
        }

        // Letting go of the single-instance lock. Dispose never throws, and even a kill that skips
        // this override is safe: the mutex dies with the process and the next start takes it over.
        _instance?.Dispose();
        _instance = null;

        base.OnExit(e);
    }

    private void OnDispatcherException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        RunTrail.Step("FAULT on the UI thread: " + e.Exception.GetType().Name + ": " + e.Exception.Message);
        CrashReporter.Report("working in the application", e.Exception, "The window that was open has a problem.");

        // A file is not an explanation (v0.33.0, D-89). When the shell is on the screen, the page
        // that failed is replaced by the same card a page that could not be opened gets - so the
        // operator reads what happened instead of guessing at a half-drawn page. The frame decides
        // which page it was and cannot throw back at us; if it somehow did, the file above is
        // already written and `e.Handled` below keeps the program alive.
        try
        {
            if (MainWindow?.DataContext is ShellViewModel shell)
            {
                shell.ShowDrawingFault(e.Exception);
            }
        }
        catch (Exception)
        {
            // Never let the explanation become the fault.
        }

        // The app keeps running: the shops must never lose the till because the dashboard failed.
        e.Handled = true;
    }

    private void OnDomainException(object sender, UnhandledExceptionEventArgs e)
    {
        RunTrail.Step("UNRECOVERABLE: " + (e.ExceptionObject as Exception)?.Message);
        CrashReporter.Report("an unrecoverable error", e.ExceptionObject as Exception);
    }

    private void ShowLogin()
    {
        RunTrail.Step("login window shown");

        var viewModel = new LoginViewModel(_services!);
        viewModel.SignedIn += OpenShell;

        _loginWindow = new LoginWindow(viewModel);
        MainWindow = _loginWindow;
        _loginWindow.Show();
    }

    /// <summary>
    /// Portion 2: the one-time gate. Returns true only when the database agrees the factory password
    /// no longer opens the owner seat; every other outcome returns the person to sign-in with no
    /// business screen, a revoked session and the shop still closed.
    /// </summary>
    private bool ChangeDefaultPasswordOrReturnToSignIn(User user)
    {
        if (!user.IsOwner)
        {
            MessageBox.Show(
                "The shop still signs in with the factory admin password.\n\n" +
                "The owner must change that password before any business screen can open. " +
                "Ask the owner to sign in and set it first.",
                ShopAppName(), MessageBoxButton.OK, MessageBoxImage.Warning);
            ReturnToSignIn();
            return false;
        }

        var dialog = new DefaultPasswordChangeWindow(_services!, user) { Owner = _loginWindow };
        var closed = dialog.ShowDialog();

        // A successful write revokes nothing by itself - but the seat's credential stamp changed,
        // so this sign-in's proof cannot be reused. Re-read the state from the database either
        // way; the dialog's word is not the database's word.
        _services!.RefreshDefaultOwnerPasswordState();

        if (closed == true && dialog.Changed && !_services.UsesDefaultOwnerPassword)
        {
            MessageBox.Show(
                "The admin password was changed.\n\nSign in with the new password.",
                ShopAppName(), MessageBoxButton.OK, MessageBoxImage.Information);
            ReturnToSignIn();
            return false;
        }

        if (closed != true)
        {
            MessageBox.Show(
                "Business screens stay closed until the admin password is changed.",
                ShopAppName(), MessageBoxButton.OK, MessageBoxImage.Warning);
            ReturnToSignIn();
            return false;
        }

        // The write reported success but the database still verifies the factory word.
        MessageBox.Show(
            "The password is still the factory password. Business stays closed - try again with a different word.",
            ShopAppName(), MessageBoxButton.OK, MessageBoxImage.Warning);
        ReturnToSignIn();
        return false;
    }

    /// <summary>Ends this session and shows a fresh sign-in window; the old one is closed for good.</summary>
    /// <summary>Portion 3: one question per interrupted durable operation. Unverified rows stay
    /// closed; the owner's "yes" closes the row forever without repeating anything, the owner's
    /// "no" re-arms it for a safe retry. A cashier cannot answer this; the owner answers at the
    /// next sign-in of an owner or manager.</summary>
    private void VerifyInterruptedOperations(User user)
    {
        var pending = _services!.OperationIdentity.Unresolved();
        if (pending.Count == 0) return;

        if (!user.CanManage)
        {
            _services.Log.Info("Operation identity: " + pending.Count
                + " interrupted write(s) are waiting for the owner or a manager to verify.");
            RunTrail.Step("operation identity: waiting for owner verification (" + pending.Count + ")");
            return;
        }

        foreach (var row in pending)
        {
            var detail = row.CreatedAt
                + " — " + row.Operation
                + (string.IsNullOrWhiteSpace(row.Note) ? string.Empty : " — «" + row.Note + "»");
            var answer = MessageBox.Show(
                "دکان میں ایک ادھورا محفوظ عمل ملا (ایپ بند/کرش کی وجہ سے):\n\n" + detail
                + "\n\n" + OperationIdentityService.VerificationQuestion(row.Operation)
                + "\nہاں = موجود ہے۔ دوبارہ نہیں ہوگا۔\n"
                + "نہیں = نہیں ملا۔ دوبارہ کوشش کی منظوری دیں۔",
                ShopAppName(), MessageBoxButton.YesNo, MessageBoxImage.Warning);
            var verified = _services.OperationIdentity.ResolveVerified(user, row.OperationId, answer == MessageBoxResult.Yes);
            if (!verified.Ok)
            {
                MessageBox.Show(
                    verified.Error ?? "The verification could not be saved. The interrupted operation stays closed.",
                    ShopAppName(), MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            else
            {
                RunTrail.Step("operation identity: owner verified " + (answer == MessageBoxResult.Yes ? "present" : "absent") + " — " + row.OperationId);
            }
        }
    }

    private void ReturnToSignIn()
    {
        _services!.SignOut();
        var previous = _loginWindow;
        ShowLogin();
        if (previous is not null)
        {
            previous.AllowClose = true;
            previous.Close();
        }
    }

    private void OpenShell(User user)
    {
        RunTrail.Step("signed in: " + user.RoleLabel);

        // Portion 2 (owner's word, Nov 2026): until the factory admin password is changed, no
        // business screen may open - for anyone. The owner is offered the one-time change; staff
        // and everyone else are sent back to sign-in with the shop still closed. This sits on the
        // only road into the shell, so the recovery door cannot slip past it either.
        if (_services!.UsesDefaultOwnerPassword && !ChangeDefaultPasswordOrReturnToSignIn(user))
        {
            return;
        }

        // Portion 3: an interrupted write is never retried by the app. The owner or manager
        // answers one question per interrupted item before the shop opens; staff pass with a log
        // line only. No answer ever silently clears or repeats the saved work.
        VerifyInterruptedOperations(user);

        var viewModel = new ShellViewModel(_services!, user);
        var shell = new ShellWindow { DataContext = viewModel };

        shell.Closed += (_, _) =>
        {
            // The frame listens to the command guard; it must stop when the frame goes, or the
            // next shell would share one banner with a window that no longer exists.
            viewModel.Detach();

            if (!_loggingOut)
            {
                Shutdown();
            }
        };

        viewModel.LoggedOut += () =>
        {
            _loggingOut = true;
            ShowLogin();
            shell.AllowClose = true;
            shell.Close();
            _loggingOut = false;
        };

        // The idle limit or the 12-hour limit ended the session (v0.35.0, D-92). Same road as a
        // sign-out: the frame closes and the sign-in window is the only thing on the screen.
        viewModel.SessionExpired += () =>
        {
            _loggingOut = true;
            ShowLogin();
            shell.AllowClose = true;
            shell.Close();
            _loggingOut = false;
        };

        if (_loginWindow is not null)
        {
            _loginWindow.AllowClose = true;
            _loginWindow.Close();
        }

        _loginWindow = null;

        MainWindow = shell;
        shell.Show();
    }
}
