using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>C2 vertical-slice checks: the shared plan is enforced by real sale/purchase writers.</summary>
public sealed class PaymentIntegrationTests
{
    private static long Count(TestDatabase test, string table) =>
        test.Database.Read(connection => Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT COUNT(*) FROM " + table) ?? 0L));

    [Fact]
    public void SaleUnknownRoute_IsRefusedInsteadOfBecomingCash()
    {
        using var test = new TestDatabase();
        var input = TestData.Cart(TestData.AddProduct(test));
        input.PaymentMethod = "cheque";

        var result = TestData.Sales(test).Create(input, TestData.Owner);

        Assert.False(result.Ok);
        Assert.Contains("no cash fallback", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, Count(test, "sales"));
        Assert.Equal(0, Count(test, "payments"));
    }

    [Fact]
    public void SaleOnlineWithoutSelectedWallet_IsRefusedWithoutPosting()
    {
        using var test = new TestDatabase();
        var input = TestData.Cart(TestData.AddProduct(test), method: "online");
        input.OnlineWalletTag = null;

        var result = TestData.Sales(test).Create(input, TestData.Owner);

        Assert.False(result.Ok);
        Assert.Contains("explicitly selected wallet", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, Count(test, "sales"));
        Assert.Equal(0, Count(test, "payments"));
    }

    [Fact]
    public void PurchaseSplit_WritesOnlyActualPartsAndKeepsUnpaidAsCredit()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test, batchQty: 0);
        var supplier = TestData.AddSupplier(test);
        TestData.EnsureDrawerOpen(test, 200000);
        TestData.FundWallet(test, 200000, OnlineLedgerService.Bank);
        var input = new PurchaseInput
        {
            SupplierId = supplier,
            PaidMethod = PaymentRoutes.Split,
            PaidPaisa = 400000,
            PaymentParts = new List<PaymentPart>
            {
                new() { Route = PaymentRoutes.Cash, AmountPaisa = 200000 },
                new() { Route = PaymentRoutes.Online, AmountPaisa = 200000,
                    WalletId = OnlineLedgerService.Bank, TransactionRef = "C2-ONLINE-1" },
                new() { Route = PaymentRoutes.Credit, AmountPaisa = 100000 }
            },
            Lines = new List<PurchaseLineInput>
            {
                new() { ProductId = product, Unit = "base", Quantity = 1,
                    CostPaisa = 500000, BatchNo = "C2-BATCH", Expiry = "2099-12" }
            }
        };

        var result = TestData.Purchases(test).Create(input, TestData.Owner);

        Assert.True(result.Ok, result.Error);
        Assert.Equal(500000L, result.Value!.TotalPaisa);
        Assert.Equal(400000L, result.Value.PaidPaisa);
        Assert.Equal(100000L, result.Value.DuePaisa);
        Assert.Equal(100000L, test.Database.Read(connection => Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT balance_paisa FROM suppliers WHERE id=@id;", new { id = supplier }))));
        Assert.Equal(2, Count(test, "payments"));
        Assert.Equal(0, test.Database.Read(connection => Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT COUNT(*) FROM payments WHERE purchase_id=@id AND method='credit';",
            new { id = result.Value.PurchaseId }))));
        Assert.Equal(1, test.Database.Read(connection => Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT COUNT(*) FROM online_entries WHERE purchase_id=@id AND direction='out' AND tag='bank' AND amount_paisa=200000;",
            new { id = result.Value.PurchaseId }))));
    }

    [Fact]
    public void PurchaseIncompleteSplitWithEnteredCredit_IsRefusedWithoutCashRemainderOrWrites()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test, batchQty: 0);
        var supplier = TestData.AddSupplier(test);
        TestData.EnsureDrawerOpen(test);
        var input = new PurchaseInput
        {
            SupplierId = supplier,
            PaidMethod = PaymentRoutes.Split,
            PaidPaisa = 400000,
            PaymentParts = new List<PaymentPart>
            {
                new() { Route = PaymentRoutes.Cash, AmountPaisa = 200000 },
                new() { Route = PaymentRoutes.Online, AmountPaisa = 200000,
                    WalletId = OnlineLedgerService.Bank },
                // An entered Credit part is never rewritten. This leaves Rs500 short even
                // though a wholly missing Credit remainder would be filled automatically.
                new() { Route = PaymentRoutes.Credit, AmountPaisa = 50000 }
            },
            Lines = new List<PurchaseLineInput>
            {
                new() { ProductId = product, Unit = "base", Quantity = 1,
                    CostPaisa = 500000, BatchNo = "C2-BATCH", Expiry = "2099-12" }
            }
        };

        var result = TestData.Purchases(test).Create(input, TestData.Owner);

        Assert.False(result.Ok);
        Assert.Contains("short", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Credit", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, Count(test, "purchases"));
        Assert.Equal(0, Count(test, "payments"));
        Assert.Equal(0, Count(test, "stock_movements"));
        Assert.Equal(0, test.Database.Read(connection => Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT IFNULL(SUM(qty_base),0) FROM batches WHERE product_id=@id;", new { id = product }))));
    }
}
