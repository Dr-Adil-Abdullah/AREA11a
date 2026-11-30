using System.Windows;
using System.Windows.Input;
using Area11.Core.Models;

namespace Area11.Desktop.Views;

/// <summary>
/// Portion 2 (owner's word): the first-start door. While the factory admin password still opens
/// the owner seat, no business screen may open. This window is the only way out of that state,
/// for the owner, once.
///
/// Code-behind on purpose, like the other password prompts: a PasswordBox must never be
/// data-bound, so the boxes are read here and handed straight to the service. No rule lives here -
/// the service validates, writes, records and re-checks against the database; this window only
/// reports what it answered. Cancelling changes nothing and closes the door: the caller returns
/// the person to sign-in with the shop still closed.
/// </summary>
public partial class DefaultPasswordChangeWindow : Window
{
    private readonly AppServices _services;
    private readonly User _owner;

    public DefaultPasswordChangeWindow(AppServices services, User owner)
    {
        InitializeComponent();
        _services = services;
        _owner = owner;

        // De-workshop style of the other prompts: this box carries the shop's app name.
        Title = AppDisplayName + " — Change the admin password";

        Loaded += (_, _) => NewPasswordBox.Focus();
    }

    private string AppDisplayName
    {
        get
        {
            var name = _services.Settings.GetString("brand.appName").Trim();
            return name.Length == 0 ? "Area11" : name;
        }
    }

    /// <summary>True only when the database agrees the password changed and the factory word no longer opens the seat.</summary>
    public bool Changed { get; private set; }

    private void OnChange(object sender, RoutedEventArgs e) => TryChange();

    private void OnSecretKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            TryChange();
        }
    }

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        // Setting DialogResult already closes a modal dialog - Close() after it crashes the
        // window while it is closing. Never add it.
        Changed = false;
        DialogResult = false;
    }

    private void TryChange()
    {
        var result = _services.DefaultPassword.ChangeOwnFactoryPassword(
            _owner, NewPasswordBox.Password, ConfirmBox.Password);

        if (!result.Ok)
        {
            ErrorText.Text = result.Error ?? "The password was not saved. No change was made.";
            ErrorText.Visibility = Visibility.Visible;
            NewPasswordBox.Clear();
            ConfirmBox.Clear();
            NewPasswordBox.Focus();
            return;
        }

        Changed = true;
        // No Close() after this: DialogResult already closes the dialog (see OnCancel).
        DialogResult = true;
    }
}
