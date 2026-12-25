using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// C3 stage 3: the owner-ticked return-split grant is enforced at the same quote/save boundary.
/// Every case uses a new synthetic TestDatabase; no shop data or production wallet is touched.
/// </summary>
public sealed class ReturnSplitPermissionTests
{
    private static PaymentPart Part(string route, long amount, string? wallet = null) =>
        new() { Route = route, AmountPaisa = amount, WalletId = wallet };

    private static ReturnInput Split(ReturnInput input, params PaymentPart[] parts)
    {
        input.RefundMethod = PaymentRoutes.Split;
        input.PaymentPlanIsExplicit = true;
        input.PaymentParts = parts.ToList();
        return input;
    }

    private static ReturnService Returns(TestDatabase test, OperationIdentityService? identity = null) =>
        new(test.Database, test.Audit, new NumberingService(test.Settings), test.Settings,
            new PermissionService(test.Database, test.Log, test.Audit), test.Log, identity);

    private static (SaleResult Sale, int? CustomerId) NewSale(TestDatabase test, bool credit = false)
    {
        var product = TestData.AddProduct(test);
        int? customer = null;
        if (credit) customer = TestData.AddCreditCustomer(test);
        var sales = TestData.Sales(test);
        var sale = sales.Create(TestData.Cart(product, method: credit ? "credit" : "cash", customerId: customer),
            TestData.Owner);
        Assert.True(sale.Ok, sale.Error);
        return (sale.Value!, customer);
    }

    private static void SetSplitGrant(TestDatabase test, User manager, bool allowed)
    {
        var result = TestData.Permissions(test).Set(TestData.Owner, manager.Id, Modules.ReturnsSplit, allowed);
        Assert.True(result.Ok, result.Error);
    }

    private static long Count(TestDatabase test, string sql) =>
        test.Database.Read(connection => Convert.ToInt64(test.Database.Scalar(connection, sql) ?? 0L));

    [Fact]
    public void ManagerWithoutOwnerTickCannotQuoteOrSaveSplit()
    {
        using var test = new TestDatabase();
        var manager = TestData.AddUser(test, "manager");
        var (sale, _) = NewSale(test);
        var returns = Returns(test);
        var input = Split(TestData.Return(sale, 1),
            Part(PaymentRoutes.Cash, 10000),
            Part(ReturnPaymentRoutes.Goods, 20000));

        var quote = returns.Quote(input, manager);
        Assert.False(quote.Ok);
        Assert.Contains("split", quote.Error, StringComparison.OrdinalIgnoreCase);
        var saved = returns.Create(input, manager);
        Assert.False(saved.Ok);
        Assert.Contains("split", saved.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0L, Count(test, "SELECT COUNT(*) FROM sale_returns;"));
    }

    [Fact]
    public void OwnerTickAllowsManagerManualSplitWithoutCredit()
    {
        using var test = new TestDatabase();
        var manager = TestData.AddUser(test, "manager");
        SetSplitGrant(test, manager, allowed: true);
        Assert.True(TestData.Permissions(test).Can(manager, Modules.ReturnsSplit));
        var (sale, _) = NewSale(test);
        var returns = Returns(test);
        var input = Split(TestData.Return(sale, 1),
            Part(PaymentRoutes.Cash, 10000),
            Part(ReturnPaymentRoutes.Goods, 20000));

        var quote = returns.Quote(input, manager);
        Assert.True(quote.Ok, quote.Error);
        Assert.Equal(0L, quote.Value!.CreditReducedPaisa);
        var saved = returns.Create(input, manager);
        Assert.True(saved.Ok, saved.Error);
        Assert.Equal("split", saved.Value!.RefundMethod);
        Assert.Equal(10000L, saved.Value.CashPaisa);
        Assert.Equal(20000L, saved.Value.GoodsPaisa);
        Assert.Equal(0L, saved.Value.CreditReducedPaisa);
        Assert.Equal(manager.Id, Convert.ToInt32(test.Database.Read(connection => test.Database.Scalar(connection,
            "SELECT user_id FROM sale_returns;")!)));
    }

    [Fact]
    public void ManagerSplitCannotAutoFillOrEnterCredit()
    {
        using var test = new TestDatabase();
        var manager = TestData.AddUser(test, "manager");
        SetSplitGrant(test, manager, allowed: true);
        var (sale, customer) = NewSale(test, credit: true);
        var returns = Returns(test);
        var automatic = Split(TestData.Return(sale, 1),
            Part(PaymentRoutes.Cash, 10000),
            Part(ReturnPaymentRoutes.Goods, 10000));
        automatic.ConfirmCustomerKhataOffset = true;

        var quote = returns.Quote(automatic, manager);
        Assert.False(quote.Ok);
        Assert.Contains("Credit/Advance", quote.Error, StringComparison.Ordinal);
        var automaticSave = returns.Create(automatic, manager);
        Assert.False(automaticSave.Ok);
        Assert.Contains("Credit/Advance", automaticSave.Error, StringComparison.Ordinal);
        Assert.Equal(0L, Count(test, "SELECT COUNT(*) FROM sale_returns;"));

        var explicitCredit = Split(TestData.Return(sale, 1), Part(PaymentRoutes.Credit, 30000));
        explicitCredit.ConfirmCustomerKhataOffset = true;
        var explicitSave = returns.Create(explicitCredit, manager);
        Assert.False(explicitSave.Ok);
        Assert.Contains("Credit/Advance", explicitSave.Error, StringComparison.Ordinal);
        Assert.Equal(0L, Count(test, "SELECT COUNT(*) FROM sale_returns;"));
        Assert.Equal(30000L, test.Database.Read(connection => Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT balance_paisa FROM customers WHERE id = @id;", new { id = customer })!)));
    }

    [Fact]
    public void RevokedManagerCannotReplayCommittedSplit()
    {
        using var test = new TestDatabase();
        var manager = TestData.AddUser(test, "manager");
        SetSplitGrant(test, manager, allowed: true);
        var (sale, _) = NewSale(test);
        var identity = new OperationIdentityService(test.Database, test.Audit, test.Log);
        var returns = Returns(test, identity);
        var input = Split(TestData.Return(sale, 1), Part(ReturnPaymentRoutes.Goods, 30000));
        var first = returns.Create(input, manager, "synthetic-split-replay");
        Assert.True(first.Ok, first.Error);

        SetSplitGrant(test, manager, allowed: false);
        Assert.False(TestData.Permissions(test).Can(manager, Modules.ReturnsSplit));
        var replay = returns.Create(input, manager, "synthetic-split-replay");
        Assert.False(replay.Ok);
        Assert.Contains("split", replay.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1L, Count(test, "SELECT COUNT(*) FROM sale_returns;"));
    }

    [Fact]
    public void DifferentManagerCannotReplayOwnersCommittedSplit()
    {
        using var test = new TestDatabase();
        var manager = TestData.AddUser(test, "manager");
        var (sale, _) = NewSale(test);
        var identity = new OperationIdentityService(test.Database, test.Audit, test.Log);
        var returns = Returns(test, identity);
        var input = Split(TestData.Return(sale, 1), Part(ReturnPaymentRoutes.Goods, 30000));
        var first = returns.Create(input, TestData.Owner, "synthetic-owner-split-replay");
        Assert.True(first.Ok, first.Error);

        var replay = returns.Create(input, manager, "synthetic-owner-split-replay");
        Assert.False(replay.Ok);
        Assert.Contains("split", replay.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1L, Count(test, "SELECT COUNT(*) FROM sale_returns;"));
    }

    [Fact]
    public void PermissionReadFailureFailsClosedWithoutWriting()
    {
        using var test = new TestDatabase();
        var manager = TestData.AddUser(test, "manager");
        SetSplitGrant(test, manager, allowed: true);
        var (sale, _) = NewSale(test);
        var returns = Returns(test);
        var input = Split(TestData.Return(sale, 1), Part(ReturnPaymentRoutes.Goods, 30000));
        test.Database.Tx(connection => test.Database.Execute(connection,
            "ALTER TABLE user_permissions RENAME TO hidden_permissions;"));

        Assert.False(returns.Quote(input, manager).Ok);
        Assert.False(returns.Create(input, manager).Ok);
        Assert.Equal(0L, Count(test, "SELECT COUNT(*) FROM sale_returns;"));
    }

    [Fact]
    public void DirectProductReturnDoesNotNeedSplitTick()
    {
        using var test = new TestDatabase();
        var manager = TestData.AddUser(test, "manager");
        var (sale, _) = NewSale(test);
        var returns = Returns(test);
        var input = TestData.Return(sale, 1);
        input.RefundMethod = "product";

        var saved = returns.Create(input, manager);
        Assert.True(saved.Ok, saved.Error);
        Assert.Equal("product", saved.Value!.RefundMethod);
        Assert.Equal(1L, Count(test, "SELECT COUNT(*) FROM sale_returns;"));
    }

    [Fact]
    public void DirectKhataOffsetRemainsOwnerOnly()
    {
        using var test = new TestDatabase();
        var manager = TestData.AddUser(test, "manager");
        var (sale, _) = NewSale(test, credit: true);
        var returns = Returns(test);
        var input = TestData.Return(sale, 1);
        input.ConfirmCustomerKhataOffset = true;

        var denied = returns.Create(input, manager);
        Assert.False(denied.Ok);
        Assert.Contains("Credit/Advance", denied.Error, StringComparison.Ordinal);
        Assert.Equal(0L, Count(test, "SELECT COUNT(*) FROM sale_returns;"));

        var ownerSaved = returns.Create(input, TestData.Owner);
        Assert.True(ownerSaved.Ok, ownerSaved.Error);
        Assert.True(ownerSaved.Value!.CreditReducedPaisa > 0);
        Assert.Equal(1L, Count(test, "SELECT COUNT(*) FROM sale_returns;"));
    }

    [Fact]
    public void SplitOnlinePayoutChecksCurrentSplitGrant()
    {
        using var test = new TestDatabase();
        var manager = TestData.AddUser(test, "manager");
        var (sale, _) = NewSale(test);
        TestData.FundWallet(test, 50000, OnlineLedgerService.Easypaisa);
        var returns = Returns(test);
        var input = Split(TestData.Return(sale, 1),
            Part(PaymentRoutes.Online, 10000, OnlineLedgerService.Easypaisa),
            Part(ReturnPaymentRoutes.Goods, 20000));
        var created = returns.Create(input, TestData.Owner);
        Assert.True(created.Ok, created.Error);

        var paid = returns.WriteOnlineRefund(created.Value!.ReturnId, manager);
        Assert.False(paid.Ok);
        Assert.Contains("split", paid.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0L, Count(test,
            "SELECT COUNT(*) FROM online_entries WHERE direction = 'out' AND return_id IS NOT NULL;"));
    }

    [Fact]
    public void ReturnSplitSettingsMetadataIsCompleteAndManagerDefaultOff()
    {
        Assert.Contains(Modules.ReturnsSplit, Modules.All);
        Assert.False(PermissionService.RoleDefault(UserRole.Manager, Modules.ReturnsSplit));
        Assert.False(PermissionService.RoleDefault(UserRole.Salesman, Modules.ReturnsSplit));
        Assert.False(PermissionService.RoleDefault(UserRole.Cashier, Modules.ReturnsSplit));
        Assert.DoesNotContain(Modules.ReturnsSplit, Modules.OnlineMoney);
        var definition = PermissionDocumentation.For(Modules.ReturnsSplit);
        Assert.Equal("Split a customer return", definition.Title);
        Assert.Contains("Credit/Advance", definition.Summary, StringComparison.Ordinal);
        Assert.Contains("Credit/Advance", definition.Scope, StringComparison.Ordinal);
        Assert.Contains("Returns", definition.Prerequisites, StringComparison.Ordinal);
    }
}
