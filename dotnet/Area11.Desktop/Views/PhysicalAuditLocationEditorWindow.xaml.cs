using System.ComponentModel;
using System.Windows;
using Area11.Desktop.ViewModels;

namespace Area11.Desktop.Views;

/// <summary>Modal, scrollable owner layout editor. No draft is written by opening or cancelling it.</summary>
public partial class PhysicalAuditLocationEditorWindow : Window
{
    private readonly PhysicalAuditLocationEditorViewModel _viewModel;
    private bool _saved;
    private bool _closeConfirmed;

    public PhysicalAuditLocationEditorWindow(PhysicalAuditLocationEditorViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        DataContext = _viewModel;
        _viewModel.SaveCompleted += OnSaveCompleted;
        Closing += OnClosing;
        Closed += (_, _) => _viewModel.SaveCompleted -= OnSaveCompleted;
    }

    private void OnSaveCompleted()
    {
        _saved = true;
        DialogResult = true;
    }

    private void OnCancel(object sender, RoutedEventArgs e) => RequestCancel();

    private void RequestCancel()
    {
        if (!_viewModel.HasChanges || _closeConfirmed)
        {
            DialogResult = false;
            return;
        }
        if (!ConfirmDiscard()) return;
        _closeConfirmed = true;
        DialogResult = false;
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_saved || _closeConfirmed || !_viewModel.HasChanges) return;
        if (ConfirmDiscard()) _closeConfirmed = true;
        else e.Cancel = true;
    }

    private bool ConfirmDiscard() => MessageBox.Show(this,
        "Discard the unsaved row, column, name and order changes? Nothing from this popup has been saved.",
        "Discard layout changes?", MessageBoxButton.YesNo, MessageBoxImage.Warning,
        MessageBoxResult.No) == MessageBoxResult.Yes;
}
