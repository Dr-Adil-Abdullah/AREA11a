#!/usr/bin/env python3
"""Approved part1 toolbar/home contracts. Source/XML only, NOT WPF render or measurement proof."""
from pathlib import Path
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
NAME = '{http://schemas.microsoft.com/winfx/2006/xaml}Name'
NS = '{http://schemas.microsoft.com/winfx/2006/xaml/presentation}'


def contract(code, xaml, model):
    root = ET.fromstring(xaml)
    named = {n.get(NAME): n for n in root.iter() if n.get(NAME)}
    header = named['GuideHeader']
    assert header.get('FlowDirection') == 'LeftToRight', 'physical header order must not inherit RTL'
    for name, column, handler in [('SidebarToggleButton', '0', 'OnToggleSidebar'), ('BackButton', '2', 'OnBack'), ('HomeButton', '3', 'OnHome')]:
        button = named[name]
        assert button.get('Grid.Column') == column and button.get('Click') == handler, name
        assert any(n.tag == NS + 'Path' for n in button.iter()), 'vector icon ' + name
    columns = header.find(NS + 'Grid.ColumnDefinitions')
    assert columns[4].get('Width') == '28', 'dedicated initial Close/Home safety gap (Windows check pending)'
    group = next(n for n in header if n.get('Grid.Column') == '5')
    assert named['CloseGuideButton'] in set(group.iter()), 'close at physical far right'
    assert any(n.get('Text') == 'واپس کام پر' for n in group), 'persistent close label'
    assert named['CloseGuideButton'].get('Click') == 'OnClose', 'close independent of Back'
    assert named['HomeButton'].get('Style') == named['CloseGuideButton'].get('Style') == '{StaticResource GuideRoundButton}', 'round Home and close'
    assert not any(n.get('Text') == 'ہر کام، قدم بہ قدم' for n in header.iter()), 'no giant intro in toolbar'
    assert named['RootGrid'].get('SizeChanged') == 'OnRootGridSizeChanged', 'measure actual home width'
    assert named['Landing'].get('VerticalScrollBarVisibility') == 'Auto', 'six cards remain scrollable'
    assert 'foreach (var root in _library.Roots)' in code and 'RootGrid.Children.Add(card);' in code, 'original six roots, no extra topics'
    assert 'GuideHomeCards.Describe(topic.Id)' in code, 'display metadata must be used'
    assert 'Text = card.English, FlowDirection = FlowDirection.LeftToRight' in code, 'English line LTR'
    assert 'Text = card.Urdu, FlowDirection = FlowDirection.RightToLeft' in code, 'Urdu line RTL'
    assert 'Text = card.Purpose, FlowDirection = FlowDirection.RightToLeft' in code, 'short purpose, not full article'
    assert 'ShowTopic(topic.Id);' in code, 'cards retain topic routes'
    assert 'child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));' in code, 'native desired size, not picture dimensions'
    assert 'GuideHomeCards.ColumnsFor(RootGrid.ActualWidth, measuredCardWidth, _homePinned)' in code, 'actual viewport feeds columns'
    assert '_homePinned = layout.IsPinned;' in code, 'effective pin cap'
    assert 'double.IsFinite(availableWidth)' in model and 'double.IsFinite(measuredCardWidth)' in model, 'invalid size fallback'
    assert 'Math.Floor(availableWidth / measuredCardWidth)' in model and 'pinned ? 2 : 3' in model, 'responsive measured columns'
    assert 'if (availableWidth < 1100) maximum = Math.Min(maximum, 2);' in model, 'small client width caps two even with compact fonts'
    for ident in ('sales', 'stock', 'customers', 'money', 'system', 'basics'):
        assert f'"{ident}" =>' in model, 'six known root labels'
    assert not any(t in model for t in ('File.', 'Database', 'Services.', 'SettingsService')), 'presentation only'


def run():
    paths = [ROOT / 'dotnet/Area11.Desktop/Views/GuideView.xaml.cs', ROOT / 'dotnet/Area11.Desktop/Views/GuideView.xaml', ROOT / 'dotnet/Area11.Core/Utils/GuideHomeCards.cs']
    raw = [p.read_bytes() for p in paths]; text = [b.decode() for b in raw]
    contract(*text)
    mutations = [
        (1, 'x:Name="GuideHeader" FlowDirection="LeftToRight"', 'x:Name="GuideHeader" FlowDirection="RightToLeft"'),
        (1, 'x:Name="BackButton" Grid.Column="2"', 'x:Name="BackButton" Grid.Column="3"'),
        (1, 'x:Name="HomeButton" Grid.Column="3"', 'x:Name="HomeButton" Grid.Column="2"'),
        (1, 'x:Name="SidebarToggleButton" Grid.Column="0"', 'x:Name="SidebarToggleButton" Grid.Column="1"'),
        (1, '<ColumnDefinition Width="28"/>', '<ColumnDefinition Width="0"/>'),
        (1, 'Text="واپس کام پر"', 'Text=""'),
        (1, 'Click="OnHome"', 'Click="OnClose"'),
        (1, 'Click="OnClose"', 'Click="OnBack"'),
        (1, 'SizeChanged="OnRootGridSizeChanged"', ''),
        (1, 'x:Name="Landing" Grid.Row="1" VerticalScrollBarVisibility="Auto"', 'x:Name="Landing" Grid.Row="1" VerticalScrollBarVisibility="Disabled"'),
        (0, 'foreach (var root in _library.Roots)', 'foreach (var root in _library.Roots.Take(4))'),
        (0, 'GuideHomeCards.Describe(topic.Id)', 'GuideHomeCards.Describe("missing")'),
        (0, 'Text = card.English, FlowDirection = FlowDirection.LeftToRight', 'Text = card.English, FlowDirection = FlowDirection.RightToLeft'),
        (0, 'Text = card.Urdu, FlowDirection = FlowDirection.RightToLeft', 'Text = card.Urdu, FlowDirection = FlowDirection.LeftToRight'),
        (0, 'Text = card.Purpose, FlowDirection = FlowDirection.RightToLeft', 'Text = topic.Title, FlowDirection = FlowDirection.RightToLeft'),
        (0, 'child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));', ''),
        (0, 'GuideHomeCards.ColumnsFor(RootGrid.ActualWidth, measuredCardWidth, _homePinned)', '3'),
        (0, '_homePinned = layout.IsPinned;', '_homePinned = false;'),
        (2, 'double.IsFinite(availableWidth)', 'true'),
        (2, 'double.IsFinite(measuredCardWidth)', 'true'),
        (2, 'pinned ? 2 : 3', 'pinned ? 3 : 3'),
        (2, 'Math.Floor(availableWidth / measuredCardWidth)', '3'),
        (2, '"basics" =>', '"extra" =>'),
        (2, 'if (availableWidth < 1100) maximum = Math.Min(maximum, 2);', ''),
    ]
    for index, old, new in mutations:
        assert old in text[index], old
        changed = text.copy(); changed[index] = changed[index].replace(old, new, 1)
        try:
            contract(*changed)
        except (AssertionError, KeyError):
            pass
        else:
            raise AssertionError('Survived mutation: ' + old)
    assert raw == [p.read_bytes() for p in paths], 'source probes must not write application files'
    print(f'PASS toolbar/home source/XML contract and {len(mutations)} in-memory negative mutations; NOT .NET/WPF/DPI proof.')


if __name__ == '__main__':
    run()
