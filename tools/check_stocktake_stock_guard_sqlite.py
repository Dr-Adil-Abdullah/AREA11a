#!/usr/bin/env python3
"""D-120/A extracted SQL + actual migration triggers on synthetic WAL/DELETE files.
Python owns snapshot encoding, guards, plans and transactions. NOT C#/.NET/provider/WPF proof.
"""
from pathlib import Path
import json
import sqlite3
import tempfile
from check_ledger_posting_sqlite import quoted
ROOT = Path(__file__).resolve().parents[1]


def run():
    source = (ROOT / 'dotnet/Area11.Core/Services/StockTakeService.cs').read_text()
    guard = source.split('    private string StockGuard(', 1)[1].split('    private void RequireFrozenStock(', 1)[0]
    missing = quoted(guard, 'SELECT COUNT(1) FROM batches')
    batch = quoted(guard.split('return batchId.HasValue', 1)[1].split(': _db.Fingerprint', 1)[0], 'SELECT b.id')
    product = quoted(guard.split(': _db.Fingerprint', 1)[1], 'SELECT b.id')
    product_revision = quoted(guard, 'SELECT product_id,revision')
    capture = quoted(source, 'UPDATE stock_take_items SET stock_guard=')
    apply = source.split('    private ServiceResult<StockTakeResult> ApplyInside(', 1)[1].split('    public ServiceResult Cancel(', 1)[0]
    rows = quoted(apply, 'SELECT i.id')
    update = quoted(apply, 'UPDATE batches SET qty_base')
    movement = quoted(apply, 'INSERT INTO stock_movements')
    migrations = sorted((ROOT / 'dotnet/Area11.Core/Data/Migrations').glob('*.sql')); plans = 0
    with tempfile.TemporaryDirectory(prefix='area11-stock-guard-') as folder:
        for mode in ('WAL', 'DELETE'):
            db = sqlite3.connect(str(Path(folder) / (mode + '.db')))
            for migration in migrations: db.executescript(migration.read_text())
            db.execute('PRAGMA foreign_keys=ON')
            assert db.execute('PRAGMA journal_mode=' + mode).fetchone()[0].upper() == mode
            db.commit()
            def fingerprint(sql, id): return json.dumps(list(db.execute(sql, dict(id=id))))
            def baseline(p, b):
                assert db.execute(missing, dict(productId=p, batchId=b)).fetchone()[0] == 0, 'missing batch revision'
                if b is not None: return fingerprint(batch, b)
                assert db.execute('SELECT COUNT(*) FROM stock_take_product_revisions WHERE product_id=?', (p,)).fetchone()[0] == 1, 'missing product revision'
                return fingerprint(product_revision, p) + '|' + fingerprint(product, p)
            def freeze(line, p, b): db.execute(capture, dict(guard=baseline(p, b), lineId=line))
            def state():
                tables = ('batches', 'stock_takes', 'stock_take_items', 'stock_movements', 'audit_logs', 'stock_take_stock_revisions', 'stock_take_product_revisions')
                return [list(db.execute('SELECT * FROM ' + t + ' ORDER BY rowid')) for t in tables]
            def seed(found=False):
                db.execute("INSERT INTO users(id,name,role) VALUES(1,'Synthetic owner','owner')")
                db.execute("INSERT INTO products(id,name,cost_paisa,retail_paisa) VALUES(1,'Synthetic',20000,30000)")
                if not found: db.execute("INSERT INTO batches(id,product_id,batch_no,qty_base) VALUES(1,1,'SYN',100)")
                db.execute("INSERT INTO stock_takes(id,code,status) VALUES(1,'ST-SYN','open')")
                db.execute('INSERT INTO stock_take_items(id,stock_take_id,product_id,batch_id,system_qty_base,system_cost_paisa,counted_qty_base) VALUES(1,1,1,?, ?,20000,90)', (None if found else 1, 0 if found else 100))
                freeze(1, 1, None if found else 1)
            def preflight():
                selected = list(db.execute(rows, dict(sessionId=1)))
                # SELECT order: id,product,batch,book,count,cost,diff,value,guard,name,unit.
                for row in selected: assert row[8] and row[8] == baseline(row[1], row[2]), 'changed or legacy stock'
                return selected
            def post():
                selected = preflight()  # Entire set BEFORE first stock write.
                for row in selected:
                    if row[2] is None: continue  # GINTI posting unchanged; tested by old service tests.
                    db.execute(update, dict(qty=row[4], id=row[2]))
                    db.execute(movement, dict(productId=row[1], batchId=row[2], diff=row[4]-row[3], sessionId=1,
                        code='ST-SYN', note='Synthetic guard plan', userId=1, at='2026-11-10 12:00:00'))
            scenarios = [
                ('unchanged', False, [], True),
                ('decrease', False, ['UPDATE batches SET qty_base=95'], False),
                ('increase', False, ['UPDATE batches SET qty_base=105'], False),
                ('small difference', False, ['UPDATE batches SET qty_base=99.99999'], False),
                ('quantity ABA', False, ['UPDATE batches SET qty_base=95', 'UPDATE batches SET qty_base=100'], False),
                ('active ABA', False, ['UPDATE batches SET active=0', 'UPDATE batches SET active=1'], False),
                ('cost only', False, ['UPDATE batches SET cost_paisa=30000,retail_paisa=40000', 'UPDATE products SET cost_paisa=30000'], True),
                ('no-op', False, ['UPDATE batches SET qty_base=qty_base,active=active'], True),
                ('legacy null', False, ['UPDATE stock_take_items SET stock_guard=NULL'], False),
                ('bad guard', False, ["UPDATE stock_take_items SET stock_guard='invalid'"], False),
                ('missing batch revision', False, ['DELETE FROM stock_take_stock_revisions'], False),
                ('count again cannot rebase', False, ['UPDATE batches SET qty_base=95', 'UPDATE stock_take_items SET counted_qty_base=89'], False),
                ('unrelated product', False, ["INSERT INTO products(id,name) VALUES(2,'Other')", "INSERT INTO batches(product_id,batch_no,qty_base) VALUES(2,'OTHER',5)"], True),
                ('found unchanged', True, [], True),
                ('found receipt', True, ["INSERT INTO batches(product_id,batch_no,qty_base) VALUES(1,'LATER',5)"], False),
                ('found insert delete ABA', True, ["INSERT INTO batches(product_id,batch_no,qty_base) VALUES(1,'TRANSIENT',5)", 'DELETE FROM batches'], False),
                ('found missing revision', True, ['DELETE FROM stock_take_product_revisions'], False),
                ('found cost only', True, ['UPDATE products SET cost_paisa=30000'], True),
                ('owner transfer ABA', False, ["INSERT INTO products(id,name) VALUES(2,'Other')", 'UPDATE batches SET product_id=2', 'UPDATE batches SET product_id=1'], False),
            ]
            for name, found, statements, allowed in scenarios:
                db.execute('SAVEPOINT scenario'); seed(found)
                for sql in statements: db.execute(sql)
                before = state(); db.execute('SAVEPOINT apply_guard')
                try: post()
                except AssertionError:
                    db.execute('ROLLBACK TO apply_guard'); assert not allowed, name; assert state() == before, name
                else:
                    assert allowed, name
                    if not found:
                        assert db.execute('SELECT qty_base FROM batches WHERE id=1').fetchone()[0] == 90
                        assert db.execute('SELECT qty_base FROM stock_movements').fetchone()[0] == -10
                db.execute('ROLLBACK TO scenario'); db.execute('RELEASE scenario'); plans += 1
            # Real triggers participate in rollback: stock and its evidence must roll back together.
            db.execute('SAVEPOINT scenario'); seed(); old = baseline(1, 1)
            db.execute('SAVEPOINT movement'); db.execute('UPDATE batches SET qty_base=95'); db.execute('ROLLBACK TO movement')
            assert baseline(1, 1) == old; preflight(); plans += 1
            db.execute('ROLLBACK TO scenario'); db.execute('RELEASE scenario')
            # Preflight all counted rows, even when the first one is unchanged.
            db.execute('SAVEPOINT scenario'); seed()
            db.execute("INSERT INTO products(id,name) VALUES(2,'Second')")
            db.execute("INSERT INTO batches(id,product_id,batch_no,qty_base) VALUES(2,2,'SECOND',20)")
            db.execute('INSERT INTO stock_take_items(id,stock_take_id,product_id,batch_id,system_qty_base,counted_qty_base) VALUES(2,1,2,2,20,15)')
            freeze(2, 2, 2); db.execute('UPDATE batches SET qty_base=19 WHERE id=2'); before = state()
            try: post()
            except AssertionError: assert state() == before
            else: raise AssertionError('Second changed line must stop ALL stock writes')
            plans += 1; db.execute('ROLLBACK TO scenario'); db.execute('RELEASE scenario'); db.close()
            # Actual upgrade from 37 migrations does NOT invent evidence for the old open sheet.
            legacy = sqlite3.connect(str(Path(folder) / (mode + '-upgrade.db')))
            for migration in migrations[:-1]: legacy.executescript(migration.read_text())
            legacy.executescript("INSERT INTO products(id,name) VALUES(1,'Old'); INSERT INTO batches(id,product_id,batch_no,qty_base) VALUES(1,1,'OLD',100); INSERT INTO stock_takes(id,code,status) VALUES(1,'ST-OLD','open'); INSERT INTO stock_take_items(id,stock_take_id,product_id,batch_id,system_qty_base,counted_qty_base) VALUES(1,1,1,1,100,90);")
            legacy.executescript(migrations[-1].read_text())
            assert legacy.execute('SELECT stock_guard FROM stock_take_items').fetchone()[0] is None
            assert legacy.execute('SELECT revision FROM stock_take_stock_revisions').fetchone()[0] == 0
            assert legacy.execute('SELECT counted_qty_base FROM stock_take_items').fetchone()[0] == 90
            plans += 1; legacy.close()
    print(f'PASS {len(migrations)} migrations; {plans} D-120/A synthetic extracted-SQL/trigger/upgrade plans across WAL+DELETE. NOT C#/provider/WPF execution.')


if __name__ == '__main__': run()
