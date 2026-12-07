using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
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
        public bool CanSeeProfit => true;
        public string SalesText => "Rs 12,480";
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
            Console.WriteLine("PASS dashboard layout " + layout + " — " + key);
        }
    }
}
