namespace Area11.Core.Models;

/// <summary>
/// Result of planning a standalone supplier/customer account split. Credit is the unpaid remainder
/// of the amount being reconciled; it is never a new account balance by itself.
/// </summary>
public sealed class AccountPaymentPlanResult
{
    public bool IsValid { get; init; }
    public string Route { get; init; } = string.Empty;
    public long TotalPaisa { get; init; }
    public long CashPaisa { get; init; }
    public long OnlinePaisa { get; init; }
    public long CreditPaisa { get; init; }
    public long PaidPaisa { get; init; }
    public long PartsTotalPaisa { get; init; }
    public long RemainingPaisa { get; init; }
    public IReadOnlyList<PaymentPart> Parts { get; init; } = Array.Empty<PaymentPart>();
    public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();
    public bool CanPost => IsValid && RemainingPaisa == 0;
}
