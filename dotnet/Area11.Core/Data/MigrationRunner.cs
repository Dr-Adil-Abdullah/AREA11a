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

    // The local and remote location lineages used different filenames for overlapping schema.
    // These IDs are used only when the compatibility migration is present; remote SQL files are
    // never edited or renamed. The original local files remain preserved outside the active set.
    private const string LocalStockBatchMigration = "073_stock_batch_locations";
    private const string LocalLocationNamingMigration = "074_owner_location_naming";
    private const string RemotePart1LocationMigration = "900_part1_locations";
    private const string RemotePart2LocationMigration = "901_product_locations";
    private const string LocationLineageCompatMigration = "077_location_lineage_compat";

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

        var locationCompatibilityEnabled = files.Any(path =>
            Path.GetFileNameWithoutExtension(path) == LocationLineageCompatMigration);
        var localLocationCompatibility = locationCompatibilityEnabled
            ? IsLocalLocationCompatibility(connection, null)
            : false;

        var applied = 0;

        foreach (var file in files)
        {
            var id = Path.GetFileNameWithoutExtension(file);

            if (locationCompatibilityEnabled
                && (id == LocalStockBatchMigration || id == LocalLocationNamingMigration))
            {
                // Keep the original local files on disk, but never execute both lineages in one
                // active migration folder. 077 creates only the unique legacy table; remote
                // 900/901 provide the canonical location schema on new/remote databases.
                _log.Info($"Migration {id}: skipped; preserved as a legacy source file.");
                continue;
            }

            if (IsApplied(connection, null, id))
            {
                continue;
            }

            using var transaction = connection.BeginTransaction(deferred: false);

            try
            {
                if (!IsApplied(connection, transaction, id))
                {
                    var skipForLocalLineage = false;
                    if (locationCompatibilityEnabled)
                    {
                        // Another process may have committed a different lineage since the first
                        // preflight. Recheck under BEGIN IMMEDIATE before executing this file.
                        var currentLocalCompatibility = IsLocalLocationCompatibility(connection, transaction);
                        if (currentLocalCompatibility != localLocationCompatibility)
                            throw new InvalidOperationException(
                                $"Location migration lineage changed while applying {id}. This migration was rolled back; review an isolated database copy, including any earlier committed migrations.");

                        if (currentLocalCompatibility
                            && (id == RemotePart1LocationMigration || id == RemotePart2LocationMigration))
                        {
                            // Local 074 already supplied the overlapping columns/table and its
                            // owner-named triggers. Do not run duplicate remote DDL or ledger it as
                            // applied. The compatibility migration supplies only the missing guards.
                            skipForLocalLineage = true;
                            _log.Info($"Migration {id}: skipped because {LocalLocationNamingMigration} already supplied the overlapping schema.");
                        }
                    }

                    if (skipForLocalLineage)
                    {
                        transaction.Commit();
                        continue;
                    }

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
                    if (id == LocationLineageCompatMigration && localLocationCompatibility)
                        ApplyLocalLocationCompatibility(connection, transaction);

                    if (id == LocationLineageCompatMigration
                        || id is "075_part5_stock_locations" or "900_part1_locations" or "901_product_locations")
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
        SqliteConnection connection, SqliteTransaction? transaction, string table, string column) =>
        connection.ExecuteScalar<long>(
            "SELECT COUNT(1) FROM pragma_table_info(@table) WHERE name = @column;",
            new { table, column },
            transaction) > 0;

    private static bool TableExists(
        SqliteConnection connection, SqliteTransaction? transaction, string table) =>
        connection.ExecuteScalar<long>(
            "SELECT COUNT(1) FROM pragma_table_info(@table);",
            new { table },
            transaction) > 0
        || connection.ExecuteScalar<long>(
            "SELECT COUNT(1) FROM sqlite_master WHERE type='table' AND name=@table;",
            new { table },
            transaction) > 0;

    private static bool ObjectExists(
        SqliteConnection connection, SqliteTransaction? transaction, string type, string name) =>
        connection.ExecuteScalar<long>(
            "SELECT COUNT(1) FROM sqlite_master WHERE type=@type AND name=@name;",
            new { type, name },
            transaction) > 0;

    private static bool HasCompleteLocalLocationSchema(
        SqliteConnection connection, SqliteTransaction? transaction) =>
        ColumnExists(connection, transaction, "physical_audit_rows", "custom_name")
        && ColumnExists(connection, transaction, "physical_audit_columns", "custom_name")
        && ColumnExists(connection, transaction, "physical_audit_bins", "custom_name")
        && ColumnExists(connection, transaction, "physical_audit_locations", "assigned_qty_base")
        && ColumnExists(connection, transaction, "physical_audit_locations", "active")
        && ColumnExists(connection, transaction, "physical_audit_run_bins", "location_label")
        && ColumnExists(connection, transaction, "physical_audit_run_bins", "full_label")
        && ColumnExists(connection, transaction, "physical_audit_run_items", "location_label")
        && ColumnExists(connection, transaction, "physical_audit_run_items", "full_label")
        && TableExists(connection, transaction, "physical_audit_location_history")
        && ObjectExists(connection, transaction, "trigger", "trg_owner_location_history_no_update")
        && ObjectExists(connection, transaction, "trigger", "trg_owner_location_history_no_delete")
        && ObjectExists(connection, transaction, "trigger", "trg_owner_assignment_before_insert")
        && ObjectExists(connection, transaction, "trigger", "trg_owner_assignment_before_update");

    private static bool IsLocalLocationCompatibility(
        SqliteConnection connection, SqliteTransaction? transaction)
    {
        var localStockApplied = IsApplied(connection, transaction, LocalStockBatchMigration);
        var localLocationApplied = IsApplied(connection, transaction, LocalLocationNamingMigration);
        var remotePart1Applied = IsApplied(connection, transaction, RemotePart1LocationMigration);
        var remotePart2Applied = IsApplied(connection, transaction, RemotePart2LocationMigration);

        // A partial or mixed ledger is not safe to guess about. Refuse before executing the
        // current file so the owner can inspect an isolated copy instead of losing schema or data.
        if (localStockApplied && !localLocationApplied)
            throw new InvalidOperationException(
                $"Partial local location migration detected: {LocalStockBatchMigration} is applied without {LocalLocationNamingMigration}. Refusing this migration; review an isolated database copy.");
        if (localLocationApplied && (remotePart1Applied || remotePart2Applied))
            throw new InvalidOperationException(
                $"Mixed local and remote location migration ledgers detected: {LocalLocationNamingMigration} and {RemotePart1LocationMigration}/{RemotePart2LocationMigration}. Refusing this migration; review an isolated database copy.");
        if (remotePart2Applied && !remotePart1Applied)
            throw new InvalidOperationException(
                $"Remote location checkpoint {RemotePart2LocationMigration} is applied without {RemotePart1LocationMigration}. Refusing this migration; review an isolated database copy.");

        if (localLocationApplied && !HasCompleteLocalLocationSchema(connection, transaction))
            throw new InvalidOperationException(
                $"The {LocalLocationNamingMigration} ledger entry exists but its expected location schema is incomplete. Refusing this migration; review an isolated database copy.");
        if (localLocationApplied && HasRemoteLocationCheckpointObjects(connection, transaction))
            throw new InvalidOperationException(
                $"Remote 900/901 location objects coexist with {LocalLocationNamingMigration} without a safe matching ledger. Refusing this migration; review an isolated database copy.");

        return localLocationApplied;
    }

    private static bool HasRemoteLocationCheckpointObjects(
        SqliteConnection connection, SqliteTransaction? transaction) =>
        ObjectExists(connection, transaction, "index", "ux_physical_audit_rows_custom_name")
        || ObjectExists(connection, transaction, "index", "ux_physical_audit_columns_custom_name")
        || ObjectExists(connection, transaction, "index", "ux_physical_audit_bins_custom_name")
        || ObjectExists(connection, transaction, "index", "ix_physical_audit_location_history_bin")
        || ObjectExists(connection, transaction, "index", "ix_physical_audit_location_history_cabinet")
        || ObjectExists(connection, transaction, "index", "ix_physical_audit_locations_active_batch")
        || ObjectExists(connection, transaction, "index", "ix_physical_audit_locations_active_bin")
        || ObjectExists(connection, transaction, "trigger", "trg_part1_location_history_no_update")
        || ObjectExists(connection, transaction, "trigger", "trg_part1_location_history_no_delete")
        || ObjectExists(connection, transaction, "trigger", "trg_part1_assignment_before_insert")
        || ObjectExists(connection, transaction, "trigger", "trg_part1_assignment_before_update")
        || ObjectExists(connection, transaction, "trigger", "trg_part1_batch_stock_before_update")
        || ObjectExists(connection, transaction, "trigger", "trg_part1_batch_active_before_update");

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

    private static void ApplyLocalLocationCompatibility(
        SqliteConnection connection, SqliteTransaction transaction)
    {
        // This method is called only for a complete local-074 ledger/schema and only inside the
        // 077 transaction. Insert missing legacy pairs; never update an existing current assignment.
        if (TableExists(connection, transaction, "stock_batch_locations"))
        {
            connection.Execute(@"
INSERT INTO physical_audit_locations
    (bin_id,batch_id,book_qty_base,assigned_qty_base,note,active,created_at,updated_at)
SELECT s.bin_id,s.batch_id,s.qty_base,s.qty_base,s.note,1,s.created_at,s.updated_at
FROM stock_batch_locations s
WHERE NOT EXISTS (
    SELECT 1 FROM physical_audit_locations l
    WHERE l.bin_id=s.bin_id AND l.batch_id=s.batch_id);", null, transaction);
        }

        // Local 074 already has equivalent owner-named history and assignment triggers. Do not
        // recreate those remote-named objects. The only missing Part 1/Part 2 backstops are the
        // two batch-stock guards below, given local-lineage names so an existing remote-named
        // trigger is treated as mixed schema rather than silently reused.
        var triggers = new[]
        {
            @"CREATE TRIGGER IF NOT EXISTS trg_local_lineage_batch_stock_before_update
BEFORE UPDATE OF qty_base ON batches
WHEN NEW.qty_base <> OLD.qty_base
 AND NEW.qty_base < (SELECT COALESCE(SUM(assigned_qty_base), 0)
                     FROM physical_audit_locations WHERE batch_id=OLD.id AND active=1)
 AND (SELECT COALESCE(SUM(assigned_qty_base), 0)
                     FROM physical_audit_locations WHERE batch_id=OLD.id AND active=1) > 0
BEGIN
    SELECT RAISE(ABORT, 'Batch stock cannot be reduced below Assigned quantity.');
END;",
            @"CREATE TRIGGER IF NOT EXISTS trg_local_lineage_batch_active_before_update
BEFORE UPDATE OF active ON batches
WHEN NEW.active=0 AND EXISTS (SELECT 1 FROM physical_audit_locations
                              WHERE batch_id=OLD.id AND assigned_qty_base>0 AND active=1)
BEGIN
    SELECT RAISE(ABORT, 'Batch stock cannot be reduced below Assigned quantity.');
END;"
        };

        foreach (var trigger in triggers)
            connection.Execute(trigger, null, transaction);
    }

    private static bool IsApplied(SqliteConnection connection, SqliteTransaction? transaction, string id) =>
        connection.ExecuteScalar<long>(
            "SELECT COUNT(1) FROM _migrations WHERE id = @id;",
            new { id },
            transaction) > 0;
}
