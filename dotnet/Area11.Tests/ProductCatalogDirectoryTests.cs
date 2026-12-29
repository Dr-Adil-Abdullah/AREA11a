using Area11.Core.Models;
using Area11.Core.Services;
using System.IO;
using Xunit;

namespace Area11.Tests;

/// <summary>Synthetic service regressions for the Stock catalog directory and its owner preference.</summary>
public sealed class ProductCatalogDirectoryTests
{
    private static ProductService Products(TestDatabase test) => new(test.Database, test.Audit, test.Log,
        permissions: TestData.Permissions(test), settings: test.Settings);

    private static List<Product> LoadDirectory(ProductService products, ProductCatalogFilter filter,
        ProductSortField sort = ProductSortField.Name,
        ProductSortDirection direction = ProductSortDirection.Ascending,
        string? term = null) =>
        LoadDirectory(products, filter, sort, direction, term, new DateTime(2026, 1, 15));

    private static List<Product> LoadDirectory(ProductService products, ProductCatalogFilter filter,
        ProductSortField sort, ProductSortDirection direction, string? term, DateTime asOf)
    {
        var result = products.CatalogDirectory(TestData.Owner, term, filter: filter, sortField: sort,
            direction: direction, asOfDate: asOf);
        Assert.True(result.Ok, result.Error);
        return result.Value!.Items;
    }

    private static int BatchId(TestDatabase test, int productId) => test.Database.Read(connection =>
        test.Database.QuerySingle<int>(connection, "SELECT id FROM batches WHERE product_id=@id;",
            new { id = productId }));

    [Fact]
    public void DirectoryFiltersAreIndependent_AndClosedHistoryIsExplicit()
    {
        using var test = new TestDatabase();
        var products = Products(test);
        var inStock = TestData.AddProduct(test, batchQty: 10, name: "Stock in stock");
        var outOfStock = TestData.AddProduct(test, batchQty: 0, name: "Stock out of stock");
        var closed = TestData.AddProduct(test, batchQty: 5, name: "Stock closed");
        Assert.True(products.SetProductActive(TestData.Owner, closed, false).Ok);

        Assert.Equal(new[] { inStock }, LoadDirectory(products, ProductCatalogFilter.InStock).Select(p => p.Id));
        Assert.Equal(new[] { outOfStock }, LoadDirectory(products, ProductCatalogFilter.OutOfStock).Select(p => p.Id));
        Assert.Equal(new[] { closed }, LoadDirectory(products, ProductCatalogFilter.ClosedProducts).Select(p => p.Id));
        Assert.Equal(new[] { inStock, outOfStock }, LoadDirectory(products, ProductCatalogFilter.AllProducts)
            .Select(p => p.Id).OrderBy(id => id));
        Assert.Equal(new[] { inStock }, LoadDirectory(products, ProductCatalogFilter.UnassignedLocation)
            .Select(p => p.Id));
        Assert.Equal(new[] { inStock, outOfStock }, LoadDirectory(products, ProductCatalogFilter.NeverSold)
            .Select(p => p.Id).OrderBy(id => id));
        Assert.All(LoadDirectory(products, ProductCatalogFilter.AllProducts), product => Assert.True(product.Active));
    }

    [Fact]
    public void DirectorySortUsesRetailAndNearestExpiry_AndLeavesMissingValuesLast()
    {
        using var test = new TestDatabase();
        var products = Products(test);
        var low = TestData.AddProduct(test, retailPaisa: 100, batchQty: 1, name: "Sort low");
        var high = TestData.AddProduct(test, retailPaisa: 300, batchQty: 1, name: "Sort high");
        var middle = TestData.AddProduct(test, retailPaisa: 200, batchQty: 1, name: "Sort middle");
        using (var connection = test.Database.Open())
        {
            test.Database.Execute(connection, "UPDATE batches SET expiry_date='2026-02-01',expiry_ym='2026-02' WHERE product_id=@id;",
                new { id = low });
            test.Database.Execute(connection, "UPDATE batches SET expiry_date='2026-01-01',expiry_ym='2026-01' WHERE product_id=@id;",
                new { id = high });
            test.Database.Execute(connection, "UPDATE batches SET expiry_date='',expiry_ym=NULL WHERE product_id=@id;",
                new { id = middle });
        }

        var byRetail = LoadDirectory(products, ProductCatalogFilter.AllProducts, ProductSortField.RetailPrice,
            ProductSortDirection.Descending, null);
        Assert.Equal(new[] { high, middle, low }, byRetail.Select(p => p.Id));
        var byExpiry = LoadDirectory(products, ProductCatalogFilter.AllProducts, ProductSortField.ExpiryDate,
            ProductSortDirection.Ascending, null);
        Assert.Equal(new[] { high, low, middle }, byExpiry.Select(p => p.Id));
        Assert.Equal("Never Sold", byExpiry.Single(p => p.Id == low).LastSoldLabel);
        Assert.Equal("—", byExpiry.Single(p => p.Id == middle).NearestExpiryLabel);
    }

    [Fact]
    public void DirectoryProjectsNetSoldAndLastValidPurchase_NotVoidPurchase()
    {
        using var test = new TestDatabase();
        var products = Products(test);
        var productId = TestData.AddProduct(test, batchQty: 20, name: "Stock metadata");
        var batchId = BatchId(test, productId);
        using (var connection = test.Database.Open())
        {
            test.Database.Execute(connection, "INSERT INTO sales(id,code,date,status) VALUES(900001,'TEST-S-1','2026-01-10','paid');");
            test.Database.Execute(connection, @"INSERT INTO sale_items(id,sale_id,product_id,batch_id,qty_base)
                VALUES(900001,900001,@productId,@batchId,10);", new { productId, batchId });
            test.Database.Execute(connection, @"INSERT INTO sale_returns(id,sale_id,sale_item_id,product_id,batch_id,qty_base,date)
                VALUES(900001,900001,900001,@productId,@batchId,3,'2026-01-11');", new { productId, batchId });
            test.Database.Execute(connection, "INSERT INTO purchases(id,code,date,status) VALUES(900001,'TEST-P-1','2026-02-01','paid');");
            test.Database.Execute(connection, @"INSERT INTO purchase_items(id,purchase_id,product_id,batch_id,qty_base)
                VALUES(900001,900001,@productId,@batchId,5);", new { productId, batchId });
            test.Database.Execute(connection, "INSERT INTO purchases(id,code,date,status) VALUES(900002,'TEST-P-2','2026-03-01','void');");
            test.Database.Execute(connection, @"INSERT INTO purchase_items(id,purchase_id,product_id,batch_id,qty_base)
                VALUES(900002,900002,@productId,@batchId,99);", new { productId, batchId });
            test.Database.Execute(connection, "INSERT INTO sales(id,code,date,status) VALUES(900002,'TEST-S-2','2026-01-12','paid');");
            test.Database.Execute(connection, @"INSERT INTO sale_items(id,sale_id,product_id,batch_id,qty_base)
                VALUES(900002,900002,@productId,@batchId,0);", new { productId, batchId });
            // A later batch closure does not erase the historical purchase date. Catalog metadata
            // is not the Purchase B active-batch rate-evidence query.
            test.Database.Execute(connection, "UPDATE batches SET active=0 WHERE id=@id;", new { id = batchId });
        }

        var row = Assert.Single(LoadDirectory(products, ProductCatalogFilter.AllProducts, term: "Stock metadata"));
        Assert.Equal(7d, row.TotalSoldBase, 3);
        Assert.StartsWith("2026-01-10", row.LastSoldDate);
        Assert.StartsWith("2026-02-01", row.LastPurchaseDate);
        Assert.DoesNotContain("2026-03-01", row.LastPurchaseDate);
    }

    [Fact]
    public void DirectoryLoadsWhenAggregateSumsAreEmpty()
    {
        using var test = new TestDatabase();
        var products = Products(test);
        var noSale = TestData.AddProduct(test, batchQty: 5, name: "No sale synthetic");
        var sold = TestData.AddProduct(test, batchQty: 20, name: "Sold without return synthetic");
        var batchId = BatchId(test, sold);
        using (var connection = test.Database.Open())
        {
            test.Database.Execute(connection, "INSERT INTO sales(id,code,date,status) VALUES(900001,'TEST-S-ZERO','2026-01-10','paid');");
            test.Database.Execute(connection, @"INSERT INTO sale_items(id,sale_id,product_id,batch_id,qty_base)
                VALUES(900001,900001,@productId,@batchId,4);", new { productId = sold, batchId });
        }

        // Empty SUM/COALESCE values are Int64 in SQLite. Both the gross-sale and return
        // projections must be REAL before Dapper maps them to double properties.
        var rows = LoadDirectory(products, ProductCatalogFilter.AllProducts);
        Assert.Equal(2, rows.Count);
        Assert.Equal(0d, rows.Single(product => product.Id == noSale).TotalSoldBase, 3);
        Assert.Equal(4d, rows.Single(product => product.Id == sold).TotalSoldBase, 3);
        Assert.Equal("Never Sold", rows.Single(product => product.Id == noSale).LastSoldLabel);
    }

    [Fact]
    public void StockViewPreferenceIsOwnerOnly()
    {
        using var test = new TestDatabase();
        var manager = TestData.AddUser(test, "manager");

        var denied = test.Settings.Set("stock.view", "boxes", manager);
        Assert.False(denied.Ok);
        Assert.Equal("list", test.Settings.GetString("stock.view"));
        Assert.True(test.Settings.Set("stock.view", "boxes", TestData.Owner).Ok);
        Assert.Equal("boxes", test.Settings.GetString("stock.view"));

        // The ordinary Settings form contains the owner's preference for display, but a manager's
        // save must omit that key. It still saves the manager's ordinary shop name and leaves the
        // owner's Cards/List choice untouched.
        var form = test.Settings.LoadEditForm(manager, new[] { "store.name", "stock.view" });
        Assert.True(form.Ok, form.Error);
        var ordinary = test.Settings.SaveEditForm(new Dictionary<string, object?>
        {
            ["store.name"] = "Manager ordinary settings"
        }, manager, form.Value);
        Assert.True(ordinary.Ok, ordinary.Error);
        Assert.Equal("boxes", test.Settings.GetString("stock.view"));
        Assert.Equal("Manager ordinary settings", test.Settings.GetString("store.name"));
    }
}
