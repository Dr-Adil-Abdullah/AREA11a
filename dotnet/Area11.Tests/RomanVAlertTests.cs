using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

public sealed class RomanVAlertTests
{
    [Fact]
    public void ShelfLevelsUseProductTotalsAndKeepSeparateKeys()
    {
        using var db = new TestDatabase();
        var low = TestData.AddProduct(db, batchQty: 0.5, name: "Low");
        var zero = TestData.AddProduct(db, batchQty: 0, name: "Empty");
        var minus = TestData.AddProduct(db, batchQty: -1, name: "Legacy minus");
        var report = TestData.Alerts(db).Report(TestData.Owner);
        var shelves = report.Live.Where(a => a.StockLevel > 0).ToDictionary(a => a.Key);
        Assert.Equal(1, shelves[$"lowstock:{low}"].StockLevel);
        Assert.Equal(2, shelves[$"lowstock:{zero}"].StockLevel);
        Assert.Equal(3, shelves[$"negstock:{minus}"].StockLevel);
        Assert.False(shelves[$"lowstock:{zero}"].IsUrgentBell);
        Assert.True(shelves[$"negstock:{minus}"].IsUrgentBell);
    }

    [Fact]
    public void BadgeCountsAreLiveLinesNotFoldedQuantitiesOrDismissalRights()
    {
        var report = new AlertReport();
        report.Live.Add(new AlertItem { Type = "expired", Count = 12 });
        report.Live.Add(new AlertItem { Type = "expiry_soon" });
        report.Live.Add(new AlertItem { Type = "shift_opening_difference" });
        report.Ended.Add(new AlertItem { Type = "negstock", Ended = true });
        Assert.Equal(2, report.InformationCount);
        Assert.Equal(1, report.UrgentCount);
        Assert.True(report.Live[0].IsSerious);
        Assert.True(report.Live[1].IsLight);
    }

    [Fact]
    public void DiaryReadsDatedPositiveShelfBatchesInDateOrderAcrossMedicines()
    {
        using var db = new TestDatabase();
        TestData.AddProduct(db, name: "Diary A");
        var earlier = TestData.AddProduct(db, name: "Diary Z");
        TestData.AddProduct(db, name: "Diary empty", batchQty: 0);
        db.Database.Tx(c => db.Database.Execute(c,
            "UPDATE batches SET expiry_date = NULL, expiry_ym = '2020-02' WHERE product_id = @earlier;", new { earlier }));
        var stock = new StockService(db.Database, db.Audit, db.Settings, TestData.Permissions(db), db.Log);
        var diary = stock.ExpiryDiary(TestData.Owner);
        Assert.True(diary.Ok, diary.Error);
        var rows = diary.Value!.Where(r => r.Medicine.StartsWith("Diary ")).ToList();
        Assert.Equal(new[] { "Diary Z", "Diary A" }, rows.Select(r => r.Medicine));
        Assert.Equal("2020-02-29", rows[0].ExpiryDate);
        Assert.Equal("EXPIRED", rows[0].Band);
        Assert.False(stock.ExpiryDiary(null).Ok);
    }
}
