using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using System.IO;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// Part 2 product/location integration. Every database and injected fault is synthetic and disposable.
/// These are service/schema regressions, not a Windows WPF or real-shop acceptance run.
/// </summary>
public sealed class ProductLocationPart2Tests
{
    private static ProductService Products(TestDatabase test) => new(test.Database, test.Audit, test.Log,
        permissions: TestData.Permissions(test), settings: test.Settings);

    private static PhysicalAuditService Audit(TestDatabase test) => new(test.Database, test.Audit,
        test.Settings, TestData.Permissions(test), test.Log);

    private static StockService Stock(TestDatabase test) => new(test.Database, test.Audit, test.Settings,
        TestData.Permissions(test), test.Log);

    private static (int CabinetId, int FirstBinId, int SecondBinId) Layout(TestDatabase test)
    {
        var audit = Audit(test);
        Assert.True(audit.CreateCabinet(TestData.Owner, "Cabinet A", 2, 1).Ok);
        using (var connection = test.Database.Open())
        {
            var cabinetId = test.Database.QuerySingle<int>(connection,
                "SELECT id FROM physical_audit_cabinets WHERE name='Cabinet A';");
            Assert.True(audit.EnsureBin(TestData.Owner, cabinetId, 1, 1).Ok);
            Assert.True(audit.EnsureBin(TestData.Owner, cabinetId, 2, 1).Ok);
            var firstBinId = test.Database.QuerySingle<int>(connection, @"
SELECT bin.id FROM physical_audit_bins bin
JOIN physical_audit_rows br ON br.id=bin.row_id
JOIN physical_audit_columns bc ON bc.id=bin.column_id
WHERE bin.cabinet_id=@cabinetId AND br.row_number=1 AND bc.column_number=1;",
                new { cabinetId });
            var secondBinId = test.Database.QuerySingle<int>(connection, @"
SELECT bin.id FROM physical_audit_bins bin
JOIN physical_audit_rows br ON br.id=bin.row_id
JOIN physical_audit_columns bc ON bc.id=bin.column_id
WHERE bin.cabinet_id=@cabinetId AND br.row_number=2 AND bc.column_number=1;",
                new { cabinetId });
            return (cabinetId, firstBinId, secondBinId);
        }
    }

    private static int BatchId(TestDatabase test, int productId, string batchNo = "B-1")
    {
        using var connection = test.Database.Open();
        return test.Database.QuerySingle<int>(connection,
            "SELECT id FROM batches WHERE product_id=@productId AND batch_no=@batchNo;",
            new { productId, batchNo });
    }

    private static ProductLocationLineInput Line(int cabinetId, int binId, int batchId,
        double quantity, int? locationId = null, string? note = null) => new()
        {
            CabinetId = cabinetId,
            BinId = binId,
            BatchId = batchId,
            QuantityBase = quantity,
            LocationId = locationId,
            Note = note
        };

    private static void Save(TestDatabase test, ProductService products, int productId,
        params ProductLocationLineInput[] lines)
    {
        var result = products.Update(TestData.Owner, productId, new ProductPatch
        {
            Locations = new List<ProductLocationLineInput>(lines)
        });
        Assert.True(result.Ok, result.Error);
    }

    private static int Number(TestDatabase test, string sql)
    {
        using var connection = test.Database.Open();
        return Convert.ToInt32(test.Database.Scalar(connection, sql) ?? 0);
    }

    [Fact]
    public void EditorUsesExistingIds_AndLocationSearchWorksForCatalogAndCounter()
    {
        using var test = new TestDatabase();
        var products = Products(test);
        var productId = TestData.AddProduct(test, batchQty: 10, name: "Location search medicine");
        var layout = Layout(test);
        var batchId = BatchId(test, productId);

        var editor = products.GetLocationEditor(TestData.Owner, productId);
        Assert.True(editor.Ok, editor.Error);
        var cabinet = editor.Value!.Cabinets.Single(item => item.Id == layout.CabinetId);
        Assert.Contains(cabinet.Bins, bin => bin.Id == layout.FirstBinId);
        Assert.Contains(cabinet.Bins, bin => bin.Id == layout.SecondBinId);
        Assert.Contains(editor.Value.Batches, batch => batch.Id == batchId);

        // Old cabinets/bins are choices too: they stay visible by stable ID and are marked inactive,
        // rather than disappearing from the editor or being confused with newly created locations.
        var audit = Audit(test);
        Assert.True(audit.CreateCabinet(TestData.Owner, "Old cabinet", 1, 1).Ok);
        var oldCabinetId = test.Database.Read(connection => test.Database.QuerySingle<int>(connection,
            "SELECT id FROM physical_audit_cabinets WHERE name='Old cabinet';"));
        Assert.True(audit.EnsureBin(TestData.Owner, oldCabinetId, 1, 1).Ok);
        var oldBinId = test.Database.Read(connection => test.Database.QuerySingle<int>(connection,
            "SELECT id FROM physical_audit_bins WHERE cabinet_id=@cabinetId;",
            new { cabinetId = oldCabinetId }));
        Assert.True(audit.SetCabinetActive(TestData.Owner, oldCabinetId, false).Ok);
        var withOld = products.GetLocationEditor(TestData.Owner, productId);
        Assert.True(withOld.Ok, withOld.Error);
        var oldCabinet = withOld.Value!.Cabinets.Single(item => item.Id == oldCabinetId);
        Assert.False(oldCabinet.Active);
        var oldBin = Assert.Single(oldCabinet.Bins);
        Assert.Equal(oldBinId, oldBin.Id);
        Assert.False(oldBin.Active);
        Assert.Contains("(inactive)", oldCabinet.DisplayName);
        Assert.Contains("(inactive)", oldBin.DisplayName);

        Save(test, products, productId,
            Line(layout.CabinetId, layout.FirstBinId, batchId, 4, note: "front shelf"));
        var line = Assert.Single(products.GetLocationLines(TestData.Owner, productId).Value!);
        Assert.Equal(layout.CabinetId, line.CabinetId);
        Assert.Equal(layout.FirstBinId, line.BinId);
        Assert.Equal(batchId, line.BatchId);
        Assert.Equal("front shelf", line.Note);

        var byCabinet = products.Search(TestData.Owner, "Cabinet A");
        Assert.True(byCabinet.Ok, byCabinet.Error);
        Assert.Contains(productId, byCabinet.Value!.Select(product => product.Id));
        var byBatch = products.Search(TestData.Owner, "B-1");
        Assert.True(byBatch.Ok, byBatch.Error);
        Assert.Contains(productId, byBatch.Value!.Select(product => product.Id));

        var counter = products.Search(TestData.Owner, purpose: ProductReadPurpose.Counter).Value!
            .Single(product => product.Id == productId);
        Assert.True(PackagingPolicy.Matches(counter, "Cabinet A"));
        Assert.True(PackagingPolicy.Matches(counter, "B-1"));
        Assert.Contains("Cabinet A", counter.LocationSummaryLabel);
    }

    [Fact]
    public void LocationMoveSoftDeactivates_AndReturningReactivatesTheStableRow()
    {
        using var test = new TestDatabase();
        var products = Products(test);
        var productId = TestData.AddProduct(test, batchQty: 10);
        var layout = Layout(test);
        var batchId = BatchId(test, productId);

        Save(test, products, productId,
            Line(layout.CabinetId, layout.FirstBinId, batchId, 4, note: "front shelf"));
        var first = Assert.Single(products.GetLocationLines(TestData.Owner, productId).Value!);
        var firstId = first.LocationId;

        Save(test, products, productId,
            Line(layout.CabinetId, layout.SecondBinId, batchId, 6, firstId, "front shelf"));
        var moved = Assert.Single(products.GetLocationLines(TestData.Owner, productId).Value!);
        var movedId = moved.LocationId;
        Assert.Equal(layout.SecondBinId, moved.BinId);
        Assert.Equal(0, Number(test, $"SELECT active FROM physical_audit_locations WHERE id={firstId};"));
        Assert.Equal(1, Number(test, $"SELECT active FROM physical_audit_locations WHERE id={movedId};"));
        Assert.Equal(2, Number(test, "SELECT COUNT(*) FROM physical_audit_locations;"));
        var historyAfterMove = Number(test,
            "SELECT COUNT(*) FROM physical_audit_location_history WHERE entity_type='product_location';");

        // Returning to the first bin reuses its inactive stable row; it does not delete either row.
        Save(test, products, productId,
            Line(layout.CabinetId, layout.FirstBinId, batchId, 4, movedId, "front shelf"));
        var returned = Assert.Single(products.GetLocationLines(TestData.Owner, productId).Value!);
        Assert.Equal(firstId, returned.LocationId);
        Assert.Equal(layout.FirstBinId, returned.BinId);
        Assert.Equal(1, Number(test, $"SELECT active FROM physical_audit_locations WHERE id={firstId};"));
        Assert.Equal(0, Number(test, $"SELECT active FROM physical_audit_locations WHERE id={movedId};"));
        Assert.Equal(2, Number(test, "SELECT COUNT(*) FROM physical_audit_locations;"));
        Assert.True(Number(test,
            "SELECT COUNT(*) FROM physical_audit_location_history WHERE entity_type='product_location';")
            > historyAfterMove);

        // An identical save is a no-op for location evidence, not a fresh history event.
        var historyBeforeNoOp = Number(test,
            "SELECT COUNT(*) FROM physical_audit_location_history WHERE entity_type='product_location';");
        Save(test, products, productId,
            Line(layout.CabinetId, layout.FirstBinId, batchId, 4, firstId, "front shelf"));
        Assert.Equal(historyBeforeNoOp, Number(test,
            "SELECT COUNT(*) FROM physical_audit_location_history WHERE entity_type='product_location';"));
    }

    [Fact]
    public void LocationFailureRollsBackProductFieldsAndLocationWritesTogether()
    {
        using var test = new TestDatabase();
        var products = Products(test);
        var productId = TestData.AddProduct(test, batchQty: 10, name: "Before rollback");
        var layout = Layout(test);
        var batchId = BatchId(test, productId);
        Save(test, products, productId,
            Line(layout.CabinetId, layout.FirstBinId, batchId, 4));
        var original = Assert.Single(products.GetLocationLines(TestData.Owner, productId).Value!);

        // The fault happens after ProductService has changed the product and begun replacing the
        // location. A validation-only test would not prove transactional rollback.
        test.Database.Tx(connection => test.Database.Execute(connection, @"
CREATE TRIGGER synthetic_part2_history_fault
BEFORE INSERT ON physical_audit_location_history
WHEN NEW.entity_type='product_location'
BEGIN
    SELECT RAISE(ABORT, 'synthetic part2 history fault');
END;"));

        var failed = products.Update(TestData.Owner, productId, new ProductPatch
        {
            Name = "After rollback",
            Locations = new List<ProductLocationLineInput>
            {
                Line(layout.CabinetId, layout.SecondBinId, batchId, 6)
            }
        });
        Assert.False(failed.Ok);
        using (var connection = test.Database.Open())
        {
            Assert.Equal("Before rollback", test.Database.QuerySingle<string>(connection,
                "SELECT name FROM products WHERE id=@id;", new { id = productId }));
            Assert.Equal(1, Convert.ToInt32(test.Database.Scalar(connection,
                $"SELECT active FROM physical_audit_locations WHERE id={original.LocationId};")));
            Assert.Equal(1, Convert.ToInt32(test.Database.Scalar(connection,
                "SELECT COUNT(*) FROM physical_audit_locations;")));
        }
        var current = Assert.Single(products.GetLocationLines(TestData.Owner, productId).Value!);
        Assert.Equal(layout.FirstBinId, current.BinId);
    }

    [Fact]
    public void CurrentProjectionIsActiveOnly_AndLegacyRackRoomRemainsAFallback()
    {
        using var test = new TestDatabase();
        var products = Products(test);
        var audit = Audit(test);
        var productId = TestData.AddProduct(test, batchQty: 10);
        var layout = Layout(test);
        var batchId = BatchId(test, productId);
        test.Database.Tx(connection => test.Database.Execute(connection,
            "UPDATE products SET rack_no='R-9',room='Back almari' WHERE id=@id;", new { id = productId }));
        Save(test, products, productId,
            Line(layout.CabinetId, layout.FirstBinId, batchId, 2));
        Assert.Contains("Cabinet A", products.Get(TestData.Owner, productId).Value!.LocationSummaryLabel);

        var line = Assert.Single(products.GetLocationLines(TestData.Owner, productId).Value!);
        var locations = new LocationManagementService(test.Database, test.Audit, test.Log);
        var refusedClose = audit.SetCabinetActive(TestData.Owner, layout.CabinetId, false);
        Assert.False(refusedClose.Ok);
        Assert.Contains("quantity", refusedClose.Error, StringComparison.OrdinalIgnoreCase);

        // Lifecycle closure never removes a positive assignment implicitly. Use the same explicit
        // preview/confirmation workflow as the owner, then prove a reopen does not resurrect it.
        var unassigned = locations.Execute(TestData.Owner, new ManualUnassignInput
        {
            Reason = "Synthetic legacy fallback setup",
            Confirm = true,
            Lines = new List<ManualUnassignLineInput>
            {
                new() { LocationId = line.LocationId, QuantityBase = line.QuantityBase,
                    ExpectedQtyBase = line.QuantityBase }
            }
        });
        Assert.True(unassigned.Ok, unassigned.Error);
        Assert.Empty(products.GetLocationLines(TestData.Owner, productId).Value!);
        Assert.Equal("Rack R-9 · Back almari",
            products.Get(TestData.Owner, productId).Value!.LocationSummaryLabel);
        Assert.True(audit.SetCabinetActive(TestData.Owner, layout.CabinetId, false).Ok);
        Assert.True(audit.SetCabinetActive(TestData.Owner, layout.CabinetId, true).Ok);
        Assert.Empty(products.GetLocationLines(TestData.Owner, productId).Value!);
        Assert.Equal("Rack R-9 · Back almari",
            products.Get(TestData.Owner, productId).Value!.LocationSummaryLabel);
        var legacy = products.Search(TestData.Owner, "R-9");
        Assert.True(legacy.Ok, legacy.Error);
        Assert.Contains(productId, legacy.Value!.Select(product => product.Id));
    }

    [Fact]
    public void CounterBatchReadMasksCost_AndDoesNotBorrowCatalogPermission()
    {
        using var test = new TestDatabase();
        var productId = TestData.AddProduct(test, costPaisa: 20000, retailPaisa: 30000, batchQty: 3);
        var cashier = TestData.Cashier(test);
        var stock = Stock(test);

        var counter = stock.BatchesForView(cashier, productId, ProductReadPurpose.Counter);
        Assert.True(counter.Ok, counter.Error);
        var row = Assert.Single(counter.Value!);
        Assert.False(row.CostKnown);
        Assert.Equal(0L, row.CostPaisa);
        Assert.Equal(0L, row.ValuePaisa);
        Assert.Equal("hidden", row.ValueLabel);
        Assert.False(stock.BatchesForView(cashier, productId).Ok);

        var ownerCounter = stock.BatchesForView(TestData.Owner, productId, ProductReadPurpose.Counter);
        Assert.True(ownerCounter.Ok, ownerCounter.Error);
        Assert.False(Assert.Single(ownerCounter.Value!).CostKnown);
        var ownerCatalog = stock.BatchesForView(TestData.Owner, productId, ProductReadPurpose.Catalog);
        Assert.True(ownerCatalog.Ok, ownerCatalog.Error);
        Assert.True(Assert.Single(ownerCatalog.Value!).CostKnown);
    }

    [Fact]
    public void OpenRunBlocksLegacyQuantityAssignmentWithoutChangingSnapshot()
    {
        using var test = new TestDatabase();
        var products = Products(test);
        var audit = Audit(test);
        var productId = TestData.AddProduct(test, batchQty: 10);
        var layout = Layout(test);
        var batchId = BatchId(test, productId);
        Save(test, products, productId,
            Line(layout.CabinetId, layout.FirstBinId, batchId, 4));
        var run = audit.StartRun(TestData.Owner, new PhysicalAuditRunInput { RunDate = "2026-12-18" });
        Assert.True(run.Ok, run.Error);
        var runId = run.Value!.Id;

        var removeWhileOpen = products.Update(TestData.Owner, productId, new ProductPatch
        {
            Locations = new List<ProductLocationLineInput>()
        });
        Assert.False(removeWhileOpen.Ok);
        Assert.Contains("Manual unassign", removeWhileOpen.Error, StringComparison.OrdinalIgnoreCase);

        var assigned = audit.AssignStock(TestData.Owner, new PhysicalAuditLocationInput
        {
            BinId = layout.FirstBinId,
            BatchId = batchId,
            AssignedQtyBase = 3
        });
        Assert.False(assigned.Ok);
        Assert.Contains("complete or close", assigned.Error, StringComparison.OrdinalIgnoreCase);
        var current = Assert.Single(products.GetLocationLines(TestData.Owner, productId).Value!);
        Assert.Equal(4d, current.QuantityBase);
        Assert.Equal(1, Number(test,
            $"SELECT COUNT(*) FROM physical_audit_run_items WHERE run_id={runId};"));
        Assert.Equal(4d, test.Database.Read(connection => test.Database.QuerySingle<double>(connection,
            $"SELECT book_qty_base FROM physical_audit_run_items WHERE run_id={runId};")));
        Assert.Equal(4d, test.Database.Read(connection => test.Database.QuerySingle<double>(connection,
            $"SELECT expected_qty_base FROM physical_audit_run_items WHERE run_id={runId};")));
    }

    [Fact]
    public void Migration901Upgrades900WithoutRewritingAuditEvidence()
    {
        var root = Path.Combine(Path.GetTempPath(), "area11-part2-migration-tests", Guid.NewGuid().ToString("N"));
        var legacyMigrations = Path.Combine(root, "migrations");
        Directory.CreateDirectory(legacyMigrations);
        try
        {
            var migrations = Directory.GetFiles(TestDatabase.MigrationsFolder, "*.sql")
                .OrderBy(path => Path.GetFileName(path) ?? string.Empty, StringComparer.Ordinal).ToArray();
            var before = migrations.Where(path => string.CompareOrdinal(
                Path.GetFileName(path) ?? string.Empty, "901_product_locations.sql") < 0).ToArray();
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
                    "SELECT COUNT(1) FROM pragma_table_info('physical_audit_locations') WHERE name='active';")));
            }

            Assert.Equal(1, runner.ApplyPending(TestDatabase.MigrationsFolder));
            using (var migratedConnection = database.Open())
            {
                Assert.Equal(1, Convert.ToInt32(database.Scalar(migratedConnection,
                    "SELECT active FROM physical_audit_locations WHERE id=9001;")));
                Assert.Equal(4d, database.QuerySingle<double>(migratedConnection,
                    "SELECT book_qty_base FROM physical_audit_locations WHERE id=9001;"));
                Assert.Equal(4d, database.QuerySingle<double>(migratedConnection,
                    "SELECT assigned_qty_base FROM physical_audit_locations WHERE id=9001;"));
                Assert.Equal(3d, database.QuerySingle<double>(migratedConnection,
                    "SELECT counted_qty_base FROM physical_audit_locations WHERE id=9001;"));
            }

            // Inactive evidence must not block the existing D-93 historical negative-stock path.
            database.Tx(connection =>
            {
                database.Execute(connection, "UPDATE physical_audit_locations SET active=0 WHERE id=9001;");
                database.Execute(connection, "UPDATE batches SET qty_base=-2 WHERE id=9002;");
            });
            using (var negativeConnection = database.Open())
                Assert.Equal(-2d, database.QuerySingle<double>(negativeConnection, "SELECT qty_base FROM batches WHERE id=9002;"));
            Assert.Equal(0, runner.ApplyPending(TestDatabase.MigrationsFolder));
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
            database.Execute(connection, @"
INSERT INTO products(id,name,base_unit,box_strips,strip_tablets,cost_paisa,retail_paisa,vip_paisa,doctor_paisa,reorder_level,active,created_at,updated_at)
VALUES(9001,'Legacy medicine','tablet',2,10,0,0,0,0,0,1,'2026-01-01','2026-01-01');");
            database.Execute(connection, @"
INSERT INTO batches(id,product_id,batch_no,expiry_date,expiry_ym,qty_base,cost_paisa,retail_paisa,is_sample,active,created_at)
VALUES(9002,9001,'B1','2027-01-01','2027-01',10,0,0,0,1,'2026-01-01');");
            database.Execute(connection, "INSERT INTO physical_audit_cabinets(id,name,sort_order,active,created_at,updated_at) VALUES(9001,'Old cabinet',0,1,'2026-01-01','2026-01-01');");
            database.Execute(connection, "INSERT INTO physical_audit_rows(id,cabinet_id,row_number,active) VALUES(9001,9001,3,1);");
            database.Execute(connection, "INSERT INTO physical_audit_columns(id,cabinet_id,column_number,active) VALUES(9001,9001,11,1);");
            database.Execute(connection, "INSERT INTO physical_audit_bins(id,cabinet_id,row_id,column_id) VALUES(9001,9001,9001,9001);");
            database.Execute(connection, @"
INSERT INTO physical_audit_locations(id,bin_id,batch_id,book_qty_base,assigned_qty_base,counted_qty_base)
VALUES(9001,9001,9002,4,4,3);");
        });
    }
}
