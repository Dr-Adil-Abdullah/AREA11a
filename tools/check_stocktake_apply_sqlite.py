#!/usr/bin/env python3
"""Extracted Apply intent/stock/read/write SQL, actual revision triggers; WAL+DELETE synthetic DBs.
Python owns encoding, branch/auth assumptions, integer math and Tx/fault handling.
NOT C#/Microsoft.Data.Sqlite/authorization/Numbering/WPF/durable identity execution.
"""
from pathlib import Path
import sqlite3
import tempfile
import json
from check_ledger_posting_sqlite import quoted
ROOT = Path(__file__).resolve().parents[1]


def run():
    source = (ROOT/'dotnet/Area11.Core/Services/StockTakeService.cs').read_text()
    apply = source.split('private ServiceResult<StockTakeResult> ApplyInside(',1)[1].split('public ServiceResult Cancel(',1)[0]
    intent = source.split('private string ApplyEditFingerprint(',1)[1].split('/// <summary>Open has',1)[0]
    session = source.split('private string SessionEditFingerprint(',1)[1].split('private string FoundEditFingerprint(',1)[0]
    stock = source.split('private string StockGuard(',1)[1].split('private void RequireFrozenStock(',1)[0]
    count = source.split('public ServiceResult Count(',1)[1].split('public ServiceResult ClearCount(',1)[0]
    clear = source.split('public ServiceResult ClearCount(',1)[1].split('public ServiceResult<StockTakeResult> Apply(',1)[0]
    review = source.split('public ServiceResult<StockTakeReviewForm> LoadReview(',1)[1].split('private const string ApplyEditChanged',1)[0]
    q = dict(rows=quoted(apply,'SELECT i.id'), update=quoted(apply,'UPDATE batches SET qty_base'),
        found=quoted(apply,'INSERT INTO batches'), movement=quoted(apply,'INSERT INTO stock_movements'),
        status=quoted(apply,'UPDATE stock_takes'), skipped=quoted(apply,'SELECT COUNT(1)'),
        count=quoted(count,'UPDATE stock_take_items'), clear=quoted(clear,'UPDATE stock_take_items'),
        capture=quoted(source,'UPDATE stock_take_items SET stock_guard='),
        missing=quoted(stock,'SELECT COUNT(1) FROM batches'),
        batch=quoted(stock.split('return batchId.HasValue',1)[1].split(': _db.Fingerprint',1)[0],'SELECT b.id'),
        product=quoted(stock.split(': _db.Fingerprint',1)[1],'SELECT b.id'), product_revision=quoted(stock,'SELECT product_id,revision'),
        session=quoted(session,'SELECT * FROM stock_takes'), sheet=quoted(session,'SELECT * FROM stock_take_items'),
        evidence=quoted(intent,'SELECT COUNT(*) FROM stock_take_items'), semantics=quoted(intent,'SELECT i.id,p.id'),
        unit_evidence=quoted(intent,'SELECT COUNT(*) FROM stock_take_unit_revision'),
        unit_revision=quoted(intent,'SELECT id,revision'), units=quoted(intent,'SELECT id,name'),
        current=quoted(review,'SELECT id FROM stock_takes'),
        stored=quoted(source.split('private StockTakeSession? LoadSession(',1)[1],'SELECT t.id'),
        history=quoted(source.split('private List<StockTakeSession> ReadHistory(',1)[1].split('/// <summary>The sheet',1)[0],'SELECT t.id'),
        audit=quoted((ROOT/'dotnet/Area11.Core/Services/AuditService.cs').read_text(),'INSERT INTO audit_logs'))
    migrations = sorted((ROOT/'dotnet/Area11.Core/Data/Migrations').glob('*.sql')); plans = 0
    with tempfile.TemporaryDirectory(prefix='area11-apply-intent-') as folder:
        for mode in ('WAL','DELETE'):
            db = sqlite3.connect(str(Path(folder)/(mode+'.db')));db.row_factory=sqlite3.Row
            for migration in migrations:db.executescript(migration.read_text())
            db.execute('PRAGMA foreign_keys=ON');assert db.execute('PRAGMA journal_mode='+mode).fetchone()[0].upper()==mode
            def fp(sql,id):return json.dumps([tuple(r) for r in db.execute(sql,dict(id=id))])
            def stock_fp(p,b):
                assert db.execute(q['missing'],dict(productId=p,batchId=b)).fetchone()[0]==0,'stock evidence'
                if b is not None:return fp(q['batch'],b)
                assert db.execute('SELECT COUNT(*) FROM stock_take_product_revisions WHERE product_id=?',(p,)).fetchone()[0]==1
                return fp(q['product_revision'],p)+'|'+fp(q['product'],p)
            def apply_fp(sid=1):
                assert db.execute(q['evidence'],dict(id=sid)).fetchone()[0]==0,'pack evidence'
                assert db.execute(q['unit_evidence']).fetchone()[0]==1,'unit evidence'
                return '|'.join(fp(q[k],sid) for k in ('session','sheet','semantics','unit_revision','units'))
            def freeze(i,p,b):db.execute(q['capture'],dict(guard=stock_fp(p,b),lineId=i))
            def counted(i,n,note=None):
                r=db.execute('SELECT system_qty_base,system_cost_paisa FROM stock_take_items WHERE id=?',(i,)).fetchone()
                db.execute(q['count'],dict(id=i,counted=n,unit='unit',entered=n,diff=n-r[0],value=int((n-r[0])*r[1]),userId=1,at='2026-11-10 12:00:00',note=note))
            def seed():
                db.execute("INSERT INTO users(id,name,role) VALUES(1,'Synthetic owner','owner')")
                for p,n in ((1,100),(2,50),(3,30),(4,None)):
                    db.execute("INSERT INTO products(id,name,base_unit,box_strips,strip_tablets,cost_paisa,retail_paisa) VALUES(?,?,'tablet',2,10,20000,30000)",(p,'Synthetic '+str(p)))
                    if n is not None:db.execute('INSERT INTO batches(id,product_id,batch_no,qty_base) VALUES(?,?,?,?)',(p,p,'SYN-'+str(p),n))
                db.execute("UPDATE units SET whole_only=0 WHERE name='tablet'");assert db.execute("SELECT COUNT(*) FROM units WHERE name='tablet'").fetchone()[0]==1
                db.execute("INSERT INTO stock_takes(id,code,note,items_count) VALUES(1,'ST-SYN','reviewed note',3)")
                for i,n in ((1,100),(2,50),(3,30)):
                    db.execute('INSERT INTO stock_take_items(id,stock_take_id,product_id,batch_id,system_qty_base,system_cost_paisa) VALUES(?,1,?,?,?,20000)',(i,i,i,n));freeze(i,i,i)
                counted(1,90);counted(2,40)
            def state():return [[tuple(r) for r in db.execute('SELECT * FROM '+t+' ORDER BY rowid')] for t in (
                'stock_takes','stock_take_items','batches','stock_movements','audit_logs','stock_take_stock_revisions','stock_take_product_revisions','stock_take_pack_revisions','stock_take_unit_revision','sqlite_sequence')]
            def post(expected):
                assert expected==apply_fp(),'intent changed'
                session=db.execute(q['stored'],dict(id=1)).fetchone();assert session and session['status']=='open','closed'
                rows=list(db.execute(q['rows'],dict(sessionId=1)));assert rows,'nothing counted'
                for r in rows:assert r['stockGuard'] and r['stockGuard']==stock_fp(r['productId'],r['batchId']),'D120 stock changed'
                short=extra=diffs=found=0
                for r in rows:
                    n=r['countedQtyBase'];assert n>=0 and n==int(n),'integer-only probe'
                    b=r['batchId'];delta=n-r['systemQtyBase']
                    if b is None:
                        if n<=0:continue
                        db.execute(q['found'],dict(productId=r['productId'],batchNo='GINTI-'+session['code'],at='2026-11-10 12:00:00'))
                        b=db.execute('SELECT last_insert_rowid()').fetchone()[0];found+=1
                    db.execute(q['update'],dict(qty=n,id=b))
                    db.execute(q['movement'],dict(productId=r['productId'],batchId=b,diff=delta,sessionId=1,code=session['code'],note='Synthetic integer probe',userId=1,at='2026-11-10 12:00:00'))
                    if delta:
                        diffs+=1
                        if delta<0:short+=int(-delta*r['costPaisa'])
                        else:extra+=int(delta*r['costPaisa'])
                skipped=db.execute(q['skipped'],dict(sessionId=1)).fetchone()[0]
                db.execute(q['status'],dict(diffCount=diffs,shortPaisa=short,extraPaisa=extra,at='2026-11-10 12:00:00',userId=1,note='Applied synthetic',id=1))
                db.execute(q['audit'],dict(at='2026-11-10 12:00:00',userId=1,userName='Synthetic',action='stock_take_apply',module='StockTake',entity='stock_takes',entityId=session['code'],oldValue='open',newValue='synthetic',details=None))
                return db.execute(q['stored'],dict(id=1)).fetchone(),[r['id'] for r in rows],skipped,found
            cases=[('unchanged',[],True),
                ('count changed',[q['count']],False), # Parameterized separately below.
                ('count cleared',[q['clear']],False),
                ('uncounted zero',[],False),('count ABA',[],False),('note changed',[],False),
                ('session note',["UPDATE stock_takes SET note='new'"],False),
                ('new found',[],False),('new found counted',[],False),
                ('name',["UPDATE products SET name='new' WHERE id=1"],False),
                ('base unit',["UPDATE products SET base_unit='capsule' WHERE id=1"],False),
                ('pack',["UPDATE products SET box_strips=3 WHERE id=1"],False),
                ('pack ABA',["UPDATE products SET box_strips=3 WHERE id=1","UPDATE products SET box_strips=2 WHERE id=1"],False),
                ('unit',["UPDATE units SET whole_only=1 WHERE name='tablet'"],False),
                ('unit ABA',["UPDATE units SET whole_only=1 WHERE name='tablet'","UPDATE units SET whole_only=0 WHERE name='tablet'"],False),
                ('price only',['UPDATE products SET cost_paisa=99999,retail_paisa=888888 WHERE id=1'],True),
                ('unrelated product',["UPDATE products SET box_strips=3 WHERE id=4"],True),
                ('uncounted stock',['UPDATE batches SET qty_base=29 WHERE id=3'],True),
                ('counted stock',['UPDATE batches SET qty_base=99 WHERE id=1'],False),
                ('stock ABA',['UPDATE batches SET qty_base=99 WHERE id=1','UPDATE batches SET qty_base=100 WHERE id=1'],False),
                ('missing pack',['DELETE FROM stock_take_pack_revisions WHERE product_id=1'],False),
                ('missing unit',['DELETE FROM stock_take_unit_revision'],False),
                ('all clear',[],False),('closed',["UPDATE stock_takes SET status='cancelled'"],False),
                ('no-op pack',['UPDATE products SET box_strips=box_strips WHERE id=1'],True),
                ('fresh count review',[],True),('fresh stock review',['UPDATE batches SET qty_base=99 WHERE id=1'],False)]
            for label,changes,allowed in cases:
                db.execute('SAVEPOINT scenario');seed();expected=apply_fp()
                if label=='count changed':counted(1,80)
                elif label=='count cleared':db.execute(q['clear'],dict(id=1))
                else:
                    for sql in changes:db.execute(sql)
                if label=='uncounted zero':counted(3,0)
                if label=='count ABA':counted(1,80);counted(1,90)
                if label=='note changed':counted(1,90,'new note')
                if label.startswith('new found'):
                    db.execute('INSERT INTO stock_take_items(id,stock_take_id,product_id,system_qty_base,system_cost_paisa) VALUES(4,1,4,0,20000)');freeze(4,4,None)
                    if label.endswith('counted'):counted(4,5)
                if label=='all clear':db.execute(q['clear'],dict(id=1));db.execute(q['clear'],dict(id=2))
                if label=='fresh count review':counted(1,80);expected=apply_fp()
                if label=='fresh stock review':expected=apply_fp()
                before=state()
                try:stored,ids,skipped,found=post(expected)
                except AssertionError:
                    assert not allowed,(mode,label);assert state()==before,(mode,label)
                else:
                    assert allowed,(mode,label);assert ids==[1,2] and skipped==1 and found==0
                    assert stored['status']=='applied';assert stored['shortPaisa']==(600000 if label=='fresh count review' else 400000)
                assert not list(db.execute('PRAGMA foreign_key_check'));plans+=1
                db.execute('ROLLBACK TO scenario');db.execute('RELEASE scenario')
            for timing in ('BEFORE','AFTER'):
                for event in ('UPDATE OF qty_base ON batches','INSERT ON stock_movements','UPDATE OF status ON stock_takes','INSERT ON audit_logs'):
                    db.execute('SAVEPOINT scenario');seed();expected=apply_fp();before=state()
                    db.execute('CREATE TRIGGER synthetic_fault '+timing+' '+event+" BEGIN SELECT RAISE(ABORT,'synthetic'); END;")
                    db.execute('SAVEPOINT work')
                    try:post(expected);raise RuntimeError('missing statement fault')
                    except sqlite3.IntegrityError:db.execute('ROLLBACK TO work');db.execute('RELEASE work')
                    assert state()==before;db.execute('DROP TRIGGER synthetic_fault');post(expected);plans+=1
                    db.execute('ROLLBACK TO scenario');db.execute('RELEASE scenario')
            db.execute('SAVEPOINT scenario');seed();expected=apply_fp()
            db.execute("CREATE TRIGGER synthetic_stored AFTER UPDATE OF status ON stock_takes WHEN NEW.status='applied' BEGIN UPDATE stock_takes SET short_paisa=123,note='stored synthetic' WHERE id=NEW.id; END;")
            stored,ids,_,_=post(expected);assert stored['shortPaisa']==123 and stored['note']=='stored synthetic' and ids==[1,2];plans+=1
            db.execute('ROLLBACK TO scenario');db.execute('RELEASE scenario')
            # Actual throwing read SQL: verified empty, pinned vs latest, missing pin, read fault.
            assert db.execute(q['current']).fetchone() is None and not list(db.execute(q['history']));plans+=1
            db.execute('SAVEPOINT scenario');seed();db.execute("INSERT INTO stock_takes(id,code) VALUES(2,'ST-SECOND')")
            assert db.execute(q['current']).fetchone()[0]==2
            assert db.execute(q['stored'],dict(id=1)).fetchone()['id']==1 and len(list(db.execute(q['history'])))==2;plans+=1
            assert db.execute(q['stored'],dict(id=99999)).fetchone() is None;plans+=1
            db.execute('ALTER TABLE stock_takes RENAME TO synthetic_missing')
            try:db.execute(q['history']);raise RuntimeError('missing read fault')
            except sqlite3.OperationalError:pass
            plans+=1;db.execute('ROLLBACK TO scenario');db.execute('RELEASE scenario')
            # Python sqlite3 commit fault. Does NOT execute/verify C# outcome classification.
            seed();expected=apply_fp();db.execute('CREATE TABLE synthetic_deferred(id INTEGER REFERENCES products(id) DEFERRABLE INITIALLY DEFERRED)')
            db.execute('CREATE TRIGGER synthetic_commit AFTER UPDATE OF status ON stock_takes BEGIN INSERT INTO synthetic_deferred(id) VALUES(-999); END;');db.commit();before=state()
            db.execute('BEGIN IMMEDIATE');post(expected)
            try:db.commit();raise RuntimeError('missing commit fault')
            except sqlite3.IntegrityError:db.rollback()
            assert state()==before;plans+=1
            for table in ('sales','purchases','payments'):assert db.execute('SELECT COUNT(*) FROM '+table).fetchone()[0]==0
            assert not list(db.execute('PRAGMA foreign_key_check'));db.close()
    print(f'PASS {len(migrations)} migrations/{plans} Apply intent/extracted-SQL/revision/fault/review plans WAL+DELETE. NOT C#/auth/provider/WPF/durable identity proof.')


if __name__=='__main__':run()
