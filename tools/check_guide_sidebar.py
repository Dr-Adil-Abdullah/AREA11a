#!/usr/bin/env python3
"""Bounded Step3 sidebar source/XML contract. NOT WPF/compiler/measurement/focus proof."""
from pathlib import Path
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
VIEWS = ROOT / 'dotnet/Area11.Desktop/Views'
NAME = '{http://schemas.microsoft.com/winfx/2006/xaml}Name'


def sidebar_contract(code, model, xaml, shell, window):
    checks = 0
    def need(value, message):
        nonlocal checks
        assert value, message
        checks += 1
    tree = ET.fromstring(xaml)
    named = {n.get(NAME): n for n in tree.iter() if n.get(NAME)}
    parents = {child: parent for parent in tree.iter() for child in parent}
    need('private readonly GuideSidebar _sidebar = new();' in code, 'new per-view state, not saved/global sidebar')
    need('public bool IsOpen { get; private set; }\n' in model and 'public bool IsPinRequested { get; private set; }\n' in model, 'closed/unpinned CLR defaults')
    need('IsOpen = false;' in model and 'IsPinRequested = false;' in model, 'hide clears open and pin intent')
    need('if (IsOpen) Close();' in model and 'else IsOpen = true;' in model, 'arrow toggles overlay/closed')
    need('if (IsOpen) IsPinRequested = !IsPinRequested;' in model, 'pin cannot open closed panel')
    need('PanelWidth = 260;' in model and 'Gap = 16;' in model and 'MinimumContentWidth = 544;' in model and 'MinimumBodyHeight = 240;' in model, 'documented initial pin budgets')
    need('double.IsFinite(width)' in model and 'Math.Max(0, width)' in model and 'Math.Min(PanelWidth, width)' in model, 'invalid/tiny width safe')
    need('double.IsFinite(height)' in model and 'Math.Max(0, height)' in model, 'invalid height safe')
    need('IsPinRequested && width >= PanelWidth + Gap + MinimumContentWidth && height >= MinimumBodyHeight' in model, 'effective pin requires both available dimensions')
    need('pinned ? GuideSidebarMode.Pinned : GuideSidebarMode.Overlay' in model and 'IsPinned ? Width + GuideSidebar.Gap : 0' in model, 'overlay reserves zero space')
    measure = model.split('public GuideSidebarLayout Measure(', 1)[1]
    need('IsPinRequested =' not in measure and 'IsOpen =' not in measure, 'measurement does not overwrite user intent')
    need(not any(token in model for token in ('System.IO', 'File.', 'Services.', 'static bool', 'GuideNavigation')), 'pure UI state without shop/persistence/navigation access')
    need(named['GuideBody'].get('SizeChanged') == 'OnGuideBodySizeChanged' and named['GuideBody'].get('ClipToBounds') == 'True', 'live constrained body dimensions')
    need(named['SidebarColumn'].get('Width') == '0' and named['SidebarGap'].get('Width') == '0', 'closed initial zero reservation')
    need(named['SidebarPanel'].get('Visibility') == 'Collapsed' and named['SidebarPanel'].get('HorizontalAlignment') == 'Left', 'initially hidden physical-left sidebar')
    need(named['GuideBody'].get('FlowDirection') == 'LeftToRight' and named['MainContent'].get('FlowDirection') == named['SidebarPanel'].get('FlowDirection') == 'RightToLeft', 'physical LTR columns with RTL reading islands')
    need(parents[named['SidebarPanel']] is named['GuideBody'] and parents[named['MainContent']] is named['GuideBody'], 'overlay and main share same host')
    need(named['SidebarDismissLayer'].get('Grid.ColumnSpan') == named['SidebarPanel'].get('Grid.ColumnSpan') == '3', 'overlay spans without changing main column')
    need(int(named['SidebarPanel'].get('Panel.ZIndex')) > int(named['SidebarDismissLayer'].get('Panel.ZIndex')) > 0, 'panel above dismiss layer above content')
    need(named['SidebarDismissLayer'].get('MouseLeftButtonDown') == 'OnDismissSidebar' and named['SidebarDismissLayer'].get('Visibility') == 'Collapsed', 'dismiss backdrop wired and initially absent')
    need(named['MainContent'].get('Grid.Column') == '2' and named['RootGrid'].get('Columns') == '2', 'main position stable; safe two-column XAML baseline')
    need('_homePinned = layout.IsPinned;' in code and 'GuideHomeCards.ColumnsFor(RootGrid.ActualWidth, measuredCardWidth, _homePinned)' in code, 'home layout obeys effective pin cap')
    need(named['SidebarToggleButton'].get('Click') == 'OnToggleSidebar' and named['SidebarPinButton'].get('Click') == 'OnToggleSidebarPin', 'explicit arrow/pin controls')
    need(named['SidebarToggleButton'] not in set(named['GuideBody'].iter()), 'toggle stays visible outside overlay')
    need(named['SidebarToggleButton'].get('Style') == named['SidebarPinButton'].get('Style') == '{StaticResource GuideSidebarButton}', 'stable sidebar control focus style')
    need(named['SidebarFocusStroke'].get('BorderThickness') == '3' and named['SidebarFocusStroke'].get('IsHitTestVisible') == 'False', 'thick focus painted over button without input interception')
    for name in ('SearchBox', 'SearchResults', 'TopicTree', 'SidebarPinButton'):
        need(named[name] in set(named['SidebarPanel'].iter()), 'same native sidebar control retained ' + name)
    apply = code.split('private void ApplySidebarLayout()', 1)[1].split('private Brush GuideBrush', 1)[0]
    need('_sidebar.Measure(GuideBody.ActualWidth, GuideBody.ActualHeight)' in apply, 'measure body not outer screen pixels')
    need('SidebarColumn.Width = new GridLength(layout.IsPinned ? GuideSidebar.PanelWidth : 0);' in apply and 'SidebarGap.Width = new GridLength(layout.IsPinned ? GuideSidebar.Gap : 0);' in apply, 'only effective pin reserves 260+16')
    need('Grid.SetColumnSpan(SidebarPanel, layout.IsPinned ? 1 : 3);' in apply and 'SidebarPanel.Width = layout.Width;' in apply, 'pin spans one; overlay fits body')
    need('SidebarPanel.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;' in apply and 'SidebarDismissLayer.Visibility = overlay ? Visibility.Visible : Visibility.Collapsed;' in apply, 'visibility follows effective state')
    need('MainContent.IsEnabled = !overlay;' in apply, 'covered controls cannot receive keyboard activation')
    need('if (!visible && SidebarPanel.IsKeyboardFocusWithin) SidebarToggleButton.Focus();' in apply and 'if (overlay && MainContent.IsKeyboardFocusWithin) SidebarToggleButton.Focus();' in apply, 'focus moves out before hiding/disabling')
    need('SidebarPinButton.Content = _sidebar.IsPinRequested ? "Unpin" : "Pin";' in apply and 'جگہ کم ہے' in apply, 'pin intent and fallback shown honestly')
    need(not any(token in apply for token in ('ShowTopic(', 'ShowHome(', 'RootGrid.', 'Reader.Document', 'SearchBox.Clear', 'Children.Clear', '_navigation')), 'resize/toggle never rebuilds content or navigation')
    entry = code.split('internal void FocusEntry()', 1)[1].split('private void OnToggleSidebar', 1)[0]
    need('SidebarToggleButton.Focus()' in entry and 'SearchBox.Focus()' not in entry and '_sidebar.Toggle' not in entry, 'initial focus never opens sidebar')
    toggle = code.split('private void OnToggleSidebar(', 1)[1].split('private void OnToggleSidebarPin(', 1)[0]
    need('_sidebar.Toggle();' in toggle and 'ApplySidebarLayout();' in toggle and 'if (_sidebar.IsOpen) FocusSidebar();' in toggle, 'explicit open focuses visible sidebar')
    dismiss = code.split('private void OnDismissSidebar(', 1)[1].split('private void OnGuideBodySizeChanged', 1)[0]
    need('e.Handled = true;' in dismiss and '_sidebar.Close();' in dismiss and 'ApplySidebarLayout();' in dismiss, 'backdrop only hides sidebar and consumes click')
    need('guide.FocusEntry();' in shell and 'Loaded += (_, _) => ContentGuide.FocusEntry();' in window, 'both intentional hosts focus closed entry')
    show = code.split('public void ShowTopic(', 1)[1].split('private Button DirectoryButton', 1)[0]
    need('_sidebar.Close()' not in show and '_sidebar.Toggle' not in show, 'tree/search native selection does not collapse or reopen panel')
    return checks


def sources():
    return [VIEWS / 'GuideView.xaml.cs', ROOT / 'dotnet/Area11.Core/Utils/GuideSidebar.cs',
            VIEWS / 'GuideView.xaml', VIEWS / 'ShellWindow.xaml.cs', VIEWS / 'GuideWindow.xaml.cs']


if __name__ == '__main__':
    count = sidebar_contract(*(p.read_text() for p in sources()))
    print(f'PASS {count} sidebar source/XML assertions; NOT .NET/WPF/layout/focus proof')
