using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>C3 return split rules: manual cash/online/goods, automatic Credit only.</summary>
public sealed class ReturnPaymentPlanValidatorTests
{
    private static PaymentPart Part(string route, long amount, string? wallet = null) =>
        new() { Route = route, AmountPaisa = amount, WalletId = wallet };

    private static PaymentPlan Split(long total, params PaymentPart[] parts) =>
        new() { Route = PaymentRoutes.Split, TotalPaisa = total, Parts = parts.ToList() };

    private static void HasError(ReturnPaymentPlanResult result, string text) =>
        Assert.Contains(result.Errors, error => error.Contains(text, StringComparison.OrdinalIgnoreCase));

    [Fact]
    public void OwnerReturnExampleAutoFillsOnlyCredit()
    {
        // Rs 2,000 cash + Rs 2,000 goods + Rs 1,000 khata = Rs 5,000 return.
        var result = ReturnPaymentPlanValidator.Validate(Split(500000,
            Part(PaymentRoutes.Cash, 200000),
            Part(ReturnPaymentRoutes.Goods, 200000)));

        Assert.True(result.IsValid);
        Assert.True(result.CanPost);
        Assert.Equal(200000L, result.CashPaisa);
        Assert.Equal(200000L, result.GoodsPaisa);
        Assert.Equal(100000L, result.CreditPaisa);
        Assert.Equal(500000L, result.PartsTotalPaisa);
        Assert.Equal(0L, result.RemainingPaisa);
        Assert.Equal(3, result.Parts.Count);
    }

    [Fact]
    public void CashAndOnlineStayManualAndCreditGetsTheRemainder()
    {
        var result = ReturnPaymentPlanValidator.Validate(Split(1000000,
            Part(PaymentRoutes.Cash, 500000),
            Part(PaymentRoutes.Online, 200000, "easypaisa")));

        Assert.True(result.IsValid);
        Assert.Equal(500000L, result.CashPaisa);
        Assert.Equal(200000L, result.OnlinePaisa);
        Assert.Equal(300000L, result.CreditPaisa);
        Assert.Equal("easypaisa", result.WalletId);
    }

    [Fact]
    public void FullCreditCanBeFilledWithoutInventingCash()
    {
        var result = ReturnPaymentPlanValidator.Validate(Split(500000));

        Assert.True(result.IsValid);
        Assert.Equal(0L, result.CashPaisa);
        Assert.Equal(500000L, result.CreditPaisa);
        Assert.Equal(0L, result.RemainingPaisa);
    }

    [Fact]
    public void ZeroValueReturnCanHaveAnEmptyPlan()
    {
        var result = ReturnPaymentPlanValidator.Validate(Split(0));

        Assert.True(result.IsValid);
        Assert.True(result.CanPost);
        Assert.Equal(0L, result.TotalPaisa);
        Assert.Empty(result.Parts);
    }

    [Fact]
    public void ShortSplitDoesNotInferCashWhenAutoFillIsDisabled()
    {
        var result = ReturnPaymentPlanValidator.Validate(
            Split(500000, Part(PaymentRoutes.Cash, 200000)), autoFillCredit: false);

        Assert.False(result.IsValid);
        Assert.False(result.CanPost);
        Assert.Equal(300000L, result.RemainingPaisa);
        Assert.Equal(200000L, result.CashPaisa);
        HasError(result, "short");
    }

    [Fact]
    public void ExplicitCreditIsNotSilentlyRewritten()
    {
        var result = ReturnPaymentPlanValidator.Validate(Split(500000,
            Part(PaymentRoutes.Cash, 200000),
            Part(PaymentRoutes.Credit, 100000)));

        Assert.False(result.IsValid);
        Assert.Equal(200000L, result.RemainingPaisa);
        HasError(result, "short");
    }

    [Fact]
    public void OverSplitIsRejectedWithoutCreatingAnAdvance()
    {
        var result = ReturnPaymentPlanValidator.Validate(Split(500000,
            Part(PaymentRoutes.Cash, 400000),
            Part(ReturnPaymentRoutes.Goods, 200000)));

        Assert.False(result.IsValid);
        HasError(result, "exceeds");
        Assert.DoesNotContain(result.Parts, part => part.Route == "advance");
    }

    [Fact]
    public void OnlineReturnRequiresAnExplicitWallet()
    {
        var result = ReturnPaymentPlanValidator.Validate(Split(500000,
            Part(PaymentRoutes.Online, 200000)));

        Assert.False(result.IsValid);
        HasError(result, "wallet");
    }

    [Fact]
    public void SplitAllowsOnlyOneWallet()
    {
        var different = ReturnPaymentPlanValidator.Validate(Split(500000,
            Part(PaymentRoutes.Online, 100000, "easypaisa"),
            Part(PaymentRoutes.Online, 100000, "jazzcash")));
        Assert.False(different.IsValid);
        HasError(different, "one Wallet");

        var same = ReturnPaymentPlanValidator.Validate(Split(500000,
            Part(PaymentRoutes.Online, 100000, "easypaisa"),
            Part(PaymentRoutes.Online, 100000, "EASYPAISA")));
        Assert.True(same.IsValid);
        Assert.Equal("easypaisa", same.WalletId);
    }

    [Fact]
    public void ProductAliasIsNormalizedToAGoodsSplitPart()
    {
        var result = ReturnPaymentPlanValidator.Validate(Split(500000,
            Part(PaymentRoutes.Cash, 200000),
            Part("product", 200000)));

        Assert.True(result.IsValid);
        Assert.Equal(200000L, result.GoodsPaisa);
        Assert.Equal(100000L, result.CreditPaisa);
    }

    [Fact]
    public void CreditAndAdvanceCannotCoexist()
    {
        var result = ReturnPaymentPlanValidator.Validate(Split(500000,
            Part(PaymentRoutes.Credit, 200000),
            Part("advance", 100000)));

        Assert.False(result.IsValid);
        HasError(result, "Credit and Advance");
    }

    [Fact]
    public void UnknownRouteNeverFallsBackToCash()
    {
        var result = ReturnPaymentPlanValidator.Validate(new PaymentPlan
        {
            Route = "mystery",
            TotalPaisa = 500000
        });

        Assert.False(result.IsValid);
        Assert.Equal(0L, result.CashPaisa);
        HasError(result, "Unknown");
    }

    [Fact]
    public void WalletCatalogRejectsAnUnknownWallet()
    {
        var result = ReturnPaymentPlanValidator.Validate(
            Split(500000, Part(PaymentRoutes.Online, 200000, "jazzcash")),
            new[] { "easypaisa" });

        Assert.False(result.IsValid);
        HasError(result, "not in");
    }

    [Theory]
    [InlineData("cash", null, true)]
    [InlineData("online", "easypaisa", true)]
    [InlineData("credit", null, true)]
    [InlineData("goods", null, false)]
    public void DirectRoutesKeepTheirOwnRules(string route, string? wallet, bool expectedValid)
    {
        var result = ReturnPaymentPlanValidator.Validate(new PaymentPlan
        {
            Route = route,
            TotalPaisa = 500000,
            WalletId = wallet
        });

        Assert.Equal(expectedValid, result.IsValid);
        Assert.Equal(expectedValid, result.CanPost);
    }
}
