using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using Area11.Core.Models;
using Area11.Desktop.ViewModels;

namespace Area11.Desktop.Views;

public partial class ProductsView : UserControl
{
    public ProductsView()
    {
        InitializeComponent();

        // A page that only appears when an alert sent the operator here: the grid is bound by the
        // time Loaded runs, so the row the alert named is brought into view once, quietly.
        Loaded += (_, _) => ScrollToSelectedProduct();
    }

    /// <summary>
    /// Point 2: an alert named one medicine, so the page selects it and brings it into view. The
    /// view-model cannot scroll a grid - only the control that owns the grid can. Nothing is
    /// edited, and a row that is not on screen simply stays unselected instead of scrolling to
    /// an unrelated place.
    /// </summary>
    public void ScrollToSelectedProduct()
    {
        if (ProductGrid.SelectedItem is null)
        {
            return;
        }

        ProductGrid.ScrollIntoView(ProductGrid.SelectedItem);
    }

    /// <summary>
    /// When the alert board sent the operator here, the medicine it named is selected from the
    /// view-model's side - and the selection must also be BROUGHT INTO VIEW, or the owner is told
    /// "showing the medicine" while the grid still sits at the top of the list. Scrolling only
    /// happens while that alert visit is active, so an ordinary search never jumps the list.
    /// </summary>
    private void OnProductSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is ProductsViewModel { ShowBackToAlerts: true })
        {
            Dispatcher.BeginInvoke(new Action(ScrollToSelectedProduct));
        }
    }

    /// <summary>
    /// A box was clicked (owner, 2026-11-30). A DOUBLE click or a RIGHT click asks for the whole
    /// detail; a single left click only selects the medicine, so a stray click never opens a window
    /// and never edits anything.
    ///
    /// The row comes from the box's own DataContext, not from the grid's selection: with boxes there
    /// is no DataGrid under the pointer, and the medicine the person clicked is the one they mean.
    /// </summary>
    private void OnBoxMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement element || element.DataContext is not Product product)
        {
            return;
        }

        if (DataContext is ProductsViewModel viewModel)
        {
            viewModel.SelectedProduct = product;
        }

        var rightClick = e.ChangedButton == MouseButton.Right;
        var doubleClick = e.ChangedButton == MouseButton.Left && e.ClickCount == 2;

        if (!rightClick && !doubleClick)
        {
            return;
        }

        e.Handled = true;

        if (DataContext is ProductsViewModel opener)
        {
            opener.OpenProductDetailCommand.Execute(product.Id);
        }
    }

    private void OnProductDoubleClick(object sender, MouseButtonEventArgs e)
    {
        // Photo/category/company buttons retain their own actions; blank headers and empty grid
        // space do not accidentally edit the previously selected medicine.
        var node = e.OriginalSource as DependencyObject;
        while (node is not null && !ReferenceEquals(node, ProductGrid))
        {
            if (node is ButtonBase) return;
            if (node is DataGridRow { Item: Product product } && DataContext is ProductsViewModel vm)
            {
                vm.SelectedProduct = product;
                vm.EditCommand.Execute(null);
                e.Handled = true;
                return;
            }
            node = node is Visual or Visual3D ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node);
        }
    }
}
