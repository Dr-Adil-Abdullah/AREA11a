#!/usr/bin/env python3
"""Windows page handoff contracts. In-memory mutations, not WPF/driver execution."""
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
FILES = {
    'service': 'dotnet/Area11.Core/Services/DocumentPrintService.cs',
    'raw': 'dotnet/Area11.Core/Services/PrinterService.cs',
    'windows': 'dotnet/Area11.Desktop/WindowsDocumentPrinter.cs',
    'vm': 'dotnet/Area11.Desktop/ViewModels/PrintPreviewViewModel.cs',
    'door': 'dotnet/Area11.Desktop/PrintPreviewDoor.cs',
    'external': 'dotnet/Area11.Desktop/ExternalDocumentDoor.cs',
    'history': 'dotnet/Area11.Desktop/ViewModels/SaleHistoryViewModel.cs',
    'xaml': 'dotnet/Area11.Desktop/Views/PrintPreviewWindow.xaml',
}


def contract(s):
    service, windows = s['service'], s['windows']
    assert service.count('if (!authorize())') == 3, 'before/after dialog and final authorization'
    assert service.index('if (choosePrinter() != true)') < service.index('var fresh = rebuild();') < service.index('submit(fresh.Value);'), 'dialog before fresh data before submit'
    for token in ('if (!fresh.Ok || fresh.Value is null)', 'fresh.Value.Count == 0', 'document.Lines.Count == 0',
                  'catch (Exception)', 'Check the selected queue before retrying', 'job.Summary is null',
                  'new[] { job.Summary }', 'job.Documents.ToArray()'):
        assert token in service, token
    assert 'Cached' not in service and 'SendRaw' not in service and 'EscPosBuilder' not in service, 'no cached/raw fallback'
    raw_bulk = s['raw'].split('public ServiceResult PrintBulk(', 1)[1].split('public static byte[] ComposeBulk', 1)[0]
    assert 'A4 printing requires the Windows document printer' in raw_bulk and 'return Print(job.Summary)' not in raw_bulk, 'A4 never sent as raw'
    for token in ('DocumentPrintService.Print(', 'dialog.ShowDialog()', 'PageMediaSizeName.ISOA4',
                  'ReferenceEquals(services.CurrentUser, origin)', 'services.CheckInteractiveSession()',
                  'dialog.PrintableAreaWidth, dialog.PrintableAreaHeight', 'dialog.PrintDocument(',
                  'UserPageRangeEnabled = false', 'SelectedPagesEnabled = false', 'CurrentPageEnabled = false',
                  'PageWidth = width', 'PageHeight = height', 'PagePadding = new Thickness(24)',
                  'Background = Brushes.White', 'Foreground = Brushes.Black', 'new Run(line.Text)',
                  'line.Bold', 'line.DoubleHeight', 'line.Align switch', 'FlowDirection.RightToLeft',
                  'BreakPageBefore = !first', 'document.Copies', 'double.IsFinite(width)'):
        assert token in windows, token
    assert 'SendRaw' not in windows and 'PdfWriter' not in windows and '.Execute(' not in windows, 'driver not raw/ascii or database writer'
    vm = s['vm'].split('private void PrintWindows()', 1)[1]
    assert 'WindowsDocumentPrinter.Print(_services, () =>' in vm, 'fresh read inside post-dialog callback'
    assert 'var fresh = _rebuildExternal();' in vm and 'var fresh = _rebuildDocument();' in vm, 'fresh account or exact bill'
    assert vm.count('PreviewText = string.Empty;') == 2 and '_job = null;' in vm, 'failed fresh data cleared'
    assert 'Cached documents are not sent to Windows.' in vm, 'no builder means refuse'
    assert 'PrintBulkWindows(services, rebuild)' in s['door'] and 'DocumentPrintService.Select(fresh.Value, summary: true)' in s['door'], 'A4 bulk summary only'
    assert 'PrintPreviewDoor.PrintBulkWindows(services,' in s['external'], 'external A4 defers consent/read until Windows selected'
    assert '() => _services.History.BuildBulkBills(_user, ids)' in s['history'], 'bulk identities pinned'
    assert '() => _services.History.BuildReceipt(_user, selected.Id)' in s['history'], 'single bill exact ID, no period'
    assert 'Command="{Binding PrintWindowsCommand}"' in s['xaml'] and 'not a page-layout preview' in s['xaml'], 'explicit action, honest text preview'


def main():
    sources = {key: (ROOT / path).read_text(encoding='utf-8') for key, path in FILES.items()}
    contract(sources)
    mutations = [
        ('service', 'if (!authorize())', 'if (false)'),
        ('service', 'if (choosePrinter() != true)', 'if (false)'),
        ('service', 'if (!fresh.Ok || fresh.Value is null)', 'if (false)'),
        ('service', 'fresh.Value.Count == 0', 'false'),
        ('service', 'document.Lines.Count == 0', 'false'),
        ('service', 'job.Summary is null', 'false'),
        ('service', 'new[] { job.Summary }', 'job.Documents'),
        ('raw', 'A4 printing requires the Windows document printer', 'try raw'),
        ('windows', 'ReferenceEquals(services.CurrentUser, origin)', 'true'),
        ('windows', 'services.CheckInteractiveSession()', 'true'),
        ('windows', 'PageMediaSizeName.ISOA4', 'PageMediaSizeName.NorthAmericaLetter'),
        ('windows', 'UserPageRangeEnabled = false', 'UserPageRangeEnabled = true'),
        ('windows', 'dialog.PrintableAreaWidth, dialog.PrintableAreaHeight', '800, 1100'),
        ('windows', 'Background = Brushes.White', 'Background = Brushes.Black'),
        ('windows', 'new Run(line.Text)', 'new Run("cached")'),
        ('windows', 'BreakPageBefore = !first', 'BreakPageBefore = false'),
        ('windows', 'document.Copies', '1'),
        ('vm', 'var fresh = _rebuildDocument();', 'var fresh = ServiceResult<ReceiptDocument>.Success(_document!);'),
        ('vm', 'Cached documents are not sent to Windows.', 'reuse cached document'),
        ('door', 'DocumentPrintService.Select(fresh.Value, summary: true)', 'DocumentPrintService.Select(fresh.Value, summary: false)'),
        ('history', '() => _services.History.BuildReceipt(_user, selected.Id)', '() => _services.History.BuildReceipt(_user, 1)'),
        ('xaml', 'not a page-layout preview', 'exact page-layout preview'),
    ]
    for key, old, new in mutations:
        assert old in sources[key], old
        changed = dict(sources); changed[key] = changed[key].replace(old, new, 1)
        try:
            contract(changed)
        except (AssertionError, IndexError, ValueError):
            continue
        raise AssertionError('Mutation survived: ' + old)
    print(f'PASS Windows page print source contract; {len(mutations)} in-memory mutations rejected. NOT WPF/driver proof.')


if __name__ == '__main__':
    main()
