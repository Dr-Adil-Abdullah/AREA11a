using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Area11.Desktop.Views;

/// <summary>Exercises the real WPF form-navigation policy without opening the shop app or a database.</summary>
internal static class ArrowFieldNavigationSmoke
{
    private static int _checks;

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
        _checks++;
        Console.WriteLine("PASS arrow navigation: " + name);
    }

    private static bool Target(UIElement root, DependencyObject source, Key key, Control? expected)
    {
        Console.WriteLine($"ARROW target request: {source.GetType().Name} + {key}; expected {expected?.GetType().Name ?? "none"}");
        var found = ArrowFieldNavigation.TryGetNextField(root, source, key, out var target);
        Console.WriteLine($"ARROW target result: {found}; {target?.GetType().Name ?? "none"}");
        return found == (expected is not null) && ReferenceEquals(target, expected);
    }

    public static void Run()
    {
        _checks = 0;
        Console.WriteLine("WPF ARROW NAVIGATION SMOKE: starting");

        var form = new StackPanel();
        ArrowFieldNavigation.SetIsActive(form, true);
        var name = new TextBox();
        var disabled = new TextBox { IsEnabled = false };
        var address = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap };
        var hidden = new TextBox { Visibility = Visibility.Collapsed };
        var middle = new TextBox();
        var expiry = new CheckBox { Content = "Track expiry" };
        var save = new Button { Content = "Save" };
        var finalField = new TextBox();
        var results = new ListBox();
        var rowEditor = new TextBox();
        var row = new ListBoxItem { Content = rowEditor };
        results.Items.Add(row);
        var history = new DataGrid();

        foreach (var child in new UIElement[]
                 { name, disabled, address, hidden, middle, expiry, save, finalField, results, history })
            form.Children.Add(child);
        Console.WriteLine("WPF ARROW NAVIGATION SMOKE: text fields and native lists constructed");

        Check(Target(form, name, Key.Down, middle), "Down skips disabled, hidden and multiline fields");
        Check(Target(form, middle, Key.Down, expiry), "CheckBox is a navigable form field");
        Check(Target(form, expiry, Key.Down, finalField), "actions are skipped, never arrow destinations");
        Check(Target(form, finalField, Key.Up, expiry), "Up moves to the preceding field");
        Check(!ArrowFieldNavigation.TryGetNextField(form, name, Key.Up, out _), "first field does not wrap");
        Check(!ArrowFieldNavigation.TryGetNextField(form, finalField, Key.Down, out _), "last field does not wrap");
        Check(!ArrowFieldNavigation.TryGetNextField(form, address, Key.Down, out _), "multiline text keeps caret arrows");
        Check(!ArrowFieldNavigation.TryGetNextField(form, save, Key.Down, out _), "Save and other buttons are not arrow sources");
        Check(!ArrowFieldNavigation.TryGetNextField(form, name, Key.Enter, out _), "Enter is not remapped to field navigation or Save");
        Check(!ArrowFieldNavigation.TryGetNextField(form, rowEditor, Key.Down, out _), "ListBox item keeps its native selection arrows");
        Check(!ArrowFieldNavigation.TryGetNextField(form, results, Key.Down, out _), "ListBox keeps its native selection arrows");
        Check(!ArrowFieldNavigation.TryGetNextField(form, history, Key.Down, out _), "DataGrid keeps its native selection arrows");

        var pickerHost = new StackPanel();
        var pickerForm = new StackPanel();
        ArrowFieldNavigation.SetIsActive(pickerForm, true);
        var beforeChoice = new TextBox();
        var choice = new ComboBox();
        choice.Items.Add("first");
        choice.Items.Add("second");
        var afterChoice = new TextBox();
        pickerForm.Children.Add(beforeChoice);
        pickerForm.Children.Add(choice);
        pickerForm.Children.Add(afterChoice);
        pickerHost.Children.Add(pickerForm);

        var dateForm = new StackPanel();
        ArrowFieldNavigation.SetIsActive(dateForm, true);
        var beforeDate = new TextBox();
        var date = new DatePicker();
        dateForm.Children.Add(beforeDate);
        dateForm.Children.Add(date);
        pickerHost.Children.Add(dateForm);

        // Expanded WPF pickers create Popup windows. Host these controls in an invisible real Window
        // so the smoke exercises the open state with a valid PresentationSource instead of asking
        // WPF to open a detached ComboBox/DatePicker.
        var application = Application.Current;
        var previousShutdownMode = application?.ShutdownMode;
        if (application is not null) application.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var pickerWindow = new Window
        {
            Width = 320,
            Height = 180,
            Left = -10000,
            Top = -10000,
            WindowStyle = WindowStyle.None,
            ShowInTaskbar = false,
            ShowActivated = false,
            Opacity = 0,
            Content = pickerHost
        };
        try
        {
            pickerWindow.Show();
            pickerWindow.Dispatcher.Invoke(() => pickerWindow.UpdateLayout(), DispatcherPriority.ApplicationIdle);
            Check(Target(pickerForm, beforeChoice, Key.Down, choice), "closed ComboBox remains a field destination");
            Console.WriteLine("WPF ARROW NAVIGATION SMOKE: opening ComboBox for native-key check");
            choice.IsDropDownOpen = true;
            pickerWindow.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Check(!ArrowFieldNavigation.TryGetNextField(pickerForm, choice, Key.Down, out _), "open ComboBox keeps native arrows");
            choice.IsDropDownOpen = false;
            pickerWindow.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

            Check(date.Focusable && !date.IsTabStop, "DatePicker is a focusable composite without an outer tab stop");
            Check(Target(dateForm, beforeDate, Key.Down, date), "DatePicker is a field destination");
            Console.WriteLine("WPF ARROW NAVIGATION SMOKE: opening DatePicker for native-key check");
            date.IsDropDownOpen = true;
            pickerWindow.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Check(!ArrowFieldNavigation.TryGetNextField(dateForm, date, Key.Down, out _), "open date picker keeps native arrows");
            date.IsDropDownOpen = false;
            pickerWindow.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        }
        finally
        {
            if (pickerWindow.IsVisible) pickerWindow.Close();
            if (application is not null && previousShutdownMode is { } shutdownMode)
                application.ShutdownMode = shutdownMode;
        }

        ArrowFieldNavigation.SetIsActive(form, false);
        Check(!ArrowFieldNavigation.TryGetNextField(form, name, Key.Down, out _), "inactive form does not navigate");
        Console.WriteLine($"WPF ARROW NAVIGATION SMOKE: {_checks} PASS, 0 FAIL.");
    }
}
