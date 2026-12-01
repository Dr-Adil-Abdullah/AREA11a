#!/usr/bin/env python3
"""Native guide UI source/data regression checks. NOT WPF compilation or mouse/focus proof."""
import json
from pathlib import Path
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
VIEWS = ROOT / 'dotnet/Area11.Desktop/Views'
NS = {'w': 'http://schemas.microsoft.com/winfx/2006/xaml/presentation'}
NAME = '{http://schemas.microsoft.com/winfx/2006/xaml}Name'
checks = 0


def check(value, label):
    global checks
    assert value, label
    checks += 1


def source_contract(code, dashboard):
    assert 'TopicTree.Items.Add(CreateBranch(root))' in code, 'roots must populate the native tree'
    assert 'item.Items.Add(CreateBranch(child))' in code, 'child branches must recurse'
    assert 'ancestor = _library!.Find(ancestor.Parent)' in code, 'context/search must reveal ancestor chain'
    assert 'branch.IsExpanded = true' in code, 'selected category must reveal its next level'
    assert 'selected.IsSelected = true' in code, 'cards/search must synchronize selection'
    assert 'finally { _changing = wasChanging; }' in code, 'tree selection recursion guard must restore'
    assert 'if (!_changing && e.NewValue is TreeViewItem { Tag: GuideTopic topic })' in code, 'tree navigation must honor guard'
    assert 'children.All(child => child.Id != link.Id)' in code, 'related links must not duplicate children'
    assert 'link.Id != topic.Parent' in code, 'parent belongs in breadcrumbs, not child directory'
    assert 'e.ClickCount != 2' in dashboard and 'e.ChangedButton != MouseButton.Left' in dashboard, 'card must gate double left click'
    assert 'e.Handled = true;' in dashboard and 'OnGuidelines(sender, e);' in dashboard, 'card must use same intentional open path'


def back_contract(code, navigation, xaml):
    """Bounded Step1 source/XML contract, not C#/keyboard execution."""
    for token in ('if (Current is null) return false;', 'Current = _library.Find(Current.Parent);',
                  'public void Reset() => Current = null;', 'Current = topic;'):
        assert token in navigation, 'structural navigation missing ' + token
    assert 'Stack<' not in navigation, 'Back is parents, not click history'
    for token in ('_navigation = new GuideNavigation(_library);', '_navigation!.TryOpen(id);',
                  '_navigation?.Reset();', 'if (_navigation is null || !_navigation.TryGoBack())',
                  'if (_navigation.Current is { } parent) ShowTopic(parent.Id);', 'else ShowHome();',
                  'BackButton.Focus();'):
        assert token in code, 'UI navigation binding missing ' + token
    back = code.split('private void GoBack()', 1)[1].split('private void OnHome(', 1)[0]
    assert 'BackButton.Focus();' in back, 'parent Back restores visible focus'
    keys = code.split('private void OnGuideKeyDown(', 1)[1].split('private void OnClearSearch(', 1)[0]
    for token in ('Keyboard.Modifiers != ModifierKeys.None', 'Keyboard.FocusedElement is TextBoxBase',
                  'Keyboard.FocusedElement is PasswordBox', 'e.Key != Key.Escape',
                  'e.Key != Key.Back || editing', 'e.Handled = true;', 'if (!e.IsRepeat) GoBack();'):
        assert token in keys, 'keyboard safety missing ' + token
    assert 'CloseRequested' not in keys and 'OnClose(' not in keys, 'Escape must use Back, not direct Close'
    breadcrumb = code.split('private void ShowBreadcrumbs(', 1)[1].split('private Button TopicButton(', 1)[0]
    assert 'GuideTrail.Ancestors(_library!, topic)' in breadcrumb and 'GuideTrail.Fit(' in breadcrumb, 'approved clickable measured breadcrumb projection'
    assert 'ShowTopic(topic.Id); BackButton.Focus();' in breadcrumb, 'chip uses structural route and restores visible focus'
    root = ET.fromstring(xaml)
    assert root.get('PreviewKeyDown') == 'OnGuideKeyDown', 'keyboard handler must be wired'
    named = {node.get(NAME): node for node in root.iter() if node.get(NAME)}
    assert named['BackButton'].get('Click') == 'OnBack', 'Back button must use parent route'
    close = named['CloseGuideButton']
    assert close.get('Click') == 'OnClose' and close.get('Width') == close.get('Height') == '48', 'large close control'
    assert close.get('Style') == '{StaticResource GuideRoundButton}' and named['HeaderFocusStroke'].tag.endswith('Ellipse'), 'close must use circular native vector template'
    assert any(n.get('Text') == 'واپس کام پر' for n in root.iter()), 'visible return-to-work label'
    assert named['HomeButton'].get('Click') == 'OnHome', 'approved Home button must be wired'
    home = code.split('private void OnHome(', 1)[1].split('private void OnBack(', 1)[0]
    assert 'ShowHome();' in home and 'HomeButton.Focus();' in home and 'CloseRequested' not in home, 'Home resets guide and retains visible focus, never closes'
    header = named['GuideHeader']
    assert named['BackButton'] in set(header.iter()) and named['CloseGuideButton'] in set(header.iter()), 'Back/Close stay outside reading scroll'
    assert named['BackButton'].get('IsEnabled') != 'False', 'home Back must stay enabled'


def hybrid_contract(code, page, xaml):
    def need(condition, message):
        if not condition:
            raise AssertionError(message)
    tree = ET.fromstring(xaml)
    named = {el.get(NAME): el for el in tree.iter() if el.get(NAME)}
    need(named['DirectoryPanel'].tag.endswith('ScrollViewer'), 'directory has one primary scroll')
    need(named['ChildPanel'].tag.endswith('UniformGrid') and named['ChildPanel'].get('Columns') == '1', 'compact direct-child rows')
    need(not any(el.tag.endswith('ScrollViewer') for el in named['ChildrenSection'].iter()), 'no nested directory scroll')
    need(named['DirectoryIntroduction'].get('Expanded') == 'OnDirectoryIntroductionExpanded', 'complete directory body reachable')
    need(named['DirectoryIntroduction'].get('IsExpanded') == 'False', 'directory body does not displace first child rows')
    need(named['DirectoryPanel'].get('Grid.Row') == named['ArticlePanel'].get('Grid.Row'), 'exclusive directory/article surfaces')
    need(not any(el.tag == '{' + NS['w'] + '}ScrollViewer' for el in named['ArticlePanel'].iter()), 'reader owns article scroll')
    need(named['Reader'].get('HorizontalScrollBarVisibility') == 'Disabled', 'article wraps')
    need('RelatedSection' not in named and 'RelatedPanel' not in named, 'related links do not consume a separate scroll')
    need(named['RootGrid'].get('Columns') == '2', 'home six-card baseline retained until measured-grid slice')
    show = code[code.index('public void ShowTopic'):code.index('private Button DirectoryButton')]
    need('GuidePage.Find(_library, id)' in show and '_navigation!.TryOpen(id)' in show, 'all doors share page and structural route')
    need('DirectoryPanel.Visibility = page.IsDirectory ? Visibility.Visible : Visibility.Collapsed;' in show, 'directory mode')
    need('ArticlePanel.Visibility = page.IsDirectory ? Visibility.Collapsed : Visibility.Visible;' in show, 'article mode')
    need('foreach (var child in page.Children)' in show and 'ChildPanel.Children.Add(DirectoryButton(child, ++number))' in show, 'every direct child visible')
    need('DirectoryIntroduction.Tag = page;' in show and 'Reader.Document = BuildArticle(page)' in show, 'full directory body and full article')
    button = code[code.index('private Button DirectoryButton'):code.index('private StackPanel? CreateRelatedLinks')]
    need('TextWrapping.Wrap' in button and 'Width =' not in button and 'ShowTopic(topic.Id)' in button, 'wrapping full-width navigable rows')
    body = code[code.index('private FlowDocument BuildArticle'):code.index('private void OnDirectoryIntroductionExpanded')]
    need('blockIndex < topic.Blocks.Count' in body and 'document.Blocks.Add(paragraph)' in body and 'document.Blocks.Add(table)' in body, 'all authored article blocks retained')
    need('headingTargets.Add(blockIndex, paragraph)' in body, 'actual rendered heading target')
    need('foreach (var heading in page.Headings)' in body and 'headingTargets[heading.BlockIndex]' in body, 'outline contains every exact heading')
    need('target.BringIntoView()' in body and 'Reader.Focus()' in body, 'keyboard reachable heading jump')
    need('ShowTopic(' not in body and '_navigation' not in body, 'heading jump does not add navigation levels')
    need('document.Blocks.InsertBefore(document.Blocks.FirstBlock!, new BlockUIContainer(outline));' in body, 'outline before authored body inside main article scroll')
    need('new BlockUIContainer(related)' in body, 'related links inside main article scroll')
    intro = code[code.index('private void OnDirectoryIntroductionExpanded'):code.index('private void SelectBranch')]
    need('foreach (var block in page.Topic.Blocks)' in intro and 'block.Rows[row][column]' in intro and 'block.Text' in intro, 'complete directory text and every table cell')
    home = code[code.index('private void ShowHome'):code.index('private void GoBack')]
    need('DirectoryPanel.Visibility = Visibility.Collapsed;' in home and 'ArticlePanel.Visibility = Visibility.Collapsed;' in home, 'home hides both content surfaces')
    need('library.Children(topic.Id)' in page and 'Children.Count > 0' in page, 'directory depends on actual direct children')
    need('item.block.Kind == "heading"' in page and 'new GuideHeading(item.index, item.block.Text)' in page, 'source block index and label, no invented persistent IDs')
    need('Topic = topic;' in page and 'Array.AsReadOnly' in page, 'projection preserves full authored body and read-only outline')


def main():
    view = ET.parse(VIEWS / 'GuideView.xaml').getroot()
    named = {node.get(NAME): node for node in view.iter() if node.get(NAME)}
    code = (VIEWS / 'GuideView.xaml.cs').read_text()
    dashboard_code = (VIEWS / 'DashboardView.xaml.cs').read_text()
    source_contract(code, dashboard_code)
    check(True, 'native tree/card source contract')
    back_contract(code, (ROOT / 'dotnet/Area11.Core/Utils/GuideNavigation.cs').read_text(),
                  (VIEWS / 'GuideView.xaml').read_text())
    check(True, 'Step1 structural Back/Escape/display-only breadcrumb and fixed circular direct-close source contract')
    hybrid_contract(code, (ROOT / 'dotnet/Area11.Core/Utils/GuidePage.cs').read_text(),
                    (VIEWS / 'GuideView.xaml').read_text())
    check(True, 'Step2 separate directory/article and exact heading/body target contract')
    for name in ['TopicTree', 'SearchResults', 'BreadcrumbPanel', 'RootGrid', 'ChildrenSection', 'ChildPanel', 'DirectoryPanel', 'DirectoryBody', 'Reader']:
        check(name in named, 'named region ' + name)
    check(named['TopicTree'].tag.endswith('TreeView'), 'real native hierarchical tree')
    check(named['TopicTree'].get('SelectedItemChanged') == 'OnTreeSelection', 'tree selection event')
    check(named['SearchResults'].get('SelectionChanged') == 'OnSearchSelection', 'separate search selection')
    check(named['SearchResults'].get('DisplayMemberPath') is None, 'do not mix DisplayMemberPath with item template')
    check(named['ChildrenSection'].tag.endswith('StackPanel'), 'compact directory separate from article')
    check(named['DirectoryPanel'].get('Grid.Row') == '1' and named['Reader'].get('Grid.Row') == '1', 'separate directory and reading surfaces')
    check(named['DirectoryIntroduction'].get('IsExpanded') == 'False', 'full introduction available on demand without replacing child rows')
    check(named['Reader'].get('IsToolBarVisible') == 'False', 'quiet reader chrome')
    check('GuideCardButton' in (VIEWS / 'GuideView.xaml').read_text(), 'local rounded-card style')
    check('Background = Brushes.White' not in code and 'document.SetResourceReference(FlowDocument.BackgroundProperty, "SurfaceBrush")' in code, 'reader uses theme keys rather than fixed white palette')
    check('"BrandSoftBrush"' in code and '"LineBrush"' in code, 'themed tables')
    dashboard = ET.parse(VIEWS / 'DashboardView.xaml').getroot()
    card = next(node for node in dashboard.iter() if node.get(NAME) == 'GuidelinesCard')
    check(card.get('MouseLeftButtonDown') == 'OnGuidelinesCardMouseDown', 'whole card receives double click')
    check(any(node.get('Click') == 'OnGuidelines' for node in card.iter()), 'single-click keyboard-accessible button retained')
    check('تین تیار نمونے' not in ET.tostring(card, encoding='unicode'), 'dashboard stale sample caption removed')
    # Mutation probes run against strings only, never modify repository files.
    for original, replacement, target in [
        ('item.Items.Add(CreateBranch(child))', 'item.Items.Add(child)', 'guide'),
        ('selected.IsSelected = true', 'selected.IsExpanded = true', 'guide'),
        ('finally { _changing = wasChanging; }', 'finally { _changing = true; }', 'guide'),
        ('e.ClickCount != 2', 'e.ClickCount != 1', 'dashboard'),
    ]:
        try:
            source_contract(code.replace(original, replacement) if target == 'guide' else code,
                            dashboard_code.replace(original, replacement) if target == 'dashboard' else dashboard_code)
        except AssertionError:
            check(True, 'reject source mutation ' + original)
        else:
            raise AssertionError('Mutation escaped: ' + original)
    topics = json.loads((ROOT / 'dotnet/Area11.Desktop/Resources/Guide/guide.json').read_text())['topics']
    by_id = {topic['id']: topic for topic in topics}
    children = {topic['id']: [child['id'] for child in topics if child['parent'] == topic['id']] for topic in topics}
    for topic in topics:
        visited = {topic['id']}
        current = topic
        while current['parent']:
            parent = by_id[current['parent']]
            check(current['id'] in children[parent['id']], 'branch membership ' + current['id'])
            check(parent['id'] not in visited, 'acyclic breadcrumb path ' + topic['id'])
            visited.add(parent['id'])
            current = parent
    check(children['sales'][:1] == ['sales.pos'] and len(children['sales.pos']) > 1, 'Sales has category and subcategory levels')
    check('system.settings.fields.native' in children['system.settings.fields'], 'deep Settings leaf is not flattened')
    print(f'PASS {checks} native-guide navigation source/data assertions; NOT .NET/WPF/layout/double-click/focus execution')


if __name__ == '__main__':
    main()
