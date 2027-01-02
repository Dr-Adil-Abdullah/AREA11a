using Area11.Core.Data;
using Area11.Core.Services;
using Area11.Core.Utils;
using System.IO;
using System.IO.Compression;
using Xunit;

namespace Area11.Tests;

/// <summary>Part 1 schema and encrypted-backup compatibility on disposable synthetic databases.</summary>
public sealed class PhysicalAuditLocationPart1MigrationTests
{
    [Fact]
    public void OldAndNewEncryptedBackups_RestoreWithThePart1Schema()
    {
        using var fixture = new BackupFixture();
        var root = Path.Combine(fixture.Root, "legacy");
        var migrations = Directory.GetFiles(TestDatabase.MigrationsFolder, "*.sql")
            .OrderBy(path => Path.GetFileName(path) ?? string.Empty, StringComparer.Ordinal).ToArray();
        var before = migrations.Where(path => string.CompareOrdinal(
            (Path.GetFileName(path) ?? string.Empty), "900_part1_locations.sql") < 0).ToArray();
        var legacyMigrations = Path.Combine(root, "migrations");
        Directory.CreateDirectory(legacyMigrations);
        foreach (var source in before)
            File.Copy(source, Path.Combine(legacyMigrations, Path.GetFileName(source) ?? string.Empty));

        var legacyPath = Path.Combine(root, "area11.db");
        var legacy = new Database(legacyPath, pooling: false, durable: false);
        var legacyLog = new LogService(Path.Combine(root, "logs"));
        Assert.Equal(before.Length, new MigrationRunner(legacy, legacyLog).ApplyPending(legacyMigrations));
        SeedLegacyLocation(legacy);

        var legacyZip = Path.Combine(root, "legacy.zip");
        using (var file = File.Create(legacyZip))
        using (var archive = new ZipArchive(file, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("area11.db", CompressionLevel.Optimal);
            using (var zipOutput = entry.Open())
            using (var zipInput = File.OpenRead(legacyPath)) zipInput.CopyTo(zipOutput);
            var manifest = archive.CreateEntry("area11-backup.txt", CompressionLevel.NoCompression);
            using var writer = new StreamWriter(manifest.Open());
            writer.WriteLine("area11-backup");
            writer.WriteLine("version=part1-synthetic-legacy");
            writer.WriteLine("photos=0");
        }
        var legacyPackage = Path.Combine(root, "legacy.a11bak");
        using (var packageInput = File.OpenRead(legacyZip))
        using (var packageOutput = File.Create(legacyPackage))
            BackupPackage.Encrypt(packageInput, packageOutput, TestBackupPasswordStore.Password);

        var oldRestore = fixture.Service.Restore(legacyPackage, TestData.Owner);
        Assert.True(oldRestore.Ok, oldRestore.Error);
        var runner = new MigrationRunner(fixture.Test.Database, fixture.Test.Log);
        Assert.Equal(migrations.Length - before.Length, runner.ApplyPending(TestDatabase.MigrationsFolder));
        AssertLegacyValues(fixture.Test);
        // Current assignment can diverge from the preserved audit book quantity; the new backup
        // must carry both values independently.
        fixture.Test.Database.Tx(connection => fixture.Test.Database.Execute(connection,
            "UPDATE physical_audit_locations SET assigned_qty_base=2 WHERE id=1;"));

        // A new package already contains migration 900. Restoring it must not apply 900 twice or
        // replace the preserved audit book/count/label values.
        var newBackup = fixture.Service.Create(TestData.Owner, includePhotos: false);
        Assert.True(newBackup.Ok, newBackup.Error);
        var newRestore = fixture.Service.Restore(newBackup.Value!.FullPath, TestData.Owner);
        Assert.True(newRestore.Ok, newRestore.Error);
        Assert.Equal(0, runner.ApplyPending(TestDatabase.MigrationsFolder));
        AssertLegacyValues(fixture.Test, assigned: 2);
    }

    [Fact]
    public void Migration073Through901_UpgradesPreLayoutDatabaseAndPreservesEvidence()
    {
        var root = Path.Combine(Path.GetTempPath(), "area11-part2-prelayout-migration", Guid.NewGuid().ToString("N"));
        var legacyMigrations = Path.Combine(root, "migrations");
        Directory.CreateDirectory(legacyMigrations);
        try
        {
            var migrations = Directory.GetFiles(TestDatabase.MigrationsFolder, "*.sql")
                .OrderBy(path => Path.GetFileName(path) ?? string.Empty, StringComparer.Ordinal).ToArray();
            var before = migrations.Where(path => string.CompareOrdinal(
                Path.GetFileName(path) ?? string.Empty, "073_audit_layout_popup.sql") < 0).ToArray();
            foreach (var source in before)
                File.Copy(source, Path.Combine(legacyMigrations, Path.GetFileName(source) ?? string.Empty));

            var database = new Database(Path.Combine(root, "area11.db"), pooling: false, durable: false);
            var log = new LogService(Path.Combine(root, "logs"));
            var runner = new MigrationRunner(database, log);
            Assert.Equal(before.Length, runner.ApplyPending(legacyMigrations));
            SeedLegacyLocation(database);
            using (var legacyConnection = database.Open())
            {
                Assert.Equal(0L, Convert.ToInt64(database.Scalar(legacyConnection,
                    "SELECT COUNT(1) FROM pragma_table_info('physical_audit_rows') WHERE name='sort_order';")));
                Assert.Equal(0L, Convert.ToInt64(database.Scalar(legacyConnection,
                    "SELECT COUNT(1) FROM pragma_table_info('physical_audit_columns') WHERE name='sort_order';")));
                Assert.Equal(0L, Convert.ToInt64(database.Scalar(legacyConnection,
                    "SELECT COUNT(1) FROM pragma_table_info('physical_audit_locations') WHERE name='assigned_qty_base';")));
            }

            // 073, 900 and 901 are pending together on a real pre-layout schema. Ordinal order
            // must add display order before the Part 1/Part 2 location checkpoints.
            Assert.Equal(migrations.Length - before.Length, runner.ApplyPending(TestDatabase.MigrationsFolder));
            Assert.Equal(0, runner.ApplyPending(TestDatabase.MigrationsFolder));
            using (var migratedConnection = database.Open())
            {
                Assert.Equal(3L, database.QuerySingle<long>(migratedConnection,
                    "SELECT sort_order FROM physical_audit_rows WHERE id=1;"));
                Assert.Equal(11L, database.QuerySingle<long>(migratedConnection,
                    "SELECT sort_order FROM physical_audit_columns WHERE id=1;"));
                Assert.Equal(1L, database.QuerySingle<long>(migratedConnection,
                    "SELECT id FROM physical_audit_bins WHERE cabinet_id=1;"));
                Assert.Equal(1L, database.QuerySingle<long>(migratedConnection,
                    "SELECT row_id FROM physical_audit_bins WHERE id=1;"));
                Assert.Equal(1L, database.QuerySingle<long>(migratedConnection,
                    "SELECT column_id FROM physical_audit_bins WHERE id=1;"));
                Assert.Equal(4d, database.QuerySingle<double>(migratedConnection,
                    "SELECT book_qty_base FROM physical_audit_locations WHERE id=1;"));
                Assert.Equal(4d, database.QuerySingle<double>(migratedConnection,
                    "SELECT assigned_qty_base FROM physical_audit_locations WHERE id=1;"));
                Assert.Equal(3d, database.QuerySingle<double>(migratedConnection,
                    "SELECT counted_qty_base FROM physical_audit_locations WHERE id=1;"));
                Assert.Equal("Column 11, Row 3", database.QuerySingle<string>(migratedConnection,
                    "SELECT location_label FROM physical_audit_run_bins WHERE run_id=1;"));
                Assert.Equal("Old cabinet > Column 11, Row 3", database.QuerySingle<string>(migratedConnection,
                    "SELECT full_label FROM physical_audit_run_items WHERE run_id=1;"));
            }
        }
        finally
        {
            try { Directory.Delete(root, recursive: true); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
        }
    }

    private static void SeedLegacyLocation(Database database)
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
            database.Execute(connection, "INSERT INTO physical_audit_rows(id,cabinet_id,row_number,active) VALUES(1,1,3,1);");
            database.Execute(connection, "INSERT INTO physical_audit_columns(id,cabinet_id,column_number,active) VALUES(1,1,11,1);");
            database.Execute(connection, "INSERT INTO physical_audit_bins(id,cabinet_id,row_id,column_id) VALUES(1,1,1,1);");
            database.Execute(connection, "INSERT INTO physical_audit_locations(id,bin_id,batch_id,book_qty_base,counted_qty_base) VALUES(1,1,1,4,3);");
            database.Execute(connection, "INSERT INTO physical_audit_runs(id,code,run_date,status,created_by,created_at) VALUES(1,'PA-OLD','2026-01-02','completed',1,'2026-01-02');");
            database.Execute(connection, "INSERT INTO physical_audit_run_bins(run_id,bin_id,cabinet_id,cabinet_name,row_number,column_number) VALUES(1,1,1,'Old cabinet',3,11);");
            database.Execute(connection, @"
INSERT INTO physical_audit_run_items(run_id,location_id,bin_id,batch_id,product_id,product_name,batch_no,book_qty_base,counted_qty_base,variance_qty_base,cabinet_id,cabinet_name,row_number,column_number)
VALUES(1,1,1,1,1,'Legacy medicine','B1',4,3,-1,1,'Old cabinet',3,11);");
        });
    }

    private static void AssertLegacyValues(TestDatabase test, double assigned = 4)
    {
        using var connection = test.Database.Open();
        Assert.Equal(4d, test.Database.QuerySingle<double>(connection,
            "SELECT book_qty_base FROM physical_audit_locations WHERE id=1;"));
        Assert.Equal(assigned, test.Database.QuerySingle<double>(connection,
            "SELECT assigned_qty_base FROM physical_audit_locations WHERE id=1;"));
        Assert.Equal(3d, test.Database.QuerySingle<double>(connection,
            "SELECT counted_qty_base FROM physical_audit_locations WHERE id=1;"));
        Assert.Equal("Column 11, Row 3", test.Database.QuerySingle<string>(connection,
            "SELECT location_label FROM physical_audit_run_bins WHERE run_id=1;"));
        Assert.Equal("Old cabinet > Column 11, Row 3", test.Database.QuerySingle<string>(connection,
            "SELECT full_label FROM physical_audit_run_items WHERE run_id=1;"));
        Assert.Equal(0L, Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT COUNT(1) FROM pragma_table_info('physical_audit_rows') WHERE name='custom_name' AND [notnull]=1;") ?? 0L));
    }

    private sealed class BackupFixture : IDisposable
    {
        public TestDatabase Test { get; } = new();
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "area11-part1-backup-tests", Guid.NewGuid().ToString("N"));
        public BackupService Service { get; }

        public BackupFixture()
        {
            Directory.CreateDirectory(Root);
            var stage = Path.Combine(Root, "stage");
            Directory.CreateDirectory(stage);
            Service = new BackupService(Test.Database, Test.Settings, Test.Audit,
                new PermissionService(Test.Database, Test.Log, Test.Audit), Test.Log,
                Path.Combine(Root, "photos"), Path.Combine(Root, "backups"),
                new TestBackupPasswordStore(), stage);
        }

        public void Dispose()
        {
            Test.Dispose();
            try { if (Directory.Exists(Root)) Directory.Delete(Root, recursive: true); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
        }
    }
}
