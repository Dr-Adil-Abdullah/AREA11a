#!/usr/bin/env python3
"""Explicit Windows print actions, page-preview-first and post-dialog current-reader contracts. NOT UI/printer execution."""
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VIEWS = {name: name + 'View.xaml' for name in (
    'Reorder', 'StockTake', 'Purchases', 'Expenses', 'Reports', 'Customers',
    'Recovery', 'Provisional', 'Shift', 'Returns')}
VIEWS['ProductHistory'] = 'ProductHistoryWindow.xaml'
VIEWS['SaleHistory'] = 'SaleHistoryView.xaml'
FILES = {name: 'dotnet/Area11.Desktop/ViewModels/' + name + 'ViewModel.cs' for name in VIEWS}
FILES.update({name + 'Xaml': 'dotnet/Area11.Desktop/Views/' + path for name, path in VIEWS.items()})
FILES.update(reader='dotnet/Area11.Core/Services/OrderPadPrintService.cs',
             external='dotnet/Area11.Desktop/WindowsExternalDocumentDoor.cs',
             printer='dotnet/Area11.Desktop/WindowsDocumentPrinter.cs')
CALLS = {
    'Reorder': '() => reader.Build(_user, selection)',
    'StockTake': '() => _services.StockTake.BuildSheetDocument(sessionId, _user, differencesOnly)',
    'Purchases': '() => _services.Purchases.BuildInvoiceDocument(purchaseId, _user)',
    'Expenses': '() => _services.CashOut.BuildVoucherDocument(kind, id, _user)',
    'Reports': 'WindowsExternalDocumentDoor.Sales(_services, _user)',
    'ProductHistory': 'WindowsExternalDocumentDoor.Product(_services, _user, _productId)',
    'Customers': '() => _services.Ledger.PaymentReceipt(_user, paymentId)',
    'Recovery': '() => _services.Recovery.SlipDocument(paymentId, _user)',
    'Provisional': '() => _services.ProvisionalReceipts.Build(code, _user)',
    'Shift': '_services.Shifts.CheckAccess(_user)',
    'Returns': '() => _services.ReturnReceipts.Build(code, _user)',
    'SaleHistory': '() => _services.History.BuildReturnReceipt(_user, code)',
}


def body(text, name='PrintWindows'):
    return text.split('private void ' + name + '()', 1)[1].split('\n    }', 1)[0]


def contract(s):
    for name in VIEWS:
        command = 'PrintReturnWindowsCommand' if name == 'SaleHistory' else 'PrintWindowsCommand'
        method = 'PrintReturnWindows' if name == 'SaleHistory' else 'PrintWindows'
        assert command + ' = new RelayCommand(' + method + ');' in s[name], name + ' command'
        assert 'Command="{Binding ' + command + '}"' in s[name + 'Xaml'], name + ' visible action'
        action = body(s[name], method)
        assert CALLS[name] in action, name + ' pinned post-dialog reader'
        assert not any(token in action for token in ('.Printer.Print(', '.Save(', '.Create(', '.Collect(', '.Apply(', '.Handover(')), name + ' no raw fallback/posting'
        if name == 'SaleHistory':
            # The return reprint keeps the reprint-audit after the actual print; the owner's 11-route
            # preview-first list (2026-12-02) deliberately does not include it.
            assert 'WindowsDocumentPrinter.ResultMessage(printed)' in action, name + ' no physical delivery claim'
        else:
            assert 'Print preview closed.' in action, name + ' preview first, page then prints from the preview'
            assert 'WindowsDocumentPrinter.PrintSingle' not in action, name + ' no direct-to-driver bypass'
            if name not in ('Reports', 'ProductHistory'):
                assert 'PrintPreviewDoor.Show(_services, built.Value,' in action, name + ' preview door is the only path'
                assert 'Print preview closed.' in action and 'SetStatus(' in action, name + ' page status never claims a submission'
    for name, tokens in {
        'StockTake': ('CountPageBlocked()', 'RequireReviewedSession()', 'var sessionId = session.Id;', 'var differencesOnly = DifferencesOnly;', '_postingInProgress = true;', 'finally { _postingInProgress = false; }'),
        'Purchases': ('if (_saveInProgress)', 'var purchaseId = _lastPurchaseId;'),
        'Expenses': ('var kind = row.Kind;', 'var id = row.Id;'),
        'Reorder': ('if (!CanSend)', 'new OrderPadPrintSelection(', '.ToArray();'),
        'Customers': ('_collectInProgress', 'var paymentId = LastPaymentId;'),
        'Recovery': ('IsBusy', 'var paymentId = _lastPaymentId;'),
        'Provisional': ('RefusePendingPosting()', 'var code = SelectedEntry.Code;'),
        'Shift': ('var handover = _lastHandover;', '_services.HandoverSlips.Build(handover)'),
        'Returns': ('if (_returnInProgress)', 'var code = _lastWindowsReturnCode;'),
        'SaleHistory': ('var row = SelectedReturn;', 'row.Code', 'if (!printed.Ok)', 'RecordReturnReprint(_user, code)')
    }.items():
        action = body(s[name], 'PrintReturnWindows' if name == 'SaleHistory' else 'PrintWindows')
        assert all(token in action for token in tokens), name + ' guard/identity/read-only state'
    external = s['external']
    assert 'WindowsDocumentPrinter.PrintSingle' not in external, 'port 9 (ج): external A4 routes are page-preview-first'
    assert external.count('PrintPreviewDoor.Show(services, built.Value, Rebuild);') == 2, 'preview door, fresh rebuild per click, both external outputs'
    assert external.count('ExternalDocumentDoor.ChoosePeriod()') == 2 and external.count('if (period is null)') == 2, 'fresh period/cancel both external outputs'
    assert 'services.ExternalDocuments.Sales(user, period)' in external and 'services.ExternalDocuments.Product(user, productId, period)' in external, 'only approved allowlisted projection'
    assert not any(token in external for token in ('services.Reports.', 'services.ProductHistory.', '.BuildCsv(', '.Statement(')), 'no internal external-output bypass'
    helper = s['printer'].split('public static ServiceResult PrintSingle(', 1)[1].split('public static string ResultMessage', 1)[0]
    assert 'Print(services, () =>' in helper and 'var fresh = rebuild();' in helper and '!fresh.Ok || fresh.Value is null' in helper, 'single reader deferred, failure closed'
    reader = s['reader']
    for token in ('_db.Snapshot(connection =>', 'SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Reorder)',
                  '!double.IsFinite(line.Quantity)', 'line.Quantity <= 0', '.Distinct().Count() != selection.Count',
                  'line.SupplierId).Distinct().Count() != 1', 'JsonSerializer.Deserialize<bool>(enabled)',
                  'p.active=1', 'json_each(@idsJson)', 'current.BaseUnit != wanted.BaseUnit',
                  'current.BoxStrips != wanted.BoxStrips', 'current.StripTablets != wanted.StripTablets',
                  'current.SupplierId != wanted.SupplierId', 'Name = current.Name', 'Quantity = wanted.Quantity',
                  '_reorder.BuildPadDocument(lines, rows[selection[0].ProductId].SupplierName)'):
        assert token in reader, 'current order boundary: ' + token
    assert not any(token in reader for token in ('.Tx(', '.Execute(', 'RecordOrder(', 'CostPaisa', 'ProfitPaisa')), 'read-only cost-free order projection'


def main():
    sources = {key: (ROOT / path).read_text(encoding='utf-8') for key, path in FILES.items()}
    contract(sources)
    mutations = [(name, token, '/* removed current reader */') for name, token in CALLS.items()]
    mutations += [
        ('StockTake', 'var differencesOnly = DifferencesOnly;', 'var differencesOnly = false;'),
        ('StockTake', 'finally { _postingInProgress = false; }', 'finally { }'),
        ('Purchases', 'if (_saveInProgress)', 'if (false)'),
        ('Expenses', 'var id = row.Id;', 'var id = 1;'),
        ('Provisional', 'RefusePendingPosting()', 'false'),
        ('Returns', 'if (_returnInProgress)', 'if (false)'),
        ('SaleHistory', 'RecordReturnReprint(_user, code)', 'RecordReturnReprint(_user, "RET-1")'),
        ('ReportsXaml', 'Command="{Binding PrintWindowsCommand}"', 'Command="{Binding PrintCommand}"'),
        ('external', 'ExternalDocumentDoor.ChoosePeriod()', 'null'),
        ('external', 'services.ExternalDocuments.Product(user, productId, period)', 'services.ProductHistory.Load(user, productId)'),
        ('external', 'PrintPreviewDoor.Show(services, built.Value, Rebuild);', ''),
        ('Purchases', 'Print preview closed.', 'Submitted to the selected queue.'),
        ('Customers', 'PrintPreviewDoor.Show(_services, built.Value,', 'WindowsDocumentPrinter.PrintSingle(_services,'),
        ('printer', 'var fresh = rebuild();', 'var fresh = cached;'),
        ('reader', 'SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Reorder);', ''),
        ('reader', '!double.IsFinite(line.Quantity)', 'false'),
        ('reader', 'current.BaseUnit != wanted.BaseUnit', 'false'),
        ('reader', 'current.BoxStrips != wanted.BoxStrips', 'false'),
        ('reader', 'current.StripTablets != wanted.StripTablets', 'false'),
        ('reader', 'current.SupplierId != wanted.SupplierId', 'false'),
        ('reader', 'Name = current.Name', 'Name = "cached"'),
        ('reader', 'Quantity = wanted.Quantity', 'Quantity = 1'),
        ('reader', 'p.active=1', '1=1'),
    ]
    for key, old, new in mutations:
        assert old in sources[key], old
        changed = dict(sources)
        start = sources[key].index('private void ' + ('PrintReturnWindows' if key == 'SaleHistory' else 'PrintWindows') + '()') if key in VIEWS else 0
        assert old in sources[key][start:], old
        changed[key] = sources[key][:start] + sources[key][start:].replace(old, new, 1)
        try:
            contract(changed)
        except (AssertionError, IndexError, ValueError):
            continue
        raise AssertionError('Mutation survived: ' + old)
    print(f'PASS direct Windows print source contract; {len(mutations)} in-memory mutations rejected. NOT UI/printer proof.')


if __name__ == '__main__':
    main()
