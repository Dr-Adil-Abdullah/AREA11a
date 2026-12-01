#!/usr/bin/env python3
"""D-121 shared eligibility SQL/revisions on synthetic WAL+DELETE databases.
Python owns guards, fingerprint encoding, transactions and fault orchestration.
NOT C#/authentication/Microsoft.Data.Sqlite/receipt/WPF execution or certification.
"""
from pathlib import Path
import sqlite3
import tempfile
import json
from check_ledger_posting_sqlite import quoted
ROOT = Path(__file__).resolve().parents[1]


def run():
    source=(ROOT/'dotnet/Area11.Core/Services/StockTakeService.cs').read_text()
    add=source.split('public ServiceResult AddFound(',1)[1].split('public ServiceResult Count(',1)[0]
    helper=source.split('private List<Product> ReadFoundProducts(',1)[1].split('// ------------------------------------------------------------------ helpers',1)[0]
    ff=source.split('private string FoundEditFingerprint(',1)[1].split('private void RequireSessionEdit(',1)[0]
    sf=source.split('private string SessionEditFingerprint(',1)[1].split('private string FoundEditFingerprint(',1)[0]
    sg=source.split('private string StockGuard(',1)[1].split('private void RequireFrozenStock(',1)[0]
    legacy=source.split('public List<Product> NotOnSheet(',1)[1].split('public ServiceResult<IReadOnlyList<Product>> LoadFound(',1)[0]
    q=dict(catalogue=quoted(legacy,'SELECT p.id'),eligible=quoted(helper,'SELECT p.id'),insert=quoted(add,'INSERT INTO stock_take_items'),
        totals=quoted(add,'UPDATE stock_takes'),product=quoted(ff,'SELECT p.id'),evidence=quoted(ff,'SELECT COUNT(*)'),
        session=quoted(sf,'SELECT * FROM stock_takes'),sheet=quoted(sf,'SELECT * FROM stock_take_items'),
        revision=quoted(sg,'SELECT product_id,revision'),batches=quoted(sg.split(': _db.Fingerprint',1)[1],'SELECT b.id'),
        capture=quoted(source,'UPDATE stock_take_items SET stock_guard='))
    migrations=sorted((ROOT/'dotnet/Area11.Core/Data/Migrations').glob('*.sql'));plans=0
    with tempfile.TemporaryDirectory(prefix='area11-found-eligibility-') as folder:
        for mode in ('WAL','DELETE'):
            db=sqlite3.connect(str(Path(folder)/(mode+'.db')))
            for m in migrations:db.executescript(m.read_text())
            db.execute('PRAGMA foreign_keys=ON');assert db.execute('PRAGMA journal_mode='+mode).fetchone()[0].upper()==mode
            db.executescript("""
INSERT INTO users(id,name,role) VALUES(1,'Synthetic owner','owner');
INSERT INTO categories(id,name) VALUES(1,'Synthetic Inside'),(2,'Synthetic Outside');
INSERT INTO products(id,name,room,category_id,base_unit,box_strips,strip_tablets,cost_paisa) VALUES
(1,'AAA Stocked','R1',1,'tablet',2,10,20000),(2,'ZZZ Found','R1',1,'tablet',2,10,20000);
INSERT INTO batches(id,product_id,batch_no,qty_base) VALUES(1,1,'SYN-BOOK',100);
INSERT INTO stock_takes(id,code,status,room,category_id,user_id) VALUES(1,'ST-SYN','open','R1',1,1);
INSERT INTO stock_take_items(stock_take_id,product_id,batch_id,system_qty_base,system_cost_paisa) VALUES(1,1,1,100,20000);
""")
            db.commit()
            def eligible(p=None,sid=1,text=''):
                return list(db.execute(q['eligible'],dict(sessionId=sid,productId=p,term=text,like='%'+text+'%')))
            def fp(sql,id):return json.dumps(list(db.execute(sql,dict(id=id))))
            def stock(p):return fp(q['revision'],p)+'|'+fp(q['batches'],p)
            def token(p=2,sid=1):
                assert db.execute(q['evidence'],dict(id=p)).fetchone()==(1,)
                return str(sid)+'|'+fp(q['session'],sid)+'|'+fp(q['sheet'],sid)+'|'+fp(q['product'],p)+'|'+stock(p)
            def state():return list(db.iterdump())
            def added(p=2,sid=1,expected=None):
                if expected is not None:assert expected==token(p,sid),'stale context'
                assert len(eligible(p,sid))==1,'ineligible'
                db.execute(q['insert'],dict(sessionId=sid,productId=p,at='2026-11-10 12:00:00'))
                line=db.execute('SELECT last_insert_rowid()').fetchone()[0]
                db.execute(q['capture'],dict(guard=stock(p),lineId=line))
                db.execute(q['totals'],dict(sessionId=sid));return line
            cases=[('no batch',[],True),
                ('active zero',["INSERT INTO batches(product_id,batch_no,qty_base,active) VALUES(2,'SYN',0,1)"],False),
                ('active positive',["INSERT INTO batches(product_id,batch_no,qty_base,active) VALUES(2,'SYN',10,1)"],False),
                ('active historical negative',["INSERT INTO batches(product_id,batch_no,qty_base,active) VALUES(2,'SYN',-5,1)"],False),
                ('inactive zero',["INSERT INTO batches(product_id,batch_no,qty_base,active) VALUES(2,'SYN',0,0)"],False),
                ('inactive positive',["INSERT INTO batches(product_id,batch_no,qty_base,active) VALUES(2,'SYN',10,0)"],False),
                ('inactive historical negative',["INSERT INTO batches(product_id,batch_no,qty_base,active) VALUES(2,'SYN',-5,0)"],False),
                ('room mismatch',["UPDATE products SET room='R2' WHERE id=2"],False),
                ('category mismatch',['UPDATE products SET category_id=2 WHERE id=2'],False),
                ('room null',['UPDATE products SET room=NULL WHERE id=2'],False),
                ('category null',['UPDATE products SET category_id=NULL WHERE id=2'],False),
                ('inactive product',['UPDATE products SET active=0 WHERE id=2'],False),
                ('already found',['INSERT INTO stock_take_items(stock_take_id,product_id,system_qty_base) VALUES(1,2,0)'],False),
                ('closed session',["UPDATE stock_takes SET status='cancelled' WHERE id=1"],False),
                ('global scope',["UPDATE stock_takes SET room=NULL,category_id=NULL WHERE id=1","UPDATE products SET room='R2',category_id=2 WHERE id=2"],True)]
            for label,changes,allowed in cases:
                db.execute('SAVEPOINT scenario')
                for sql in changes:db.execute(sql)
                before=state();assert bool(eligible(2))==allowed,(mode,label)
                if allowed:
                    line=added(expected=token());assert db.execute('SELECT batch_id,system_qty_base,system_cost_paisa FROM stock_take_items WHERE id=?',(line,)).fetchone()==(None,0.0,20000)
                    assert not eligible(2);assert db.execute('SELECT COUNT(*) FROM batches WHERE product_id=2').fetchone()==(0,)
                else:
                    try:added();raise RuntimeError('eligibility bypass '+label)
                    except AssertionError as e:assert str(e)=='ineligible'
                    assert state()==before
                assert not list(db.execute('PRAGMA foreign_key_check'));db.execute('ROLLBACK TO scenario');db.execute('RELEASE scenario');plans+=1
            # Disabled-host catalogue retains metadata, never ineligible Found tokens/authority.
            for sid,batched in ((-999,False),(1,True)):
                db.execute('SAVEPOINT catalogue')
                db.execute("UPDATE products SET strength_value=50,strength_unit='ml',pack_size_label='50 mL bottle' WHERE id=2")
                if batched:db.execute("INSERT INTO batches(product_id,batch_no,qty_base) VALUES(2,'SYN-CATALOGUE',10)")
                before=state()
                rows=list(db.execute(q['catalogue'],dict(sessionId=sid,term='ZZZ',like='%ZZZ%')))
                assert len(rows)==1 and rows[0][0]==2 and rows[0][-3:]==(50.0,'ml','50 mL bottle')
                assert not eligible(2,sid) # C# issues no token on this branch; Python verifies predicate only.
                try:added(sid=sid);raise RuntimeError('catalogue bypass')
                except AssertionError as e:assert str(e)=='ineligible'
                assert state()==before
                db.execute('ROLLBACK TO catalogue');db.execute('RELEASE catalogue');plans+=1
            # A batch after freeze but before a fresh search: no candidate even with fresh evidence.
            # The exact same statement is covered above for all active/inactive/qty cases.
            changes=[("UPDATE products SET room='R2' WHERE id=2",False),
                     ('UPDATE products SET category_id=2 WHERE id=2',False),
                     ('UPDATE products SET cost_paisa=30000 WHERE id=2',False),
                     ('UPDATE products SET box_strips=3 WHERE id=2',False),
                     ('UPDATE products SET retail_paisa=32000 WHERE id=2',True),
                     ("UPDATE products SET room='R2' WHERE id=2; UPDATE products SET room='R1' WHERE id=2",True),
                     ("INSERT INTO batches(product_id,batch_no,qty_base) VALUES(2,'SYN-ABA',0); DELETE FROM batches WHERE product_id=2",False)]
            for sql,matches in changes:
                db.execute('SAVEPOINT scenario');expected=token()
                for statement in sql.split(';'):
                    if statement.strip():db.execute(statement)
                assert (expected==token())==matches
                before=state()
                if matches:added(expected=expected)
                else:
                    try:added(expected=expected);raise RuntimeError('stale accepted')
                    except AssertionError as e:assert str(e)=='stale context'
                    assert state()==before
                db.execute('ROLLBACK TO scenario');db.execute('RELEASE scenario');plans+=1
            before=state();assert not eligible(sid=-999);assert state()==before;plans+=1
            before=state();assert not eligible(text='UNMATCHED');assert len(eligible(text='ZZZ'))==1;assert state()==before;plans+=1
            # Eligibility filtering must happen before LIMIT; at least45 excluded alphabetical rows.
            db.execute('SAVEPOINT limits')
            for i in range(3,48):
                db.execute("INSERT INTO products(id,name,room,category_id) VALUES(?,?,'R1',1)",(i,'AAA Stocked '+str(i)))
                db.execute("INSERT INTO batches(product_id,batch_no,qty_base) VALUES(?,'SYN',0)",(i,))
            assert [r[0] for r in eligible()]==[2];plans+=1
            db.execute('DELETE FROM batches WHERE product_id>=3')
            assert len(eligible())==40;assert [r[1] for r in eligible()]==sorted(r[1] for r in eligible());plans+=1
            db.execute('ROLLBACK TO limits');db.execute('RELEASE limits')
            # Same product in two sheets is allowed until a stock change: not a global product lock.
            db.execute('SAVEPOINT multiple')
            db.execute("INSERT INTO stock_takes(id,code,status,user_id) VALUES(2,'ST-SYN-2','open',1)")
            added();assert eligible(2,2);added(sid=2);assert db.execute('SELECT COUNT(*) FROM stock_take_items WHERE product_id=2').fetchone()==(2,)
            db.execute('ROLLBACK TO multiple');db.execute('RELEASE multiple');plans+=1
            for table in ('products','batches','stock_take_items'):
                db.execute('SAVEPOINT read_fault');db.execute('ALTER TABLE '+table+' RENAME TO synthetic_missing')
                try:eligible();raise RuntimeError('missing read fault')
                except sqlite3.OperationalError:pass
                db.execute('ROLLBACK TO read_fault');db.execute('RELEASE read_fault');plans+=1
            # Statement rollback / same baseline retry: Python transaction handling, not provider classification.
            db.execute("CREATE TRIGGER found_fault AFTER INSERT ON stock_take_items BEGIN SELECT RAISE(ABORT,'synthetic'); END;");db.commit()
            before=state();expected=token();db.execute('BEGIN IMMEDIATE')
            try:added(expected=expected);raise RuntimeError('fault absent')
            except sqlite3.IntegrityError:db.rollback()
            assert before==state();db.execute('DROP TRIGGER found_fault');db.commit();db.execute('BEGIN IMMEDIATE');added(expected=expected);db.rollback();plans+=1
            db.execute('CREATE TABLE found_deferred(id INTEGER REFERENCES products(id) DEFERRABLE INITIALLY DEFERRED)')
            db.execute('CREATE TRIGGER found_commit AFTER INSERT ON stock_take_items BEGIN INSERT INTO found_deferred(id) VALUES(-999); END;');db.commit()
            before=state();expected=token();db.execute('BEGIN IMMEDIATE');added(expected=expected)
            try:db.commit();raise RuntimeError('commit fault absent')
            except sqlite3.IntegrityError:db.rollback()
            assert before==state();plans+=1
            assert not list(db.execute('PRAGMA foreign_key_check'))
            for table in ('sales','purchases','payments','stock_movements','audit_logs'):assert db.execute('SELECT COUNT(*) FROM '+table).fetchone()==(0,)
            db.close()
    print(f'PASS {len(migrations)} migrations; {plans} Found eligibility/context/limit/read/fault synthetic SQL plans WAL+DELETE.NOT C#/auth/provider/WPF or full stock certification.')


if __name__=='__main__':run()
