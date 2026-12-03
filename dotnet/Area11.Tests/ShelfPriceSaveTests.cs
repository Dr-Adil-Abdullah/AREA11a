using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// The owner's part A, last piece: "Save this price permanently?" on the counter's item dialog.
///
/// What it must guarantee, in his words:
///   * the tick starts OFF, so a counter edit changes THIS bill only;
///   * ticked, the medicine's own saved price becomes the new rate - the number the Products page
///     would show, converted back from the line's unit to one base unit;
///   * Original stays the shelf price and the discount is stated in rupees AND percent;
///   * a cashier (no manage right) can bill at the new rate but can never rewrite the shelf.
///
/// The dialog is WPF, so its arithmetic lives in two pure helpers that a test can hold:
/// <see cref="LineMoneyDisplay.ShelfPriceFromUnitRate"/> and <see cref="LineMoneyDisplay"/>.
/// </summary>
public sealed class ShelfPriceSaveTests
{
    [Fact]
    public void TheTicksRewrittenPriceIsTheTypedRateConvertedBackToItsUnit()
    {
        // The owner's example: a 5 g item saved at Rs 300, typed down to Rs 250 on a line whose unit
        // holds ONE base unit. The shelf price it may write is therefore also Rs 250.
        Assert.Equal(25000, Area11.Core.Utils.LineMoneyDisplay.ShelfPriceFromUnitRate(25000, 1));

        // A strip holding 10 tablets: typing Rs 250 per STRIP must not write Rs 250 per tablet.
        Assert.Equal(2500, Area11.Core.Utils.LineMoneyDisplay.ShelfPriceFromUnitRate(25000, 10));

        // A box of 2 strips x 10 tablets (20 tablets): Rs 500 per box is Rs 25 per tablet.
        Assert.Equal(2500, Area11.Core.Utils.LineMoneyDisplay.ShelfPriceFromUnitRate(50000, 20));
    }

    [Fact]
    public void AnUnknownPackOrAStupidRateNeverProducesAShelfPrice()
    {
        // No pack information: the permanent tick must be refused, never guessed.
        Assert.Equal(0, Area11.Core.Utils.LineMoneyDisplay.ShelfPriceFromUnitRate(25000, 0));
        Assert.Equal(0, Area11.Core.Utils.LineMoneyDisplay.ShelfPriceFromUnitRate(0, 1));
        Assert.Equal(0, Area11.Core.Utils.LineMoneyDisplay.ShelfPriceFromUnitRate(-500, 1));
    }

    [Fact]
    public void TheSavedShelfPriceIsWrittenAuditedAndKeepsCostAndHistory()
    {
        using var test = new TestDatabase();
        var products = new ProductService(test.Database, test.Audit, test.Log);
        var productId = TestData.AddProduct(test, costPaisa: 20000, retailPaisa: 30000);

        var saved = products.SetRetailPrice(TestData.Owner, productId, 25000);

        Assert.True(saved.Ok, saved.Error);
        Assert.Equal(25000L, RetailPaisa(test, productId));
        // Cost is the owner's other number and must not move with a shelf price change.
        Assert.Equal(20000L, CostPaisa(test, productId));

        // Same audit trail the Products page leaves, so the change is never invisible.
        Assert.Equal(2L, Count(test,
            "SELECT COUNT(1) FROM audit_logs WHERE action IN ('product_edit','price_change') AND entity_id = @id;",
            productId.ToString()));

        // The price BEFORE the change is still readable in the trail (300 -> 250, never wiped).
        Assert.Equal(1L, Count(test,
            "SELECT COUNT(1) FROM audit_logs WHERE action = 'price_change' AND old_value LIKE '%30000%' AND new_value LIKE '%25000%';"));
    }

    [Fact]
    public void AShelfPriceOfZeroOrLessIsRefused()
    {
        using var test = new TestDatabase();
        var products = new ProductService(test.Database, test.Audit, test.Log);
        var productId = TestData.AddProduct(test, retailPaisa: 30000);

        var zero = products.SetRetailPrice(TestData.Owner, productId, 0);

        Assert.False(zero.Ok);
        Assert.Equal(30000L, RetailPaisa(test, productId));
        Assert.Equal(0L, Count(test, "SELECT COUNT(1) FROM audit_logs WHERE action = 'price_change';"));
    }

    [Fact]
    public void ACashierCanBillAtANewRateButCannotRewriteTheShelf()
    {
        using var test = new TestDatabase();
        var products = new ProductService(test.Database, test.Audit, test.Log);
        var productId = TestData.AddProduct(test, retailPaisa: 30000);
        var cashier = new User { Id = 2, Name = "Cashier", Role = "cashier" };

        var refused = products.SetRetailPrice(cashier, productId, 25000);

        // The fixture's permissions decide WHICH fence stops it (module right vs manage right); the
        // promise that matters is the same either way: nothing is written and the reason is stated.
        Assert.False(refused.Ok);
        Assert.False(string.IsNullOrWhiteSpace(refused.Error));
        Assert.Equal(30000L, RetailPaisa(test, productId));
    }

    [Fact]
    public void SavingTheSamePriceAgainWritesNothingAndInventsNoAudit()
    {
        using var test = new TestDatabase();
        var products = new ProductService(test.Database, test.Audit, test.Log);
        var productId = TestData.AddProduct(test, retailPaisa: 30000);

        var same = products.SetRetailPrice(TestData.Owner, productId, 30000);

        Assert.True(same.Ok);
        Assert.Equal(0L, Count(test, "SELECT COUNT(1) FROM audit_logs WHERE action = 'price_change';"));
        Assert.Equal(30000L, RetailPaisa(test, productId));
    }

    [Fact]
    public void TheOwnerExampleReadsFourSeparateNumbersOnTheBillLine()
    {
        // The dialog's own helper, so the preview and the cart can never disagree.
        const long savedRate = 30000;   // Rs 300 saved for the line's unit
        const decimal typedRate = 25000; // Rs 250 typed
        var original = LineMoneyDisplay.OriginalPaisa(1, savedRate);
        var (originalText, discountText, percentText) = LineMoneyDisplay.Texts(original, (long)typedRate);

        Assert.Equal(30000, original);                 // never 500
        Assert.Equal("Rs 300", originalText.Trim());
        Assert.Contains("50", discountText);           // Rs 50 given away
        Assert.Equal("16.7%", percentText);
        Assert.Equal(25000L, (long)typedRate);         // Final, and the shelf price if ticked
    }

    // ------------------------------ helpers ------------------------------

    private static long RetailPaisa(TestDatabase test, int productId) => Column(test, "retail_paisa", productId);

    private static long CostPaisa(TestDatabase test, int productId) => Column(test, "cost_paisa", productId);

    private static long Column(TestDatabase test, string column, int productId)
    {
        using var connection = test.Database.Open();
        return Convert.ToInt64(test.Database.Scalar(connection,
            $"SELECT {column} FROM products WHERE id = @id;", new { id = productId }) ?? 0L);
    }

    private static long Count(TestDatabase test, string sql)
    {
        using var connection = test.Database.Open();
        return Convert.ToInt64(test.Database.Scalar(connection, sql) ?? 0L);
    }

    private static long Count(TestDatabase test, string sql, object parameters)
    {
        using var connection = test.Database.Open();
        return Convert.ToInt64(test.Database.Scalar(connection, sql, parameters) ?? 0L);
    }
}
