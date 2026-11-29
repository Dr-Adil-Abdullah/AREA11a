# PT-99 — Legacy Found / Apply: محدود اوردوبارہ چلنے والا ثبوت

[جائزہ،خطرہ اوراگلاboundedمنصوبہ](STOCKTAKE-LEGACY-FOUND-APPLY-REVIEW-URDU.md)۔ **40 current-source/historical-row plans +8 الگ DESIGN ONLY controls PASS؛fix/C#/WPFنہیں۔**

## ماخذ اور reproduction کی حد

- Current baseline: `101a776d221e9c84ff2ad309fe6a5c28e6b53eb8` (v0.154.0)۔ Historical AddFound source: Git commit `70543028f7425a804862f69dce573c7447b33912` (PT-97/v0.153.0)؛fixture `git show`سےپڑھتاہے،checkout/branch/sourceنہیںبدلتا۔
- ہرmode WAL/DELETEمیں39اصلmigrationsسےtemporarysyntheticDB؛20currentbehaviorcases،پھر4الگproposed-designcases۔ ہرcaseاپنےSAVEPOINTمیںcleanseed،آخرrollback؛کوئیshopdatabase،اصلcustomer،registry/cloud،networkیاfinancialserviceنہیں۔
- Historical Add INSERT/totals اورcurrentfreeze/count/guard/fingerprint/Applybatches/movements/status/auditSQLextractہوتاہے۔ sourceمیںApplybodyکےاندرFoundeligibilitycallنہہونااورApplyproductsemanticsمیںroom/categoryنہہونابھیassert۔ PythonاپناJSONfingerprint،branch/authorizationassumptions،integer-onlymath،transactionsاورfault/refusalorchestrationچلاتاہے۔ **اسےC#Database.Tx،sessionproof、CostPolicy、UnitPolicy、Calc、receiptclassیاMicrosoft.Data.SqliteCOMMITbehaviorکہناغلطہے۔**
- CanonicalC#FingerprintکےمقابلےPythonکیencodingاسکیاپنیہے؛validproof/Owner/module/sameDBassumedہیں۔ `fresh review`کاcomparisonapplysemanticSQLسےہے،C#LoadReview/WPFکالاجراءنہیں؛sourceinspectionاسpublicpathکوالگثابتکرتیہے۔ `legacy unversioned`Pythonمیںintentcompareskipکرتاہے،authenticatedDesktopنہیں۔
- پانچcurrentrefusals/mode: late-deliveryD120،NULLguard،malformedguard،missingstockevidence،stalecountintent؛انمیںپوراSQLite`iterdump`بےتبدیلی۔ Proposeddesignکےدوrefusals/modeبھیexactdumpunchanged؛عامrowپہلےسےcounted90ہےتاکہpartialwriteنہہونےکاcontrolہو۔ Actualstatement/COMMITfaultinjectionاسreviewمیںنہیں؛PT-98کےپرانی51/58proberesultsکونیارننہیںکہا۔
- Outputمیں`active`سےمرادصرف`batches.active=1`کاسَم؛productactiveہوناکیشرطاسdebugsumمیںنہیں۔ خاصinactive-productcaseکواسلیےsellable/visiblebookstockکادعویٰنہسمجھیں۔ No-batchrowکےابتدائیcost20000paisa؛تمامcountsintegersہیں۔
- ProposedSQLصرفscratchfixtureمیںہے،application/toolsمیںشاملنہیں۔ queryاپنےآپstatuscheckنہیںکرتی؛designpostپہلےexistingopenstatusverifyکرتاہے۔ پوریclosedhistoryپراسےچلاکرحقیقیGINTIrecordsکومشتبہکہنامقصودنہیں۔

## اصل output

```text
WAL valid found => APPLIED new=1 short=200000 extra=240000 skipped=0 product2/all=12.0 active=12.0
WAL old active positive => APPLIED new=1 short=200000 extra=240000 skipped=0 product2/all=22.0 active=22.0
WAL old active zero => APPLIED new=1 short=200000 extra=240000 skipped=0 product2/all=12.0 active=12.0
WAL old inactive positive => APPLIED new=1 short=200000 extra=240000 skipped=0 product2/all=22.0 active=12.0
WAL old inactive zero => APPLIED new=1 short=200000 extra=240000 skipped=0 product2/all=12.0 active=12.0
WAL old ordinary duplicate => APPLIED new=1 short=0 extra=2000000 skipped=1 product2/all=0 active=0
WAL old counted zero => APPLIED new=0 short=200000 extra=0 skipped=0 product2/all=10.0 active=10.0
WAL old uncounted => APPLIED new=0 short=200000 extra=0 skipped=1 product2/all=10.0 active=10.0
WAL later delivery => REFUSED D120 stock changed;exact dump unchanged
WAL pre038 null guard => REFUSED D120 stock changed;exact dump unchanged
WAL malformed guard => REFUSED D120 stock changed;exact dump unchanged
WAL missing stock evidence => REFUSED stock evidence;exact dump unchanged
WAL scope outside before Add => APPLIED new=1 short=200000 extra=240000 skipped=0 product2/all=12.0 active=12.0
WAL scope moved after Add => APPLIED new=1 short=200000 extra=240000 skipped=0 product2/all=12.0 active=12.0
WAL product inactive after count => APPLIED new=1 short=200000 extra=240000 skipped=0 product2/all=12.0 active=12.0
WAL cost only => APPLIED new=1 short=200000 extra=240000 skipped=0 product2/all=12.0 active=12.0
WAL stale reviewed count => REFUSED intent changed;exact dump unchanged
WAL fresh review still invalid => APPLIED new=1 short=200000 extra=240000 skipped=0 product2/all=22.0 active=22.0
WAL legacy unversioned invalid => APPLIED new=1 short=200000 extra=240000 skipped=0 product2/all=22.0 active=22.0
WAL two distinct found products => APPLIED new=2 short=200000 extra=320000 skipped=0 product2/all=12.0 active=12.0
WAL DESIGN ONLY old active positive => refuse before any write
WAL DESIGN ONLY old counted zero => refuse before any write
WAL DESIGN ONLY old uncounted => valid/uncounted behavior retained
WAL DESIGN ONLY valid found => valid/uncounted behavior retained
DELETE valid found => APPLIED new=1 short=200000 extra=240000 skipped=0 product2/all=12.0 active=12.0
DELETE old active positive => APPLIED new=1 short=200000 extra=240000 skipped=0 product2/all=22.0 active=22.0
DELETE old active zero => APPLIED new=1 short=200000 extra=240000 skipped=0 product2/all=12.0 active=12.0
DELETE old inactive positive => APPLIED new=1 short=200000 extra=240000 skipped=0 product2/all=22.0 active=12.0
DELETE old inactive zero => APPLIED new=1 short=200000 extra=240000 skipped=0 product2/all=12.0 active=12.0
DELETE old ordinary duplicate => APPLIED new=1 short=0 extra=2000000 skipped=1 product2/all=0 active=0
DELETE old counted zero => APPLIED new=0 short=200000 extra=0 skipped=0 product2/all=10.0 active=10.0
DELETE old uncounted => APPLIED new=0 short=200000 extra=0 skipped=1 product2/all=10.0 active=10.0
DELETE later delivery => REFUSED D120 stock changed;exact dump unchanged
DELETE pre038 null guard => REFUSED D120 stock changed;exact dump unchanged
DELETE malformed guard => REFUSED D120 stock changed;exact dump unchanged
DELETE missing stock evidence => REFUSED stock evidence;exact dump unchanged
DELETE scope outside before Add => APPLIED new=1 short=200000 extra=240000 skipped=0 product2/all=12.0 active=12.0
DELETE scope moved after Add => APPLIED new=1 short=200000 extra=240000 skipped=0 product2/all=12.0 active=12.0
DELETE product inactive after count => APPLIED new=1 short=200000 extra=240000 skipped=0 product2/all=12.0 active=12.0
DELETE cost only => APPLIED new=1 short=200000 extra=240000 skipped=0 product2/all=12.0 active=12.0
DELETE stale reviewed count => REFUSED intent changed;exact dump unchanged
DELETE fresh review still invalid => APPLIED new=1 short=200000 extra=240000 skipped=0 product2/all=22.0 active=22.0
DELETE legacy unversioned invalid => APPLIED new=1 short=200000 extra=240000 skipped=0 product2/all=22.0 active=22.0
DELETE two distinct found products => APPLIED new=2 short=200000 extra=320000 skipped=0 product2/all=12.0 active=12.0
DELETE DESIGN ONLY old active positive => refuse before any write
DELETE DESIGN ONLY old counted zero => refuse before any write
DELETE DESIGN ONLY old uncounted => valid/uncounted behavior retained
DELETE DESIGN ONLY valid found => valid/uncounted behavior retained
PASS 39 migrations; 40 current-source/historical-row synthetic SQL plans; 8 DESIGN ONLY predicate controls.WAL+DELETE.NOT C#/auth/provider/WPF or an implemented fix.
SourceSHA256 c3c20eb9d2c7edab03131a96d29c5bc627dd51c38d9eb2880af44b1720c34ca7
HistoricalSourceSHA256 47ad32e7ea0de59104c150f6d04dc620662ec9f9063ec15e7a9be206f2ee91c3
ProposedSQLSHA256 977643816d940cedf9dcfb5b800042809463b6e7f4e0599c58da864c1402bbd2
```

## دوبارہ چلانے کاطریقہ

RepositoryrootسےنیچےکاپہلااورواحدPythonblock `/tmp/pt99-review.py`میںمحفوظکرکے `python3 /tmp/pt99-review.py`چلائیں۔ Historicalgitcommitاورموجودہmethodmarkersلازم؛کوئیپیکیج/networkنہیں،صرفstdlibاورrepoکےموجودہSQLextractorکیimport۔ یہنیاCIgateیاruntimeAPIنہیں۔

FixtureSHA256: `9e39aff3c4fdb5366ae767f71e165276c611d6369a62bc6813a3156093b1f18b` (صرفcodeblockکےاصلbytes)۔

```python
from pathlib import Path
import subprocess,sys,sqlite3,tempfile,json,hashlib
ROOT=Path.cwd();sys.path.insert(0,str(ROOT/'tools'))
from check_ledger_posting_sqlite import quoted
s=(ROOT/'dotnet/Area11.Core/Services/StockTakeService.cs').read_text()
h=subprocess.check_output(['git','show','70543028f7425a804862f69dce573c7447b33912:dotnet/Area11.Core/Services/StockTakeService.cs'],text=True)
old=h.split('public ServiceResult AddFound(',1)[1].split('public ServiceResult Count(',1)[0]
assert 'ReadFoundProducts' not in old and 'batch_id IS NULL' in old
ap=s.split('private ServiceResult<StockTakeResult> ApplyInside(',1)[1].split('public ServiceResult Cancel(',1)[0]
af=s.split('private string ApplyEditFingerprint(',1)[1].split('/// <summary>Open has',1)[0]
sf=s.split('private string SessionEditFingerprint(',1)[1].split('private string FoundEditFingerprint(',1)[0]
sg=s.split('private string StockGuard(',1)[1].split('private void RequireFrozenStock(',1)[0]
count=s.split('public ServiceResult Count(',1)[1].split('public ServiceResult ClearCount(',1)[0]
op=s.split('private ServiceResult<StockTakeSession> OpenInside(',1)[1].split('public ServiceResult AddFound(',1)[0]
helper=s.split('private List<Product> ReadFoundProducts(',1)[1].split('// ------------------------------------------------------------------ helpers',1)[0]
q=dict(open=quoted(op,'INSERT INTO stock_takes'),freeze=quoted(op,'INSERT INTO stock_take_items'),open_total=quoted(op,'UPDATE stock_takes'),
 oldadd=quoted(old,'INSERT INTO stock_take_items'),oldtotal=quoted(old,'UPDATE stock_takes'),eligible=quoted(helper,'SELECT p.id'),
 capture=quoted(s,'UPDATE stock_take_items SET stock_guard='),count=quoted(count,'UPDATE stock_take_items'),
 rows=quoted(ap,'SELECT i.id'),found=quoted(ap,'INSERT INTO batches'),update=quoted(ap,'UPDATE batches SET qty_base'),movement=quoted(ap,'INSERT INTO stock_movements'),status=quoted(ap,'UPDATE stock_takes'),skipped=quoted(ap,'SELECT COUNT(1)'),
 missing=quoted(sg,'SELECT COUNT(1) FROM batches'),batch=quoted(sg.split('return batchId.HasValue',1)[1].split(': _db.Fingerprint',1)[0],'SELECT b.id'),product=quoted(sg.split(': _db.Fingerprint',1)[1],'SELECT b.id'),revision=quoted(sg,'SELECT product_id,revision'),
 session=quoted(sf,'SELECT * FROM stock_takes'),sheet=quoted(sf,'SELECT * FROM stock_take_items'),evidence=quoted(af,'SELECT COUNT(*) FROM stock_take_items'),unit_evidence=quoted(af,'SELECT COUNT(*) FROM stock_take_unit_revision'),semantics=quoted(af,'SELECT i.id,p.id'),unit_revision=quoted(af,'SELECT id,revision'),units=quoted(af,'SELECT id,name'),
 audit=quoted((ROOT/'dotnet/Area11.Core/Services/AuditService.cs').read_text(),'INSERT INTO audit_logs'))
assert 'ReadFoundProducts' not in ap and 'p.room' not in q['semantics'] and 'p.category_id' not in q['semantics']
# DESIGN ONLY: proposed counted-Found preflight, not present in the production source.
proposed="""SELECT i.id FROM stock_take_items i
WHERE i.stock_take_id=@sessionId AND i.batch_id IS NULL AND i.counted_qty_base IS NOT NULL
AND EXISTS(SELECT 1 FROM batches b WHERE b.product_id=i.product_id) ORDER BY i.id;"""
labels=['valid found','old active positive','old active zero','old inactive positive','old inactive zero',
 'old ordinary duplicate','old counted zero','old uncounted','later delivery','pre038 null guard','malformed guard','missing stock evidence',
 'scope outside before Add','scope moved after Add','product inactive after count','cost only','stale reviewed count',
 'fresh review still invalid','legacy unversioned invalid','two distinct found products']
plans=designs=0;migrations=sorted((ROOT/'dotnet/Area11.Core/Data/Migrations').glob('*.sql'))
with tempfile.TemporaryDirectory(prefix='area11-legacy-found-review-') as folder:
 for mode in ('WAL','DELETE'):
  db=sqlite3.connect(str(Path(folder)/(mode+'.db')));db.row_factory=sqlite3.Row
  for m in migrations:db.executescript(m.read_text())
  db.execute('PRAGMA foreign_keys=ON');assert db.execute('PRAGMA journal_mode='+mode).fetchone()[0].upper()==mode
  def fp(sql,id):return json.dumps([tuple(r) for r in db.execute(sql,dict(id=id))])
  def stock(p,b=None):
   assert db.execute(q['missing'],dict(productId=p,batchId=b)).fetchone()[0]==0,'stock evidence'
   if b is not None:return fp(q['batch'],b)
   assert db.execute('SELECT COUNT(*) FROM stock_take_product_revisions WHERE product_id=?',(p,)).fetchone()[0]==1,'stock evidence'
   return fp(q['revision'],p)+'|'+fp(q['product'],p)
  def intent():
   assert db.execute(q['evidence'],dict(id=1)).fetchone()[0]==0,'pack evidence'
   assert db.execute(q['unit_evidence']).fetchone()[0]==1,'unit evidence'
   return '|'.join(fp(q[k],1) for k in ('session','sheet','semantics','unit_revision','units'))
  def freeze(i,p,b=None):db.execute(q['capture'],dict(guard=stock(p,b),lineId=i))
  def counted(i,n):
   r=db.execute('SELECT system_qty_base,system_cost_paisa FROM stock_take_items WHERE id=?',(i,)).fetchone()
   db.execute(q['count'],dict(id=i,counted=n,unit='unit',entered=n,diff=n-r[0],value=int((n-r[0])*r[1]),userId=1,at='2026-11-10 12:00:00',note='Synthetic'))
  def eligible(p=2):return list(db.execute(q['eligible'],dict(sessionId=1,productId=p,term='',like='%%')))
  def oldadd(p=2):
   # Historical post038/PT97 Add SQL + same stock guard. Python assumes current authorized owner/open/active.
   assert not db.execute('SELECT id FROM stock_take_items WHERE stock_take_id=1 AND product_id=? AND batch_id IS NULL',(p,)).fetchone()
   db.execute(q['oldadd'],dict(sessionId=1,productId=p,at='2026-11-10 12:00:00'));i=db.execute('SELECT last_insert_rowid()').fetchone()[0]
   freeze(i,p);db.execute(q['oldtotal'],dict(sessionId=1));return i
  def seed(label):
   db.execute("INSERT INTO users(id,name,role) VALUES(1,'Synthetic owner','owner')")
   db.execute("INSERT INTO categories(id,name) VALUES(1,'Inside'),(2,'Outside')")
   for p in (1,2,3):db.execute("INSERT INTO products(id,name,room,category_id,base_unit,box_strips,strip_tablets,cost_paisa,retail_paisa) VALUES(?,?,'R1',1,'tablet',2,10,20000,30000)",(p,'Synthetic '+str(p)))
   db.execute("INSERT INTO batches(id,product_id,batch_no,qty_base,active) VALUES(1,1,'SYN-BOOK',100,1)")
   db.execute(q['open'],dict(code='ST-SYN',date='2026-11-10 12:00:00',room='R1',categoryId=1,note='Synthetic open',userId=1,at='2026-11-10 12:00:00'))
   db.execute(q['freeze'],dict(sessionId=1,room='R1',categoryId=1,at='2026-11-10 12:00:00'));assert db.execute('SELECT changes()').fetchone()[0]==1
   freeze(1,1,1);db.execute(q['open_total'],dict(count=1,id=1))
   if label!='old ordinary duplicate':counted(1,90)
   if label in ('old active positive','old inactive positive','old counted zero','old uncounted','fresh review still invalid','legacy unversioned invalid'):
    db.execute("INSERT INTO batches(product_id,batch_no,qty_base,active) VALUES(2,'SYN-HISTORY',10,?)",(0 if label=='old inactive positive' else 1,))
   if label in ('old active zero','old inactive zero'):db.execute("INSERT INTO batches(product_id,batch_no,qty_base,active) VALUES(2,'SYN-ZERO',0,?)",(1 if label=='old active zero' else 0,))
   if label=='scope outside before Add':db.execute("UPDATE products SET room='R2',category_id=2 WHERE id=2")
   p=1 if label=='old ordinary duplicate' else 2;i=oldadd(p)
   if label!='old uncounted':counted(i,100 if p==1 else (0 if label=='old counted zero' else 12))
   if label=='scope moved after Add':db.execute("UPDATE products SET room='R2',category_id=2 WHERE id=2")
   if label=='product inactive after count':db.execute('UPDATE products SET active=0 WHERE id=2')
   if label=='cost only':db.execute('UPDATE products SET cost_paisa=30000 WHERE id=2')
   if label=='later delivery':db.execute("INSERT INTO batches(product_id,batch_no,qty_base) VALUES(2,'SYN-LATE',10)")
   if label=='pre038 null guard':db.execute('UPDATE stock_take_items SET stock_guard=NULL WHERE id=?',(i,))
   if label=='malformed guard':db.execute("UPDATE stock_take_items SET stock_guard='not a baseline' WHERE id=?",(i,))
   if label=='missing stock evidence':db.execute('DELETE FROM stock_take_product_revisions WHERE product_id=2')
   if label=='two distinct found products':j=oldadd(3);counted(j,4)
   expected=intent()
   if label=='stale reviewed count':counted(i,13)
   return expected,i
  def state():return list(db.iterdump())
  def post(expected,design=False):
   if expected is not None:assert expected==intent(),'intent changed'
   t=db.execute('SELECT code,status FROM stock_takes WHERE id=1').fetchone();assert t and t['status']=='open','closed'
   rows=list(db.execute(q['rows'],dict(sessionId=1)));assert rows,'empty counted set'
   if design:assert not list(db.execute(proposed,dict(sessionId=1))),'DESIGN found batch conflict'
   for r in rows:assert r['stockGuard'] and r['stockGuard']==stock(r['productId'],r['batchId']),'D120 stock changed'
   short=extra=diffs=new=0
   for r in rows:
    n=r['countedQtyBase'];assert n>=0 and n==int(n),'integer-only review fixture'
    b=r['batchId'];d=n-r['systemQtyBase']
    if b is None:
     if n<=0:continue
     db.execute(q['found'],dict(productId=r['productId'],batchNo='GINTI-'+t['code'],at='2026-11-10 12:00:00'));b=db.execute('SELECT last_insert_rowid()').fetchone()[0];new+=1
    db.execute(q['update'],dict(qty=n,id=b));db.execute(q['movement'],dict(productId=r['productId'],batchId=b,diff=d,sessionId=1,code=t['code'],note='Synthetic integer review',userId=1,at='2026-11-10 12:00:00'))
    if d:
     diffs+=1
     if d<0:short+=int(-d*r['costPaisa'])
     else:extra+=int(d*r['costPaisa'])
   skipped=db.execute(q['skipped'],dict(sessionId=1)).fetchone()[0]
   db.execute(q['status'],dict(diffCount=diffs,shortPaisa=short,extraPaisa=extra,at='2026-11-10 12:00:00',userId=1,note='Synthetic applied',id=1))
   db.execute(q['audit'],dict(at='2026-11-10 12:00:00',userId=1,userName='Synthetic owner',action='stock_take_apply',module='StockTake',entity='stock_takes',entityId=t['code'],oldValue='open',newValue='Synthetic review',details=None))
   return new,short,extra,skipped
  for label in labels:
   db.execute('SAVEPOINT scenario');expected,i=seed(label);before=state()
   fails={'later delivery':'D120 stock changed','pre038 null guard':'D120 stock changed','malformed guard':'D120 stock changed','missing stock evidence':'stock evidence','stale reviewed count':'intent changed'}
   if label in fails:
    try:post(expected);raise RuntimeError('unexpected post '+label)
    except AssertionError as e:assert str(e)==fails[label],(label,str(e))
    assert state()==before;result='REFUSED '+fails[label]+';exact dump unchanged'
   else:
    new,short,extra,skipped=post(None if label=='legacy unversioned invalid' else expected)
    assert db.execute('SELECT status FROM stock_takes WHERE id=1').fetchone()[0]=='applied'
    total=db.execute('SELECT COALESCE(SUM(qty_base),0) FROM batches WHERE product_id=2').fetchone()[0]
    active=db.execute('SELECT COALESCE(SUM(qty_base),0) FROM batches WHERE product_id=2 AND active=1').fetchone()[0]
    if label in ('old active positive','fresh review still invalid','legacy unversioned invalid'):assert (total,active,new,extra)==(22,22,1,240000)
    if label=='old inactive positive':assert (total,active)==(22,12)
    if label=='old ordinary duplicate':assert db.execute('SELECT SUM(qty_base) FROM batches WHERE product_id=1').fetchone()[0]==200
    if label=='old counted zero':assert new==0 and total==10 and skipped==0
    if label=='old uncounted':assert new==0 and total==10 and skipped==1
    if label=='two distinct found products':assert new==2
    if label=='cost only':assert extra==240000 and db.execute("SELECT cost_paisa FROM batches WHERE product_id=2 AND batch_no LIKE 'GINTI-%'").fetchone()[0]==30000
    result=f'APPLIED new={new} short={short} extra={extra} skipped={skipped} product2/all={total} active={active}'
   assert not list(db.execute('PRAGMA foreign_key_check'))
   print(mode,label,'=>',result)
   db.execute('ROLLBACK TO scenario');db.execute('RELEASE scenario');plans+=1
  for label in ('old active positive','old counted zero','old uncounted','valid found'):
   db.execute('SAVEPOINT design');expected,i=seed(label);before=state()
   if label in ('old active positive','old counted zero'):
    try:post(expected,True);raise RuntimeError('design conflict bypass')
    except AssertionError as e:assert str(e)=='DESIGN found batch conflict'
    assert before==state()
   else:post(expected,True)
   print(mode,'DESIGN ONLY',label,'=>','refuse before any write' if label in ('old active positive','old counted zero') else 'valid/uncounted behavior retained')
   db.execute('ROLLBACK TO design');db.execute('RELEASE design');designs+=1
  db.close()
print('PASS',len(migrations),'migrations;',plans,'current-source/historical-row synthetic SQL plans;',designs,'DESIGN ONLY predicate controls.WAL+DELETE.NOT C#/auth/provider/WPF or an implemented fix.')
print('SourceSHA256',hashlib.sha256(s.encode()).hexdigest())
print('HistoricalSourceSHA256',hashlib.sha256(h.encode()).hexdigest())
print('ProposedSQLSHA256',hashlib.sha256(proposed.encode()).hexdigest())
```
