using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

public sealed class ProductHistoryLiveStateTests
{
    private static ProductHistory Snapshot(bool cost = true, bool profit = true)
    {
        var h = new ProductHistory { CanSeeCost = cost, CanSeeProfit = profit };
        h.Purchases.Add(new() { CostKnown = true, QtyBase = 10, RatePaisa = 111, LineTotalPaisa = 1110 });
        h.Sales.Add(new() { QtyBase = 2, RatePaisa = 200, LineTotalPaisa = 400, ProfitPaisa = 178 });
        return h;
    }

    private static void Empty(ProductHistoryLiveState state)
    {
        Assert.Empty(state.Purchases); Assert.Empty(state.Sales);
        Assert.False(state.CostVisible); Assert.False(state.ProfitVisible);
        Assert.Equal("hidden", state.ProfitText); Assert.Equal(string.Empty, state.TotalsText);
    }

    [Fact]
    public void NewScreenStartsClosedWithoutCallingAnyReader()
    {
        var state = new ProductHistoryLiveState(() => throw new Exception(), () => throw new Exception());
        Empty(state);
    }

    [Fact]
    public void UnchangedAccessDoesNotReloadLifetimeRows()
    {
        var loads = 0; var checks = 0;
        var state = new ProductHistoryLiveState(() => { checks++; return ServiceResult<ProductHistoryAccess>.Success(new(true, true)); },
            () => { loads++; return ServiceResult<ProductHistory>.Success(Snapshot()); });
        state.RefreshAccess(); state.RefreshAccess(); state.RefreshAccess();
        Assert.Equal(3, checks); Assert.Equal(1, loads);
        Assert.Equal(Money.Format(178), state.ProfitText);
        Assert.Contains(Money.Format(1110), state.TotalsText);
    }

    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(false, false, false, true)]
    [InlineData(false, false, true, false)]
    [InlineData(false, false, true, true)]
    [InlineData(false, true, false, false)]
    [InlineData(false, true, false, true)]
    [InlineData(false, true, true, false)]
    [InlineData(false, true, true, true)]
    [InlineData(true, false, false, false)]
    [InlineData(true, false, false, true)]
    [InlineData(true, false, true, false)]
    [InlineData(true, false, true, true)]
    [InlineData(true, true, false, false)]
    [InlineData(true, true, false, true)]
    [InlineData(true, true, true, false)]
    [InlineData(true, true, true, true)]
    public void AllIndependentGateTransitionsReplaceOrKeepOnlyAllowedMoney(bool oldCost, bool oldProfit, bool cost, bool profit)
    {
        var access = new ProductHistoryAccess(oldCost, oldProfit);
        var state = new ProductHistoryLiveState(() => ServiceResult<ProductHistoryAccess>.Success(access),
            () => ServiceResult<ProductHistory>.Success(Snapshot(access.CanSeeCost, access.CanSeeProfit)));
        state.RefreshAccess();
        access = new(cost, profit); state.RefreshAccess();
        var purchase = Assert.Single(state.Purchases); var sale = Assert.Single(state.Sales);
        Assert.Equal(cost, state.CostVisible); Assert.Equal(profit, state.ProfitVisible);
        Assert.Equal(cost, purchase.CostKnown);
        Assert.Equal(cost ? 111L : 0L, purchase.RatePaisa);
        Assert.Equal(cost ? 1110L : 0L, purchase.LineTotalPaisa);
        Assert.Equal(profit ? 178L : 0L, sale.ProfitPaisa);
        Assert.Equal(profit ? Money.Format(178) : "hidden", state.ProfitText);
        Assert.Equal(10d, purchase.QtyBase); Assert.Equal(400L, sale.LineTotalPaisa);
    }

    [Fact]
    public void ClearScrubsDetachedReferencesAndAllAggregateFlags()
    {
        var state = new ProductHistoryLiveState(() => ServiceResult<ProductHistoryAccess>.Success(new(true, true)),
            () => ServiceResult<ProductHistory>.Success(Snapshot()));
        state.RefreshAccess(); var purchase = Assert.Single(state.Purchases); var sale = Assert.Single(state.Sales);
        state.Clear(); Empty(state);
        Assert.False(purchase.CostKnown); Assert.Equal(0L, purchase.RatePaisa);
        Assert.Equal(0L, purchase.LineTotalPaisa); Assert.Equal(0L, sale.ProfitPaisa);
    }

    [Fact]
    public void CollectionResetObserversAlreadySeeClosedAggregateGate()
    {
        var state = new ProductHistoryLiveState(() => ServiceResult<ProductHistoryAccess>.Success(new(true, true)),
            () => ServiceResult<ProductHistory>.Success(Snapshot()));
        state.RefreshAccess();
        state.Purchases.CollectionChanged += (_, _) =>
        {
            Assert.False(state.ProfitVisible); Assert.False(state.CostVisible);
            Assert.Equal("hidden", state.ProfitText); Assert.Empty(state.TotalsText);
        };
        state.Clear();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AccessFailureOrExceptionClearsRatherThanTrustingLastKnownGrant(bool throws)
    {
        var denied = false;
        var state = new ProductHistoryLiveState(() => !denied
            ? ServiceResult<ProductHistoryAccess>.Success(new(true, true))
            : throws ? throw new InvalidOperationException("private technical detail")
                : ServiceResult<ProductHistoryAccess>.Fail("Denied"),
            () => ServiceResult<ProductHistory>.Success(Snapshot()));
        state.RefreshAccess(); denied = true; state.RefreshAccess();
        Empty(state); Assert.NotEmpty(state.Error); Assert.DoesNotContain("private technical detail", state.Error);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RevokedGateClearsBeforeFailedReloadIncludingDetachedRows(bool throws)
    {
        var access = new ProductHistoryAccess(true, true); var fail = false;
        var state = new ProductHistoryLiveState(() => ServiceResult<ProductHistoryAccess>.Success(access),
            () => !fail ? ServiceResult<ProductHistory>.Success(Snapshot())
                : throws ? throw new InvalidOperationException() : ServiceResult<ProductHistory>.Fail("Offline"));
        state.RefreshAccess(); var row = Assert.Single(state.Sales);
        access = new(false, false); fail = true; state.RefreshAccess();
        Empty(state); Assert.Equal(0L, row.ProfitPaisa); Assert.NotEmpty(state.Error);
    }

    [Fact]
    public void RecoveryRequiresFreshReadAndNeverRestoresTheScrubbedObjects()
    {
        var ok = true; var loads = 0;
        var state = new ProductHistoryLiveState(() => ok ? ServiceResult<ProductHistoryAccess>.Success(new(true, true))
            : ServiceResult<ProductHistoryAccess>.Fail("Denied"),
            () => { loads++; return ServiceResult<ProductHistory>.Success(Snapshot()); });
        state.RefreshAccess(); var old = Assert.Single(state.Sales);
        ok = false; state.RefreshAccess(); ok = true; state.RefreshAccess();
        Assert.Equal(2, loads); Assert.Equal(0L, old.ProfitPaisa);
        Assert.NotSame(old, Assert.Single(state.Sales)); Assert.Empty(state.Error);
    }

    [Fact]
    public void SuspendThenResumeForcesFreshProjectionEvenWithUnchangedGates()
    {
        var loads = 0;
        var state = new ProductHistoryLiveState(() => ServiceResult<ProductHistoryAccess>.Success(new(true, true)),
            () => { loads++; return ServiceResult<ProductHistory>.Success(Snapshot()); });
        state.RefreshAccess(); state.Clear(); state.RefreshAccess();
        Assert.Equal(2, loads); Assert.True(state.ProfitVisible);
    }

    [Fact]
    public void ReentrantAccessNotificationCannotDoubleLoad()
    {
        var loads = 0;
        var state = new ProductHistoryLiveState(() => ServiceResult<ProductHistoryAccess>.Success(new(true, true)),
            () => { loads++; return ServiceResult<ProductHistory>.Success(Snapshot()); });
        state.Changed += state.RefreshAccess;
        state.RefreshAccess(); Assert.Equal(1, loads);
    }

    private static void Sql(TestDatabase t, string sql) => t.Database.Tx(c => t.Database.Execute(c, sql));
    private static User Login(TestDatabase t)
    {
        t.Database.Sessions.Enable();
        var result = new AuthService(t.Database, t.Audit, t.Settings, t.Log).Login("admin", "area11");
        Assert.True(result.Ok, result.Error); return Assert.IsType<User>(result.Value);
    }
    private static ProductHistoryAccessService Access(TestDatabase t) => new(t.Database, TestData.Permissions(t), t.Settings);
    private static SaleService Sales(TestDatabase t, User owner)
    {
        // The legacy TestData.Sales helper opens the drawer with an unleased fixture actor.
        // These tests intentionally enable sessions: use the REAL authenticated owner throughout.
        var opened = TestData.Shifts(t).Open(owner, 0, "live history fixture");
        Assert.True(opened.Ok, opened.Error);
        return new SaleService(t.Database, t.Audit, new NumberingService(t.Settings),
            t.Settings, TestData.Permissions(t), t.Log);
    }


    [Fact]
    public void RealEnabledSessionAcceptsOwnerButNotForgedObject()
    {
        using var t = new TestDatabase(); var owner = Login(t);
        Assert.True(Access(t).Read(owner).Ok);
        Assert.False(Access(t).Read(new User { Id = owner.Id, Role = owner.Role, Active = true }).Ok);
        Assert.False(Access(t).Read(null).Ok);
    }

    [Theory]
    [InlineData("active=0")]
    [InlineData("role='manager'")]
    [InlineData("password_hash='changed'")]
    public void LivePersistedAccountChangesDenyOldSession(string change)
    {
        using var t = new TestDatabase(); var owner = Login(t);
        Assert.True(Access(t).Read(owner).Ok);
        Sql(t, "UPDATE users SET " + change + " WHERE id=" + owner.Id + ";");
        Assert.False(Access(t).Read(owner).Ok);
    }

    [Fact]
    public void ExplicitRevocationDeniesPreviouslyValidSession()
    {
        using var t = new TestDatabase(); var owner = Login(t);
        Assert.True(Access(t).Read(owner).Ok); t.Database.Sessions.Revoke(owner);
        Assert.False(Access(t).Read(owner).Ok);
    }

    [Fact]
    public void FinancialSwitchReadsPersistedValueNotSettingsCache()
    {
        using var t = new TestDatabase(); var owner = Login(t);
        Sql(t, "UPDATE settings SET value='true' WHERE key='profit.showMargins';");
        Assert.True(Access(t).Read(owner).Value!.CanSeeProfit);
        Sql(t, "UPDATE settings SET value='false' WHERE key='profit.showMargins';");
        var access = Access(t).Read(owner); Assert.True(access.Ok);
        Assert.False(access.Value!.CanSeeProfit); Assert.False(access.Value.CanSeeCost);
    }

    [Fact]
    public void OwnerIndependentProfitAndCostRevocationsAreFresh()
    {
        using var t = new TestDatabase(); var owner = Login(t);
        Sql(t, "UPDATE settings SET value='true' WHERE key='profit.showMargins';");
        var permissions = TestData.Permissions(t);
        Assert.True(permissions.Set(owner, owner.Id, Modules.Profit, false).Ok);
        var access = Access(t).Read(owner); Assert.True(access.Ok);
        Assert.False(access.Value!.CanSeeProfit); Assert.True(access.Value.CanSeeCost);
        Assert.True(permissions.Set(owner, owner.Id, Modules.PurchaseCost, false).Ok);
        Assert.False(Access(t).Read(owner).Value!.CanSeeCost);
    }

    [Fact]
    public void RealHistoryCacheClearsAfterEnabledSessionIsRevoked()
    {
        using var t = new TestDatabase(); var owner = Login(t);
        var id = TestData.AddProduct(t);
        var sale = Sales(t, owner).Create(TestData.Cart(id), owner);
        Assert.True(sale.Ok, sale.Error);
        var history = new ProductHistoryService(t.Database, t.Settings, TestData.Permissions(t), t.Log);
        var state = new ProductHistoryLiveState(() => Access(t).Read(owner), () => history.Load(owner, id));
        state.RefreshAccess(); Assert.Empty(state.Error); Assert.NotEmpty(state.Sales);
        t.Database.Sessions.Revoke(owner); state.RefreshAccess();
        Empty(state); Assert.NotEmpty(state.Error);
    }

    [Fact]
    public void ProductModuleRevocationDeniesReaderRatherThanKeepingRows()
    {
        using var t = new TestDatabase(); var user = TestData.AddUser(t, "salesman");
        Assert.True(Access(t).Read(user).Ok);
        Assert.True(TestData.Permissions(t).Set(TestData.Owner, user.Id, Modules.Products, false).Ok);
        Assert.False(Access(t).Read(user).Ok);
    }

    [Theory]
    [InlineData("global")]
    [InlineData("profit")]
    [InlineData("cost")]
    public void RealServiceProjectionRefreshesNonemptyCacheAfterEachFinancialRevocation(string kind)
    {
        using var t = new TestDatabase(); var owner = Login(t);
        Sql(t, "UPDATE settings SET value='true' WHERE key='profit.showMargins';");
        var id = TestData.AddProduct(t, batchQty: 0);
        var buy = TestData.Purchases(t).Create(new PurchaseInput
        {
            SupplierId = TestData.AddSupplier(t),
            PaidMethod = "split",
            PaymentParts = new List<PaymentPart> { new() { Route = "credit", AmountPaisa = 100000 } },
            Lines = new List<PurchaseLineInput>
            {
                new() { ProductId = id, Unit = "base", Quantity = 10, CostPaisa = 10000,
                    RetailPaisa = 30000, BatchNo = "LIVE", Expiry = "2027-06" }
            }
        }, owner);
        Assert.True(buy.Ok, buy.Error);
        var sale = Sales(t, owner).Create(TestData.Cart(id), owner); Assert.True(sale.Ok, sale.Error);
        var history = new ProductHistoryService(t.Database, t.Settings, TestData.Permissions(t), t.Log);
        var state = new ProductHistoryLiveState(() => Access(t).Read(owner), () => history.Load(owner, id));
        state.RefreshAccess(); Assert.Empty(state.Error);
        var purchase = Assert.Single(state.Purchases); var sold = Assert.Single(state.Sales);
        Assert.True(state.CostVisible); Assert.True(state.ProfitVisible);
        Assert.True(purchase.LineTotalPaisa > 0); Assert.NotEqual(0L, sold.ProfitPaisa);
        if (kind == "global") Sql(t, "UPDATE settings SET value='false' WHERE key='profit.showMargins';");
        else Assert.True(TestData.Permissions(t).Set(owner, owner.Id,
            kind == "profit" ? Modules.Profit : Modules.PurchaseCost, false).Ok);
        state.RefreshAccess(); Assert.Empty(state.Error);
        Assert.Equal(kind == "profit", state.CostVisible);
        Assert.Equal(kind == "cost", state.ProfitVisible);
        Assert.Equal(0L, purchase.LineTotalPaisa); Assert.Equal(0L, sold.ProfitPaisa);
        Assert.NotSame(purchase, Assert.Single(state.Purchases));
        Assert.NotSame(sold, Assert.Single(state.Sales));
        if (kind != "profit") Assert.Equal("hidden", Assert.Single(state.Purchases).TotalLabel);
        if (kind != "cost") Assert.Equal("hidden", state.ProfitText);
    }

}
