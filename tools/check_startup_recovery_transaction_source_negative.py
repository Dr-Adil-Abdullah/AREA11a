#!/usr/bin/env python3
"""PT114: receipt verification transaction compatibility; in-memory source only, NOT C#/SQLite/WPF execution."""
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
PATHS = [ROOT / 'dotnet/Area11.Core/Services/SettingsService.cs', ROOT / 'dotnet/Area11.Core/Data/Database.cs']


def contract(settings, database):
    verify = settings.split('    internal bool MatchesStartupRecovery(', 1)[1].split('    /// <summary>Current local Settings reader;', 1)[0]
    require = settings.split('    private void RequireEdit(', 1)[1].split('    internal ServiceResult CheckStartupEdit', 1)[0]
    transaction = database.split('    internal void RequireWriteTransaction(', 1)[1].split('\n    }', 1)[0]
    assert 'return _db.Tx(connection =>' in verify, 'verification must satisfy the existing transaction precondition'
    assert 'return _db.Read(' not in verify and 'return _db.Snapshot(' not in verify, 'ordinary/read-only snapshots cannot satisfy RequireEdit'
    assert 'RequireEdit(connection, receipt, new[] { StartupService.ModeKey });' in verify, 'compare original receipt, do not reload/rebase'
    assert 'receipt.GetRaw(StartupService.ModeKey) == JsonSerializer.Serialize(StartupService.Manual)' in verify, 'manual receipt only'
    assert 'catch (Exception) { return false; }' in verify, 'failed verification remains unverified'
    assert all(token not in verify for token in ('_db.Execute(', '_audit.Record(', 'new SettingsEditForm(', 'LoadEditForm(', '.Replace(', '.Disable(')), 'verification has no settings/audit/Windows mutation or new baseline'
    assert '_db.RequireWriteTransaction(connection);' in require, 'do not weaken the general settings write guard'
    assert '!ReferenceEquals(expected.Database, _db)' in require, 'receipt stays bound to original Database'
    assert 'old != SettingFingerprint(connection, key)' in require, 'do not weaken exact setting-baseline comparison'
    assert '_readSnapshot || _transaction is null || !ReferenceEquals(_transaction.Connection, connection)' in transaction, 'require the correct owning write transaction'
    assert 'throw new InvalidOperationException(' in transaction, 'read without owning transaction must still be refused'
    assert verify.index('return _db.Tx(') < verify.index('RequireEdit(') < verify.index('return receipt.GetRaw('), 'transaction/compare/result order'


def run():
    raw = [p.read_bytes() for p in PATHS]; sources = [b.decode() for b in raw]; contract(*sources)
    mutations = [
        (0, 'return _db.Tx(connection =>', 'return _db.Read(connection =>', 'verify'),
        (0, 'return _db.Tx(connection =>', 'return _db.Snapshot(connection =>', 'verify'),
        (0, 'RequireEdit(connection, receipt, new[] { StartupService.ModeKey });', '', 'verify'),
        (0, 'receipt.GetRaw(StartupService.ModeKey) == JsonSerializer.Serialize(StartupService.Manual)', 'true', 'verify'),
        (0, 'catch (Exception) { return false; }', 'catch (Exception) { return true; }', 'verify'),
        (0, 'return _db.Tx(connection =>', '_db.Execute(null!, "DELETE FROM settings"); return _db.Tx(connection =>', 'verify'),
        (0, '_db.RequireWriteTransaction(connection);', '', 'require'),
        (0, '!ReferenceEquals(expected.Database, _db)', 'false', 'require'),
        (0, 'old != SettingFingerprint(connection, key)', 'false', 'require'),
        (1, '_readSnapshot || _transaction is null || !ReferenceEquals(_transaction.Connection, connection)', 'false', 'database'),
    ]
    for index, old, new, scope in mutations:
        changed = sources.copy()
        if scope == 'verify':
            start = changed[0].index('    internal bool MatchesStartupRecovery(')
            end = changed[0].index('    /// <summary>Current local Settings reader;', start)
        elif scope == 'require':
            start = changed[0].index('    private void RequireEdit(')
            end = changed[0].index('    internal ServiceResult CheckStartupEdit', start)
        else:
            start, end = 0, len(changed[index])
        section = changed[index][start:end]; assert old in section, old
        changed[index] = changed[index][:start] + section.replace(old, new, 1) + changed[index][end:]
        try:
            contract(*changed)
        except AssertionError:
            print('REJECT', scope, old)
        else:
            raise AssertionError('Survived: ' + old)
    assert raw == [p.read_bytes() for p in PATHS]
    print(f'PASS: 12 bounded source assertions /{len(mutations)} in-memory mutations; NOT .NET/provider/Windows execution.')


if __name__ == '__main__':
    run()
