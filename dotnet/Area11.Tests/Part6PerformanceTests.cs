using System.Diagnostics;
using System.Globalization;
using System.IO;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;
using Xunit.Abstractions;

namespace Area11.Tests;

/// <summary>
/// Synthetic scale benchmark only. It does not assert a machine-speed target and does not use a
/// real shop database. CI can persist the numeric report through AREA11_PART6_REPORT.
/// </summary>
public sealed class Part6PerformanceTests
{
    private const int CabinetCount = 100;
    private const int RowCount = 2;
    private const int ColumnCount = 5;
    private const int ProductCount = 1000;

    private readonly ITestOutputHelper _output;

    public Part6PerformanceTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void LargeSyntheticData_ReportsPosCabinetAndCountElapsedMilliseconds()
    {
        using var test = new TestDatabase();
        var binIds = SeedLargeFixture(test);
        var products = new ProductService(test.Database, test.Audit, test.Log,
            permissions: TestData.Permissions(test), settings: test.Settings);
        var audit = new PhysicalAuditService(test.Database, test.Audit, test.Settings,
            TestData.Permissions(test), test.Log);

        var posWatch = Stopwatch.StartNew();
        var pos = products.Search(TestData.Owner, "Synthetic 0500", purpose: ProductReadPurpose.Counter);
        posWatch.Stop();
        Assert.True(pos.Ok, pos.Error);
        Assert.NotEmpty(pos.Value);

        var cabinetWatch = Stopwatch.StartNew();
        var cabinetBoard = audit.LoadBoard(TestData.Owner);
        cabinetWatch.Stop();
        Assert.True(cabinetBoard.Ok, cabinetBoard.Error);
        Assert.Equal(CabinetCount, cabinetBoard.Value!.Cabinets.Count);

        var started = audit.StartRun(TestData.Owner, new PhysicalAuditRunInput { RunDate = Clock.Today() });
        Assert.True(started.Ok, started.Error);
        Assert.NotNull(started.Value);
        var countWatch = Stopwatch.StartNew();
        var countBoard = audit.LoadBoard(TestData.Owner, started.Value!.Id);
        countWatch.Stop();
        Assert.True(countBoard.Ok, countBoard.Error);
        Assert.NotNull(countBoard.Value);

        var binCount = CabinetCount * RowCount * ColumnCount;
        var report = string.Join("; ", new[]
        {
            $"fixture=cabinets:{CabinetCount},bins:{binCount},products:{ProductCount},batches:{ProductCount},locations:{ProductCount}",
            $"POS_search_ms={posWatch.Elapsed.TotalMilliseconds.ToString("F3", CultureInfo.InvariantCulture)}",
            $"cabinet_screen_ms={cabinetWatch.Elapsed.TotalMilliseconds.ToString("F3", CultureInfo.InvariantCulture)}",
            $"count_screen_ms={countWatch.Elapsed.TotalMilliseconds.ToString("F3", CultureInfo.InvariantCulture)}",
            $"scope=synthetic isolated TestDatabase; not owner-PC/WPF manual validation"
        });
        _output.WriteLine(report);
        Console.WriteLine(report);
        var reportPath = Environment.GetEnvironmentVariable("AREA11_PART6_REPORT");
        if (!string.IsNullOrWhiteSpace(reportPath))
        {
            var folder = Path.GetDirectoryName(reportPath);
            if (!string.IsNullOrWhiteSpace(folder)) Directory.CreateDirectory(folder);
            File.WriteAllText(reportPath, report + Environment.NewLine);
        }
        Assert.True(binIds.Count == binCount);
    }

    private static List<int> SeedLargeFixture(TestDatabase test)
    {
        return test.Database.Tx(connection =>
        {
            var binIds = new List<int>(CabinetCount * RowCount * ColumnCount);
            for (var cabinet = 1; cabinet <= CabinetCount; cabinet++)
            {
                test.Database.Execute(connection, @"
INSERT INTO physical_audit_cabinets(name,sort_order,active) VALUES(@name,@cabinet,1);",
                    new { name = $"Synthetic cabinet {cabinet:D3}", cabinet });
                var cabinetId = (int)test.Database.NextId(connection);
                var rowIds = new List<int>();
                for (var row = 1; row <= RowCount; row++)
                {
                    test.Database.Execute(connection, @"
INSERT INTO physical_audit_rows(cabinet_id,row_number,active,sort_order) VALUES(@cabinetId,@row,1,@row);",
                        new { cabinetId, row });
                    rowIds.Add((int)test.Database.NextId(connection));
                }
                var columnIds = new List<int>();
                for (var column = 1; column <= ColumnCount; column++)
                {
                    test.Database.Execute(connection, @"
INSERT INTO physical_audit_columns(cabinet_id,column_number,active,sort_order) VALUES(@cabinetId,@column,1,@column);",
                        new { cabinetId, column });
                    columnIds.Add((int)test.Database.NextId(connection));
                }
                foreach (var rowId in rowIds)
                foreach (var columnId in columnIds)
                {
                    test.Database.Execute(connection, @"
INSERT INTO physical_audit_bins(cabinet_id,row_id,column_id,active) VALUES(@cabinetId,@rowId,@columnId,1);",
                        new { cabinetId, rowId, columnId });
                    binIds.Add((int)test.Database.NextId(connection));
                }
            }

            for (var number = 1; number <= ProductCount; number++)
            {
                var name = $"Synthetic {number:D4}";
                test.Database.Execute(connection, @"
INSERT INTO products(name,base_unit,box_strips,strip_tablets,cost_paisa,retail_paisa,vip_paisa,doctor_paisa,
    reorder_level,active,created_at,updated_at)
VALUES(@name,'tablet',1,10,1000,1200,0,0,5,1,@at,@at);", new { name, at = Clock.Now() });
                var productId = (int)test.Database.NextId(connection);
                var batchNo = $"B-{number:D4}";
                test.Database.Execute(connection, @"
INSERT INTO batches(product_id,batch_no,expiry_date,expiry_ym,qty_base,cost_paisa,retail_paisa,is_sample,active,created_at)
VALUES(@productId,@batchNo,'2027-06-30','2027-06',10,1000,1200,0,1,@at);",
                    new { productId, batchNo, at = Clock.Now() });
                var batchId = (int)test.Database.NextId(connection);
                var binId = binIds[(number - 1) % binIds.Count];
                test.Database.Execute(connection, @"
INSERT INTO physical_audit_locations(bin_id,batch_id,book_qty_base,assigned_qty_base,active)
VALUES(@binId,@batchId,4,4,1);", new { binId, batchId });
            }
            return binIds;
        });
    }
}
