#!/usr/bin/env python3
"""PT104 lexical/order mutations; sequential/exact restoration,NOT runtime proof."""
from pathlib import Path
import ast
import check_repo as checks
ROOT=Path(__file__).resolve().parents[1]


def run():
    paths={'service':ROOT/'dotnet/Area11.Core/Services/StockTakeService.cs',
           'vm':ROOT/'dotnet/Area11.Desktop/ViewModels/StockTakeViewModel.cs'}
    originals={k:p.read_bytes() for k,p in paths.items()}
    texts={k:v.decode() for k,v in originals.items()}
    gate=(ROOT/'tools/check_repo.py').read_text().split('def check_stocktake_print_read():',1)[1].split('def check_stocktake_scope_apply():',1)[0]
    cases=[]
    for node in ast.walk(ast.parse('def gate():'+gate)):
        if isinstance(node,ast.Call) and isinstance(node.func,ast.Name) and node.func.id=='need':
            key='service' if node.args[0].id=='doc' else 'vm'
            for literal in node.args[1].elts:
                old=literal.value;assert old in texts[key],old
                cases.append((key,old,'REMOVED_PRINT_READ_CONTRACT'))
    cases += [('service','return _db.Snapshot(connection =>','return _db.Read(connection =>'),
              ('vm','_emptyReviewVerified && History.Count == 0','History.Count == 0'),
              ('vm','_emptyReviewVerified = false;','_emptyReviewVerified = true;'),
              ('vm','var differencesOnly = DifferencesOnly;','var differencesOnly = false;'),
              ('vm','_services.Printer.Print(document.Value)','_services.Printer.Print(document.Value); _posting.CompleteReset()')]
    cases=list(dict.fromkeys(cases))
    try:
        checks.check_stocktake_print_read();assert not checks.FAILURES,checks.FAILURES
        for key,old,new in cases:
            paths[key].write_text(texts[key].replace(old,new));checks.FAILURES.clear();checks.REPORT.clear()
            checks.check_stocktake_print_read();assert checks.FAILURES,'Survived '+old
            paths[key].write_bytes(originals[key]);print('REJECT',key,repr(old))
    finally:
        for key,p in paths.items():p.write_bytes(originals[key])
    assert all(p.read_bytes()==originals[k] for k,p in paths.items())
    print('PASS',len(cases),'StockTake print/read lexical mutations rejected;exact sources restored.NOT C#/WPF/spooler execution.')


if __name__=='__main__':run()
