using System.Windows.Controls;
using System.Windows.Threading;
using Area11.Desktop.ViewModels;

namespace Area11.Desktop.Views;

/// <summary>
/// Refreshes the People hub's current parent/child access. Its five tabs compose existing
/// Customers, recovery, Suppliers, Doctors/reps and lifetime-profit views; each service remains
/// authoritative for its own reads and writes.
/// </summary>
public partial class PartnersView : UserControl
{
    private readonly DispatcherTimer _accessTimer;

    public PartnersView()
    {
        InitializeComponent();
        _accessTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _accessTimer.Tick += CheckAccess;
        Loaded += (_, _) => { CheckAccess(this, EventArgs.Empty); _accessTimer.Start(); };
        Unloaded += (_, _) => _accessTimer.Stop();
    }
    private void CheckAccess(object? sender, EventArgs e)
    {
        if (DataContext is PartnersViewModel viewModel) viewModel.RefreshAccess();
    }

}
