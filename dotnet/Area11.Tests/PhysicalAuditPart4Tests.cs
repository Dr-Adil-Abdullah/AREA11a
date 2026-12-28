using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>Part 4 Transfer and Adjustment regressions on disposable synthetic databases only.</summary>
public sealed class PhysicalAuditPart4Tests
{
    private static PhysicalAuditService Service(TestDatabase test) =>
        new(test.Database, test.Audit, test.Settings,
            new PermissionService(test.Database, test.Log, test.Audit), test.Log);

    private static int BatchId(TestDatabase test, int productId) => test.Database.Read(connection =>
        test.Database.QuerySingle<int>(connection, "SELECT id FROM batches WHERE product_id=@productId;",
            new { productId }));

    private static PhysicalAuditBin Bin(PhysicalAuditBoard board, int cabinetId, int row, int column) =>
        board.Cabinets.Single(cabinet => cabinet.Id == cabinetId).Bins.Single(bin =>
            bin.RowNumber == row && bin.ColumnNumber == column);

    private static PhysicalAuditBin EnsureBin(PhysicalAuditService service, int cabinetId, int row, int column)
    {
        var result = service.EnsureBin(TestData.Owner, cabinetId, row, column);
        Assert.True(result.Ok, result.Error);
        return Bin(service.LoadBoard(TestData.Owner).Value!, cabinetId, row, column);
    }

    private static PhysicalAuditBinQuantityInput Quantity(int batchId, double quantity) =>
        new() { BatchId = batchId, QuantityBase = quantity };

    private static void Assign(PhysicalAuditService service, PhysicalAuditBin bin,
        params PhysicalAuditBinQuantityInput[] quantities)
    {
        var result = service.SaveBinStock(TestData.Owner, new PhysicalAuditBinStockInput
        {
            BinId = bin.Id, Quantities = quantities
        });
        Assert.True(result.Ok, result.Error);
    }

    private static PhysicalAuditTransferInput Transfer(int sourceId, int destinationId,
        params PhysicalAuditTransferLineInput[] lines) => new()
    {
        SourceBinId = sourceId, DestinationBinId = destinationId, Lines = lines,
        Reason = "Synthetic bin transfer", DocumentReference = "PART4-TEST"
    };

    private static PhysicalAuditTransferLineInput Line(int batchId, double quantity) =>
        new() { BatchId = batchId, QuantityBase = quantity };

    private static PhysicalAuditAdjustmentInput Adjustment(int binId, int batchId, double oldQuantity,
        double recounted, string reason = "Synthetic recount difference") => new()
    {
        BinId = binId, BatchId = batchId, ExpectedOldQuantityBase = oldQuantity,
        RecountedQuantityBase = recounted, ExpectedDifferenceBase = recounted - oldQuantity, Reason = reason
    };

    private static double Scalar(TestDatabase test, string sql, object parameters) => test.Database.Read(connection =>
        Convert.ToDouble(test.Database.Scalar(connection, sql, parameters)));

    private static long Count(TestDatabase test, string sql, object? parameters = null) => test.Database.Read(connection =>
        Convert.ToInt64(test.Database.Scalar(connection, sql, parameters)));

    private static (int CabinetId, PhysicalAuditBin Source, PhysicalAuditBin Destination) TwoBins(
        PhysicalAuditService service, string name = "Part4 cabinet")
    {
        Assert.True(service.CreateCabinet(TestData.Owner, name, 1, 2).Ok);
        var cabinetId = service.Layout(TestData.Owner).Value!.Single().Id;
        return (cabinetId, EnsureBin(service, cabinetId, 1, 1), EnsureBin(service, cabinetId, 1, 2));
    }

    [Fact]
    public void Transfer_MultipleBatchesPreviewMergeAndPreserveTotalAndUnassignedWithHistory()
    {
        using var test = new TestDatabase();
        var service = Service(test);
        var productA = TestData.AddProduct(test, batchQty: 20, name: "Part4 A");
        var productB = TestData.AddProduct(test, batchQty: 10, name: "Part4 B");
        var batchA = BatchId(test, productA);
        var batchB = BatchId(test, productB);
        var (cabinetId, source, destination) = TwoBins(service);
        Assign(service, source, Quantity(batchA, 12), Quantity(batchB, 4));
        Assign(service, destination, Quantity(batchA, 3));
        var beforeLocations = Count(test, "SELECT COUNT(1) FROM physical_audit_locations;");
        var beforeHistory = Count(test, "SELECT COUNT(1) FROM physical_audit_location_history;");
        var input = Transfer(source.Id, destination.Id, Line(batchA, 5), Line(batchB, 4));

        var preview = service.PreviewTransfer(TestData.Owner, input);
        Assert.True(preview.Ok, preview.Error);
        Assert.Equal(2, preview.Value!.Lines.Count);
        var lineA = preview.Value.Lines.Single(line => line.BatchId == batchA);
        Assert.Equal(12d, lineA.SourceQuantityBefore);
        Assert.Equal(7d, lineA.SourceQuantityAfter);
        Assert.Equal(3d, lineA.DestinationQuantityBefore);
        Assert.Equal(8d, lineA.DestinationQuantityAfter);
        Assert.True(preview.Value.TotalStockUnchanged);
        Assert.True(preview.Value.UnassignedUnchanged);
        Assert.Equal(beforeLocations, Count(test, "SELECT COUNT(1) FROM physical_audit_locations;"));
        Assert.Equal(beforeHistory, Count(test, "SELECT COUNT(1) FROM physical_audit_location_history;"));

        var saved = service.TransferStock(TestData.Owner, input);
        Assert.True(saved.Ok, saved.Error);
        Assert.Equal(20d, Scalar(test, "SELECT qty_base FROM batches WHERE id=@id;", new { id = batchA }));
        Assert.Equal(10d, Scalar(test, "SELECT qty_base FROM batches WHERE id=@id;", new { id = batchB }));
        Assert.Equal(5d, Scalar(test, @"SELECT b.qty_base-COALESCE(SUM(l.assigned_qty_base),0)
FROM batches b LEFT JOIN physical_audit_locations l ON l.batch_id=b.id AND l.active=1
WHERE b.id=@id GROUP BY b.id;", new { id = batchA }));
        Assert.Equal(6d, Scalar(test, @"SELECT b.qty_base-COALESCE(SUM(l.assigned_qty_base),0)
FROM batches b LEFT JOIN physical_audit_locations l ON l.batch_id=b.id AND l.active=1
WHERE b.id=@id GROUP BY b.id;", new { id = batchB }));
        Assert.Equal(7d, Scalar(test, @"SELECT assigned_qty_base FROM physical_audit_locations
WHERE bin_id=@bin AND batch_id=@batch AND active=1;", new { bin = source.Id, batch = batchA }));
        Assert.Equal(8d, Scalar(test, @"SELECT assigned_qty_base FROM physical_audit_locations
WHERE bin_id=@bin AND batch_id=@batch AND active=1;", new { bin = destination.Id, batch = batchA }));
        Assert.Equal(4d, Scalar(test, @"SELECT assigned_qty_base FROM physical_audit_locations
WHERE bin_id=@bin AND batch_id=@batch AND active=1;", new { bin = destination.Id, batch = batchB }));
        Assert.Equal(0L, Count(test, @"SELECT COUNT(1) FROM physical_audit_locations
WHERE bin_id=@bin AND batch_id=@batch AND active=1;", new { bin = source.Id, batch = batchB }));

        var sourceHistory = service.LocationHistory(TestData.Owner, source.Id).Value!;
        var destinationHistory = service.LocationHistory(TestData.Owner, destination.Id).Value!;
        var outgoing = sourceHistory.Single(row => row.Operation == "transfer_out" && row.BatchId == batchA);
        var incoming = destinationHistory.Single(row => row.Operation == "transfer_in" && row.BatchId == batchA);
        Assert.Equal(-5d, outgoing.QuantityBase);
        Assert.Equal(5d, incoming.QuantityBase);
        Assert.Equal(source.Id, outgoing.SourceBinId);
        Assert.Equal(destination.Id, outgoing.DestinationBinId);
        Assert.Equal(source.Id, incoming.SourceBinId);
        Assert.Equal(destination.Id, incoming.DestinationBinId);
        Assert.Equal(TestData.Owner.Id, outgoing.ActorId);
        Assert.True(outgoing.ChangedAt.Length > 0);
        Assert.Contains(source.FullLabel, outgoing.SourceLabel);
        Assert.Contains(destination.FullLabel, outgoing.DestinationLabel);
        Assert.Contains("Synthetic bin transfer", outgoing.Reason);
        Assert.Contains("PART4-TEST", outgoing.DocumentReference);
        Assert.Contains(sourceHistory, row => row.Operation == "transfer_out" && row.BatchId == batchB
            && row.QuantityBase == -4);
    }

    [Fact]
    public void Transfer_RejectsSameBinOverQuantityAndClosedDestinationWithoutWrites()
    {
        using var test = new TestDatabase();
        var service = Service(test);
        var productId = TestData.AddProduct(test, batchQty: 10, name: "Part4 rejection");
        var batchId = BatchId(test, productId);
        var (cabinetId, source, destination) = TwoBins(service);
        Assert.True(service.CreateCabinet(TestData.Owner, "Part4 closed cabinet", 1, 1).Ok);
        var closedCabinetId = service.Layout(TestData.Owner).Value!.Single(cabinet => cabinet.Name != "Part4 cabinet").Id;
        var closed = EnsureBin(service, closedCabinetId, 1, 1);
        Assign(service, source, Quantity(batchId, 5));
        var before = Count(test, "SELECT COUNT(1) FROM physical_audit_location_history;");

        var same = service.TransferStock(TestData.Owner, Transfer(source.Id, source.Id, Line(batchId, 1)));
        Assert.False(same.Ok);
        Assert.Contains("different bins", same.Error, StringComparison.OrdinalIgnoreCase);
        var over = service.TransferStock(TestData.Owner, Transfer(source.Id, destination.Id, Line(batchId, 6)));
        Assert.False(over.Ok);
        Assert.Contains("exceeds", over.Error, StringComparison.OrdinalIgnoreCase);
        test.Database.Tx(connection => test.Database.Execute(connection,
            "UPDATE physical_audit_cabinets SET active=0 WHERE id=@id;", new { id = closedCabinetId }));
        var closedResult = service.TransferStock(TestData.Owner, Transfer(source.Id, closed.Id, Line(batchId, 1)));
        Assert.False(closedResult.Ok);
        Assert.Contains("not active", closedResult.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(5d, Scalar(test, @"SELECT assigned_qty_base FROM physical_audit_locations
WHERE bin_id=@bin AND batch_id=@batch AND active=1;", new { bin = source.Id, batch = batchId }));
        Assert.Equal(10d, Scalar(test, "SELECT qty_base FROM batches WHERE id=@id;", new { id = batchId }));
        Assert.Equal(before, Count(test, "SELECT COUNT(1) FROM physical_audit_location_history;"));
    }

    [Fact]
    public void Adjustment_RecountOnlyDoesNotChangeStockAndSaveMovesBinAndTotalAtomically()
    {
        using var test = new TestDatabase();
        var service = Service(test);
        var productId = TestData.AddProduct(test, batchQty: 10, name: "Part4 adjustment");
        var batchId = BatchId(test, productId);
        var (_, bin, other) = TwoBins(service);
        Assign(service, bin, Quantity(batchId, 6));
        Assign(service, other, Quantity(batchId, 2));
        var movementsBefore = Count(test, "SELECT COUNT(1) FROM stock_movements;");

        var recount = service.SaveRecount(TestData.Owner, bin.Id, batchId, 4);
        Assert.True(recount.Ok, recount.Error);
        Assert.Equal(6d, Scalar(test, @"SELECT assigned_qty_base FROM physical_audit_locations
WHERE bin_id=@bin AND batch_id=@batch AND active=1;", new { bin = bin.Id, batch = batchId }));
        Assert.Equal(10d, Scalar(test, "SELECT qty_base FROM batches WHERE id=@id;", new { id = batchId }));
        Assert.Equal(4d, Scalar(test, @"SELECT counted_qty_base FROM physical_audit_locations
WHERE bin_id=@bin AND batch_id=@batch;", new { bin = bin.Id, batch = batchId }));
        Assert.Equal(movementsBefore, Count(test, "SELECT COUNT(1) FROM stock_movements;"));
        Assert.Equal(0L, Count(test, "SELECT COUNT(1) FROM physical_audit_adjustments;"));

        var preview = service.PreviewAdjustment(TestData.Owner, bin.Id, batchId, 4);
        Assert.True(preview.Ok, preview.Error);
        Assert.Equal(6d, preview.Value!.OldQuantityBase);
        Assert.Equal(4d, preview.Value.NewQuantityBase);
        Assert.Equal(-2d, preview.Value.DifferenceBase);
        Assert.Equal(8d, preview.Value.NewTotalStockBase);
        var saved = service.AdjustStock(TestData.Owner, Adjustment(bin.Id, batchId, 6, 4));
        Assert.True(saved.Ok, saved.Error);
        Assert.Equal(4d, Scalar(test, @"SELECT assigned_qty_base FROM physical_audit_locations
WHERE bin_id=@bin AND batch_id=@batch AND active=1;", new { bin = bin.Id, batch = batchId }));
        Assert.Equal(8d, Scalar(test, "SELECT qty_base FROM batches WHERE id=@id;", new { id = batchId }));
        Assert.Equal(2d, Scalar(test, @"SELECT b.qty_base-COALESCE(SUM(l.assigned_qty_base),0)
FROM batches b LEFT JOIN physical_audit_locations l ON l.batch_id=b.id AND l.active=1
WHERE b.id=@id GROUP BY b.id;", new { id = batchId }));
        var record = Assert.Single(service.AdjustmentRecords(TestData.Owner, bin.Id).Value!);
        Assert.Equal(TestData.Owner.Id, record.ActorId);
        Assert.Equal("Synthetic recount difference", record.Reason);
        Assert.Equal(6d, record.OldQuantityBase);
        Assert.Equal(4d, record.NewQuantityBase);
        Assert.True(record.ChangedAt.Length > 0);
        Assert.Contains(service.LocationHistory(TestData.Owner, bin.Id).Value!,
            row => row.Operation == "adjustment_decrease" && row.QuantityBase == -2);
    }

    [Fact]
    public void Adjustment_WorksInBothDirectionsWhenBatchIsFullyAssigned()
    {
        using var test = new TestDatabase();
        var service = Service(test);
        var productId = TestData.AddProduct(test, batchQty: 5, name: "Part4 directions");
        var batchId = BatchId(test, productId);
        var (_, bin, _) = TwoBins(service);
        Assign(service, bin, Quantity(batchId, 5));

        var increase = service.AdjustStock(TestData.Owner, Adjustment(bin.Id, batchId, 5, 7));
        Assert.True(increase.Ok, increase.Error);
        Assert.Equal(7d, Scalar(test, "SELECT qty_base FROM batches WHERE id=@id;", new { id = batchId }));
        Assert.Equal(7d, Scalar(test, @"SELECT assigned_qty_base FROM physical_audit_locations
WHERE bin_id=@bin AND batch_id=@batch AND active=1;", new { bin = bin.Id, batch = batchId }));
        var decrease = service.AdjustStock(TestData.Owner, Adjustment(bin.Id, batchId, 7, 3));
        Assert.True(decrease.Ok, decrease.Error);
        Assert.Equal(3d, Scalar(test, "SELECT qty_base FROM batches WHERE id=@id;", new { id = batchId }));
        Assert.Equal(3d, Scalar(test, @"SELECT assigned_qty_base FROM physical_audit_locations
WHERE bin_id=@bin AND batch_id=@batch AND active=1;", new { bin = bin.Id, batch = batchId }));
        Assert.Equal(0d, Scalar(test, @"SELECT b.qty_base-COALESCE(SUM(l.assigned_qty_base),0)
FROM batches b LEFT JOIN physical_audit_locations l ON l.batch_id=b.id AND l.active=1
WHERE b.id=@id GROUP BY b.id;", new { id = batchId }));
        Assert.Equal(2L, Count(test, "SELECT COUNT(1) FROM physical_audit_adjustments;"));
    }

    [Fact]
    public void Adjustment_RequiresOwnerReasonBatchAndPreventsDuplicateAndNegativeStock()
    {
        using var test = new TestDatabase();
        var service = Service(test);
        var productId = TestData.AddProduct(test, batchQty: 5, name: "Part4 guards");
        var batchId = BatchId(test, productId);
        var (_, bin, _) = TwoBins(service);
        Assign(service, bin, Quantity(batchId, 5));
        var manager = TestData.AddUser(test, "manager");

        var notOwner = service.AdjustStock(manager, Adjustment(bin.Id, batchId, 5, 3));
        Assert.False(notOwner.Ok);
        Assert.Contains("owner", notOwner.Error, StringComparison.OrdinalIgnoreCase);
        var noReason = service.AdjustStock(TestData.Owner, Adjustment(bin.Id, batchId, 5, 3, reason: " "));
        Assert.False(noReason.Ok);
        Assert.Contains("reason", noReason.Error, StringComparison.OrdinalIgnoreCase);
        var noBatch = service.AdjustStock(TestData.Owner, new PhysicalAuditAdjustmentInput
        {
            BinId = bin.Id, BatchId = 0, RecountedQuantityBase = 3, Reason = "missing batch"
        });
        Assert.False(noBatch.Ok);
        var negative = service.AdjustStock(TestData.Owner, Adjustment(bin.Id, batchId, 5, -1));
        Assert.False(negative.Ok);
        Assert.Equal(5d, Scalar(test, "SELECT qty_base FROM batches WHERE id=@id;", new { id = batchId }));

        var first = service.AdjustStock(TestData.Owner, Adjustment(bin.Id, batchId, 5, 3));
        Assert.True(first.Ok, first.Error);
        var duplicate = service.AdjustStock(TestData.Owner, Adjustment(bin.Id, batchId, 5, 3));
        Assert.False(duplicate.Ok);
        Assert.Equal(3d, Scalar(test, "SELECT qty_base FROM batches WHERE id=@id;", new { id = batchId }));
        Assert.Equal(1L, Count(test, "SELECT COUNT(1) FROM physical_audit_adjustments;"));
    }

    [Fact]
    public void Part4_OperationsAreBlockedDuringAnyOpenCabinetAudit()
    {
        using var test = new TestDatabase();
        var service = Service(test);
        var productId = TestData.AddProduct(test, batchQty: 10, name: "Part4 audit lock");
        var batchId = BatchId(test, productId);
        var (_, source, destination) = TwoBins(service);
        Assign(service, source, Quantity(batchId, 5));
        var beforeTotal = Scalar(test, "SELECT qty_base FROM batches WHERE id=@id;", new { id = batchId });
        var beforeAssigned = Scalar(test, @"SELECT assigned_qty_base FROM physical_audit_locations
WHERE bin_id=@bin AND batch_id=@batch AND active=1;", new { bin = source.Id, batch = batchId });
        var run = service.StartRun(TestData.Owner, new PhysicalAuditRunInput { RunDate = Clock.Today() });
        Assert.True(run.Ok, run.Error);
        var before = Count(test, "SELECT COUNT(1) FROM physical_audit_location_history;");

        var transfer = service.TransferStock(TestData.Owner, Transfer(source.Id, destination.Id, Line(batchId, 1)));
        Assert.False(transfer.Ok);
        Assert.Contains("complete or close", transfer.Error, StringComparison.OrdinalIgnoreCase);
        var transferPreview = service.PreviewTransfer(TestData.Owner, Transfer(source.Id, destination.Id, Line(batchId, 1)));
        Assert.False(transferPreview.Ok);
        var recount = service.SaveRecount(TestData.Owner, source.Id, batchId, 4);
        Assert.False(recount.Ok);
        Assert.Contains("complete or close", recount.Error, StringComparison.OrdinalIgnoreCase);
        var adjustment = service.AdjustStock(TestData.Owner, Adjustment(source.Id, batchId, 5, 4));
        Assert.False(adjustment.Ok);
        Assert.Contains("complete or close", adjustment.Error, StringComparison.OrdinalIgnoreCase);
        var adjustmentPreview = service.PreviewAdjustment(TestData.Owner, source.Id, batchId, 4);
        Assert.False(adjustmentPreview.Ok);
        Assert.Equal(beforeTotal, Scalar(test, "SELECT qty_base FROM batches WHERE id=@id;", new { id = batchId }));
        Assert.Equal(beforeAssigned, Scalar(test, @"SELECT assigned_qty_base FROM physical_audit_locations
WHERE bin_id=@bin AND batch_id=@batch AND active=1;", new { bin = source.Id, batch = batchId }));
        Assert.Equal(before, Count(test, "SELECT COUNT(1) FROM physical_audit_location_history;"));
        Assert.Equal(0L, Count(test, "SELECT COUNT(1) FROM physical_audit_adjustments;"));
        Assert.True(service.CompleteRun(TestData.Owner, run.Value!.Id).Ok);
    }
}
