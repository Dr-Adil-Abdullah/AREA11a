using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>Physical audit rules and an end-to-end synthetic database walk.</summary>
public sealed class PhysicalAuditTests
{
    private static PhysicalAuditService Service(TestDatabase test) =>
        new(test.Database, test.Audit, test.Settings,
            new PermissionService(test.Database, test.Log, test.Audit), test.Log);

    private static PhysicalAuditBin Bin(PhysicalAuditBoard board, int cabinetId, int row, int column) =>
        board.Cabinets.Single(cabinet => cabinet.Id == cabinetId).Bins.Single(bin =>
            bin.RowNumber == row && bin.ColumnNumber == column);

    [Fact]
    public void Severity_UsesBothIssueCountAndQuantity()
    {
        Assert.Equal(PhysicalAuditSeverity.None, PhysicalAuditSeverityRules.For(0, 0));
        Assert.Equal(PhysicalAuditSeverity.Light, PhysicalAuditSeverityRules.For(1, 24));
        Assert.Equal(PhysicalAuditSeverity.Medium, PhysicalAuditSeverityRules.For(2, 1));
        Assert.Equal(PhysicalAuditSeverity.Medium, PhysicalAuditSeverityRules.For(1, 25));
        Assert.Equal(PhysicalAuditSeverity.Dark, PhysicalAuditSeverityRules.For(4, 1));
        Assert.Equal(PhysicalAuditSeverity.Dark, PhysicalAuditSeverityRules.For(1, 100));
    }

    [Fact]
    public void BinState_HasTextAsWellAsColourSemantics()
    {
        var bin = new PhysicalAuditBin
        {
            CabinetName = "Cabinet 2",
            RowNumber = 4,
            ColumnNumber = 3,
            Checked = true,
            Items =
            {
                new PhysicalAuditItem
                {
                    ProductName = "Medicine",
                    BookQtyBase = 10,
                    CountedQtyBase = 9,
                    VarianceQtyBase = -1,
                    Issues = { "Expired", "Shortage" }
                }
            }
        };

        Assert.Equal("Light problem", bin.StateLabel);
        Assert.Equal("1 Expired, 1 Shortage", bin.ProblemSummary);
        Assert.Contains("Column 3, Row 4", bin.HoverSummary);
        Assert.Equal(PhysicalAuditSeverity.Light, bin.ExpiredSeverity);

        bin.Items[0].CountedQtyBase = 10;
        bin.Items[0].VarianceQtyBase = 0;
        bin.Items[0].Issues = new List<string>();
        Assert.Equal("Green", bin.StateKey);
        Assert.Equal("Checked and matched", bin.StateLabel);
    }

    [Fact]
    public void LayoutCountsHistoryAndReports_PreserveTheSelectedRun()
    {
        using var test = new TestDatabase();
        var service = Service(test);
        var productId = TestData.AddProduct(test, batchQty: 100);

        Assert.True(service.CreateCabinet(TestData.Owner, "Cabinet A", 2, 2).Ok);
        var cabinetId = service.Layout(TestData.Owner).Value!.Single().Id;
        Assert.True(service.EnsureBin(TestData.Owner, cabinetId, 1, 1).Ok);
        var manager = TestData.AddUser(test, "manager");
        Assert.False(service.EnsureBin(manager, cabinetId, 1, 2).Ok);
        var board = service.LoadBoard(TestData.Owner, asOfDate: "2026-12-18").Value!;
        var bin = Bin(board, cabinetId, 1, 1);
        Assert.True(bin.Id > 0);

        var batch = service.BatchChoices(TestData.Owner).Value!.Single(row => row.ProductId == productId);
        Assert.True(service.AssignStock(TestData.Owner, new PhysicalAuditLocationInput
        {
            BinId = bin.Id, BatchId = batch.BatchId, BookQtyBase = 100
        }).Ok);

        board = service.LoadBoard(TestData.Owner, asOfDate: "2026-12-18").Value!;
        bin = Bin(board, cabinetId, 1, 1);
        var location = bin.Items.Single();
        Assert.True(location.LocationId > 0);

        var wrongLocation = service.SaveBinCounts(TestData.Owner, bin.Id, new[]
        {
            new PhysicalAuditCountInput { LocationId = location.LocationId + 1000, CountedQtyBase = 90 }
        }, runDate: "2026-12-18");
        Assert.False(wrongLocation.Ok);

        var first = service.StartRun(TestData.Owner, new PhysicalAuditRunInput { RunDate = "2026-12-18" });
        Assert.True(first.Ok, first.Error);
        Assert.True(service.SaveBinCounts(TestData.Owner, bin.Id, new[]
        {
            new PhysicalAuditCountInput { LocationId = location.LocationId, CountedQtyBase = 90 }
        }, runId: first.Value!.Id).Ok);
        var tickedBoard = service.LoadBoard(TestData.Owner, asOfDate: "2026-12-18").Value!;
        Assert.True(Bin(tickedBoard, cabinetId, 1, 1).Checked);
        Assert.Equal(100d, test.Database.Read(connection => test.Database.QuerySingle<double>(connection,
            "SELECT qty_base FROM batches WHERE product_id=@productId;", new { productId })));
        Assert.True(service.CompleteRun(TestData.Owner, first.Value.Id).Ok);
        var firstHistorical = service.LoadBoard(TestData.Owner, first.Value.Id).Value!;
        Assert.True(Bin(firstHistorical, cabinetId, 1, 1).Checked);

        var second = service.StartRun(TestData.Owner, new PhysicalAuditRunInput { RunDate = "2026-12-19" });
        Assert.True(second.Ok, second.Error);
        Assert.True(service.SaveBinCounts(TestData.Owner, bin.Id, new[]
        {
            new PhysicalAuditCountInput { LocationId = location.LocationId, CountedQtyBase = 80 }
        }, runId: second.Value!.Id).Ok);
        Assert.True(service.CompleteRun(TestData.Owner, second.Value.Id).Ok);

        var historical = service.LoadBoard(TestData.Owner, second.Value.Id).Value!;
        Assert.Equal("2026-12-19", historical.AsOfDate);
        Assert.Equal(80, Bin(historical, cabinetId, 1, 1).Items.Single().CountedQtyBase);
        var medicine = service.MedicineDetail(TestData.Owner, productId, batch.BatchId, second.Value.Id).Value!;
        Assert.Single(medicine.Locations);
        Assert.Contains(medicine.Events, row => row.RunId == first.Value.Id && row.EventType.Contains("Shortage"));

        Assert.Equal(2, service.History(TestData.Owner, pageSize: 1).Value!.Total);
        Assert.Equal(1, service.History(TestData.Owner, pageSize: 1).Value!.Items.Count);
        var reportPage = service.Reports(TestData.Owner, pageSize: 1).Value!;
        Assert.Equal(6, reportPage.Total);
        Assert.Equal(1, reportPage.Items.Count);
        var allReports = service.Reports(TestData.Owner, pageSize: 1000).Value!;
        Assert.Contains(allReports.Items, row => row.Scope == "Bin" && row.BinId == bin.Id);

        var lastHistory = service.History(TestData.Owner, page: 99, pageSize: 1).Value!;
        Assert.Equal(2, lastHistory.Page);
        Assert.Single(lastHistory.Items);
        var emptyHistory = service.History(TestData.Owner, from: "2030-01-01", to: "2030-01-02",
            page: 9, pageSize: 1).Value!;
        Assert.Equal(1, emptyHistory.Page);
        Assert.Equal(0, emptyHistory.PageCount);
        Assert.Empty(emptyHistory.Items);
        var lastReports = service.Reports(TestData.Owner, page: 99, pageSize: 1).Value!;
        Assert.Equal(6, lastReports.Page);
        Assert.Single(lastReports.Items);
        var emptyReports = service.Reports(TestData.Owner, from: "2030-01-01", to: "2030-01-02",
            page: 9, pageSize: 1).Value!;
        Assert.Equal(1, emptyReports.Page);
        Assert.Equal(0, emptyReports.PageCount);
        Assert.Empty(emptyReports.Items);

        // Layout and quantity relocation are locked while a run is open. The run-bin snapshot
        // remains intact; quantity changes wait until the audit is completed or closed.
        Assert.True(service.EnsureBin(TestData.Owner, cabinetId, 2, 2).Ok);
        var third = service.StartRun(TestData.Owner, new PhysicalAuditRunInput { RunDate = "2026-12-20" });
        Assert.True(third.Ok, third.Error);
        var secondProductId = TestData.AddProduct(test, batchQty: 40, name: "Second synthetic medicine");
        var secondBatch = service.BatchChoices(TestData.Owner).Value!.Single(row => row.ProductId == secondProductId);
        var layoutWhileOpen = service.UpdateCabinet(TestData.Owner, cabinetId, "Cabinet A", 3, 3);
        Assert.False(layoutWhileOpen.Ok);
        Assert.Contains("open audit", layoutWhileOpen.Error, StringComparison.OrdinalIgnoreCase);
        var openBoard = service.LoadBoard(TestData.Owner, asOfDate: "2026-12-20").Value!;
        var secondBin = Bin(openBoard, cabinetId, 2, 2);
        Assert.True(secondBin.Id > 0);
        var assignmentWhileOpen = service.AssignStock(TestData.Owner, new PhysicalAuditLocationInput
        {
            BinId = secondBin.Id, BatchId = secondBatch.BatchId, BookQtyBase = 40
        });
        Assert.False(assignmentWhileOpen.Ok);
        Assert.Contains("complete or close", assignmentWhileOpen.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, test.Database.Read(connection => test.Database.QuerySingle<int?>(connection,
            "SELECT COUNT(1) FROM physical_audit_run_bins WHERE run_id=@runId AND bin_id=@binId;",
            new { runId = third.Value!.Id, binId = secondBin.Id }) ?? 0));
        Assert.True(service.CompleteRun(TestData.Owner, third.Value.Id).Ok);

        // A dimension with run history cannot be hidden by a resize. An empty cabinet can still be
        // shrunk without deleting any bin or historical run record.
        var shrinkWithHistory = service.UpdateCabinet(TestData.Owner, cabinetId, "Cabinet A", 1, 1);
        Assert.False(shrinkWithHistory.Ok);
        Assert.Contains("audit history", shrinkWithHistory.Error, StringComparison.OrdinalIgnoreCase);
        Assert.True(service.CreateCabinet(TestData.Owner, "Empty cabinet", 2, 2).Ok);
        var emptyCabinetId = service.Layout(TestData.Owner).Value!.Single(cabinet => cabinet.Name == "Empty cabinet").Id;
        Assert.True(service.UpdateCabinet(TestData.Owner, emptyCabinetId, "Empty cabinet", 1, 1).Ok);
        var current = service.LoadBoard(TestData.Owner, asOfDate: "2026-12-19").Value!;
        Assert.Equal(bin.Id, Bin(current, cabinetId, 1, 1).Id);
        var emptyCurrent = service.LoadBoard(TestData.Owner, asOfDate: "2026-12-19").Value!;
        var emptyCabinet = emptyCurrent.Cabinets.Single(cabinet => cabinet.Id == emptyCabinetId);
        Assert.Equal(1, emptyCabinet.RowCount);
        Assert.Equal(1, emptyCabinet.ColumnCount);
        // Counting does not change stock. Explicitly unassign the current 100-base assignment before
        // the lifecycle close; the completed run's immutable 80-base snapshot remains historical evidence.
        var unassign = new LocationManagementService(test.Database, test.Audit, test.Log).Execute(TestData.Owner,
            new ManualUnassignInput
            {
                Reason = "Synthetic cabinet lifecycle setup",
                Confirm = true,
                Lines = new List<ManualUnassignLineInput>
                {
                    new() { LocationId = location.LocationId, QuantityBase = 100, ExpectedQtyBase = 100 }
                }
            });
        Assert.True(unassign.Ok, unassign.Error);
        Assert.True(service.SetCabinetActive(TestData.Owner, cabinetId, false).Ok);
        var afterRemoval = service.LoadBoard(TestData.Owner, second.Value.Id).Value!;
        Assert.Equal(80, Bin(afterRemoval, cabinetId, 1, 1).Items.Single().CountedQtyBase);
    }
}
