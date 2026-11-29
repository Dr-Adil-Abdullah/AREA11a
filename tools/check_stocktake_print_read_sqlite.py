#!/usr/bin/env python3
"""Actual migrated SQL in Python-owned read snapshots;NOT C#/CostPolicy/rendering/WPF/spooler."""
from pathlib import Path
import sqlite3,tempfile,hashlib
from check_ledger_posting_sqlite import quoted
ROOT=Path(__file__).resolve().parents[1]


def run():
    source=(ROOT/'dotnet/Area11.Core/Services/StockTakeService.cs').read_text()
    def body(a,b):return source.split(a,1)[1].split(b,1)[0]
    doc=body('public ServiceResult<ReceiptDocument> BuildSheetDocument(','/// <summary>Searches medicines')
    assert 'return _db.Snapshot(connection =>' in doc and '_db.Open(' not in doc
    assert doc.index('SnapshotReadAccess.Require')<doc.index('CostPolicy.CanSee')<doc.index('LoadSession(')<doc.index('ReadSheet(')
    q=dict(header=quoted(body('private StockTakeSession? LoadSession(','private static double PerUnit('),'SELECT t.id'),
        sheet=quoted(body('private List<StockTakeLine> ReadSheet(','private static StockTakeSession? ProjectSession('),'SELECT i.id'),
        count=quoted(body('public ServiceResult Count(','public ServiceResult ClearCount('),'UPDATE stock_take_items'),
        totals=quoted(body('private void RefreshTotals(','private StockTakeSession? LoadSession('),'UPDATE stock_takes'),
        actor=quoted((ROOT/'dotnet/Area11.Core/Services/SnapshotReadAccess.cs').read_text(),'SELECT id, name, role, active'),
        switch=quoted((ROOT/'dotnet/Area11.Core/Services/SettingsService.cs').read_text().split('public bool CurrentFinancialVisibility()',1)[1].split('public ServiceResult',1)[0],'SELECT value FROM settings WHERE key=@key;'))
    migrations=sorted((ROOT/'dotnet/Area11.Core/Data/Migrations').glob('*.sql'));plans=0
    with tempfile.TemporaryDirectory(prefix='area11-print-read-') as folder:
        for mode in ('WAL','DELETE'):
            path=str(Path(folder)/(mode+'.db'));r=sqlite3.connect(path,isolation_level=None);r.row_factory=sqlite3.Row
            for m in migrations:r.executescript(m.read_text())
            r.execute('PRAGMA foreign_keys=ON');assert r.execute('PRAGMA journal_mode='+mode).fetchone()[0].upper()==mode
            w=sqlite3.connect(path,isolation_level=None,timeout=.05);w.row_factory=sqlite3.Row
            r.executescript("""
INSERT INTO users(id,name,role) VALUES(1,'Synthetic owner','owner');
INSERT INTO products(id,name,base_unit,cost_paisa) VALUES(1,'Synthetic print product','tablet',20000);
INSERT INTO batches(id,product_id,batch_no,qty_base) VALUES(1,1,'SYN',100);
INSERT INTO stock_takes(id,code,date,status,user_id) VALUES(1,'ST-SYN','2026-11-10','open',1);
INSERT INTO stock_take_items(id,stock_take_id,product_id,batch_id,system_qty_base,system_cost_paisa) VALUES(1,1,1,1,100,20000);
INSERT INTO settings(key,value) VALUES('profit.showMargins','true') ON CONFLICT(key) DO UPDATE SET value='true';
""")
            def count(db,n):
                db.execute(q['count'],dict(id=1,counted=n,unit='tablet',entered=n,diff=n-100,value=(n-100)*20000,userId=1,at='2026-11-10 12:00:00',note='Synthetic fixture'))
                db.execute(q['totals'],dict(id=1))
            def rows():return [dict(x) for x in r.execute(q['sheet'],dict(sessionId=1))]
            def header(id=1):return r.execute(q['header'],dict(id=id)).fetchone()
            def switch():return r.execute(q['switch'],dict(key='profit.showMargins')).fetchone()[0]
            def begin():r.execute('PRAGMA query_only=ON');r.execute('BEGIN')
            def end():r.commit();r.execute('PRAGMA query_only=OFF')
            def dump():return list(r.iterdump())
            def passed(label):
                nonlocal plans
                plans+=1;print(mode,'PASS',label)
            count(r,90);before=dump();begin()
            assert r.execute(q['actor'],dict(id=1)).fetchone()['active']==1 and switch()=='true'
            assert header()['shortPaisa']==200000 and rows()[0]['countedQtyBase']==90
            end();assert before==dump();passed('stable authorized SQL facts/header/rows;no write')
            begin();assert r.execute(q['actor'],dict(id=1)).fetchone()['active']==1 and switch()=='true'
            w.execute('BEGIN IMMEDIATE');count(w,80);w.execute("UPDATE settings SET value='false' WHERE key='profit.showMargins'")
            if mode=='WAL':w.commit()
            else:
                try:w.commit();raise RuntimeError('writer committed through DELETE reader')
                except sqlite3.OperationalError as e:assert 'locked' in str(e)
            assert header()['shortPaisa']==200000 and rows()[0]['countedQtyBase']==90 and switch()=='true'
            end()
            if mode=='DELETE':w.commit()
            passed('concurrent visibility+count commit cannot mix snapshot states')
            begin();assert switch()=='false' and rows()[0]['countedQtyBase']==80 and header()['shortPaisa']==400000;end()
            passed('next snapshot sees new hidden switch AND new row;Python does not render CostPolicy')
            before=dump();begin();rows()
            try:r.execute('UPDATE batches SET qty_base=0');raise RuntimeError('query_only write succeeded')
            except sqlite3.OperationalError:pass
            end();assert before==dump();passed('query_only rejects accidental business write')
            begin();assert r.execute(q['actor'],dict(id=999)).fetchone() is None;end();passed('missing actor SQL evidence,not C# authorization execution')
            r.execute('UPDATE users SET active=0 WHERE id=1');begin();assert r.execute(q['actor'],dict(id=1)).fetchone()['active']==0;end()
            r.execute('UPDATE users SET active=1 WHERE id=1');passed('inactive actor current SQL evidence')
            begin();assert header(999) is None;end();passed('missing pinned session not substitute')
            r.execute("UPDATE stock_takes SET status='cancelled' WHERE id=1");before=dump();begin();assert header()['status']=='cancelled' and len(rows())==1;end()
            assert before==dump();r.execute("UPDATE stock_takes SET status='open' WHERE id=1");passed('closed sheet remains read-only and present')
            count(r,0);begin();assert rows()[0]['countedQtyBase']==0 and rows()[0]['diffQtyBase']==-100;end()
            r.execute('UPDATE stock_take_items SET counted_qty_base=NULL,diff_qty_base=NULL,value_paisa=NULL WHERE id=1')
            begin();line=rows()[0];assert line['countedQtyBase'] is None and abs(line['systemQtyBase'])>.0005;end()
            passed('zero versus uncounted nonzero-book source-filter control;not C# formatting')
            r.execute('ALTER TABLE stock_take_items RENAME TO synthetic_missing_items');begin()
            try:rows();raise RuntimeError('read fault did not throw')
            except sqlite3.OperationalError:r.rollback();r.execute('PRAGMA query_only=OFF')
            r.execute('ALTER TABLE synthetic_missing_items RENAME TO stock_take_items');count(r,90);passed('throwing read rollback/query-only cleanup permits later fixture write')
            before=dump();r.execute('BEGIN IMMEDIATE');r.execute("UPDATE products SET name='Synthetic pending name' WHERE id=1")
            assert rows()[0]['productName']=='Synthetic pending name';r.rollback();assert before==dump()
            passed('caller-transaction same-connection SQL control rolls back pending name')
            begin();detached=rows();end();count(r,80)
            assert detached[0]['countedQtyBase']==90 and rows()[0]['countedQtyBase']==80
            passed('materialized old SQL rows stay detached from next count')
            w.close();r.close()
    print('PASS',len(migrations),'migrations;',plans,'print/read SQL plans WAL+DELETE;Python owns snapshots/auth assumptions/encoding/faults.NOT C#/provider/CostPolicy/document rendering/WPF/spooler proof.')
    print('ServiceSHA256',hashlib.sha256(source.encode()).hexdigest())


if __name__=='__main__':run()
