using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;
using Area11.Desktop.ViewModels;

namespace Area11.Desktop.Views;

/// <summary>Modal form: closing without a successful save requires an explicit confirmation.</summary>
public partial class ProductEditorWindow : Window
{
    private readonly ProductsViewModel _viewModel;
    private bool _finished;

    public ProductEditorWindow(ProductsViewModel viewModel, bool openLocations = false)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        if (openLocations) Loaded += (_, _) => EditorTabs.SelectedItem = LocationsTab;
        _viewModel.EditorSaved += OnEditorSaved;
        Closing += ConfirmEditorClosing;
        var accessTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        accessTimer.Tick += (_, _) => _viewModel.RefreshEditorAccess();
        Loaded += (_, _) => { _viewModel.RefreshEditorAccess(); accessTimer.Start(); };
        Closed += (_, _) => { accessTimer.Stop(); _viewModel.EditorSaved -= OnEditorSaved; };
    }

    private void OnEditorSaved()
    {
        _finished = true;
        Close();
    }

    private void OnCancel(object sender, RoutedEventArgs e) => Close();

    private void ConfirmEditorClosing(object? sender, CancelEventArgs e)
    {
        if (_finished || !_viewModel.AuthenticationValid) return;
        e.Cancel = MessageBox.Show(this,
            "Close the editor and discard any unsaved product or location changes? Saved products, locations, extra fields, photos and barcodes are not undone.",
            "Close product editor", MessageBoxButton.YesNo, MessageBoxImage.Warning,
            MessageBoxResult.No) != MessageBoxResult.Yes;
    }
}
