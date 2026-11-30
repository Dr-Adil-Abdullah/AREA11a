using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using Area11.Desktop.ViewModels;

namespace Area11.Desktop.Views;

/// <summary>Access lifecycle only; financial rules remain in Core, output routes in the view-model.</summary>
public partial class ProductHistoryWindow : Window
{
    private readonly ProductHistoryViewModel _viewModel;
    private readonly DispatcherTimer _accessTimer;

    public ProductHistoryWindow(ProductHistoryViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        _viewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
        Title = viewModel.Title;

        // DataGridColumn is NOT in the visual tree: bind directly to the known view-model.
        BindingOperations.SetBinding(ProfitColumn, DataGridColumn.VisibilityProperty,
            new Binding(nameof(ProductHistoryViewModel.ProfitVisible))
            {
                Source = viewModel,
                Mode = BindingMode.OneWay,
                Converter = new BooleanToVisibilityConverter(),
                FallbackValue = Visibility.Collapsed,
                TargetNullValue = Visibility.Collapsed
            });

        // Other counters have no in-process event bus. This is bounded polling, not instant remote revocation.
        _accessTimer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromSeconds(1) };
        _accessTimer.Tick += (_, _) => _viewModel.RefreshAccess();
        Loaded += (_, _) => ResumeAccess();
        Activated += (_, _) => { if (IsLoaded) ResumeAccess(); };
        Deactivated += (_, _) => SuspendAccess();
        Unloaded += (_, _) => SuspendAccess();
        Closed += (_, _) => SuspendAccess();
        PreviewKeyDown += (_, _) => _viewModel.RefreshAccess();
        PreviewMouseDown += (_, _) => _viewModel.RefreshAccess();
        PreviewMouseWheel += (_, _) => _viewModel.RefreshAccess();
        PreviewTextInput += (_, _) => _viewModel.RefreshAccess();
    }

    private void ResumeAccess()
    {
        if (!IsActive) return; // Loaded can precede activation; never publish into an inactive window.
        _viewModel.StartWatchingAccess();
        _accessTimer.Start();
    }

    private void SuspendAccess()
    {
        _accessTimer.Stop();
        _viewModel.StopWatchingAccess();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}
