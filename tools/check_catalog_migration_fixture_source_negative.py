#!/usr/bin/env python3
"""PT109: bounded Catalog historical-prefix source checks; NOT C# execution."""
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
START = '    public void CatalogOrderMigration_PreservesAnExistingCompanyAndProductLink()'
END = '\n    [Fact]'
TOKENS = (
    '.OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal).ToArray();',
    '.Where(path => string.CompareOrdinal(Path.GetFileName(path), "026_") < 0).ToArray();',
    'foreach (var source in legacyFiles)',
    'Assert.Equal(25, legacyFiles.Length);',
    'Assert.Equal(25, runner.ApplyPending(legacyFolder));',
    "SELECT COUNT(1) FROM sqlite_master WHERE type='table' AND name='units';",
    "SELECT COUNT(1) FROM pragma_table_info('companies') WHERE name='sort_order';",
    'Assert.Equal(migrationFiles.Length - legacyFiles.Length, runner.ApplyPending(TestDatabase.MigrationsFolder));',
    'Assert.Equal(0, runner.ApplyPending(TestDatabase.MigrationsFolder));',
    'Assert.Equal(expectedIds, recordedIds);',
    'SELECT id FROM _migrations ORDER BY id;',
    'PRAGMA integrity_check;',
    'SELECT COUNT(1) FROM pragma_foreign_key_check;',
    'Assert.Equal("Old company", row!.Name);',
    'Assert.Equal("123", row.Phone);',
    'Assert.Equal("Old note", row.Notes);',
    'Assert.Equal(0, row.SortOrder);',
    'Assert.Equal(1, row.CompanyId);',
    "SELECT whole_only FROM units WHERE name = 'injection';",
)


def fixture_body(source):
    return source.split(START, 1)[1].split(END, 1)[0]


def valid(source):
    try:
        body = fixture_body(source)
    except IndexError:
        return False
    return (all(t in body for t in TOKENS)
            and body.index('runner.ApplyPending(legacyFolder)') < body.index('INSERT INTO companies')
            < body.index('INSERT INTO products') < body.index('Assert.Equal(migrationFiles.Length - legacyFiles.Length,'))


def run():
    path = ROOT / 'dotnet/Area11.Tests/CatalogTests.cs'; raw = path.read_bytes(); source = raw.decode()
    assert valid(source)
    for token in TOKENS:
        changed = source.replace(token, '', 1)
        assert changed != source and not valid(changed), token
        print('REJECT', token)
    assert path.read_bytes() == raw
    print('PASS: 19 in-memory Catalog fixture mutations rejected; NOT C#/Windows execution.')


if __name__ == '__main__':
    run()
