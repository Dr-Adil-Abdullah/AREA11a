using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace Area11.Desktop.Views;

/// <summary>
/// Up/Down field traversal for an explicitly active form. It is deliberately scoped to a form root:
/// list/grid selectors keep their own keys, expanded pickers keep their own keys, multiline text keeps
/// its caret movement, and action buttons (including Save) are never arrow-navigation targets.
/// </summary>
public static class ArrowFieldNavigation
{
    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.RegisterAttached(
        "IsActive", typeof(bool), typeof(ArrowFieldNavigation),
        new PropertyMetadata(false, OnIsActiveChanged));

    public static bool GetIsActive(DependencyObject element) =>
        (bool)element.GetValue(IsActiveProperty);

    public static void SetIsActive(DependencyObject element, bool value) =>
        element.SetValue(IsActiveProperty, value);

    private static void OnIsActiveChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is not UIElement element) return;

        if (args.OldValue is true)
            element.RemoveHandler(Keyboard.PreviewKeyDownEvent, new KeyEventHandler(OnPreviewKeyDown));

        if (args.NewValue is true)
            element.AddHandler(Keyboard.PreviewKeyDownEvent, new KeyEventHandler(OnPreviewKeyDown), handledEventsToo: true);
    }

    private static void OnPreviewKeyDown(object sender, KeyEventArgs args)
    {
        if (sender is not UIElement root || args.Handled
            || args.Key is not (Key.Up or Key.Down)
            || args.KeyboardDevice.Modifiers != ModifierKeys.None)
        {
            return;
        }

        var source = args.OriginalSource as DependencyObject
                     ?? Keyboard.FocusedElement as DependencyObject;
        if (source is null || !TryGetNextField(root, source, args.Key, out var next) || next is null)
            return;

        // Do not consume the key unless WPF actually moved focus. A rejected focus request must not
        // strand the user by swallowing the control's normal keyboard behavior. Bring the next input
        // into view too, since several approved forms keep their fields inside a ScrollViewer.
        if (!next.Focus()) return;
        next.BringIntoView();
        args.Handled = true;
    }

    /// <summary>
    /// Resolve the adjacent input field without moving focus. Kept deterministic so the Windows WPF
    /// smoke test exercises the same policy as the routed-key handler.
    /// </summary>
    public static bool TryGetNextField(UIElement root, DependencyObject source, Key key, out Control? next)
    {
        next = null;
        if (root is null || source is null || !GetIsActive(root)
            || key is not (Key.Up or Key.Down)
            || !IsWithin(source, root))
        {
            return false;
        }

        var current = FindFieldAncestor(source, root);
        if (current is null || !IsFieldControl(current) || IsMultiline(current)
            || HasOpenPicker(source, root) || IsInNativeSelector(source, root))
        {
            return false;
        }

        var fields = DescendantsAndSelf(root)
            .OfType<Control>()
            .Where(field => IsNavigableField(field, root))
            .ToList();
        var index = fields.IndexOf(current);
        if (index < 0) return false;

        var adjacentIndex = index + (key == Key.Down ? 1 : -1);
        if (adjacentIndex < 0 || adjacentIndex >= fields.Count) return false;

        next = fields[adjacentIndex];
        return true;
    }

    private static bool IsNavigableField(Control control, UIElement root)
    {
        // WPF DatePicker deliberately sets IsTabStop=false because its template has internal tab stops;
        // the composite itself is still focusable and redirects focus to its date text box.
        if (!IsFieldControl(control) || !control.Focusable
            || (!control.IsTabStop && control is not DatePicker) || !control.IsEnabled
            || !IsVisibleWithin(control, root) || IsNestedInNonFieldContainer(control, root)
            || IsMultiline(control))
        {
            return false;
        }

        if (control is ComboBox { IsDropDownOpen: true }
            || control is DatePicker { IsDropDownOpen: true })
        {
            return false;
        }

        return true;
    }

    private static bool IsFieldControl(Control control) =>
        control is TextBox or ComboBox or DatePicker or CheckBox or RadioButton or PasswordBox;

    private static bool IsMultiline(Control control) =>
        control is TextBox textBox
        && (textBox.AcceptsReturn || textBox.TextWrapping != TextWrapping.NoWrap);

    private static Control? FindFieldAncestor(DependencyObject source, UIElement root)
    {
        Control? textBox = null;
        var visited = new HashSet<DependencyObject>();

        for (var current = source; current is not null && visited.Add(current); current = GetParent(current))
        {
            // The composite control owns keyboard behavior ahead of any TextBox in its template.
            if (current is ComboBox comboBox) return comboBox;
            if (current is DatePicker datePicker) return datePicker;
            if (current is CheckBox checkBox) return checkBox;
            if (current is RadioButton radioButton) return radioButton;
            if (current is PasswordBox passwordBox) return passwordBox;
            if (current is TextBox candidate) textBox ??= candidate;
            if (ReferenceEquals(current, root)) break;
        }

        return textBox;
    }

    private static bool IsInNativeSelector(DependencyObject source, UIElement root)
    {
        var visited = new HashSet<DependencyObject>();
        for (var current = source; current is not null && visited.Add(current); current = GetParent(current))
        {
            // A closed ComboBox is a form field. An open one is checked separately so its popup can
            // keep Up/Down for choosing an item. All other selectors (ListBox, DataGrid, TabControl,
            // and similar selection surfaces) retain their native arrow behavior.
            if (current is Selector and not ComboBox) return true;
            if (ReferenceEquals(current, root)) break;
        }

        return false;
    }

    private static bool HasOpenPicker(DependencyObject source, UIElement root)
    {
        var visited = new HashSet<DependencyObject>();
        for (var current = source; current is not null && visited.Add(current); current = GetParent(current))
        {
            if (current is ComboBox { IsDropDownOpen: true }
                || current is DatePicker { IsDropDownOpen: true })
            {
                return true;
            }
            if (ReferenceEquals(current, root)) break;
        }

        return false;
    }

    private static bool IsNestedInNonFieldContainer(Control control, UIElement root)
    {
        var visited = new HashSet<DependencyObject>();
        for (var current = GetParent(control); current is not null && visited.Add(current); current = GetParent(current))
        {
            if (current is Selector and not ComboBox or ButtonBase)
                return true;
            if (current is ComboBox or DatePicker)
                return true; // Ignore template text boxes; the composite control is the field.
            if (ReferenceEquals(current, root)) break;
        }

        return false;
    }

    private static bool IsVisibleWithin(DependencyObject element, UIElement root)
    {
        var visited = new HashSet<DependencyObject>();
        for (var current = element; current is not null && visited.Add(current); current = GetParent(current))
        {
            if (current is UIElement uiElement && uiElement.Visibility != Visibility.Visible)
                return false;
            if (ReferenceEquals(current, root)) return true;
        }

        return false;
    }

    private static bool IsWithin(DependencyObject element, UIElement root)
    {
        var visited = new HashSet<DependencyObject>();
        for (var current = element; current is not null && visited.Add(current); current = GetParent(current))
        {
            if (ReferenceEquals(current, root)) return true;
        }

        return false;
    }

    private static IEnumerable<DependencyObject> DescendantsAndSelf(DependencyObject root)
    {
        var pending = new Stack<DependencyObject>();
        var visited = new HashSet<DependencyObject>();
        pending.Push(root);

        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (!visited.Add(current)) continue;
            yield return current;

            var children = GetChildren(current);
            for (var index = children.Count - 1; index >= 0; index--)
                pending.Push(children[index]);
        }
    }

    private static List<DependencyObject> GetChildren(DependencyObject parent)
    {
        var children = new List<DependencyObject>();
        var seen = new HashSet<DependencyObject>();

        void Add(object? item)
        {
            if (item is DependencyObject child && !ReferenceEquals(child, parent) && seen.Add(child))
                children.Add(child);
        }

        // Logical children preserve the form's declared order. Visual children add template-generated
        // controls such as the inputs inside CustomFieldsEditorView; duplicates are discarded below.
        try
        {
            foreach (var child in LogicalTreeHelper.GetChildren(parent)) Add(child);
        }
        catch (InvalidOperationException)
        {
            // Some framework/template nodes are visual-only and have no logical children.
        }

        if (parent is Visual or Visual3D)
        {
            try
            {
                var count = VisualTreeHelper.GetChildrenCount(parent);
                for (var index = 0; index < count; index++) Add(VisualTreeHelper.GetChild(parent, index));
            }
            catch (InvalidOperationException)
            {
                // A non-visual DependencyObject is never expected here, but keeping traversal safe is
                // preferable to losing native input if a framework template exposes one.
            }
        }

        return children;
    }

    private static DependencyObject? GetParent(DependencyObject element)
    {
        if (element is ComboBoxItem or ListBoxItem or DataGridRow)
        {
            try
            {
                if (ItemsControl.ItemsControlFromItemContainer(element) is { } itemsControl)
                    return itemsControl;
            }
            catch (InvalidOperationException)
            {
                // A container can be in the middle of disconnecting from a virtualized list.
            }
        }

        if (element is Popup { PlacementTarget: { } placementTarget })
            return placementTarget;

        if (element is FrameworkElement frameworkElement)
        {
            if (frameworkElement.Parent is { } parent) return parent;
            if (frameworkElement.TemplatedParent is { } templatedParent) return templatedParent;
        }

        if (element is FrameworkContentElement contentElement && contentElement.Parent is { } contentParent)
            return contentParent;

        if (element is ContentElement content)
        {
            try
            {
                if (ContentOperations.GetParent(content) is { } logicalContentParent) return logicalContentParent;
            }
            catch (InvalidOperationException)
            {
                // Detached document content has no logical parent.
            }
        }

        if (element is Visual or Visual3D)
        {
            try
            {
                if (VisualTreeHelper.GetParent(element) is { } visualParent) return visualParent;
            }
            catch (InvalidOperationException)
            {
                // The element is a framework node with no visual parent.
            }
        }

        return LogicalTreeHelper.GetParent(element);
    }
}
