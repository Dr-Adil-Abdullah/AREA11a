#!/usr/bin/env python3
"""Selected-cart removal source/XML contracts; not a WPF runtime test.
All negative mutations are in memory. Never edits application files or shop data.
"""
from pathlib import Path
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
NS = '{http://schemas.microsoft.com/winfx/2006/xaml/presentation}'
NAME = '{http://schemas.microsoft.com/winfx/2006/xaml}Name'


def contract(code, markup):
    root = ET.fromstring(markup)
    grid = next(n for n in root.iter(NS + 'DataGrid') if n.get(NAME) == 'CartGrid')
    assert grid.get('ItemsSource') == '{Binding Cart}', 'original cart source'
    button = next(n for n in root.iter(NS + 'Button') if n.get('Command') == '{Binding RemoveCommand}')
    assert button.get('CommandParameter') == '{Binding ElementName=CartGrid, Path=SelectedItem}', 'selected row parameter'
    assert 'RemoveCommand = new RelayCommand<PosCartLine>(RemoveSelected);' in code, 'typed selected-row command'
    assert 'public RelayCommand<PosCartLine> RemoveCommand { get; }' in code, 'public typed binding'
    body = code.split('private void RemoveSelected(PosCartLine? line)\n    {', 1)[1].split('\n    private void ClearCart()', 1)[0]
    guard = 'if (_isCompletingSale || !EnsureCounterAccess() || IsBlocked) return;'
    assert guard in body, 'save-in-progress and current access guard'
    refusal = 'if (line is null || !Cart.Contains(line))\n        {\n            SetStatus("Select a cart row to remove.", true);\n            return;\n        }'
    assert refusal in body, 'null/foreign/stale selection must refuse'
    assert body.count('Cart.Remove(line);') == 1, 'remove only selected object once'
    assert 'Recalculate();' in body, 'original requote must run'
    assert body.index(guard) < body.index(refusal) < body.index('Cart.Remove(line);') < body.index('Recalculate();'), 'guard/refuse/remove/requote order'
    assert not any(t in body for t in ('RemoveAt(', 'Cart.Clear(', '.Last(', 'FirstOrDefault(', 'Sales.Create', 'Drafts.', 'HoldCarts.', 'Execute(')), 'no fallback/posting/persistence'
    assert 'private void RemoveLast()' not in code, 'retire last-row handler'


def main():
    code = (ROOT / 'dotnet/Area11.Desktop/ViewModels/PosViewModel.cs').read_text(encoding='utf-8')
    markup = (ROOT / 'dotnet/Area11.Desktop/Views/PosView.xaml').read_text(encoding='utf-8')
    contract(code, markup)
    cases = [
        (1, 'CommandParameter="{Binding ElementName=CartGrid, Path=SelectedItem}"', ''),
        (1, 'ElementName=CartGrid', 'ElementName=SearchMatchesGrid'),
        (1, 'Path=SelectedItem', 'Path=CurrentItem'),
        (0, 'new RelayCommand<PosCartLine>(RemoveSelected)', 'new RelayCommand(RemoveLast)'),
        (0, 'public RelayCommand<PosCartLine> RemoveCommand', 'public RelayCommand RemoveCommand'),
        (0, '_isCompletingSale || !EnsureCounterAccess() || IsBlocked', '!EnsureCounterAccess() || IsBlocked'),
        (0, '_isCompletingSale || !EnsureCounterAccess() || IsBlocked', '_isCompletingSale || IsBlocked'),
        (0, '_isCompletingSale || !EnsureCounterAccess() || IsBlocked', '_isCompletingSale || !EnsureCounterAccess()'),
        (0, 'line is null || !Cart.Contains(line)', 'line is null'),
        (0, 'Select a cart row to remove.', ''),
        (0, 'Cart.Remove(line);', 'Cart.RemoveAt(Cart.Count - 1);'),
        (0, 'Cart.Remove(line);', 'Cart.Clear();'),
        (0, 'Cart.Remove(line);', 'Cart.Remove(line);\n        Cart.Remove(line);'),
        (0, 'Cart.Remove(line);\n        Recalculate();', 'Cart.Remove(line);'),
        (0, 'Cart.Remove(line);\n        Recalculate();', 'Recalculate();\n        Cart.Remove(line);'),
    ]
    for index, old, new in cases:
        values = [code, markup]
        assert old in values[index], old
        values[index] = values[index].replace(old, new, 1)
        try:
            contract(*values)
        except (AssertionError, IndexError, StopIteration):
            continue
        raise AssertionError('Mutation survived: ' + old)
    print(f'PASS selected cart source/XML contract; {len(cases)} in-memory negative mutations rejected. NOT WPF/runtime proof.')


if __name__ == '__main__':
    main()
