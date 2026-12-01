#!/usr/bin/env python3
"""PT113: immutable migration SQL and actual C# fixture INSERTs on disposable Python SQLite.
Models per-file transaction/ledger order, NOT MigrationRunner/Microsoft.Data.Sqlite/.NET execution.
"""
from pathlib import Path
import re
import sqlite3
import tempfile
from check_provisional_migration_fixture_source_negative import ROOT, fixture_body, valid


def run():
    source = (ROOT / 'dotnet/Area11.Tests/MigrationTests.cs').read_text(); assert valid(source)
    inserts = re.findall(r'database.Execute\(connection,\s*@?"\s*(INSERT INTO .*?)"\);', fixture_body(source), re.S)
    assert len(inserts) == 4
    files = sorted((ROOT / 'dotnet/Area11.Core/Data/Migrations').glob('*.sql')); assert len(files) == 39
    prefix = [p for p in files if p.name < '024_']; assert len(prefix) == 23
    broken = [p for p in files if not p.name.startswith(('024_', '025_', '026_', '027_', '028_', '029_', '030_'))]
    assert len(broken) == 32
    with tempfile.TemporaryDirectory(prefix='area11-provisional-prefix-') as folder:
        for mode in ('WAL', 'DELETE'):
            def open_db(name):
                db = sqlite3.connect(str(Path(folder) / (mode + name + '.db')))
                assert db.execute('PRAGMA journal_mode=' + mode).fetchone()[0].upper() == mode
                db.execute('PRAGMA foreign_keys=ON')
                db.execute("CREATE TABLE _migrations(id TEXT PRIMARY KEY,applied_at TEXT NOT NULL DEFAULT (datetime('now','localtime')));")
                db.commit()
                return db

            def apply(db, paths):
                applied = 0
                for path in paths:
                    if db.execute('SELECT COUNT(*) FROM _migrations WHERE id=?', (path.stem,)).fetchone()[0]:
                        continue
                    try:
                        db.executescript('BEGIN IMMEDIATE;\n' + path.read_text() +
                            "\nINSERT INTO _migrations(id) VALUES('" + path.stem + "');\nCOMMIT;")
                    except sqlite3.Error:
                        db.rollback()
                        raise
                    applied += 1
                return applied

            old = open_db('-old')
            try:
                try:
                    apply(old, broken)
                except sqlite3.OperationalError as error:
                    assert 'no such table: main.units' in str(error), error
                    assert old.execute("SELECT COUNT(*) FROM _migrations WHERE id LIKE '039_%'").fetchone() == (0,)
                    assert old.execute("SELECT COUNT(*) FROM sqlite_master WHERE name='stock_take_pack_revisions'").fetchone() == (0,)
                    print('REPRODUCED', mode, 'old gapped fixture fails at039 missing units;failed file rolled back')
                else:
                    raise AssertionError('Old gapped fixture unexpectedly succeeded')
            finally:
                old.close()
            db = open_db('-fixed')
            try:
                assert apply(db, prefix) == 23
                assert db.execute("SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='units'").fetchone() == (0,)
                assert not {'refund_paisa', 'cost_paisa_at_return'} & {r[1] for r in db.execute('PRAGMA table_info(provisional_items)')}
                assert 'provisional_return_id' not in {r[1] for r in db.execute('PRAGMA table_info(payments)')}
                assert [r[0] for r in db.execute('SELECT id FROM _migrations ORDER BY id')] == [p.stem for p in prefix]
                for sql in inserts:
                    db.execute(sql)
                db.commit()
                old_header = db.execute('SELECT id,code,date,refund_paisa,status,cancel_reason,cancelled_at FROM provisional_returns').fetchall()
                old_items = db.execute('SELECT id,provisional_id,product_id,batch_id,qty_base,qty_entered,unit_entered,created_at FROM provisional_items ORDER BY id').fetchall()
                assert db.execute('SELECT COUNT(*) FROM payments').fetchone() == (0,)
                assert apply(db, files) == 16
                assert apply(db, files) == 0
                assert [r[0] for r in db.execute('SELECT id FROM _migrations ORDER BY id')] == [p.stem for p in files]
                lines = db.execute('SELECT refund_paisa,cost_paisa_at_return FROM provisional_items ORDER BY id').fetchall()
                assert lines == [(5001, 500), (5000, 700)]
                assert sum(row[0] for row in lines) == 10001 and all(row[0] >= 0 for row in lines)
                assert db.execute('SELECT amount_paisa FROM payments WHERE provisional_return_id=1').fetchall() == [(-10001,)]
                assert db.execute('SELECT COUNT(*) FROM provisional_report_lines').fetchone() == (0,)
                assert db.execute('SELECT id,code,date,refund_paisa,status,cancel_reason,cancelled_at FROM provisional_returns').fetchall() == old_header
                assert db.execute('SELECT id,provisional_id,product_id,batch_id,qty_base,qty_entered,unit_entered,created_at FROM provisional_items ORDER BY id').fetchall() == old_items
                assert db.execute('PRAGMA integrity_check').fetchall() == [('ok',)]
                assert db.execute('PRAGMA foreign_key_check').fetchall() == []
                print('PASS', mode, 'prefix23 + pending16 + rerun0;all39 ledger IDs;10001=5001+5000;cost500/700;one payment -10001;cancelled report0;old header/items/FKs/integrity retained')
            finally:
                db.close()
    print('PASS: 2 old-fixture reproductions +2 corrected-prefix SQL plans;NOT C#/Microsoft.Data.Sqlite/Windows proof.')


if __name__ == '__main__':
    run()
