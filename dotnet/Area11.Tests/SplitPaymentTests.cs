using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// Split payment (Spec 8.5.2, 13.3): half cash and half online, or half cash and half credit.
///
/// The rule that matters to the shop's money: **credit is not cash**. A credit part must never be
/// written as a `payments` row, or the drawer would show money the shop never received.
/// </summary>
public sealed class SplitPaymentTests
{
    private static SaleInput Split(int productId, params (string Method, long Amount)[] parts)
    {
        var input = TestData.Cart(productId);
        input.PaymentMethod = "split";
        input.Payments = parts
            .Select(part => new SalePaymentInput { Method = part.Method, AmountPaisa = part.Amount })
            .ToList();

        return input;
    }

    [Fact]
    public void HalfCashHalfOnline_IsOneBillWithTwoPaymentRows()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var sales = TestData.Sales(test);

        var input = Split(product, ("cash", 15000), ("online", 15000));
        input.TenderedPaisa = 20000;                 // customer hands over Rs 200 in cash

        var result = sales.Create(input, TestData.Owner);

        Assert.True(result.Ok, result.Error);
        Assert.Equal(30000L, result.Value!.TotalPaisa);
        Assert.Equal(30000L, result.Value.PaidPaisa);
        Assert.Equal(0L, result.Value.DuePaisa);
        Assert.Equal(5000L, result.Value.ChangePaisa);   // change comes off the CASH part only

        using var connection = test.Database.Open();
        var method = test.Database.QuerySingle<string>(connection,
            "SELECT payment_method FROM sales WHERE id = @id;", new { id = result.Value.SaleId });
        Assert.Equal("split", method);

        var rows = test.Database.Query<TestData.PaymentDbRow>(connection,
            "SELECT method, amount_paisa AS amountPaisa FROM payments WHERE sale_id = @id ORDER BY id;",
            new { id = result.Value.SaleId });

        Assert.Equal(2, rows.Count);
        Assert.Equal(15000L, rows.Single(row => row.Method == "cash").AmountPaisa);
        Assert.Equal(15000L, rows.Single(row => row.Method == "online").AmountPaisa);
    }

    [Fact]
    public void CashPlusCredit_PutsTheCreditOnTheKhataAndNeverInTheDrawer()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var customer = TestData.AddCreditCustomer(test);
        var sales = TestData.Sales(test);

        var input = Split(product, ("cash", 10000), ("credit", 20000));
        input.CustomerId = customer;

        var result = sales.Create(input, TestData.Owner);

        Assert.True(result.Ok, result.Error);
        Assert.Equal(10000L, result.Value!.PaidPaisa);
        Assert.Equal(20000L, result.Value.DuePaisa);

        using var connection = test.Database.Open();

        var status = test.Database.QuerySingle<string>(connection,
            "SELECT status FROM sales WHERE id = @id;", new { id = result.Value.SaleId });
        Assert.Equal("partial", status);

        var paymentRows = test.Database.Query<TestData.PaymentDbRow>(connection,
            "SELECT method, amount_paisa AS amountPaisa FROM payments WHERE sale_id = @id;",
            new { id = result.Value.SaleId });

        Assert.Single(paymentRows);
        Assert.Equal("cash", paymentRows[0].Method);

        var balance = test.Database.QuerySingle<long>(connection,
            "SELECT balance_paisa FROM customers WHERE id = @id;", new { id = customer });
        Assert.Equal(20000L, balance);
    }

    [Fact]
    public void OnlyAnExplicitSplitMayFoldTheRemainderIntoCash()
    {
        using (var test = new TestDatabase())
        {
            var product = TestData.AddProduct(test);
            var sales = TestData.Sales(test);

            // The cashier selected split and typed only the online part; its remainder is cash (Spec 13.3.2).
            var result = sales.Create(Split(product, ("online", 10000)), TestData.Owner);

            Assert.True(result.Ok, result.Error);
            Assert.Equal(30000L, result.Value!.PaidPaisa);

            using var connection = test.Database.Open();
            var rows = test.Database.Query<TestData.PaymentDbRow>(connection,
                "SELECT method, amount_paisa AS amountPaisa FROM payments WHERE sale_id = @id ORDER BY id;",
                new { id = result.Value.SaleId });

            Assert.Equal(2, rows.Count);
            Assert.Equal(20000L, rows.Single(row => row.Method == "cash").AmountPaisa);
        }

        using var strict = new TestDatabase();
        var strictProduct = TestData.AddProduct(strict);
        // Card is removed from new payment flows, so use Online to reach the shortfall rule
        // instead of being refused earlier for the removed tender.
        var incomplete = Split(strictProduct, ("online", 10000));
        incomplete.PaymentMethod = "online";
        var refused = TestData.Sales(strict).Create(incomplete, TestData.Owner);
        Assert.False(refused.Ok);
        Assert.Contains("no cash was assumed", refused.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        using var strictConnection = strict.Database.Open();
        Assert.Equal(0L, Convert.ToInt64(strict.Database.Scalar(strictConnection, "SELECT COUNT(1) FROM sales;") ?? 0L));
    }

    [Fact]
    public void ExplicitStagedSplitQuoteShowsTheUnallocatedBalanceAndPostingRefusesIt()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test, retailPaisa: 100000);
        var sales = TestData.Sales(test);
        var input = TestData.Cart(product);
        input.PaymentMethod = "split";
        input.PaymentPlanIsExplicit = true;
        input.TenderedPaisa = 50000;

        var quote = sales.Quote(input, TestData.Owner);
        Assert.True(quote.Ok, quote.Error);
        Assert.Equal(100000L, quote.Value!.TotalPaisa);
        Assert.Equal(50000L, quote.Value.CashPartPaisa);
        Assert.Equal(50000L, quote.Value.PaymentRemainingPaisa);

        var refused = sales.Create(input, TestData.Owner);
        Assert.False(refused.Ok);
        Assert.Contains("short by Rs 500", refused.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0L, test.Database.Read(c => test.Database.QuerySingle<long>(c, "SELECT COUNT(*) FROM sales;")));
    }

    [Fact]
    public void ExplicitStagedCashOverpaymentProducesChangeAndCoversTheBill()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test, retailPaisa: 100000);
        var sales = TestData.Sales(test);
        var input = TestData.Cart(product);
        input.PaymentMethod = "split";
        input.PaymentPlanIsExplicit = true;
        input.TenderedPaisa = 120000;

        var quote = sales.Quote(input, TestData.Owner);
        Assert.True(quote.Ok, quote.Error);
        Assert.Equal(0L, quote.Value!.PaymentRemainingPaisa);
        Assert.Equal(100000L, quote.Value.CashPartPaisa);
        Assert.Equal(20000L, quote.Value.ChangePaisa);

        var sale = sales.Create(input, TestData.Owner);
        Assert.True(sale.Ok, sale.Error);
        Assert.Equal(100000L, sale.Value!.PaidPaisa);
        Assert.Equal(120000L, sale.Value.CashReceivedPaisa);
        Assert.Equal(20000L, sale.Value.ChangePaisa);

        // Even if Online has already covered the bill, any extra cash handed over is still returned.
        var onlineProduct = TestData.AddProduct(test, retailPaisa: 100000, name: "Online-covered medicine");
        var mixedInput = TestData.Cart(onlineProduct);
        mixedInput.PaymentMethod = "split";
        mixedInput.PaymentPlanIsExplicit = true;
        mixedInput.TenderedPaisa = 20000;
        mixedInput.Payments = new List<SalePaymentInput>
        {
            new() { Method = "online", AmountPaisa = 100000, Tag = "easypaisa" }
        };
        var mixedQuote = sales.Quote(mixedInput, TestData.Owner);
        Assert.True(mixedQuote.Ok, mixedQuote.Error);
        Assert.Equal(0L, mixedQuote.Value!.CashPartPaisa);
        Assert.Equal(20000L, mixedQuote.Value.ChangePaisa);
        var mixedSale = sales.Create(mixedInput, TestData.Owner);
        Assert.True(mixedSale.Ok, mixedSale.Error);
        Assert.Equal(100000L, mixedSale.Value!.PaidPaisa);
        Assert.Equal(20000L, mixedSale.Value.CashReceivedPaisa);
        Assert.Equal(20000L, mixedSale.Value.ChangePaisa);
    }

    [Fact]
    public void ExplicitStagedOnlineAndCreditPartsCannotExceedTheBill()
    {
        foreach (var method in new[] { "online", "credit" })
        {
            using var test = new TestDatabase();
            var product = TestData.AddProduct(test, retailPaisa: 100000);
            var customer = method == "credit" ? TestData.AddCreditCustomer(test) : (int?)null;
            var sales = TestData.Sales(test);
            var input = TestData.Cart(product, customerId: customer);
            input.PaymentMethod = "split";
            input.PaymentPlanIsExplicit = true;
            input.Payments = new List<SalePaymentInput>
            {
                new() { Method = method, AmountPaisa = 120000 }
            };

            var quote = sales.Quote(input, TestData.Owner);
            Assert.False(quote.Ok);
            Assert.Contains("more than the bill", quote.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);

            var refused = sales.Create(input, TestData.Owner);
            Assert.False(refused.Ok);
            Assert.Equal(0L, test.Database.Read(c => test.Database.QuerySingle<long>(c, "SELECT COUNT(*) FROM sales;")));
        }
    }

    [Fact]
    public void ExplicitStagedSplitCanCoverCashOnlineAndCreditInRepeatedParts()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test, retailPaisa: 100000);
        var customer = TestData.AddCreditCustomer(test);
        var sales = TestData.Sales(test);
        var input = TestData.Cart(product, customerId: customer);
        input.PaymentMethod = "split";
        input.PaymentPlanIsExplicit = true;
        input.TenderedPaisa = 20000;
        input.Payments = new List<SalePaymentInput>
        {
            new() { Method = "online", AmountPaisa = 30000, Tag = "easypaisa", TransactionRef = "A" },
            new() { Method = "online", AmountPaisa = 10000, Tag = "easypaisa", TransactionRef = "B" },
            new() { Method = "credit", AmountPaisa = 25000 },
            new() { Method = "credit", AmountPaisa = 15000 }
        };

        var result = sales.Create(input, TestData.Owner);

        Assert.True(result.Ok, result.Error);
        Assert.Equal(60000L, result.Value!.PaidPaisa);
        Assert.Equal(40000L, result.Value.DuePaisa);
        Assert.Equal(20000L, result.Value.CashReceivedPaisa);
        Assert.Equal(0L, result.Value.ChangePaisa);
        var paymentRows = test.Database.Read(c => test.Database.QuerySingle<long>(c,
            "SELECT COUNT(*) FROM payments WHERE sale_id = (SELECT id FROM sales ORDER BY id DESC LIMIT 1) AND method = 'online';"));
        Assert.Equal(2L, paymentRows);
    }

    [Fact]
    public void PartsThatAddUpToMore_AreRefused()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var sales = TestData.Sales(test);

        var result = sales.Create(Split(product, ("cash", 20000), ("online", 20000)), TestData.Owner);

        Assert.False(result.Ok);
        Assert.Contains("more than the bill", result.Error);

        using var connection = test.Database.Open();
        var count = Convert.ToInt64(test.Database.Scalar(connection, "SELECT COUNT(1) FROM sales;") ?? 0L);
        Assert.Equal(0L, count);      // nothing half-saved
    }

    [Fact]
    public void ACreditPartWithoutACustomer_IsRefused()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var sales = TestData.Sales(test);

        var result = sales.Create(Split(product, ("cash", 10000), ("credit", 20000)), TestData.Owner);

        Assert.False(result.Ok);
        Assert.Contains("customer", result.Error);
    }

    [Fact]
    public void TheCreditLimit_AppliesToTheCreditPartOnly()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var customer = TestData.AddCustomer(test, limitPaisa: 5000);
        var sales = TestData.Sales(test);

        // Two settings decide this: the block must be ON and the person must not be the owner
        // (spec 13.4.2 always allows the owner), so the limit is tested from the counter. The block
        // now ships ON (owner, 2026-12-06) and is still set here explicitly, so this test proves the
        // rule and not the default.
        Assert.True(test.Settings.Set("credit.blockOverLimit", true, TestData.Owner).Ok);
        var cashier = TestData.Cashier(test);

        var tooMuch = Split(product, ("cash", 20000), ("credit", 10000));
        tooMuch.CustomerId = customer;
        var refused = sales.Create(tooMuch, cashier);

        Assert.False(refused.Ok);
        Assert.Contains("credit limit", refused.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);

        // The cash part is not credit: Rs 25,000 cash and Rs 5,000 khata fit a Rs 5,000 limit.
        var fits = Split(product, ("cash", 25000), ("credit", 5000));
        fits.CustomerId = customer;
        var ok = sales.Create(fits, cashier);

        Assert.True(ok.Ok, ok.Error);
        Assert.Equal(5000L, ok.Value!.DuePaisa);
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("manager")]
    [InlineData("cashier")]
    public void AZeroCustomerLimitIsAHardZeroForEveryRole(string role)
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var customer = TestData.AddCustomer(test); // zero is the hard ceiling, not unlimited credit.
        var actor = role switch
        {
            "owner" => TestData.Owner,
            "manager" => TestData.AddUser(test, "manager"),
            _ => TestData.Cashier(test)
        };
        var input = Split(product, ("cash", 20000), ("credit", 10000));
        input.CustomerId = customer;

        var result = TestData.Sales(test).Create(input, actor);

        Assert.False(result.Ok);
        Assert.Contains("credit limit", result.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("no role can bypass", result.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0L, test.Database.Read(c => test.Database.QuerySingle<long>(c, "SELECT COUNT(*) FROM sales;")));
        Assert.Equal(0L, test.Database.Read(c => test.Database.QuerySingle<long>(c,
            "SELECT balance_paisa FROM customers WHERE id=@id;", new { id = customer })));
    }

    [Theory]
    [InlineData("owner")]
    [InlineData("manager")]
    [InlineData("cashier")]
    public void NoRoleOrLegacySettingCanBypassTheCustomerCreditLimit(string role)
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var customer = TestData.AddCustomer(test, limitPaisa: 5000);
        var sales = TestData.Sales(test);
        var actor = role switch
        {
            "owner" => TestData.Owner,
            "manager" => TestData.AddUser(test, "manager"),
            _ => TestData.Cashier(test)
        };

        // Simulate an upgraded shop that still has the old bypass switches stored. They are ignored.
        test.Database.Tx(connection => test.Database.Execute(connection, @"
INSERT OR REPLACE INTO settings(key,value,updated_at) VALUES
('credit.blockOverLimit','false','2026-11-30 00:00:00'),
('credit.managerCanOverride','true','2026-11-30 00:00:00');"));
        test.Settings.Reload();

        var over = Split(product, ("cash", 20000), ("credit", 10000));
        over.CustomerId = customer;
        var result = sales.Create(over, actor);

        Assert.False(result.Ok);
        Assert.Contains("credit limit", result.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("no role can bypass", result.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0L, test.Database.Read(c => test.Database.QuerySingle<long>(c, "SELECT COUNT(*) FROM sales;")));
        Assert.Equal(0L, test.Database.Read(c => test.Database.QuerySingle<long>(c, "SELECT COUNT(*) FROM payments;")));
        Assert.Equal(0L, test.Database.Read(c => test.Database.QuerySingle<long>(c,
            "SELECT balance_paisa FROM customers WHERE id=@id;", new { id = customer })));
    }

    [Fact]
    public void CashHanded_IsCheckedAgainstTheCashPart_NotTheWholeBill()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var sales = TestData.Sales(test);

        // Cash part is 10,000 paisa; the cashier types 5,000 - not enough for the cash part even
        // though the online part covers the rest.
        var input = Split(product, ("cash", 10000), ("online", 20000));
        input.TenderedPaisa = 5000;

        var result = sales.Create(input, TestData.Owner);

        Assert.False(result.Ok);
        Assert.Contains("cash part", result.Error);
    }

    [Fact]
    public void TheReceipt_ShowsEveryPartAndTheChange()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var sales = TestData.Sales(test);

        var input = Split(product, ("cash", 15000), ("online", 15000));
        input.TenderedPaisa = 20000;
        var sale = sales.Create(input, TestData.Owner);
        Assert.True(sale.Ok, sale.Error);

        var receipt = new ReceiptService(test.Database, test.Settings, test.Log, TestData.Permissions(test)).Build(sale.Value!.SaleId, TestData.Owner);
        Assert.True(receipt.Ok, receipt.Error);

        var text = receipt.Value!.PlainText;
        Assert.Contains("Cash", text);
        Assert.Contains("Online", text);
        Assert.Contains("150.00", text);
        Assert.Contains("Change", text);
        Assert.Contains("50.00", text);
    }

    [Fact]
    public void APlainSale_StillHasExactlyOnePaymentRow()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var sales = TestData.Sales(test);

        var result = sales.Create(TestData.Cart(product), TestData.Owner);

        Assert.True(result.Ok, result.Error);

        using var connection = test.Database.Open();
        var rows = test.Database.Query<TestData.PaymentDbRow>(connection,
            "SELECT method, amount_paisa AS amountPaisa FROM payments WHERE sale_id = @id;",
            new { id = result.Value!.SaleId });

        Assert.Single(rows);
        Assert.Equal("cash", rows[0].Method);
        Assert.Equal(30000L, rows[0].AmountPaisa);
    }
}
