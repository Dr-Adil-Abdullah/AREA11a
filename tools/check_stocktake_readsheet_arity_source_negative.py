#!/usr/bin/env python3
"""In-memory ReadSheet argument regressions;no source edits,NOT C# compilation."""
from pathlib import Path
import hashlib,re
import check_repo as checks
ROOT=Path(__file__).resolve().parents[1]


def run():
    p=ROOT/'dotnet/Area11.Core/Services/StockTakeService.cs';raw=p.read_bytes();source=raw.decode()
    checks.check_stocktake_readsheet_arity(source);assert not checks.FAILURES,checks.FAILURES
    mutations=[]
    for match in re.finditer(r'\bReadSheet\(([^()]*)\)',source):
        if match[1].lstrip().startswith('SqliteConnection '):continue
        args=checks._split_arguments(match[1]);assert len(args)==3
        mutations.append(('omit third argument at line '+str(source.count('\n',0,match.start())+1),
            source[:match.start()]+'ReadSheet('+', '.join(args[:2])+')'+source[match.end():]))
    assert len(mutations)==4
    old='loaded ?? ReadSheet(connection, context.SessionId, false).Single(row => row.Id == lineId)'
    mutations += [('filter count editor to differences (not full sheet)',source.replace(old,old.replace(', false)',', true)'))),
                  ('hide required-bool contract behind default',source.replace('int sessionId, bool differencesOnly)\n    {\n        var lines = _db.Query<StockTakeLine>',
                    'int sessionId, bool differencesOnly = false)\n    {\n        var lines = _db.Query<StockTakeLine>')),
                  ('remove count-editor full-sheet call',source.replace(old,'loaded!'))]
    for label,mutated in mutations:
        assert mutated!=source,label
        checks.FAILURES.clear();checks.REPORT.clear();checks.check_stocktake_readsheet_arity(mutated)
        assert checks.FAILURES,'Survived '+label
        print('REJECT',label)
    assert p.read_bytes()==raw
    print('PASS',len(mutations),'ReadSheet argument/explicit-full-sheet source mutations rejected,in-memory only.NOT C#/4033-suite execution.')
    print('ServiceSHA256',hashlib.sha256(raw).hexdigest())


if __name__=='__main__':run()
