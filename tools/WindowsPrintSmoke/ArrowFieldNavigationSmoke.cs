using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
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
        var choice = new ComboBox();
        choice.Items.Add("first");
        choice.Items.Add("second");
        var date = new DatePicker();
        var expiry = new CheckBox { Content = "Track expiry" };
        var save = new Button { Content = "Save" };
        var finalField = new TextBox();
        var results = new ListBox();
        var rowEditor = new TextBox();
        var row = new ListBoxItem { Content = rowEditor };
        results.Items.Add(row);
        var history = new DataGrid();

        foreach (var child in new UIElement[]
                 { name, disabled, address, hidden, choice, date, expiry, save, finalField, results, history })
            form.Children.Add(child);
        Console.WriteLine("WPF ARROW NAVIGATION SMOKE: controls constructed");

        Check(Target(form, name, Key.Down, choice), "Down skips disabled, hidden and multiline fields");
        Check(Target(form, choice, Key.Down, date), "a closed ComboBox is an adjacent form field");
        Check(Target(form, date, Key.Down, expiry), "CheckBox is a navigable form field");
        Check(Target(form, expiry, Key.Down, finalField), "actions are skipped, never arrow destinations");
        Check(Target(form, finalField, Key.Up, expiry), "Up moves to the preceding field");
        Check(!ArrowFieldNavigation.TryGetNextField(form, name, Key.Up, out _), "first field does not wrap");
        Check(!ArrowFieldNavigation.TryGetNextField(form, finalField, Key.Down, out _), "last field does not wrap");
        Check(!ArrowFieldNavigation.TryGetNextField(form, address, Key.Down, out _), "multiline text keeps caret arrows");
        Check(!ArrowFieldNavigation.TryGetNextField(form, save, Key.Down, out _), "Save and other buttons are not arrow sources");
        Check(!ArrowFieldNavigation.TryGetNextField(form, choice, Key.Enter, out _), "Enter is not remapped to field navigation or Save");

        Console.WriteLine("WPF ARROW NAVIGATION SMOKE: opening ComboBox for native-key check");
        choice.IsDropDownOpen = true;
        Check(!ArrowFieldNavigation.TryGetNextField(form, choice, Key.Down, out _), "open ComboBox keeps native arrows");
        choice.IsDropDownOpen = false;
        Console.WriteLine("WPF ARROW NAVIGATION SMOKE: opening DatePicker for native-key check");
        date.IsDropDownOpen = true;
        Check(!ArrowFieldNavigation.TryGetNextField(form, date, Key.Down, out _), "open date picker keeps native arrows");
        date.IsDropDownOpen = false;

        Check(!ArrowFieldNavigation.TryGetNextField(form, rowEditor, Key.Down, out _), "ListBox item keeps its native selection arrows");
        Check(!ArrowFieldNavigation.TryGetNextField(form, results, Key.Down, out _), "ListBox keeps its native selection arrows");
        Check(!ArrowFieldNavigation.TryGetNextField(form, history, Key.Down, out _), "DataGrid keeps its native selection arrows");

        ArrowFieldNavigation.SetIsActive(form, false);
        Check(!ArrowFieldNavigation.TryGetNextField(form, name, Key.Down, out _), "inactive form does not navigate");
        Console.WriteLine($"WPF ARROW NAVIGATION SMOKE: {_checks} PASS, 0 FAIL.");
    }
}
