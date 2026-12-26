using System.Windows.Controls;
using System.Windows.Threading;
using Area11.Desktop.ViewModels;

namespace Area11.Desktop.Views;

/// <summary>The view carries no business rules; it only rechecks the current reader while open.</summary>
public partial class PurchaseHistoryView : UserControl
{
    private readonly DispatcherTimer _accessTimer;

    public PurchaseHistoryView()
    {
        InitializeComponent();
        _accessTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _accessTimer.Tick += (_, _) => CheckAccess();
        Loaded += (_, _) => { CheckAccess(); _accessTimer.Start(); };
        Unloaded += (_, _) => _accessTimer.Stop();
    }

    private void CheckAccess()
    {
        if (DataContext is PurchaseHistoryViewModel model) model.RefreshReadAccess();
    }
}
