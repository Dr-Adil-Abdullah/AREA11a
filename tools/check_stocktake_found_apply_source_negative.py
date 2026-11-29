#!/usr/bin/env python3
"""Saved-Found Apply lexical mutations; sequential only/exact restore. NOT runtime proof."""
from pathlib import Path
import ast
import check_repo as checks
ROOT=Path(__file__).resolve().parents[1]


def run():
    p=ROOT/'dotnet/Area11.Core/Services/StockTakeService.cs';raw=p.read_bytes();text=raw.decode()
    gate=(ROOT/'tools/check_repo.py').read_text().split('def check_stocktake_found_apply_preflight():',1)[1].split('def check_stocktake_found_eligibility():',1)[0]
    cases=[]
    for node in ast.walk(ast.parse('def gate():'+gate)):
        if isinstance(node,ast.Call) and isinstance(node.func,ast.Name) and node.func.id=='need':
            for element in node.args[1].elts:
                token=element.value;assert token in text,token
                cases.append((token,'REMOVED_SAVED_FOUND_APPLY_CONTRACT'))
    call='        foreach (var line in lines)\n            RequireUnbatchedFound(connection, line);'
    cases += [('SELECT EXISTS(SELECT 1 FROM batches WHERE product_id=@productId);',
               'SELECT EXISTS(SELECT 1 FROM batches WHERE product_id=@productId AND active=1);'),
              ('if (line.BatchId.HasValue) return;', 'if (line.BatchId.HasValue || line.CountedQtyBase <= 0) return;'),
              (call, '        foreach (var line in lines)\n            if (line.CountedQtyBase > 0) RequireUnbatchedFound(connection, line);'),
              (call,'')]
    cases=list(dict.fromkeys(cases))
    try:
        checks.check_stocktake_found_apply_preflight();assert not checks.FAILURES,checks.FAILURES
        for old,new in cases:
            p.write_text(text.replace(old,new));checks.FAILURES.clear();checks.REPORT.clear()
            checks.check_stocktake_found_apply_preflight();assert checks.FAILURES,'Survived '+old
            p.write_bytes(raw);print('REJECT',repr(old))
        # Deliberately move the whole preflight below the posting timestamp: forbidden ordering.
        moved=text.replace(call,'',1).replace('        var stamp = Clock.Now();\n        var shortPaisa',
              '        var stamp = Clock.Now();\n'+call+'\n        var shortPaisa',1)
        assert moved!=text;p.write_text(moved);checks.FAILURES.clear();checks.REPORT.clear()
        checks.check_stocktake_found_apply_preflight();assert checks.FAILURES,'Survived moved preflight'
        print('REJECT moved whole-set preflight after posting timestamp')
    finally:p.write_bytes(raw)
    assert p.read_bytes()==raw
    print(f'PASS {len(cases)+1} saved-Found Apply lexical mutations rejected;exact source restored.NOT runtime/provider/WPF proof.')


if __name__=='__main__':run()
