#!/usr/bin/env python3
"""Step1: in-memory guide Back/key/header regression probes. NOT WPF execution."""
from check_guide_navigation import ROOT, VIEWS, back_contract


def run():
    paths = [VIEWS / 'GuideView.xaml.cs', ROOT / 'dotnet/Area11.Core/Utils/GuideNavigation.cs', VIEWS / 'GuideView.xaml']
    raw = [p.read_bytes() for p in paths]; sources = [b.decode() for b in raw]
    back_contract(*sources)
    mutations = [
        (1, 'if (Current is null) return false;', 'if (Current is null) return true;'),
        (1, 'Current = _library.Find(Current.Parent);', 'Current = null;'),
        (1, 'public void Reset() => Current = null;', 'public void Reset() { }'),
        (0, '_navigation!.TryOpen(id);', ''),
        (0, '_navigation?.Reset();', ''),
        (0, 'if (_navigation is null || !_navigation.TryGoBack())', 'if (_navigation is null)'),
        (0, 'if (_navigation.Current is { } parent) ShowTopic(parent.Id);', ''),
        (0, 'BackButton.Focus();', ''),
        (0, 'Keyboard.Modifiers != ModifierKeys.None', 'false'),
        (0, 'Keyboard.FocusedElement is TextBoxBase', 'false'),
        (0, 'Keyboard.FocusedElement is PasswordBox', 'false'),
        (0, 'e.Key != Key.Escape', 'e.Key != Key.Enter'),
        (0, 'e.Key != Key.Back || editing', 'e.Key != Key.Back'),
        (0, 'if (!e.IsRepeat) GoBack();', 'OnClose(sender, e);'),
        (0, 'BreadcrumbPanel.Children.Add(new TextBlock', 'BreadcrumbPanel.Children.Add(NavigationButton("Home", ShowHome));\n        BreadcrumbPanel.Children.Add(new TextBlock'),
        (2, 'PreviewKeyDown="OnGuideKeyDown"', ''),
        (2, 'Click="OnBack"', 'Click="OnClose"'),
        (2, 'Width="48" Height="48"', 'Width="24" Height="24"'),
        (2, 'x:Name="CloseGuideButton" Width="48" Height="48" Click="OnClose"\n                            Style="{StaticResource GuideRoundButton}"', 'x:Name="CloseGuideButton" Width="48" Height="48" Click="OnClose"'),
        (2, 'Text="واپس کام پر"', 'Text=""'),
        (2, 'Click="OnBack"', 'Click="OnHome"'),
        (2, 'Click="OnHome"', 'Click="OnBack"'),
        (0, '        ShowHome();\n        HomeButton.Focus();', '        HomeButton.Focus();'),
    ]
    for index, old, new in mutations:
        changed = sources.copy(); assert old in changed[index], old
        changed[index] = changed[index].replace(old, new, 1)
        try:
            back_contract(*changed)
        except AssertionError:
            print('REJECT', old)
        else:
            raise AssertionError('Survived: ' + old)
    assert raw == [p.read_bytes() for p in paths]
    print('PASS: 23 in-memory mutations rejected;NOT C#/WPF/key/focus proof.')


if __name__ == '__main__':
    run()
