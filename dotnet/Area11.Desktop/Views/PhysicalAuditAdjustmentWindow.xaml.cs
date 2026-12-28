using System.Windows;
using Area11.Desktop.ViewModels;

namespace Area11.Desktop.Views;

/// <summary>Modal owner-only recount/Adjustment popup; recount and stock correction are distinct.</summary>
public partial class PhysicalAuditAdjustmentWindow : Window
{
    private readonly PhysicalAuditAdjustmentViewModel _viewModel;

    public PhysicalAuditAdjustmentWindow(PhysicalAuditAdjustmentViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel ?? throw new System.ArgumentNullException(nameof(viewModel));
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
