using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>Synthetic C3 supplier-return settlement cases; no real shop or wallet data is used.</summary>
public sealed class SupplierReturnSplitTests
{
    private static SupplierLedgerService Ledger(TestDatabase test) =>
        new(test.Database, test.Audit, new NumberingService(test.Settings), test.Settings,
            TestData.Permissions(test), test.Log);

    private static PaymentPart Part(string route, long amount, string? wallet = null) =>
        new() { Route = route, AmountPaisa = amount, WalletId = wallet };

    private static (int Supplier, int Product, int Batch) Fixture(TestDatabase test)
    {
        var product = TestData.AddProduct(test, batchQty: 100);
        var supplier = TestData.AddSupplier(test, openingPaisa: 500000);
        using var connection = test.Database.Open();
        var batch = test.Database.QuerySingle<int>(connection,
            "SELECT id FROM batches WHERE product_id=@id;", new { id = product });
        return (supplier, product, batch);
    }

    private static SupplierReturnInput Input((int Supplier, int Product, int Batch) fixture,
        params PaymentPart[] parts) => new()
    {
        SupplierId = fixture.Supplier,
        Reason = SupplierLedgerService.ReasonExpired,
        PaymentPlanIsExplicit = true,
        RefundMethod = PaymentRoutes.Split,
        PaymentParts = parts.ToList(),
        Lines = new List<SupplierReturnLineInput>
        {
            new() { ProductId = fixture.Product, BatchId = fixture.Batch, QtyEntered = 10, Unit = "base" }
        }
    };

    private static long Number(TestDatabase test, string sql) =>
        test.Database.Read(connection => Convert.ToInt64(test.Database.Scalar(connection, sql) ?? 0L));

    private static double BatchQuantity(TestDatabase test, int batch) =>
        test.Database.Read(connection => test.Database.QuerySingle<double>(connection,
            "SELECT qty_base FROM batches WHERE id=@id;", new { id = batch }));

    private static long Payable(TestDatabase test, int supplier) =>
        test.Database.Read(connection => test.Database.QuerySingle<long>(connection,
            "SELECT balance_paisa FROM suppliers WHERE id=@id;", new { id = supplier }));

    [Fact]
    public void SplitReturnPostsAllFourPartsAndReconciles()
    {
        using var test = new TestDatabase();
        TestData.EnsureDrawerOpen(test);
        var fixture = Fixture(test);
        var result = Ledger(test).Return(TestData.Owner, Input(fixture,
            Part(PaymentRoutes.Cash, 50000),
            Part(PaymentRoutes.Online, 50000, OnlineLedgerService.Easypaisa),
            Part(PaymentRoutes.Credit, 50000),
            Part(ReturnPaymentRoutes.Goods, 50000)));

        Assert.True(result.Ok, result.Error);
        Assert.Equal(200000L, result.Value!.TotalPaisa);
        Assert.Equal(50000L, result.Value.CashPaisa);
        Assert.Equal(50000L, result.Value.OnlinePaisa);
        Assert.Equal(50000L, result.Value.CreditPaisa);
        Assert.Equal(50000L, result.Value.GoodsPaisa);
        Assert.Equal(450000L, result.Value.NewPayablePaisa);
        Assert.Equal(450000L, Payable(test, fixture.Supplier));
        Assert.Equal(90d, BatchQuantity(test, fixture.Batch));
        Assert.Equal(50000L, Number(test, "SELECT cash_refund_paisa FROM supplier_returns;"));
        Assert.Equal(50000L, Number(test, "SELECT online_refund_paisa FROM supplier_returns;"));
        Assert.Equal(50000L, Number(test, "SELECT credit_reduced_paisa FROM supplier_returns;"));
        Assert.Equal(50000L, Number(test, "SELECT product_refund_paisa FROM supplier_returns;"));
        Assert.Equal(1L, Number(test, "SELECT COUNT(*) FROM online_entries WHERE supplier_return_id IS NOT NULL AND direction='in';"));
        Assert.Equal(0L, Number(test, "SELECT COUNT(*) FROM payments;"));
        var page = Ledger(test).Page(TestData.Owner, fixture.Supplier);
        Assert.True(page.Ok, page.Error);
        Assert.True(page.Value!.BooksMatch, page.Value.BooksLabel);
        Assert.Equal(450000L, page.Value.ExpectedPaisa);
        Assert.Equal(50000L, page.Value.Summary.CreditedPaisa);
        Assert.Equal(100000L, page.Value.Summary.RefundedPaisa);
        Assert.Contains(page.Value.Lines, line => line.Kind == "split_return" && line.KindLabel == "Returned (split)");
    }

    [Fact]
    public void OnlyCreditAutoFillsTheMissingSplitRemainder()
    {
        using var test = new TestDatabase();
        TestData.EnsureDrawerOpen(test);
        var fixture = Fixture(test);
        var result = Ledger(test).Return(TestData.Owner, Input(fixture,
            Part(PaymentRoutes.Cash, 100000), Part(ReturnPaymentRoutes.Goods, 50000)));

        Assert.True(result.Ok, result.Error);
        Assert.Equal(50000L, result.Value!.CreditPaisa);
        Assert.Equal(100000L, result.Value.CashPaisa);
        Assert.Equal(450000L, Payable(test, fixture.Supplier));
    }

    [Fact]
    public void OverSplitRollsBackStockReturnAndWalletRows()
    {
        using var test = new TestDatabase();
        TestData.EnsureDrawerOpen(test);
        var fixture = Fixture(test);
        var result = Ledger(test).Return(TestData.Owner, Input(fixture,
            Part(PaymentRoutes.Cash, 150000),
            Part(PaymentRoutes.Online, 100000, OnlineLedgerService.Easypaisa)));

        Assert.False(result.Ok);
        Assert.Contains("exceed", result.Error!, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0L, Number(test, "SELECT COUNT(*) FROM supplier_returns;"));
        Assert.Equal(0L, Number(test, "SELECT COUNT(*) FROM online_entries;"));
        Assert.Equal(100d, BatchQuantity(test, fixture.Batch));
        Assert.Equal(500000L, Payable(test, fixture.Supplier));
    }

    [Fact]
    public void ExplicitCreditShortfallIsNotSilentlyRewritten()
    {
        using var test = new TestDatabase();
        var fixture = Fixture(test);
        var result = Ledger(test).Return(TestData.Owner, Input(fixture,
            Part(PaymentRoutes.Cash, 100000), Part(PaymentRoutes.Credit, 50000)));

        Assert.False(result.Ok);
        Assert.Contains("short", result.Error!, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0L, Number(test, "SELECT COUNT(*) FROM supplier_returns;"));
        Assert.Equal(100d, BatchQuantity(test, fixture.Batch));
    }

    [Fact]
    public void OnlinePartsRequireOneExplicitWallet()
    {
        using var test = new TestDatabase();
        var fixture = Fixture(test);
        var missing = Ledger(test).Return(TestData.Owner, Input(fixture,
            Part(PaymentRoutes.Cash, 100000), Part(PaymentRoutes.Online, 100000)));
        Assert.False(missing.Ok);
        Assert.Contains("wallet", missing.Error!, StringComparison.OrdinalIgnoreCase);

        var multiple = Ledger(test).Return(TestData.Owner, Input(fixture,
            Part(PaymentRoutes.Online, 100000, OnlineLedgerService.Easypaisa),
            Part(PaymentRoutes.Online, 100000, OnlineLedgerService.JazzCash)));
        Assert.False(multiple.Ok);
        Assert.Contains("one Wallet", multiple.Error!, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0L, Number(test, "SELECT COUNT(*) FROM supplier_returns;"));
        Assert.Equal(0L, Number(test, "SELECT COUNT(*) FROM online_entries;"));
    }

    [Fact]
    public void SupplierCreditAndAutoFilledCreditRemainOwnerOnly()
    {
        using var test = new TestDatabase();
        TestData.EnsureDrawerOpen(test);
        var fixture = Fixture(test);
        var staff = TestData.Cashier(test);
        Assert.True(TestData.Permissions(test).Set(TestData.Owner, staff.Id, Modules.Suppliers, true).Ok);

        var automatic = Ledger(test).Return(staff, Input(fixture,
            Part(PaymentRoutes.Cash, 100000), Part(ReturnPaymentRoutes.Goods, 50000)));
        Assert.False(automatic.Ok);
        Assert.Contains("Credit/Advance", automatic.Error!);

        var explicitCredit = Ledger(test).Return(staff, Input(fixture,
            Part(PaymentRoutes.Cash, 100000), Part(PaymentRoutes.Credit, 100000)));
        Assert.False(explicitCredit.Ok);
        Assert.Contains("Credit/Advance", explicitCredit.Error!);
        Assert.Equal(0L, Number(test, "SELECT COUNT(*) FROM supplier_returns;"));
        Assert.Equal(100d, BatchQuantity(test, fixture.Batch));
        Assert.Equal(500000L, Payable(test, fixture.Supplier));
    }

    [Fact]
    public void BlankLegacyInputKeepsTheCreditNoteDefault()
    {
        using var test = new TestDatabase();
        var fixture = Fixture(test);
        var input = Input(fixture);
        input.PaymentPlanIsExplicit = false;
        input.RefundMethod = string.Empty;
        input.PaymentParts.Clear();

        var result = Ledger(test).Return(TestData.Owner, input);
        Assert.True(result.Ok, result.Error);
        Assert.Equal("credit", result.Value!.RefundMethod);
        Assert.Equal(200000L, result.Value.CreditPaisa);
        Assert.Equal(300000L, Payable(test, fixture.Supplier));
        Assert.Equal(0L, Number(test, "SELECT settled FROM supplier_returns;"));
    }

    [Fact]
    public void DirectOnlineReturnWritesOneWalletArrivalAndLeavesPayableAlone()
    {
        using var test = new TestDatabase();
        var fixture = Fixture(test);
        var input = Input(fixture);
        input.PaymentPlanIsExplicit = false;
        input.RefundMethod = PaymentRoutes.Online;
        input.RefundTag = null;
        input.PaymentParts.Clear();
        var missingWallet = Ledger(test).Return(TestData.Owner, input);
        Assert.False(missingWallet.Ok);
        Assert.Contains("wallet", missingWallet.Error!, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0L, Number(test, "SELECT COUNT(*) FROM supplier_returns;"));

        input.RefundTag = OnlineLedgerService.Easypaisa;
        var result = Ledger(test).Return(TestData.Owner, input);
        Assert.True(result.Ok, result.Error);
        Assert.Equal(200000L, result.Value!.OnlinePaisa);
        Assert.Equal(500000L, Payable(test, fixture.Supplier));
        Assert.Equal(1L, Number(test, "SELECT COUNT(*) FROM online_entries WHERE supplier_return_id IS NOT NULL AND direction='in';"));
        Assert.Equal(0L, Number(test, "SELECT COUNT(*) FROM payments;"));
        var page = Ledger(test).Page(TestData.Owner, fixture.Supplier);
        Assert.True(page.Ok, page.Error);
        Assert.True(page.Value!.BooksMatch, page.Value.BooksLabel);
        Assert.Equal(0L, page.Value.Summary.CreditedPaisa);
        Assert.Equal(200000L, page.Value.Summary.RefundedPaisa);
        Assert.Contains(page.Value.Lines, line => line.Kind == "online_return" && line.KindLabel == "Returned (online received)");
    }
}
