using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// C3 stage 2: the pure return planner is used by the same quote/save path as the Returns screen.
/// These are synthetic databases only; no shop data or production wallet is touched.
/// </summary>
public sealed class ReturnSplitIntegrationTests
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

    private static long CountReturns(TestDatabase test)
    {
        using var connection = test.Database.Open();
        return Convert.ToInt64(test.Database.Scalar(connection, "SELECT COUNT(*) FROM sale_returns;") ?? -1L);
    }

    [Fact]
    public void CashGoodsAndAutomaticCreditPostTogether()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test, retailPaisa: 500000);
        var customer = TestData.AddCreditCustomer(test);
        var sales = TestData.Sales(test);
        var returns = TestData.Returns(test);
        var sale = sales.Create(TestData.Cart(product, method: "credit", customerId: customer), TestData.Owner);
        Assert.True(sale.Ok, sale.Error);
        Assert.True(TestData.Ledger(test).Collect(TestData.Owner, customer, 200000, "cash", null).Ok);

        var input = Split(TestData.Return(sale.Value!, 1),
            Part(PaymentRoutes.Cash, 200000),
            Part(ReturnPaymentRoutes.Goods, 200000));
        input.ConfirmCustomerKhataOffset = true;

        var quote = returns.Quote(input, TestData.Owner);
        Assert.True(quote.Ok, quote.Error);
        Assert.Equal(500000L, quote.Value!.RefundPaisa);
        Assert.Equal(200000L, quote.Value.CashPaisa);
        Assert.Equal(200000L, quote.Value.GoodsPaisa);
        Assert.Equal(100000L, quote.Value.CreditReducedPaisa);

        var result = returns.Create(input, TestData.Owner);
        Assert.True(result.Ok, result.Error);
        Assert.Equal("split", result.Value!.RefundMethod);
        Assert.Equal(200000L, result.Value.CashPaisa);
        Assert.Equal(200000L, result.Value.GoodsPaisa);
        Assert.Equal(100000L, result.Value.CreditReducedPaisa);
        AssertSplitHistoryAndReceipt(test, sale.Value!.SaleId, result.Value.Code, online: false);

        using var connection = test.Database.Open();
        var row = test.Database.QuerySingle<ReturnSplitRow>(connection, @"
SELECT cash_refund_paisa AS CashPaisa, credit_reduced_paisa AS CreditPaisa,
       online_refund_paisa AS OnlinePaisa, product_refund_paisa AS GoodsPaisa,
       refund_method AS RefundMethod
FROM sale_returns WHERE id = @id;", new { id = result.Value.ReturnId });
        Assert.NotNull(row);
        Assert.Equal(200000L, row.CashPaisa);
        Assert.Equal(100000L, row.CreditPaisa);
        Assert.Equal(0L, row.OnlinePaisa);
        Assert.Equal(200000L, row.GoodsPaisa);
        Assert.Equal("split", row.RefundMethod);

        var balance = test.Database.QuerySingle<long>(connection,
            "SELECT balance_paisa FROM customers WHERE id = @id;", new { id = customer });
        Assert.Equal(200000L, balance);
    }

    [Fact]
    public void CashAndGoodsCanCoverTheWholeReturnWithoutInventingCredit()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var sales = TestData.Sales(test);
        var returns = TestData.Returns(test);
        var sale = sales.Create(TestData.Cart(product), TestData.Owner);
        Assert.True(sale.Ok, sale.Error);

        var input = Split(TestData.Return(sale.Value!, 1),
            Part(PaymentRoutes.Cash, 10000),
            Part(ReturnPaymentRoutes.Goods, 20000));
        var result = returns.Create(input, TestData.Owner);

        Assert.True(result.Ok, result.Error);
        Assert.Equal(10000L, result.Value!.CashPaisa);
        Assert.Equal(20000L, result.Value.GoodsPaisa);
        Assert.Equal(0L, result.Value.CreditReducedPaisa);
        Assert.Equal(0L, result.Value.OnlinePaisa);
    }

    [Fact]
    public void CreditSplitRequiresExplicitKhataConfirmationAndWritesNothing()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var customer = TestData.AddCreditCustomer(test);
        var sales = TestData.Sales(test);
        var returns = TestData.Returns(test);
        var sale = sales.Create(TestData.Cart(product, method: "credit", customerId: customer), TestData.Owner);
        Assert.True(sale.Ok, sale.Error);

        var input = Split(TestData.Return(sale.Value!, 1));
        var result = returns.Create(input, TestData.Owner);

        Assert.False(result.Ok);
        Assert.Contains("Khata", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0L, CountReturns(test));
    }

    [Fact]
    public void OnlineSplitCreatesOnePendingWalletPayout()
    {
        using var test = new TestDatabase();
        var firstProduct = TestData.AddProduct(test, costPaisa: 1000, retailPaisa: 10000, name: "Synthetic first");
        var secondProduct = TestData.AddProduct(test, costPaisa: 1000, retailPaisa: 10000, name: "Synthetic second");
        var sales = TestData.Sales(test);
        var returns = TestData.Returns(test);
        TestData.FundWallet(test, 50000, OnlineLedgerService.Easypaisa);
        var cart = TestData.Cart(firstProduct);
        cart.Lines.Add(new SaleLineInput { ProductId = secondProduct, Unit = "base", Quantity = 1 });
        var sale = sales.Create(cart, TestData.Owner);
        Assert.True(sale.Ok, sale.Error);

        var input = TestData.Return(sale.Value!, 1);
        input.Lines.Add(new ReturnLineInput
        {
            SaleItemId = sale.Value!.SaleItemIds[1],
            QtyBase = 1
        });
        Split(input,
            Part(PaymentRoutes.Online, 5001, OnlineLedgerService.Easypaisa),
            Part(ReturnPaymentRoutes.Goods, 14999));
        var result = returns.Create(input, TestData.Owner);
        Assert.True(result.Ok, result.Error);
        Assert.Equal("split", result.Value!.RefundMethod);
        Assert.Equal(sale.Value.TotalPaisa, result.Value.RefundPaisa);
        Assert.Equal(5001L, result.Value.OnlinePaisa);
        Assert.Equal(14999L, result.Value.GoodsPaisa);
        AssertSplitBooksHonest(test);
        AssertSplitHistoryAndReceipt(test, sale.Value!.SaleId, result.Value.Code, online: true);

        using (var afterCreateConnection = test.Database.Open())
        {
            var rows = test.Database.Query<ReturnSplitRow>(afterCreateConnection, @"
SELECT refund_paisa AS RefundPaisa, cash_refund_paisa AS CashPaisa,
       credit_reduced_paisa AS CreditPaisa, online_refund_paisa AS OnlinePaisa,
       product_refund_paisa AS GoodsPaisa, refund_method AS RefundMethod
FROM sale_returns WHERE code = @code ORDER BY id;", new { code = result.Value.Code });
            Assert.Equal(2, rows.Count);
            Assert.All(rows, row => Assert.Equal(row.RefundPaisa,
                row.CashPaisa + row.CreditPaisa + row.OnlinePaisa + row.GoodsPaisa));
        }

        var pending = returns.PendingOnlineRefunds(TestData.Owner);
        Assert.True(pending.Ok, pending.Error);
        var row = Assert.Single(pending.Value!);
        Assert.Equal(result.Value.ReturnId, row.ReturnId);
        Assert.Equal(5001L, row.AmountPaisa);
        Assert.Equal(5001L, row.UnsettledPaisa);

        var paid = returns.WriteOnlineRefund(row.ReturnId, TestData.Owner);
        Assert.True(paid.Ok, paid.Error);
        Assert.Equal("split", paid.Value!.RefundMethod);
        Assert.Equal(sale.Value.TotalPaisa, paid.Value.RefundPaisa);
        Assert.Equal(5001L, paid.Value.OnlinePaisa);
        Assert.Equal(14999L, paid.Value.GoodsPaisa);
        AssertSplitBooksHonest(test);

        using (var connection = test.Database.Open())
        {
            var ledger = new OnlineLedgerService(test.Database, test.Audit, test.Log);
            Assert.Equal(44999L, ledger.BalancePaisa(connection, OnlineLedgerService.Easypaisa));
            Assert.Equal(1L, Convert.ToInt64(test.Database.Scalar(connection,
                "SELECT COUNT(*) FROM online_entries WHERE return_id = @id AND direction = 'out';",
                new { id = row.ReturnId }) ?? -1L));
            Assert.Equal(0L, Convert.ToInt64(test.Database.Scalar(connection,
                "SELECT COALESCE(SUM(unsettled_paisa), 0) FROM sale_returns WHERE code = @code;",
                new { code = result.Value.Code }) ?? -1L));
        }

        Assert.Empty(returns.PendingOnlineRefunds(TestData.Owner).Value!);
        var again = returns.WriteOnlineRefund(row.ReturnId, TestData.Owner);
        Assert.False(again.Ok);
        Assert.Contains("already left the wallet", again.Error, StringComparison.OrdinalIgnoreCase);

        using (var mismatchConnection = test.Database.Open())
        {
            test.Database.Execute(mismatchConnection,
                "UPDATE online_entries SET tag = '' WHERE return_id = @id AND direction = 'out';",
                new { id = row.ReturnId });
        }
        var mismatch = returns.PendingOnlineRefunds(TestData.Owner);
        Assert.True(mismatch.Ok, mismatch.Error);
        var mismatchRow = Assert.Single(mismatch.Value!);
        Assert.True(mismatchRow.HasWalletMismatch);
        Assert.False(mismatchRow.IsReadyToPay);
    }

    [Fact]
    public void OverSplitIsRefusedWithoutWritingAReturn()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var sales = TestData.Sales(test);
        var returns = TestData.Returns(test);
        var sale = sales.Create(TestData.Cart(product), TestData.Owner);
        Assert.True(sale.Ok, sale.Error);

        var input = Split(TestData.Return(sale.Value!, 1), Part(PaymentRoutes.Cash, 40000));
        var result = returns.Create(input, TestData.Owner);

        Assert.False(result.Ok);
        Assert.Contains("exceeds", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0L, CountReturns(test));
    }

    [Fact]
    public void OnlineSplitWithoutWalletIsRefused()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var sales = TestData.Sales(test);
        var returns = TestData.Returns(test);
        var sale = sales.Create(TestData.Cart(product), TestData.Owner);
        Assert.True(sale.Ok, sale.Error);

        var input = Split(TestData.Return(sale.Value!, 1),
            Part(PaymentRoutes.Online, 10000),
            Part(ReturnPaymentRoutes.Goods, 20000));
        var result = returns.Create(input, TestData.Owner);

        Assert.False(result.Ok);
        Assert.Contains("wallet", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0L, CountReturns(test));

        var multipleWallets = Split(TestData.Return(sale.Value!, 1),
            Part(PaymentRoutes.Online, 10000, OnlineLedgerService.Easypaisa),
            Part(PaymentRoutes.Online, 10000, OnlineLedgerService.JazzCash),
            Part(ReturnPaymentRoutes.Goods, 10000));
        var multipleResult = returns.Create(multipleWallets, TestData.Owner);
        Assert.False(multipleResult.Ok);
        Assert.Contains("one Wallet", multipleResult.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0L, CountReturns(test));
    }

    [Fact]
    public void UnknownSplitPartNeverFallsBackToCash()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var sales = TestData.Sales(test);
        var returns = TestData.Returns(test);
        var sale = sales.Create(TestData.Cart(product), TestData.Owner);
        Assert.True(sale.Ok, sale.Error);

        var input = Split(TestData.Return(sale.Value!, 1), Part("mystery", 30000));
        var result = returns.Create(input, TestData.Owner);

        Assert.False(result.Ok);
        Assert.Contains("invalid route", result.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0L, CountReturns(test));

        var wrongRoute = TestData.Return(sale.Value!, 1);
        wrongRoute.PaymentPlanIsExplicit = true;
        wrongRoute.RefundMethod = PaymentRoutes.Cash;
        wrongRoute.PaymentParts = new List<PaymentPart> { Part(PaymentRoutes.Cash, 30000) };
        var wrongResult = returns.Create(wrongRoute, TestData.Owner);
        Assert.False(wrongResult.Ok);
        Assert.Contains("split method", wrongResult.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0L, CountReturns(test));
    }

    private static void AssertSplitHistoryAndReceipt(TestDatabase test, int saleId, string code, bool online)
    {
        var history = new SaleHistoryService(
            test.Database,
            new ReceiptService(test.Database, test.Settings, test.Log, TestData.Permissions(test)),
            TestData.ReturnReceipts(test), test.Audit,
            new PermissionService(test.Database, test.Log, test.Audit), test.Log);
        var detail = history.Open(TestData.Owner, saleId);
        Assert.True(detail.Ok, detail.Error);
        Assert.NotEmpty(detail.Value!.Returns);
        foreach (var row in detail.Value.Returns)
        {
            Assert.Contains("goods exchange", row.MoneyLabel, StringComparison.OrdinalIgnoreCase);
            if (online)
            {
                Assert.Contains("online owed", row.MoneyLabel, StringComparison.OrdinalIgnoreCase);
            }
            else
            {
                Assert.Contains("cash back", row.MoneyLabel, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("off the khata", row.MoneyLabel, StringComparison.OrdinalIgnoreCase);
            }
        }

        var receipt = TestData.ReturnReceipts(test).Build(code, TestData.Owner);
        Assert.True(receipt.Ok, receipt.Error);
        Assert.Contains("Goods exchange", receipt.Value!.PlainText, StringComparison.OrdinalIgnoreCase);
        if (online)
        {
            Assert.Contains("Online refund", receipt.Value.PlainText, StringComparison.OrdinalIgnoreCase);
        }
        else
        {
            Assert.Contains("Cash refunded", receipt.Value.PlainText, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Khata reduced", receipt.Value.PlainText, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static void AssertSplitBooksHonest(TestDatabase test)
    {
        var report = new BookCheckService(test.Database, TestData.Permissions(test), test.Log, test.Settings)
            .Run(TestData.Owner);
        Assert.True(report.Ok, report.Error);
        var rule = report.Value!.Rules.Single(item =>
            item.Title == "An online refund is paid once and says so");
        Assert.Empty(rule.Findings);
    }

    private sealed class ReturnSplitRow
    {
        public long RefundPaisa { get; set; }
        public long CashPaisa { get; set; }
        public long CreditPaisa { get; set; }
        public long OnlinePaisa { get; set; }
        public long GoodsPaisa { get; set; }
        public string RefundMethod { get; set; } = string.Empty;
    }
}
