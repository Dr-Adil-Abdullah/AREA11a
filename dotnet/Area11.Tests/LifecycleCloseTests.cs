using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>Owner lifecycle close/reopen regressions using disposable synthetic databases.</summary>
public sealed class LifecycleCloseTests
{
    private static ProductService Products(TestDatabase test) => new(test.Database, test.Audit, test.Log,
        permissions: TestData.Permissions(test), settings: test.Settings);

    private static PhysicalAuditService Audit(TestDatabase test) => new(test.Database, test.Audit,
        test.Settings, TestData.Permissions(test), test.Log);

    private static (int CabinetId, int FirstBinId, int SecondBinId) Layout(TestDatabase test)
    {
        var audit = Audit(test);
        Assert.True(audit.CreateCabinet(TestData.Owner, "Lifecycle cabinet", 1, 2).Ok);
        using var connection = test.Database.Open();
        var cabinetId = test.Database.QuerySingle<int>(connection,
            "SELECT id FROM physical_audit_cabinets WHERE name='Lifecycle cabinet';");
        Assert.True(audit.EnsureBin(TestData.Owner, cabinetId, 1, 1).Ok);
        Assert.True(audit.EnsureBin(TestData.Owner, cabinetId, 1, 2).Ok);
        var bins = test.Database.Query<int>(connection, @"
SELECT bin.id FROM physical_audit_bins bin
JOIN physical_audit_rows br ON br.id=bin.row_id
JOIN physical_audit_columns bc ON bc.id=bin.column_id
WHERE bin.cabinet_id=@cabinetId ORDER BY bc.column_number;", new { cabinetId }).ToList();
        Assert.Equal(2, bins.Count);
        return (cabinetId, bins[0], bins[1]);
    }

    private static int BatchId(TestDatabase test, int productId) => test.Database.Read(connection =>
        test.Database.QuerySingle<int>(connection, "SELECT id FROM batches WHERE product_id=@productId;",
            new { productId }));

    private static void Assign(ProductService products, int productId, int cabinetId, int binId,
        int batchId, double quantity) => Assert.True(products.Update(TestData.Owner, productId,
        new ProductPatch
        {
            Locations = new List<ProductLocationLineInput>
            {
                new() { CabinetId = cabinetId, BinId = binId, BatchId = batchId, QuantityBase = quantity }
            }
        }).Ok);

    private static int ScalarInt(TestDatabase test, string sql, object parameters) => test.Database.Read(connection =>
        Convert.ToInt32(test.Database.Scalar(connection, sql, parameters) ?? 0));

    [Fact]
    public void ProductClose_DeactivatesZeroRowWithActorEvidence_AndReopenDoesNotRestoreIt()
    {
        using var test = new TestDatabase();
        var products = Products(test);
        var productId = TestData.AddProduct(test, batchQty: 0, name: "Lifecycle zero product");
        var layout = Layout(test);
        var batchId = BatchId(test, productId);
        Assign(products, productId, layout.CabinetId, layout.FirstBinId, batchId, 0);
        var locationId = ScalarInt(test, "SELECT id FROM physical_audit_locations WHERE batch_id=@batchId;",
            new { batchId });

        var ordinaryEdit = products.Update(TestData.Owner, productId, new ProductPatch { Active = false });
        Assert.False(ordinaryEdit.Ok);
        Assert.Equal(1, ScalarInt(test, "SELECT active FROM products WHERE id=@id;", new { id = productId }));
        Assert.Equal(1, ScalarInt(test, "SELECT active FROM physical_audit_locations WHERE id=@id;",
            new { id = locationId }));

        var closed = products.SetProductActive(TestData.Owner, productId, false);

        Assert.True(closed.Ok, closed.Error);
        Assert.Equal(0, ScalarInt(test, "SELECT active FROM products WHERE id=@id;", new { id = productId }));
        Assert.Equal(0, ScalarInt(test, "SELECT active FROM physical_audit_locations WHERE id=@id;",
            new { id = locationId }));
        var evidence = test.Database.Read(connection => test.Database.QuerySingle<PhysicalAuditLocationHistory>(
            connection, @"
SELECT id,bin_id AS BinId,actor_id AS ActorId,actor_name AS ActorName,operation,changed_at AS ChangedAt
FROM physical_audit_location_history WHERE operation='close_zero_deactivate' AND entity_id=@locationId;",
            new { locationId }));
        Assert.NotNull(evidence);
        Assert.Equal(TestData.Owner.Id, evidence.ActorId);
        Assert.False(string.IsNullOrWhiteSpace(evidence.ChangedAt));
        Assert.Equal(0d, test.Database.Read(connection => test.Database.QuerySingle<double>(connection,
            "SELECT qty_base FROM batches WHERE id=@id;", new { id = batchId })));

        Assert.True(products.SetProductActive(TestData.Owner, productId, true).Ok);
        Assert.Equal(0, ScalarInt(test, "SELECT active FROM physical_audit_locations WHERE id=@id;",
            new { id = locationId }));
        Assert.Empty(products.GetLocationLines(TestData.Owner, productId).Value!);
    }

    [Fact]
    public void Close_RefusesAnyCurrentNonzeroAssignment_AndExplicitUnassignKeepsEvidence()
    {
        using var test = new TestDatabase();
        var products = Products(test);
        var audit = Audit(test);
        var productId = TestData.AddProduct(test, batchQty: 5, name: "Lifecycle nonzero product");
        var layout = Layout(test);
        var batchId = BatchId(test, productId);
        Assign(products, productId, layout.CabinetId, layout.FirstBinId, batchId, 2);
        var locationId = ScalarInt(test, "SELECT id FROM physical_audit_locations WHERE batch_id=@batchId;",
            new { batchId });

        var refused = products.SetProductActive(TestData.Owner, productId, false);
        Assert.False(refused.Ok);
        Assert.Contains("stock", refused.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, ScalarInt(test, "SELECT active FROM products WHERE id=@id;", new { id = productId }));
        Assert.Equal(1, ScalarInt(test, "SELECT active FROM physical_audit_locations WHERE id=@id;",
            new { id = locationId }));
        Assert.False(audit.SetBinActive(TestData.Owner, layout.FirstBinId, false).Ok);
        Assert.False(audit.SetCabinetActive(TestData.Owner, layout.CabinetId, false).Ok);
        Assert.Equal(5d, test.Database.Read(connection => test.Database.QuerySingle<double>(connection,
            "SELECT qty_base FROM batches WHERE id=@id;", new { id = batchId })));

        var unassign = new LocationManagementService(test.Database, test.Audit, test.Log).Execute(TestData.Owner,
            new ManualUnassignInput
            {
                Reason = "Lifecycle regression explicit unassign",
                Confirm = true,
                Lines = new List<ManualUnassignLineInput>
                {
                    new() { LocationId = locationId, QuantityBase = 2, ExpectedQtyBase = 2 }
                }
            });
        Assert.True(unassign.Ok, unassign.Error);
        Assert.Equal(0, ScalarInt(test, "SELECT active FROM physical_audit_locations WHERE id=@id;",
            new { id = locationId }));
        Assert.Equal(2d, test.Database.Read(connection => test.Database.QuerySingle<double>(connection,
            "SELECT assigned_qty_base FROM physical_audit_locations WHERE id=@id;", new { id = locationId })));

        // The old positive quantity is inactive evidence, not a current assignment. It must not
        // make the now-empty bin or cabinet permanently impossible to close.
        Assert.True(audit.SetBinActive(TestData.Owner, layout.FirstBinId, false).Ok);
        Assert.True(audit.SetCabinetActive(TestData.Owner, layout.CabinetId, false).Ok);
        Assert.Equal(5d, test.Database.Read(connection => test.Database.QuerySingle<double>(connection,
            "SELECT qty_base FROM batches WHERE id=@id;", new { id = batchId })));
    }

    [Fact]
    public void CabinetReopen_RestoresOnlyCabinetCausedBins_AndNeverAssignments()
    {
        using var test = new TestDatabase();
        var products = Products(test);
        var audit = Audit(test);
        var productId = TestData.AddProduct(test, batchQty: 0, name: "Lifecycle cabinet product");
        var layout = Layout(test);
        var batchId = BatchId(test, productId);
        Assign(products, productId, layout.CabinetId, layout.SecondBinId, batchId, 0);
        var secondLocationId = ScalarInt(test, "SELECT id FROM physical_audit_locations WHERE batch_id=@batchId;",
            new { batchId });

        Assert.True(audit.SetBinActive(TestData.Owner, layout.FirstBinId, false).Ok);
        Assert.Equal("bin", test.Database.Read(connection => test.Database.QuerySingle<string>(connection,
            "SELECT close_reason FROM physical_audit_bins WHERE id=@id;", new { id = layout.FirstBinId })));
        Assert.True(audit.SetCabinetActive(TestData.Owner, layout.CabinetId, false).Ok);
        Assert.Equal(0, ScalarInt(test, "SELECT active FROM physical_audit_bins WHERE id=@id;",
            new { id = layout.SecondBinId }));
        Assert.Equal("cabinet", test.Database.Read(connection => test.Database.QuerySingle<string>(connection,
            "SELECT close_reason FROM physical_audit_bins WHERE id=@id;", new { id = layout.SecondBinId })));
        Assert.Equal(0, ScalarInt(test, "SELECT active FROM physical_audit_locations WHERE id=@id;",
            new { id = secondLocationId }));

        Assert.True(audit.SetCabinetActive(TestData.Owner, layout.CabinetId, true).Ok);
        Assert.Equal(1, ScalarInt(test, "SELECT active FROM physical_audit_bins WHERE id=@id;",
            new { id = layout.SecondBinId }));
        Assert.Equal(0, ScalarInt(test, "SELECT active FROM physical_audit_bins WHERE id=@id;",
            new { id = layout.FirstBinId }));
        Assert.Equal("bin", test.Database.Read(connection => test.Database.QuerySingle<string>(connection,
            "SELECT close_reason FROM physical_audit_bins WHERE id=@id;", new { id = layout.FirstBinId })));
        Assert.Equal(0, ScalarInt(test, "SELECT active FROM physical_audit_locations WHERE id=@id;",
            new { id = secondLocationId }));
        Assert.Empty(products.GetLocationLines(TestData.Owner, productId).Value!);

        var board = audit.LoadBoard(TestData.Owner).Value!;
        var cabinet = board.Cabinets.Single(item => item.Id == layout.CabinetId);
        Assert.DoesNotContain(cabinet.Bins, item => item.Id == layout.FirstBinId);
        Assert.Contains(cabinet.Bins, item => item.Id == layout.SecondBinId);
        var recovery = audit.BinStockDetail(TestData.Owner, layout.FirstBinId).Value!;
        Assert.False(recovery.Bin.Active);
        Assert.True(recovery.IsReadOnly);
        Assert.False(recovery.CanManageStock);
        Assert.True(recovery.CanChangeBinState);

        Assert.True(audit.SetBinActive(TestData.Owner, layout.FirstBinId, true).Ok);
        Assert.Equal(0, ScalarInt(test, "SELECT active FROM physical_audit_locations WHERE id=@id;",
            new { id = secondLocationId }));
        Assert.Empty(products.GetLocationLines(TestData.Owner, productId).Value!);
    }

    [Fact]
    public void ProductClose_LeavesUnassignedStockAndTotalUntouched()
    {
        using var test = new TestDatabase();
        var products = Products(test);
        var productId = TestData.AddProduct(test, batchQty: 5, name: "Lifecycle unassigned product");
        var batchId = BatchId(test, productId);

        var closed = products.SetProductActive(TestData.Owner, productId, false);

        Assert.True(closed.Ok, closed.Error);
        Assert.Equal(0, ScalarInt(test, "SELECT active FROM products WHERE id=@id;", new { id = productId }));
        Assert.Equal(5d, test.Database.Read(connection => test.Database.QuerySingle<double>(connection,
            "SELECT qty_base FROM batches WHERE id=@id;", new { id = batchId })));
        Assert.Empty(products.GetLocationLines(TestData.Owner, productId).Value!);
        Assert.True(products.SetProductActive(TestData.Owner, productId, true).Ok);
        Assert.Equal(5d, test.Database.Read(connection => test.Database.QuerySingle<double>(connection,
            "SELECT qty_base FROM batches WHERE id=@id;", new { id = batchId })));
    }

    [Fact]
    public void Close_RefusesNegativeLegacyAssignment_WithoutChangingState()
    {
        using var test = new TestDatabase();
        var products = Products(test);
        var audit = Audit(test);
        var productId = TestData.AddProduct(test, batchQty: 5, name: "Lifecycle negative product");
        var layout = Layout(test);
        var batchId = BatchId(test, productId);

        // Current writes reject negative assignments. Simulate an invalid legacy row only in this
        // disposable database so the close guard, rather than the write trigger, is what is proved.
        test.Database.Tx(connection =>
        {
            test.Database.Execute(connection, "PRAGMA ignore_check_constraints=ON;");
            test.Database.Execute(connection, "DROP TRIGGER trg_part1_assignment_before_insert;");
            test.Database.Execute(connection, "DROP TRIGGER trg_part1_assignment_before_update;");
            test.Database.Execute(connection, @"
INSERT INTO physical_audit_locations(bin_id,batch_id,book_qty_base,assigned_qty_base,active)
VALUES(@binId,@batchId,-2,-2,1);", new { binId = layout.FirstBinId, batchId });
            test.Database.Execute(connection, "PRAGMA ignore_check_constraints=OFF;");
        });
        var locationId = ScalarInt(test, "SELECT id FROM physical_audit_locations WHERE batch_id=@batchId;",
            new { batchId });

        var productClose = products.SetProductActive(TestData.Owner, productId, false);
        var batchClose = products.SetBatchActive(TestData.Owner, batchId, false);
        var binClose = audit.SetBinActive(TestData.Owner, layout.FirstBinId, false);
        var cabinetClose = audit.SetCabinetActive(TestData.Owner, layout.CabinetId, false);

        foreach (var result in new[] { productClose, batchClose, binClose, cabinetClose })
        {
            Assert.False(result.Ok);
            Assert.Contains("zero", result.Error, StringComparison.OrdinalIgnoreCase);
        }
        Assert.Equal(1, ScalarInt(test, "SELECT active FROM products WHERE id=@id;", new { id = productId }));
        Assert.Equal(1, ScalarInt(test, "SELECT active FROM batches WHERE id=@id;", new { id = batchId }));
        Assert.Equal(1, ScalarInt(test, "SELECT active FROM physical_audit_bins WHERE id=@id;",
            new { id = layout.FirstBinId }));
        Assert.Equal(1, ScalarInt(test, "SELECT active FROM physical_audit_cabinets WHERE id=@id;",
            new { id = layout.CabinetId }));
        Assert.Equal(1, ScalarInt(test, "SELECT active FROM physical_audit_locations WHERE id=@id;",
            new { id = locationId }));
        Assert.Equal(5d, test.Database.Read(connection => test.Database.QuerySingle<double>(connection,
            "SELECT qty_base FROM batches WHERE id=@id;", new { id = batchId })));
    }

    [Fact]
    public void ClosedBinRecovery_RequiresParent_AndKeepsIndependentClosure()
    {
        using var test = new TestDatabase();
        var audit = Audit(test);
        var layout = Layout(test);

        Assert.True(audit.SetBinActive(TestData.Owner, layout.FirstBinId, false).Ok);
        Assert.True(audit.SetCabinetActive(TestData.Owner, layout.CabinetId, false).Ok);

        var blocked = audit.SetBinActive(TestData.Owner, layout.FirstBinId, true);
        Assert.False(blocked.Ok);
        Assert.Contains("parent", blocked.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, ScalarInt(test, "SELECT active FROM physical_audit_bins WHERE id=@id;",
            new { id = layout.FirstBinId }));
        var recoveryRows = audit.ClosedBinRecovery(TestData.Owner);
        Assert.True(recoveryRows.Ok, recoveryRows.Error);
        Assert.Equal(2, recoveryRows.Value!.Count);
        var closedDetail = audit.BinStockDetail(TestData.Owner, layout.FirstBinId).Value!;
        Assert.True(closedDetail.IsReadOnly);
        Assert.False(closedDetail.CanManageStock);
        Assert.False(closedDetail.CanChangeBinState);

        Assert.True(audit.SetCabinetActive(TestData.Owner, layout.CabinetId, true).Ok);
        Assert.Equal(1, ScalarInt(test, "SELECT active FROM physical_audit_bins WHERE id=@id;",
            new { id = layout.SecondBinId }));
        Assert.Equal(0, ScalarInt(test, "SELECT active FROM physical_audit_bins WHERE id=@id;",
            new { id = layout.FirstBinId }));

        // A second explicit close while the cabinet is closed changes the reason to independent.
        // Reopening the cabinet must not guess that this bin should come back.
        Assert.True(audit.SetCabinetActive(TestData.Owner, layout.CabinetId, false).Ok);
        var cabinetCaused = audit.BinStockDetail(TestData.Owner, layout.SecondBinId).Value!;
        Assert.True(cabinetCaused.IsRecovery);
        Assert.True(cabinetCaused.CanKeepClosedIndependently);
        Assert.False(cabinetCaused.CanChangeBinState);
        Assert.True(audit.SetBinActive(TestData.Owner, layout.SecondBinId, false).Ok);
        Assert.Equal("bin", test.Database.Read(connection => test.Database.QuerySingle<string>(connection,
            "SELECT close_reason FROM physical_audit_bins WHERE id=@id;", new { id = layout.SecondBinId })));
        Assert.True(audit.SetCabinetActive(TestData.Owner, layout.CabinetId, true).Ok);
        Assert.Equal(0, ScalarInt(test, "SELECT active FROM physical_audit_bins WHERE id=@id;",
            new { id = layout.SecondBinId }));
        Assert.Equal(0, ScalarInt(test, "SELECT active FROM physical_audit_bins WHERE id=@id;",
            new { id = layout.FirstBinId }));
        Assert.Equal(2, audit.ClosedBinRecovery(TestData.Owner).Value!.Count);

        Assert.True(audit.SetBinActive(TestData.Owner, layout.SecondBinId, true).Ok);
        Assert.Equal(0, ScalarInt(test, "SELECT active FROM physical_audit_bins WHERE id=@id;",
            new { id = layout.FirstBinId }));
        Assert.True(audit.SetBinActive(TestData.Owner, layout.FirstBinId, true).Ok);
    }

    [Fact]
    public void ClosedBinCoordinateWriteIsRefused_AndRunSnapshotSkipsIt()
    {
        using var test = new TestDatabase();
        var audit = Audit(test);
        var layout = Layout(test);
        Assert.True(audit.SetBinActive(TestData.Owner, layout.FirstBinId, false).Ok);

        var prepared = audit.EnsureBin(TestData.Owner, layout.CabinetId, 1, 1);
        Assert.False(prepared.Ok);
        Assert.Contains("closed", prepared.Error, StringComparison.OrdinalIgnoreCase);
        var saved = audit.SaveBinStock(TestData.Owner, new PhysicalAuditBinStockInput
        {
            BinId = 0,
            CabinetId = layout.CabinetId,
            RowNumber = 1,
            ColumnNumber = 1,
            Quantities = new List<PhysicalAuditBinQuantityInput>()
        });
        Assert.False(saved.Ok);
        Assert.Contains("closed", saved.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, ScalarInt(test, "SELECT active FROM physical_audit_bins WHERE id=@id;",
            new { id = layout.FirstBinId }));

        // A new current audit must not try to materialize or reopen the closed cell.
        var run = audit.StartRun(TestData.Owner, new PhysicalAuditRunInput { RunDate = "2026-12-18" });
        Assert.True(run.Ok, run.Error);
        Assert.Equal(0, ScalarInt(test,
            "SELECT COUNT(*) FROM physical_audit_run_bins WHERE run_id=@runId AND bin_id=@binId;",
            new { runId = run.Value!.Id, binId = layout.FirstBinId }));
    }

    [Fact]
    public void ClosedBinRecovery_ProjectsRetainedRowsAsReadOnlyEvidence()
    {
        using var test = new TestDatabase();
        var products = Products(test);
        var audit = Audit(test);
        var productId = TestData.AddProduct(test, batchQty: 5, name: "Lifecycle recovery product");
        var layout = Layout(test);
        var batchId = BatchId(test, productId);
        Assign(products, productId, layout.CabinetId, layout.FirstBinId, batchId, 2);
        var locationId = ScalarInt(test, "SELECT id FROM physical_audit_locations WHERE batch_id=@batchId;",
            new { batchId });
        var unassign = new LocationManagementService(test.Database, test.Audit, test.Log).Execute(TestData.Owner,
            new ManualUnassignInput
            {
                Reason = "Retain synthetic recovery evidence",
                Confirm = true,
                Lines = new List<ManualUnassignLineInput>
                {
                    new() { LocationId = locationId, QuantityBase = 2, ExpectedQtyBase = 2 }
                }
            });
        Assert.True(unassign.Ok, unassign.Error);
        Assert.True(audit.SetBinActive(TestData.Owner, layout.FirstBinId, false).Ok);
        var board = audit.LoadBoard(TestData.Owner);
        Assert.True(board.Ok, board.Error);
        Assert.DoesNotContain(board.Value!.AllBins, bin => bin.Id == layout.FirstBinId);

        var detail = audit.BinStockDetail(TestData.Owner, layout.FirstBinId);
        Assert.True(detail.Ok, detail.Error);
        var recovery = detail.Value!;
        Assert.True(recovery.IsRecovery);
        Assert.True(recovery.IsReadOnly);
        Assert.False(recovery.CanManageStock);
        var item = Assert.Single(recovery.Items);
        Assert.Equal(locationId, item.LocationId);
        Assert.Equal(2d, item.AssignedQtyBase);
        Assert.Single(recovery.Bin.Items);
        Assert.True(recovery.History.Any(row => row.Operation == "bin_closed"));
        Assert.Equal(0, ScalarInt(test, "SELECT active FROM physical_audit_locations WHERE id=@id;",
            new { id = locationId }));
        Assert.Equal(2d, test.Database.Read(connection => test.Database.QuerySingle<double>(connection,
            "SELECT assigned_qty_base FROM physical_audit_locations WHERE id=@id;", new { id = locationId })));
        Assert.Equal(5d, test.Database.Read(connection => test.Database.QuerySingle<double>(connection,
            "SELECT qty_base FROM batches WHERE id=@id;", new { id = batchId })));
        Assert.Empty(products.GetLocationLines(TestData.Owner, productId).Value!);
    }

    [Fact]
    public void LegacyAndLifecycleClose_AreOwnerOnly()
    {
        using var test = new TestDatabase();
        var products = Products(test);
        var manager = TestData.AddUser(test, "manager");
        var legacyId = TestData.AddProduct(test, batchQty: 0, name: "Legacy manager close");
        var legacy = products.Deactivate(manager, legacyId);
        Assert.False(legacy.Ok, legacy.Error);
        Assert.Contains("owner", legacy.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, ScalarInt(test, "SELECT active FROM products WHERE id=@id;", new { id = legacyId }));
        Assert.False(products.SetProductActive(manager, legacyId, true).Ok);

        var lifecycleId = TestData.AddProduct(test, batchQty: 0, name: "Owner lifecycle close");
        var denied = products.SetProductActive(manager, lifecycleId, false);
        Assert.False(denied.Ok);
        Assert.Contains("owner", denied.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, ScalarInt(test, "SELECT active FROM products WHERE id=@id;", new { id = lifecycleId }));
        Assert.True(products.SetProductActive(TestData.Owner, lifecycleId, false).Ok);
        Assert.Equal(0, ScalarInt(test, "SELECT active FROM products WHERE id=@id;", new { id = lifecycleId }));
        var managerReopen = products.SetProductActive(manager, lifecycleId, true);
        Assert.False(managerReopen.Ok);
        Assert.Contains("owner", managerReopen.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, ScalarInt(test, "SELECT active FROM products WHERE id=@id;", new { id = lifecycleId }));
        Assert.True(products.SetProductActive(TestData.Owner, lifecycleId, true).Ok);
        Assert.Equal(1, ScalarInt(test, "SELECT active FROM products WHERE id=@id;", new { id = lifecycleId }));
        Assert.True(products.Deactivate(TestData.Owner, legacyId).Ok);
        Assert.Equal(0, ScalarInt(test, "SELECT active FROM products WHERE id=@id;", new { id = legacyId }));
    }

    [Fact]
    public void ClosedProductBlocksOrdinaryEdit_AndBatchReopenRequiresProduct()
    {
        using var test = new TestDatabase();
        var products = Products(test);
        var productId = TestData.AddProduct(test, batchQty: 5, name: "Lifecycle parent product");
        var batchId = BatchId(test, productId);

        Assert.True(products.SetBatchActive(TestData.Owner, batchId, false).Ok);
        Assert.True(products.SetProductActive(TestData.Owner, productId, false).Ok);

        // The closed row has exactly one owner editor route: read enough to offer Open Product,
        // while ordinary field/location writes and a direct Active patch remain forbidden.
        var ownerRead = products.Get(TestData.Owner, productId);
        Assert.True(ownerRead.Ok, ownerRead.Error);
        Assert.NotNull(ownerRead.Value!.EditVersion);
        var ownerForm = products.LoadEditForm(TestData.Owner, productId);
        Assert.True(ownerForm.Ok, ownerForm.Error);
        Assert.False(ownerForm.Value!.Record.Active);
        Assert.True(products.CheckEditorAccess(TestData.Owner, productId).Ok);
        var manager = TestData.AddUser(test, "manager");
        Assert.False(products.CheckEditorAccess(manager, productId).Ok);

        var edit = products.Update(TestData.Owner, productId, new ProductPatch { Name = "Must not edit" });
        Assert.False(edit.Ok);
        Assert.Contains("closed", edit.Error, StringComparison.OrdinalIgnoreCase);
        var directReopen = products.Update(TestData.Owner, productId, new ProductPatch { Active = true });
        Assert.False(directReopen.Ok);
        Assert.Contains("reopen", directReopen.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Lifecycle parent product", test.Database.Read(connection =>
            test.Database.QuerySingle<string>(connection, "SELECT name FROM products WHERE id=@id;",
                new { id = productId })));

        var reopenBatch = products.SetBatchActive(TestData.Owner, batchId, true);
        Assert.False(reopenBatch.Ok);
        Assert.Contains("product", reopenBatch.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, ScalarInt(test, "SELECT active FROM batches WHERE id=@id;", new { id = batchId }));

        Assert.True(products.SetProductActive(TestData.Owner, productId, true).Ok);
        Assert.True(products.SetBatchActive(TestData.Owner, batchId, true).Ok);
        Assert.Equal(1, ScalarInt(test, "SELECT active FROM batches WHERE id=@id;", new { id = batchId }));
    }
}
