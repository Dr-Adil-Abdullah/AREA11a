using System.Globalization;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// Part 6 location workbook tests use only a throw-away TestDatabase. They exercise the real XLSX
/// reader/writer and SQLite triggers; they are not real-shop or Windows/WPF manual validation.
/// </summary>
public sealed class Part6LocationWorkbookTests
{
    [Fact]
    public void Export_ContainsLayoutProductsBatchesBinsAndUnassigned()
    {
        using var test = new TestDatabase();
        var fixture = SeedLocation(test);
        var service = Service(test);

        var workbook = ExportWorkbook(service);

        Assert.Equal(new[] { "Cabinets", "Bins", "Products", "Batches", "Locations", "Instructions" },
            workbook.Sheets.Select(sheet => sheet.Name).ToArray());
        Assert.Equal(2, workbook.Sheet("Cabinets")!.Rows.Count);
        Assert.Equal(4, workbook.Sheet("Bins")!.Rows.Count);
        Assert.Equal(2, workbook.Sheet("Products")!.Rows.Count);
        Assert.Equal(2, workbook.Sheet("Batches")!.Rows.Count);
        Assert.Equal(4, workbook.Sheet("Locations")!.Rows.Count); // header + 2 bins + Unassigned
        Assert.Contains(workbook.Sheet("Products")!.Rows.SelectMany(row => row), value => value == "Part6 medicine");
        Assert.Contains(workbook.Sheet("Batches")!.Rows.SelectMany(row => row), value => value == "B-1");
        var locations = workbook.Sheet("Locations")!;
        Assert.Equal(40d, Quantity(locations, fixture.BatchId, fixture.Bin1));
        Assert.Equal(20d, Quantity(locations, fixture.BatchId, fixture.Bin2));
        Assert.Equal(40d, Quantity(locations, fixture.BatchId, 0));
        Assert.Contains(locations.Rows.SelectMany(row => row), value => value == "Unassigned");
    }

    [Fact]
    public void Preview_And_Apply_MoveOnlyExistingQuantity_And_RecordHistory()
    {
        using var test = new TestDatabase();
        var fixture = SeedLocation(test);
        var service = Service(test);
        var workbook = ExportWorkbook(service);
        SetQuantity(workbook.Sheet("Locations")!, fixture.BatchId, fixture.Bin1, 30);
        SetQuantity(workbook.Sheet("Locations")!, fixture.BatchId, 0, 50);

        var preview = Preview(service, XlsxFile.Write(workbook));

        Assert.Equal(0, preview.ErrorCount);
        Assert.Equal(2, preview.ReadyCount);
        Assert.Equal(3, preview.ValidCount);
        Assert.True(preview.CanApply, preview.SummaryText);
        Assert.Equal(100d, Total(fixture.BatchId, test));

        var applied = service.ApplyImport(TestData.Owner, preview);

        Assert.True(applied.Ok, applied.Error);
        Assert.Equal(1, applied.Value!.ChangedLines);
        Assert.Equal(100d, Total(fixture.BatchId, test));
        Assert.Equal(30d, LocationQuantity(fixture.Location1, test));
        Assert.Equal(20d, LocationQuantity(fixture.Location2, test));
        Assert.Equal(50d, Assigned(fixture.BatchId, test));
        Assert.Equal(50d, Total(fixture.BatchId, test) - Assigned(fixture.BatchId, test));
        Assert.Equal(1L, Count(test, "audit_logs WHERE action='excel_location_import'"));
        Assert.Equal(1L, Count(test, "physical_audit_location_history WHERE operation='excel_import'"));

        // The same approved preview is consumed; replay cannot apply the delta a second time.
        var repeated = service.ApplyImport(TestData.Owner, preview);
        Assert.False(repeated.Ok);
        Assert.Equal(30d, LocationQuantity(fixture.Location1, test));
        Assert.Equal(100d, Total(fixture.BatchId, test));
        Assert.Equal(1L, Count(test, "audit_logs WHERE action='excel_location_import'"));
    }

    [Fact]
    public void Quantity_Mismatch_NamesTheExcelLine_And_WritesNothing()
    {
        using var test = new TestDatabase();
        var fixture = SeedLocation(test);
        var service = Service(test);
        var workbook = ExportWorkbook(service);
        SetQuantity(workbook.Sheet("Locations")!, fixture.BatchId, fixture.Bin1, 99);

        var preview = Preview(service, XlsxFile.Write(workbook));

        Assert.True(preview.ErrorCount > 0);
        Assert.False(preview.CanApply);
        var errors = preview.Rows.Where(row => row.IsError && row.Sheet == "Locations"
            && row.Message.Contains("Total Stock", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(errors);
        Assert.All(errors, error => Assert.True(error.Line > 1));
        Assert.Contains("100", errors[0].Message);
        var applied = service.ApplyImport(TestData.Owner, preview);
        Assert.False(applied.Ok);
        Assert.Equal(40d, LocationQuantity(fixture.Location1, test));
        Assert.Equal(100d, Total(fixture.BatchId, test));
        Assert.Equal(0L, Count(test, "audit_logs WHERE action='excel_location_import'"));
    }

    [Fact]
    public void Duplicate_Batch_Bin_Lines_Are_Refused_Not_Additive()
    {
        using var test = new TestDatabase();
        var fixture = SeedLocation(test);
        var service = Service(test);
        var workbook = ExportWorkbook(service);
        var locations = workbook.Sheet("Locations")!;
        var source = locations.Rows.Single(row => row.Count > 0
            && row[Column(locations, "Batch Id")] == Id(fixture.BatchId)
            && row[Column(locations, "Bin Id")] == Id(fixture.Bin1));
        locations.Rows.Add(new List<string>(source));

        var preview = Preview(service, XlsxFile.Write(workbook));

        Assert.True(preview.ErrorCount > 0);
        Assert.Contains(preview.Rows, row => row.IsError && row.Message.Contains("Duplicate", StringComparison.Ordinal));
        Assert.False(service.ApplyImport(TestData.Owner, preview).Ok);
        Assert.Equal(2L, Count(test, "physical_audit_locations"));
        Assert.Equal(100d, Total(fixture.BatchId, test));
    }

    [Fact]
    public void Closed_Bin_Is_Refused_Even_WithAnExportedRow()
    {
        using var test = new TestDatabase();
        var fixture = SeedLocation(test);
        Execute(test, "UPDATE physical_audit_bins SET active=0 WHERE id=@id;", new { id = fixture.Bin2 });
        var service = Service(test);
        var workbook = ExportWorkbook(service);
        SetQuantity(workbook.Sheet("Locations")!, fixture.BatchId, fixture.Bin2, 19);
        SetQuantity(workbook.Sheet("Locations")!, fixture.BatchId, 0, 41);

        var preview = Preview(service, XlsxFile.Write(workbook));

        Assert.True(preview.ErrorCount > 0);
        Assert.Contains(preview.Rows, row => row.IsError && row.Message.Contains("closed", StringComparison.OrdinalIgnoreCase));
        Assert.False(service.ApplyImport(TestData.Owner, preview).Ok);
        Assert.Equal(20d, LocationQuantity(fixture.Location2, test));
    }

    [Fact]
    public void Closed_Unchanged_Evidence_Is_Skipped_Not_A_Whole_Workbook_Block()
    {
        using var test = new TestDatabase();
        var fixture = SeedLocation(test);
        Execute(test, "UPDATE physical_audit_bins SET active=0 WHERE id=@id;", new { id = fixture.Bin2 });
        var service = Service(test);

        var preview = Preview(service, XlsxFile.Write(ExportWorkbook(service)));

        Assert.Equal(0, preview.ErrorCount);
        Assert.False(preview.CanApply);
        Assert.Contains(preview.Rows, row => row.IsSkipped && row.Message.Contains("Closed location", StringComparison.Ordinal));
        Assert.Equal(20d, LocationQuantity(fixture.Location2, test));
    }

    [Fact]
    public void Open_Count_RefusesPreview_And_Apply_DoesNotChangeStock()
    {
        using var test = new TestDatabase();
        var fixture = SeedLocation(test);
        Execute(test, @"INSERT INTO physical_audit_runs(code,run_date,status,created_by,created_at)
VALUES('PA-P6-OPEN',@date,'open',1,@at);", new { date = Clock.Today(), at = Clock.Now() });
        var service = Service(test);
        var workbook = ExportWorkbook(service);
        SetQuantity(workbook.Sheet("Locations")!, fixture.BatchId, fixture.Bin1, 30);
        SetQuantity(workbook.Sheet("Locations")!, fixture.BatchId, 0, 50);

        var preview = service.PreviewImport(TestData.Owner, XlsxFile.Write(workbook));

        Assert.False(preview.Ok);
        Assert.Contains("Counting is running", preview.Error, StringComparison.Ordinal);
        Assert.Equal(40d, LocationQuantity(fixture.Location1, test));
        Assert.Equal(100d, Total(fixture.BatchId, test));
    }

    [Fact]
    public void NonOwner_CannotExportPreviewOrApply()
    {
        using var test = new TestDatabase();
        var fixture = SeedLocation(test);
        var service = Service(test);
        var cashier = TestData.Cashier(test);
        // Make a valid change so the owner preview is applyable, then try it as cashier.
        var workbook = ExportWorkbook(service);
        SetQuantity(workbook.Sheet("Locations")!, fixture.BatchId, fixture.Bin1, 30);
        SetQuantity(workbook.Sheet("Locations")!, fixture.BatchId, 0, 50);
        var ownerPreview = Preview(service, XlsxFile.Write(workbook));

        Assert.False(service.Export(cashier).Ok);
        Assert.False(service.PreviewImport(cashier, XlsxFile.Write(workbook)).Ok);
        Assert.False(service.ApplyImport(cashier, ownerPreview).Ok);
        Assert.Equal(40d, LocationQuantity(fixture.Location1, test));
        Assert.Equal(100d, Total(fixture.BatchId, test));
    }

    [Fact]
    public void Stale_Preview_CannotOverwriteAConcurrentQuantityChange()
    {
        using var test = new TestDatabase();
        var fixture = SeedLocation(test);
        var service = Service(test);
        var workbook = ExportWorkbook(service);
        SetQuantity(workbook.Sheet("Locations")!, fixture.BatchId, fixture.Bin1, 30);
        SetQuantity(workbook.Sheet("Locations")!, fixture.BatchId, 0, 50);
        var preview = Preview(service, XlsxFile.Write(workbook));
        Execute(test, "UPDATE physical_audit_locations SET assigned_qty_base=35 WHERE id=@id;",
            new { id = fixture.Location1 });

        var applied = service.ApplyImport(TestData.Owner, preview);

        Assert.False(applied.Ok);
        Assert.Equal(35d, LocationQuantity(fixture.Location1, test));
        Assert.Equal(100d, Total(fixture.BatchId, test));
        Assert.Equal(0L, Count(test, "audit_logs WHERE action='excel_location_import'"));
    }

    [Fact]
    public void New_ExistingBin_Row_CanReceiveQuantity_WithoutChangingTotalStock()
    {
        using var test = new TestDatabase();
        var fixture = SeedLocation(test);
        var service = Service(test);
        var workbook = ExportWorkbook(service);
        var locations = workbook.Sheet("Locations")!;
        var bins = workbook.Sheet("Bins")!;
        var bin3 = bins.Rows.Single(row => row.Count > 0 && row[Column(bins, "Bin Id")] == Id(fixture.Bin3));
        var source = locations.Rows.Single(row => row.Count > 0
            && row[Column(locations, "Batch Id")] == Id(fixture.BatchId)
            && row[Column(locations, "Bin Id")] == Id(fixture.Bin1));
        var added = new List<string>(source);
        Set(added, locations, "Location Id", "0");
        Set(added, locations, "Bin Id", Id(fixture.Bin3));
        Set(added, locations, "Bin Name", bin3[Column(bins, "Bin Name")]);
        Set(added, locations, "Location", bin3[Column(bins, "Full Name")]);
        Set(added, locations, "Original Quantity (do not edit)", "0");
        Set(added, locations, SnapshotHeading, string.Empty);
        Set(added, locations, "Quantity", "10");
        locations.Rows.Add(added);
        SetQuantity(locations, fixture.BatchId, 0, 30);

        var preview = Preview(service, XlsxFile.Write(workbook));

        Assert.Equal(0, preview.ErrorCount);
        Assert.True(preview.CanApply, preview.SummaryText);
        var applied = service.ApplyImport(TestData.Owner, preview);
        Assert.True(applied.Ok, applied.Error);
        Assert.Equal(100d, Total(fixture.BatchId, test));
        Assert.Equal(70d, Assigned(fixture.BatchId, test));
        Assert.Equal(1L, Count(test, "physical_audit_locations WHERE bin_id=" + fixture.Bin3));
        Assert.Equal(30d, Total(fixture.BatchId, test) - Assigned(fixture.BatchId, test));
    }

    [Fact]
    public void New_Line_Reactivates_The_Stable_Historical_Bin_Row()
    {
        using var test = new TestDatabase();
        var fixture = SeedLocation(test);
        Execute(test, @"
INSERT INTO physical_audit_locations(bin_id,batch_id,book_qty_base,assigned_qty_base,active)
VALUES(@binId,@batchId,7,7,0);", new { binId = fixture.Bin3, batchId = fixture.BatchId });
        var historicalId = Convert.ToInt32(Scalar(test, @"
SELECT id FROM physical_audit_locations WHERE bin_id=@binId AND batch_id=@batchId;",
            new { binId = fixture.Bin3, batchId = fixture.BatchId }));
        var service = Service(test);
        var workbook = ExportWorkbook(service);
        var locations = workbook.Sheet("Locations")!;
        var bins = workbook.Sheet("Bins")!;
        var bin3 = bins.Rows.Single(row => row.Count > 0 && row[Column(bins, "Bin Id")] == Id(fixture.Bin3));
        var source = locations.Rows.Single(row => row.Count > 0
            && row[Column(locations, "Batch Id")] == Id(fixture.BatchId)
            && row[Column(locations, "Bin Id")] == Id(fixture.Bin1));
        var added = new List<string>(source);
        Set(added, locations, "Location Id", "0");
        Set(added, locations, "Bin Id", Id(fixture.Bin3));
        Set(added, locations, "Bin Name", bin3[Column(bins, "Bin Name")]);
        Set(added, locations, "Location", bin3[Column(bins, "Full Name")]);
        Set(added, locations, "Original Quantity (do not edit)", "0");
        Set(added, locations, SnapshotHeading, string.Empty);
        Set(added, locations, "Quantity", "10");
        locations.Rows.Add(added);
        SetQuantity(locations, fixture.BatchId, fixture.Bin1, 30);

        var preview = Preview(service, XlsxFile.Write(workbook));
        Assert.Equal(0, preview.ErrorCount);
        Assert.True(preview.CanApply, preview.SummaryText);
        var applied = service.ApplyImport(TestData.Owner, preview);

        Assert.True(applied.Ok, applied.Error);
        Assert.Equal(100d, Total(fixture.BatchId, test));
        Assert.Equal(60d, Assigned(fixture.BatchId, test));
        Assert.Equal(10d, LocationQuantity(historicalId, test));
        Assert.Equal(1L, Count(test, "physical_audit_locations WHERE id=" + historicalId + " AND active=1"));
    }

    [Fact]
    public void Malformed_New_Location_Id_Is_Refused_Not_Treated_As_New()
    {
        using var test = new TestDatabase();
        var fixture = SeedLocation(test);
        var service = Service(test);
        var workbook = ExportWorkbook(service);
        var locations = workbook.Sheet("Locations")!;
        var bins = workbook.Sheet("Bins")!;
        var bin3 = bins.Rows.Single(row => row.Count > 0 && row[Column(bins, "Bin Id")] == Id(fixture.Bin3));
        var source = locations.Rows.Single(row => row.Count > 0
            && row[Column(locations, "Batch Id")] == Id(fixture.BatchId)
            && row[Column(locations, "Bin Id")] == Id(fixture.Bin1));
        var added = new List<string>(source);
        Set(added, locations, "Location Id", "-1");
        Set(added, locations, "Bin Id", Id(fixture.Bin3));
        Set(added, locations, "Bin Name", bin3[Column(bins, "Bin Name")]);
        Set(added, locations, "Location", bin3[Column(bins, "Full Name")]);
        Set(added, locations, "Original Quantity (do not edit)", "0");
        Set(added, locations, SnapshotHeading, string.Empty);
        Set(added, locations, "Quantity", "10");
        locations.Rows.Add(added);
        SetQuantity(locations, fixture.BatchId, 0, 30);

        var preview = Preview(service, XlsxFile.Write(workbook));

        Assert.True(preview.ErrorCount > 0);
        Assert.Contains(preview.Rows, row => row.IsError && row.Message.Contains("IDs", StringComparison.Ordinal));
        Assert.False(service.ApplyImport(TestData.Owner, preview).Ok);
        Assert.Equal(2L, Count(test, "physical_audit_locations"));
        Assert.Equal(100d, Total(fixture.BatchId, test));
    }

    [Fact]
    public void New_Row_Rejects_NonNumeric_Original_Quantity()
    {
        using var test = new TestDatabase();
        var fixture = SeedLocation(test);
        var service = Service(test);
        var workbook = ExportWorkbook(service);
        var locations = workbook.Sheet("Locations")!;
        var bins = workbook.Sheet("Bins")!;
        var bin3 = bins.Rows.Single(row => row.Count > 0 && row[Column(bins, "Bin Id")] == Id(fixture.Bin3));
        var source = locations.Rows.Single(row => row.Count > 0
            && row[Column(locations, "Batch Id")] == Id(fixture.BatchId)
            && row[Column(locations, "Bin Id")] == Id(fixture.Bin1));
        var added = new List<string>(source);
        Set(added, locations, "Location Id", "0");
        Set(added, locations, "Bin Id", Id(fixture.Bin3));
        Set(added, locations, "Bin Name", bin3[Column(bins, "Bin Name")]);
        Set(added, locations, "Location", bin3[Column(bins, "Full Name")]);
        Set(added, locations, "Original Quantity (do not edit)", "not-a-number");
        Set(added, locations, SnapshotHeading, string.Empty);
        Set(added, locations, "Quantity", "10");
        locations.Rows.Add(added);
        SetQuantity(locations, fixture.BatchId, 0, 30);

        var preview = Preview(service, XlsxFile.Write(workbook));

        Assert.True(preview.ErrorCount > 0);
        Assert.Contains(preview.Rows, row => row.IsError && row.Message.Contains("Original Quantity", StringComparison.Ordinal));
        Assert.False(service.ApplyImport(TestData.Owner, preview).Ok);
        Assert.Equal(2L, Count(test, "physical_audit_locations"));
        Assert.Equal(100d, Total(fixture.BatchId, test));
    }

    [Fact]
    public void New_Row_Cannot_Use_A_Closed_Batch()
    {
        using var test = new TestDatabase();
        var fixture = SeedLocation(test);
        Execute(test, "UPDATE physical_audit_locations SET active=0 WHERE batch_id=@id;", new { id = fixture.BatchId });
        Execute(test, "UPDATE batches SET active=0 WHERE id=@id;", new { id = fixture.BatchId });
        var service = Service(test);
        var workbook = ExportWorkbook(service);
        var locations = workbook.Sheet("Locations")!;
        var bins = workbook.Sheet("Bins")!;
        var bin3 = bins.Rows.Single(row => row.Count > 0 && row[Column(bins, "Bin Id")] == Id(fixture.Bin3));
        var source = locations.Rows.Single(row => row.Count > 0
            && row[Column(locations, "Batch Id")] == Id(fixture.BatchId)
            && row[Column(locations, "Bin Id")] == Id(fixture.Bin1));
        var added = new List<string>(source);
        Set(added, locations, "Location Id", "0");
        Set(added, locations, "Bin Id", Id(fixture.Bin3));
        Set(added, locations, "Bin Name", bin3[Column(bins, "Bin Name")]);
        Set(added, locations, "Location", bin3[Column(bins, "Full Name")]);
        Set(added, locations, "Row Active", "1");
        Set(added, locations, "Batch Active", "1");
        Set(added, locations, "Original Quantity (do not edit)", "0");
        Set(added, locations, SnapshotHeading, string.Empty);
        Set(added, locations, "Quantity", "100");
        locations.Rows.Add(added);

        var preview = Preview(service, XlsxFile.Write(workbook));

        Assert.True(preview.ErrorCount > 0);
        Assert.False(preview.CanApply);
        Assert.False(service.ApplyImport(TestData.Owner, preview).Ok);
        Assert.Equal(100d, Total(fixture.BatchId, test));
        Assert.Equal(0L, Count(test, "physical_audit_locations WHERE batch_id=" + fixture.BatchId + " AND active=1"));
    }

    [Fact]
    public void Numeric_Flag_Equivalence_Cannot_Exclude_A_Current_Row()
    {
        using var test = new TestDatabase();
        var fixture = SeedLocation(test);
        var service = Service(test);
        var workbook = ExportWorkbook(service);
        var locations = workbook.Sheet("Locations")!;
        var bin1 = locations.Rows.Single(row => row.Count > 0
            && row[Column(locations, "Batch Id")] == Id(fixture.BatchId)
            && row[Column(locations, "Bin Id")] == Id(fixture.Bin1));
        Set(bin1, locations, "Row Active", "1.0");
        SetQuantity(locations, fixture.BatchId, fixture.Bin2, 10);
        SetQuantity(locations, fixture.BatchId, 0, 90);

        var preview = Preview(service, XlsxFile.Write(workbook));

        Assert.True(preview.ErrorCount > 0);
        Assert.False(preview.CanApply);
        Assert.False(service.ApplyImport(TestData.Owner, preview).Ok);
        Assert.Equal(40d, LocationQuantity(fixture.Location1, test));
        Assert.Equal(20d, LocationQuantity(fixture.Location2, test));
        Assert.Equal(100d, Total(fixture.BatchId, test));
    }

    [Fact]
    public void Legacy_Negative_Unassigned_Is_Preserved_But_Cannot_Be_Edited()
    {
        using var test = new TestDatabase();
        var fixture = SeedLocation(test);
        Execute(test, "DELETE FROM physical_audit_locations WHERE batch_id=@id;", new { id = fixture.BatchId });
        Execute(test, "UPDATE batches SET qty_base=-5 WHERE id=@id;", new { id = fixture.BatchId });
        var service = Service(test);
        var workbook = ExportWorkbook(service);

        var preview = Preview(service, XlsxFile.Write(workbook));
        Assert.Equal(0, preview.ErrorCount);
        Assert.False(preview.CanApply);
        Assert.Contains(preview.Rows, row => row.IsSame && row.Key.Contains("Unassigned", StringComparison.Ordinal));

        SetQuantity(workbook.Sheet("Locations")!, fixture.BatchId, 0, -4);
        var edited = Preview(service, XlsxFile.Write(workbook));
        Assert.True(edited.ErrorCount > 0);
        Assert.False(edited.CanApply);
        Assert.Equal(-5d, Total(fixture.BatchId, test));
    }

    private const string SnapshotHeading = "Snapshot (do not edit)";

    private static LocationStockWorkbookService Service(TestDatabase test) =>
        new(test.Database, test.Audit, test.Log);

    private static XlsxWorkbook ExportWorkbook(LocationStockWorkbookService service)
    {
        var result = service.Export(TestData.Owner);
        Assert.True(result.Ok, result.Error);
        return XlsxFile.Read(result.Value!);
    }

    private static LocationStockImportPreview Preview(LocationStockWorkbookService service, byte[] bytes)
    {
        var result = service.PreviewImport(TestData.Owner, bytes);
        Assert.True(result.Ok, result.Error);
        return result.Value!;
    }

    private static int Column(XlsxSheet sheet, string heading) =>
        CsvReader.HeaderMap(sheet.Rows[0])[CsvReader.Normalise(heading)];

    private static string Id(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static void Set(List<string> row, XlsxSheet sheet, string heading, string value) =>
        row[Column(sheet, heading)] = value;

    private static void SetQuantity(XlsxSheet sheet, int batchId, int binId, double quantity)
    {
        var row = sheet.Rows.SingleOrDefault(row => row.Count > 0
            && row[Column(sheet, "Batch Id")] == Id(batchId)
            && row[Column(sheet, "Bin Id")] == Id(binId));
        Assert.NotNull(row);
        row![Column(sheet, "Quantity")] = quantity.ToString("0.###", CultureInfo.InvariantCulture);
    }

    private static double Quantity(XlsxSheet sheet, int batchId, int binId)
    {
        var row = sheet.Rows.Single(row => row.Count > 0
            && row[Column(sheet, "Batch Id")] == Id(batchId)
            && row[Column(sheet, "Bin Id")] == Id(binId));
        return double.Parse(row[Column(sheet, "Quantity")], CultureInfo.InvariantCulture);
    }

    private static LocationFixture SeedLocation(TestDatabase test)
    {
        var productId = TestData.AddProduct(test, batchQty: 100, name: "Part6 medicine");
        var batchId = Convert.ToInt32(Scalar(test, "SELECT id FROM batches WHERE product_id=@id;", new { id = productId }));
        return test.Database.Tx(connection =>
        {
            test.Database.Execute(connection, @"
INSERT INTO physical_audit_cabinets(name,sort_order,active) VALUES('Part6 cabinet',1,1);");
            var cabinetId = (int)test.Database.NextId(connection);
            test.Database.Execute(connection, @"
INSERT INTO physical_audit_rows(cabinet_id,row_number,active,sort_order) VALUES(@cabinetId,1,1,1);",
                new { cabinetId });
            var rowId = (int)test.Database.NextId(connection);
            var columnIds = new List<int>();
            foreach (var number in new[] { 1, 2, 3 })
            {
                test.Database.Execute(connection, @"
INSERT INTO physical_audit_columns(cabinet_id,column_number,active,sort_order) VALUES(@cabinetId,@number,1,@number);",
                    new { cabinetId, number });
                columnIds.Add((int)test.Database.NextId(connection));
            }
            var binIds = new List<int>();
            foreach (var columnId in columnIds)
            {
                test.Database.Execute(connection, @"
INSERT INTO physical_audit_bins(cabinet_id,row_id,column_id,active) VALUES(@cabinetId,@rowId,@columnId,1);",
                    new { cabinetId, rowId, columnId });
                binIds.Add((int)test.Database.NextId(connection));
            }
            foreach (var pair in new[] { (Bin: binIds[0], Quantity: 40d), (Bin: binIds[1], Quantity: 20d) })
            {
                test.Database.Execute(connection, @"
INSERT INTO physical_audit_locations(bin_id,batch_id,book_qty_base,assigned_qty_base,active)
VALUES(@binId,@batchId,@quantity,@quantity,1);",
                    new { binId = pair.Bin, batchId, quantity = pair.Quantity });
            }
            var locationIds = test.Database.Query<int>(connection, @"
SELECT id FROM physical_audit_locations WHERE batch_id=@batchId ORDER BY bin_id;", new { batchId });
            return new LocationFixture
            {
                BatchId = batchId, Bin1 = binIds[0], Bin2 = binIds[1], Bin3 = binIds[2],
                Location1 = locationIds[0], Location2 = locationIds[1]
            };
        });
    }

    private static object? Scalar(TestDatabase test, string sql, object? parameters = null)
    {
        using var connection = test.Database.Open();
        return test.Database.Scalar(connection, sql, parameters);
    }

    private static void Execute(TestDatabase test, string sql, object? parameters = null) =>
        test.Database.Tx(connection => test.Database.Execute(connection, sql, parameters));

    private static long Count(TestDatabase test, string where)
    {
        var split = where.IndexOf(' ');
        if (split < 0)
            return Convert.ToInt64(Scalar(test, $"SELECT COUNT(1) FROM {where};"));
        var table = where[..split];
        var condition = where[(split + 1)..];
        return Convert.ToInt64(Scalar(test, $"SELECT COUNT(1) FROM {table} {condition};"));
    }

    private static double Total(int batchId, TestDatabase test) =>
        Convert.ToDouble(Scalar(test, "SELECT qty_base FROM batches WHERE id=@id;", new { id = batchId }));

    private static double Assigned(int batchId, TestDatabase test) =>
        Convert.ToDouble(Scalar(test, @"SELECT COALESCE(SUM(assigned_qty_base),0) FROM physical_audit_locations
WHERE batch_id=@batchId AND active=1;", new { batchId }));

    private static double LocationQuantity(int locationId, TestDatabase test) =>
        Convert.ToDouble(Scalar(test, "SELECT assigned_qty_base FROM physical_audit_locations WHERE id=@id;",
            new { id = locationId }));

    private sealed class LocationFixture
    {
        public int BatchId { get; init; }
        public int Bin1 { get; init; }
        public int Bin2 { get; init; }
        public int Bin3 { get; init; }
        public int Location1 { get; init; }
        public int Location2 { get; init; }
    }
}
