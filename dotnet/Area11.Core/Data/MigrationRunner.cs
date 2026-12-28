using Area11.Core.Utils;
using Dapper;
using Microsoft.Data.Sqlite;
using System.IO;

namespace Area11.Core.Data;

/// <summary>
/// Append-only migrations (Spec 5.1.6). Each file runs once, inside BEGIN IMMEDIATE, and the
/// ledger is checked again after the write lock is taken — this is the fix for the original
/// "duplicate column name" crash when two processes opened a new database together.
/// </summary>
public sealed class MigrationRunner
{
    // 067 is a forward repair for a schema that existed under two forms of migration 065. Keep
    // this exception narrow: other migrations must still fail loudly instead of hiding drift.
    private const string HeldCartDoctorRepairMigration = "067_held_cart_doctor_attribution";

    private readonly Database _db;
    private readonly LogService _log;

    public MigrationRunner(Database db, LogService log)
    {
        _db = db;
        _log = log;
    }

    public int ApplyPending(string? migrationsFolder = null)
    {
        var folder = migrationsFolder ?? FindMigrationsFolder();

        if (folder is null)
        {
            // Name every place that was tried. "Migrations folder was not found: <one path>" left the
            // owner with nothing to check; this message says exactly which folders were searched.
            throw new DirectoryNotFoundException(
                "The SQL migration files were not found. Searched:" + Environment.NewLine +
                string.Join(Environment.NewLine, CandidateFolders().Select(path => "  " + path)));
        }

        var files = Directory.GetFiles(folder, "*.sql")
            .OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal)
            .ToList();

        if (files.Count == 0)
        {
            throw new InvalidOperationException($"No .sql migrations were found in {folder}.");
        }

        using var connection = _db.Open();
        connection.Execute(
            "CREATE TABLE IF NOT EXISTS _migrations (id TEXT PRIMARY KEY, applied_at TEXT NOT NULL DEFAULT (datetime('now','localtime')));");

        var applied = 0;

        foreach (var file in files)
        {
            var id = Path.GetFileNameWithoutExtension(file);
            if (IsApplied(connection, null, id))
            {
                continue;
            }

            using var transaction = connection.BeginTransaction(deferred: false);

            try
            {
                if (!IsApplied(connection, transaction, id))
                {
                    using var command = connection.CreateCommand();
                    command.Transaction = transaction;
                    if (id == HeldCartDoctorRepairMigration
                        && ColumnExists(connection, transaction, "held_carts", "doctor_id"))
                    {
                        // A database upgraded from the earlier 065 already has this column. The
                        // new migration still gets its ledger row, but the old attribution stays.
                        _log.Info($"Migration {id}: held_carts.doctor_id already exists; preserved.");
                    }
                    else
                    {
                        command.CommandText = File.ReadAllText(file);
                        command.ExecuteNonQuery();
                    }

                    // Part 5 is an ordinary migration, so on a fresh database it runs before the
                    // reserved 900/901 location checkpoints. Initialize an upgraded open run only
                    // once the current assigned/active columns are available. This is a baseline
                    // repair for rows with no Part 5 movements, never a rewrite of audit evidence.
                    if (id is "075_part5_stock_locations" or "900_part1_locations" or "901_product_locations")
                        BackfillPart5OpenRunBaseline(connection, transaction);

                    connection.Execute(
                        "INSERT INTO _migrations(id) VALUES(@id);",
                        new { id },
                        transaction);

                    _log.Info($"Migration applied: {id}");
                    applied++;
                }

                transaction.Commit();
            }
            catch (Exception exception)
            {
                transaction.Rollback();
                _log.Error($"Migration failed: {id}", exception);
                throw;
            }
        }

        return applied;
    }

    /// <summary>
    /// The folder that holds the .sql files: next to the program first, then the source tree (which
    /// is where `dotnet run` lives during development). Null when neither exists.
    /// </summary>
    private static string? FindMigrationsFolder() =>
        CandidateFolders().FirstOrDefault(Directory.Exists);

    private static IEnumerable<string> CandidateFolders()
    {
        yield return Path.Combine(AppContext.BaseDirectory, "Migrations");

        // A `dotnet run` from the repository: walk up until the source folder is in reach. This
        // costs nothing on the shop PC (the loop ends after a few steps) and it means a missing
        // copy step can never stop the owner again.
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        for (var step = 0; step < 8 && directory is not null; step++)
        {
            var candidate = Path.Combine(directory.FullName, "Area11.Core", "Data", "Migrations");

            if (Directory.Exists(candidate))
            {
                yield return candidate;
            }

            candidate = Path.Combine(directory.FullName, "dotnet", "Area11.Core", "Data", "Migrations");

            if (Directory.Exists(candidate))
            {
                yield return candidate;
            }

            directory = directory.Parent;
        }
    }

    private static bool ColumnExists(
        SqliteConnection connection, SqliteTransaction transaction, string table, string column) =>
        connection.ExecuteScalar<long>(
            "SELECT COUNT(1) FROM pragma_table_info(@table) WHERE name = @column;",
            new { table, column },
            transaction) > 0;

    private static bool TableExists(
        SqliteConnection connection, SqliteTransaction transaction, string table) =>
        connection.ExecuteScalar<long>(
            "SELECT COUNT(1) FROM pragma_table_info(@table);",
            new { table },
            transaction) > 0
        || connection.ExecuteScalar<long>(
            "SELECT COUNT(1) FROM sqlite_master WHERE type='table' AND name=@table;",
            new { table },
            transaction) > 0;

    private static void BackfillPart5OpenRunBaseline(
        SqliteConnection connection, SqliteTransaction transaction)
    {
        if (!TableExists(connection, transaction, "physical_audit_run_unassigned")
            || !TableExists(connection, transaction, "physical_audit_movements")
            || !ColumnExists(connection, transaction, "physical_audit_run_items", "expected_qty_base")
            || !ColumnExists(connection, transaction, "physical_audit_locations", "assigned_qty_base")
            || !ColumnExists(connection, transaction, "physical_audit_locations", "active"))
            return;

        // A fresh database reaches this after 901; an upgraded database reaches it after 075.
        // The opening book snapshot and counted evidence stay untouched. At an upgrade boundary the
        // only honest live baseline available is the current assignment; this does not claim to
        // reconstruct pre-Part-5 document movements. Existing Part 5 movements are left alone.
        connection.Execute(@"
INSERT INTO physical_audit_run_unassigned(
    run_id,batch_id,product_id,product_name,batch_no,snapshot_qty_base,expected_qty_base)
SELECT r.id,b.id,b.product_id,p.name,b.batch_no,
       CAST(b.qty_base-COALESCE((SELECT SUM(l.assigned_qty_base)
                                 FROM physical_audit_locations l
                                 WHERE l.batch_id=b.id AND l.active=1),0) AS REAL),
       CAST(b.qty_base-COALESCE((SELECT SUM(l.assigned_qty_base)
                                 FROM physical_audit_locations l
                                 WHERE l.batch_id=b.id AND l.active=1),0) AS REAL)
FROM physical_audit_runs r
CROSS JOIN batches b JOIN products p ON p.id=b.product_id
WHERE r.status='open'
  AND NOT EXISTS (SELECT 1 FROM physical_audit_run_unassigned u
                  WHERE u.run_id=r.id AND u.batch_id=b.id);", null, transaction);

        connection.Execute(@"
UPDATE physical_audit_run_items
SET expected_qty_base=COALESCE((SELECT l.assigned_qty_base
                                FROM physical_audit_locations l
                                WHERE l.id=physical_audit_run_items.location_id AND l.active=1),0),
    variance_qty_base=CASE WHEN counted_qty_base IS NULL THEN NULL
        ELSE counted_qty_base-COALESCE((SELECT l.assigned_qty_base
                                      FROM physical_audit_locations l
                                      WHERE l.id=physical_audit_run_items.location_id AND l.active=1),0)
    END
WHERE run_id IN (SELECT id FROM physical_audit_runs WHERE status='open')
  AND NOT EXISTS (SELECT 1 FROM physical_audit_movements m
                  WHERE m.run_id=physical_audit_run_items.run_id
                    AND m.location_id=physical_audit_run_items.location_id);", null, transaction);
    }

    private static bool IsApplied(SqliteConnection connection, SqliteTransaction? transaction, string id) =>
        connection.ExecuteScalar<long>(
            "SELECT COUNT(1) FROM _migrations WHERE id = @id;",
            new { id },
            transaction) > 0;
}
