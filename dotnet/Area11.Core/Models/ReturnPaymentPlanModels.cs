namespace Area11.Core.Models;

/// <summary>
/// Return-only payment routes. Goods is deliberately a part of a split return, not a second
/// money method. The existing PaymentPlan input is reused so C3 does not create a parallel
/// payment contract for sales and purchases.
/// </summary>
public static class ReturnPaymentRoutes
{
    public const string Goods = "goods";

    /// <summary>Normalize a return part without guessing cash for an unknown word.</summary>
    public static string? NormalizePart(string? route)
    {
        if (string.IsNullOrWhiteSpace(route)) return null;
        var clean = route.Trim().ToLowerInvariant();
        return clean switch
        {
            PaymentRoutes.Cash => PaymentRoutes.Cash,
            PaymentRoutes.Online => PaymentRoutes.Online,
            PaymentRoutes.Credit => PaymentRoutes.Credit,
            Goods or "product" => Goods,
            _ => null
        };
    }
}

/// <summary>
/// The validated result of a return payment plan. Amounts are paisa; the planner never writes
/// a ledger row, changes a customer balance, or checks a credit limit by itself.
/// </summary>
public sealed class ReturnPaymentPlanResult
{
    public bool IsValid { get; init; }

    public string Route { get; init; } = string.Empty;

    public long TotalPaisa { get; init; }

    public long PartsTotalPaisa { get; init; }

    public long RemainingPaisa { get; init; }

    public long CashPaisa { get; init; }

    public long OnlinePaisa { get; init; }

    public long CreditPaisa { get; init; }

    public long GoodsPaisa { get; init; }

    /// <summary>The single wallet used by this split, when an online part exists.</summary>
    public string? WalletId { get; init; }

    /// <summary>Normalized explicit parts plus the automatically filled Credit part, if any.</summary>
    public IReadOnlyList<PaymentPart> Parts { get; init; } = Array.Empty<PaymentPart>();

    public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();

    public bool CanPost => IsValid && RemainingPaisa == 0;
}
