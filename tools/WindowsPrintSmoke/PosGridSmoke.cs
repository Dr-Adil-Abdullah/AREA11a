using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Area11.Core.Models;
using Area11.Desktop.Views;

internal static class PosGridSmoke
{
    public sealed record Sample(IReadOnlyDictionary<int, double> GridMargins);

    private static IEnumerable<TextBlock> Labels(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); ++i)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is TextBlock label) yield return label;
            foreach (var nested in Labels(child)) yield return nested;
        }
    }

    public static void Run()
    {
        var view = new PosView();
        var plus = (Button)view.FindName("ZoomInButton");
        var minus = (Button)view.FindName("ZoomOutButton");
        var scroller = (ScrollViewer)view.FindName("GridZoomScroll");
        var card = (Button)((DataTemplate)view.Resources["SearchResultCardTemplate"]).LoadContent();
        view.Content = card; // only exercise the actual card template: no interactive till/session/database
        card.DataContext = new Product { Id = 12, Name = "Lotion", Generic = "Formula", StrengthValue = 50, StrengthUnit = "mL", RetailPaisa = 10000 };
        view.DataContext = new Sample(new Dictionary<int, double> { [12] = 25 });
        void Layout()
        {
            view.Measure(new Size(720, 480)); view.Arrange(new Rect(0, 0, 720, 480));
            view.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); view.UpdateLayout();
        }
        Layout();
        if (card.Width != 300 || !Labels(card).Any(b => b.Text == "Margin 25%") || ToolTipService.GetInitialShowDelay(card) != 500)
            throw new InvalidOperationException("Default POS grid size, permitted margin or hover delay failed.");
        minus.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Layout();
        var formula = Labels(card).Single(b => b.Text == "Formula");
        if (card.Width != 260 || minus.IsEnabled || ((StackPanel)formula.Parent).Visibility != Visibility.Collapsed)
            throw new InvalidOperationException("Compact POS grid did not hide secondary detail.");
        plus.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        scroller.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, 120) { RoutedEvent = UIElement.PreviewMouseWheelEvent });
        view.DataContext = new Sample(new Dictionary<int, double>());
        Layout();
        if (card.Width != 340 || plus.IsEnabled || Labels(card).Any(b => b.Text.StartsWith("Margin ")))
            throw new InvalidOperationException("Wheel zoom or clearing the displayed margin failed.");
        Console.WriteLine("PASS POS grid sizes, buttons, wheel, compact detail, tooltip delay and margin masking");
    }
}
