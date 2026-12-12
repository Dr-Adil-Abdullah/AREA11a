using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

public sealed class CounterGridMarginTests
{
    [Fact]
    public void GridShowsOnlyRequestedShelfMarginsAndNeverProjectsCostOntoCounterRows()
    {
        using var db = new TestDatabase();
        var id = TestData.AddProduct(db, costPaisa: 7500, retailPaisa: 10000);
        var other = TestData.AddProduct(db, name: "Another size");
        var user = TestData.Cashier(db);
        var perms = TestData.Permissions(db);
        var products = new ProductService(db.Database, db.Audit, db.Log, permissions: perms, settings: db.Settings);
        Assert.Empty(products.CounterGridMargins(user, new[] { id }));
        Assert.True(perms.Set(TestData.Owner, user.Id, Modules.Profit, true).Ok);
        var result = products.CounterGridMargins(user, new[] { id, id });
        Assert.Equal(25d, result[id]);
        Assert.False(result.ContainsKey(other));
        var counter = products.Get(user, id, ProductReadPurpose.Counter).Value!;
        Assert.False(counter.MarginKnown); Assert.False(counter.CostKnown); Assert.Equal(0L, counter.CostPaisa);
        Assert.True(perms.Set(TestData.Owner, user.Id, Modules.Profit, false).Ok);
        Assert.Empty(products.CounterGridMargins(user, new[] { id }));
    }

    [Fact]
    public void MainSwitchAndCurrentPosAccessAlsoGateGridMargins()
    {
        using var db = new TestDatabase();
        var id = TestData.AddProduct(db);
        var user = TestData.Cashier(db);
        var perms = TestData.Permissions(db);
        var products = new ProductService(db.Database, db.Audit, db.Log, permissions: perms, settings: db.Settings);
        Assert.True(perms.Set(TestData.Owner, user.Id, Modules.Profit, true).Ok);
        Assert.True(perms.Set(TestData.Owner, user.Id, Modules.Pos, false).Ok);
        Assert.Empty(products.CounterGridMargins(user, new[] { id }));
        Assert.Empty(products.CounterGridMargins(null, new[] { id }));
        Assert.True(db.Settings.Set(MasterFoundationSettings.ProfitShowMargins, false, TestData.Owner).Ok);
        Assert.Empty(products.CounterGridMargins(TestData.Owner, new[] { id }));
    }
}
