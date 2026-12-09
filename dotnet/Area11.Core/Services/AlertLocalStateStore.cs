using System.Globalization;
using System.IO;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Core.Services;

/// <summary>
/// Stores read/ack and notification-snooze state in a separate local database for this Windows
/// profile. It is deliberately not the shop database: in LAN mode two counters share the shop
/// database, while this file remains on each counter, and the cloud sync service never reads it.
/// This store does not alter alert counts, severity or the active state of a shop condition.
/// </summary>
public sealed class AlertLocalStateStore
{
    public const string TableName = "alert_local_state";
    public const string FileName = AppPaths.LocalAlertStateDatabaseName;

    private const int SchemaVersion = 1;
    private const int MaximumKeyLength = 240;
    private const string StampFormat = "yyyy-MM-dd HH:mm:ss";

    private readonly Database _database;
    private readonly Func<DateTime> _now;

    /// <param name="databaseFile">
    /// Optional local path for tests or an explicitly local profile. The default is always under
    /// LocalApplicationData, never the configurable/shared shop database folder.
    /// </param>
    /// <param name="now">Clock seam for deterministic state tests; production uses the shop clock.</param>
    public AlertLocalStateStore(string? databaseFile = null, Func<DateTime>? now = null)
    {
        var path = string.IsNullOrWhiteSpace(databaseFile)
            ? AppPaths.LocalAlertStateDatabaseFile
            : Path.GetFullPath(databaseFile);

        // Pooling is off so a profile-local file can be closed promptly at application exit. Durable
        // writes matter even though this database holds only presentation state: losing an ack or
        // snooze on a power cut must not look like a shop-data repair.
        _database = new Database(path, pooling: false, durable: true);
        _now = now ?? (() => TimeSource.Now);
        EnsureSchema();
    }

    /// <summary>Reads the local state for a stable identity, or null if this PC has no state yet.</summary>
    public AlertLocalState? Get(string alertKey)
    {
        var key = ValidateKey(alertKey);
        return _database.Snapshot(connection => _database.QuerySingle<AlertLocalState>(connection, @"
SELECT alert_key AS AlertKey, read_at AS ReadAt, snooze_until AS SnoozeUntil, updated_at AS UpdatedAt
FROM alert_local_state
WHERE alert_key = @key;", new { key }));
    }

    /// <summary>Reads every local-only state row for projection; the shop database is never queried.</summary>
    public List<AlertLocalState> GetAll() => _database.Snapshot(connection => _database.Query<AlertLocalState>(connection, @"
SELECT alert_key AS AlertKey, read_at AS ReadAt, snooze_until AS SnoozeUntil, updated_at AS UpdatedAt
FROM alert_local_state
ORDER BY alert_key;"));

    /// <summary>Marks a one-time event read on this computer without changing its snooze state.</summary>
    public void MarkRead(string alertKey)
    {
        var key = ValidateKey(alertKey);
        var at = Stamp(_now());

        _database.Tx(connection =>
        {
            _database.Execute(connection, @"
INSERT INTO alert_local_state(alert_key, read_at, snooze_until, updated_at)
VALUES(@key, @at, NULL, @at)
ON CONFLICT(alert_key) DO UPDATE SET
    read_at = excluded.read_at,
    updated_at = excluded.updated_at;", new { key, at });
        });
    }

    /// <summary>
    /// Sets or clears this computer's notification snooze. A snooze is not a resolution and this
    /// method does not hide or decrement an alert. A non-null time must be in the future.
    /// </summary>
    public void SetSnoozeUntil(string alertKey, DateTime? snoozeUntil)
    {
        var key = ValidateKey(alertKey);
        var now = _now();
        if (snoozeUntil is { } until && until <= now)
        {
            throw new ArgumentOutOfRangeException(nameof(snoozeUntil), "A snooze time must be in the future.");
        }

        var updatedAt = Stamp(now);
        if (snoozeUntil is null)
        {
            _database.Tx(connection =>
            {
                _database.Execute(connection, @"
UPDATE alert_local_state
SET snooze_until = NULL, updated_at = @updatedAt
WHERE alert_key = @key;", new { key, updatedAt });
            });
            return;
        }

        var snoozeAt = Stamp(snoozeUntil.Value);
        _database.Tx(connection =>
        {
            _database.Execute(connection, @"
INSERT INTO alert_local_state(alert_key, read_at, snooze_until, updated_at)
VALUES(@key, NULL, @snoozeAt, @updatedAt)
ON CONFLICT(alert_key) DO UPDATE SET
    snooze_until = excluded.snooze_until,
    updated_at = excluded.updated_at;", new { key, snoozeAt, updatedAt });
        });
    }

    private void EnsureSchema()
    {
        _database.Tx(connection =>
        {
            var version = Convert.ToInt32(_database.Scalar(connection, "PRAGMA user_version;") ?? 0L,
                CultureInfo.InvariantCulture);

            if (version == 0)
            {
                _database.Execute(connection, @"
CREATE TABLE alert_local_state (
    alert_key TEXT NOT NULL PRIMARY KEY,
    read_at TEXT,
    snooze_until TEXT,
    updated_at TEXT NOT NULL,
    CHECK (length(alert_key) BETWEEN 1 AND 240),
    CHECK (alert_key = trim(alert_key))
) WITHOUT ROWID;");
                _database.Execute(connection, "PRAGMA user_version = 1;");
                return 0;
            }

            if (version != SchemaVersion)
            {
                throw new InvalidOperationException(
                    "The local alert-state database has an unsupported schema version " + version + ".");
            }

            var tableExists = Convert.ToInt64(_database.Scalar(connection, @"
SELECT COUNT(1) FROM sqlite_master WHERE type = 'table' AND name = @name;",
                new { name = TableName }) ?? 0L, CultureInfo.InvariantCulture);
            if (tableExists != 1)
            {
                throw new InvalidOperationException("The local alert-state table is missing.");
            }

            return 0;
        });
    }

    private static string ValidateKey(string alertKey)
    {
        if (string.IsNullOrWhiteSpace(alertKey)
            || !string.Equals(alertKey, alertKey.Trim(), StringComparison.Ordinal)
            || alertKey.Length > MaximumKeyLength
            || alertKey.Any(char.IsControl))
        {
            throw new ArgumentException("The alert identity is empty or invalid.", nameof(alertKey));
        }

        return alertKey;
    }

    private static string Stamp(DateTime value) => value.ToString(StampFormat, CultureInfo.InvariantCulture);
}
