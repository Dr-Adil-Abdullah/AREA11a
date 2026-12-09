using System;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Area11.Core.Models;
using Area11.Core.Utils;
using Area11.Core.Services;
using Area11.Desktop.ViewModels;

namespace Area11.Desktop.Views;

/// <summary>
/// The frame. Its only job in code is to tell the session clock that somebody is still here: every
/// click and every key press is work, so the idle limit starts again (v0.35.0, D-92).
///
/// Why the window and not the pages: a person can read a page without touching a button - and a
/// person who is reading is not the person the rule is for. The rule is for the counter that was
/// left alone with the drawer open.
/// </summary>
public partial class ShellWindow : Window
{
    public ShellWindow()
    {
        InitializeComponent();
        Closing += ConfirmShellClosing;
        Deactivated += OnShellDeactivated;
        Activated += OnShellReactivated;
        Loaded += OnShellLoaded;
        _focusGuardTimer.Tick += RefreshFocusGuard;
        Closed += OnShellClosed;
        StateChanged += OnShellStateChanged;
    }

    internal void ShowGuidelines()
    {
        if (GuideHost.Content is not null) return;
        var originalFocus = Keyboard.FocusedElement is { } focused ? new WeakReference<IInputElement>(focused) : null;
        var guide = new GuideView(); // First content read happens here,not at shell startup.
        guide.CloseRequested += (_, _) =>
        {
            GuideHost.Content = null;
            GuideHost.Visibility = Visibility.Collapsed;
            GuideContext.RestoreFocus(this, originalFocus);
        };
        GuideHost.Content = guide;
        GuideHost.Visibility = Visibility.Visible;
        guide.FocusEntry();
    }

    /// <summary>
    /// Portion 16: one-shot pass. The app sets it before a close it ordered itself (sign-out,
    /// session expiry) - those are not a person pressing ×, so they never see the prompt.
    /// </summary>
    public bool AllowClose { get; set; }

    private void ConfirmShellClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        // Windows itself is going down, or the app ordered this close: never stand in the way.
        if (App.IsSystemShutdown || AllowClose)
        {
            return;
        }

        if (DataContext is not ShellViewModel shell)
        {
            return;
        }

        // Roman point 1, second half (answers 1A/2A/7A): the FIRST question on the way out is the
        // person's own open drawer. It comes before the password prompt on purpose - the person is
        // told about his own money in plain words, and a warning hidden behind a password would be
        // skipped by exactly the person it is for.
        e.Cancel = true;

        if (!WarnAboutOpenDrawer(shell))
        {
            return;  // he chose to stay (or the warning could not be satisfied) - nothing else is asked
        }

        // The screen lock implies a protected close (owner's word, Nov 2026): with the lock on,
        // × asks for the password even when the startup mode itself is not protected.
        if (!ReadStartupStatus(shell).IsProtected && !ReadFocusGuard(shell))
        {
            // Nothing protected to unlock: the warned close proceeds, deferred past this event - the
            // same WPF repair as the protected path below (never Close() inside Closing).
            AllowClose = true;
            Dispatcher.BeginInvoke(new Action(Close));
            return;
        }

        var dialog = new CloseUnlockWindow(shell.Services) { Owner = this };

        if (dialog.ShowDialog() == true && dialog.Unlocked)
        {
            // Repair (owner's 2026-11-11 stack trace: VerifyNotClosing): Close() here runs INSIDE
            // the Closing event, and WPF explodes on a re-entrant close. The event already ends
            // cancelled (e.Cancel above), so the real close is deferred past it - it arrives as a
            // fresh Close, sees AllowClose and proceeds. Never call Close() directly here.
            AllowClose = true;
            Dispatcher.BeginInvoke(new Action(Close));
        }
    }

    /// <summary>
    /// The leave warning for this window's own drawer (owner's answers 1A/2A/3A). Returns true when
    /// the exit may continue - including when there was nothing to warn about.
    ///
    /// The person counts and closes **his own** drawer from the box, or leaves anyway (which writes
    /// the evidence row in the same press). A drawer belonging to somebody else is not his to warn
    /// about and not his to close here; the next sign-in and the Alerts page deal with that.
    /// </summary>
    private bool WarnAboutOpenDrawer(ShellViewModel shell)
    {
        var user = shell.Services.CurrentUser;

        var pending = shell.Services.Shifts.PendingLeave(user);

        // No own drawer open, or the drawer could not be read: the warning has nothing to say. A
        // drawer that cannot be read must not stop the person (answer 1A: the shop never stops);
        // the shift page and the next sign-in still show the open drawer.
        if (!pending.Ok || pending.Value is not { HasWarning: true } view)
        {
            return true;
        }

        var dialog = new DrawerLeaveWindow(shell.Services, user, view, ShiftLeaveRecord.DoorClose)
        {
            Owner = this
        };

        return dialog.ShowDialog() == true;
    }

    private readonly DispatcherTimer _focusGuardTimer = new() { Interval = TimeSpan.FromSeconds(5) };

    private StartupModeStatus ReadStartupStatus(ShellViewModel shell)
    {
        var status = shell.Services.Startup.ReadStatus();
        StartupModeNotice.Text = status.Notice;
        StartupModeNotice.Visibility = status.Verified ? Visibility.Collapsed : Visibility.Visible;
        return status;
    }

    private bool ReadFocusGuard(ShellViewModel shell)
    {
        TelemetryNotice.Text = shell.Services.Focus.TelemetryNotice;
        TelemetryNotice.Visibility = string.IsNullOrWhiteSpace(TelemetryNotice.Text) ? Visibility.Collapsed : Visibility.Visible;
        var status = shell.Services.Focus.ReadStatus();
        FocusGuardNotice.Text = status.Notice;
        FocusGuardNotice.Visibility = status.Verified ? Visibility.Collapsed : Visibility.Visible;
        return status.Enabled;
    }

    private void RefreshFocusGuard(object? sender, EventArgs e)
    {
        if (!App.IsSystemShutdown && !AllowClose) ApplyLockdownChrome();
    }

    private string? _leftAt;

    /// <summary>Lockdown chrome (v0.67.0): true while THIS frame holds the taskbar hidden.</summary>
    private bool _chromeHidden;

    /// <summary>An instant-blocked minimize restores before anyone saw it - no episode for that.</summary>
    private bool _skipInstantEpisode;

    /// <summary>
    /// Repair (owner's v0.60.0 run, Nov 2026): without these two, rapid focus fights (our own
    /// Activate against the browser, repeated Alt+Tab) queued one check per heartbeat and every
    /// check showed its own modal box - a pile of fifteen. Now at most one guard box exists, and a
    /// nag-loop (OK while still outside) waits a few seconds between reminders. The episode stamp
    /// is untouched: every escape is still recorded when the operator comes back.
    /// </summary>
    private bool _guardDialogOpen;

    private DateTime _lastGuardBoxUtc = DateTime.MinValue;

    private static readonly TimeSpan GuardBoxCooldown = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Screen lockdown, first half (owner's word, Nov 2026): while the guard is on, leaving Area11
    /// for another program first shows a small "not allowed" box and pulls the screen back. Our own
    /// boxes (password prompt, message boxes, dialogs) deactivate the frame too, so the check waits
    /// one UI heartbeat and then asks: is ANY Area11 window active? Only a real escape - another
    /// program, the desktop, Task Manager - gets the box. The stamp is what the black-box episode
    /// is measured from when the operator comes back; a run that never comes back (Task Manager
    /// end, power loss) may leave an unverified shared marker, not proof about this PC/user.
    /// </summary>
    private void OnShellDeactivated(object? sender, EventArgs e)
    {
        // The app ordered this close itself (sign-out, session expiry), or Windows is going down:
        // never stand in the way - same rule as the × prompt above.
        if (App.IsSystemShutdown || AllowClose)
        {
            return;
        }

        if (DataContext is not ShellViewModel shell || !ReadFocusGuard(shell))
        {
            return;
        }

        // First stamp wins: without an Activated in between, repeated leavings are one absence.
        // A fresh absence also retires any instant-restore skip: the skip belongs to the minimize
        // that caused it, never to the next real return.
        _leftAt ??= Clock.Now();
        _skipInstantEpisode = false;

        Dispatcher.BeginInvoke(new Action(() =>
        {
            try
            {
                if (App.IsSystemShutdown || AllowClose || !ReadFocusGuard(shell))
                {
                    _leftAt = null;
                    return;
                }

                foreach (var window in Application.Current.Windows)
                {
                    if (window is Window ours && ours.IsActive)
                    {
                        _leftAt = null;
                        return;
                    }
                }

                // One box at a time, and no nag-loop: a queued check that arrives while the box
                // is already open - or seconds after the last one - stays silent. The stamp above
                // still stands, so the escape is recorded when the operator comes back.
                if (_guardDialogOpen || DateTime.UtcNow - _lastGuardBoxUtc < GuardBoxCooldown)
                {
                    return;
                }

                // Nobody's home: pull the screen back first, then say why.
                if (WindowState == WindowState.Minimized)
                {
                    WindowState = WindowState.Maximized;
                }

                Activate();

                _guardDialogOpen = true;
                _lastGuardBoxUtc = DateTime.UtcNow;

                try
                {
                    MessageBox.Show(this,
                        "Going back is not allowed on this screen. Area11 will try to record the away episode when you return.",
                        (DataContext as ShellViewModel)?.AppDisplayName ?? "Area11",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
                finally
                {
                    _guardDialogOpen = false;
                }

                Activate();
            }
            catch (Exception)
            {
                // The guard must never crash the till.
            }
        }), DispatcherPriority.ApplicationIdle);
    }

    /// <summary>
    /// Screen lockdown, second half: the operator came back, so the escape gets its black-box
    /// episode - who, when, for how long. Never throws: telemetry.
    /// </summary>
    private void OnShellReactivated(object? sender, EventArgs e)
    {
        if (!App.IsSystemShutdown && !AllowClose) ApplyLockdownChrome();

        // An instantly blocked minimize (see OnShellStateChanged) never left the screen, so it
        // must not become a black-box episode either - the attempt simply did not happen.
        if (_skipInstantEpisode)
        {
            _skipInstantEpisode = false;
            _leftAt = null;
            return;
        }

        if (_leftAt is null || DataContext is not ShellViewModel shell)
        {
            return;
        }

        var leftAt = _leftAt;
        _leftAt = null;

        // Consume the episode before writing. A failure/unknown result is visible; never auto-replay.
        var episode = shell.Services.Focus.RecordAwayChecked(shell.CurrentUser, leftAt, Clock.Now());
        if (!episode.Ok) RunTrail.Step("away telemetry: " + episode.Error);
        foreach (var warning in episode.Warnings) RunTrail.Step(warning);
        ReadFocusGuard(shell);
    }

    /// <summary>
    /// Lockdown chrome (owner's word, Nov 2026, v0.67.0): while the guard is on, the frame keeps
    /// only x (no minimize box), stays maximized, and the taskbar is hidden - staff cannot click
    /// their way out. Applied on load, on return, and live when the tick is saved; the taskbar
    /// half is edge-triggered (see _chromeHidden) so repeated applies never stack hides.
    /// </summary>
    public void ApplyLockdownChrome()
    {
        if (DataContext is not ShellViewModel shell)
        {
            return;
        }

        ReadStartupStatus(shell); // Same window timer/load/activation refreshes the C-policy warning.
        if (ReadFocusGuard(shell))
        {
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Maximized;

            if (!_chromeHidden)
            {
                _chromeHidden = true;
                TaskbarHider.Hide();
            }
        }
        else if (WantFullscreen(shell))
        {
            // Portion 7 (D-127): the ordinary full screen - identical chrome, no away handling.
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Maximized;

            if (!_chromeHidden)
            {
                _chromeHidden = true;
                TaskbarHider.Hide();
            }
        }
        else if (_chromeHidden)
        {
            _chromeHidden = false;
            ResizeMode = ResizeMode.CanResize;
            TaskbarHider.Show();
        }
        else
        {
            ResizeMode = ResizeMode.CanResize;
        }
    }

    private void OnShellLoaded(object sender, RoutedEventArgs e)
    {
        ApplyLockdownChrome();
        _focusGuardTimer.Start();

        if (DataContext is ShellViewModel shell)
        {
            shell.LockdownChromeChanged += ApplyLockdownChrome;
        }
    }

    private void OnShellClosed(object? sender, EventArgs e)
    {
        _focusGuardTimer.Stop();
        _focusGuardTimer.Tick -= RefreshFocusGuard;
        if (DataContext is ShellViewModel shell)
        {
            shell.LockdownChromeChanged -= ApplyLockdownChrome;
        }

        if (_chromeHidden)
        {
            _chromeHidden = false;
            TaskbarHider.Show();
        }
    }

    /// <summary>
    /// NoResize removes the minimize BOX, not the keyboard: Win+Down still minimizes. While the
    /// guard is on, a minimized frame is pulled straight back at once - silently, because nothing
    /// visible happened (the deactivation guard below stays the voice for real leaves).
    /// </summary>
    private void OnShellStateChanged(object? sender, EventArgs e)
    {
        if (!App.IsSystemShutdown && !AllowClose && WindowState == WindowState.Minimized
            && DataContext is ShellViewModel shell && ReadFocusGuard(shell))
        {
            _skipInstantEpisode = true;
            WindowState = WindowState.Maximized;
            return;
        }

        // Same pull-back for the ordinary full screen alone (no screen lock): a kiosk frame must
        // not stay minimized. No episode, no box - the flag simply keeps the frame in front.
        if (!App.IsSystemShutdown && !AllowClose && WindowState == WindowState.Minimized
            && DataContext is ShellViewModel fullscreenShell && WantFullscreen(fullscreenShell))
        {
            WindowState = WindowState.Maximized;
        }
    }

    /// <summary>
    /// Portion 7 (D-127): the ordinary full screen is its own switch - no away detection, no
    /// prompts, no kiosk coupling to the screen lock. A read problem falls back to OFF, so the
    /// taskbar can never disappear silently.
    /// </summary>
    private static bool WantFullscreen(ShellViewModel shell)
    {
        try
        {
            return shell.Services.Settings.GetBool(FocusGuardService.FullscreenKey);
        }
        catch (Exception exception)
        {
            shell.Services.Log.Error("The full screen setting could not be read; the ordinary full screen is OFF.", exception);
            return false;
        }
    }

    private TabControl? _headerTabs;

    public ObservableCollection<HeaderSectionItem> HeaderSectionsTopRow { get; } = new();
    public ObservableCollection<HeaderSectionItem> HeaderSectionsSecondRow { get; } = new();

    internal void ShowHeaderSections(TabControl tabs)
    {
        _headerTabs = tabs;
        HeaderSectionsTopRow.Clear();
        HeaderSectionsSecondRow.Clear();
        foreach (var item in tabs.Items)
        {
            if (item is not TabItem tab) continue;
            var section = new HeaderSectionItem(tab);
            (HeaderSectionTabs.GetHeaderRow(tab) == 1 ? HeaderSectionsSecondRow : HeaderSectionsTopRow).Add(section);
        }
    }

    internal void HideHeaderSections(TabControl tabs)
    {
        // An old page can unload after the next page loaded; never clear the new page's controls.
        if (!ReferenceEquals(_headerTabs, tabs)) return;
        _headerTabs = null;
        HeaderSectionsTopRow.Clear();
        HeaderSectionsSecondRow.Clear();
    }

    private void OnHeaderSectionClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: HeaderSectionItem item } && _headerTabs is not null
            && _headerTabs.Items.Contains(item.Tab) && item.Tab.Visibility == Visibility.Visible
            && item.Tab.IsEnabled)
        {
            _headerTabs.SelectedItem = item.Tab;
        }
    }

    private void OnActivity(object sender, InputEventArgs e)
    {
        if (DataContext is not ShellViewModel shell) return;
        if (!shell.Services.CheckInteractiveSession()) { e.Handled = true; return; }
        if (shell.CurrentViewModel is PosViewModel counter && !counter.CheckCounterInputAccess())
        { e.Handled = true; return; }
        shell.TouchSession();
    }
}
