#!/usr/bin/env python3
"""Approved guide part2 bounded source/XML contracts. NOT .NET/WPF/file-system execution."""
from pathlib import Path
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
NAME = '{http://schemas.microsoft.com/winfx/2006/xaml}Name'


def sources():
    return [ROOT / path for path in (
        'dotnet/Area11.Desktop/Views/GuideView.xaml',
        'dotnet/Area11.Desktop/Views/GuideView.xaml.cs',
        'dotnet/Area11.Desktop/Views/GuideView.Preferences.cs',
        'dotnet/Area11.Core/Utils/GuideTrail.cs',
        'dotnet/Area11.Core/Utils/GuidePreferences.cs',
        'dotnet/Area11.Desktop/GuidePreferenceContext.cs')]


def contract(xaml, code, ui, trail, store, context):
    named = {node.get(NAME): node for node in ET.fromstring(xaml).iter() if node.get(NAME)}
    assert named['GuideBody'].get('FlowDirection') == 'LeftToRight'
    assert named['MainContent'].get('FlowDirection') == named['SidebarPanel'].get('FlowDirection') == 'RightToLeft'
    assert named['SidebarPanel'].get('HorizontalAlignment') == 'Left'
    assert named['BreadcrumbPanel'].get('FlowDirection') == 'LeftToRight' and named['BreadcrumbPanel'].get('SizeChanged') == 'OnBreadcrumbSizeChanged'
    assert 'GuideTrail.Ancestors(_library!, topic)' in code and 'GuideTrail.Fit(width,' in code
    assert 'width / 2 - 8' in code and 'button.DesiredSize.Width' in code, 'bounded native chip measurements'
    assert 'foreach (var index in fit.Hidden)' in code and 'menu.Items.Add(item)' in code, 'all overflow levels reachable'
    assert 'ShowTopic(ancestor.Id); BackButton.Focus();' in code and 'ShowTopic(topic.Id); BackButton.Focus();' in code
    assert 'button.SetResourceReference(Control.BackgroundProperty, "BrandSoftBrush");' in code, 'current highlight'
    assert 'while (Rows() > 2 && visible.Count > 2)' in trail and 'hidden.Sort();' in trail, 'bounded two-row projection, order retained'
    assert 'library.Find(current.Parent)' in trail and 'Array.AsReadOnly(trail.ToArray())' in trail
    assert 'ArticleTitle' not in named and 'PathText' not in named, 'title no longer outside reading scroll'
    assert named['ArticlePanel'].get('MaxWidth') == '1040', 'readable wide article limit'
    assert 'new Paragraph(new Run(labels.Urdu))' in code and 'new Paragraph(new Run(labels.English))' in code
    assert named['GuidePreferencesButton'].get('Click') == 'OnGuidePreferences'
    assert named['GuideSearchButton'].get('Click') == 'OnOpenGuideSearch'
    assert 'e.Key == Key.K && Keyboard.Modifiers == ModifierKeys.Control' in code
    assert 'if (!_sidebar.IsOpen) _sidebar.Toggle();' in ui and 'SearchBox.SelectAll();' in ui, 'same search, deliberate open only'
    assert 'Resources[key] = new SolidColorBrush(original.Color);' in ui and 'Application.Current.Resources' not in ui, 'guide-local themes'
    assert 'Reader.Zoom = 100.0 * _preferences.TextSize / 17;' in ui
    assert 'Resources[entry.Key] = new SolidColorBrush(colour);' in ui and '.Color = colour' not in ui, 'replace possibly frozen local brushes, never mutate them'
    assert 'FrameworkElement visual) visual.SetResourceReference(property, key)' in code and 'FrameworkContentElement content) content.SetResourceReference(property, key)' in code, 'both controls and flow text use resource expressions'
    for token in ('document.SetResourceReference(FlowDocument.BackgroundProperty, "SurfaceBrush")',
                  'document.SetResourceReference(FlowDocument.ForegroundProperty, "TextBrush")',
                  'row.SetResourceReference(TextElement.BackgroundProperty,',
                  'TableCell.BorderBrushProperty, "LineBrush"',
                  'paragraph.SetResourceReference(TextElement.ForegroundProperty,',
                  'cell.SetResourceReference(Border.BackgroundProperty,',
                  'icon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,',
                  'TextBlock.ForegroundProperty, "MutedBrush"'):
        assert token in code, 'live theme resource consumer ' + token
    assert code.count('GuideBrush(') == 1, 'no snapshots in rendered content; remaining helper is palette lookup only'
    apply = ui.split('private void ApplyGuidePreferences()', 1)[1].split('private void ChangeGuidePreferences(', 1)[0]
    assert not any(token in apply for token in ('Reader.Document =', 'ShowTopic(', 'ShowHome(', 'Children.Clear', 'catch (')), 'theme change must not hide failure or rebuild navigation/content'
    assert 'SystemParameters.HighContrast' in ui and 'SystemColors.WindowTextColor' in ui
    assert '_preferences.Columns == 2 ? Math.Min(availableColumns, 2) : availableColumns' in code
    assert '_preferencesLoaded' in ui and 'GuidePreferenceContext.Capture(this)' in ui and '_preferenceContext.Store.Read()' in ui
    assert '_preferenceContext.CanWrite()' in ui and '_preferenceContext.Store.Write(value)' in ui, 'captured login scope required to save'
    assert 'ChangeGuidePreferences(new());' in ui and 'SettingsService' not in ui, 'guide-only reset'
    assert 'LocalApplicationData' in context and '"GuidePreferences"' in context
    assert 'services.Database.FilePath, origin.Id' in context and 'ReferenceEquals(services.CurrentUser, origin)' in context
    assert 'GuidePreferenceStore.ScopeKey(null, null)' in context and 'origin.Name' not in context, 'explicit PC fallback, never display name'
    assert 'SHA256.HashData' in store and 'Path.GetFullPath(databasePath)' in store and 'userId.Value.ToString(CultureInfo.InvariantCulture)' in store
    assert 'Columns is 0 or 2 or 3' in store and 'TextSize is 17 or 20' in store and 'Theme is "System" or "Light" or "Dark"' in store
    read = store.split('public GuidePreferenceRead Read()', 1)[1].split('public string? Write(', 1)[0]
    assert 'File.Write' not in read and 'File.Delete' not in read and 'File.Move' not in read, 'read failure never rewrites original'
    assert 'TryGetProperty(field, out _)' in read and 'value is null || !value.IsValid' in read
    assert '[System.Text.Json.Serialization.JsonIgnore]\n    public bool IsValid =>' in store, 'computed validity must not be serialized as a fifth field'
    assert 'ex is InvalidDataException or IOException or UnauthorizedAccessException or JsonException or InvalidOperationException' in read, 'schema/size InvalidDataException must return defaults and warning, not escape'
    assert 'if (!value.IsValid) return' in store and 'File.Move(temporary, _file, true);' in store
    assert 'if (File.Exists(temporary)) File.Delete(temporary)' in store and 'File.Delete(_file)' not in store
    for bad in ('SaveCommand', 'CancelCommand', 'RefreshCommand', 'Settings.Set', 'Database.Execute', '.Tx('):
        assert bad not in ui + context + store, 'no business mutations ' + bad


def run():
    paths = sources(); raw = [p.read_bytes() for p in paths]; text = [value.decode() for value in raw]
    contract(*text)
    mutations = [
        (0, 'x:Name="GuideBody" FlowDirection="LeftToRight"', 'x:Name="GuideBody" FlowDirection="RightToLeft"'),
        (0, 'HorizontalAlignment="Left" FlowDirection="RightToLeft"', 'HorizontalAlignment="Right" FlowDirection="RightToLeft"'),
        (0, 'SizeChanged="OnBreadcrumbSizeChanged"', ''),
        (0, 'MaxWidth="1040"', 'MaxWidth="4000"'),
        (0, 'Click="OnGuidePreferences"', 'Click="OnClose"'),
        (0, 'Click="OnOpenGuideSearch"', 'Click="OnHome"'),
        (1, 'width / 2 - 8', 'width'),
        (1, 'foreach (var index in fit.Hidden)', 'foreach (var index in Array.Empty<int>())'),
        (1, 'ShowTopic(ancestor.Id); BackButton.Focus();', 'ShowHome();'),
        (1, 'button.SetResourceReference(Control.BackgroundProperty, "BrandSoftBrush");', ''),
        (1, 'new Paragraph(new Run(labels.Urdu))', 'new Paragraph()'),
        (1, '_preferences.Columns == 2 ? Math.Min(availableColumns, 2) : availableColumns', '3'),
        (1, 'e.Key == Key.K && Keyboard.Modifiers == ModifierKeys.Control', 'e.Key == Key.K'),
        (2, 'Resources[key] = new SolidColorBrush(original.Color);', 'Application.Current.Resources[key] = new SolidColorBrush(original.Color);'),
        (2, 'if (!_sidebar.IsOpen) _sidebar.Toggle();', '_sidebar.Toggle();'),
        (2, '_preferenceContext.CanWrite()', 'true'),
        (2, 'Reader.Zoom = 100.0 * _preferences.TextSize / 17;', ''),
        (2, 'SystemParameters.HighContrast', 'false'),
        (2, 'Resources[entry.Key] = new SolidColorBrush(colour);', '((SolidColorBrush)Resources[entry.Key]).Color = colour;'),
        (1, 'FrameworkContentElement content) content.SetResourceReference(property, key)', 'FrameworkContentElement content) content.SetValue(property, Brushes.White)'),
        (1, 'document.SetResourceReference(FlowDocument.BackgroundProperty, "SurfaceBrush")', 'document.SetValue(FlowDocument.BackgroundProperty, Brushes.White)'),
        (1, 'row.SetResourceReference(TextElement.BackgroundProperty,', 'row.SetValue(TextElement.BackgroundProperty,'),
        (1, 'TableCell.BorderBrushProperty, "LineBrush"', 'TableCell.BorderBrushProperty, "SurfaceBrush"'),
        (1, 'paragraph.SetResourceReference(TextElement.ForegroundProperty,', 'paragraph.SetValue(TextElement.ForegroundProperty,'),
        (1, 'icon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,', 'icon.SetValue(System.Windows.Shapes.Shape.StrokeProperty,'),
        (2, '        Reader.Zoom =', '        ShowHome();\n        Reader.Zoom ='),
        (2, 'ChangeGuidePreferences(new());', 'ChangeGuidePreferences(_preferences);'),
        (3, 'while (Rows() > 2 && visible.Count > 2)', 'while (Rows() > 1 && visible.Count > 0)'),
        (3, 'hidden.Sort();', ''),
        (4, 'TryGetProperty(field, out _)', 'TryGetProperty("unused", out _)'),
        (4, 'value is null || !value.IsValid', 'value is null'),
        (4, 'if (!value.IsValid) return', 'if (false) return'),
        (4, 'File.Move(temporary, _file, true);', 'File.Delete(_file);'),
        (4, 'Columns is 0 or 2 or 3', 'Columns is >= 0'),
        (4, 'SHA256.HashData', 'SHA1.HashData'),
        (4, '[System.Text.Json.Serialization.JsonIgnore]\n', ''),
        (4, 'ex is InvalidDataException or IOException', 'ex is IOException'),
        (5, 'services.Database.FilePath, origin.Id', 'services.Database.FilePath, 1'),
        (5, 'ReferenceEquals(services.CurrentUser, origin)', 'true'),
        (5, 'LocalApplicationData', 'CommonApplicationData'),
    ]
    for index, old, new in mutations:
        assert old in text[index], old
        changed = text.copy(); changed[index] = changed[index].replace(old, new, 1)
        try:
            contract(*changed)
        except (AssertionError, KeyError):
            pass
        else:
            raise AssertionError('Survived: ' + old)
    assert raw == [p.read_bytes() for p in paths]
    print(f'PASS part2 source/XML contract and {len(mutations)} negative mutations; NOT compiler/WPF/provider/file-write proof.')


if __name__ == '__main__':
    run()
