using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>Synthetic regressions for the owner layout popup and blank-cell lifecycle.</summary>
public sealed class PhysicalAuditLayoutPopupTests
{
    private static PhysicalAuditService Service(TestDatabase test) =>
        new(test.Database, test.Audit, test.Settings,
            new PermissionService(test.Database, test.Log, test.Audit), test.Log);

    private static PhysicalAuditBin Bin(PhysicalAuditBoard board, int cabinetId, int row, int column) =>
        board.Cabinets.Single(cabinet => cabinet.Id == cabinetId).Bins.Single(bin =>
            bin.RowNumber == row && bin.ColumnNumber == column);

    [Fact]
    public void LayoutRules_ValidateNamesAndAppendOnlyCoordinates()
    {
        Assert.Null(PhysicalAuditLayoutRules.CustomNameError(null));
        Assert.Null(PhysicalAuditLayoutRules.CustomNameError("  "));
        Assert.Null(PhysicalAuditLayoutRules.CustomNameError("CA12"));
        Assert.NotNull(PhysicalAuditLayoutRules.CustomNameError("A-1"));
        Assert.NotNull(PhysicalAuditLayoutRules.CustomNameError("A B"));
        Assert.NotNull(PhysicalAuditLayoutRules.CustomNameError("Loading bin"));
        Assert.NotNull(PhysicalAuditLayoutRules.CustomNameError("123456789"));
        Assert.NotNull(PhysicalAuditLayoutRules.CustomNameError(" A"));

        Assert.Equal(10, PhysicalAuditLayoutRules.NextRowNumber(new[]
        {
            new PhysicalAuditDimension { Number = 1 },
            new PhysicalAuditDimension { Number = 4 },
            new PhysicalAuditDimension { Number = 9 }
        }));
        Assert.Equal(1, PhysicalAuditLayoutRules.NextColumnNumber(null));

        var columns = new List<PhysicalAuditDimension>
        {
            new() { CustomName = "A" }, new() { CustomName = "C" }
        };
        Assert.Equal("D", PhysicalAuditLayoutRules.SuggestColumnName(columns, out var ownerRequired));
        Assert.False(ownerRequired);
        columns.Add(new PhysicalAuditDimension { CustomName = "CA" });
        Assert.Null(PhysicalAuditLayoutRules.SuggestColumnName(columns, out ownerRequired));
        Assert.True(ownerRequired);
    }

    [Fact]
    public void BlankCells_AreTransientAndNeverCreateMissingDimensions()
    {
        using var test = new TestDatabase();
        var service = Service(test);
        Assert.True(service.CreateCabinet(TestData.Owner, "Blank cabinet", 2, 2).Ok);
        var cabinetId = service.Layout(TestData.Owner).Value!.Single().Id;

        var board = service.LoadBoard(TestData.Owner).Value!;
        Assert.All(board.Cabinets.Single().Bins, bin => Assert.Equal(0, bin.Id));
        Assert.True(service.EnsureBin(TestData.Owner, cabinetId, 1, 1).Ok);
        board = service.LoadBoard(TestData.Owner).Value!;
        Assert.True(Bin(board, cabinetId, 1, 1).Id > 0);
        Assert.Equal(0, Bin(board, cabinetId, 1, 2).Id);

        var missing = service.EnsureBin(TestData.Owner, cabinetId, 3, 1);
        Assert.False(missing.Ok);
        Assert.Contains("Add Row", missing.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(2, service.Layout(TestData.Owner).Value!.Single().Rows.Count(row => row.Active));
    }

    [Fact]
    public void Popup_AddsReordersAndSoftRemovesWithoutChangingStableIds()
    {
        using var test = new TestDatabase();
        var service = Service(test);
        Assert.True(service.CreateCabinet(TestData.Owner, "Popup cabinet", 2, 2).Ok);
        var cabinetId = service.Layout(TestData.Owner).Value!.Single().Id;
        var before = service.Layout(TestData.Owner).Value!.Single();
        var row1 = before.Rows.Single(row => row.Number == 1);
        var row2 = before.Rows.Single(row => row.Number == 2);
        var column1 = before.Columns.Single(column => column.Number == 1);
        var column2 = before.Columns.Single(column => column.Number == 2);

        var saved = service.SaveLocationLayout(TestData.Owner, new PhysicalAuditLocationNameInput
        {
            CabinetId = cabinetId,
            Rows = new List<PhysicalAuditDimension>
            {
                new() { Number = 3, CustomName = "R3", Active = true },
                new() { Id = row1.Id, Number = 1, CustomName = "R1", Active = true }
            },
            Columns = new List<PhysicalAuditDimension>
            {
                new() { Number = 3, CustomName = "C3", Active = true },
                new() { Id = column1.Id, Number = 1, CustomName = "C1", Active = true }
            },
            RemovedRowIds = new[] { row2.Id },
            RemovedColumnIds = new[] { column2.Id }
        });
        Assert.True(saved.Ok, saved.Error);

        var after = service.Layout(TestData.Owner).Value!.Single();
        Assert.Equal(new[] { 3, 1 }, after.Rows.Where(row => row.Active).Select(row => row.Number).ToArray());
        Assert.Equal(new[] { 3, 1 }, after.Columns.Where(column => column.Active).Select(column => column.Number).ToArray());
        Assert.Equal(row1.Id, after.Rows.Single(row => row.Number == 1).Id);
        Assert.False(after.Rows.Single(row => row.Number == 2).Active);
        Assert.False(after.Columns.Single(column => column.Number == 2).Active);
        Assert.True(service.EnsureBin(TestData.Owner, cabinetId, 3, 3).Ok);
        Assert.False(service.EnsureBin(TestData.Owner, cabinetId, 2, 1).Ok);

        var board = service.LoadBoard(TestData.Owner).Value!;
        var cabinet = board.Cabinets.Single(item => item.Id == cabinetId);
        Assert.Equal((3, 3), (cabinet.Bins[0].RowNumber, cabinet.Bins[0].ColumnNumber));
        Assert.Equal(new[] { 3, 3, 1, 1 }, cabinet.Bins.Select(bin => bin.RowNumber).ToArray());
        Assert.Equal(new[] { 3, 1, 3, 1 }, cabinet.Bins.Select(bin => bin.ColumnNumber).ToArray());
    }

    [Fact]
    public void NameSwaps_AreAtomicAndKeepBinIdentityAndHistory()
    {
        using var test = new TestDatabase();
        var service = Service(test);
        Assert.True(service.CreateCabinet(TestData.Owner, "Swap cabinet", 2, 1).Ok);
        var cabinetId = service.Layout(TestData.Owner).Value!.Single().Id;
        var layout = service.Layout(TestData.Owner).Value!.Single();
        var rows = layout.Rows.OrderBy(row => row.Number).ToList();
        var named = service.SaveLocationLayout(TestData.Owner, new PhysicalAuditLocationNameInput
        {
            CabinetId = cabinetId,
            Rows = rows.Select(row => new PhysicalAuditDimension
            {
                Id = row.Id, Number = row.Number, CustomName = row.Number == 1 ? "A" : "B", Active = true
            }).ToList(),
            Columns = layout.Columns
        });
        Assert.True(named.Ok, named.Error);
        Assert.True(service.EnsureBin(TestData.Owner, cabinetId, 1, 1).Ok);
        Assert.True(service.EnsureBin(TestData.Owner, cabinetId, 2, 1).Ok);
        var before = service.Layout(TestData.Owner).Value!.Single();
        var binIds = service.LoadBoard(TestData.Owner).Value!.AllBins.Where(bin => bin.Id > 0)
            .Select(bin => bin.Id).OrderBy(id => id).ToArray();

        var swapped = service.SaveLocationNames(TestData.Owner, new PhysicalAuditLocationNameInput
        {
            CabinetId = cabinetId,
            Rows = before.Rows.Where(row => row.Active).Select(row => new PhysicalAuditDimension
            {
                Id = row.Id, Number = row.Number, CustomName = row.Number == 1 ? "B" : "A", Active = true
            }).ToList(),
            Columns = before.Columns
        });
        Assert.True(swapped.Ok, swapped.Error);
        var after = service.Layout(TestData.Owner).Value!.Single();
        Assert.Equal("B", after.Rows.Single(row => row.Number == 1).CustomName);
        Assert.Equal("A", after.Rows.Single(row => row.Number == 2).CustomName);
        Assert.Equal(binIds, service.LoadBoard(TestData.Owner).Value!.AllBins.Where(bin => bin.Id > 0)
            .Select(bin => bin.Id).OrderBy(id => id).ToArray());
        var history = service.LocationHistory(TestData.Owner).Value!;
        Assert.Equal(2, history.Count(row => row.Operation == "rename"));
        Assert.Contains(history, row => row.OldLabel != row.NewLabel);
    }

    [Fact]
    public void LegacyResize_DoesNotReactivateRemovedCoordinates()
    {
        using var test = new TestDatabase();
        var service = Service(test);
        Assert.True(service.CreateCabinet(TestData.Owner, "Resize cabinet", 2, 2).Ok);
        var cabinetId = service.Layout(TestData.Owner).Value!.Single().Id;
        Assert.True(service.UpdateCabinet(TestData.Owner, cabinetId, "Resize cabinet", 1, 1).Ok);
        var shrunk = service.Layout(TestData.Owner).Value!.Single();
        Assert.Equal(1, shrunk.RowCount);
        Assert.Equal(1, shrunk.ColumnCount);

        var expandRows = service.UpdateCabinet(TestData.Owner, cabinetId, "Resize cabinet", 2, 1);
        Assert.False(expandRows.Ok);
        Assert.Contains("removed row", expandRows.Error, StringComparison.OrdinalIgnoreCase);
        var expandColumns = service.UpdateCabinet(TestData.Owner, cabinetId, "Resize cabinet", 1, 2);
        Assert.False(expandColumns.Ok);
        Assert.Contains("removed column", expandColumns.Error, StringComparison.OrdinalIgnoreCase);

        var after = service.Layout(TestData.Owner).Value!.Single();
        Assert.Equal("Resize cabinet", after.Name);
        Assert.Equal(shrunk.Rows.Select(row => row.Id), after.Rows.Select(row => row.Id));
        Assert.Equal(shrunk.Rows.Select(row => row.Active), after.Rows.Select(row => row.Active));
        Assert.Equal(shrunk.Columns.Select(column => column.Id), after.Columns.Select(column => column.Id));
        Assert.Equal(shrunk.Columns.Select(column => column.Active), after.Columns.Select(column => column.Active));
    }

    [Fact]
    public void OpenRun_LocksLayoutNamesAndQuantityAssignment()
    {
        using var test = new TestDatabase();
        var service = Service(test);
        var productId = TestData.AddProduct(test, batchQty: 20);
        Assert.True(service.CreateCabinet(TestData.Owner, "Open cabinet", 2, 2).Ok);
        var cabinetId = service.Layout(TestData.Owner).Value!.Single().Id;
        Assert.True(service.EnsureBin(TestData.Owner, cabinetId, 1, 1).Ok);
        var bin = Bin(service.LoadBoard(TestData.Owner).Value!, cabinetId, 1, 1);
        var batch = service.BatchChoices(TestData.Owner).Value!.Single(row => row.ProductId == productId);
        var run = service.StartRun(TestData.Owner, new PhysicalAuditRunInput { RunDate = "2026-12-18" });
        Assert.True(run.Ok, run.Error);

        var layout = service.Layout(TestData.Owner).Value!.Single();
        var save = service.SaveLocationLayout(TestData.Owner, new PhysicalAuditLocationNameInput
        {
            CabinetId = cabinetId,
            Rows = layout.Rows,
            Columns = layout.Columns
        });
        Assert.False(save.Ok);
        Assert.Contains("open audit", save.Error, StringComparison.OrdinalIgnoreCase);
        Assert.False(service.RenameBin(TestData.Owner, bin.Id, "A").Ok);
        Assert.False(service.EnsureBin(TestData.Owner, cabinetId, 1, 2).Ok);
        var assignment = service.AssignStock(TestData.Owner, new PhysicalAuditLocationInput
        {
            BinId = bin.Id, BatchId = batch.BatchId, AssignedQtyBase = 5
        });
        Assert.False(assignment.Ok);
        Assert.Contains("complete or close", assignment.Error, StringComparison.OrdinalIgnoreCase);
        Assert.True(service.CompleteRun(TestData.Owner, run.Value!.Id).Ok);
    }
}
