#!/usr/bin/env python3
"""PT113: bounded historical pre-024 fixture guards. NOT C#/provider/Windows execution."""
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
START = '    public void ProvisionalMoneyMigration_BackfillsOldLinesAndPayments()'
END = '\n    [Fact]'
TOKENS = (
    '.OrderBy(file => Path.GetFileName(file), StringComparer.Ordinal).ToArray();',
    '.Where(file => string.CompareOrdinal(Path.GetFileName(file), "024_") < 0).ToArray();',
    'foreach (var source in legacyFiles)',
    'Assert.Equal(23, legacyFiles.Length);',
    'Assert.Equal(23, runner.ApplyPending(legacyFolder));',
    "SELECT COUNT(1) FROM sqlite_master WHERE type='table' AND name='units';",
    "SELECT COUNT(1) FROM pragma_table_info('provisional_items') WHERE name IN ('refund_paisa', 'cost_paisa_at_return');",
    "SELECT COUNT(1) FROM pragma_table_info('payments') WHERE name='provisional_return_id';",
    'INSERT INTO products(id, name, base_unit, cost_paisa, retail_paisa, created_at, updated_at)',
    'INSERT INTO batches(id, product_id, batch_no, qty_base, cost_paisa, retail_paisa, created_at)',
    'INSERT INTO provisional_returns(id, code, date, refund_paisa, status, cancel_reason, cancelled_at)',
    'INSERT INTO provisional_items(id, provisional_id, product_id, batch_id, qty_base, qty_entered, unit_entered, created_at)',
    'Assert.Equal(migrationFiles.Length - legacyFiles.Length, runner.ApplyPending(TestDatabase.MigrationsFolder));',
    'Assert.Equal(0, runner.ApplyPending(TestDatabase.MigrationsFolder));',
    'SELECT id FROM _migrations ORDER BY id;',
    'Assert.Equal(expectedIds, recordedIds);',
    'PRAGMA integrity_check;',
    'SELECT COUNT(1) FROM pragma_foreign_key_check;',
    'SELECT refund_paisa AS refundPaisa, cost_paisa_at_return AS costPaisa FROM provisional_items ORDER BY id;',
    'Assert.Equal(10001L, lines.Sum(row => row.RefundPaisa));',
    'Assert.Equal(new long[] { 5001, 5000 }, lines.Select(row => row.RefundPaisa));',
    'Assert.All(lines, row => Assert.True(row.RefundPaisa >= 0));',
    'Assert.Equal(new long[] { 500, 700 }, lines.Select(row => row.CostPaisa));',
    'var payment = Assert.Single(database.Query<long>(connection,',
    'SELECT amount_paisa FROM payments WHERE provisional_return_id = 1;',
    'Assert.Equal(-10001L, payment);',
    'SELECT COUNT(1) FROM provisional_report_lines;',
    'Assert.Equal(0L, reportRows);',
)


def fixture_body(source):
    return source.split(START, 1)[1].split(END, 1)[0]


def valid(source):
    try:
        body = fixture_body(source)
    except IndexError:
        return False
    return (all(token in body for token in TOKENS)
            and body.index('runner.ApplyPending(legacyFolder)') < body.index('INSERT INTO products')
            < body.index('INSERT INTO batches') < body.index('INSERT INTO provisional_returns')
            < body.index('INSERT INTO provisional_items')
            < body.index('Assert.Equal(migrationFiles.Length - legacyFiles.Length,')
            < body.index('Assert.Equal(0, runner.ApplyPending') < body.index('var lines ='))


def run():
    path = ROOT / 'dotnet/Area11.Tests/MigrationTests.cs'; raw = path.read_bytes(); source = raw.decode()
    assert valid(source); body = fixture_body(source)
    for token in TOKENS:
        changed = source.replace(body, body.replace(token, '', 1), 1)
        assert changed != source and not valid(changed), token
        print('REJECT', token)
    assert path.read_bytes() == raw
    print(f'PASS: {len(TOKENS)} in-memory provisional migration fixture mutations rejected; NOT C#/Windows execution.')


if __name__ == '__main__':
    run()
