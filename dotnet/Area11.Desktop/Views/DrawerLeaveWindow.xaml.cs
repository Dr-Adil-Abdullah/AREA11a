using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop.Views;

/// <summary>
/// Roman point 1, second half (owner's eight answers, all A - D-147/D-148). The box every exit door
/// asks when the person's own drawer is still open:
///
///   • <b>Count and close the drawer</b> - the normal counted close, for **his own** drawer only
///     (answer 2A). Then the exit continues.
///   • <b>Leave anyway</b> - the leave is written down (who, when, drawer, expected money, door) and
///     then the exit continues. A failed write keeps him inside (answer 7A).
///   • <b>The X</b> - exactly "leave anyway", never a silent escape (the spec, step 3).
///
/// Why this lives in the window and not in a view-model: three different places open it (sign-out,
/// the app's close, the sign-in window's close) and each of them continues its own exit path
/// afterwards. The window only answers "what did the person choose", and the *doors* do the work.
///
/// Deliberately **code-behind**, one service call per decision, no arithmetic here: the expected
/// figure comes from <see cref="ShiftService.PendingLeave"/> - the same reader the close uses - so the
/// number on the screen and the number stored in the leave row are the same rule.
///
/// The box is shown to EVERY person whose own drawer is open - owner, manager, cashier (answer 1A).
/// When the drawer belongs to somebody else, this window is not used at all: there is nothing of
/// theirs to warn about, and "close the drawer" would be the wrong button to show (answer 2A).
public partial class DrawerLeaveWindow : Window
{
    private readonly AppServices _services;
    private readonly User? _user;
    private readonly ShiftLeaveView _view;
    private readonly string _door;

    /// <summary>True when the person counted and closed his own drawer from here.</summary>
    public bool ClosedDrawer { get; private set; }

    /// <summary>True when the person chose to leave with the drawer open - the caller must then record it.</summary>
    public bool LeaveAnyway { get; private set; }

    /// <summary>"anyway" or "cross" - the two honest ways this window can end in a leave.</summary>
    public string How { get; private set; } = ShiftLeaveRecord.HowAnyway;

    public DrawerLeaveWindow(AppServices services, User? user, ShiftLeaveView view, string door)
    {
        InitializeComponent();
        _services = services;
        _user = user;
        _view = view;
        _door = door;

        var app = ShopName(services);
        Title = app + " — Leaving with the drawer open";

        // Leaving with the drawer open is answered by the close button (Esc = "count it first"), so
        // the X cannot sneak a leave through: see OnClosing below.
        Fill();

        Loaded += (_, _) => CountBox.Focus();
    }

    private static string ShopName(AppServices services)
    {
        var name = services.Settings.GetString("brand.appName").Trim();
        return name.Length == 0 ? "Area11" : name;
    }

    private void Fill()
    {
        // Answer 2A: on the sign-in window nobody is signed in, so there is nobody who may count
        // this drawer - the box names its owner and offers only the leave. Everywhere else the count
        // button is the person's own drawer and is shown.
        var mayClose = _user is not null && _view.IsMine;

        if (mayClose)
        {
            WhoText.Text = _view.OwnerName + ", your drawer is still open.";
        }
        else
        {
            WhoText.Text = "A drawer is still open" +
                           (_view.OwnerName.Length > 0 ? " (" + _view.OwnerName + ")" : string.Empty) + ".";
            CountPanel.Visibility = Visibility.Collapsed;
            CloseButton.Visibility = Visibility.Collapsed;
        }

        Add("Opened", _view.Open?.OpenedLabel ?? "-");
        Add("Expected in the drawer", _view.ExpectedLabel, bold: true);

        if (_view.LiveEvidence is { } evidence)
        {
            // The press happened before and was written down. Saying so is the honest thing: the
            // second press must not look like a fresh decision that erases the first one.
            EvidenceText.Text = "Your leave was already written down at " + evidence.LeftLabel +
                                ". Pressing again keeps that one record - nothing is duplicated.";
            EvidenceText.Visibility = Visibility.Visible;
            LeaveButton.Content = "Leave again";
        }
    }

    private void Add(string label, string value, bool bold = false)
    {
        var row = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };

        var name = new TextBlock
        {
            Text = label,
            Foreground = (System.Windows.Media.Brush)FindResource("MutedBrush"),
            FontSize = 12
        };

        var amount = new TextBlock
        {
            Text = value,
            FontSize = 12,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        DockPanel.SetDock(amount, Dock.Right);
        row.Children.Add(amount);
        row.Children.Add(name);
        WarningPanel.Children.Add(row);
    }

    private void OnCountKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) TryCloseDrawer();
    }

    private void OnCloseDrawer(object sender, RoutedEventArgs e) => TryCloseDrawer();

    /// <summary>
    /// "Count and close". The empty box is the trap this method exists for: <c>Money.TryParse("")</c>
    /// succeeds and returns <b>0</b>, so an empty box would silently mean "the drawer is empty" - the
    /// exact confusion the owner's answer 3A rules out. The text is checked here, before the parser.
    /// </summary>
    private void TryCloseDrawer()
    {
        var typed = CountBox.Text.Trim();

        if (typed.Length == 0)
        {
            Fail("Write the count. If the drawer is empty write 0 - an empty box is not a count.");
            return;
        }

        if (!Money.TryParse(typed, out var rupees))
        {
            Fail("That is not an amount. Write a number, for example 500 or 0.");
            return;
        }

        if (_user is null || !_view.IsMine)
        {
            // Only the drawer's own person closes it (answer 2A) - and the sign-in window has nobody.
            Fail("Only the person whose drawer this is can count and close it. Sign in and close it " +
                 "on the Shift (galla) page, or leave it and take it over from there.");
            return;
        }

        var result = _services.Shifts.Close(_user, Calc.RoundMoney(rupees * 100m), null);

        if (!result.Ok)
        {
            // The service's own sentence is shown unchanged - a difference needs its reason, and the
            // person must read the shop's words, not a rewritten copy.
            Fail(result.Error ?? "The drawer could not be closed.");
            return;
        }

        ClosedDrawer = true;
        LeaveAnyway = false;
        DialogResult = true;
    }

    private void Fail(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    private void OnLeave(object sender, RoutedEventArgs e) => ChooseLeave(ShiftLeaveRecord.HowAnyway);

    private void ChooseLeave(string how)
    {
        var result = _services.ShiftsLeave.Record(_user, _door, how);

        // 7A: no row, no exit. A duplicate press is fine - the service answers with the row that
        // already exists - and "nothing to record" (no drawer, or somebody else's) is fine too.
        if (!result.Ok)
        {
            Fail(result.Error ?? "You have not been let go: the leave could not be written down.");
            return;
        }

        LeaveAnyway = true;
        How = how;
        DialogResult = true;
    }

    /// <summary>
    /// The X. The owner's word (the spec, step 3): X is "leave anyway", not "ignore the warning" -
    /// it writes the same row with <c>how = 'cross'</c> so nothing leaves this shop silently.
    ///
    /// Never close from inside Canceling: the window cancels this close and asks the caller to run
    /// the same path as the button (the WPF rule learned on 2026-11-11 - a Close() inside the
    /// closing event re-enters and explodes).
    /// </summary>
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (!LeaveAnyway && !ClosedDrawer)
        {
            e.Cancel = true;

            if (IsVisible && IsLoaded)
            {
                // The X behaves exactly like the button, on the dispatcher, after this event ends.
                Dispatcher.BeginInvoke(new Action(() => ChooseLeave(ShiftLeaveRecord.HowCross)));
            }

            return;
        }

        base.OnClosing(e);
    }
}
