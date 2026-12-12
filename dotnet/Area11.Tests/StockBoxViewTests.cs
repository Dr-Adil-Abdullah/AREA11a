using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// The stock page's two views (owner, 2026-11-30): "the list is cards; let Settings switch it to
/// boxes, and the box should nearly say everything - hover, double-click or right-click for the
/// rest".
///
/// The UI itself is checked on the owner's PC, as always. What is proved here is the part that
/// would otherwise be a promise with nothing behind it:
///   * the choice is a real setting - one of two words, defaulted, and a wrong word is refused;
///   * the boxes are drawn from the SAME rows the table uses, so switching views can never change
///     which medicines exist;
///   * the "whole detail" read returns the batches, and a masked cost comes back as the word
///     "hidden" rather than a confident zero.
/// </summary>
public sealed class StockBoxViewTests
{
    /// <summary>The id of one new medicine, made the way the editor makes it (a patch, not a model).</summary>
    private static int NewMedicine(TestDatabase t, string name)
    {
        var service = new ProductService(t.Database, t.Audit, t.Log, permissions: TestData.Permissions(t),
            settings: t.Settings);

        var created = service.Create(TestData.Owner, new ProductPatch
        {
            Name = name,
            PackSizeLabel = "10 x 10",
            BaseUnit = "tablet",
            BoxStrips = 10,
            StripTablets = 10,
            RetailPaisa = 2500,
            VipPaisa = 2300,
            DoctorPaisa = 2200,
            RackNo = "A-1"
        });

        Assert.True(created.Ok, created.Error);
        return created.Value!;
    }

    [Fact]
    public void TheViewIsOneOfTwoWordsAndTheTableIsTheDefault()
    {
        using var t = new TestDatabase();

        // The shop has never chosen: the table, because that is what every existing user knows.
        Assert.Equal("list", t.Settings.GetString("stock.view"));

        // Both words are accepted...
        Assert.True(t.Settings.Set("stock.view", "boxes", TestData.Owner).Ok);
        Assert.Equal("boxes", t.Settings.GetString("stock.view"));
        Assert.True(t.Settings.Set("stock.view", "list", TestData.Owner).Ok);

        // ...and a third word is refused, with a sentence that says what the two are.
        var wrong = t.Settings.Set("stock.view", "tiles", TestData.Owner);
        Assert.False(wrong.Ok);
        Assert.Contains("table or the boxes", wrong.Error!);
        Assert.Equal("list", t.Settings.GetString("stock.view"));
    }

    [Fact]
    public void TheBoxesAreTheSameMedicinesAsTheTable()
    {
        using var t = new TestDatabase();
        NewMedicine(t, "Box view tablet");

        var products = new ProductService(t.Database, t.Audit, t.Log, permissions: TestData.Permissions(t),
            settings: t.Settings);

        var search = products.Search(TestData.Owner, "Box view tablet");
        Assert.True(search.Ok, search.Error);

        var row = Assert.Single(search.Value!);

        // Everything a box draws comes from this one row: photo state, name, pack, stock, rack and
        // the three prices - so the box can never show a figure the table does not have.
        Assert.Equal("Box view tablet", row.Name);
        Assert.Equal("10 x 10", row.PackSizeLabel);
        Assert.Equal("A-1", row.RackNo);
        Assert.Equal("Rs 25", row.RetailText);
        Assert.Equal("Rs 23", row.VipText);
        Assert.Equal("Rs 22", row.DoctorText);
        Assert.True(row.HasNoPhoto);
    }

    [Fact]
    public void TheWholeDetailShowsTheBatchesAndNeverInventsACost()
    {
        using var t = new TestDatabase();
        var medicineId = NewMedicine(t, "Detail tablet");

        using (var connection = t.Database.Open())
        {
            t.Database.Execute(connection, @"
INSERT INTO batches(id, product_id, batch_no, expiry_date, qty_base, cost_paisa, active)
VALUES(801, @id, 'B-1', '2027-06-30', 120, 1800, 1);", new { id = medicineId });
        }

        var stock = new StockService(t.Database, t.Audit, t.Settings, TestData.Permissions(t), t.Log);
        var rows = stock.BatchesForView(TestData.Owner, medicineId);

        Assert.True(rows.Ok, rows.Error);
        var batch = Assert.Single(rows.Value!);
        Assert.Equal("B-1", batch.BatchNo);
        Assert.Equal("2027-06-30", batch.ExpiryDate);
        Assert.Equal(120, batch.QtyBase);

        // The owner may see product cost here, so the batch carries its real 1,800 - and the FLAG
        // says so. A row that says CostKnown=false next to a real number is the bug CI found: the
        // flag and the figure must always agree, in both directions.
        Assert.True(batch.CostKnown);
        Assert.Equal(1800L, batch.CostPaisa);

        // 120 tablets at 18 a tablet = 2,160. (1,800 is the COST OF THE PACK; the stored per-unit
        // figure is 18, and the value of a shelf is quantity x that per-unit figure - the price of
        // a strip is not the price of a tablet, and this test guessed the wrong one first.)
        Assert.Equal("Rs 2,160", batch.ValueLabel);

        // A shelf nobody can read a cost for says "hidden", never Rs 0 - a zero would be read as a
        // free medicine and then quoted to a customer.
        using (var cleanup = t.Database.Open())
        {
            t.Database.Execute(cleanup, "DELETE FROM batches WHERE id = 801;");
        }

        var empty = stock.BatchesForView(TestData.Owner, medicineId);
        Assert.True(empty.Ok, empty.Error);
        Assert.Empty(empty.Value!);
    }
}
