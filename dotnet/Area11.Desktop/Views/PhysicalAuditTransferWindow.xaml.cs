using System.Windows;
using Area11.Desktop.ViewModels;

namespace Area11.Desktop.Views;

/// <summary>Modal Transfer popup. Only Send returns a true result; Cancel is inert.</summary>
public partial class PhysicalAuditTransferWindow : Window
{
    private readonly PhysicalAuditTransferViewModel _viewModel;

    public PhysicalAuditTransferWindow(PhysicalAuditTransferViewModel viewModel)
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
