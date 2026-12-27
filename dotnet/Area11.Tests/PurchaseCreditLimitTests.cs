using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>Supplier credit is a hard ceiling on new unpaid purchases, not a warning switch.</summary>
public sealed class PurchaseCreditLimitTests
{
    private static void SetLimit(TestDatabase test, int supplierId, long limitPaisa) =>
        test.Database.Tx(connection => test.Database.Execute(connection,
            "UPDATE suppliers SET credit_limit_paisa=@limit WHERE id=@id;",
            new { limit = limitPaisa, id = supplierId }));

    private static PurchaseInput Delivery(TestDatabase test, int supplierId, long paidPaisa = 0,
        string method = "cash", string? wallet = null)
    {
        var product = TestData.AddProduct(test, batchQty: 0);
        var input = new PurchaseInput
        {
            SupplierId = supplierId,
            PaidPaisa = paidPaisa,
            PaidMethod = method,
            WalletTag = wallet,
            Lines = new List<PurchaseLineInput>
            {
                new()
                {
                    ProductId = product,
                    Unit = "unit",
                    Quantity = 1,
                    CostPaisa = 10000,
                    RetailPaisa = 15000,
                    BatchNo = "CREDIT-1",
                    Expiry = "2099-12"
                }
            }
        };
        // The bill is Rs100. Preserve the original paid amount and wallet, and make the
        // payable an explicit Credit part instead of leaving a direct underpayment.
        if ((method == "cash" || method == "online") && paidPaisa < 10000)
            TestData.ExplicitSplit(input, 10000);
        return input;
    }

    private static long Number(TestDatabase test, string sql, object? args = null) =>
        test.Database.Read(connection => Convert.ToInt64(test.Database.Scalar(connection, sql, args) ?? 0L));

    private static long StoredPayable(TestDatabase test, int supplierId) =>
        Number(test, "SELECT balance_paisa FROM suppliers WHERE id=@id;", new { id = supplierId });

    private static User Actor(TestDatabase test, string role)
    {
        if (role == "owner") return TestData.Owner;
        var user = TestData.AddUser(test, role);
        Assert.True(TestData.Permissions(test).Set(TestData.Owner, user.Id, Modules.Purchases, true).Ok);
        Assert.True(TestData.Permissions(test).Set(TestData.Owner, user.Id, Modules.PurchaseCost, true).Ok);
        return user;
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("manager")]
    [InlineData("cashier")]
    public void ADeliveryThatCrossesTheSupplierLimitIsBlockedForEveryRole(string role)
    {
        using var test = new TestDatabase();
        var supplier = TestData.AddSupplier(test, openingPaisa: 8000);
        SetLimit(test, supplier, 10000);
        var input = Delivery(test, supplier, paidPaisa: 2000);
        var actor = Actor(test, role);
        // This case proves the supplier ceiling, not the separate physical-cash shift gate.
        TestData.EnsureDrawerOpen(test, 2000);

        // Existing rows from older shops are not an override, even if they say "off" / "true".
        test.Database.Tx(connection => test.Database.Execute(connection, @"
INSERT OR REPLACE INTO settings(key,value,updated_at) VALUES
('credit.blockOverLimit','false','2026-11-30 00:00:00'),
('credit.managerCanOverride','true','2026-11-30 00:00:00');"));
        test.Settings.Reload();

        var service = TestData.Purchases(test);
        var review = service.CheckCashBeforePosting(actor, input, TestData.Shifts(test));
        Assert.False(review.Ok);
        Assert.Contains("credit limit", review.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Pay at least Rs 80 now", review.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("online", review.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);

        var result = service.Create(input, actor);
        Assert.False(result.Ok);
        Assert.True(result.NoCommitConfirmed);
        Assert.Contains("credit limit", result.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0L, Number(test, "SELECT COUNT(*) FROM purchases;"));
        Assert.Equal(0L, Number(test, "SELECT COUNT(*) FROM purchase_items;"));
        Assert.Equal(0L, Number(test, "SELECT COUNT(*) FROM stock_movements WHERE type='purchase';"));
        Assert.Equal(0L, Number(test, "SELECT COUNT(*) FROM payments;"));
        Assert.Equal(0L, Number(test, "SELECT COUNT(*) FROM operation_identity;"));
        Assert.Equal(8000L, StoredPayable(test, supplier));
        Assert.Equal(0L, Number(test, "SELECT IFNULL(SUM(qty_base),0) FROM batches;"));
    }

    [Fact]
    public void APartialPaymentMayUseTheRemainingLimitButWarnsWhenItFillsTheCeiling()
    {
        using var test = new TestDatabase();
        var supplier = TestData.AddSupplier(test, openingPaisa: 5000);
        SetLimit(test, supplier, 10000);
        var input = Delivery(test, supplier, paidPaisa: 5000);
        Assert.True(TestData.Shifts(test).Open(TestData.Owner, 100000, "test").Ok);

        var service = TestData.Purchases(test);
        var review = service.CheckCashBeforePosting(TestData.Owner, input, TestData.Shifts(test));
        Assert.True(review.Ok, review.Error);
        Assert.Contains(review.Warnings, warning => warning.Contains("credit limit is now full", StringComparison.OrdinalIgnoreCase));

        var saved = service.Create(input, TestData.Owner);
        Assert.True(saved.Ok, saved.Error);
        Assert.Equal(10000L, StoredPayable(test, supplier));
        Assert.Contains(saved.Value!.Warnings, warning => warning.Contains("credit limit is now full", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("cash")]
    [InlineData("online")]
    [InlineData("card")]
    public void CashOrOnlineFullPaymentCanProceedAtTheLimitWhileCardIsRefused(string method)
    {
        using var test = new TestDatabase();
        var supplier = TestData.AddSupplier(test, openingPaisa: 10000);
        SetLimit(test, supplier, 10000);
        if (method == "online") TestData.FundWallet(test, 10000);
        var input = Delivery(test, supplier, paidPaisa: 10000, method,
            method == "online" ? "bank" : null);
        if (method == "cash") TestData.EnsureDrawerOpen(test, 10000);

        var service = TestData.Purchases(test);
        var review = service.CheckCashBeforePosting(TestData.Owner, input, TestData.Shifts(test));
        var saved = service.Create(input, TestData.Owner);
        if (method == "card")
        {
            Assert.False(review.Ok);
            Assert.Contains("Card is no longer accepted", review.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
            Assert.False(saved.Ok);
            Assert.True(saved.NoCommitConfirmed);
            Assert.Contains("Card is no longer accepted", saved.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(10000L, StoredPayable(test, supplier));
            Assert.Equal(0L, Number(test, "SELECT COUNT(*) FROM purchases;"));
            Assert.Equal(0L, Number(test, "SELECT COUNT(*) FROM payments;"));
            Assert.Equal(0L, Number(test, "SELECT COUNT(*) FROM batches WHERE batch_no='CREDIT-1';"));
            return;
        }
        Assert.True(review.Ok, review.Error);
        Assert.Contains(review.Warnings, warning => warning.Contains("existing payable already fills", StringComparison.OrdinalIgnoreCase));
        Assert.True(saved.Ok, saved.Error);
        Assert.Equal(10000L, StoredPayable(test, supplier));
        Assert.Contains(saved.Value!.Warnings, warning => warning.Contains("existing payable already fills", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(method, test.Database.Read(connection => test.Database.QuerySingle<string>(connection,
            "SELECT method FROM payments WHERE purchase_id=@id;", new { id = saved.Value.PurchaseId })));
        if (method == "online")
            Assert.Equal(0L, test.Database.Read(connection => new OnlineLedgerService(test.Database, test.Audit, test.Log)
                .BalancePaisa(connection, "bank")));
    }

    [Fact]
    public void PayingInFullIsAllowedWhenTheOldPayableIsAlreadyAboveItsLimit()
    {
        using var test = new TestDatabase();
        var supplier = TestData.AddSupplier(test, openingPaisa: 12000);
        SetLimit(test, supplier, 10000);
        var input = Delivery(test, supplier, paidPaisa: 10000);
        TestData.EnsureDrawerOpen(test, 10000);

        var service = TestData.Purchases(test);
        var review = service.CheckCashBeforePosting(TestData.Owner, input, TestData.Shifts(test));
        Assert.True(review.Ok, review.Error);
        Assert.Contains(review.Warnings, warning => warning.Contains("remains above", StringComparison.OrdinalIgnoreCase));

        var saved = service.Create(input, TestData.Owner);
        Assert.True(saved.Ok, saved.Error);
        Assert.Equal(12000L, StoredPayable(test, supplier));
        Assert.Contains(saved.Value!.Warnings, warning => warning.Contains("adds no unpaid amount", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void AZeroSupplierLimitBlocksNewCreditButFullCashPaymentIsAllowed()
    {
        using var test = new TestDatabase();
        var supplier = TestData.AddSupplier(test, creditLimitPaisa: 0);
        TestData.EnsureDrawerOpen(test, 10000);

        var service = TestData.Purchases(test);
        var review = service.CheckCashBeforePosting(TestData.Owner, Delivery(test, supplier), TestData.Shifts(test));
        Assert.False(review.Ok);
        Assert.Contains("no new credit", review.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        var refused = service.Create(Delivery(test, supplier), TestData.Owner);
        Assert.False(refused.Ok);
        Assert.Equal(0L, Number(test, "SELECT COUNT(*) FROM purchases;"));
        Assert.Equal(0L, StoredPayable(test, supplier));

        var paid = service.Create(Delivery(test, supplier, paidPaisa: 10000), TestData.Owner);
        Assert.True(paid.Ok, paid.Error);
        Assert.Equal(0L, StoredPayable(test, supplier));
        Assert.Equal(10000L, Number(test, "SELECT paid_paisa FROM purchases;"));
    }

    [Fact]
    public void AFixtureSupplierStartsAtTheProductionDefaultLimit()
    {
        using var test = new TestDatabase();
        var supplier = TestData.AddSupplier(test);
        Assert.Equal(PartnerService.DefaultNewSupplierCreditLimitPaisa,
            Number(test, "SELECT credit_limit_paisa FROM suppliers WHERE id=@id;", new { id = supplier }));
    }
}
