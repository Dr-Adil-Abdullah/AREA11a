using System.Globalization;
using System.IO;
using Area11.Core.Data;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// Isolated backup evidence for Part 6. Both databases and every backup/photo/stage folder are
/// under the system temp directory; no real shop database, photo folder or ProgramData is used.
/// </summary>
public sealed class Part6BackupRestoreTests
{
    private static readonly string[] RequiredTables =
    {
        "products", "batches", "physical_audit_cabinets", "physical_audit_rows", "physical_audit_columns",
        "physical_audit_bins", "physical_audit_locations", "physical_audit_location_history", "physical_audit_runs", "physical_audit_run_bins",
        "physical_audit_run_items", "physical_audit_run_unassigned", "physical_audit_movements",
        "transaction_stock_allocations"
    };

    [Fact]
    public void Backup_ContainsPhysicalAudit_And_RestoreIntoSeparateTestDatabaseIsIdentical()
    {
        using var root = new IsolatedBackupRoot();
        using var source = new TestDatabase();
        using var target = new TestDatabase();
        SeedAudit(source);
        var sourceFolders = root.Folder("source");
        var targetFolders = root.Folder("target");
        var sourceBackup = Backups(source, sourceFolders);

        var made = sourceBackup.Create(TestData.Owner, includePhotos: false);

        Assert.True(made.Ok, made.Error);
        Assert.NotNull(made.Value);
        var copiedPath = Path.Combine(root.Path, "packaged-source.db");
        using (var archive = TestBackupPasswordStore.OpenArchive(made.Value!.FullPath))
        {
            var entry = archive.GetEntry("area11.db");
            Assert.NotNull(entry);
            using var input = entry!.Open();
            using var output = File.Create(copiedPath);
            input.CopyTo(output);
        }
        var packaged = new Database(copiedPath, pooling: false, durable: false);
        foreach (var table in RequiredTables)
        {
            Assert.True(Count(source.Database, table) > 0, table + " fixture is empty");
            Assert.Equal(Fingerprint(source.Database, table), Fingerprint(packaged, table));
        }

        // The target is a different TestDatabase/file and has its own isolated backup folders.
        var targetBackup = Backups(target, targetFolders);
        var restored = targetBackup.Restore(made.Value.FullPath, TestData.Owner);

        Assert.True(restored.Ok, restored.Error);
        foreach (var table in RequiredTables)
        {
            Assert.Equal(Fingerprint(source.Database, table), Fingerprint(target.Database, table));
        }
        Assert.Equal(1L, Count(target.Database, "physical_audit_location_history"));
        Assert.Equal(1L, Count(target.Database, "physical_audit_movements"));
        Assert.Equal(1L, Count(target.Database, "physical_audit_run_items"));
        Assert.Equal(1L, Count(target.Database, "transaction_stock_allocations"));
    }

    private static BackupService Backups(TestDatabase test, IsolatedBackupFolder folders) =>
        new(test.Database, test.Settings, test.Audit,
            new PermissionService(test.Database, test.Log, test.Audit), test.Log,
            folders.Photos, folders.Backups, new TestBackupPasswordStore(), folders.Stage);

    private static void SeedAudit(TestDatabase test)
    {
        var productId = TestData.AddProduct(test, batchQty: 100, name: "Part6 backup medicine");
        test.Database.Tx(connection =>
        {
            var batchId = (int)test.Database.NextId(connection);
            // NextId after the product fixture is the batch id only if no other insert occurred; read it
            // explicitly instead of relying on that implementation detail.
            batchId = Convert.ToInt32(test.Database.Scalar(connection,
                "SELECT id FROM batches WHERE product_id=@productId;", new { productId }));
            test.Database.Execute(connection,
                "INSERT INTO physical_audit_cabinets(name,sort_order,active) VALUES('Backup cabinet',1,1);");
            var cabinetId = (int)test.Database.NextId(connection);
            test.Database.Execute(connection,
                "INSERT INTO physical_audit_rows(cabinet_id,row_number,active,sort_order) VALUES(@cabinetId,1,1,1);",
                new { cabinetId });
            var rowId = (int)test.Database.NextId(connection);
            test.Database.Execute(connection,
                "INSERT INTO physical_audit_columns(cabinet_id,column_number,active,sort_order) VALUES(@cabinetId,1,1,1);",
                new { cabinetId });
            var columnId = (int)test.Database.NextId(connection);
            test.Database.Execute(connection,
                "INSERT INTO physical_audit_bins(cabinet_id,row_id,column_id,active) VALUES(@cabinetId,@rowId,@columnId,1);",
                new { cabinetId, rowId, columnId });
            var binId = (int)test.Database.NextId(connection);
            test.Database.Execute(connection, @"
INSERT INTO physical_audit_locations(bin_id,batch_id,book_qty_base,assigned_qty_base,active)
VALUES(@binId,@batchId,40,40,1);", new { binId, batchId });
            var locationId = (int)test.Database.NextId(connection);
            test.Database.Execute(connection, @"
INSERT INTO physical_audit_location_history(
    bin_id,cabinet_id,operation,entity_type,entity_id,row_number,column_number,
    old_row_number,old_column_number,old_custom_name,new_custom_name,
    old_label,new_label,old_full_label,new_full_label,product_id,batch_id,quantity_base,
    source_bin_id,destination_bin_id,source_label,destination_label,
    actor_id,actor_name,reason,document_reference,changed_at)
VALUES(@binId,@cabinetId,'assign','excel_location',@locationId,1,1,1,1,NULL,NULL,
    'Column 1, Row 1','Column 1, Row 1','Backup cabinet > Column 1, Row 1','Backup cabinet > Column 1, Row 1',
    @productId,@batchId,40,@binId,@binId,'Backup cabinet > Column 1, Row 1','Backup cabinet > Column 1, Row 1',
    1,'Owner','synthetic location evidence','P6-BACKUP',@at);",
                new { binId, cabinetId, locationId, productId, batchId, at = Clock.Now() });
            test.Database.Execute(connection, @"
INSERT INTO physical_audit_runs(code,run_date,status,note,created_by,created_at)
VALUES('PA-P6-BACKUP',@date,'completed','synthetic count history',1,@at);",
                new { date = Clock.Today(), at = Clock.Now() });
            var runId = (int)test.Database.NextId(connection);
            test.Database.Execute(connection, @"
INSERT INTO physical_audit_run_bins(run_id,bin_id,cabinet_id,cabinet_name,row_number,column_number,checked)
VALUES(@runId,@binId,@cabinetId,'Backup cabinet',1,1,1);",
                new { runId, binId, cabinetId });
            test.Database.Execute(connection, @"
INSERT INTO physical_audit_run_items(run_id,location_id,bin_id,batch_id,product_id,product_name,batch_no,book_qty_base,
    cabinet_id,cabinet_name,row_number,column_number,counted_qty_base)
VALUES(@runId,@locationId,@binId,@batchId,@productId,'Part6 backup medicine','B-1',40,@cabinetId,'Backup cabinet',1,1,40);",
                new { runId, locationId, binId, batchId, productId, cabinetId });
            test.Database.Execute(connection, @"
INSERT INTO physical_audit_run_unassigned(run_id,batch_id,product_id,product_name,batch_no,
    snapshot_qty_base,expected_qty_base)
VALUES(@runId,@batchId,@productId,'Part6 backup medicine','B-1',60,60);",
                new { runId, batchId, productId });
            test.Database.Execute(connection, @"
INSERT INTO physical_audit_movements(run_id,location_id,bin_id,cabinet_id,product_id,batch_id,
    document_type,document_id,document_line_id,document_code,movement_type,qty_base,allocation_source,
    actor_id,actor_name,created_at)
VALUES(@runId,@locationId,@binId,@cabinetId,@productId,@batchId,'purchase',900001,900001,'P6-BACKUP',
    'purchase',5,'Part6 isolated fixture',1,'Owner',@at);",
                new { runId, locationId, binId, cabinetId, productId, batchId, at = Clock.Now() });
            test.Database.Execute(connection, @"
INSERT INTO transaction_stock_allocations(document_type,document_id,document_line_id,document_code,
    product_id,batch_id,location_id,bin_id,direction,qty_base,allocation_source,actor_id,actor_name,created_at)
VALUES('purchase',900001,900001,'P6-BACKUP',@productId,@batchId,@locationId,@binId,'in',5,
    'Part6 isolated fixture',1,'Owner',@at);",
                new { productId, batchId, locationId, binId, at = Clock.Now() });
        });
    }

    private static long Count(Database database, string table)
    {
        using var connection = database.Open();
        return Convert.ToInt64(database.Scalar(connection, $"SELECT COUNT(1) FROM {table};"));
    }

    private static string Fingerprint(Database database, string table)
    {
        using var connection = database.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT * FROM {table};";
        using var reader = command.ExecuteReader();
        var rows = new List<string>();
        while (reader.Read())
        {
            var values = new List<string>();
            for (var index = 0; index < reader.FieldCount; index++)
                values.Add(reader.IsDBNull(index)
                    ? "<null>"
                    : Convert.ToString(reader.GetValue(index), CultureInfo.InvariantCulture) ?? string.Empty);
            rows.Add(string.Join("\u001f", values));
        }
        rows.Sort(StringComparer.Ordinal);
        return string.Join("\u001e", rows);
    }

    private sealed class IsolatedBackupRoot : IDisposable
    {
        public IsolatedBackupRoot()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "area11-part6-backup-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public IsolatedBackupFolder Folder(string name)
        {
            var folder = new IsolatedBackupFolder(System.IO.Path.Combine(Path, name));
            return folder;
        }

        public void Dispose()
        {
            try { Directory.Delete(Path, recursive: true); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
        }
    }

    private sealed class IsolatedBackupFolder
    {
        public IsolatedBackupFolder(string root)
        {
            Photos = System.IO.Path.Combine(root, "photos");
            Backups = System.IO.Path.Combine(root, "backups");
            Stage = System.IO.Path.Combine(root, "stage");
            Directory.CreateDirectory(Photos);
            Directory.CreateDirectory(Backups);
            Directory.CreateDirectory(Stage);
        }

        public string Photos { get; }
        public string Backups { get; }
        public string Stage { get; }
    }
}
