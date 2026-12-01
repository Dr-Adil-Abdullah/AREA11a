#!/usr/bin/env python3
"""Step2 in-memory projection/presentation probes. Not compiler/WPF scrolling/activation proof."""
from check_guide_navigation import ROOT, VIEWS, hybrid_contract


def run():
    paths = [VIEWS / 'GuideView.xaml.cs', ROOT / 'dotnet/Area11.Core/Utils/GuidePage.cs', VIEWS / 'GuideView.xaml']
    raw = [p.read_bytes() for p in paths]; sources = [b.decode() for b in raw]
    hybrid_contract(*sources)
    mutations = [
        (0, 'GuidePage.Find(_library, id)', 'null'),
        (0, 'DirectoryPanel.Visibility = page.IsDirectory ? Visibility.Visible : Visibility.Collapsed;', ''),
        (0, 'ArticlePanel.Visibility = page.IsDirectory ? Visibility.Collapsed : Visibility.Visible;', ''),
        (0, 'foreach (var child in page.Children)', 'foreach (var child in page.Children.Take(1))'),
        (0, 'ChildPanel.Children.Add(DirectoryButton(child, ++number))', 'ChildPanel.Children.Clear()'),
        (0, 'DirectoryIntroduction.Tag = page;', 'DirectoryIntroduction.Tag = null;'),
        (0, 'Reader.Document = BuildArticle(page)', 'Reader.Document = new FlowDocument()'),
        (0, 'Padding = new Thickness(10), Margin', 'Width = 220, Padding = new Thickness(10), Margin'),
        (0, 'blockIndex < topic.Blocks.Count', 'blockIndex < 1'),
        (0, 'document.Blocks.Add(paragraph)', 'document.Blocks.Add(new Paragraph())'),
        (0, 'document.Blocks.Add(table)', 'document.Blocks.Add(new Paragraph())'),
        (0, 'headingTargets.Add(blockIndex, paragraph)', 'headingTargets.Add(0, paragraph)'),
        (0, 'foreach (var heading in page.Headings)', 'foreach (var heading in page.Headings.Take(1))'),
        (0, 'headingTargets[heading.BlockIndex]', 'headingTargets[0]'),
        (0, 'target.BringIntoView()', 'Reader.Focus()'),
        (0, 'target.BringIntoView()', 'ShowTopic(topic.Id); target.BringIntoView()'),
        (0, 'InsertBefore(document.Blocks.FirstBlock!', 'InsertAfter(document.Blocks.LastBlock!'),
        (0, 'new BlockUIContainer(related)', 'new BlockUIContainer()'),
        (0, 'foreach (var block in page.Topic.Blocks)', 'foreach (var block in page.Topic.Blocks.Take(1))'),
        (0, 'block.Rows[row][column]', 'string.Empty'),
        (0, 'DirectoryPanel.Visibility = Visibility.Collapsed;', ''),
        (1, 'library.Children(topic.Id)', 'library.Roots'),
        (1, 'Children.Count > 0', 'Children.Count == 0'),
        (1, 'item.block.Kind == "heading"', 'item.block.Kind == "paragraph"'),
        (1, 'new GuideHeading(item.index, item.block.Text)', 'new GuideHeading(0, item.block.Text)'),
        (1, 'Topic = topic;', 'Topic = new GuideTopic();'),
        (2, 'x:Name="ChildPanel" Columns="1"', 'x:Name="ChildPanel" Columns="2"'),
        (2, 'Expanded="OnDirectoryIntroductionExpanded"', ''),
        (2, 'IsExpanded="False" FontSize="15"', 'IsExpanded="True" FontSize="15"'),
        (2, '<UniformGrid x:Name="ChildPanel" Columns="1"/>', '<ScrollViewer><UniformGrid x:Name="ChildPanel" Columns="1"/></ScrollViewer>'),
        (2, '<FlowDocumentScrollViewer x:Name="Reader"', '<ScrollViewer><FlowDocumentScrollViewer x:Name="Reader"'),
    ]
    # Last probe wraps the reader in an outer scroll while keeping the XML valid.
    for index, old, new in mutations:
        changed = sources.copy(); assert old in changed[index], old
        changed[index] = changed[index].replace(old, new, 1)
        if old == '<FlowDocumentScrollViewer x:Name="Reader"':
            changed[index] = changed[index].replace('AutomationProperties.Name="Guide article"/>', 'AutomationProperties.Name="Guide article"/></ScrollViewer>')
        try:
            hybrid_contract(*changed)
        except AssertionError:
            print('REJECT', old)
        else:
            raise AssertionError('Survived: ' + old)
    assert raw == [p.read_bytes() for p in paths]
    print(f'PASS: {len(mutations)} in-memory mutations rejected; NOT C#/WPF/layout/activation proof.')


if __name__ == '__main__':
    run()
