#!/usr/bin/env python3
"""Count-edit lexical mutations only. Run sequentially; restores exact source bytes."""
from pathlib import Path
import ast
import check_repo as checks
ROOT = Path(__file__).resolve().parents[1]


def run():
    paths = {
        'service': ROOT/'dotnet/Area11.Core/Services/StockTakeService.cs',
        'migration': ROOT/'dotnet/Area11.Core/Data/Migrations/039_stock_take_count_edit.sql',
        'vm': ROOT/'dotnet/Area11.Desktop/ViewModels/StockTakeViewModel.cs',
        'model': ROOT/'dotnet/Area11.Core/Models/StockTakeCountEditForm.cs',
    }
    raw = {p:p.read_bytes() for p in paths.values()}
    gate = (ROOT/'tools/check_repo.py').read_text().split('def check_stocktake_count_edit():',1)[1].split('def check_stocktake_stock_guard():',1)[0]
    cases = []
    for node in ast.walk(ast.parse('def gate():'+gate)):
        if isinstance(node,ast.Call) and isinstance(node.func,ast.Name) and node.func.id=='need':
            p = paths[node.args[0].id]
            for element in node.args[1].elts:
                token = element.value; assert token in raw[p].decode(),token
                cases.append((p,token,'REMOVED_COUNT_EDIT_CONTRACT'))
    cases += [(paths['service'],'}, outcome);','});'),
              (paths['vm'],'_posting.AcknowledgeCommit();',''),
              (paths['vm'],'AdoptCountEdit(saved);','ReloadSheet();'),
              (paths['vm'],'private void Count() => RunPosting(() => EditCount(false));','private void Count() => EditCount(false);')]
    cases = list(dict.fromkeys(cases))
    try:
        checks.check_stocktake_count_edit(); assert not checks.FAILURES,checks.FAILURES
        for p,old,new in cases:
            assert old in raw[p].decode(),old
            p.write_text(raw[p].decode().replace(old,new)); checks.FAILURES.clear();checks.REPORT.clear()
            checks.check_stocktake_count_edit(); assert checks.FAILURES,'Survived '+old
            p.write_bytes(raw[p]);print('REJECT',p.name,repr(old))
    finally:
        for p,data in raw.items():p.write_bytes(data)
    assert all(p.read_bytes()==data for p,data in raw.items())
    print(f'PASS {len(cases)} count-edit lexical mutations rejected;exact bytes restored.NOT runtime/provider/WPF proof.')


if __name__=='__main__':run()
