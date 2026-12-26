using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>Pure C1 contract tests. These tests do not open a shop database or post a document.</summary>
public sealed class PaymentPlanValidatorTests
{
    private static PaymentPart Part(string route, long amountPaisa, string? walletId = null) =>
        new() { Route = route, AmountPaisa = amountPaisa, WalletId = walletId };

    private static PaymentPlan Direct(string route, long totalPaisa, string? walletId = null) =>
        new() { Route = route, TotalPaisa = totalPaisa, WalletId = walletId };

    private static PaymentPlan Split(long totalPaisa, params PaymentPart[] parts) =>
        new() { Route = PaymentRoutes.Split, TotalPaisa = totalPaisa, Parts = parts.ToList() };

    private static string Errors(PaymentPlanValidationResult result) =>
        string.Join(Environment.NewLine, result.Errors);

    [Fact]
    public void DirectCashAndCredit_AreValidLogicalPlans()
    {
        var cash = PaymentPlanValidator.Validate(Direct(PaymentRoutes.Cash, 100000));
        var credit = PaymentPlanValidator.Validate(Direct(PaymentRoutes.Credit, 100000));

        Assert.True(cash.IsValid, Errors(cash));
        Assert.True(credit.IsValid, Errors(credit));
        Assert.Equal(100000L, cash.PartsTotalPaisa);
        Assert.Equal(0L, cash.RemainingPaisa);
        Assert.Equal(PaymentRoutes.Cash, Assert.Single(cash.Parts).Route);
        Assert.Equal(PaymentRoutes.Credit, Assert.Single(credit.Parts).Route);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("card")]
    [InlineData("cheque")]
    [InlineData("unknown")]
    public void UnknownOrBlankRoutes_AreRejectedWithoutCashFallback(string? route)
    {
        var result = PaymentPlanValidator.Validate(Direct(route!, 100000));

        Assert.False(result.IsValid);
        Assert.Null(result.Route);
        Assert.Contains("no cash fallback", Errors(result));
        Assert.Empty(result.Parts);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void DirectOnline_RequiresAnExplicitWallet(string? wallet)
    {
        var result = PaymentPlanValidator.Validate(Direct(PaymentRoutes.Online, 100000, wallet));

        Assert.False(result.IsValid);
        Assert.Contains("explicitly selected wallet", Errors(result));
        Assert.Contains("no default wallet", Errors(result));
    }

    [Fact]
    public void OnlineWalletIsCheckedAgainstTheSuppliedActiveCatalog()
    {
        var unknown = PaymentPlanValidator.Validate(
            Direct(PaymentRoutes.Online, 100000, "jazzcash"), new[] { "easypaisa" });
        var known = PaymentPlanValidator.Validate(
            Direct(PaymentRoutes.Online, 100000, " EASYPAISA "), new[] { " easypaisa " });

        Assert.False(unknown.IsValid);
        Assert.Contains("not in the supplied active wallet list", Errors(unknown));
        Assert.True(known.IsValid, Errors(known));
        Assert.Equal("EASYPAISA", Assert.Single(known.Parts).WalletId);
    }

    [Fact]
    public void SplitFiveThousandRupeesExample_SumsExactlyWithoutMovingCreditIntoCash()
    {
        // Rs 5,000 = Rs 2,000 cash + Rs 2,000 online + Rs 1,000 credit.
        var plan = new PaymentPlan
        {
            Route = " SPLIT ",
            TotalPaisa = 500000,
            Parts = new List<PaymentPart>
            {
                Part(PaymentRoutes.Cash, 200000),
                new PaymentPart { Route = PaymentRoutes.Online, AmountPaisa = 200000,
                    WalletId = " easypaisa ", TransactionRef = "C1-REF-1" },
                Part(PaymentRoutes.Credit, 100000)
            }
        };

        var result = PaymentPlanValidator.Validate(plan);

        Assert.True(result.IsValid, Errors(result));
        Assert.Equal(PaymentRoutes.Split, result.Route);
        Assert.Equal(500000L, result.PartsTotalPaisa);
        Assert.Equal(0L, result.RemainingPaisa);
        Assert.Equal(new[] { "cash", "online", "credit" }, result.Parts.Select(part => part.Route));
        Assert.Equal("easypaisa", result.Parts[1].WalletId);
        Assert.Equal("C1-REF-1", result.Parts[1].TransactionRef);
        Assert.True(result.CanPost);
        // Validation normalizes copies; it does not rewrite the caller's input.
        Assert.Equal(" SPLIT ", plan.Route);
        Assert.Equal(" easypaisa ", plan.Parts[1].WalletId);
    }

    [Fact]
    public void SplitUnderpayment_IsNotSilentlyFilledWithCash()
    {
        var result = PaymentPlanValidator.Validate(
            Split(500000, Part(PaymentRoutes.Online, 200000, "easypaisa")));

        Assert.False(result.IsValid);
        Assert.Equal(200000L, result.PartsTotalPaisa);
        Assert.Equal(300000L, result.RemainingPaisa);
        Assert.Contains("not assigned to cash", Errors(result));
        Assert.False(result.CanPost);
        Assert.DoesNotContain(result.Parts, part => part.Route == PaymentRoutes.Cash);
    }

    [Fact]
    public void SplitOverpayment_IsRejected()
    {
        var result = PaymentPlanValidator.Validate(
            Split(500000, Part(PaymentRoutes.Cash, 300000), Part(PaymentRoutes.Credit, 300000)));

        Assert.False(result.IsValid);
        Assert.Equal(600000L, result.PartsTotalPaisa);
        Assert.Equal(-100000L, result.RemainingPaisa);
        Assert.Contains("exceed the bill", Errors(result));
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    public void SplitPartsMustHavePositiveAmounts(long amount)
    {
        var result = PaymentPlanValidator.Validate(Split(100000, Part(PaymentRoutes.Cash, amount)));

        Assert.False(result.IsValid);
        Assert.Contains("positive amount", Errors(result));
    }

    [Fact]
    public void NestedSplitAndUnknownPartRoutes_AreRejected()
    {
        var result = PaymentPlanValidator.Validate(Split(100000,
            Part(PaymentRoutes.Split, 50000), Part("card", 50000)));

        Assert.False(result.IsValid);
        Assert.Contains("split cannot be nested", Errors(result));
        Assert.Contains("invalid route", Errors(result));
    }

    [Fact]
    public void SplitRequiresParts_AndPlanWalletIsNotADefault()
    {
        var plan = Direct(PaymentRoutes.Split, 100000, "easypaisa");
        var result = PaymentPlanValidator.Validate(plan);

        Assert.False(result.IsValid);
        Assert.Contains("requires explicit payment parts", Errors(result));
        Assert.Contains("put each wallet id on its online part", Errors(result));
        Assert.Empty(result.Parts);
    }

    [Fact]
    public void EveryOnlineSplitPart_NeedsItsOwnWallet()
    {
        var result = PaymentPlanValidator.Validate(Split(200000,
            Part(PaymentRoutes.Online, 100000),
            Part(PaymentRoutes.Online, 100000, "easypaisa")));

        Assert.False(result.IsValid);
        Assert.Contains("Split part 1 online payment", Errors(result));
        Assert.DoesNotContain("Split part 2 online payment requires", Errors(result));
    }

    [Fact]
    public void CashAndCreditParts_CannotCarryAWallet()
    {
        var result = PaymentPlanValidator.Validate(Split(200000,
            Part(PaymentRoutes.Cash, 100000, "easypaisa"),
            Part(PaymentRoutes.Credit, 100000, "easypaisa")));

        Assert.False(result.IsValid);
        Assert.Equal(2, result.Errors.Count(error => error.Contains("wallet id", StringComparison.Ordinal)));
    }

    [Fact]
    public void DirectRoute_RejectsAmbiguousExplicitParts()
    {
        var plan = Direct(PaymentRoutes.Cash, 100000);
        plan.Parts.Add(Part(PaymentRoutes.Cash, 100000));

        var result = PaymentPlanValidator.Validate(plan);

        Assert.False(result.IsValid);
        Assert.Contains("must not contain split parts", Errors(result));
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-100L)]
    public void NonPositiveBillTotal_IsRejected(long total)
    {
        var result = PaymentPlanValidator.Validate(Direct(PaymentRoutes.Cash, total));

        Assert.False(result.IsValid);
        Assert.Contains("greater than zero", Errors(result));
    }

    [Fact]
    public void SplitTotalOverflow_IsRejectedInsteadOfWrapping()
    {
        var result = PaymentPlanValidator.Validate(Split(long.MaxValue,
            Part(PaymentRoutes.Cash, long.MaxValue), Part(PaymentRoutes.Cash, 1)));

        Assert.False(result.IsValid);
        Assert.Contains("too large", Errors(result));
    }

    [Fact]
    public void RequireValid_UsesTheSameFailClosedRule()
    {
        Assert.Throws<ValidationException>(() =>
            PaymentPlanValidator.RequireValid(Direct("card", 100000)));
        PaymentPlanValidator.RequireValid(Direct(PaymentRoutes.Cash, 100000));
    }

    [Fact]
    public void AccountOptions_AutoFillOnlyMissingCreditAndKeepOneWallet()
    {
        var options = new PaymentPlanOptions { AutoFillCredit = true, SingleWallet = true };
        var filled = PaymentPlanValidator.Validate(
            Split(500000, Part(PaymentRoutes.Cash, 200000),
                Part(PaymentRoutes.Online, 200000, " easypaisa ")),
            options: options);

        Assert.True(filled.IsValid, Errors(filled));
        Assert.Equal(500000L, filled.PartsTotalPaisa);
        Assert.Equal(100000L, filled.Parts.Single(part => part.Route == PaymentRoutes.Credit).AmountPaisa);

        var explicitCredit = PaymentPlanValidator.Validate(
            Split(500000, Part(PaymentRoutes.Cash, 200000), Part(PaymentRoutes.Credit, 50000)),
            options: options);
        Assert.False(explicitCredit.IsValid);
        Assert.DoesNotContain(explicitCredit.Parts, part => part.AmountPaisa == 250000);

        var twoWallets = PaymentPlanValidator.Validate(
            Split(200000, Part(PaymentRoutes.Online, 100000, "easypaisa"),
                Part(PaymentRoutes.Online, 100000, "jazzcash")), options: options);
        Assert.False(twoWallets.IsValid);
        Assert.Contains("only one Wallet", Errors(twoWallets));
    }

    [Fact]
    public void AccountOptions_AllowGoodsOnlyWhenExplicitlyEnabled()
    {
        var plan = Split(200000, Part(PaymentRoutes.Cash, 100000), Part(ReturnPaymentRoutes.Goods, 100000));
        Assert.False(PaymentPlanValidator.Validate(plan, options: new PaymentPlanOptions()).IsValid);
        var allowed = PaymentPlanValidator.Validate(plan,
            options: new PaymentPlanOptions { AllowGoods = true });
        Assert.True(allowed.IsValid, Errors(allowed));
        Assert.Equal(ReturnPaymentRoutes.Goods, allowed.Parts[1].Route);
    }

    [Fact]
    public void ReadOnlyReport_ListsEveryInvalidSourceWithoutChangingInput()
    {
        var unknown = Direct(" card ", 100000);
        var records = new List<PaymentPlanValidationRecord>
        {
            new() { Source = "sale:1", Plan = Direct(PaymentRoutes.Cash, 100000) },
            new() { Source = "sale:2", Plan = unknown },
            new() { Source = "sale:3", Plan = Direct(PaymentRoutes.Online, 100000) },
            new() { Source = "purchase:4", Plan = Split(400000, Part(PaymentRoutes.Cash, 100000)) }
        };

        var report = PaymentPlanValidationReport.Build(records);

        Assert.Equal(4, report.Findings.Count);
        Assert.Equal(3, report.InvalidCount);
        Assert.Equal(3, report.InvalidFindings.Count);
        Assert.Contains(report.InvalidFindings, finding => finding.Source == "sale:2");
        Assert.Contains(report.InvalidFindings, finding => finding.Source == "sale:3");
        Assert.Contains(report.InvalidFindings, finding => finding.Source == "purchase:4");
        Assert.Equal(" card ", unknown.Route);
        var markdown = report.ToMarkdown();
        Assert.Contains("read-only", markdown);
        Assert.Contains("sale:2", markdown);
        Assert.Contains("purchase:4", markdown);
    }
}
