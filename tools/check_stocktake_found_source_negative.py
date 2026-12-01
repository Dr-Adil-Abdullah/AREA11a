#!/usr/bin/env python3
"""D-121 lexical mutation checks; sequential only, exact restoration; NOT runtime proof."""
from pathlib import Path
import ast
import check_repo as checks
ROOT = Path(__file__).resolve().parents[1]


def run():
    paths = {'service': ROOT/'dotnet/Area11.Core/Services/StockTakeService.cs',
             'vm': ROOT/'dotnet/Area11.Desktop/ViewModels/StockTakeViewModel.cs',
             'search': ROOT/'dotnet/Area11.Desktop/ViewModels/StockTakeViewModel.cs'}
    raw = {p:p.read_bytes() for p in paths.values()}
    gate = (ROOT/'tools/check_repo.py').read_text().split('def check_stocktake_found_eligibility():',1)[1].split('def check_stocktake_apply_intent():',1)[0]
    cases=[]
    for node in ast.walk(ast.parse('def gate():'+gate)):
        if isinstance(node,ast.Call) and isinstance(node.func,ast.Name) and node.func.id=='need' and node.args[0].id in paths:
            p=paths[node.args[0].id]
            for element in node.args[1].elts:
                token=element.value;assert token in raw[p].decode(),token
                cases.append((p,token,'REMOVED_FOUND_ELIGIBILITY_CONTRACT'))
    service=paths['service'];vm=paths['vm']
    cases += [(service,'AND NOT EXISTS (SELECT 1 FROM batches b WHERE b.product_id=p.id)',
                       'AND NOT EXISTS (SELECT 1 FROM batches b WHERE b.product_id=p.id AND b.active=1)'),
              (service,'ReadFoundProducts(connection, sessionId, productId, string.Empty).Count != 1',
                       'ReadFoundProducts(connection, sessionId, productId, string.Empty).Count < 0'),
              (vm,'            _foundSearchReady = true; // Only after every collection/property/status callback finished.',
                   ''),
              (vm,'            SetStatus(Found.Count == 0','            _foundSearchReady = true;\n            SetStatus(Found.Count == 0')]
    cases=list(dict.fromkeys(cases))
    try:
        checks.check_stocktake_found_eligibility();assert not checks.FAILURES,checks.FAILURES
        for p,old,new in cases:
            assert old in raw[p].decode(),old
            p.write_text(raw[p].decode().replace(old,new));checks.FAILURES.clear();checks.REPORT.clear()
            checks.check_stocktake_found_eligibility();assert checks.FAILURES,'Survived '+old
            p.write_bytes(raw[p]);print('REJECT',p.name,repr(old))
    finally:
        for p,data in raw.items():p.write_bytes(data)
    assert all(p.read_bytes()==data for p,data in raw.items())
    print(f'PASS {len(cases)} Found lexical mutations rejected;exact bytes restored.NOT runtime/provider/WPF proof.')


if __name__=='__main__':run()
