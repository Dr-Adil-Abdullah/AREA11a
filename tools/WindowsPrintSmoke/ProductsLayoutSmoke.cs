using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Area11.Core.Models;
using Area11.Desktop.ViewModels;
using Area11.Desktop.Views;

/// <summary>
/// Synthetic WPF layout checks for the Products header. No AppServices, shop database, window or
/// real owner session is created: the real ProductsView XAML is measured at compact widths.
/// </summary>
internal static class ProductsLayoutSmoke
{
    private static int _checks;

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException("Products layout: " + name);
        _checks++;
        Console.WriteLine("PASS products layout: " + name);
    }

    public sealed class SampleProductsViewModel
    {
        private static ICommand Noop() => new RelayCommand(() => { });

        public ObservableCollection<Product> Items { get; } = new();
        public Product? SelectedProduct { get; set; }
        public ObservableCollection<ProductSupplierOption> SupplierFilterOptions { get; } = new();
        public ProductSupplierOption? SelectedSupplierFilter { get; set; }
        public string[] ProductFilterLabels { get; } = { "All Products", "Closed Products" };
        public string SelectedProductFilter { get; set; } = "All Products";
        public string[] SortFieldLabels { get; } = { "Name", "Stock Quantity" };
        public string SelectedSortField { get; set; } = "Name";
        public ObservableCollection<string> SortOrderLabels { get; } = new() { "A to Z", "Z to A" };
        public string SelectedSortOrder { get; set; } = "A to Z";
        public string SearchText { get; set; } = string.Empty;
        public string StrengthFilter { get; set; } = string.Empty;
        public string FilterText { get; set; } = "Synthetic directory filter";
        public string StatusMessage { get; set; } = "Synthetic layout only";
        public string SearchNote { get; set; } = string.Empty;
        public string ClosedProductsButtonText { get; set; } = "Closed products";
        public bool HasFilter => true;
        public bool ShowBackToAlerts => true;
        public bool IsSearchGuessing => false;
        public bool ShowAsList => true;
        public bool ShowAsBoxes => false;

        public ICommand ClearFilterCommand { get; } = Noop();
        public ICommand ClearSortCommand { get; } = Noop();
        public ICommand RefreshCommand { get; } = Noop();
        public ICommand ToggleClosedProductsCommand { get; } = Noop();
        public ICommand NewCommand { get; } = Noop();
        public ICommand EditCommand { get; } = Noop();
        public ICommand BackToAlertsCommand { get; } = Noop();
        public ICommand BoxViewCommand { get; } = Noop();
        public ICommand ListViewCommand { get; } = Noop();
        public ICommand OpenCategoryFilterCommand { get; } = Noop();
        public ICommand OpenCompanyFilterCommand { get; } = Noop();
        public ICommand OpenProductPhotoCommand { get; } = Noop();
    }

    private static Rect Bounds(FrameworkElement element, FrameworkElement root)
    {
        var origin = element.TranslatePoint(new Point(0, 0), root);
        return new Rect(origin, new Size(element.ActualWidth, element.ActualHeight));
    }

    private static void RequireVisibleChildren(WrapPanel panel, FrameworkElement root, int expected, string name)
    {
        if (panel.Children.Count != expected)
            throw new InvalidOperationException($"Products layout: {name} panel has {panel.Children.Count}, expected {expected}.");
        foreach (UIElement child in panel.Children)
        {
            if (child is not FrameworkElement element)
                throw new InvalidOperationException($"Products layout: a {name} child is not a framework element.");
            if (element.Visibility == Visibility.Collapsed || element.ActualWidth <= 0 || element.ActualHeight <= 0)
                throw new InvalidOperationException($"Products layout: a {name} control is hidden or has no size.");
            var local = Bounds(element, panel);
            if (local.Left < -1 || local.Top < -1
                || local.Right > panel.ActualWidth + 1 || local.Bottom > panel.ActualHeight + 1)
                throw new InvalidOperationException($"Products layout: a {name} control is clipped by its panel.");
            var page = Bounds(element, root);
            if (page.Left < -1 || page.Top < -1
                || page.Right > root.ActualWidth + 1 || page.Bottom > root.ActualHeight + 1)
                throw new InvalidOperationException($"Products layout: a {name} control is outside the page.");
        }
    }

    private static void EnsureTheme()
    {
        var application = Application.Current ?? new Application();
        var source = new Uri("pack://application:,,,/Area11;component/Resources/Theme.xaml");
        if (!application.Resources.MergedDictionaries.Any(dictionary => dictionary.Source == source))
            application.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = source });
    }

    public static int Run()
    {
        EnsureTheme();
        var view = new ProductsView { DataContext = new SampleProductsViewModel() };
        var filters = view.FindName("ProductFiltersPanel") as WrapPanel
            ?? throw new InvalidOperationException("Products layout: filter panel is missing.");
        var actions = view.FindName("ProductActionsPanel") as WrapPanel
            ?? throw new InvalidOperationException("Products layout: independent action panel is missing.");

        foreach (var width in new[] { 1100, 700, 480, 320 })
        {
            var size = new Size(width, 720);
            view.Measure(size);
            view.Arrange(new Rect(size));
            view.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
            view.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            view.UpdateLayout();
            if (view.ActualWidth > width + 1 || filters.ActualWidth > width + 1 || actions.ActualWidth > width + 1)
                throw new InvalidOperationException($"Products layout: the header exceeds {width}px.");
            RequireVisibleChildren(filters, view, expected: 6, "filter");
            RequireVisibleChildren(actions, view, expected: 6, "action");
            Check(true, $"filters and primary actions remain reachable at {width}px");
        }

        var actionRows = actions.Children.Cast<FrameworkElement>()
            .Select(child => Math.Round(Bounds(child, actions).Top, 1)).Distinct().Count();
        Check(actionRows > 1, "primary actions wrap at 320px instead of clipping");
        Console.WriteLine($"PRODUCTS LAYOUT SMOKE: {_checks} PASS, 0 FAIL; synthetic WPF layout only");
        return _checks;
    }
}
