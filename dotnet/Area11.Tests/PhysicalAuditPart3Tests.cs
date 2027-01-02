using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>Part 3 bin relocation regressions. Every row is synthetic and disposable.</summary>
public sealed class PhysicalAuditPart3Tests
{
    private static PhysicalAuditService Service(TestDatabase test) =>
        new(test.Database, test.Audit, test.Settings,
            new PermissionService(test.Database, test.Log, test.Audit), test.Log);

    private static PhysicalAuditBin Bin(PhysicalAuditBoard board, int cabinetId, int row, int column) =>
        board.Cabinets.Single(cabinet => cabinet.Id == cabinetId).Bins.Single(bin =>
            bin.RowNumber == row && bin.ColumnNumber == column);

    private static int BatchId(TestDatabase test, int productId) => test.Database.Read(connection =>
        test.Database.QuerySingle<int>(connection, "SELECT id FROM batches WHERE product_id=@productId;",
            new { productId }));

    private static PhysicalAuditBinQuantityInput Quantity(int batchId, double quantity, bool confirmExpired = false) =>
        new() { BatchId = batchId, QuantityBase = quantity, ConfirmExpired = confirmExpired };

    private static ServiceResult Save(PhysicalAuditService service, PhysicalAuditBin bin,
        params PhysicalAuditBinQuantityInput[] quantities) => service.SaveBinStock(TestData.Owner,
            new PhysicalAuditBinStockInput { BinId = bin.Id, Quantities = quantities });

    private static double Total(TestDatabase test, int batchId) => test.Database.Read(connection =>
        test.Database.QuerySingle<double>(connection, "SELECT qty_base FROM batches WHERE id=@id;", new { id = batchId }));

    [Fact]
    public void ProductSearch_ExcludesClosedRowsAndBatchOptionsShowPriceAndExpiryWarnings()
    {
        using var test = new TestDatabase();
        var service = Service(test);
        var activeProduct = TestData.AddProduct(test, retailPaisa: 30000, batchQty: 10, name: "Part3 active");
        var closedProduct = TestData.AddProduct(test, name: "Part3 closed product");
        var closedBatchProduct = TestData.AddProduct(test, name: "Part3 closed batch");
        var activeBatch = BatchId(test, activeProduct);
        var closedBatch = BatchId(test, closedBatchProduct);
        test.Database.Tx(connection =>
        {
            test.Database.Execute(connection, "UPDATE products SET active=0 WHERE id=@id;", new { id = closedProduct });
            test.Database.Execute(connection, "UPDATE batches SET active=0 WHERE id=@id;", new { id = closedBatch });
        });

        var choices = service.ProductChoices(TestData.Owner, "Part3").Value!;
        Assert.Contains(choices, row => row.ProductId == activeProduct);
        Assert.DoesNotContain(choices, row => row.ProductId == closedProduct);
        Assert.DoesNotContain(choices, row => row.ProductId == closedBatchProduct);

        var option = Assert.Single(service.BatchOptions(TestData.Owner, activeProduct).Value!);
        Assert.Equal(10d, option.TotalStockBase);
        Assert.Equal(10d, option.UnassignedQtyBase);
        Assert.Equal(30000L, option.RetailPaisa);
        test.Database.Tx(connection => test.Database.Execute(connection,
            "UPDATE batches SET expiry_date='2020-01-01',expiry_ym='2020-01' WHERE id=@id;", new { id = activeBatch }));
        option = Assert.Single(service.BatchOptions(TestData.Owner, activeProduct).Value!);
        Assert.True(option.IsExpired);
        Assert.Contains("EXPIRED", option.WarningText);

        var nearDate = DateTime.ParseExact(Clock.Today(), "yyyy-MM-dd",
            System.Globalization.CultureInfo.InvariantCulture).AddDays(1).ToString("yyyy-MM-dd");
        test.Database.Tx(connection => test.Database.Execute(connection,
            "UPDATE batches SET expiry_date=@date,expiry_ym=@ym WHERE id=@id;",
            new { date = nearDate, ym = nearDate[..7], id = activeBatch }));
        option = Assert.Single(service.BatchOptions(TestData.Owner, activeProduct).Value!);
        Assert.True(option.IsNearExpiry);
        Assert.False(option.IsExpired);
    }

    [Fact]
    public void SaveBinStock_MovesOnlyUnassignedSupportsMultipleBatchesAndRecordsSignedHistory()
    {
        using var test = new TestDatabase();
        var service = Service(test);
        var productA = TestData.AddProduct(test, batchQty: 10, name: "Part3 A");
        var productB = TestData.AddProduct(test, batchQty: 20, name: "Part3 B");
        var batchA = BatchId(test, productA);
        var batchB = BatchId(test, productB);
        Assert.True(service.CreateCabinet(TestData.Owner, "Part3 cabinet", 1, 2).Ok);
        var cabinetId = service.Layout(TestData.Owner).Value!.Single().Id;
        Assert.True(service.EnsureBin(TestData.Owner, cabinetId, 1, 1).Ok);
        Assert.True(service.EnsureBin(TestData.Owner, cabinetId, 1, 2).Ok);
        var board = service.LoadBoard(TestData.Owner).Value!;
        var first = Bin(board, cabinetId, 1, 1);
        var second = Bin(board, cabinetId, 1, 2);

        Assert.True(Save(service, first, Quantity(batchA, 4), Quantity(batchB, 3)).Ok);
        Assert.Equal(6d, service.BatchOptions(TestData.Owner, productA).Value!.Single().UnassignedQtyBase);
        Assert.Equal(17d, service.BatchOptions(TestData.Owner, productB).Value!.Single().UnassignedQtyBase);
        Assert.True(Save(service, first, Quantity(batchA, 6), Quantity(batchB, 1)).Ok);
        Assert.Equal(4d, service.BatchOptions(TestData.Owner, productA).Value!.Single().UnassignedQtyBase);
        Assert.Equal(19d, service.BatchOptions(TestData.Owner, productB).Value!.Single().UnassignedQtyBase);
        Assert.True(Save(service, second, Quantity(batchA, 2)).Ok);
        Assert.Equal(2d, service.BatchOptions(TestData.Owner, productA).Value!.Single().UnassignedQtyBase);

        var duplicate = service.SaveBinStock(TestData.Owner, new PhysicalAuditBinStockInput
        {
            BinId = first.Id, Quantities = new[] { Quantity(batchA, 1), Quantity(batchA, 2) }
        });
        Assert.False(duplicate.Ok);
        Assert.Contains("twice", duplicate.Error, StringComparison.OrdinalIgnoreCase);
        var over = Save(service, second, Quantity(batchA, 9));
        Assert.False(over.Ok);
        Assert.Contains("Unassigned", over.Error);
        Assert.Equal(10d, Total(test, batchA));
        Assert.Equal(20d, Total(test, batchB));

        Assert.True(Save(service, first, Quantity(batchA, 0), Quantity(batchB, 0)).Ok);
        Assert.Equal(8d, service.BatchOptions(TestData.Owner, productA).Value!.Single().UnassignedQtyBase);
        Assert.Equal(20d, service.BatchOptions(TestData.Owner, productB).Value!.Single().UnassignedQtyBase);
        Assert.Empty(service.LoadBoard(TestData.Owner).Value!.AllBins.Single(bin => bin.Id == first.Id).Items);
        var history = service.LocationHistory(TestData.Owner, first.Id).Value!;
        Assert.Contains(history, row => row.Operation == "assign" && row.BatchId == batchA && row.QuantityBase == 4);
        Assert.Contains(history, row => row.Operation == "quantity_increase" && row.BatchId == batchA && row.QuantityBase == 2);
        Assert.Contains(history, row => row.Operation == "remove" && row.BatchId == batchA && row.QuantityBase == -6);
        Assert.Contains(history, row => row.ActorId == TestData.Owner.Id && row.ChangedAt.Length > 0 && row.BinId == first.Id);
        Assert.Equal(10d, Total(test, batchA));
        Assert.Equal(20d, Total(test, batchB));
    }

    [Fact]
    public void ExpiredBatchRequiresConfirmationAndOpenAuditBlocksRemoval()
    {
        using var test = new TestDatabase();
        var service = Service(test);
        var productId = TestData.AddProduct(test, batchQty: 10, name: "Part3 expired");
        var batchId = BatchId(test, productId);
        test.Database.Tx(connection => test.Database.Execute(connection,
            "UPDATE batches SET expiry_date='2020-01-01',expiry_ym='2020-01' WHERE id=@id;", new { id = batchId }));
        Assert.True(service.CreateCabinet(TestData.Owner, "Expired cabinet", 1, 1).Ok);
        var cabinetId = service.Layout(TestData.Owner).Value!.Single().Id;
        Assert.True(service.EnsureBin(TestData.Owner, cabinetId, 1, 1).Ok);
        var bin = Bin(service.LoadBoard(TestData.Owner).Value!, cabinetId, 1, 1);

        var refused = Save(service, bin, Quantity(batchId, 2));
        Assert.False(refused.Ok);
        Assert.Contains("EXPIRED", refused.Error);
        Assert.Empty(service.LoadBoard(TestData.Owner).Value!.AllBins.Single(item => item.Id == bin.Id).Items);
        Assert.True(Save(service, bin, Quantity(batchId, 2, confirmExpired: true)).Ok);
        Assert.Equal(10d, Total(test, batchId));

        var run = service.StartRun(TestData.Owner, new PhysicalAuditRunInput { RunDate = Clock.Today() });
        Assert.True(run.Ok, run.Error);
        var removal = Save(service, bin, Quantity(batchId, 0));
        Assert.False(removal.Ok);
        Assert.Contains("complete or close", removal.Error, StringComparison.OrdinalIgnoreCase);
        Assert.True(service.CompleteRun(TestData.Owner, run.Value!.Id).Ok);
        var historical = service.BinStockDetail(TestData.Owner, bin.Id, runId: run.Value.Id).Value!;
        Assert.True(historical.IsReadOnly);
        Assert.False(historical.CanManageStock);
    }

    [Fact]
    public void TransientMapCell_IsSavedOnlyByExplicitSaveAndReloadsAtSameCoordinates()
    {
        using var test = new TestDatabase();
        var service = Service(test);
        var productId = TestData.AddProduct(test, batchQty: 5, name: "Part3 transient");
        var batchId = BatchId(test, productId);
        Assert.True(service.CreateCabinet(TestData.Owner, "Transient cabinet", 1, 1).Ok);
        var cabinetId = service.Layout(TestData.Owner).Value!.Single().Id;
        var blank = Bin(service.LoadBoard(TestData.Owner).Value!, cabinetId, 1, 1);
        Assert.Equal(0, blank.Id);
        var detail = service.BinStockDetail(TestData.Owner, 0, cabinetId, 1, 1).Value!;
        Assert.Equal(0, detail.Bin.Id);
        Assert.True(detail.CanManageStock);

        var saved = service.SaveBinStock(TestData.Owner, new PhysicalAuditBinStockInput
        {
            BinId = 0, CabinetId = cabinetId, RowNumber = 1, ColumnNumber = 1,
            Quantities = new[] { Quantity(batchId, 2) }
        });
        Assert.True(saved.Ok, saved.Error);
        var current = service.LoadBoard(TestData.Owner).Value!;
        var persisted = Bin(current, cabinetId, 1, 1);
        Assert.True(persisted.Id > 0);
        Assert.Equal(2d, persisted.Items.Single().AssignedQtyBase);
        Assert.Equal(3d, service.BatchOptions(TestData.Owner, productId).Value!.Single().UnassignedQtyBase);
        Assert.Equal(5d, Total(test, batchId));
    }
}
