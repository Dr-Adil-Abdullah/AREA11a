# PT-103 — reproducible read/print SQL review evidence

2026-11-10; review-only, v0.156.0 service and ViewModel unchanged. Run the fixture from the repository root using Python and the existing SQL literal extractor. Uses temporary synthetic DBs and all39 actual migrations; no live-shop data.

**14 current SQL probes +2 explicitly DESIGN-ONLY read-snapshot controls.** Python owns authorization assumptions, boolean decoding, connection/transaction interleaving and the review assertions. No C#/Dapper/CostPolicy/receipt-rendering/printer/WPF execution. C# failure/result/empty-hint/guard behavior is SOURCE-reviewed only. Header short/extra is NOT the printed Value total (which is summed from lines); this does not prove a wrong arithmetic paper total.

Fixture SHA256 `31fc613d7bcc7d92f4b27cca677bd7bde40e1c4c64278120038e526ee6e7924b`. Service/ViewModel hashes at execution are in the output.

## Runnable fixture

```python
from pathlib import Path
import sys, sqlite3, tempfile, hashlib
ROOT=Path.cwd();sys.path.insert(0,str(ROOT/'tools'))
from check_ledger_posting_sqlite import quoted
s=(ROOT/'dotnet/Area11.Core/Services/StockTakeService.cs').read_text()
vm=(ROOT/'dotnet/Area11.Desktop/ViewModels/StockTakeViewModel.cs').read_text()
def block(text,a,b):return text.split(a,1)[1].split(b,1)[0]
load=block(s,'public ServiceResult<StockTakeReviewForm> LoadReview(', 'private const string ApplyEditChanged')
pr=block(s,'public ServiceResult<ReceiptDocument> BuildSheetDocument(', '/// <summary>Searches medicines')
sheet=block(s,'private List<StockTakeLine> ReadSheet(', 'private static StockTakeSession? ProjectSession(')
session=block(s,'private StockTakeSession? LoadSession(', 'private static double PerUnit(')
history=block(s,'private List<StockTakeSession> ReadHistory(', '/// <summary>The sheet of one session')
count=block(s,'public ServiceResult Count(', 'public ServiceResult ClearCount(')
totals=block(s,'private void RefreshTotals(', 'private StockTakeSession? LoadSession(')
q=dict(header=quoted(session,'SELECT t.id'),sheet=quoted(sheet,'SELECT i.id'),history=quoted(history,'SELECT t.id'),pick=quoted(load,'SELECT id'),count=quoted(count,'UPDATE stock_take_items'),totals=quoted(totals,'UPDATE stock_takes'))
assert '_db.Snapshot(' in load and 'using var connection = _db.Open();' in pr and '_db.Snapshot(' not in pr
assert pr.index('SnapshotReadAccess.Require')<pr.index('CostPolicy.CanSee')<pr.index('LoadSession(')<pr.index('ReadSheet(')
assert 'valueTotal += line.ValuePaisa.Value;' in pr # Header short/extra is NOT the printed Value total.
assert 'EmptyPage.When(History.Count == 0, "Stock-take")' in vm
assert 'StockTake.Current(' not in vm and 'StockTake.History(' not in vm and 'StockTake.Sheet(' not in vm
assert 'StockTake.LoadReview(' in vm and 'StockTake.LoadSessionEdit(' in vm
loadvm=block(vm,'public void Load()', 'private void ReloadSheet()')
assert loadvm.index('if (!loaded.Ok || loaded.Value is null)')<loadvm.index('History.Clear();')
assert loadvm.index('_reviewReady = false;')<loadvm.index('_services.StockTake.LoadReview(')
applyvm=block(vm,'private void ApplyOnce()', 'private void Cancel()')
assert applyvm.index('if (!result.Ok)')<applyvm.index('_posting.AcknowledgeCommit();')<applyvm.index('_appliedReceipt = saved;')<applyvm.index('_openNote = string.Empty;')<applyvm.index('_posting.CompleteReset();')
assert 'CountPageBlocked()' in block(vm,'private void PrintSheet()', 'private void RaiseSession()')
print('SOURCE REVIEW:checked Desktop review distinct failure,legacy wrappers unused there,print lacks Snapshot,EmptyHint lacks verified-read condition;NOT WPF execution')
migrations=sorted((ROOT/'dotnet/Area11.Core/Data/Migrations').glob('*.sql'));plans=0
with tempfile.TemporaryDirectory(prefix='area11-pt103-') as folder:
 for mode in ('WAL','DELETE'):
  path=str(Path(folder)/(mode+'.db'));r=sqlite3.connect(path,isolation_level=None);r.row_factory=sqlite3.Row
  for m in migrations:r.executescript(m.read_text())
  r.execute('PRAGMA foreign_keys=ON');assert r.execute('PRAGMA journal_mode='+mode).fetchone()[0].upper()==mode
  w=sqlite3.connect(path,isolation_level=None,timeout=.05);w.row_factory=sqlite3.Row;w.execute('PRAGMA foreign_keys=ON')
  assert r.execute(q['pick']).fetchone() is None and list(r.execute(q['history']))==[]
  print(mode,'empty DB => pick null/history empty;SQL facts only,checked success boundary source-reviewed');plans+=1
  r.executescript("""INSERT INTO users(id,name,role) VALUES(1,'Synthetic owner','owner');
INSERT INTO products(id,name,base_unit,cost_paisa) VALUES(1,'Synthetic product','tablet',20000);
INSERT INTO batches(id,product_id,batch_no,qty_base) VALUES(1,1,'SYN',100);
INSERT INTO stock_takes(id,code,date,status,room,user_id) VALUES(1,'ST-SYN','2026-11-10','open','R1',1);
INSERT INTO stock_take_items(id,stock_take_id,product_id,batch_id,system_qty_base,system_cost_paisa) VALUES(1,1,1,1,100,20000);
INSERT INTO settings(key,value) VALUES('profit.showMargins','true') ON CONFLICT(key) DO UPDATE SET value='true';""")
  def counted(db,n):
   db.execute(q['count'],dict(id=1,counted=n,unit='tablet',entered=n,diff=n-100,value=(n-100)*20000,userId=1,at='2026-11-10 12:00:00',note='Synthetic'))
   db.execute(q['totals'],dict(id=1))
  def header():return r.execute(q['header'],dict(id=1)).fetchone()
  def rows():return list(r.execute(q['sheet'],dict(sessionId=1)))
  def dump():return list(r.iterdump())
  def writer(n):
   w.execute('BEGIN IMMEDIATE');counted(w,n);w.execute("UPDATE settings SET value='false' WHERE key='profit.showMargins'")
  counted(r,90);old=header();writer(80);w.commit();new=rows()
  assert old['shortPaisa']==200000 and new[0]['valuePaisa']==-400000
  print(mode,'autocommit header short=200000,new sheet value=-400000 => mixed service reads;NOT a wrong printed sum assertion');plans+=1
  counted(r,90);r.execute("UPDATE settings SET value='true' WHERE key='profit.showMargins'")
  # Same literal used by CurrentFinancialVisibility; its bool decoding here is Python only.
  allowed=r.execute("SELECT value FROM settings WHERE key=@key;",dict(key='profit.showMargins')).fetchone()[0]=='true'
  writer(80);w.commit();latest=rows()
  assert allowed and latest[0]['countedQtyBase']==80 and r.execute("SELECT value FROM settings WHERE key='profit.showMargins'").fetchone()[0]=='false'
  print(mode,'autocommit visibility=true before revoke,new counted80/value-400000 after revoke => no shared visibility/data snapshot');plans+=1
  counted(r,90);r.execute("UPDATE settings SET value='true' WHERE key='profit.showMargins'")
  r.execute('PRAGMA query_only=ON');r.execute('BEGIN');snapshot_header=header()
  allowed=r.execute("SELECT value FROM settings WHERE key='profit.showMargins'").fetchone()[0]=='true';writer(80)
  if mode=='WAL':w.commit()
  else:
   try:w.commit();raise RuntimeError('DELETE writer unexpectedly committed through reader')
   except sqlite3.OperationalError as e:assert 'locked' in str(e)
  assert snapshot_header['shortPaisa']==200000 and rows()[0]['countedQtyBase']==90 and allowed
  r.commit();r.execute('PRAGMA query_only=OFF')
  if mode=='DELETE':w.commit()
  assert rows()[0]['countedQtyBase']==80
  print(mode,'DESIGN ONLY explicit read snapshot => coherent old visibility/header/rows;new commit visible after snapshot');plans+=1
  assert r.execute(q['header'],dict(id=999)).fetchone() is None and list(r.execute(q['sheet'],dict(sessionId=999)))==[]
  assert r.execute(q['pick']).fetchone()[0]==1
  print(mode,'missing pinned999 header null/sheet empty,newest1 still exists;checked helper must refuse,not substitute');plans+=1
  r.execute("UPDATE stock_takes SET status='cancelled' WHERE id=1");before=dump()
  assert header()['status']=='cancelled' and len(rows())==1 and len(list(r.execute(q['history'])))==1 and dump()==before
  print(mode,'closed history/sheet read retained,no SQL writes');plans+=1
  r.execute('ALTER TABLE stock_take_items RENAME TO synthetic_missing_items');before=dump()
  try:rows();raise RuntimeError('missing sheet query unexpectedly succeeded')
  except sqlite3.OperationalError:pass
  assert before==dump();r.execute('ALTER TABLE synthetic_missing_items RENAME TO stock_take_items')
  print(mode,'throwing sheet-read SQL fault remains error;legacy catch=>[] and checked catch=>Fail are SOURCE-reviewed,not C# executed');plans+=1
  # A real zero and NULL remain different; render filtering is a Python copy, not C# model execution.
  counted(r,0);assert rows()[0]['countedQtyBase']==0 and rows()[0]['diffQtyBase']==-100
  r.execute('UPDATE stock_take_items SET counted_qty_base=NULL,diff_qty_base=NULL,value_paisa=NULL WHERE id=1')
  before=dump();line=rows()[0];assert line['countedQtyBase'] is None and line['systemQtyBase']==100
  assert abs(line['systemQtyBase'])>.0005 and dump()==before
  print(mode,'counted0 differs from uncounted NULL;nonzero-book uncounted stays eligible for differences view');plans+=1
  w.close();r.close()
print('PASS',len(migrations),'migrations;',plans,'SQL review probes incl2 DESIGN-ONLY snapshot controls.NOT C#/auth/CostPolicy/provider/printer/WPF proof.')
print('ServiceSHA256',hashlib.sha256(s.encode()).hexdigest());print('ViewModelSHA256',hashlib.sha256(vm.encode()).hexdigest())
```

## Exact output

```text
SOURCE REVIEW:checked Desktop review distinct failure,legacy wrappers unused there,print lacks Snapshot,EmptyHint lacks verified-read condition;NOT WPF execution
WAL empty DB => pick null/history empty;SQL facts only,checked success boundary source-reviewed
WAL autocommit header short=200000,new sheet value=-400000 => mixed service reads;NOT a wrong printed sum assertion
WAL autocommit visibility=true before revoke,new counted80/value-400000 after revoke => no shared visibility/data snapshot
WAL DESIGN ONLY explicit read snapshot => coherent old visibility/header/rows;new commit visible after snapshot
WAL missing pinned999 header null/sheet empty,newest1 still exists;checked helper must refuse,not substitute
WAL closed history/sheet read retained,no SQL writes
WAL throwing sheet-read SQL fault remains error;legacy catch=>[] and checked catch=>Fail are SOURCE-reviewed,not C# executed
WAL counted0 differs from uncounted NULL;nonzero-book uncounted stays eligible for differences view
DELETE empty DB => pick null/history empty;SQL facts only,checked success boundary source-reviewed
DELETE autocommit header short=200000,new sheet value=-400000 => mixed service reads;NOT a wrong printed sum assertion
DELETE autocommit visibility=true before revoke,new counted80/value-400000 after revoke => no shared visibility/data snapshot
DELETE DESIGN ONLY explicit read snapshot => coherent old visibility/header/rows;new commit visible after snapshot
DELETE missing pinned999 header null/sheet empty,newest1 still exists;checked helper must refuse,not substitute
DELETE closed history/sheet read retained,no SQL writes
DELETE throwing sheet-read SQL fault remains error;legacy catch=>[] and checked catch=>Fail are SOURCE-reviewed,not C# executed
DELETE counted0 differs from uncounted NULL;nonzero-book uncounted stays eligible for differences view
PASS 39 migrations; 16 SQL review probes incl2 DESIGN-ONLY snapshot controls.NOT C#/auth/CostPolicy/provider/printer/WPF proof.
ServiceSHA256 00120d98cd6f6d8eb6f59c5606348c9a2a95452f0b90d258ec8916783a820f18
ViewModelSHA256 5c2eb90311d5b1dbb424b7487f7ad6a16770a1c20987425fd37b391ce5b505bc
```
