using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Area11.Core.Models;
using Area11.Desktop.Views;

internal static class DashboardLayoutSmoke
{
    // Exercise compiled XAML, template selection and layout at a compact counter size. A synthetic
    // data context keeps this test out of App startup and never opens a database or a window.
    public sealed class Sample
    {
        public string Layout { get; init; } = "01";
        public bool SnapshotLoaded => true;
        public bool Extended { get; set; } = true;
        public int PeriodIndex { get; set; }
        public bool CanReadPeriods => true;
        public bool CanSeeProfit { get; init; } = true;
        public ReportTotals WeekTotals { get; } = new() { Bills = 5, SalesPaisa = 125000, ProfitPaisa = 50000, ExpensesPaisa = 7500 };
        public bool HasWeekTotals => true;
        public string WeekError => string.Empty;
        public bool HasWeekError => false;
        public ReportTotals MonthTotals { get; } = new() { Bills = 50, SalesPaisa = 500000, ProfitPaisa = 125000, ExpensesPaisa = 25000 };
        public bool HasMonthTotals => true;
        public string MonthError => string.Empty;
        public bool HasMonthError => false;
        public string SalesText => "Rs 12,480";
    }

    private static IEnumerable<TextBlock> TextBlocks(DependencyObject root)
    {
        if (root is TextBlock text) yield return text;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            foreach (var child in TextBlocks(VisualTreeHelper.GetChild(root, i))) yield return child;
    }

    private static void AssertPeriodMetric(IEnumerable<TextBlock> textBlocks, string name, string value)
    {
        if (!textBlocks.Any(text => AutomationProperties.GetName(text) == name && text.Text == value))
            throw new InvalidOperationException($"Dashboard period cell {name} should show only '{value}'.");
    }

    public static void Run()
    {
        var app = new Application();
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/Area11;component/Resources/Theme.xaml")
        });
        foreach (var (layout, key) in new[] { ("01", "CleanGrid"), ("03", "Segmented"), ("09", "Minimum") })
        {
            var view = new DashboardView { DataContext = new Sample { Layout = layout } };
            view.Measure(new Size(900, 580));
            view.Arrange(new Rect(0, 0, 900, 580));
            view.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
            view.UpdateLayout();
            var host = (ContentControl)view.FindName("LayoutHost");
            if (host.ContentTemplate != view.Resources[key] || host.ActualWidth <= 0)
                throw new InvalidOperationException("Dashboard template not rendered: " + layout);
            var textBlocks = TextBlocks(view).ToArray();
            AssertPeriodMetric(textBlocks, "Last 7 days profit", "Rs 500");
            AssertPeriodMetric(textBlocks, "Last 7 days bills", "5");
            AssertPeriodMetric(textBlocks, "Last 7 days sales", "Rs 1,250");
            AssertPeriodMetric(textBlocks, "Last 7 days expenses", "Rs 75");
            AssertPeriodMetric(textBlocks, "This month profit", "Rs 1,250");
            AssertPeriodMetric(textBlocks, "This month bills", "50");
            AssertPeriodMetric(textBlocks, "This month sales", "Rs 5,000");
            AssertPeriodMetric(textBlocks, "This month expenses", "Rs 250");
            Console.WriteLine("PASS dashboard layout " + layout + " — " + key + "; period values match the Today columns");
        }

        var restricted = new DashboardView { DataContext = new Sample { Layout = "01", CanSeeProfit = false } };
        restricted.Measure(new Size(900, 580));
        restricted.Arrange(new Rect(0, 0, 900, 580));
        restricted.Dispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
        restricted.UpdateLayout();
        var restrictedCells = TextBlocks(restricted).ToArray();
        var hiddenProfit = restrictedCells.Single(text => AutomationProperties.GetName(text) == "Last 7 days profit");
        var visibleBills = restrictedCells.Single(text => AutomationProperties.GetName(text) == "Last 7 days bills");
        if (hiddenProfit.Visibility != Visibility.Collapsed || Grid.GetColumn(visibleBills) != 1 || visibleBills.Text != "5")
            throw new InvalidOperationException("Hidden profit moved or disclosed the dashboard period columns.");
        Console.WriteLine("PASS dashboard period cells keep fixed headings/permissions: no profit label repetition, bill counts are bare numbers");
    }
}
