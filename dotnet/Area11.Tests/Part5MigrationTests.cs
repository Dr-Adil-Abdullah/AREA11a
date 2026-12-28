using Area11.Core.Data;
using Area11.Core.Services;
using Area11.Core.Utils;
using System.IO;
using Xunit;

namespace Area11.Tests;

/// <summary>Disposable fresh-install and upgrade checks for the Part 5 schema boundary.</summary>
public sealed class Part5MigrationTests
{
    [Fact]
    public void FreshInstallAppliesPart5OnceBeforeReservedLocationCheckpoints()
    {
        var root = NewRoot("fresh");
        try
        {
            var database = new Database(Path.Combine(root, "area11.db"), pooling: false, durable: false);
            var log = new LogService(Path.Combine(root, "logs"));
            var runner = new MigrationRunner(database, log);
            var migrations = Directory.GetFiles(TestDatabase.MigrationsFolder, "*.sql");

            Assert.Equal(migrations.Length, runner.ApplyPending(TestDatabase.MigrationsFolder));
            Assert.Equal(0, runner.ApplyPending(TestDatabase.MigrationsFolder));
            using var connection = database.Open();
            Assert.Equal(1L, database.QuerySingle<long>(connection,
                "SELECT COUNT(1) FROM _migrations WHERE id='075_part5_stock_locations';"));
            Assert.Equal(1L, database.QuerySingle<long>(connection,
                "SELECT COUNT(1) FROM pragma_table_info('physical_audit_bins') WHERE name='active';"));
            Assert.Equal(1L, database.QuerySingle<long>(connection,
                "SELECT COUNT(1) FROM pragma_table_info('physical_audit_run_items') WHERE name='expected_qty_base';"));
            Assert.Equal(0L, database.QuerySingle<long>(connection,
                "SELECT COUNT(1) FROM physical_audit_runs WHERE status='open';"));
        }
        finally
        {
            DeleteRoot(root);
        }
    }

    [Fact]
    public void UpgradeFrom901PreservesOpenRunEvidenceAndInitializesLiveBaseline()
    {
        var root = NewRoot("upgrade");
        try
        {
            var legacyFolder = Path.Combine(root, "legacy-migrations");
            Directory.CreateDirectory(legacyFolder);
            var migrations = Directory.GetFiles(TestDatabase.MigrationsFolder, "*.sql")
                .OrderBy(path => Path.GetFileName(path), System.StringComparer.Ordinal).ToArray();
            var legacy = migrations.Where(path => Path.GetFileName(path) != "075_part5_stock_locations.sql").ToArray();
            foreach (var source in legacy)
                File.Copy(source, Path.Combine(legacyFolder, Path.GetFileName(source)!));

            var database = new Database(Path.Combine(root, "area11.db"), pooling: false, durable: false);
            var log = new LogService(Path.Combine(root, "logs"));
            Assert.Equal(legacy.Length, new MigrationRunner(database, log).ApplyPending(legacyFolder));
            SeedOpenRun(database);

            var runner = new MigrationRunner(database, log);
            Assert.Equal(1, runner.ApplyPending(TestDatabase.MigrationsFolder));
            Assert.Equal(0, runner.ApplyPending(TestDatabase.MigrationsFolder));
            using var connection = database.Open();
            Assert.Equal(4d, database.QuerySingle<double>(connection,
                "SELECT book_qty_base FROM physical_audit_run_items WHERE run_id=1 AND location_id=1;"));
            Assert.Equal(2d, database.QuerySingle<double>(connection,
                "SELECT expected_qty_base FROM physical_audit_run_items WHERE run_id=1 AND location_id=1;"));
            Assert.Equal(3d, database.QuerySingle<double>(connection,
                "SELECT counted_qty_base FROM physical_audit_run_items WHERE run_id=1 AND location_id=1;"));
            Assert.Equal(1d, database.QuerySingle<double>(connection,
                "SELECT variance_qty_base FROM physical_audit_run_items WHERE run_id=1 AND location_id=1;"));
            Assert.Equal(8d, database.QuerySingle<double>(connection,
                "SELECT snapshot_qty_base FROM physical_audit_run_unassigned WHERE run_id=1 AND batch_id=1;"));
            Assert.Equal(8d, database.QuerySingle<double>(connection,
                "SELECT expected_qty_base FROM physical_audit_run_unassigned WHERE run_id=1 AND batch_id=1;"));
            Assert.Equal(0L, database.QuerySingle<long>(connection,
                "SELECT COUNT(1) FROM physical_audit_movements;"));
            Assert.Equal(1L, database.QuerySingle<long>(connection,
                "SELECT COUNT(1) FROM _migrations WHERE id='075_part5_stock_locations';"));
            Assert.Equal(1L, database.QuerySingle<long>(connection,
                "SELECT COUNT(1) FROM _migrations WHERE id='076_lifecycle_close';"));
            // This legacy folder applied 076 before 075. The additive migration must not require
            // active or turn an unknown old close into a cabinet-caused restoration.
            Assert.Null(database.QuerySingle<string>(connection,
                "SELECT close_reason FROM physical_audit_bins WHERE id=1;"));
        }
        finally
        {
            DeleteRoot(root);
        }
    }

    [Fact]
    public void LifecycleCloseMigration_AddsReasonWithoutBackfillingLegacyClose()
    {
        var root = NewRoot("lifecycle-close");
        try
        {
            var legacyFolder = Path.Combine(root, "legacy-migrations");
            Directory.CreateDirectory(legacyFolder);
            var migrations = Directory.GetFiles(TestDatabase.MigrationsFolder, "*.sql")
                .OrderBy(path => Path.GetFileName(path), System.StringComparer.Ordinal).ToArray();
            var legacy = migrations.Where(path => Path.GetFileName(path) != "076_lifecycle_close.sql").ToArray();
            foreach (var source in legacy)
                File.Copy(source, Path.Combine(legacyFolder, Path.GetFileName(source)!));

            var database = new Database(Path.Combine(root, "area11.db"), pooling: false, durable: false);
            var log = new LogService(Path.Combine(root, "logs"));
            Assert.Equal(legacy.Length, new MigrationRunner(database, log).ApplyPending(legacyFolder));
            SeedOpenRun(database);
            database.Tx(connection => database.Execute(connection,
                "UPDATE physical_audit_bins SET active=0 WHERE id=1;"));

            var runner = new MigrationRunner(database, log);
            Assert.Equal(1, runner.ApplyPending(TestDatabase.MigrationsFolder));
            Assert.Equal(0, runner.ApplyPending(TestDatabase.MigrationsFolder));
            using var connection = database.Open();
            Assert.Equal(0, database.QuerySingle<int>(connection,
                "SELECT active FROM physical_audit_bins WHERE id=1;"));
            Assert.Null(database.QuerySingle<string>(connection,
                "SELECT close_reason FROM physical_audit_bins WHERE id=1;"));
            Assert.Equal(1L, database.QuerySingle<long>(connection,
                "SELECT COUNT(1) FROM _migrations WHERE id='076_lifecycle_close';"));
        }
        finally
        {
            DeleteRoot(root);
        }
    }

    private static string NewRoot(string name)
    {
        var root = Path.Combine(Path.GetTempPath(), "area11-part5-" + name + "-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        return root;
    }

    private static void DeleteRoot(string root)
    {
        try { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
    }

    private static void SeedOpenRun(Database database)
    {
        database.Tx(connection =>
        {
            database.Execute(connection, "INSERT INTO users(id,name,role,active,created_at) VALUES(1,'Owner','owner',1,'2026-01-01');");
            database.Execute(connection, @"
INSERT INTO products(id,name,base_unit,box_strips,strip_tablets,cost_paisa,retail_paisa,vip_paisa,doctor_paisa,reorder_level,active,created_at,updated_at)
VALUES(1,'Legacy medicine','tablet',2,10,0,0,0,0,0,1,'2026-01-01','2026-01-01');");
            database.Execute(connection, @"
INSERT INTO batches(id,product_id,batch_no,expiry_date,expiry_ym,qty_base,cost_paisa,retail_paisa,is_sample,active,created_at)
VALUES(1,1,'B1','2027-01-01','2027-01',10,0,0,0,1,'2026-01-01');");
            database.Execute(connection, "INSERT INTO physical_audit_cabinets(id,name,sort_order,active,created_at,updated_at) VALUES(1,'Old cabinet',0,1,'2026-01-01','2026-01-01');");
            database.Execute(connection, "INSERT INTO physical_audit_rows(id,cabinet_id,row_number,active) VALUES(1,1,1,1);");
            database.Execute(connection, "INSERT INTO physical_audit_columns(id,cabinet_id,column_number,active) VALUES(1,1,1,1);");
            database.Execute(connection, "INSERT INTO physical_audit_bins(id,cabinet_id,row_id,column_id) VALUES(1,1,1,1);");
            database.Execute(connection, "INSERT INTO physical_audit_locations(id,bin_id,batch_id,book_qty_base,assigned_qty_base,active) VALUES(1,1,1,4,2,1);");
            database.Execute(connection, "INSERT INTO physical_audit_runs(id,code,run_date,status,created_by,created_at) VALUES(1,'PA-OPEN','2026-01-02','open',1,'2026-01-02');");
            database.Execute(connection, "INSERT INTO physical_audit_run_bins(run_id,bin_id,cabinet_id,cabinet_name,row_number,column_number) VALUES(1,1,1,'Old cabinet',1,1);");
            database.Execute(connection, @"
INSERT INTO physical_audit_run_items(run_id,location_id,bin_id,batch_id,product_id,product_name,batch_no,book_qty_base,counted_qty_base,variance_qty_base,cabinet_id,cabinet_name,row_number,column_number)
VALUES(1,1,1,1,1,'Legacy medicine','B1',4,3,-1,1,'Old cabinet',1,1);");
        });
    }
}
