#!/usr/bin/env python3
"""PT109: actual immutable migration SQL/fixture INSERTs on disposable SQLite.
Python models the ordered per-file transaction/ledger loop, NOT MigrationRunner/.NET execution.
"""
from pathlib import Path
import re
import sqlite3
import tempfile
from check_catalog_migration_fixture_source_negative import ROOT, fixture_body, valid


def run():
    source = (ROOT / 'dotnet/Area11.Tests/CatalogTests.cs').read_text(); assert valid(source)
    body = fixture_body(source)
    inserts = re.findall(r'database.Execute\(connection,\s*@?"\s*(INSERT INTO .*?)"\);', body, re.S)
    assert len(inserts) == 2 and 'companies' in inserts[0] and 'products' in inserts[1]
    files = sorted((ROOT / 'dotnet/Area11.Core/Data/Migrations').glob('*.sql'))
    assert len(files) == 39
    prefix = [p for p in files if p.name < '026_']; assert len(prefix) == 25
    broken = [p for p in files if not p.name.startswith(('026_', '027_', '028_', '029_', '030_'))]
    assert len(broken) == 34
    with tempfile.TemporaryDirectory(prefix='area11-catalog-prefix-') as folder:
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

            with open_db('-old') as old:
                try:
                    apply(old, broken)
                except sqlite3.OperationalError as error:
                    assert 'no such table: main.units' in str(error), error
                    assert old.execute("SELECT COUNT(*) FROM _migrations WHERE id LIKE '039_%'").fetchone() == (0,)
                    assert old.execute("SELECT COUNT(*) FROM sqlite_master WHERE name='stock_take_pack_revisions'").fetchone() == (0,)
                    print('REPRODUCED', mode, 'old gapped fixture fails at039 missing units;failed file rolled back')
                else:
                    raise AssertionError('Old gapped fixture unexpectedly succeeded')
            with open_db('-fixed') as db:
                assert apply(db, prefix) == 25
                assert db.execute("SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='units'").fetchone() == (0,)
                assert 'sort_order' not in [r[1] for r in db.execute('PRAGMA table_info(companies)')]
                for sql in inserts:
                    db.execute(sql)
                db.commit()
                assert apply(db, files) == 14
                assert apply(db, files) == 0
                assert [r[0] for r in db.execute('SELECT id FROM _migrations ORDER BY id')] == [p.stem for p in files]
                assert db.execute('SELECT c.name,c.phone,c.notes,c.sort_order,p.company_id FROM companies c JOIN products p ON p.company_id=c.id WHERE c.id=1').fetchone() == ('Old company', '123', 'Old note', 0, 1)
                assert db.execute("SELECT whole_only FROM units WHERE name='injection'").fetchone() == (1,)
                assert db.execute('SELECT name,base_unit,cost_paisa,retail_paisa FROM products WHERE id=1').fetchone() == ('Old product', 'tablet', 100, 200)
                assert db.execute('PRAGMA integrity_check').fetchall() == [('ok',)]
                assert db.execute('PRAGMA foreign_key_check').fetchall() == []
                print('PASS', mode, 'prefix25 + pending14 + rerun0;all39 ledger IDs/company/product/link/money/unit/FKs/integrity retained')
    print('PASS: 2 old-fixture reproductions + 2 corrected-prefix SQL plans;NOT C#/Microsoft.Data.Sqlite/Windows proof.')


if __name__ == '__main__':
    run()
