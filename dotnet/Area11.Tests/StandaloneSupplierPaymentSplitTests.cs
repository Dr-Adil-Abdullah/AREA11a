using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// Synthetic checks for the owner's standalone Supplier payment split rule. These are not
/// bill-based purchase rules and do not authorize Customer, Doctor, Money Flow, or real-data writes.
/// </summary>
public sealed class StandaloneSupplierPaymentSplitTests
{
    private const long Balance = 1_000_000; // Rs 10,000

    private static PaymentPart Part(string route, long amount, string? wallet = null) => new()
    {
        Route = route,
        AmountPaisa = amount,
        WalletId = wallet
    };

    private static AccountPaymentPlanResult Plan(long total, long balance, params PaymentPart[] parts) =>
        AccountPaymentPlanValidator.Validate(new PaymentPlan
        {
            Route = PaymentRoutes.Split,
            TotalPaisa = total,
            Parts = parts.ToList()
        }, balance);

    private static SupplierLedgerService Ledger(TestDatabase test, OperationIdentityService? identity = null) =>
        new(test.Database, test.Audit, new NumberingService(test.Settings), test.Settings,
            TestData.Permissions(test), test.Log, identity);

    private static long Number(TestDatabase test, string sql) =>
        test.Database.Read(connection => Convert.ToInt64(test.Database.Scalar(connection, sql)));

    private static long WalletBalance(TestDatabase test, string tag) =>
        test.Database.Read(connection =>
            new OnlineLedgerService(test.Database, test.Audit, test.Log).BalancePaisa(connection, tag));

    [Fact]
    public void PlannerUsesOnlyTheUnpaidRemainderAsCredit()
    {
        var parts = new[]
        {
            Part(PaymentRoutes.Cash, 500_000),
            Part(PaymentRoutes.Online, 200_000, "bank")
        };

        var result = Plan(Balance, Balance, parts);

        Assert.True(result.IsValid, string.Join(" | ", result.Errors));
        Assert.True(result.CanPost);
        Assert.Equal(700_000, result.PaidPaisa);
        Assert.Equal(300_000, result.CreditPaisa);
        Assert.Equal(Balance, result.PartsTotalPaisa);
        Assert.Equal(0, result.RemainingPaisa);
        Assert.Equal(3, result.Parts.Count);
        Assert.Equal(PaymentRoutes.Credit, result.Parts[^1].Route);
        Assert.Equal(300_000, result.Parts[^1].AmountPaisa);
        Assert.Equal(2, parts.Length); // planning does not mutate the caller's list
    }

    [Fact]
    public void PlannerRefusesAnEnteredCreditThatIsNotTheRemainder()
    {
        var result = Plan(Balance, Balance,
            Part(PaymentRoutes.Cash, 500_000),
            Part(PaymentRoutes.Online, 200_000, "bank"),
            Part(PaymentRoutes.Credit, 250_000));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("Credit must equal", StringComparison.Ordinal));
    }

    [Fact]
    public void PlannerRefusesCreditOnlyAndDoesNotInventCash()
    {
        var result = Plan(Balance, Balance, Part(PaymentRoutes.Credit, Balance));

        Assert.False(result.IsValid);
        Assert.Equal(0, result.PaidPaisa);
        Assert.Contains(result.Errors, error => error.Contains("Credit-only", StringComparison.Ordinal));
    }

    [Fact]
    public void PlannerUsesZeroCreditOnTheExactAdvancePath()
    {
        var result = Plan(1_200_000, Balance, Part(PaymentRoutes.Cash, 1_200_000));

        Assert.True(result.IsValid, string.Join(" | ", result.Errors));
        Assert.True(result.CanPost);
        Assert.Equal(1_200_000, result.PaidPaisa);
        Assert.Equal(0, result.CreditPaisa);
        Assert.Equal(1_200_000, result.PartsTotalPaisa);
    }

    [Fact]
    public void PlannerDistinguishesBalanceAdvanceFromOverSplit()
    {
        var advance = Plan(Balance, Balance, Part(PaymentRoutes.Cash, 1_200_000));
        Assert.True(advance.IsValid, string.Join(" | ", advance.Errors));
        Assert.True(advance.CanPost);
        Assert.Equal(1_200_000, advance.PaidPaisa);
        Assert.Equal(0, advance.CreditPaisa);
        Assert.Equal(1_200_000, advance.PartsTotalPaisa);
        Assert.Equal(0, advance.RemainingPaisa);

        var overSplit = Plan(Balance, 2 * Balance, Part(PaymentRoutes.Cash, 1_200_000));
        Assert.False(overSplit.IsValid);
        Assert.Contains(overSplit.Errors, error => error.Contains("exceed the account split total", StringComparison.Ordinal));
    }

    [Fact]
    public void PlannerDoesNotCreateANewPayableThroughCredit()
    {
        var result = Plan(1_200_000, Balance, Part(PaymentRoutes.Cash, 700_000));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("above the current balance", StringComparison.Ordinal));
    }

    [Fact]
    public void SupplierSplitPostsOnlyCashAndOnlineAndReconcilesTheBooks()
    {
        using var test = new TestDatabase();
        var supplier = TestData.AddSupplier(test, openingPaisa: Balance);
        TestData.EnsureDrawerOpen(test);
        TestData.FundWallet(test, 500_000, "bank");

        var result = Ledger(test).Pay(TestData.Owner, supplier, Balance, PaymentRoutes.Split, "synthetic split",
            paymentParts: new List<PaymentPart>
            {
                Part(PaymentRoutes.Cash, 500_000),
                Part(PaymentRoutes.Online, 200_000, "bank")
            });

        Assert.True(result.Ok, result.Error);
        Assert.Equal(700_000, result.Value!.AmountPaisa);
        Assert.Equal(Balance, result.Value.TotalPaisa);
        Assert.Equal(500_000, result.Value.CashPaisa);
        Assert.Equal(200_000, result.Value.OnlinePaisa);
        Assert.Equal(300_000, result.Value.CreditPaisa);
        Assert.Equal(300_000, result.Value.NewBalancePaisa);
        Assert.Equal(300_000, Number(test, $"SELECT balance_paisa FROM suppliers WHERE id={supplier};"));
        Assert.Equal(2, Number(test, $"SELECT COUNT(*) FROM payments WHERE supplier_id={supplier};"));
        Assert.Equal(700_000, Number(test, $"SELECT SUM(amount_paisa) FROM payments WHERE supplier_id={supplier};"));
        Assert.Equal(0, Number(test, $"SELECT COUNT(*) FROM payments WHERE supplier_id={supplier} AND method='credit';"));
        Assert.Equal(300_000, WalletBalance(test, "bank"));

        var page = Ledger(test).Page(TestData.Owner, supplier);
        Assert.True(page.Ok, page.Error);
        Assert.True(page.Value!.BooksMatch, page.Value.BooksLabel);
        Assert.Equal(300_000, page.Value.ExpectedPaisa);
    }

    [Fact]
    public void SupplierSplitUsesTheExistingAdvanceRuleForExcessMoney()
    {
        using var test = new TestDatabase();
        var supplier = TestData.AddSupplier(test, openingPaisa: Balance);
        TestData.EnsureDrawerOpen(test);

        var result = Ledger(test).Pay(TestData.Owner, supplier, Balance, PaymentRoutes.Split, "synthetic advance",
            paymentParts: new List<PaymentPart> { Part(PaymentRoutes.Cash, 1_200_000) });

        Assert.True(result.Ok, result.Error);
        Assert.Equal(Balance, result.Value!.TotalPaisa);
        Assert.Equal(1_200_000, result.Value.AmountPaisa);
        Assert.Equal(0, result.Value.CreditPaisa);
        Assert.Equal(-200_000, result.Value.NewBalancePaisa);
        Assert.Contains("advance", result.Value.AdvanceNote!);
        Assert.Equal(-200_000, Number(test, $"SELECT balance_paisa FROM suppliers WHERE id={supplier};"));
        Assert.Equal(1_200_000, Number(test, $"SELECT SUM(amount_paisa) FROM payments WHERE supplier_id={supplier};"));
    }

    [Fact]
    public void SupplierSplitHonorsDisabledAdvancePolicyWithoutPosting()
    {
        using var test = new TestDatabase();
        Assert.True(test.Settings.Set("advance.supplier.enabled", false, TestData.Owner).Ok);
        var supplier = TestData.AddSupplier(test, openingPaisa: Balance);
        TestData.EnsureDrawerOpen(test);

        var result = Ledger(test).Pay(TestData.Owner, supplier, Balance, PaymentRoutes.Split, "synthetic refused advance",
            paymentParts: new List<PaymentPart> { Part(PaymentRoutes.Cash, 1_200_000) });

        Assert.False(result.Ok);
        Assert.Contains("advances are disabled", result.Error!, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(Balance, Number(test, $"SELECT balance_paisa FROM suppliers WHERE id={supplier};"));
        Assert.Equal(0, Number(test, $"SELECT COUNT(*) FROM payments WHERE supplier_id={supplier};"));
    }

    [Fact]
    public void SupplierSplitWalletFailureRollsBackEveryPart()
    {
        using var test = new TestDatabase();
        var supplier = TestData.AddSupplier(test, openingPaisa: Balance);
        TestData.EnsureDrawerOpen(test);
        TestData.FundWallet(test, 100_000, "bank");

        var result = Ledger(test).Pay(TestData.Owner, supplier, Balance, PaymentRoutes.Split, "synthetic wallet failure",
            paymentParts: new List<PaymentPart>
            {
                Part(PaymentRoutes.Cash, 500_000),
                Part(PaymentRoutes.Online, 200_000, "bank")
            });

        Assert.False(result.Ok);
        Assert.True(result.NoCommitConfirmed);
        Assert.Equal(Balance, Number(test, $"SELECT balance_paisa FROM suppliers WHERE id={supplier};"));
        Assert.Equal(0, Number(test, $"SELECT COUNT(*) FROM payments WHERE supplier_id={supplier};"));
        Assert.Equal(0, Number(test, $"SELECT COUNT(*) FROM online_entries WHERE supplier_id={supplier} AND direction='out';"));
        Assert.Equal(0, Number(test, "SELECT COUNT(*) FROM audit_logs WHERE action='supplier_pay';"));
        Assert.Equal(100_000, WalletBalance(test, "bank"));
    }

    [Fact]
    public void SupplierSplitReplayDoesNotPostTwiceOrChangeItsParts()
    {
        using var test = new TestDatabase();
        var supplier = TestData.AddSupplier(test, openingPaisa: Balance);
        TestData.EnsureDrawerOpen(test);
        TestData.FundWallet(test, 500_000, "bank");
        var identity = new OperationIdentityService(test.Database, test.Audit, test.Log);
        var ledger = Ledger(test, identity);
        var parts = new List<PaymentPart>
        {
            Part(PaymentRoutes.Cash, 500_000),
            Part(PaymentRoutes.Online, 200_000, "bank")
        };

        var first = ledger.Pay(TestData.Owner, supplier, Balance, PaymentRoutes.Split, "synthetic replay",
            "standalone-supplier-split-replay", paymentParts: parts);
        var second = ledger.Pay(TestData.Owner, supplier, Balance, PaymentRoutes.Split, "synthetic replay",
            "standalone-supplier-split-replay", paymentParts: parts);
        var changed = ledger.Pay(TestData.Owner, supplier, Balance, PaymentRoutes.Split, "synthetic replay",
            "standalone-supplier-split-replay", paymentParts: new List<PaymentPart>
            {
                Part(PaymentRoutes.Cash, 600_000),
                Part(PaymentRoutes.Online, 200_000, "bank")
            });

        Assert.True(first.Ok, first.Error);
        Assert.True(second.Ok, second.Error);
        Assert.Equal(first.Value!.PaymentId, second.Value!.PaymentId);
        Assert.False(changed.Ok);
        Assert.Equal(2, Number(test, $"SELECT COUNT(*) FROM payments WHERE supplier_id={supplier};"));
        Assert.Equal(300_000, Number(test, $"SELECT balance_paisa FROM suppliers WHERE id={supplier};"));
    }

    [Fact]
    public void DirectCreditAndCreditOnlySplitAreRefusedWithoutAReceipt()
    {
        using var test = new TestDatabase();
        var supplier = TestData.AddSupplier(test, openingPaisa: Balance);
        var ledger = Ledger(test);

        var direct = ledger.Pay(TestData.Owner, supplier, Balance, PaymentRoutes.Credit, "synthetic direct credit");
        var creditOnly = ledger.Pay(TestData.Owner, supplier, Balance, PaymentRoutes.Split, "synthetic credit only",
            paymentParts: new List<PaymentPart> { Part(PaymentRoutes.Credit, Balance) });

        Assert.False(direct.Ok);
        Assert.False(creditOnly.Ok);
        Assert.Equal(0, Number(test, $"SELECT COUNT(*) FROM payments WHERE supplier_id={supplier};"));
        Assert.Equal(Balance, Number(test, $"SELECT balance_paisa FROM suppliers WHERE id={supplier};"));
    }
}
