using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Area11.Desktop.ViewModels;
using Area11.Desktop.Views;

internal static class AccountWalletSmoke
{
    public sealed class Form
    {
        public AccountPaymentChoice PaymentChoice { get; } = new(new[] { "cash", "online", "card" }, "Test wallet");
    }

    public static void Run()
    {
        foreach (var view in new UserControl[] { new CustomersView(), new SuppliersView() })
        {
            var picker = (AccountPaymentView)view.FindName("LedgerChoice");
            var method = (ComboBox)picker.FindName("LedgerMethod");
            var wallet = (ComboBox)picker.FindName("LedgerWallet");
            var panel = (StackPanel)picker.FindName("LedgerWalletPanel");
            var form = new Form(); var choice = form.PaymentChoice;
            choice.Load(new[] { "test-wallet", "BANK" });
            view.DataContext = form;
            void Bind() => view.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
            Bind();
            if (panel.Visibility != Visibility.Collapsed || wallet.Items.Count != 4) throw new Exception("Wallet list/default failed");
            method.SelectedIndex = 1; Bind();
            if (!choice.IsOnline || panel.Visibility != Visibility.Visible || wallet.SelectedIndex != -1) throw new Exception("Wallet must be chosen explicitly");
            wallet.SelectedIndex = 3; Bind();
            if (choice.Wallet != "test-wallet") throw new Exception("Selected shop wallet did not reach the form");
            method.SelectedIndex = 2; Bind(); method.SelectedIndex = 1; Bind();
            if (choice.Wallet != null || wallet.SelectedIndex != -1) throw new Exception("Stale wallet reused after card");
            choice.Clear(); Bind();
            if (wallet.Items.Count != 0) throw new Exception("Revoked form retained wallet names");
        }
        Console.WriteLine("PASS customer and supplier payment method and wallet bindings");
    }
}
