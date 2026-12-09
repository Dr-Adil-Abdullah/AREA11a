using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Desktop.Views;

/// <summary>
/// Roman point 1 (owner, 2026-12-03): the drawer does not change hands unless the person TAKING it
/// has read the money and proved it is really him.
///
/// Deliberately code-behind, like the closing prompt: a PasswordBox must never be data-bound (its
/// content would sit in memory as plain text). The window does no arithmetic either - every number
/// on it comes from <see cref="ShiftService.HandoverPreview"/>, the same reader the handover itself
/// uses, so the box and the moving money can never be two different stories.
///
/// It returns the typed secret and whether the person pressed accept; the SERVICE checks the
/// password. If this window could "approve" a password, the proof would live in the screen.
/// </summary>
public partial class HandoverAcceptWindow : Window
{
    private readonly ShiftMoney _drawer;
    private readonly string _receiverName;

    public HandoverAcceptWindow(AppServices services, ShiftMoney drawer, string receiverName)
    {
        InitializeComponent();
        _drawer = drawer;
        _receiverName = receiverName;

        // De-workshop: the box carries the shop's own name, never the product name (v0.69.0 rule).
        var app = ShopName(services);
        Title = app + " — Taking the drawer";
        WhoText.Text = receiverName + ", you are taking this drawer.";

        FillMoney();
        Loaded += (_, _) => SecretBox.Focus();
    }

    private static string ShopName(AppServices services)
    {
        var name = services.Settings.GetString("brand.appName").Trim();
        return name.Length == 0 ? "Area11" : name;
    }

    /// <summary>True when the receiver pressed accept (the password is then checked by the service).</summary>
    public bool Accepted { get; private set; }

    /// <summary>What was typed. Read by the Shift page and handed straight to the service.</summary>
    public string Secret { get; private set; } = string.Empty;

    private void FillMoney()
    {
        // Same seven lines, same order, same wording as the slip and the shift page. One source.
        Add("Expected in the drawer", _drawer.ExpectedLabel, bold: true);
        Add("Opening float", _drawer.FloatLabel);
        Add("Cash bills", _drawer.CashSalesLabel);
        Add("Khata received", _drawer.CollectionsLabel);
        Add("Cash from supplier", _drawer.SupplierInLabel);
        Add("Refunds paid out", _drawer.RefundsLabel);
        Add("Paid to suppliers", _drawer.SupplierOutLabel);
        Add("Shop expenses", _drawer.ExpensesLabel);
        Add("Owner took (cash)", _drawer.DrawingsLabel);

        Add(string.Empty, string.Empty);
        Add("Counted by the person handing over", _drawer.ActualLabel, bold: true);

        var difference = _drawer.DifferencePaisa;
        var label = ShiftWords.Difference(difference);
        Add("Difference", label, bold: true,
            danger: difference is < 0);
    }

    private void Add(string label, string value, bool bold = false, bool danger = false)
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

        if (danger)
        {
            amount.Foreground = (System.Windows.Media.Brush)FindResource("DangerBrush");
        }

        DockPanel.SetDock(amount, Dock.Right);
        row.Children.Add(amount);
        row.Children.Add(name);
        MoneyPanel.Children.Add(row);
    }

    private void OnSecretKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) TryAccept();
    }

    private void OnAccept(object sender, RoutedEventArgs e) => TryAccept();

    private void TryAccept()
    {
        if (SecretBox.Password.Length == 0)
        {
            ErrorText.Text = "Type your own password or PIN.";
            ErrorText.Visibility = Visibility.Visible;
            SecretBox.Focus();
            return;
        }

        Secret = SecretBox.Password;
        Accepted = true;

        // Never call Close() after DialogResult: the dialog is already closing at that point, and
        // closing it twice is the exact crash the owner hit on 2026-11-11 (VerifyNotClosing).
        DialogResult = true;
    }

    private void OnRefuse(object sender, RoutedEventArgs e)
    {
        Accepted = false;
        Secret = string.Empty;
        DialogResult = false;
    }
}
