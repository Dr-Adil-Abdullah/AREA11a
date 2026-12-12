using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Area11.Desktop.ViewModels;

namespace Area11.Desktop.Views;

/// <summary>
/// The alert board's own two mouse doors (Point 2). Everything else - who may end an alert, the
/// reason, the permission - lives on the view-model and in AlertService; this file only says WHICH
/// row the pointer was on and asks the page to open it.
/// </summary>
public partial class AlertsView : UserControl
{
    public AlertsView()
    {
        InitializeComponent();

        // A right click inside a DataGrid selects nothing by itself, so "Open", "Put away" and the
        // reason box would act on the row picked a minute ago. Selecting the row under the pointer
        // first is the difference between a menu that acts on what was clicked and one that acts on
        // what happened to be highlighted.
        PreviewMouseRightButtonDown += OnRowRightButtonDown;

        // A ContextMenu lives outside the window's tree and inherits no DataContext, so it is handed
        // the page's own menu here - the menu itself is built by the view-model.
        DataContextChanged += (_, _) =>
        {
            var page = DataContext as AlertsViewModel;
            LiveGrid.ContextMenu = page?.RowMenu;
            EndedGrid.ContextMenu = page?.EndedMenu;
        };
    }

    /// <summary>
    /// Double-click opens the same alert the "Open" button opens. A click on a button inside a row
    /// keeps its own action, and a double-click on empty space or on a header does nothing.
    /// </summary>
    private void OnAlertDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not DataGrid grid || DataContext is not AlertsViewModel vm)
        {
            return;
        }

        var row = RowUnder(e.OriginalSource, grid);

        if (row?.Item is not AlertRow alert)
        {
            return;
        }

        vm.Selected = alert;
        vm.OpenRowCommand.Execute(alert);
        e.Handled = true;
    }

    /// <summary>Selects the row under a right click before the menu opens, in either grid.</summary>
    private void OnRowRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        var row = RowUnder(e.OriginalSource, null);

        if (row?.Item is AlertRow alert && DataContext is AlertsViewModel vm)
        {
            vm.Selected = alert;
        }
    }

    /// <summary>
    /// The row the pointer is really over, or null. Walking up from the click stops as soon as a
    /// button is met, so a photo/print button inside a row never becomes a row action.
    /// </summary>
    private static DataGridRow? RowUnder(object? source, DependencyObject? stopAt)
    {
        var node = source as DependencyObject;

        while (node is not null)
        {
            if (ReferenceEquals(node, stopAt))
            {
                return null;
            }

            if (node is System.Windows.Controls.Primitives.ButtonBase)
            {
                return null;
            }

            if (node is DataGridRow row)
            {
                return row;
            }

            node = node is Visual or Visual3D
                ? VisualTreeHelper.GetParent(node)
                : LogicalTreeHelper.GetParent(node);
        }

        return null;
    }
}
