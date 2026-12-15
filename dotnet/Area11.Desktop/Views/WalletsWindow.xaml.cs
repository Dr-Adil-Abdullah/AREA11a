using System.Windows;
using System.Windows.Threading;
using Area11.Desktop.ViewModels;

namespace Area11.Desktop.Views;

public partial class WalletsWindow : Window
{
    public WalletsWindow(WalletsViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        timer.Tick += (_, _) => { if (!viewModel.HasAccess) Close(); };
        Loaded += (_, _) => timer.Start();
        Closed += (_, _) => timer.Stop();
    }
}
