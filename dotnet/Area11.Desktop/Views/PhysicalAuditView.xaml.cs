using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Area11.Core.Models;
using Area11.Desktop.ViewModels;

namespace Area11.Desktop.Views;

/// <summary>Draws each owner-defined cabinet as a real scrollable grid, never as bin pages.</summary>
public partial class PhysicalAuditView : UserControl
{
    private PhysicalAuditViewModel? _viewModel;
    private readonly List<Button> _binButtons = new();

    private sealed class BinButtonState
    {
        public BinButtonState(PhysicalAuditBin bin, Brush border) { Bin = bin; Border = border; }
        public PhysicalAuditBin Bin { get; }
        public Brush Border { get; }
    }

    public PhysicalAuditView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        Loaded += (_, _) => RebuildCabinets();
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_viewModel is not null)
        {
            _viewModel.BoardChanged -= OnBoardChanged;
            _viewModel.BinSelectionChanged -= OnBinSelectionChanged;
            _viewModel.BinDetailsRequested -= OnBinDetailsRequested;
            _viewModel.LocationEditorRequested -= OnLocationEditorRequested;
            _viewModel.RenameBinRequested -= OnRenameBinRequested;
            _viewModel.CabinetEditorRequested -= OnCabinetEditorRequested;
        }
        _viewModel = e.NewValue as PhysicalAuditViewModel;
        if (_viewModel is not null)
        {
            _viewModel.BoardChanged += OnBoardChanged;
            _viewModel.BinSelectionChanged += OnBinSelectionChanged;
            _viewModel.BinDetailsRequested += OnBinDetailsRequested;
            _viewModel.LocationEditorRequested += OnLocationEditorRequested;
            _viewModel.RenameBinRequested += OnRenameBinRequested;
            _viewModel.CabinetEditorRequested += OnCabinetEditorRequested;
        }
        RebuildCabinets();
    }

    private void OnBoardChanged() => RebuildCabinets();

    private void OnBinSelectionChanged() => ApplyBinSelection();

    private void OnBinDetailsRequested(PhysicalAuditBinStockViewModel editor)
    {
        var window = new PhysicalAuditBinStockWindow(editor) { Owner = Window.GetWindow(this) };
        if (window.ShowDialog() == true) _viewModel?.RefreshAfterBinStock(editor.Bin);
    }

    private void OnLocationEditorRequested(PhysicalAuditLocationEditorViewModel editor)
    {
        var window = new PhysicalAuditLocationEditorWindow(editor) { Owner = Window.GetWindow(this) };
        if (window.ShowDialog() == true) _viewModel?.RefreshAfterLocationEditor();
    }

    private void OnRenameBinRequested(RenameBinViewModel editor)
    {
        var window = new RenameBinWindow(editor) { Owner = Window.GetWindow(this) };
        if (window.ShowDialog() == true) _viewModel?.RefreshAfterRenameBin(editor.BinId);
    }

    private void OnCabinetEditorRequested(PhysicalAuditCabinetEditorViewModel editor)
    {
        var window = new PhysicalAuditCabinetEditorWindow(editor) { Owner = Window.GetWindow(this) };
        if (window.ShowDialog() == true)
            _viewModel?.RefreshAfterCabinetEditor(editor.SavedCabinetId);
    }

    private void RebuildCabinets()
    {
        CabinetHost.Children.Clear();
        _binButtons.Clear();
        if (_viewModel is null) return;
        foreach (var cabinet in _viewModel.Cabinets) CabinetHost.Children.Add(BuildCabinet(cabinet));
        ApplyBinSelection();
    }

    private void ApplyBinSelection()
    {
        if (_viewModel is null) return;
        foreach (var button in _binButtons)
        {
            if (button.Tag is not BinButtonState state) continue;
            var selected = _viewModel.SelectedBin is { } current && SameBin(state.Bin, current);
            button.BorderBrush = selected
                ? new SolidColorBrush(Color.FromRgb(234, 88, 12))
                : state.Border;
            button.BorderThickness = new Thickness(selected ? 2 : 1);
        }
    }

    private static bool SameBin(PhysicalAuditBin left, PhysicalAuditBin right)
    {
        if (left.Id > 0 && right.Id > 0) return left.Id == right.Id;
        return left.CabinetId == right.CabinetId && left.RowNumber == right.RowNumber
            && left.ColumnNumber == right.ColumnNumber;
    }

    private Border BuildCabinet(PhysicalAuditCabinet cabinet)
    {
        var card = new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(203, 213, 225)),
            Background = Brushes.White,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10),
            Margin = new Thickness(0, 0, 0, 12)
        };
        var stack = new StackPanel();
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var title = new TextBlock
        {
            Text = cabinet.DisplayName + " · " + cabinet.RowCount + " rows × " + cabinet.ColumnCount + " columns",
            FontSize = 15, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center
        };
        header.Children.Add(title);
        var open = new Button
        {
            Content = "Open cabinet", Command = _viewModel!.OpenCabinetCommand, CommandParameter = cabinet,
            HorizontalAlignment = HorizontalAlignment.Right, Padding = new Thickness(8, 3, 8, 3)
        };
        DockPanel.SetDock(open, Dock.Right);
        header.Children.Add(open);
        stack.Children.Add(header);

        var scroll = new ScrollViewer
        {
            Height = 360, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
        foreach (var column in cabinet.Columns) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(124) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        foreach (var row in cabinet.Rows) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        AddLabel(grid, string.Empty, 0, 0, 46, true);
        for (var columnIndex = 0; columnIndex < cabinet.Columns.Count; columnIndex++)
            AddLabel(grid, "Column " + cabinet.Columns[columnIndex].Label, 0, columnIndex + 1, 124, true);
        for (var rowIndex = 0; rowIndex < cabinet.Rows.Count; rowIndex++)
            AddLabel(grid, "Row " + cabinet.Rows[rowIndex].Label, rowIndex + 1, 0, 46, true);

        foreach (var bin in cabinet.Bins)
        {
            var rowIndex = cabinet.Rows.FindIndex(row => row.Number == bin.RowNumber);
            var columnIndex = cabinet.Columns.FindIndex(column => column.Number == bin.ColumnNumber);
            if (rowIndex < 0 || columnIndex < 0) continue;
            var button = BuildBinButton(bin);
            Grid.SetRow(button, rowIndex + 1);
            Grid.SetColumn(button, columnIndex + 1);
            grid.Children.Add(button);
        }
        grid.SizeChanged += (_, _) => ResizeGrid(grid, scroll, cabinet);
        scroll.SizeChanged += (_, _) => ResizeGrid(grid, scroll, cabinet);
        scroll.Loaded += (_, _) => ResizeGrid(grid, scroll, cabinet);
        scroll.Content = grid;
        stack.Children.Add(scroll);
        card.Child = stack;
        return card;
    }

    private static void AddLabel(Grid grid, string text, int row, int column, double width, bool header)
    {
        var border = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
            BorderThickness = new Thickness(1), Padding = new Thickness(4), MinWidth = width
        };
        border.Child = new TextBlock
        {
            Text = text, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            FontSize = 11, FontWeight = header ? FontWeights.SemiBold : FontWeights.Normal,
            TextWrapping = TextWrapping.Wrap
        };
        Grid.SetRow(border, row);
        Grid.SetColumn(border, column);
        grid.Children.Add(border);
    }

    private Button BuildBinButton(PhysicalAuditBin bin)
    {
        var colors = ColorsFor(bin);
        var content = new StackPanel { Margin = new Thickness(2) };
        content.Children.Add(new TextBlock
        {
            Text = bin.LocationLabel, FontSize = 11, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap
        });
        content.Children.Add(new TextBlock
        {
            Text = bin.ProblemSummary, FontSize = 10, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0)
        });
        content.Children.Add(new TextBlock
        {
            Text = bin.StateLabel + (bin.ProblemItemCount > 0 ? " · " + bin.ProblemItemCount + " item(s)" : string.Empty),
            FontSize = 10, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0)
        });
        // Each category keeps its own severity shade. A dark near-expiry strip must not be
        // flattened into the red of an unrelated expired item elsewhere in the same bin.
        AddIssueStrip(content, "Expired", bin.ExpiredCount, bin.ExpiredSeverity,
            Color.FromRgb(254, 226, 226), Color.FromRgb(252, 165, 165), Color.FromRgb(220, 38, 38));
        AddIssueStrip(content, "Near Expiry", bin.NearExpiryCount, bin.NearExpirySeverity,
            Color.FromRgb(255, 237, 213), Color.FromRgb(253, 186, 116), Color.FromRgb(234, 88, 12));
        AddIssueStrip(content, "Shortage", bin.ShortageCount, bin.ShortageSeverity,
            Color.FromRgb(254, 226, 226), Color.FromRgb(252, 165, 165), Color.FromRgb(220, 38, 38));
        AddIssueStrip(content, "Excess", bin.ExcessCount, bin.ExcessSeverity,
            Color.FromRgb(219, 234, 254), Color.FromRgb(147, 197, 253), Color.FromRgb(37, 99, 235));
        if (bin.PendingCount > 0)
            AddIssueStrip(content, "Pending", bin.PendingCount, PhysicalAuditSeverity.Light,
                Color.FromRgb(243, 244, 246), Color.FromRgb(229, 231, 235), Color.FromRgb(107, 114, 128));
        var model = _viewModel ?? throw new InvalidOperationException("The audit view model is not available.");
        var button = new Button
        {
            Content = content,
            ToolTip = bin.HoverSummary + " · Single-click selects; double-click opens details; right-click for Rename Bin.",
            Background = colors.Background, Foreground = colors.Foreground,
            BorderBrush = colors.Border, BorderThickness = new Thickness(1), Margin = new Thickness(3),
            Padding = new Thickness(5), MinWidth = 112, MinHeight = 82,
            HorizontalContentAlignment = System.Windows.HorizontalAlignment.Stretch,
            VerticalContentAlignment = System.Windows.VerticalAlignment.Stretch,
            Tag = new BinButtonState(bin, colors.Border)
        };
        button.Click += (_, _) => model.SelectBin(bin);
        button.MouseDoubleClick += (_, _) => model.OpenBinDetails(bin);
        _binButtons.Add(button);
        button.ContextMenu = new ContextMenu
        {
            Items =
            {
                new MenuItem
                {
                    Header = "Rename Bin", Command = model.RenameBinCommand, CommandParameter = bin,
                    IsEnabled = model.CanChangeLayout && !model.IsHistoricalDetail
                }
            }
        };
        return button;
    }

    private static void ResizeGrid(Grid grid, ScrollViewer scroll, PhysicalAuditCabinet cabinet)
    {
        if (scroll.ViewportWidth <= 0 || scroll.ViewportHeight <= 0) return;
        var columns = Math.Max(1, cabinet.Columns.Count);
        var rows = Math.Max(1, cabinet.Rows.Count);
        var width = Math.Clamp((scroll.ViewportWidth - 50) / columns, 92, 150);
        var height = Math.Clamp((scroll.ViewportHeight - 34) / rows, 72, 104);
        for (var index = 0; index < cabinet.Columns.Count; index++)
            grid.ColumnDefinitions[index + 1].Width = new GridLength(width);
        for (var index = 0; index < cabinet.Rows.Count; index++)
            grid.RowDefinitions[index + 1].Height = new GridLength(height);
    }

    private static void AddIssueStrip(StackPanel parent, string label, int count,
        PhysicalAuditSeverity severity, Color light, Color medium, Color dark)
    {
        if (count <= 0) return;
        var colors = Shade(severity, light, medium, dark);
        var strip = new Border
        {
            Background = colors.Background, BorderBrush = colors.Border, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3), Padding = new Thickness(3, 1, 3, 1), Margin = new Thickness(0, 2, 0, 0)
        };
        strip.Child = new TextBlock
        {
            Text = count + " " + label, Foreground = colors.Foreground, FontSize = 10,
            FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap
        };
        parent.Children.Add(strip);
    }

    private static (Brush Background, Brush Foreground, Brush Border) ColorsFor(PhysicalAuditBin bin)
    {
        // White always means unchecked, even when its text/strips describe a problem. Green is
        // reserved for a checked bin with no problem or pending item.
        if (!bin.Checked)
            return (Brushes.White, Brushes.Black, new SolidColorBrush(Color.FromRgb(148, 163, 184)));
        if (!bin.HasProblems && !bin.HasPending)
            return (new SolidColorBrush(Color.FromRgb(220, 252, 231)), Brushes.Black,
                new SolidColorBrush(Color.FromRgb(22, 163, 74)));
        if (!bin.HasProblems && bin.HasPending)
            return (new SolidColorBrush(Color.FromRgb(243, 244, 246)), Brushes.Black,
                new SolidColorBrush(Color.FromRgb(156, 163, 175)));
        // The outer colour gives a quick dominant issue; the strips below retain every category's
        // independent Light/Medium/Dark severity.
        if (bin.ExpiredCount > 0 || bin.ShortageCount > 0)
            return Shade(bin.ExpiredCount > 0 ? bin.ExpiredSeverity : bin.ShortageSeverity,
                Color.FromRgb(254, 226, 226), Color.FromRgb(252, 165, 165), Color.FromRgb(220, 38, 38));
        if (bin.NearExpiryCount > 0)
            return Shade(bin.NearExpirySeverity,
                Color.FromRgb(255, 237, 213), Color.FromRgb(253, 186, 116), Color.FromRgb(234, 88, 12));
        return Shade(bin.ExcessSeverity,
            Color.FromRgb(219, 234, 254), Color.FromRgb(147, 197, 253), Color.FromRgb(37, 99, 235));
    }

    private static (Brush Background, Brush Foreground, Brush Border) Shade(
        PhysicalAuditSeverity severity, Color light, Color medium, Color dark)
    {
        var color = severity == PhysicalAuditSeverity.Dark ? dark : severity == PhysicalAuditSeverity.Medium ? medium : light;
        var foreground = severity == PhysicalAuditSeverity.Dark ? Colors.White : Colors.Black;
        return (new SolidColorBrush(color), new SolidColorBrush(foreground), new SolidColorBrush(dark));
    }
}
