using System.Windows;
using System.Windows.Controls;
using Area11.Core.Models;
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
        _viewModel.TransferRequested += OnTransferRequested;
        _viewModel.AdjustmentRequested += OnAdjustmentRequested;
        Closed += (_, _) =>
        {
            _viewModel.SaveCompleted -= OnSaveCompleted;
            _viewModel.CancelRequested -= OnCancelRequested;
            _viewModel.TransferRequested -= OnTransferRequested;
            _viewModel.AdjustmentRequested -= OnAdjustmentRequested;
        };
    }

    private void OnProductChoiceSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is not DataGrid grid || grid.SelectedItem is not PhysicalAuditProductChoice product
            || DataContext is not PhysicalAuditBinStockViewModel viewModel
            || ReferenceEquals(viewModel.SelectedProduct, product)) return;

        // Keep read-only/audit-locked grids from becoming a second, unguarded Choose door.
        if (!viewModel.CanManageStock)
        {
            grid.SelectedItem = viewModel.SelectedProduct;
            return;
        }
        viewModel.ChooseProductCommand.Execute(product);
    }

    private void OnSaveCompleted() => DialogResult = true;

    private void OnCancelRequested() => DialogResult = false;

    private void OnTransferRequested()
    {
        var viewModel = new PhysicalAuditTransferViewModel(_viewModel.Service, _viewModel.User, _viewModel.Bin);
        var popup = new PhysicalAuditTransferWindow(viewModel) { Owner = this };
        viewModel.SaveCompleted += OnChildOperationSaved;
        popup.ShowDialog();
        viewModel.SaveCompleted -= OnChildOperationSaved;
    }

    private void OnAdjustmentRequested()
    {
        var viewModel = new PhysicalAuditAdjustmentViewModel(_viewModel.Service, _viewModel.User, _viewModel.Bin);
        var popup = new PhysicalAuditAdjustmentWindow(viewModel) { Owner = this };
        viewModel.SaveCompleted += OnChildOperationSaved;
        popup.ShowDialog();
        viewModel.SaveCompleted -= OnChildOperationSaved;
    }

    private void OnChildOperationSaved()
    {
        // The main PhysicalAudit view treats a true details-window result as a refresh request.
        // Closing here returns to the same selected cabinet/bin and immediately reloads map quantities.
        DialogResult = true;
    }
}
