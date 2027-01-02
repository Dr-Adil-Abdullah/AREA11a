using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>Part 1 location identity/naming regressions. All data is synthetic and disposable.</summary>
public sealed class PhysicalAuditLocationPart1Tests
{
    private static PhysicalAuditService Service(TestDatabase test) =>
        new(test.Database, test.Audit, test.Settings,
            new PermissionService(test.Database, test.Log, test.Audit), test.Log);

    private static PhysicalAuditBin Bin(PhysicalAuditBoard board, int cabinetId, int row, int column) =>
        board.Cabinets.Single(cabinet => cabinet.Id == cabinetId).Bins.Single(bin =>
            bin.RowNumber == row && bin.ColumnNumber == column);

    [Fact]
    public void SharedLabels_UseColumnFirstAndKeepSkippedCoordinates()
    {
        Assert.Equal("A-3", PhysicalAuditLocationLabels.Build(3, 1, columnName: "A"));
        Assert.Equal("CA-11", PhysicalAuditLocationLabels.Build(11, 1, columnName: "CA"));
        Assert.Equal("3-A", PhysicalAuditLocationLabels.Build(3, 1, columnName: "A",
            order: PhysicalAuditLocationLabels.RowFirst));
        Assert.Equal("CA-7", PhysicalAuditLocationLabels.Build(7, 99, columnName: "CA"));

        var bin = new PhysicalAuditBin
        {
            RowNumber = 7, ColumnNumber = 11, RowName = "R", ColumnName = "CA",
            UseSharedLabel = true
        };
        Assert.Equal("CA-R", bin.LocationLabel);
        bin.NameOrder = PhysicalAuditLocationLabels.RowFirst;
        Assert.Equal("R-CA", bin.LocationLabel);
        bin.CustomName = "Loading";
        Assert.Equal("Loading", bin.LocationLabel);
        bin.CustomName = null;
        Assert.Equal("R-CA", bin.LocationLabel);
    }

    [Fact]
    public void Names_AreCabinetLocalAndRenamePreservesBinAndOldRunLabels()
    {
        using var test = new TestDatabase();
        var service = Service(test);
        var productId = TestData.AddProduct(test, batchQty: 10);
        // The compatibility name API edits existing dimensions only. The popup is responsible for
        // adding row 3/column 11 explicitly; it never invents skipped coordinates while naming.
        Assert.True(service.CreateCabinet(TestData.Owner, "Cabinet A", 3, 11).Ok);
        var cabinetId = service.Layout(TestData.Owner).Value!.Single(cabinet => cabinet.Name == "Cabinet A").Id;

        var names = service.SaveLocationNames(TestData.Owner, new PhysicalAuditLocationNameInput
        {
            CabinetId = cabinetId,
            Rows = new List<PhysicalAuditDimension>
            {
                new() { Number = 3, CustomName = "A" }
            },
            Columns = new List<PhysicalAuditDimension>
            {
                new() { Number = 11, CustomName = "CA" }
            }
        });
        Assert.True(names.Ok, names.Error);
        var duplicateRow = service.SaveLocationNames(TestData.Owner, new PhysicalAuditLocationNameInput
        {
            CabinetId = cabinetId,
            Rows = new List<PhysicalAuditDimension> { new() { Number = 1, CustomName = "a" } }
        });
        Assert.False(duplicateRow.Ok);
        Assert.True(service.EnsureBin(TestData.Owner, cabinetId, 3, 11).Ok);
        var board = service.LoadBoard(TestData.Owner).Value!;
        var bin = Bin(board, cabinetId, 3, 11);
        Assert.Equal("CA-A", bin.LocationLabel);

        var batch = service.BatchChoices(TestData.Owner).Value!.Single(row => row.ProductId == productId);
        Assert.True(service.AssignStock(TestData.Owner, new PhysicalAuditLocationInput
        {
            BinId = bin.Id, BatchId = batch.BatchId, AssignedQtyBase = 4,
            Reason = "Opening shelf", DocumentReference = "DOC-1"
        }).Ok);
        var run = service.StartRun(TestData.Owner, new PhysicalAuditRunInput { RunDate = "2026-12-18" });
        Assert.True(run.Ok, run.Error);
        Assert.True(service.CompleteRun(TestData.Owner, run.Value!.Id).Ok);
        var historical = service.LoadBoard(TestData.Owner, run.Value.Id).Value!;
        Assert.Equal("CA-A", Bin(historical, cabinetId, 3, 11).LocationLabel);
        Assert.Equal("CA-A", Bin(historical, cabinetId, 3, 11).Items.Single().LocationLabel);

        Assert.True(service.RenameBin(TestData.Owner, bin.Id, "Loading", "Owner correction", "DOC-2").Ok);
        Assert.True(service.EnsureBin(TestData.Owner, cabinetId, 1, 1).Ok);
        var other = service.LoadBoard(TestData.Owner).Value!.AllBins.Single(item =>
            item.CabinetId == cabinetId && item.RowNumber == 1 && item.ColumnNumber == 1);
        Assert.False(service.RenameBin(TestData.Owner, other.Id, "loading").Ok);

        Assert.True(service.CreateCabinet(TestData.Owner, "Cabinet B", 1, 1).Ok);
        var cabinetB = service.Layout(TestData.Owner).Value!.Single(cabinet => cabinet.Name == "Cabinet B").Id;
        Assert.True(service.EnsureBin(TestData.Owner, cabinetB, 1, 1).Ok);
        var binB = service.LoadBoard(TestData.Owner).Value!.AllBins.Single(item => item.CabinetId == cabinetB);
        Assert.True(service.RenameBin(TestData.Owner, binB.Id, "Loading").Ok);

        Assert.True(service.RenameBin(TestData.Owner, bin.Id, null, "Clear custom name", "DOC-3").Ok);
        var current = service.LoadBoard(TestData.Owner).Value!;
        Assert.Equal(bin.Id, Bin(current, cabinetId, 3, 11).Id);
        Assert.Equal("CA-A", Bin(current, cabinetId, 3, 11).LocationLabel);
        var oldRun = service.LoadBoard(TestData.Owner, run.Value.Id).Value!;
        Assert.Equal("CA-A", Bin(oldRun, cabinetId, 3, 11).LocationLabel);
        Assert.Equal("CA-A", Bin(oldRun, cabinetId, 3, 11).Items.Single().LocationLabel);

        var history = service.LocationHistory(TestData.Owner, bin.Id).Value!;
        Assert.Contains(history, row => row.Operation == "rename" && row.OldLabel == "CA-A" && row.NewLabel == "Loading");
        Assert.Contains(history, row => row.Operation == "clear_auto" && row.OldLabel == "Loading" && row.NewLabel == "CA-A");
        Assert.Contains(history, row => row.Operation == "assign" && row.ProductId == productId
            && row.BatchId == batch.BatchId && row.QuantityBase == 4 && row.DocumentReference == "DOC-1");
    }

    [Fact]
    public void Assignment_RejectsNegativeAndOverAssignedQuantitiesWithoutMovingStock()
    {
        using var test = new TestDatabase();
        var service = Service(test);
        var productId = TestData.AddProduct(test, batchQty: 10);
        Assert.True(service.CreateCabinet(TestData.Owner, "Cabinet A", 1, 2).Ok);
        var cabinetId = service.Layout(TestData.Owner).Value!.Single().Id;
        Assert.True(service.EnsureBin(TestData.Owner, cabinetId, 1, 1).Ok);
        Assert.True(service.EnsureBin(TestData.Owner, cabinetId, 1, 2).Ok);
        var board = service.LoadBoard(TestData.Owner).Value!;
        var first = Bin(board, cabinetId, 1, 1);
        var second = Bin(board, cabinetId, 1, 2);
        var batch = service.BatchChoices(TestData.Owner).Value!.Single(row => row.ProductId == productId);

        Assert.False(service.AssignStock(TestData.Owner, new PhysicalAuditLocationInput
        {
            BinId = second.Id, BatchId = batch.BatchId, AssignedQtyBase = -1
        }).Ok);
        Assert.False(service.AssignStock(TestData.Owner, new PhysicalAuditLocationInput
        {
            BinId = second.Id, BatchId = batch.BatchId, AssignedQtyBase = 11
        }).Ok);
        Assert.True(service.AssignStock(TestData.Owner, new PhysicalAuditLocationInput
        {
            BinId = first.Id, BatchId = batch.BatchId, AssignedQtyBase = 6
        }).Ok);
        Assert.False(service.AssignStock(TestData.Owner, new PhysicalAuditLocationInput
        {
            BinId = second.Id, BatchId = batch.BatchId, AssignedQtyBase = 5
        }).Ok);
        Assert.Equal(4d, service.BatchChoices(TestData.Owner).Value!.Single(row => row.ProductId == productId).UnassignedQtyBase);
        Assert.True(service.AssignStock(TestData.Owner, new PhysicalAuditLocationInput
        {
            BinId = second.Id, BatchId = batch.BatchId, AssignedQtyBase = 4
        }).Ok);
        Assert.Equal(0d, service.BatchChoices(TestData.Owner).Value!.Single(row => row.ProductId == productId).UnassignedQtyBase);
        Assert.Equal(10d, test.Database.Read(connection => test.Database.QuerySingle<double>(connection,
            "SELECT qty_base FROM batches WHERE product_id=@productId;", new { productId })));
    }

    [Fact]
    public void NameOrderSetting_IsValidatedAndOwnerOnly()
    {
        using var test = new TestDatabase();
        var manager = TestData.AddUser(test, "manager");
        Assert.False(test.Settings.Set(PhysicalAuditLocationLabels.SettingKey,
            PhysicalAuditLocationLabels.RowFirst, manager).Ok);
        Assert.True(test.Settings.Set(PhysicalAuditLocationLabels.SettingKey,
            PhysicalAuditLocationLabels.RowFirst, TestData.Owner).Ok);
        Assert.Equal(PhysicalAuditLocationLabels.RowFirst,
            test.Settings.GetString(PhysicalAuditLocationLabels.SettingKey));
        Assert.False(test.Settings.Set(PhysicalAuditLocationLabels.SettingKey,
            "sideways", TestData.Owner).Ok);
        Assert.Equal(PhysicalAuditLocationLabels.RowFirst,
            test.Settings.GetString(PhysicalAuditLocationLabels.SettingKey));
    }
}
