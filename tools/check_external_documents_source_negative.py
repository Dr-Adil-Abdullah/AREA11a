#!/usr/bin/env python3
"""External projection/period/output contracts. In-memory mutations only, not WPF proof."""
from pathlib import Path
import re

ROOT = Path(__file__).resolve().parents[1]
FILES = {
    'models': 'dotnet/Area11.Core/Models/ExternalDocumentModels.cs',
    'service': 'dotnet/Area11.Core/Services/ExternalDocumentService.cs',
    'door': 'dotnet/Area11.Desktop/ExternalDocumentDoor.cs',
    'window': 'dotnet/Area11.Desktop/Views/ExternalPeriodWindow.xaml.cs',
    'xaml': 'dotnet/Area11.Desktop/Views/ExternalPeriodWindow.xaml',
    'preview': 'dotnet/Area11.Desktop/ViewModels/PrintPreviewViewModel.cs',
    **{name: f'dotnet/Area11.Desktop/ViewModels/{name}ViewModel.cs' for name in ('Customers', 'Suppliers', 'Reports', 'ProductHistory', 'SaleHistory')},
}


def contract(s):
    models, service, door = (s[name] for name in ('models', 'service', 'door'))
    props = re.findall(r'public\s+([\w?<>]+)\s+(\w+)\s*\{\s*get;', models)
    assert props, 'explicit data properties'
    assert not any(re.search(r'profit|lifetime', name, re.I) for _, name in props), 'no forbidden external fields'
    assert not any(kind in {'CustomerPage', 'SupplierPage', 'CustomerSummary', 'SupplierSummary', 'SalesReport', 'ReportTotals', 'ProductHistory'} for kind, _ in props), 'no internal object retained'
    assert not re.search(r'profit_paisa|profitPaisa|ProfitPaisa|LifetimePaisa|cost_paisa_at_sale', service), 'query allowlist, not hidden columns'
    assert all(token not in service for token in ('.Page(', '.Load(', '.BuildDocument(', '.BuildCsv(', '.Tx(', '_db.Execute(')), 'no internal projection reuse or posting'
    assert service.count('RequireCurrentPeriod(period);') == 3, 'every read has a required fresh period'
    assert service.count('_db.Snapshot(connection =>') == 3, 'one snapshot per account/report/history'
    assert 'LedgerReadAccess.Require(_db, connection, _permissions, user, supplier ? Modules.Suppliers : Modules.Customers)' in service, 'current account/session authorization'
    assert 'SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Reports)' in service, 'current reports access'
    assert 'SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Products)' in service, 'current products access'
    assert 'if (csv) BulkDataAccess.Require(' in service and 'CostPolicy.CanSee(' in service, 'CSV and cost restrictions retained'
    before = 'if (day < period.Start) { previous = running; continue; }'
    after = 'if (day > period.End) { after = checked(after + change); continue; }'
    assert before in service and after in service, 'strict before/after, inclusive selected dates'
    assert 'if (day > period.AsOf) continue;' in service, 'after section stops today'
    assert service.index(before) < service.index(after) < service.index('Goods = ReadSelectedGoods('), 'no outside details are queried/projected'
    assert 'item.CreditPaisa > 0 && running < 0) running = 0;' in service, 'customer return replay clamp'
    assert 'PreviousBalancePaisa = previous, SubsequentChangePaisa = after' in service, 'only allowed outside scalars'
    assert 'HistoryNeedsReview = running != partner.StoredPaisa' in service and 'if (data.HistoryNeedsReview)' in service, 'existing history mismatch warning retained without stored amount disclosure'
    assert 'period.AsOfDate != Clock.Today()' in service, 'expired consent fails closed'
    assert 'end.AddDays(-6)' in models and 'if (start > end)' in models and 'end > today' in models, 'date semantics'
    assert 'if (!Enum.IsDefined(choice))' in models, 'no unknown/all-time choice'
    assert 'window.ShowDialog() == true ? window.Period : null' in door, 'explicit consent only'
    assert door.count('var period = ChoosePeriod(') == 4 and door.count('if (period is null)') == 4, 'all four output branches prompt/cancel'
    assert 'new ExternalPeriodWindow(seedMonth)' in door and 'خبردار' in s['xaml'], 'warning visible in fresh window'
    assert 'ShowBulk(services, job.Value, () => PrepareAccounts(' in door, 'preview print rebuilds'
    preview = s['preview'].split('private void Print()', 1)[1].split('private void PrintWindows()', 1)[0]
    assert preview.index('var fresh = _rebuildExternal();') < preview.index('_services.Printer.Print('), 'fresh external read before spool'
    assert 'PreviewText = string.Empty;' in preview and 'return; // Never fall back' in preview, 'no cached print on cancel/revocation'
    for name, supplier in (('Customers', 'false'), ('Suppliers', 'true')):
        vm = s[name]
        assert 'ExternalDocumentDoor.PrintAccounts(' in vm and 'preview: true' in vm, 'single/bulk/preview route'
        assert f'ExternalDocumentDoor.ShareAccount(_services, _user, Selected.Id, supplier: {supplier})' in vm, 'current external account share'
        assert not re.search(r'\.Statement\(|\.BuildBulkStatements\(|BuildCustomerProfile\(|BuildSupplierProfile\(|WhatsAppFlow.Send\(', vm), 'no legacy internal account output route'
        for name_method in ('PrintStatement', 'PrintBulk', 'Preview', 'SendStatementOnWhatsApp', 'SendProfileOnWhatsApp'):
            body = vm.split('private void ' + name_method + '(', 1)[1].split('\n    }', 1)[0]
            assert 'if (!UpdateAccess()) return;' in body, 'initial current access check'
    assert 'seedMonth: StatementMonth' in s['Customers'], 'monthly alternative retained, explicit confirmation still required'
    assert 'ExternalDocumentDoor.Sales(' in s['Reports'] and '_services.Reports.BuildDocument(' not in s['Reports'], 'internal report cannot travel'
    hist = s['ProductHistory']
    assert 'ExternalDocumentDoor.Product(' in hist and '_services.ProductHistory.BuildDocument(' not in hist and '_services.ProductHistory.BuildCsv(' not in hist, 'internal history cannot travel'
    assert hist.count('_services.ExternalDocuments.Product(_user, _productId, period, csv: true)') == 2, 'CSV rereads after file dialog'
    assert 'ExternalDocumentService.ProductCsv(data.Value)' in hist, 'CSV has its own safe model'
    bill_reads = re.findall(r'_services.History.BuildReceipt\(_user, ([^)]+)\)', s['SaleHistory'])
    assert bill_reads and all(argument in ('Selected.Id', 'selected.Id') for argument in bill_reads) and 'ExternalDocumentDoor' not in s['SaleHistory'], 'single bill still exact ID with no period'


def main():
    sources = {key: (ROOT / path).read_text(encoding='utf-8') for key, path in FILES.items()}
    contract(sources)
    mutations = [
        ('models', 'long BillsPaisa', 'long LifetimePaisa'),
        ('models', 'long ReturnsPaisa', 'long ProfitPaisa'),
        ('service', 'RequireCurrentPeriod(period);', ''),
        ('service', 'LedgerReadAccess.Require(_db, connection, _permissions, user, supplier ? Modules.Suppliers : Modules.Customers);', ''),
        ('service', 'day < period.Start', 'day <= period.Start'),
        ('service', 'day > period.End', 'day >= period.End'),
        ('service', 'if (day > period.AsOf) continue;', ''),
        ('service', 'after = checked(after + change)', 'after = running'),
        ('service', 'PreviousBalancePaisa = previous', 'PreviousBalancePaisa = running'),
        ('service', 'item.CreditPaisa > 0 && running < 0) running = 0;', 'item.CreditPaisa > 0 && running < 0) running = -1;'),
        ('service', 'period.AsOfDate != Clock.Today()', 'false'),
        ('service', 'HistoryNeedsReview = running != partner.StoredPaisa', 'HistoryNeedsReview = false'),
        ('models', 'end.AddDays(-6)', 'end.AddDays(-7)'),
        ('models', 'if (!Enum.IsDefined(choice))', 'if (false)'),
        ('door', 'if (period is null)', 'if (false)'),
        ('door', 'window.ShowDialog() == true ? window.Period : null', 'window.Period'),
        ('door', 'ShowBulk(services, job.Value, () => PrepareAccounts(', 'ShowBulk(services, job.Value, () => UnsafeAccounts('),
        ('preview', 'var fresh = _rebuildExternal();', 'var fresh = CachedJob();'),
        ('preview', 'PreviewText = string.Empty;', ''),
        ('Reports', 'ExternalDocumentDoor.Sales(', '_services.Reports.BuildDocument('),
        ('ProductHistory', 'ExternalDocumentService.ProductCsv(data.Value)', '_services.ProductHistory.BuildCsv(_user, _productId)'),
        ('SaleHistory', '_services.History.BuildReceipt(_user, Selected.Id)', '_services.History.BuildReceipt(_user, 1)'),
    ]
    for key, old, new in mutations:
        assert old in sources[key], old
        mutated = dict(sources); mutated[key] = mutated[key].replace(old, new, 1)
        try:
            contract(mutated)
        except (AssertionError, IndexError, ValueError):
            continue
        raise AssertionError('Mutation survived: ' + old)
    print(f'PASS external document source contract; {len(mutations)} in-memory mutations rejected. NOT WPF/runtime proof.')


if __name__ == '__main__':
    main()
