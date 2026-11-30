#!/usr/bin/env python3
"""Step3 in-memory source regressions. NOT compiler, WPF input, focus, or live sizing proof."""
from check_guide_sidebar import sidebar_contract, sources


def run():
    paths = sources(); raw = [p.read_bytes() for p in paths]; text = [b.decode() for b in raw]
    sidebar_contract(*text)
    mutations = [
        (0, 'private readonly GuideSidebar _sidebar = new();', 'private static readonly GuideSidebar _sidebar = new();'),
        (1, 'public bool IsOpen { get; private set; }', 'public bool IsOpen { get; private set; } = true;'),
        (1, 'IsPinRequested = false;', 'IsPinRequested = true;'),
        (1, 'if (IsOpen) Close();', 'if (IsOpen) TogglePin();'),
        (1, 'if (IsOpen) IsPinRequested = !IsPinRequested;', 'IsPinRequested = !IsPinRequested;'),
        (1, 'PanelWidth = 260;', 'PanelWidth = 270;'),
        (1, 'Gap = 16;', 'Gap = 0;'),
        (1, 'double.IsFinite(width)', 'true'),
        (1, 'double.IsFinite(height)', 'true'),
        (1, 'Math.Min(PanelWidth, width)', 'PanelWidth'),
        (1, 'width >= PanelWidth + Gap + MinimumContentWidth', 'width >= PanelWidth'),
        (1, '&& height >= MinimumBodyHeight', ''),
        (1, 'IsPinned ? Width + GuideSidebar.Gap : 0', 'Width + GuideSidebar.Gap'),
        (1, '        width = double.IsFinite(width)', '        IsPinRequested = false;\n        width = double.IsFinite(width)'),
        (2, 'SizeChanged="OnGuideBodySizeChanged"', ''),
        (2, 'x:Name="SidebarColumn" Width="0"', 'x:Name="SidebarColumn" Width="260"'),
        (2, 'x:Name="SidebarGap" Width="0"', 'x:Name="SidebarGap" Width="16"'),
        (2, 'x:Name="SidebarPanel" Grid.ColumnSpan="3" Panel.ZIndex="20" Visibility="Collapsed"', 'x:Name="SidebarPanel" Grid.ColumnSpan="3" Panel.ZIndex="20" Visibility="Visible"'),
        (2, 'Panel.ZIndex="20"', 'Panel.ZIndex="1"'),
        (2, 'MouseLeftButtonDown="OnDismissSidebar"', ''),
        (2, 'Click="OnToggleSidebarPin"', 'Click="OnClose"'),
        (2, 'Style="{StaticResource GuideSidebarButton}"', 'Style="{StaticResource GuideLinkButton}"'),
        (2, 'x:Name="SidebarFocusStroke" BorderThickness="3"', 'x:Name="SidebarFocusStroke" BorderThickness="1"'),
        (2, 'x:Name="RootGrid" Columns="2"', 'x:Name="RootGrid" Columns="3"'),
        (0, '_sidebar.Measure(GuideBody.ActualWidth, GuideBody.ActualHeight)', '_sidebar.Measure(ActualWidth, ActualHeight)'),
        (0, 'SidebarColumn.Width = new GridLength(layout.IsPinned ? GuideSidebar.PanelWidth : 0);', 'SidebarColumn.Width = new GridLength(GuideSidebar.PanelWidth);'),
        (0, 'SidebarGap.Width = new GridLength(layout.IsPinned ? GuideSidebar.Gap : 0);', 'SidebarGap.Width = new GridLength(GuideSidebar.Gap);'),
        (0, 'Grid.SetColumnSpan(SidebarPanel, layout.IsPinned ? 1 : 3);', 'Grid.SetColumnSpan(SidebarPanel, 1);'),
        (0, 'SidebarPanel.Width = layout.Width;', 'SidebarPanel.Width = 260;'),
        (0, 'MainContent.IsEnabled = !overlay;', ''),
        (0, 'if (!visible && SidebarPanel.IsKeyboardFocusWithin) SidebarToggleButton.Focus();', ''),
        (0, 'if (overlay && MainContent.IsKeyboardFocusWithin) SidebarToggleButton.Focus();', ''),
        (0, 'SidebarPinButton.Content = _sidebar.IsPinRequested ? "Unpin" : "Pin";', 'SidebarPinButton.Content = "Pin";'),
        (0, '        var layout = _sidebar.Measure', '        ShowHome();\n        var layout = _sidebar.Measure'),
        (0, 'internal void FocusEntry() => Dispatcher.BeginInvoke(new Action(() => SidebarToggleButton.Focus()));', 'internal void FocusEntry() => Dispatcher.BeginInvoke(new Action(() => SearchBox.Focus()));'),
        (0, 'if (_sidebar.IsOpen) FocusSidebar();', ''),
        (0, '        _sidebar.Close();\n        ApplySidebarLayout();', '        OnClose(sender, e);\n        ApplySidebarLayout();'),
        (3, 'guide.FocusEntry();', 'guide.FocusSearch();'),
        (4, 'Loaded += (_, _) => ContentGuide.FocusEntry();', ''),
        (0, '        var topic = page.Topic;\n', '        var topic = page.Topic;\n        _sidebar.Close();\n'),
        (2, 'HorizontalAlignment="Left" FlowDirection="RightToLeft"', 'HorizontalAlignment="Right" FlowDirection="RightToLeft"'),
        (2, 'x:Name="GuideBody" FlowDirection="LeftToRight"', 'x:Name="GuideBody" FlowDirection="RightToLeft"'),
    ]
    for index, old, new in mutations:
        changed = text.copy(); assert old in changed[index], old
        changed[index] = changed[index].replace(old, new, 1)
        try:
            sidebar_contract(*changed)
        except AssertionError:
            print('REJECT', old)
        else:
            raise AssertionError('Survived: ' + old)
    assert raw == [p.read_bytes() for p in paths]
    print(f'PASS: {len(mutations)} in-memory mutations rejected; NOT .NET/WPF/layout/focus proof.')


if __name__ == '__main__':
    run()
