using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Area11.Desktop.ViewModels;

namespace Area11.Desktop.Views;

public partial class AuditView : UserControl
{
    private readonly DispatcherTimer _accessTimer;

    public AuditView()
    {
        InitializeComponent();
        _accessTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _accessTimer.Tick += CheckAccess;
        SizeChanged += (_, e) => EventsGrid.MaxHeight = Math.Max(138, e.NewSize.Height * 0.58);
        Loaded += OnLoaded;
        Unloaded += (_, _) => _accessTimer.Stop();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        CheckAccess(this, EventArgs.Empty);
        _accessTimer.Start();
    }

    // Reposition the same read-only controls; resizing must not re-read data or replace selection.
    private void ArrangeEvidence(object sender, SizeChangedEventArgs e)
    {
        var stacked = e.NewSize.Width < 660;
        Grid.SetColumnSpan(BeforePanel, stacked ? 3 : 1);
        Grid.SetRow(AfterPanel, stacked ? 1 : 0);
        Grid.SetColumn(AfterPanel, stacked ? 0 : 2);
        Grid.SetColumnSpan(AfterPanel, stacked ? 3 : 1);
    }

    private void ScrollToSelectedEvent(object sender, SelectionChangedEventArgs e)
    {
        if (sender is DataGrid grid && grid.SelectedItem is { } row) grid.ScrollIntoView(row);
    }

    private void CheckAccess(object? sender, EventArgs e)
    {
        if (DataContext is AuditViewModel viewModel) viewModel.RefreshAccess();
    }
}
