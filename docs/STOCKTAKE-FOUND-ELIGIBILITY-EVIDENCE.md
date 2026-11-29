# PT-97 — محدود Found eligibility SQL ثبوت

**✅ 36 synthetic plans PASS؛⏳ اصلاح/C#/.NET/WPF نہیں۔** [اصل جائزہ،خطرہ اور واحد A/B سوال](STOCKTAKE-FOUND-ELIGIBILITY-REVIEW-URDU.md)۔

Baseline commit: `2b52cc3d9bf7df3556c2ebb652e6d4355cba4954`؛branch `arena/b4b7bf7b-area11a`؛v0.153.0 برقرار۔ صرف documentation محفوظ ہوئی؛نیچے Python **review fixture** ہے،ایپ کا code یا نیا CI gate نہیں۔ تمام fixtures synthetic ہیں؛temporary SQLite databases خود صاف ہوتی ہیں؛کوئی shop DB،registry،cloud،مالی transaction service یا حقیقی customer استعمال نہیں ہوا۔

## طریقہ،گنتی اور حدود

39 original SQL migrations سے الگ WAL/DELETE databases؛ہر mode میں درج ذیل18 scenarios،ہر scenario SAVEPOINT سے صاف seed،assertions اور آخر میں exact SQL rollback۔ Total **18×2=36**؛یہ assertions کی تعداد یا36 C# tests نہیں۔ Product names/IDs،scope،timestamps اورinteger quantities مصنوعی ہیں۔

1. valid no-batch candidate؛5-unit GINTI؛active total5۔
2. outside-room existing10 candidate؛نئی5 سے active15۔
3. outside-category no-batch candidate؛نئی5۔
4. inactive zero batch history candidate؛نئی5۔
5. inactive positive7 batch history candidate؛نئی active5؛all-batch12،inactive7 نہ بدلا۔
6. active zero batch پہلے سے sheet پر؛picker exclude۔
7. already-batched ordinary100 + legacy unversioned found100؛active200؛**disabled-host branch کی Python simulation،Desktop bypass نہیں**۔
8. session freeze کے بعد delivery10 **نئی search سے پہلے**؛fresh Found+Apply evidence کے ساتھ نئی GINTI12؛active22۔ یہ12 پوری shelf count ہونے کی صورت میں duplication risk ہے،ہر تعبیر میں corruption کا دعویٰ نہیں۔
9. search کے بعد delivery؛old Found token stale؛no-write exact state control۔
10. Add کے بعد delivery؛Apply intent اب بھی وہی مگر D-120 stock preflight stale؛no-write exact state control۔
11. search کے بعد room change؛موجودہ token برابر،Add accepted۔
12. search کے بعد category change؛موجودہ token برابر،Add accepted۔
13. search کے بعد pack change؛token stale،no-write state control۔
14. existing NULL-found duplicate؛picker exclude؛legacy direct second Add refuse/no-write۔
15. closed session picker candidate+token؛بعد کی Add open check refuse/no-write۔
16. missing session picker candidate+token؛بعد کی Add missing check refuse/no-write۔
17. missing products table سے actual picker SQL read error؛**C# empty-list mapping source سے معلوم ہے،Python اسے execute نہیں کرتا**۔
18. دو open sessions میں valid found/count؛پہلا Apply؛دوسرے کا stock preflight refuse/no-write۔

Inactive product ہر seed میں picker سے خارج؛foreign-key check ہر intact schema پر؛sales/purchases/payments tables ہر scenario خالی۔ Refusal state میں stock-takes،items،batches،movements،audit،stock/product/pack revisions اورsqlite_sequence compare ہوتے ہیں؛یہ whole database byte image یا power-loss proof نہیں۔

SQL source سے extract ہوتا ہے،لیکن Python اپنے authorization assumptions،JSON fingerprint encoding،session/open/duplicate conditions،transaction/savepoint orchestration اورinteger-only math چلاتا ہے۔ Apply صرف positive found rows کے لیے محدود copied orchestration ہے؛Numbering،C# User/session proofs،UnitPolicy/Calc،receipt classes،cost projection،fault classification اورWPF نہیں چلتے۔ کوئی نیا statement/COMMIT fault test شامل نہیں؛وہ PT-96 کا الگ تاریخی ثبوت ہے۔

## اصل output

```text
WAL valid no batch selected and added; total= 5.0 active= 5.0
WAL outside room selected and added; total= 15.0 active= 15.0
WAL outside category selected and added; total= 5.0 active= 5.0
WAL inactive zero history selected and added; total= 5.0 active= 5.0
WAL inactive positive history selected and added; total= 12.0 active= 5.0
WAL legacy already batched UNVERSIONED disabled-host simulation only; active total=200
WAL delivery before search fresh found+Apply tokens; preexisting10+newGINTI12=22
DELETE valid no batch selected and added; total= 5.0 active= 5.0
DELETE outside room selected and added; total= 15.0 active= 15.0
DELETE outside category selected and added; total= 5.0 active= 5.0
DELETE inactive zero history selected and added; total= 5.0 active= 5.0
DELETE inactive positive history selected and added; total= 12.0 active= 5.0
DELETE legacy already batched UNVERSIONED disabled-host simulation only; active total=200
DELETE delivery before search fresh found+Apply tokens; preexisting10+newGINTI12=22
PASS 39 migrations; 36 synthetic extracted-SQL found eligibility/legacy/control plans WAL+DELETE.NOT C#/auth/provider/WPF or a fix.
SourceSHA256 47ad32e7ea0de59104c150f6d04dc620662ec9f9063ec15e7a9be206f2ee91c3
picker 15f8e40291a8593a4fd52969e6f8b22be800c5a1a69d82c10bac6054c541a1ad
freeze 3efde0669cd8b32f3bc35a655b9cd170e7ef13b37a64036666df0e1f0b719721
duplicate 5a60305bc7cff69ef32b3e99a5d55e5f8be301087975a8ed8dd7e9986f7cd12e
add 22944e638527d36e5614cd989460e01d946967e258b6ad9d1bd676998fd1ed63
product 03fc6df3d4b550c6fd4af3a9fa9f746e3289b6bd56b9707a4ecb53d1eed6999e
found 9ef8236172b5fa0207422f6728fa896d1eecfcb1b13b221ee577749d765d5dc8
```

## دوبارہ چلانے کا محدود طریقہ

Repo root میں موجود Python ماحول اورstdlib کافی ہیں؛کوئی نئی dependency یا network نہیں۔ نیچے کا Python block `/tmp/area11_found_eligibility_review.py` میں نکالیں اور repo root سے `python3 /tmp/area11_found_eligibility_review.py` چلائیں۔ Source method markers بدلیں تو extractor جان بوجھ کر رک سکتا ہے؛یہ مستقل runtime test API نہیں۔

Fixture SHA256: `f0b85611ba5623f9121472f5b830597af3d2801616914ef8e3e6f2f144bc474b`۔ یہ hash صرف نیچے block کے bytes کا ہے،Markdown wrapper کا نہیں۔

```python
from pathlib import Path
import sys,sqlite3,tempfile,json,hashlib
ROOT=Path.cwd();sys.path.insert(0,str(ROOT/'tools'))
from check_ledger_posting_sqlite import quoted
s=(ROOT/'dotnet/Area11.Core/Services/StockTakeService.cs').read_text()
ob=s.split('private ServiceResult<StockTakeSession> OpenInside(',1)[1].split('public ServiceResult AddFound(',1)[0]
ab=s.split('public ServiceResult AddFound(',1)[1].split('public ServiceResult Count(',1)[0]
pb=s.split('public List<Product> NotOnSheet(',1)[1].split('// ------------------------------------------------------------------ helpers',1)[0]
fb=s.split('private string FoundEditFingerprint(',1)[1].split('private void RequireSessionEdit(',1)[0]
sb=s.split('private string SessionEditFingerprint(',1)[1].split('private string FoundEditFingerprint(',1)[0]
gb=s.split('private string StockGuard(',1)[1].split('private void RequireFrozenStock(',1)[0]
ap=s.split('private ServiceResult<StockTakeResult> ApplyInside(',1)[1].split('public ServiceResult Cancel(',1)[0]
cb=s.split('public ServiceResult Count(',1)[1].split('public ServiceResult ClearCount(',1)[0]
af=s.split('private string ApplyEditFingerprint(',1)[1].split('/// <summary>Open has',1)[0]
q=dict(open=quoted(ob,'INSERT INTO stock_takes'),freeze=quoted(ob,'INSERT INTO stock_take_items'),open_total=quoted(ob,'UPDATE stock_takes SET items_count'),
 picker=quoted(pb,'SELECT p.id'),active=quoted(ab,'SELECT name FROM products'),duplicate=quoted(ab,'SELECT id FROM stock_take_items'),add=quoted(ab,'INSERT INTO stock_take_items'),add_total=quoted(ab,'UPDATE stock_takes SET items_count'),
 session=quoted(sb,'SELECT * FROM stock_takes'),sheet=quoted(sb,'SELECT * FROM stock_take_items'),product=quoted(fb,'SELECT p.id'),eligible=quoted(fb,'SELECT COUNT(*)'),
 batch=quoted(gb.split('return batchId.HasValue',1)[1].split(': _db.Fingerprint',1)[0],'SELECT b.id'),stock_product=quoted(gb.split(': _db.Fingerprint',1)[1],'SELECT b.id'),product_rev=quoted(gb,'SELECT product_id,revision'),missing=quoted(gb,'SELECT COUNT(1) FROM batches'),
 capture=quoted(s,'UPDATE stock_take_items SET stock_guard='),count=quoted(cb,'UPDATE stock_take_items'),rows=quoted(ap,'SELECT i.id'),found=quoted(ap,'INSERT INTO batches'),update=quoted(ap,'UPDATE batches SET qty_base'),movement=quoted(ap,'INSERT INTO stock_movements'),status=quoted(ap,'UPDATE stock_takes'),
 semantics=quoted(af,'SELECT i.id,p.id'),unit_rev=quoted(af,'SELECT id,revision'),units=quoted(af,'SELECT id,name'))
migrations=sorted((ROOT/'dotnet/Area11.Core/Data/Migrations').glob('*.sql'));plans=0
with tempfile.TemporaryDirectory(prefix='area11-found-review-') as folder:
 for mode in ('WAL','DELETE'):
  db=sqlite3.connect(str(Path(folder)/(mode+'.db')));db.row_factory=sqlite3.Row
  for m in migrations:db.executescript(m.read_text())
  db.execute('PRAGMA foreign_keys=ON');assert db.execute('PRAGMA journal_mode='+mode).fetchone()[0].upper()==mode
  def fp(sql,id):return json.dumps([tuple(r) for r in db.execute(sql,dict(id=id))])
  def stock(p,b=None):
   assert db.execute(q['missing'],dict(productId=p,batchId=b)).fetchone()[0]==0
   if b is not None:return fp(q['batch'],b)
   assert db.execute('SELECT COUNT(*) FROM stock_take_product_revisions WHERE product_id=?',(p,)).fetchone()[0]==1
   return fp(q['product_rev'],p)+'|'+fp(q['stock_product'],p)
  def session_fp(sid):return fp(q['session'],sid)+'|'+fp(q['sheet'],sid)
  def token(p,sid=1):
   assert db.execute(q['eligible'],dict(id=p)).fetchone()[0]==1
   return str(sid)+'|'+session_fp(sid)+'|'+fp(q['product'],p)+'|'+stock(p)
  def apply_token(sid):return session_fp(sid)+'|'+'|'.join(fp(q[k],sid) for k in ('semantics','unit_rev','units'))
  def capture(i,p,b=None):db.execute(q['capture'],dict(guard=stock(p,b),lineId=i))
  def picker(sid=1):return {r['id'] for r in db.execute(q['picker'],dict(sessionId=sid,term='',like='%%'))}
  def opened(code):
   db.execute(q['open'],dict(code=code,date='2026-11-10 12:00:00',room='R1',categoryId=1,note='Synthetic',userId=1,at='2026-11-10 12:00:00'))
   sid=db.execute('SELECT last_insert_rowid()').fetchone()[0]
   db.execute(q['freeze'],dict(sessionId=sid,room='R1',categoryId=1,at='2026-11-10 12:00:00'));n=db.execute('SELECT changes()').fetchone()[0];assert n==2
   for r in list(db.execute('SELECT id,product_id,batch_id FROM stock_take_items WHERE stock_take_id=?',(sid,))):capture(r[0],r[1],r[2])
   db.execute(q['open_total'],dict(count=n,id=sid));return sid
  def seed():
   db.execute("INSERT INTO users(id,name,role) VALUES(1,'Synthetic owner','owner')")
   db.execute("INSERT INTO categories(id,name) VALUES(1,'Inside'),(2,'Outside')")
   for p,room,category,active in ((1,'R1',1,1),(2,'R1',1,1),(3,'R2',2,1),(4,'R1',1,1),(5,'R1',1,1),(6,'R1',1,0),(7,'R1',1,1),(8,'R1',1,1),(9,'R1',2,1)):
    db.execute("INSERT INTO products(id,name,base_unit,box_strips,strip_tablets,cost_paisa,retail_paisa,room,category_id,active) VALUES(?,?,'tablet',2,10,20000,30000,?,?,?)",(p,'Synthetic '+str(p),room,category,active))
   for b,p,n,active in ((1,1,100,1),(3,3,10,1),(4,4,0,0),(5,5,0,1),(7,7,7,0)):
    db.execute('INSERT INTO batches(id,product_id,batch_no,qty_base,active) VALUES(?,?,?,?,?)',(b,p,'SYN-'+str(b),n,active))
   assert opened('ST-SYN-1')==1
  def add(p,expected=None,sid=1,checked=True):
   if checked:assert expected is not None and expected==token(p,sid),'stale found token'
   row=db.execute('SELECT status FROM stock_takes WHERE id=?',(sid,)).fetchone();assert row and row[0]=='open','missing/closed session'
   assert db.execute(q['active'],dict(id=p)).fetchone(),'inactive/missing product'
   assert not db.execute(q['duplicate'],dict(sessionId=sid,productId=p)).fetchone(),'duplicate found'
   db.execute(q['add'],dict(sessionId=sid,productId=p,at='2026-11-10 12:00:00'));lid=db.execute('SELECT last_insert_rowid()').fetchone()[0]
   capture(lid,p);db.execute(q['add_total'],dict(sessionId=sid));return lid
  def count(lid,n):
   db.execute(q['count'],dict(counted=n,unit='unit',entered=n,diff=n,value=n*20000,userId=1,at='2026-11-10 12:00:00',note='synthetic found count',id=lid))
  def state():return [[tuple(r) for r in db.execute('SELECT * FROM '+t+' ORDER BY rowid')] for t in ('stock_takes','stock_take_items','batches','stock_movements','audit_logs','stock_take_stock_revisions','stock_take_product_revisions','stock_take_pack_revisions','sqlite_sequence')]
  def apply(sid,expected):
   assert expected==apply_token(sid),'stale Apply intent'
   rows=list(db.execute(q['rows'],dict(sessionId=sid)));assert rows
   # Python D120 whole-set preflight; no C# authorization/UnitPolicy/Calc/receipt execution.
   for r in rows:assert r['stockGuard']==stock(r['productId'],r['batchId']),'D120 stock changed'
   extra=0
   for r in rows:
    assert r['batchId'] is None and r['systemQtyBase']==0 and r['countedQtyBase']>0
    n=r['countedQtyBase'];assert int(n)==n
    db.execute(q['found'],dict(productId=r['productId'],batchNo='GINTI-ST-SYN-'+str(sid),at='2026-11-10 12:00:00'));b=db.execute('SELECT last_insert_rowid()').fetchone()[0]
    db.execute(q['update'],dict(qty=n,id=b));db.execute(q['movement'],dict(productId=r['productId'],batchId=b,diff=n,sessionId=sid,code='ST-SYN-'+str(sid),note='Synthetic review',userId=1,at='2026-11-10 12:00:00'));extra+=int(n*r['costPaisa'])
   db.execute(q['status'],dict(diffCount=len(rows),shortPaisa=0,extraPaisa=extra,at='2026-11-10 12:00:00',userId=1,note='Synthetic applied',id=sid))
  def total(p,active=False):return db.execute('SELECT COALESCE(SUM(qty_base),0) FROM batches WHERE product_id=?'+(' AND active=1' if active else ''),(p,)).fetchone()[0]
  labels=('valid no batch','outside room','outside category','inactive zero history','inactive positive history','active zero on sheet','legacy already batched','delivery before search','delivery after search','delivery after Add','room changed after search','category changed after search','pack changed after search','duplicate found','closed picker','missing picker','read fault','two sessions')
  for label in labels:
   db.execute('SAVEPOINT scenario');seed();assert 6 not in picker()
   if label in ('valid no batch','outside room','outside category','inactive zero history','inactive positive history'):
    p={'valid no batch':2,'outside room':3,'outside category':9,'inactive zero history':4,'inactive positive history':7}[label];assert p in picker()
    lid=add(p,token(p));count(lid,5);apply(1,apply_token(1));assert total(p)==({'outside room':15,'inactive positive history':12}.get(label,5))
    print(mode,label,'selected and added; total=',total(p),'active=',total(p,True))
   elif label=='active zero on sheet':assert 5 not in picker();assert db.execute('SELECT system_qty_base FROM stock_take_items WHERE product_id=5').fetchone()[0]==0
   elif label=='legacy already batched':
    assert 1 not in picker();lid=add(1,checked=False);count(lid,100);apply(1,apply_token(1));assert total(1,True)==200
    print(mode,label,'UNVERSIONED disabled-host simulation only; active total=200')
   elif label.startswith('delivery'):
    if label=='delivery before search':
     db.execute("INSERT INTO batches(product_id,batch_no,qty_base) VALUES(8,'NEW',10)");assert 8 in picker();lid=add(8,token(8));count(lid,12);apply(1,apply_token(1));assert total(8,True)==22
     print(mode,label,'fresh found+Apply tokens; preexisting10+newGINTI12=22')
    elif label=='delivery after search':
     expected=token(8);db.execute("INSERT INTO batches(product_id,batch_no,qty_base) VALUES(8,'NEW',10)");before=state()
     try:add(8,expected);raise RuntimeError('stale search accepted')
     except AssertionError as e:assert str(e)=='stale found token'
     assert before==state()
    else:
     lid=add(8,token(8));count(lid,12);expected=apply_token(1);db.execute("INSERT INTO batches(product_id,batch_no,qty_base) VALUES(8,'NEW',10)");before=state()
     try:apply(1,expected);raise RuntimeError('D120 bypass')
     except AssertionError as e:assert str(e)=='D120 stock changed'
     assert before==state()
   elif label.endswith('changed after search'):
    expected=token(2);column={'room changed after search':"room='R2'",'category changed after search':'category_id=2','pack changed after search':'box_strips=3'}[label]
    db.execute('UPDATE products SET '+column+' WHERE id=2')
    if label.startswith('pack'):
     before=state()
     try:add(2,expected);raise RuntimeError('pack bypass')
     except AssertionError as e:assert str(e)=='stale found token'
     assert before==state()
    else:assert expected==token(2);add(2,expected)
   elif label=='duplicate found':
    add(2,token(2));assert 2 not in picker();before=state()
    try:add(2,checked=False);raise RuntimeError('duplicate accepted')
    except AssertionError as e:assert str(e)=='duplicate found'
    assert before==state()
   elif label in ('closed picker','missing picker'):
    sid=1
    if label=='closed picker':db.execute("UPDATE stock_takes SET status='cancelled' WHERE id=1")
    else:sid=999
    assert 2 in picker(sid);expected=token(2,sid);before=state()
    try:add(2,expected,sid);raise RuntimeError('closed/missing accepted')
    except AssertionError as e:assert str(e)=='missing/closed session'
    assert before==state()
   elif label=='read fault':
    db.execute('ALTER TABLE products RENAME TO synthetic_missing_products')
    try:picker();raise RuntimeError('missing read failure')
    except sqlite3.OperationalError:pass
   elif label=='two sessions':
    assert opened('ST-SYN-2')==2
    lid=add(2,token(2),1);count(lid,3);lid=add(2,token(2,2),2);count(lid,4);one=apply_token(1);two=apply_token(2)
    apply(1,one);before=state()
    try:apply(2,two);raise RuntimeError('second D120 bypass')
    except AssertionError as e:assert str(e)=='D120 stock changed'
    assert before==state()
   if label!='read fault':assert not list(db.execute('PRAGMA foreign_key_check'))
   for table in ('sales','purchases','payments'):assert db.execute('SELECT COUNT(*) FROM '+table).fetchone()[0]==0
   db.execute('ROLLBACK TO scenario');db.execute('RELEASE scenario');plans+=1
  db.close()
print('PASS',len(migrations),'migrations;',plans,'synthetic extracted-SQL found eligibility/legacy/control plans WAL+DELETE.NOT C#/auth/provider/WPF or a fix.')
print('SourceSHA256',hashlib.sha256(s.encode()).hexdigest())
for name in ('picker','freeze','duplicate','add','product','found'):
 print(name,hashlib.sha256(q[name].encode()).hexdigest())
```
