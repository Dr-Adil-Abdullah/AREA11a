#!/usr/bin/env python3
"""Lexical Apply mutations only. Sequential, exact restoration; NOT C#/WPF/provider proof."""
from pathlib import Path
import ast
import check_repo as checks
ROOT = Path(__file__).resolve().parents[1]


def run():
    paths = {
        'service': ROOT/'dotnet/Area11.Core/Services/StockTakeService.cs',
        'vm': ROOT/'dotnet/Area11.Desktop/ViewModels/StockTakeViewModel.cs',
        'model': ROOT/'dotnet/Area11.Core/Models/StockTakeApplyReceipt.cs',
        'form': ROOT/'dotnet/Area11.Core/Models/StockTakeSessionEditForm.cs',
    }
    raw = {p:p.read_bytes() for p in paths.values()}
    gate = (ROOT/'tools/check_repo.py').read_text().split('def check_stocktake_apply_intent():',1)[1].split('def check_stocktake_session_mutations():',1)[0]
    cases = []
    for node in ast.walk(ast.parse('def gate():'+gate)):
        if isinstance(node,ast.Call) and isinstance(node.func,ast.Name) and node.func.id=='need' and node.args[0].id in paths:
            p = paths[node.args[0].id]
            for element in node.args[1].elts:
                token = element.value; assert token in raw[p].decode(),token
                cases.append((p,token,'REMOVED_APPLY_CONTRACT'))
    cases += [(paths['service'],'}, outcome);','});'),
              (paths['service'],'RequireApplyEdit(connection, sessionId, expected);',''),
              (paths['service'],'var sheet = CaptureSessionEdit(connection, sessionId, reader);','var sheet = null;'),
              (paths['vm'],'_posting.AcknowledgeCommit();',''),
              (paths['vm'],'_posting.ObserveFailure(result);',''),
              (paths['vm'],'_reviewReady = false;',''),
              (paths['vm'],'_reviewReady = true;','')]
    # Last-status-before-reset order: move Apply's reset ahead of its message callback.
    old = '        SetStatus(message + (saved.Warnings.Count > 0 ? " " + string.Join(" ", saved.Warnings) : string.Empty), saved.Warnings.Count > 0);\n        _posting.CompleteReset();'
    new = '        _posting.CompleteReset();\n        SetStatus(message + (saved.Warnings.Count > 0 ? " " + string.Join(" ", saved.Warnings) : string.Empty), saved.Warnings.Count > 0);'
    cases = [(p,o,n) for p,o,n in cases if o!=n] + [(paths['vm'],old,new)]
    for method,previous in [('EditCount(bool clear)', ''), ('AddFoundOnce()', '        if (PinnedCountBlocksSession()) return;\n'),
                            ('CancelOnce()', '        if (PinnedCountBlocksSession()) return;\n'),
                            ('SearchFound()', '        if (CountPageBlocked()) return;\n'),
                            ('PrintSheet()', '        if (CountPageBlocked()) return;\n')]:
        prefix = 'private void ' + method + '\n    {\n' + previous
        cases.append((paths['vm'],prefix+'        if (!RequireReviewedSession()) return;',prefix))
    cases.append((paths['service'],'return _db.Snapshot(connection =>','return _db.Read(connection =>'))
    cases = list(dict.fromkeys(cases))
    try:
        checks.check_stocktake_apply_intent(); assert not checks.FAILURES,checks.FAILURES
        for p,old,new in cases:
            assert old in raw[p].decode(),old
            p.write_text(raw[p].decode().replace(old,new)); checks.FAILURES.clear();checks.REPORT.clear()
            checks.check_stocktake_apply_intent(); assert checks.FAILURES,'Survived '+old
            p.write_bytes(raw[p]);print('REJECT',p.name,repr(old))
    finally:
        for p,data in raw.items():p.write_bytes(data)
    assert all(p.read_bytes()==data for p,data in raw.items())
    print(f'PASS {len(cases)} Apply lexical mutations rejected;exact bytes restored.NOT runtime/provider/WPF proof.')


if __name__=='__main__':run()
