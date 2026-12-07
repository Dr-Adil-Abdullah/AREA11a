using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Area11.Desktop.ViewModels;
using Area11.Desktop.Views;

internal static class AccountWalletSmoke
{
    public sealed class Form
    {
        public AccountPaymentChoice PaymentChoice { get; } = new(new[] { "cash", "online", "card" }, "Test wallet");
    }

    private static T? FindVisual<T>(DependencyObject root) where T : DependencyObject
    {
        if (root is T match) return match;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var found = FindVisual<T>(VisualTreeHelper.GetChild(root, i));
            if (found is not null) return found;
        }
        return null;
    }

    public static void Run()
    {
        foreach (var view in new UserControl[] { new CustomersView(), new SuppliersView() })
        {
            var form = new Form(); var choice = form.PaymentChoice;
            choice.Load(new[] { "test-wallet", "BANK" });
            view.DataContext = form;
            void Layout()
            {
                view.Measure(new Size(1200, 900));
                view.Arrange(new Rect(0, 0, 1200, 900));
                view.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
                view.UpdateLayout();
            }
            Layout();
            var picker = FindVisual<AccountPaymentView>(view) ?? throw new Exception($"{view.GetType().Name} wallet picker was not rendered");
            if (!ReferenceEquals(picker.DataContext, choice)) throw new Exception($"{view.GetType().Name} did not bind its payment choice");
            var method = (ComboBox)picker.FindName("LedgerMethod");
            var wallet = (ComboBox)picker.FindName("LedgerWallet");
            var panel = (StackPanel)picker.FindName("LedgerWalletPanel");
            if (panel.Visibility != Visibility.Collapsed || wallet.Items.Count != 4) throw new Exception($"{view.GetType().Name}: wallet list/default failed (visibility {panel.Visibility}, count {wallet.Items.Count})");
            method.SelectedIndex = 1; Layout();
            if (!choice.IsOnline || panel.Visibility != Visibility.Visible || wallet.SelectedIndex != -1) throw new Exception($"{view.GetType().Name}: wallet must be chosen explicitly (method {choice.Method}, visibility {panel.Visibility}, index {wallet.SelectedIndex})");
            wallet.SelectedIndex = 3; Layout();
            if (choice.Wallet != "test-wallet") throw new Exception($"{view.GetType().Name}: selected shop wallet did not reach the form ({choice.Wallet})");
            method.SelectedIndex = 2; Layout(); method.SelectedIndex = 1; Layout();
            if (choice.Wallet is not null || wallet.SelectedIndex != -1) throw new Exception($"{view.GetType().Name}: stale wallet reused after card");
            choice.Clear(); Layout();
            if (wallet.Items.Count != 0) throw new Exception($"{view.GetType().Name}: revoked form retained wallet names");
        }
        Console.WriteLine("PASS customer and supplier payment method and wallet bindings");
    }
}
