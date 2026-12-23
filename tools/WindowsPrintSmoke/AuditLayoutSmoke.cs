using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Area11.Core.Models;
using Area11.Desktop.Views;

internal static class AuditLayoutSmoke
{
    public sealed class Sample
    {
        public List<AuditRow> Rows { get; } = Enumerable.Range(1, 100).Select(i => new AuditRow
        {
            Id = i, At = "2026-11-30 12:45:39", Module = "Cash", Action = "shift_close",
            Entity = "shifts", EntityId = i.ToString(), UserName = "Test",
            OldValue = "گلہ کھلا تھا", NewValue = "گلہ بند ہوا",
            Details = string.Join("\n", Enumerable.Repeat("گنتی دوبارہ کی گئی۔ Cash counted again.", 40))
        }).ToList();
        public AuditRow? Selected { get; set; }
        public AuditSnapshot Snapshot { get; }
        public bool HasSnapshot => true;
        public string CountText => "100 lines";
        public string StatusText => "End of evidence";

        public Sample()
        {
            Selected = Rows[0];
            Snapshot = AuditSnapshot.For(Selected);
        }
    }

    public static void Run()
    {
        var sample = new Sample();
        var view = new AuditView { DataContext = sample };
        var page = (ScrollViewer)view.FindName("PageScroll");
        var events = (DataGrid)view.FindName("EventsGrid");
        var after = (StackPanel)view.FindName("AfterPanel");
        var end = (Grid)view.FindName("PageEnd");
        foreach (var size in new[] { new Size(960, 610), new Size(520, 290), new Size(960, 610) })
        {
            void Layout()
            {
                view.Measure(size);
                view.Arrange(new Rect(size));
                view.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                view.UpdateLayout();
            }
            Layout();
            if (Grid.GetRow(after) != (size.Width < 660 ? 1 : 0) || events.SelectedItem != sample.Rows[0]
                || events.ActualHeight < 138 || events.ActualHeight > size.Height || page.ScrollableWidth > 0)
                throw new InvalidOperationException("Audit resize lost its layout or selected event: " + size);
            page.ScrollToBottom();
            Layout();
            var top = end.TranslatePoint(new Point(0, 0), page).Y;
            if (page.ScrollableHeight <= 0 || end.ActualHeight < 1 || top < -1 || top + end.ActualHeight > page.ActualHeight + 1)
                throw new InvalidOperationException($"Audit footer unreachable at {size}: {top}, {end.ActualHeight}, {page.VerticalOffset}");
            Console.WriteLine("PASS audit resize, selection and bottom of long evidence at " + size);
        }
    }
}
