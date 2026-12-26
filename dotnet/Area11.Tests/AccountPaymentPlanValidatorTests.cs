using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>Pure planner checks for the standalone account payment validator.</summary>
public sealed class AccountPaymentPlanValidatorTests
{
    private static PaymentPart Part(string route, long amount, string? wallet = null) => new()
    {
        Route = route,
        AmountPaisa = amount,
        WalletId = wallet
    };

    private static PaymentPlan Plan(string route, long total, params PaymentPart[] parts) => new()
    {
        Route = route,
        TotalPaisa = total,
        Parts = parts.ToList()
    };

    [Fact]
    public void NullPlanIsRefusedWithoutInventingAPayment()
    {
        var result = AccountPaymentPlanValidator.Validate(null, 1000);

        Assert.False(result.IsValid);
        Assert.False(result.CanPost);
        Assert.Equal(0, result.PaidPaisa);
        Assert.Contains(result.Errors, error => error.Contains("required", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void UnknownRouteIsRefusedInsteadOfFallingBackToCash()
    {
        var result = AccountPaymentPlanValidator.Validate(
            Plan("card", 1000, Part(PaymentRoutes.Cash, 1000)), 1000);

        Assert.False(result.IsValid);
        Assert.False(result.CanPost);
        Assert.Equal(0, result.PaidPaisa);
        Assert.Contains(result.Errors, error => error.Contains("Choose split", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void OnlinePartRequiresAnExplicitWalletFromTheSuppliedCatalog()
    {
        var plan = Plan(PaymentRoutes.Split, 1000, Part(PaymentRoutes.Online, 1000));
        var catalog = new[] { " BANK " };

        var missing = AccountPaymentPlanValidator.Validate(plan, 1000, catalog);
        Assert.False(missing.IsValid);
        Assert.Contains(missing.Errors, error => error.Contains("explicitly selected wallet", StringComparison.OrdinalIgnoreCase));

        plan.Parts[0].WalletId = "other";
        var unknown = AccountPaymentPlanValidator.Validate(plan, 1000, catalog);
        Assert.False(unknown.IsValid);
        Assert.Contains(unknown.Errors, error => error.Contains("not in the supplied active wallet list", StringComparison.OrdinalIgnoreCase));

        plan.Parts[0].WalletId = "bank";
        var valid = AccountPaymentPlanValidator.Validate(plan, 1000, catalog);
        Assert.True(valid.IsValid, string.Join(" | ", valid.Errors));
        Assert.Equal("bank", valid.Parts.Single(part => part.Route == PaymentRoutes.Online).WalletId);
    }

    [Fact]
    public void PlanningAddsOnlyCreditRemainderAndDoesNotMutateTheInput()
    {
        var parts = new List<PaymentPart>
        {
            Part(PaymentRoutes.Cash, 400),
            Part(PaymentRoutes.Online, 200, "bank")
        };
        var plan = Plan(PaymentRoutes.Split, 1000, parts.ToArray());

        var result = AccountPaymentPlanValidator.Validate(plan, 1000, new[] { "bank" });

        Assert.True(result.IsValid, string.Join(" | ", result.Errors));
        Assert.True(result.CanPost);
        Assert.Equal(600, result.PaidPaisa);
        Assert.Equal(400, result.CreditPaisa);
        Assert.Equal(1000, result.PartsTotalPaisa);
        Assert.Equal(0, result.RemainingPaisa);
        Assert.Equal(3, result.Parts.Count);
        Assert.Equal(PaymentRoutes.Credit, result.Parts[^1].Route);
        Assert.Equal(400, result.Parts[^1].AmountPaisa);
        Assert.Equal(2, plan.Parts.Count);
        Assert.Equal("bank", plan.Parts[1].WalletId);
        Assert.Equal(200, plan.Parts[1].AmountPaisa);
    }
}
