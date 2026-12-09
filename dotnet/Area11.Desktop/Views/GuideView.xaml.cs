using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Documents;
using System.Windows.Media;
using Area11.Core.Utils;

namespace Area11.Desktop.Views;

/// <summary>Native, read-only viewer. Constructed only by an explicit Guidelines/Docs request.</summary>
public partial class GuideView : UserControl
{
    private GuideLibrary? _library;
    private GuideNavigation? _navigation;
    private readonly GuideSidebar _sidebar = new();
    private readonly Dictionary<string, TreeViewItem> _treeItems = new(StringComparer.Ordinal);
    private bool _changing;
    private bool _homePinned;
    private ContextMenu? _breadcrumbMenu;
    private IReadOnlyList<GuideTopic>? _flatReadingOrder;
    public event EventHandler? CloseRequested;

    public GuideView()
    {
        InitializeComponent();
        InitializeGuideBrushes();
        try
        {
            _library = GuideLibrary.Load(Path.Combine(AppContext.BaseDirectory, "Guide", "guide.json"));
            _navigation = new GuideNavigation(_library);
            _flatReadingOrder = GuideReadingOrder.Flatten(_library);
            MetadataText.Text = $"Docs {_library.Version} · {_library.Date} · چھ حصے؛ 96 موضوعات";
            foreach (var root in _library.Roots)
            {
                TopicTree.Items.Add(CreateBranch(root));
                var card = TopicButton(root);
                card.MinHeight = 150; // Minimum only: wrapping/large fonts may grow; landing owns scroll.
                RootGrid.Children.Add(card);
            }
            ShowHome();
        }
        catch (Exception)
        {
            MetadataText.Text = "گائیڈ کا مواد نہیں کھل سکا۔";
            StatusText.Text = "Guide/guide.json کی فائل یا اشاعت چیک کریں۔ اصل کاروباری فارم نہیں بدلا گیا۔";
            SearchBox.IsEnabled = false;
        }
    }

    // Opening a guide must not reveal its sidebar just to place keyboard focus.
    internal void FocusEntry() => Dispatcher.BeginInvoke(new Action(() => SidebarToggleButton.Focus()));

    private void OnToggleSidebar(object sender, RoutedEventArgs e)
    {
        _sidebar.Toggle();
        ApplySidebarLayout();
        if (_sidebar.IsOpen) FocusSidebar();
    }

    private void OnToggleSidebarPin(object sender, RoutedEventArgs e)
    {
        _sidebar.TogglePin();
        ApplySidebarLayout();
    }

    private void OnDismissSidebar(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        _sidebar.Close();
        ApplySidebarLayout();
    }

    private void OnGuideBodySizeChanged(object sender, SizeChangedEventArgs e) => ApplySidebarLayout();

    private void FocusSidebar()
    {
        if (SearchBox.IsEnabled) SearchBox.Focus();
        else SidebarPinButton.Focus();
    }

    private void ApplySidebarLayout()
    {
        var layout = _sidebar.Measure(GuideBody.ActualWidth, GuideBody.ActualHeight);
        var visible = layout.Mode != GuideSidebarMode.Closed;
        var overlay = layout.Mode == GuideSidebarMode.Overlay;
        // Move focus before hiding/disabling its owner. Never rebuild topics, documents or search here.
        if (!visible && SidebarPanel.IsKeyboardFocusWithin) SidebarToggleButton.Focus();
        if (overlay && MainContent.IsKeyboardFocusWithin) SidebarToggleButton.Focus();
        SidebarColumn.Width = new GridLength(layout.IsPinned ? GuideSidebar.PanelWidth : 0);
        SidebarGap.Width = new GridLength(layout.IsPinned ? GuideSidebar.Gap : 0);
        SidebarPanel.Width = layout.Width;
        Grid.SetColumnSpan(SidebarPanel, layout.IsPinned ? 1 : 3);
        SidebarPanel.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        SidebarDismissLayer.Visibility = overlay ? Visibility.Visible : Visibility.Collapsed;
        MainContent.IsEnabled = !overlay;
        // Keep the physical >> vector; state is conveyed by its accessible name/tooltip.
        _homePinned = layout.IsPinned;
        UpdateHomeColumns();
        AutomationProperties.SetName(SidebarToggleButton, visible ? "Hide guide sidebar" : "Open guide sidebar");
        SidebarToggleButton.ToolTip = visible ? "Hide guide sidebar" : "Open guide sidebar";
        SidebarPinButton.Content = _sidebar.IsPinRequested ? "Unpin" : "Pin";
        AutomationProperties.SetName(SidebarPinButton, _sidebar.IsPinRequested ? "Unpin guide sidebar" : "Pin guide sidebar");
        SidebarPinButton.ToolTip = _sidebar.IsPinRequested ? "Unpin guide sidebar" : "Pin guide sidebar";
        SidebarModeText.Text = layout.IsPinned ? "فہرست کے لیے الگ جگہ ہے۔"
            : _sidebar.IsPinRequested ? "جگہ کم ہے؛ Pin جگہ ملنے پر بحال ہوگا۔"
            : "فہرست اوپر ہے؛ پڑھنے کے لیے فہرست بند کریں۔";
    }

    private Brush GuideBrush(string key) => (Brush)FindResource(key);

    private static T Themed<T>(T element, DependencyProperty property, string key) where T : DependencyObject
    {
        if (element is FrameworkElement visual) visual.SetResourceReference(property, key);
        else if (element is FrameworkContentElement content) content.SetResourceReference(property, key);
        else throw new ArgumentException("Guide colours require a native element.", nameof(element));
        return element;
    }

    private TreeViewItem CreateBranch(GuideTopic topic)
    {
        var children = _library!.Children(topic.Id);
        var label = new TextBlock
        {
            Text = topic.Title, TextWrapping = TextWrapping.Wrap, Width = 174,
            FontWeight = topic.Parent.Length == 0 ? FontWeights.SemiBold : FontWeights.Normal,
            ToolTip = topic.Path
        };
        var item = new TreeViewItem
        {
            Header = label, Tag = topic, Style = (Style)FindResource("GuideTreeItem"),
            ItemContainerStyle = (Style)FindResource("GuideTreeItem")
        };
        AutomationProperties.SetName(item, topic.Title);
        AutomationProperties.SetHelpText(item, children.Count == 0 ? "مضمون" : $"{children.Count} ذیلی موضوعات");
        _treeItems.Add(topic.Id, item);
        foreach (var child in children) item.Items.Add(CreateBranch(child));
        return item;
    }

    public void ShowTopic(string id)
    {
        if (_library is null) return;
        var page = GuidePage.Find(_library, id);
        if (page is null)
        {
            ShowHome();
            StatusText.Text = "اس جگہ کا موضوع نہیں ملا؛ چھ حصوں کی فہرست سے منتخب کریں۔";
            return;
        }
        var topic = page.Topic;
        _navigation!.TryOpen(id);
        Landing.Visibility = Visibility.Collapsed;
        DirectoryPanel.Visibility = page.IsDirectory ? Visibility.Visible : Visibility.Collapsed;
        ArticlePanel.Visibility = page.IsDirectory ? Visibility.Collapsed : Visibility.Visible;
        ShowBreadcrumbs(topic);
        SelectBranch(topic);
        Reader.Document = new FlowDocument();
        ChildPanel.Children.Clear();
        DirectoryBody.Children.Clear();
        DirectoryRelated.Children.Clear();
        DirectoryIntroduction.IsExpanded = false;

        if (page.IsDirectory)
        {
            DirectoryPanel.ScrollToTop();
            DirectoryTitle.Text = topic.Title;
            DirectorySummary.Text = topic.Blocks.FirstOrDefault()?.Text ?? string.Empty;
            ChildrenTitle.Text = $"اس حصے کے موضوعات  ·  {page.Children.Count}";
            var number = 0;
            foreach (var child in page.Children) ChildPanel.Children.Add(DirectoryButton(child, ++number));
            // Lazy UI construction only: the full JSON was already read when the guide opened.
            DirectoryIntroduction.Tag = page;
            if (CreateRelatedLinks(topic, page.Children) is { } related) DirectoryRelated.Children.Add(related);
        }
        else
        {
            DirectoryIntroduction.Tag = null;
            Reader.Document = BuildArticle(page);
        }
        UpdateReadingNav();
    }

    private Button DirectoryButton(GuideTopic topic, int number)
    {
        var children = _library!.Children(topic.Id);
        var text = new TextBlock
        {
            Text = $"{number:00}  {topic.Title}" + (children.Count > 0 ? $"  ·  {children.Count} ذیلی موضوعات" : string.Empty),
            TextWrapping = TextWrapping.Wrap, FontSize = 16
        };
        var button = new Button
        {
            Content = text, Style = (Style)FindResource("GuideCardButton"),
            Padding = new Thickness(10), Margin = new Thickness(0, 3, 0, 3), MinHeight = 44,
            ToolTip = topic.Path
        };
        AutomationProperties.SetName(button, topic.Title);
        button.Click += (_, _) => ShowTopic(topic.Id);
        return button;
    }

    private StackPanel? CreateRelatedLinks(GuideTopic topic, IReadOnlyList<GuideTopic> children)
    {
        var links = topic.Links.Select(link => _library!.Find(link)).OfType<GuideTopic>()
            .Where(link => link.Id != topic.Parent && children.All(child => child.Id != link.Id)).DistinctBy(link => link.Id).ToArray();
        if (links.Length == 0) return null;
        var section = new StackPanel { Margin = new Thickness(0, 16, 0, 0) };
        section.Children.Add(Themed(new TextBlock { Text = "بھی دیکھیں", FontSize = 14 }, TextBlock.ForegroundProperty, "MutedBrush"));
        var panel = new WrapPanel();
        foreach (var linked in links) panel.Children.Add(NavigationButton(linked.Title, () => ShowTopic(linked.Id)));
        section.Children.Add(panel);
        return section;
    }

    private FlowDocument BuildArticle(GuidePage page)
    {
        var topic = page.Topic;
        var document = new FlowDocument
        {
            FlowDirection = FlowDirection.RightToLeft, FontFamily = new FontFamily("Segoe UI"),
            FontSize = 17, LineHeight = 30, PagePadding = new Thickness(6, 4, 6, 16)
        };
        document.SetResourceReference(FlowDocument.BackgroundProperty, "SurfaceBrush");
        document.SetResourceReference(FlowDocument.ForegroundProperty, "TextBrush");
        var headingTargets = new Dictionary<int, Paragraph>();
        for (var blockIndex = 0; blockIndex < topic.Blocks.Count; blockIndex++)
        {
            var block = topic.Blocks[blockIndex];
            if (block.Kind == "table")
            {
                var table = new Table { CellSpacing = 0, Margin = new Thickness(0, 8, 0, 18), FontSize = 15 };
                var group = new TableRowGroup();
                var index = 0;
                foreach (var cells in block.Rows)
                {
                    var row = new TableRow
                    {
                        FontWeight = index == 0 ? FontWeights.SemiBold : FontWeights.Normal
                    };
                    row.SetResourceReference(TextElement.BackgroundProperty, index == 0 ? "BrandSoftBrush" : index % 2 == 0 ? "CanvasBrush" : "SurfaceBrush");
                    foreach (var text in cells)
                        row.Cells.Add(Themed(new TableCell(new Paragraph(new Run(text)) { Margin = new Thickness(0) })
                        {
                            Padding = new Thickness(10, 7, 10, 7), BorderThickness = new Thickness(0.5)
                        }, TableCell.BorderBrushProperty, "LineBrush"));
                    group.Rows.Add(row);
                    index++;
                }
                table.RowGroups.Add(group);
                document.Blocks.Add(table);
            }
            else
            {
                var paragraph = new Paragraph(new Run(block.Kind == "item" && !char.IsDigit(block.Text.FirstOrDefault()) ? "• " + block.Text : block.Text))
                {
                    FontSize = block.Kind == "heading" ? 20 : 17,
                    FontWeight = block.Kind == "heading" ? FontWeights.SemiBold : FontWeights.Normal,
                    Margin = block.Kind == "heading" ? new Thickness(0, 20, 0, 7) : new Thickness(0, 0, 0, 10)
                };
                paragraph.SetResourceReference(TextElement.ForegroundProperty, block.Kind == "heading" ? "BrandDarkBrush" : "TextBrush");
                document.Blocks.Add(paragraph);
                if (block.Kind == "heading") headingTargets.Add(blockIndex, paragraph);
            }
        }
        if (page.Headings.Count > 0)
        {
            var outline = new StackPanel();
            outline.Children.Add(new TextBlock { Text = "اس مضمون میں", FontSize = 16, FontWeight = FontWeights.SemiBold });
            var headingLinks = new WrapPanel();
            foreach (var heading in page.Headings)
            {
                var target = headingTargets[heading.BlockIndex];
                headingLinks.Children.Add(NavigationButton(heading.Title, () =>
                {
                    Reader.Focus();
                    target.BringIntoView();
                }));
            }
            outline.Children.Add(headingLinks);
            document.Blocks.InsertBefore(document.Blocks.FirstBlock!, new BlockUIContainer(outline));
        }
        if (CreateRelatedLinks(topic, page.Children) is { } related) document.Blocks.Add(new BlockUIContainer(related));
        var labels = GuideTrail.Labels(topic);
        if (document.Blocks.FirstBlock is null) document.Blocks.Add(new Paragraph());
        document.Blocks.InsertBefore(document.Blocks.FirstBlock!, new Paragraph(new Run(labels.Urdu))
        {
            FontSize = 25, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 14)
        });
        if (labels.English.Length > 0)
            document.Blocks.InsertBefore(document.Blocks.FirstBlock!, new Paragraph(new Run(labels.English))
            {
                FlowDirection = FlowDirection.LeftToRight, TextAlignment = TextAlignment.Left,
                FontSize = 24, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6)
            });
        return document;
    }

    private void OnDirectoryIntroductionExpanded(object sender, RoutedEventArgs e)
    {
        if (DirectoryIntroduction.Tag is not GuidePage page || DirectoryBody.Children.Count > 0) return;
        foreach (var block in page.Topic.Blocks)
        {
            if (block.Kind == "table")
            {
                var table = new Grid { Margin = new Thickness(0, 8, 0, 14) };
                var columns = block.Rows.Count == 0 ? 0 : block.Rows.Max(row => row.Count);
                for (var column = 0; column < columns; column++) table.ColumnDefinitions.Add(new ColumnDefinition());
                for (var row = 0; row < block.Rows.Count; row++)
                {
                    table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    for (var column = 0; column < block.Rows[row].Count; column++)
                    {
                        var cell = new Border
                        {
                            BorderThickness = new Thickness(0.5), Padding = new Thickness(8),
                            Child = new TextBlock { Text = block.Rows[row][column], TextWrapping = TextWrapping.Wrap, FontSize = 15 }
                        };
                        cell.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
                        cell.SetResourceReference(Border.BackgroundProperty, row == 0 ? "BrandSoftBrush" : "SurfaceBrush");
                        Grid.SetRow(cell, row); Grid.SetColumn(cell, column); table.Children.Add(cell);
                    }
                }
                DirectoryBody.Children.Add(table);
            }
            else DirectoryBody.Children.Add(Themed(new TextBlock
            {
                Text = block.Kind == "item" && !char.IsDigit(block.Text.FirstOrDefault()) ? "• " + block.Text : block.Text,
                TextWrapping = TextWrapping.Wrap, FontSize = block.Kind == "heading" ? 20 : 17,
                FontWeight = block.Kind == "heading" ? FontWeights.SemiBold : FontWeights.Normal,
                Margin = new Thickness(0, 4, 0, 8)
            }, TextBlock.ForegroundProperty, block.Kind == "heading" ? "BrandDarkBrush" : "TextBrush"));
        }
    }

    private void SelectBranch(GuideTopic topic)
    {
        // Also used by cards, breadcrumbs, search results and contextual Docs. Suppress recursive selection events.
        var wasChanging = _changing;
        _changing = true;
        try
        {
            for (GuideTopic? ancestor = topic; ancestor is not null; ancestor = _library!.Find(ancestor.Parent))
                if (_treeItems.TryGetValue(ancestor.Id, out var branch) && branch.HasItems) branch.IsExpanded = true;
            if (_treeItems.TryGetValue(topic.Id, out var selected))
            {
                selected.IsSelected = true;
                if (TopicTree.IsVisible) selected.BringIntoView();
            }
        }
        finally { _changing = wasChanging; }
    }

    private Button NavigationButton(string title, Action navigate)
    {
        var button = new Button
        {
            Content = new TextBlock { Text = title, TextWrapping = TextWrapping.Wrap },
            Style = (Style)FindResource("GuideLinkButton"), FontSize = 15,
            Padding = new Thickness(9, 5, 9, 5), Margin = new Thickness(2)
        };
        AutomationProperties.SetName(button, title);
        button.Click += (_, _) => navigate();
        return button;
    }

    private void OnBreadcrumbSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.WidthChanged && _navigation?.Current is { } topic) ShowBreadcrumbs(topic);
    }

    // Decision 6: previous/next along the authored reading order. Structural Back remains untouched.
    private void UpdateReadingNav()
    {
        var current = _navigation?.Current;
        if (_library is null || _flatReadingOrder is null || current is null)
        {
            ApplyReadingNeighbour(PrevTopicButton, PrevTopicTitle, null, "پچھلا", "پہلے کوئی موضوع منتخب کریں");
            ApplyReadingNeighbour(NextTopicButton, NextTopicTitle, null, "اگلا", "پہلے کوئی موضوع منتخب کریں");
            return;
        }
        var flat = _flatReadingOrder;
        var (_, previous, next) = GuideReadingOrder.Neighbours(_library, current.Id);
        ApplyReadingNeighbour(PrevTopicButton, PrevTopicTitle, previous >= 0 ? flat[previous] : null, "پچھلا", "یہ پہلا موضوع ہے");
        ApplyReadingNeighbour(NextTopicButton, NextTopicTitle, next >= 0 ? flat[next] : null, "اگلا", "یہ آخری موضوع ہے");
    }

    private void ApplyReadingNeighbour(Button button, TextBlock title, GuideTopic? neighbour, string label, string emptyHint)
    {
        button.IsEnabled = neighbour is not null;
        title.Text = neighbour?.Title ?? emptyHint;
        button.ToolTip = neighbour is null ? emptyHint : label + " موضوع: " + neighbour.Title;
        AutomationProperties.SetName(button, neighbour is null
            ? label + " موضوع — " + emptyHint
            : label + " موضوع: " + neighbour.Title);
    }

    private void OnPreviousTopic(object sender, RoutedEventArgs e) => GoToReadingNeighbour(-1);
    private void OnNextTopic(object sender, RoutedEventArgs e) => GoToReadingNeighbour(+1);

    private void GoToReadingNeighbour(int step)
    {
        var flat = _flatReadingOrder;
        var current = _navigation?.Current;
        if (flat is null || current is null) return;
        var index = -1;
        for (var i = 0; i < flat.Count; i++)
            if (string.Equals(flat[i].Id, current.Id, StringComparison.Ordinal)) { index = i; break; }
        var target = index < 0 ? -1 : index + step;
        if (target < 0 || target >= flat.Count) return;
        ShowTopic(flat[target].Id);
        var invoked = step < 0 ? PrevTopicButton : NextTopicButton;
        var fallback = step < 0 ? NextTopicButton : PrevTopicButton;
        if (invoked.IsEnabled) invoked.Focus(); else if (fallback.IsEnabled) fallback.Focus(); else Reader.Focus();
    }

    private void CopyToClipboard(string text, string success)
    {
        try { Clipboard.SetText(text); StatusText.Text = success; }
        catch (Exception) { StatusText.Text = "کاپی نہیں ہو سکی؛ دوبارہ کوشش کریں۔"; }
    }

    private void ShowBreadcrumbs(GuideTopic topic)
    {
        var focused = (Keyboard.FocusedElement as Button)?.Tag as string;
        var hadFocus = BreadcrumbPanel.IsKeyboardFocusWithin;
        if (_breadcrumbMenu is not null) _breadcrumbMenu.IsOpen = false;
        _breadcrumbMenu = null;
        BreadcrumbPanel.Children.Clear();
        var trail = GuideTrail.Ancestors(_library!, topic);
        var width = Math.Max(1, MainContent.ActualWidth);
        var chipWidth = Math.Max(1, width / 2 - 8); // Includes room for margins: at least two chips per row.
        var buttons = trail.Select(ancestor => BreadcrumbButton(ancestor, chipWidth, ancestor.Id == topic.Id)).ToArray();
        var more = NavigationButton("مزید راستہ…", () => { });
        more.FlowDirection = FlowDirection.RightToLeft;
        more.MaxWidth = chipWidth;
        more.Measure(new Size(width, double.PositiveInfinity));
        foreach (var button in buttons) button.Measure(new Size(width, double.PositiveInfinity));
        var fit = GuideTrail.Fit(width, buttons.Select(button => button.DesiredSize.Width).ToArray(), more.DesiredSize.Width);
        if (fit.Hidden.Count > 0)
        {
            var menu = new ContextMenu { FlowDirection = FlowDirection.RightToLeft };
            _breadcrumbMenu = menu;
            foreach (var index in fit.Hidden)
            {
                var ancestor = trail[index];
                var item = new MenuItem { Header = ancestor.Title };
                item.Click += (_, _) => { ShowTopic(ancestor.Id); BackButton.Focus(); };
                menu.Items.Add(item);
            }
            more.Click += (_, _) => { menu.PlacementTarget = more; menu.IsOpen = true; };
        }
        var addedMore = false;
        foreach (var index in fit.Visible)
        {
            BreadcrumbPanel.Children.Add(buttons[index]);
            if (!addedMore && fit.Hidden.Count > 0)
            {
                BreadcrumbPanel.Children.Add(more);
                addedMore = true;
            }
        }
        if (hadFocus)
        {
            var target = buttons.FirstOrDefault(button => button.Tag as string == focused && BreadcrumbPanel.Children.Contains(button));
            (target ?? (fit.Hidden.Count > 0 ? more : buttons.Last())).Focus();
        }
    }

    private Button BreadcrumbButton(GuideTopic topic, double maximumWidth, bool current)
    {
        var labels = GuideTrail.Labels(topic);
        var content = new StackPanel();
        if (labels.English.Length > 0) content.Children.Add(new TextBlock
        {
            Text = labels.English, FlowDirection = FlowDirection.LeftToRight, TextAlignment = TextAlignment.Left,
            FontSize = 14, TextWrapping = TextWrapping.Wrap
        });
        content.Children.Add(new TextBlock
        {
            Text = labels.Urdu, FlowDirection = FlowDirection.RightToLeft, TextAlignment = TextAlignment.Right,
            FontSize = 15, TextWrapping = TextWrapping.Wrap
        });
        var button = new Button
        {
            Content = content, Tag = topic.Id, MaxWidth = maximumWidth,
            Style = (Style)FindResource("GuideCardButton"), Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(2),
            FontWeight = current ? FontWeights.SemiBold : FontWeights.Normal, ToolTip = topic.Path
        };
        if (current)
        {
            button.SetResourceReference(Control.BackgroundProperty, "BrandSoftBrush");
            button.SetResourceReference(Control.BorderBrushProperty, "BrandDarkBrush");
        }
        AutomationProperties.SetName(button, topic.Title + (current ? " — موجودہ موضوع" : " — یہاں جائیں"));
        button.Click += (_, _) => { ShowTopic(topic.Id); BackButton.Focus(); };
        // Decision 7: separate context menu with keyboard access; left-click keeps its route.
        var menu = new ContextMenu { FlowDirection = FlowDirection.RightToLeft, Placement = PlacementMode.Bottom };
        var jump = new MenuItem { Header = "یہاں جائیں" };
        jump.Click += (_, _) => { ShowTopic(topic.Id); BackButton.Focus(); };
        var copyTitle = new MenuItem { Header = "عنوان کاپی کریں" };
        copyTitle.Click += (_, _) => CopyToClipboard(topic.Title, "عنوان کاپی ہو گیا۔");
        var copyPath = new MenuItem { Header = "راستہ (path) کاپی کریں" };
        copyPath.Click += (_, _) => CopyToClipboard(topic.Path, "راستہ کاپی ہو گیا۔");
        AutomationProperties.SetName(jump, "منتخب موضوع پر جائیں");
        AutomationProperties.SetName(copyTitle, "موضوع کا عنوان کاپی کریں");
        AutomationProperties.SetName(copyPath, "موضوع کا راستہ کاپی کریں");
        menu.Items.Add(jump);
        menu.Items.Add(copyTitle);
        menu.Items.Add(copyPath);
        button.ContextMenu = menu;
        // Native equivalents: Shift+F10 or the Application key opens the context menu.
        button.PreviewKeyDown += (_, args) =>
        {
            if ((args.Key == Key.F10 && Keyboard.Modifiers == ModifierKeys.Shift) || args.Key == Key.Apps)
            {
                args.Handled = true;
                menu.PlacementTarget = button;
                menu.IsOpen = true;
            }
        };
        return button;
    }

    private Button TopicButton(GuideTopic topic)
    {
        var card = GuideHomeCards.Describe(topic.Id);
        var content = new StackPanel { FlowDirection = FlowDirection.RightToLeft };
        var heading = new Grid { FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(0, 0, 0, 12) };
        heading.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        heading.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        heading.Children.Add(new TextBlock
        {
            Text = card.English, FlowDirection = FlowDirection.LeftToRight, TextAlignment = TextAlignment.Left,
            TextWrapping = TextWrapping.Wrap, FontSize = 21, FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 16, 0)
        });
        var icon = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(HomeIcon(card.Icon)), Width = 26, Height = 26, Stretch = Stretch.Uniform,
            StrokeThickness = 1.6, StrokeLineJoin = PenLineJoin.Round,
            VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false
        };
        icon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "BrandDarkBrush");
        Grid.SetColumn(icon, 1);
        heading.Children.Add(icon);
        content.Children.Add(heading);
        content.Children.Add(new TextBlock
        {
            Text = card.Urdu, FlowDirection = FlowDirection.RightToLeft, TextAlignment = TextAlignment.Right,
            TextWrapping = TextWrapping.Wrap, FontSize = 21, Margin = new Thickness(0, 0, 0, 8)
        });
        content.Children.Add(Themed(new TextBlock
        {
            Text = card.Purpose, FlowDirection = FlowDirection.RightToLeft, TextAlignment = TextAlignment.Right,
            TextWrapping = TextWrapping.Wrap, FontSize = 15
        }, TextBlock.ForegroundProperty, "MutedBrush"));
        var button = new Button { Content = content, Style = (Style)FindResource("GuideCardButton"), ToolTip = topic.Path };
        AutomationProperties.SetName(button, card.English + "، " + card.Urdu);
        AutomationProperties.SetHelpText(button, card.Purpose);
        button.Click += (_, _) => ShowTopic(topic.Id);
        return button;
    }

    // One local vector family; no platform emoji/font dependency or downloaded assets.
    private static string HomeIcon(string icon) => icon switch
    {
        "receipt" => "M 5,2 L 21,2 L 21,25 L 17,22 L 13,25 L 9,22 L 5,25 Z M 9,8 L 17,8 M 9,13 L 17,13",
        "box" => "M 3,4 L 23,4 L 23,24 L 3,24 Z M 3,10 L 23,10 M 13,4 L 13,24",
        "people" => "M 17,7 A 4,4 0 1 1 9,7 A 4,4 0 1 1 17,7 M 4,25 L 5,18 Q 13,11 21,18 L 22,25",
        "wallet" => "M 3,8 L 20,3 L 23,8 M 3,8 L 24,8 L 24,24 L 3,24 Z M 24,13 L 17,13 L 17,19 L 24,19",
        "sliders" => "M 2,6 L 26,6 M 2,14 L 26,14 M 2,22 L 26,22 M 8,3 L 8,9 M 19,11 L 19,17 M 11,19 L 11,25",
        _ => "M 2,3 Q 8,1 14,5 Q 20,1 26,3 L 26,25 Q 20,23 14,27 Q 8,23 2,25 Z M 14,5 L 14,27"
    };

    private void OnRootGridSizeChanged(object sender, SizeChangedEventArgs e) => UpdateHomeColumns();

    private void UpdateHomeColumns()
    {
        if (RootGrid.Children.Count == 0 || RootGrid.ActualWidth <= 0) return;
        // Measure actual native text/icon/padding at the current font/DPI, not a guessed card width.
        // Infinite width asks each wrapping label for its natural one-line desired width.
        var measuredCardWidth = 0.0;
        foreach (UIElement child in RootGrid.Children)
        {
            child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            measuredCardWidth = Math.Max(measuredCardWidth, child.DesiredSize.Width);
        }
        var availableColumns = GuideHomeCards.ColumnsFor(RootGrid.ActualWidth, measuredCardWidth, _homePinned);
        RootGrid.Columns = _preferences.Columns == 2 ? Math.Min(availableColumns, 2) : availableColumns;
        UpdateGuideMeasurements();
    }

    private void ShowHome()
    {
        if (_library is null) return;
        _navigation?.Reset();
        _changing = true;
        try
        {
            SearchBox.Clear();
            SearchResults.ItemsSource = null;
            SearchResults.Visibility = Visibility.Collapsed;
            TopicTree.Visibility = Visibility.Visible;
            foreach (var branch in _treeItems.Values) { branch.IsSelected = false; branch.IsExpanded = false; }
        }
        finally { _changing = false; }
        Reader.Document = new FlowDocument();
        ChildPanel.Children.Clear();
        DirectoryBody.Children.Clear();
        DirectoryRelated.Children.Clear();
        DirectoryIntroduction.Tag = null;
        DirectoryIntroduction.IsExpanded = false;
        BreadcrumbPanel.Children.Clear();
        ArticlePanel.Visibility = Visibility.Collapsed;
        DirectoryPanel.Visibility = Visibility.Collapsed;
        Landing.Visibility = Visibility.Visible;
        Landing.ScrollToTop();
        StatusText.Text = "حصہ منتخب کریں؛ تیر سے اس کی ذیلی فہرست کھولیں۔";
        UpdateReadingNav();
    }

    private void GoBack()
    {
        if (_navigation is null || !_navigation.TryGoBack())
        {
            CloseRequested?.Invoke(this, EventArgs.Empty);
            return;
        }
        if (_navigation.Current is { } parent) ShowTopic(parent.Id);
        else ShowHome();
        BackButton.Focus();
    }

    private void OnHome(object sender, RoutedEventArgs e)
    {
        ShowHome();
        HomeButton.Focus();
    }

    private void OnBack(object sender, RoutedEventArgs e) => GoBack();
    private void OnClose(object sender, RoutedEventArgs e) => CloseRequested?.Invoke(this, EventArgs.Empty);

    private void OnGuideKeyDown(object sender, KeyEventArgs e)
    {
        if (!e.Handled && e.Key == Key.K && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            if (!e.IsRepeat) OpenGuideSearch();
            return;
        }
        if (e.Handled || Keyboard.Modifiers != ModifierKeys.None) return;
        // Backspace edits text normally; Escape always means structural Back, never direct Close.
        var editing = Keyboard.FocusedElement is TextBoxBase || Keyboard.FocusedElement is PasswordBox;
        if (e.Key != Key.Escape && (e.Key != Key.Back || editing)) return;
        e.Handled = true;
        // Holding a key must not race through several levels and unexpectedly close the guide.
        if (!e.IsRepeat) GoBack();
    }
    private void OnClearSearch(object sender, RoutedEventArgs e) { SearchBox.Clear(); SearchBox.Focus(); }
    private void OnSearch(object sender, TextChangedEventArgs e)
    {
        if (_changing || _library is null) return;
        var searching = !string.IsNullOrWhiteSpace(SearchBox.Text);
        _changing = true;
        try
        {
            SearchResults.ItemsSource = searching ? _library.Search(SearchBox.Text) : null;
            SearchResults.SelectedItem = null;
            SearchResults.Visibility = searching ? Visibility.Visible : Visibility.Collapsed;
            TopicTree.Visibility = searching ? Visibility.Collapsed : Visibility.Visible;
        }
        finally { _changing = false; }
        StatusText.Text = searching
            ? $"{SearchResults.Items.Count} نتائج؛ فہرست واپس دیکھنے کیلئے تلاش صاف کریں۔"
            : "حصہ منتخب کریں؛ تیر سے اس کی ذیلی فہرست کھولیں۔";
    }
    private void OnTreeSelection(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (!_changing && e.NewValue is TreeViewItem { Tag: GuideTopic topic }) ShowTopic(topic.Id);
    }
    private void OnSearchSelection(object sender, SelectionChangedEventArgs e)
    {
        if (!_changing && SearchResults.SelectedItem is GuideTopic topic) ShowTopic(topic.Id);
    }
}
