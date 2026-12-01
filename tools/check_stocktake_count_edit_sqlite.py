#!/usr/bin/env python3
"""Extracted count/Clear/fingerprint SQL + actual 039 triggers, Python-owned control flow.
Synthetic WAL/DELETE reference only: NOT C#/authentication/provider COMMIT/WPF execution.
"""
from pathlib import Path
import sqlite3
import tempfile
import json
from check_ledger_posting_sqlite import quoted
ROOT = Path(__file__).resolve().parents[1]


def run():
    source = (ROOT / 'dotnet/Area11.Core/Services/StockTakeService.cs').read_text()
    count = quoted(source.split('public ServiceResult Count(', 1)[1].split('public ServiceResult ClearCount(', 1)[0], 'UPDATE stock_take_items')
    clear = quoted(source.split('public ServiceResult ClearCount(', 1)[1].split('public ServiceResult<StockTakeResult> Apply(', 1)[0], 'UPDATE stock_take_items')
    totals = quoted(source.split('private void RefreshTotals(', 1)[1], 'UPDATE stock_takes')
    context = source.split('private string CountEditFingerprint(', 1)[1].split('private StockTakeCountEditForm CaptureCountEdit(', 1)[0]
    evidence = quoted(context, 'SELECT COUNT(*)')
    raw = quoted(context, 'SELECT i.*')
    units = quoted(context, 'SELECT id,name,active,whole_only')
    migrations = sorted((ROOT / 'dotnet/Area11.Core/Data/Migrations').glob('*.sql'))
    cases = [
        ('unchanged', [], True),
        ('new count', ['UPDATE stock_take_items SET counted_qty_base=90'], False),
        ('clear', ['UPDATE stock_take_items SET counted_qty_base=NULL'], False),
        ('note', ["UPDATE stock_take_items SET note='changed'"], False),
        ('equal write', ['UPDATE stock_take_items SET note=note'], False),
        ('count ABA', ['UPDATE stock_take_items SET counted_qty_base=90', 'UPDATE stock_take_items SET counted_qty_base=NULL'], False),
        ('pack ABA', ['UPDATE products SET box_strips=3', 'UPDATE products SET box_strips=2'], False),
        ('strip ABA', ['UPDATE products SET strip_tablets=12', 'UPDATE products SET strip_tablets=10'], False),
        ('base ABA', ["UPDATE products SET base_unit='ml'", "UPDATE products SET base_unit='tablet'"], False),
        ('active ABA', ['UPDATE products SET active=0', 'UPDATE products SET active=1'], False),
        ('unit ABA', ["UPDATE units SET whole_only=0 WHERE name='tablet'", "UPDATE units SET whole_only=1 WHERE name='tablet'"], False),
        ('rename ABA', ["UPDATE units SET name='other' WHERE name='tablet'", "UPDATE units SET name='tablet' WHERE name='other'"], False),
        ('inactive unit ABA', ['UPDATE units SET active=0', 'UPDATE units SET active=1'], False),
        ('missing pack', ['DELETE FROM stock_take_pack_revisions'], False),
        ('missing policy', ['DELETE FROM stock_take_unit_revision'], False),
        ('closed', ["UPDATE stock_takes SET status='applied'"], False),
        ('no-op pack', ['UPDATE products SET box_strips=box_strips'], True),
        ('price only', ['UPDATE products SET cost_paisa=123,retail_paisa=456'], True),
        ('stock only does not rebase', ['UPDATE batches SET qty_base=95'], True),
        ('sort only', ['UPDATE units SET sort_order=99'], True),
    ]
    plans = 0
    with tempfile.TemporaryDirectory(prefix='area11-count-edit-') as folder:
        for mode in ('WAL', 'DELETE'):
            db = sqlite3.connect(str(Path(folder)/(mode+'.db')))
            for migration in migrations: db.executescript(migration.read_text())
            db.execute('PRAGMA foreign_keys=ON')
            assert db.execute('PRAGMA journal_mode='+mode).fetchone()[0].upper() == mode
            db.executescript("UPDATE units SET whole_only=1 WHERE name='tablet'; INSERT INTO users(id,name,role) VALUES(1,'Synthetic','owner'); INSERT INTO products(id,name,base_unit,box_strips,strip_tablets,cost_paisa) VALUES(1,'Synthetic','tablet',2,10,20000); INSERT INTO batches(id,product_id,batch_no,qty_base) VALUES(1,1,'SYN',100); INSERT INTO stock_takes(id,code,status) VALUES(1,'ST-SYN','open'); INSERT INTO stock_take_items(id,stock_take_id,product_id,batch_id,system_qty_base,system_cost_paisa,stock_guard) VALUES(1,1,1,1,100,20000,'original stock evidence');")
            def fp():
                assert db.execute(evidence, dict(id=1)).fetchone() == (1,)
                return json.dumps([list(db.execute(raw, dict(id=1))), list(db.execute(units))])
            def state():
                return [list(db.execute('SELECT * FROM '+t+' ORDER BY rowid')) for t in ('stock_take_items', 'stock_takes', 'batches', 'stock_take_pack_revisions', 'stock_take_unit_revision')]
            def save(q=90):
                db.execute(count, dict(id=1, counted=q, unit='unit', entered=q, diff=q-100, value=(q-100)*20000, userId=1, at='2026-11-10 12:00:00', note='synthetic'))
                db.execute(totals, dict(id=1))
            for label, changes, allowed in cases:
                db.execute('SAVEPOINT scenario'); before = fp()
                for sql in changes: db.execute(sql)
                try: matches = fp() == before
                except AssertionError: matches = False
                assert matches == allowed, (mode, label)
                if matches:
                    save(); assert db.execute('SELECT short_paisa FROM stock_takes').fetchone() == (200000,)
                    saved = fp(); assert saved != before
                    db.execute(clear, dict(id=1)); db.execute(totals, dict(id=1))
                    assert db.execute('SELECT counted_qty_base FROM stock_take_items').fetchone() == (None,)
                    assert fp() != saved
                db.execute('ROLLBACK TO scenario'); db.execute('RELEASE scenario'); plans += 1
            # Actual trigger+totals rollback leaves the old token valid; successful retry consumes it.
            before = state(); token = fp(); db.execute('SAVEPOINT fault'); save()
            db.execute('ROLLBACK TO fault'); db.execute('RELEASE fault'); assert state() == before and fp() == token
            save(); assert fp() != token; db.rollback(); plans += 1
            # Actual 38->39 append-only upgrade retains old count/stock evidence, revision begins at zero.
            old = sqlite3.connect(':memory:')
            for migration in migrations[:-1]: old.executescript(migration.read_text())
            old.executescript("INSERT INTO products(id,name) VALUES(1,'Old synthetic'); INSERT INTO stock_takes(id,code) VALUES(1,'ST-OLD'); INSERT INTO stock_take_items(id,stock_take_id,product_id,counted_qty_base,stock_guard) VALUES(1,1,1,7,'old evidence');")
            old.executescript(migrations[-1].read_text()); assert old.execute('SELECT counted_qty_base,stock_guard,count_revision FROM stock_take_items').fetchone() == (7.0,'old evidence',0)
            old.close(); plans += 1
            assert db.execute('SELECT stock_guard FROM stock_take_items').fetchone() == ('original stock evidence',)
            for table in ('stock_movements','sales','purchases','payments'): assert db.execute('SELECT COUNT(*) FROM '+table).fetchone() == (0,)
            assert not list(db.execute('PRAGMA foreign_key_check')); db.close()
    print(f'PASS {len(migrations)} migrations;{plans} count-edit extracted-SQL/trigger/upgrade/rollback plans WAL+DELETE. NOT C#/auth/provider/WPF proof.')


if __name__ == '__main__': run()
