using System.Windows;
using Area11.Desktop.ViewModels;

namespace Area11.Desktop.Views;

/// <summary>Modal Part 3 details popup. Only a confirmed Save can close it with a true result.</summary>
public partial class PhysicalAuditBinStockWindow : Window
{
    private readonly PhysicalAuditBinStockViewModel _viewModel;

    public PhysicalAuditBinStockWindow(PhysicalAuditBinStockViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        DataContext = _viewModel;
        _viewModel.SaveCompleted += OnSaveCompleted;
        _viewModel.CancelRequested += OnCancelRequested;
        Closed += (_, _) =>
        {
            _viewModel.SaveCompleted -= OnSaveCompleted;
            _viewModel.CancelRequested -= OnCancelRequested;
        };
    }

    private void OnSaveCompleted() => DialogResult = true;

    private void OnCancelRequested() => DialogResult = false;
}
