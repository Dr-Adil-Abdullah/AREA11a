#!/usr/bin/env python3
"""Saved Found preflight extracted SQL/revisions on synthetic WAL+DELETE DBs.
Python owns encoding/guards/auth assumptions/math/transactions; NOT C#/provider/WPF proof.
"""
from pathlib import Path
import sys,sqlite3,tempfile,json,hashlib
ROOT=Path(__file__).resolve().parents[1];sys.path.insert(0,str(ROOT/'tools'))
from check_ledger_posting_sqlite import quoted
s=(ROOT/'dotnet/Area11.Core/Services/StockTakeService.cs').read_text()
old=s.split('public ServiceResult AddFound(',1)[1].split('public ServiceResult Count(',1)[0]
assert 'ReadFoundProducts' in old and 'batch_id IS NULL' in old
ap=s.split('private ServiceResult<StockTakeResult> ApplyInside(',1)[1].split('public ServiceResult Cancel(',1)[0]
af=s.split('private string ApplyEditFingerprint(',1)[1].split('/// <summary>Open has',1)[0]
sf=s.split('private string SessionEditFingerprint(',1)[1].split('private string FoundEditFingerprint(',1)[0]
sg=s.split('private string StockGuard(',1)[1].split('private void RequireFrozenStock(',1)[0]
count=s.split('public ServiceResult Count(',1)[1].split('public ServiceResult ClearCount(',1)[0]
op=s.split('private ServiceResult<StockTakeSession> OpenInside(',1)[1].split('public ServiceResult AddFound(',1)[0]
helper=s.split('private List<Product> ReadFoundProducts(',1)[1].split('// ------------------------------------------------------------------ helpers',1)[0]
guard=s.split('private void RequireUnbatchedFound(',1)[1].split('private sealed class StockGuardRow',1)[0]
scope=s.split('private void RequireCurrentScope(',1)[1].split('private sealed class StockGuardRow',1)[0]
q=dict(scope=quoted(scope,'SELECT COUNT(*) FROM products p'),conflict=quoted(guard,'SELECT EXISTS'),open=quoted(op,'INSERT INTO stock_takes'),freeze=quoted(op,'INSERT INTO stock_take_items'),open_total=quoted(op,'UPDATE stock_takes'),
 oldadd=quoted(old,'INSERT INTO stock_take_items'),oldtotal=quoted(old,'UPDATE stock_takes'),eligible=quoted(helper,'SELECT p.id'),
 capture=quoted(s,'UPDATE stock_take_items SET stock_guard='),count=quoted(count,'UPDATE stock_take_items'),
 rows=quoted(ap,'SELECT i.id'),found=quoted(ap,'INSERT INTO batches'),update=quoted(ap,'UPDATE batches SET qty_base'),movement=quoted(ap,'INSERT INTO stock_movements'),status=quoted(ap,'UPDATE stock_takes'),skipped=quoted(ap,'SELECT COUNT(1)'),
 missing=quoted(sg,'SELECT COUNT(1) FROM batches'),batch=quoted(sg.split('return batchId.HasValue',1)[1].split(': _db.Fingerprint',1)[0],'SELECT b.id'),product=quoted(sg.split(': _db.Fingerprint',1)[1],'SELECT b.id'),revision=quoted(sg,'SELECT product_id,revision'),
 session=quoted(sf,'SELECT * FROM stock_takes'),sheet=quoted(sf,'SELECT * FROM stock_take_items'),evidence=quoted(af,'SELECT COUNT(*) FROM stock_take_items'),unit_evidence=quoted(af,'SELECT COUNT(*) FROM stock_take_unit_revision'),semantics=quoted(af,'SELECT i.id,p.id'),unit_revision=quoted(af,'SELECT id,revision'),units=quoted(af,'SELECT id,name'),
 audit=quoted((ROOT/'dotnet/Area11.Core/Services/AuditService.cs').read_text(),'INSERT INTO audit_logs'))
assert 'RequireUnbatchedFound(connection, line);' in ap
labels=['valid found','old active positive','old active zero','old active negative','old inactive negative','valid counted zero','old inactive positive','old inactive zero',
 'old ordinary duplicate','old counted zero','old uncounted','later delivery','pre038 null guard','malformed guard','missing stock evidence',
 'scope outside before Add','scope moved after Add','product inactive after count','cost only','stale reviewed count',
 'fresh review still invalid','legacy unversioned invalid','two distinct found products']
plans=0;migrations=sorted((ROOT/'dotnet/Area11.Core/Data/Migrations').glob('*.sql'))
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
   # FIXTURE ONLY: insert an old saved row, not a current public Add bypass. Python assumes authorized owner/open.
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
   if label in ('old active negative','old inactive negative'):
    db.execute("INSERT INTO batches(product_id,batch_no,qty_base,active) VALUES(2,'SYN-NEGATIVE',-5,?)",(1 if label=='old active negative' else 0,))
   if label in ('old active zero','old inactive zero'):db.execute("INSERT INTO batches(product_id,batch_no,qty_base,active) VALUES(2,'SYN-ZERO',0,?)",(1 if label=='old active zero' else 0,))
   if label=='scope outside before Add':db.execute("UPDATE products SET room='R2',category_id=2 WHERE id=2")
   p=1 if label=='old ordinary duplicate' else 2;i=oldadd(p)
   if label!='old uncounted':counted(i,100 if p==1 else (0 if label in ('old counted zero','valid counted zero') else 12))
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
  def post(expected):
   if expected is not None:assert expected==intent(),'intent changed'
   t=db.execute('SELECT code,status FROM stock_takes WHERE id=1').fetchone();assert t and t['status']=='open','closed'
   rows=list(db.execute(q['rows'],dict(sessionId=1)));assert rows,'empty counted set'
   for r in rows:assert r['stockGuard'] and r['stockGuard']==stock(r['productId'],r['batchId']),'D120 stock changed'
   for r in rows:
    if r['batchId'] is None:assert db.execute(q['conflict'],dict(productId=r['productId'])).fetchone()[0]==0,'Found batch conflict'
   for r in rows:assert db.execute(q['scope'],dict(sessionId=1,productId=r['productId'])).fetchone()[0]==1,'current scope conflict'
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
   for bad in ('old active positive','old active zero','old inactive positive','old inactive zero','old active negative','old inactive negative','old ordinary duplicate','old counted zero','fresh review still invalid','legacy unversioned invalid'):fails[bad]='Found batch conflict'
   for bad in ('scope outside before Add','scope moved after Add','product inactive after count'):fails[bad]='current scope conflict'
   if label in fails:
    try:post(None if label=='legacy unversioned invalid' else expected);raise RuntimeError('unexpected post '+label)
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
    if label=='valid counted zero':assert (new,total,extra)==(0,0,0)
    if label=='valid found':assert (new,total,extra)==(1,12,240000)
    if label=='two distinct found products':assert new==2
    if label=='cost only':assert extra==240000 and db.execute("SELECT cost_paisa FROM batches WHERE product_id=2 AND batch_no LIKE 'GINTI-%'").fetchone()[0]==30000
    result=f'APPLIED new={new} short={short} extra={extra} skipped={skipped} product2/all={total} active={active}'
   assert not list(db.execute('PRAGMA foreign_key_check'))
   print(mode,label,'=>',result)
   db.execute('ROLLBACK TO scenario');db.execute('RELEASE scenario');plans+=1
  for timing in ('BEFORE','AFTER'):
   db.execute('SAVEPOINT fault');expected,_=seed('valid found')
   db.execute('CREATE TRIGGER found_apply_fault '+timing+" INSERT ON batches BEGIN SELECT RAISE(ABORT,'synthetic'); END;")
   before=state();db.execute('SAVEPOINT work')
   try:post(expected);raise RuntimeError('missing statement fault')
   except sqlite3.IntegrityError:db.execute('ROLLBACK TO work');db.execute('RELEASE work')
   assert before==state();db.execute('DROP TRIGGER found_apply_fault');post(expected)
   db.execute('ROLLBACK TO fault');db.execute('RELEASE fault');plans+=1
  # Valid found precedes invalid found; no first ordinary write may occur either.
  db.execute('SAVEPOINT mixed');expected,_=seed('valid found')
  db.execute("INSERT INTO batches(product_id,batch_no,qty_base) VALUES(3,'SYN-LATER-FOUND',10)")
  j=oldadd(3);counted(j,4);expected=intent()
  db.execute("CREATE TRIGGER no_first_write BEFORE UPDATE OF qty_base ON batches BEGIN SELECT RAISE(ABORT,'first write must not happen'); END;")
  before=state()
  try:post(expected);raise RuntimeError('missing whole-set conflict')
  except AssertionError as e:assert str(e)=='Found batch conflict'
  assert before==state();db.execute('ROLLBACK TO mixed');db.execute('RELEASE mixed');plans+=1
  # Actual extracted existence query must throw on a missing table, never invent absence.
  db.execute('SAVEPOINT read_fault');seed('valid found');db.execute('ALTER TABLE batches RENAME TO synthetic_missing_batches');before=state()
  try:db.execute(q['conflict'],dict(productId=2));raise RuntimeError('missing existence-read fault')
  except sqlite3.OperationalError:pass
  assert state()==before;db.execute('ROLLBACK TO read_fault');db.execute('RELEASE read_fault');plans+=1
  # Real SQLite COMMIT fault with Python orchestration, NOT provider outcome classification.
  seed('valid found');db.commit()
  db.execute('CREATE TABLE found_apply_deferred(id INTEGER REFERENCES products(id) DEFERRABLE INITIALLY DEFERRED)')
  db.execute('CREATE TRIGGER found_apply_commit AFTER INSERT ON batches BEGIN INSERT INTO found_apply_deferred(id) VALUES(-999); END;');db.commit()
  expected=intent();before=state();db.execute('BEGIN IMMEDIATE');post(expected)
  try:db.commit();raise RuntimeError('missing COMMIT fault')
  except sqlite3.IntegrityError:db.rollback()
  assert before==state() and not list(db.execute('PRAGMA foreign_key_check'));plans+=1
  db.close()
print('PASS',len(migrations),'migrations;',plans,'saved-Found Apply preflight/whole-set/zero/legacy/context/read/rollback/COMMIT synthetic SQL plans WAL+DELETE.NOT C#/auth/provider/WPF or scope/active lifecycle proof.')
print('SourceSHA256',hashlib.sha256(s.encode()).hexdigest())
