#!/usr/bin/env python3
"""Actual mutator/fingerprint SQL + revisions; Python owns guards/encoding/Tx/numbering.
Synthetic WAL/DELETE only, NOT C#/current authorization/provider COMMIT/UI execution.
"""
from pathlib import Path
import sqlite3
import tempfile
import json
from check_ledger_posting_sqlite import quoted
ROOT = Path(__file__).resolve().parents[1]


def run():
    source = (ROOT/'dotnet/Area11.Core/Services/StockTakeService.cs').read_text()
    op = source.split('private ServiceResult<StockTakeSession> OpenInside(',1)[1].split('public ServiceResult AddFound(',1)[0]
    add = source.split('public ServiceResult AddFound(',1)[1].split('public ServiceResult Count(',1)[0]
    cancel = source.split('public ServiceResult Cancel(',1)[1].split('public StockTakeSession? Current(',1)[0]
    sf = source.split('private string SessionEditFingerprint(',1)[1].split('private string FoundEditFingerprint(',1)[0]
    ff = source.split('private string FoundEditFingerprint(',1)[1].split('private void RequireSessionEdit(',1)[0]
    stock = source.split('private string StockGuard(',1)[1].split('private void RequireFrozenStock(',1)[0]
    product_stock = quoted(stock.split(': _db.Fingerprint',1)[1],'SELECT b.id')
    batch_stock = quoted(stock.split('return batchId.HasValue',1)[1].split(': _db.Fingerprint',1)[0],'SELECT b.id')
    q = dict(open=quoted(op,'INSERT INTO stock_takes'),freeze=quoted(op,'INSERT INTO stock_take_items'),
        open_total=quoted(op,'UPDATE stock_takes SET items_count'),found=quoted(add,'INSERT INTO stock_take_items'),
        duplicate=quoted(add,'SELECT id FROM stock_take_items'),found_total=quoted(add,'UPDATE stock_takes SET items_count'),
        cancel=quoted(cancel,'UPDATE stock_takes SET status'),session=quoted(sf,'SELECT * FROM stock_takes'),
        lines=quoted(sf,'SELECT * FROM stock_take_items'),product=quoted(ff,'SELECT p.id'),evidence=quoted(ff,'SELECT COUNT(*)'),
        stock_revision=quoted(stock,'SELECT product_id,revision'),
        audit=quoted((ROOT/'dotnet/Area11.Core/Services/AuditService.cs').read_text(),'INSERT INTO audit_logs'))
    migrations = sorted((ROOT/'dotnet/Area11.Core/Data/Migrations').glob('*.sql')); plans=0
    with tempfile.TemporaryDirectory(prefix='area11-session-outcome-') as folder:
        for mode in ('WAL','DELETE'):
            db=sqlite3.connect(str(Path(folder)/(mode+'.db')))
            for m in migrations:db.executescript(m.read_text())
            db.execute('PRAGMA foreign_keys=ON');assert db.execute('PRAGMA journal_mode='+mode).fetchone()[0].upper()==mode
            db.executescript("INSERT INTO users(id,name,role) VALUES(1,'Synthetic','owner'); INSERT INTO products(id,name,box_strips,strip_tablets,cost_paisa) VALUES(1,'Stocked',2,10,20000),(2,'Found',2,10,10000); INSERT INTO batches(id,product_id,batch_no,qty_base) VALUES(1,1,'SYN',100);")
            serial=0
            def fp(sql,id):return json.dumps(list(db.execute(sql,dict(id=id))))
            def guard(p,b=None):
                if b is not None:return fp(batch_stock,b)
                assert len(list(db.execute(q['stock_revision'],dict(id=p))))==1
                return fp(q['stock_revision'],p)+'|'+fp(product_stock,p)
            def session_fp(sid):return fp(q['session'],sid)+'|'+fp(q['lines'],sid)
            def found_fp(sid,p=2):
                assert db.execute(q['evidence'],dict(id=p)).fetchone()==(1,)
                return str(sid)+'|'+session_fp(sid)+'|'+fp(q['product'],p)+'|'+guard(p)
            def audit(action,sid):
                db.execute(q['audit'],dict(at='2026-11-10 12:00:00',userId=1,userName='Synthetic',action=action,module='StockTake',entity='stock_takes',entityId=str(sid),oldValue=None,newValue='synthetic',details=None))
            def opened():
                nonlocal serial
                serial+=1;db.execute(q['open'],dict(code='ST-SYN-'+str(serial),date='2026-11-10 12:00:00',room=None,categoryId=None,note='synthetic',userId=1,at='2026-11-10 12:00:00'))
                sid=db.execute('SELECT last_insert_rowid()').fetchone()[0]
                db.execute(q['freeze'],dict(sessionId=sid,room=None,categoryId=None,at='2026-11-10 12:00:00'));n=db.execute('SELECT changes()').fetchone()[0];assert n>0
                for lid,p,b in list(db.execute('SELECT id,product_id,batch_id FROM stock_take_items WHERE stock_take_id=?',(sid,))):db.execute('UPDATE stock_take_items SET stock_guard=? WHERE id=?',(guard(p,b),lid))
                db.execute(q['open_total'],dict(count=n,id=sid));audit('stock_take_open',sid);return sid
            sid=opened();db.commit()
            def added():
                assert not db.execute(q['duplicate'],dict(sessionId=sid,productId=2)).fetchone()
                db.execute(q['found'],dict(sessionId=sid,productId=2,at='2026-11-10 12:00:00'));lid=db.execute('SELECT last_insert_rowid()').fetchone()[0]
                db.execute('UPDATE stock_take_items SET stock_guard=? WHERE id=?',(guard(2),lid));db.execute(q['found_total'],dict(sessionId=sid));return lid
            def cancelled():
                db.execute(q['cancel'],dict(note='Cancelled: synthetic',id=sid));audit('stock_take_cancel',sid)
            cases=[
                ('unchanged',[],True),
                ('count',['UPDATE stock_take_items SET counted_qty_base=90'],False),
                ('count ABA',['UPDATE stock_take_items SET counted_qty_base=90','UPDATE stock_take_items SET counted_qty_base=NULL'],False),
                ('line note',["UPDATE stock_take_items SET note='new'"],False),
                ('new row',["INSERT INTO stock_take_items(stock_take_id,product_id,system_qty_base) VALUES(1,2,0)"],False),
                ('closed',["UPDATE stock_takes SET status='cancelled'"],False),
                ('session note',["UPDATE stock_takes SET note='new'"],False),
                ('price',['UPDATE products SET cost_paisa=123 WHERE id=2'],False),
                ('pack ABA',['UPDATE products SET box_strips=3 WHERE id=2','UPDATE products SET box_strips=2 WHERE id=2'],False),
                ('active ABA',['UPDATE products SET active=0 WHERE id=2','UPDATE products SET active=1 WHERE id=2'],False),
                ('stock ABA',["INSERT INTO batches(product_id,batch_no,qty_base) VALUES(2,'ABA',0)","DELETE FROM batches WHERE product_id=2"],False),
                ('missing stock evidence',['DELETE FROM stock_take_product_revisions WHERE product_id=2'],False),
                ('missing pack evidence',['DELETE FROM stock_take_pack_revisions WHERE product_id=2'],False),
                ('retail not frozen cost',['UPDATE products SET retail_paisa=123 WHERE id=2'],True),
                ('no-op pack',['UPDATE products SET box_strips=box_strips WHERE id=2'],True),
                ('session note returns same',["UPDATE stock_takes SET note='new'","UPDATE stock_takes SET note='synthetic'"],True),
            ]
            for label,changes,allowed in cases:
                db.execute('SAVEPOINT scenario');expected=found_fp(sid)
                for sql in changes:db.execute(sql)
                try:matches=expected==found_fp(sid)
                except AssertionError:matches=False
                assert matches==allowed,(mode,label)
                if matches:
                    lid=added();assert db.execute('SELECT product_id,batch_id FROM stock_take_items WHERE id=?',(lid,)).fetchone()==(2,None)
                    assert expected!=found_fp(sid)
                    duplicate=list(db.execute(q['duplicate'],dict(sessionId=sid,productId=2)));assert duplicate==[(lid,)]
                db.execute('ROLLBACK TO scenario');db.execute('RELEASE scenario');plans+=1
            tables=('stock_takes','stock_take_items','batches','audit_logs','stock_take_stock_revisions','stock_take_product_revisions','stock_take_pack_revisions','sqlite_sequence')
            def state():return [list(db.execute('SELECT * FROM '+t+' ORDER BY rowid')) for t in tables]
            for route,work,target in [('open',opened,'AFTER INSERT ON stock_takes'),('add',added,'AFTER UPDATE OF items_count ON stock_takes'),('cancel',cancelled,'AFTER INSERT ON audit_logs')]:
                db.execute('CREATE TRIGGER session_fault '+target+" BEGIN SELECT RAISE(ABORT,'synthetic'); END;");db.commit();before=state();db.execute('BEGIN IMMEDIATE')
                try:work();raise RuntimeError('missing fault')
                except sqlite3.IntegrityError:db.rollback()
                assert state()==before;db.execute('DROP TRIGGER session_fault');db.commit();plans+=1
            db.execute('CREATE TABLE session_deferred(id INTEGER REFERENCES products(id) DEFERRABLE INITIALLY DEFERRED)');db.commit()
            for route,work,target in [('open',opened,'AFTER INSERT ON stock_takes'),('add',added,'AFTER INSERT ON stock_take_items'),('cancel',cancelled,'AFTER UPDATE OF status ON stock_takes')]:
                db.execute('CREATE TRIGGER session_commit '+target+' BEGIN INSERT INTO session_deferred(id) VALUES(-999); END;');db.commit();before=state();db.execute('BEGIN IMMEDIATE');work()
                try:db.commit();raise RuntimeError('missing commit fault')
                except sqlite3.IntegrityError:db.rollback()
                assert state()==before;db.execute('DROP TRIGGER session_commit');db.commit();plans+=1
            assert db.execute('SELECT qty_base FROM batches').fetchone()==(100.0,)
            for table in ('stock_movements','sales','purchases','payments'):assert db.execute('SELECT COUNT(*) FROM '+table).fetchone()==(0,)
            assert not list(db.execute('PRAGMA foreign_key_check'));db.close()
    print(f'PASS {len(migrations)} migrations/{plans} session-mutator extracted-SQL/revision/rollback/commit-fault plans WAL+DELETE. NOT C#/auth/provider/WPF/durable identity proof.')


if __name__=='__main__':run()
