# PT-105 — reproducible bounded source inventory

2026-11-10; documentation-only audit of v0.157.0 source. Run this script from the repository root with Python. It only reads source and prints an inventory/assertion result;no SQL or C# service executes.

**Limits:**37 lexical/source-order assertions are NOT compiler/type/authorization/transaction/provider/WPF/printer execution. The22 public methods and12 Desktop call-sites are a source inventory,not proof that no alternate runtime path can ever exist. The305 Fact/InlineData cases are WRITTEN/UNRUN in9 StockTake-named files and are a subset of4033,not extra passing tests. No dynamic theory sources were found in these9 files. Existing static/negative/SQL tools are executed separately and have their own limits.

Fixture SHA256 `9f5487befcce1d85ac77da5cdcf39b93c457d234e8b79310e27f176d3ebe6fcc`. The output contains the audited service/ViewModel SHA256 values.

## Runnable read-only audit

```python
from pathlib import Path
import re,hashlib
R=Path.cwd();service=R/'dotnet/Area11.Core/Services/StockTakeService.cs';view=R/'dotnet/Area11.Desktop/ViewModels/StockTakeViewModel.cs'
s=service.read_text();v=view.read_text();points=[]
def check(label,ok):
 assert ok,label
 points.append(label);print('SOURCE',label)
public=list(re.finditer(r'^    public (?!StockTakeService\()[^\n]*?\s(\w+)\(',s,re.M))
names=[m[1] for m in public]
def method(name):
 i=names.index(name);return s[public[i].start():public[i+1].start() if i+1<len(public) else s.index('    private static ServiceResult CountEditFailure',public[i].start())]
expected={'Open','AddFound','Count','ClearCount','Apply','Cancel','Current','History','Sheet','BuildSheetDocument','NotOnSheet','LoadFound','ApplyChecked','LoadReview','OpenChecked','AddFoundChecked','CancelChecked','LoadSessionEdit','LoadCancelEdit','CountChecked','ClearCountChecked','LoadCountEdit'}
check('22 public methods inventoried,constructor excluded',len(names)==22 and set(names)==expected)
for n in ('Open','AddFound','Count','ClearCount','Apply','Cancel'):
 b=method(n)
 check(n+':observed write transaction and failure boundary',all(t in b for t in ('new TransactionOutcome()', '_db.Tx', '}, outcome);', 'catch (ValidationException exception)', 'catch (Exception exception)')))
 check(n+':current authorized writer before service writes',('RequireSessionManager(connection, user)' if n=='Cancel' else 'SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.StockTake)') in b)
for n in ('AddFound','Count','ClearCount','Apply','Cancel'):
 check(n+'Checked:nonnull expected and shared legacy implementation', 'if (expected is null)' in method(n+'Checked') and 'return '+n+'(user,' in method(n+'Checked'))
check('OpenChecked:new pinned open intent delegates,not an existing-sheet CAS','Open(user, room, categoryId, note);' in method('OpenChecked'))
calls=re.findall(r'_services\.StockTake\.(\w+)\(',v)
check('Desktop12 callsites/11 unique APIs,no legacy fail-empty reads',len(calls)==12 and len(set(calls))==11 and not set(calls)&{'Current','History','Sheet','NotOnSheet','Open','AddFound','Count','ClearCount','Apply','Cancel'})
check('Desktop composition enables proof','Database.Sessions.Enable();' in (R/'dotnet/Area11.Desktop/AppServices.cs').read_text())
check('Apply current Owner plus authorization/version before posting', 'if (user is null || !user.IsOwner)' in method('Apply') and method('Apply').index('RequireApplyEdit(')<method('Apply').index('var result = ApplyInside('))
a=s.split('private ServiceResult<StockTakeResult> ApplyInside(',1)[1].split('public ServiceResult Cancel(',1)[0]
order=['if (!session.IsOpen)','i.counted_qty_base IS NOT NULL','RequireFrozenStock(connection, line);','RequireUnbatchedFound(connection, line);','RequireCurrentScope(connection, sessionId, line);','var stamp = Clock.Now();','if (counted <= 0)','INSERT INTO batches','UPDATE batches SET qty_base','INSERT INTO stock_movements','UPDATE stock_takes','_audit.Record(connection']
pos=[a.find(x) for x in order];check('D120/D121/D122 entire counted-set preflights before zero skip/all posting writes',min(pos)>=0 and pos==sorted(pos))
check('All four edit scopes preserve disabled-host null-CAS compatibility',s.count('if (expected is null && !_db.Sessions.Enabled) return;')==4)
check('Legacy read boundary remains explicitly fail-empty compatibility', 'catch (ValidationException) { return null; }' in method('Current') and 'catch (ValidationException) { return new List<StockTakeSession>(); }' in method('History') and 'catch (ValidationException) { return new List<StockTakeLine>(); }' in method('Sheet'))
for n in ('LoadReview','LoadSessionEdit','LoadCancelEdit','LoadCountEdit','LoadFound','BuildSheetDocument'):
 check(n+':snapshot and explicit failure result','_db.Snapshot(' in method(n) and 'catch (ValidationException exception)' in method(n) and '.Fail(' in method(n))
check('Session review defensive copies explicit','public StockTakeSession Session => CopySession(_session);' in (R/'dotnet/Area11.Core/Models/StockTakeSessionEditForm.cs').read_text())
check('Verified empty has one success-only setter',v.count('_emptyReviewVerified = true;')==1 and 'EmptyPage.When(_emptyReviewVerified && History.Count == 0, "Stock-take")' in v)
p=v.split('private void PrintSheet()',1)[1].split('private void RaiseSession()',1)[0]
check('Print local try/finally,no posting ack/reset','finally { _postingInProgress = false; }' in p and '_posting.' not in p)
a=v.split('private void ApplyOnce()',1)[1].split('private void Cancel()',1)[0]
check('Apply retain receipt/consume input/status before CompleteReset',a.index('_appliedReceipt = saved;')<a.index('_openNote = string.Empty;')<a.index('SetStatus(message')<a.index('_posting.CompleteReset();'))
check('Scope/category field remains exact saved ID and NULL wildcard',"AND (t.room IS NULL OR IFNULL(p.room, '')=t.room)" in s and 'AND (t.category_id IS NULL OR p.category_id=t.category_id)' in s)
counts={p.name:len(re.findall(r'\[(?:Fact|InlineData)(?:\(|\])',p.read_text())) for p in sorted((R/'dotnet/Area11.Tests').glob('StockTake*Tests.cs'))}
check('9 StockTake-named testfiles/305 written cases,no dynamic theory sources',len(counts)==9 and sum(counts.values())==305 and all('[MemberData' not in p.read_text() and '[ClassData' not in p.read_text() for p in (R/'dotnet/Area11.Tests').glob('StockTake*Tests.cs')))
print('PUBLIC',','.join(names));print('DESKTOP',','.join(calls))
for name,count in counts.items():print('WRITTEN_UNRUN',name,count)
print('PASS',len(points),'bounded source assertions.NOT C# compilation/service/provider/WPF execution;4033 suite UNRUN.')
for p in (service,view):print('SHA256',str(p.relative_to(R)),hashlib.sha256(p.read_bytes()).hexdigest())
```

## Exact output

```text
SOURCE 22 public methods inventoried,constructor excluded
SOURCE Open:observed write transaction and failure boundary
SOURCE Open:current authorized writer before service writes
SOURCE AddFound:observed write transaction and failure boundary
SOURCE AddFound:current authorized writer before service writes
SOURCE Count:observed write transaction and failure boundary
SOURCE Count:current authorized writer before service writes
SOURCE ClearCount:observed write transaction and failure boundary
SOURCE ClearCount:current authorized writer before service writes
SOURCE Apply:observed write transaction and failure boundary
SOURCE Apply:current authorized writer before service writes
SOURCE Cancel:observed write transaction and failure boundary
SOURCE Cancel:current authorized writer before service writes
SOURCE AddFoundChecked:nonnull expected and shared legacy implementation
SOURCE CountChecked:nonnull expected and shared legacy implementation
SOURCE ClearCountChecked:nonnull expected and shared legacy implementation
SOURCE ApplyChecked:nonnull expected and shared legacy implementation
SOURCE CancelChecked:nonnull expected and shared legacy implementation
SOURCE OpenChecked:new pinned open intent delegates,not an existing-sheet CAS
SOURCE Desktop12 callsites/11 unique APIs,no legacy fail-empty reads
SOURCE Desktop composition enables proof
SOURCE Apply current Owner plus authorization/version before posting
SOURCE D120/D121/D122 entire counted-set preflights before zero skip/all posting writes
SOURCE All four edit scopes preserve disabled-host null-CAS compatibility
SOURCE Legacy read boundary remains explicitly fail-empty compatibility
SOURCE LoadReview:snapshot and explicit failure result
SOURCE LoadSessionEdit:snapshot and explicit failure result
SOURCE LoadCancelEdit:snapshot and explicit failure result
SOURCE LoadCountEdit:snapshot and explicit failure result
SOURCE LoadFound:snapshot and explicit failure result
SOURCE BuildSheetDocument:snapshot and explicit failure result
SOURCE Session review defensive copies explicit
SOURCE Verified empty has one success-only setter
SOURCE Print local try/finally,no posting ack/reset
SOURCE Apply retain receipt/consume input/status before CompleteReset
SOURCE Scope/category field remains exact saved ID and NULL wildcard
SOURCE 9 StockTake-named testfiles/305 written cases,no dynamic theory sources
PUBLIC Open,AddFound,Count,ClearCount,Apply,Cancel,Current,History,Sheet,BuildSheetDocument,NotOnSheet,LoadFound,ApplyChecked,LoadReview,OpenChecked,AddFoundChecked,CancelChecked,LoadSessionEdit,LoadCancelEdit,CountChecked,ClearCountChecked,LoadCountEdit
DESKTOP LoadReview,LoadSessionEdit,BuildSheetDocument,OpenChecked,ClearCountChecked,CountChecked,LoadSessionEdit,LoadCountEdit,ApplyChecked,CancelChecked,LoadFound,AddFoundChecked
WRITTEN_UNRUN StockTakeApplyIntentTests.cs 47
WRITTEN_UNRUN StockTakeCountEditTests.cs 40
WRITTEN_UNRUN StockTakeFoundApplyPreflightTests.cs 28
WRITTEN_UNRUN StockTakeFoundEligibilityTests.cs 38
WRITTEN_UNRUN StockTakePrintReadTests.cs 26
WRITTEN_UNRUN StockTakeScopeApplyTests.cs 36
WRITTEN_UNRUN StockTakeSessionMutationTests.cs 40
WRITTEN_UNRUN StockTakeStockGuardTests.cs 30
WRITTEN_UNRUN StockTakeTests.cs 20
PASS 37 bounded source assertions.NOT C# compilation/service/provider/WPF execution;4033 suite UNRUN.
SHA256 dotnet/Area11.Core/Services/StockTakeService.cs 7cbb6911c7bf920ed31563986dbd308c756015ba585865ca47f2dd8fae4ea1d6
SHA256 dotnet/Area11.Desktop/ViewModels/StockTakeViewModel.cs 9366fb9ec9a76edee13a9e95c7ea5e9490c833f6ed491e6381cc2457a3ef09ae
```
