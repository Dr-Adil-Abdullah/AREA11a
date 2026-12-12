using System.Windows.Controls;
using System.Windows;
using System.Windows.Input;

namespace Area11.Desktop.Views;

public partial class DashboardView : UserControl
{
    private void OnGuidelines(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is ShellWindow shell) shell.ShowGuidelines();
    }

    // ONE click anywhere on the card opens the guide (owner, 2026-11-30). It used to need a double
    // click, which the owner never discovered - a card that says "click here" and then ignores the
    // click is worse than no card. A double click still works: two presses are two clicks, and the
    // second one is a no-op because the guide is already open (`ShowGuidelines` returns early).
    private void OnGuidelinesCardMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        e.Handled = true;
        OnGuidelines(sender, e);
    }

    public DashboardView()
    {
        InitializeComponent();
    }
}
