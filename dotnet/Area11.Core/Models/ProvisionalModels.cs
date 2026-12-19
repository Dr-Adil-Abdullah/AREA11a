namespace Area11.Core.Models;

/// <summary>One medicine on a no-bill return: what came back and in which unit it was counted.</summary>
public sealed class ProvisionalLineInput
{
    public int ProductId { get; set; }

    public double QtyEntered { get; set; } = 1;

    /// <summary>Saved positive rate in paisa per selected unit (box / strip / unit).</summary>
    public long RatePaisa { get; set; }

    /// <summary>box | strip | unit - the words the cashier uses (5.1.3).</summary>
    public string Unit { get; set; } = "box";
}

/// <summary>Rate suggestion and the current sale-price ceiling for one product/selected unit.</summary>
public sealed class ProvisionalRateQuote
{
    public long RatePaisa { get; init; }

    /// <summary>Lowest positive product retail or active-batch MRP; null when neither exists.</summary>
    public long? MaximumRatePaisa { get; init; }

    public bool UsedBillHistory { get; init; }

    public int HistoricalBillCount { get; init; }

    /// <summary>English explanation shown beside the editable rate.</summary>
    public string Source { get; init; } = string.Empty;
}

/// <summary>
/// A rush-time return with no paper bill (9.2.2, U-33). The cashier refunds the customer at once
/// and the goods go back on the shelf; the bill is attached later, or the entry is cancelled with
/// a reason.
/// </summary>
public sealed class ProvisionalInput
{
    public string? CustomerName { get; set; }

    public string? Phone { get; set; }

    /// <summary>Legacy caller total; ignored. The saved refund is derived from each line's quantity and positive rate.</summary>
    public long RefundPaisa { get; set; }

    /// <summary>Why it came back (defective, wrong medicine, …). Optional at the counter.</summary>
    public string? Reason { get; set; }

    public string? Notes { get; set; }

    public List<ProvisionalLineInput> Lines { get; set; } = new();
}

/// <summary>A finished no-bill return as the board and the printed slip show it.</summary>
public sealed class ProvisionalRow
{
    public int Id { get; set; }

    public string Code { get; set; } = string.Empty;

    public string? Date { get; set; }

    public string? CustomerName { get; set; }

    public string? Phone { get; set; }

    public string? Reason { get; set; }

    public string? Notes { get; set; }

    public long RefundPaisa { get; set; }

    /// <summary>pending | linked | cancelled</summary>
    public string Status { get; set; } = "pending";

    public int? LinkedSaleId { get; set; }

    public string? LinkedCode { get; set; }

    public string? LinkedAt { get; set; }

    /// <summary>
    /// The remaining bill value of the returned quantities when the bill was reconciled. NULL on an
    /// old status-only link is deliberate: the owner must reconcile that entry, not have quantities
    /// guessed for it during a migration.
    /// </summary>
    public long? LinkedExpectedPaisa { get; set; }

    /// <summary>Actual PR money that exceeded the remaining capacity of the matched sale lines.</summary>
    public long? LinkedUnallocatedPaisa { get; set; }

    public string? CancelReason { get; set; }

    public string? CancelledAt { get; set; }

    public string? CashierName { get; set; }

    public int ItemCount { get; set; }

    public string ItemsLabel { get; set; } = string.Empty;

    public string RefundText => Area11.Core.Utils.Money.Format(RefundPaisa);

    public bool IsPending => string.Equals(Status, "pending", StringComparison.OrdinalIgnoreCase);

    public bool IsLinked => string.Equals(Status, "linked", StringComparison.OrdinalIgnoreCase);

    public bool IsCancelled => string.Equals(Status, "cancelled", StringComparison.OrdinalIgnoreCase);

    /// <summary>An old linked header has no original-line allocations until the owner repairs it.</summary>
    public bool NeedsReconciliation => IsLinked && LinkedExpectedPaisa is null;

    public long? LinkVariancePaisa => LinkedExpectedPaisa is long expected
        ? RefundPaisa - expected
        : null;

    public bool HasLinkVariance => IsLinked && !NeedsReconciliation
        && (LinkVariancePaisa != 0 || (LinkedUnallocatedPaisa ?? 0) > 0);

    /// <summary>What the card says on the right. The blinking red is drawn by the screen.</summary>
    public string StatusLabel => Status switch
    {
        "linked" when NeedsReconciliation => "bill linked - RECONCILE quantities",
        "linked" when HasLinkVariance => "bill linked - refund difference",
        "linked" => "bill linked - waiting for the owner",
        "cancelled" => "cancelled",
        _ => "bill MISSING"
    };

    public string ReconciliationLabel
    {
        get
        {
            if (NeedsReconciliation)
            {
                return "Attach the same bill again to allocate the quantities before another return.";
            }

            if (!IsLinked || LinkedExpectedPaisa is not long expected)
            {
                return string.Empty;
            }

            var difference = RefundPaisa - expected;
            var suffix = difference == 0
                ? "refund matches the bill-derived value"
                : $"refund differs by {Area11.Core.Utils.Money.Format(Math.Abs(difference))} " +
                  (difference > 0 ? "over" : "under");

            return $"Bill value {Area11.Core.Utils.Money.Format(expected)}; {suffix}.";
        }
    }

    public string CustomerLabel
    {
        get
        {
            var name = string.IsNullOrWhiteSpace(CustomerName) ? "Unknown customer" : CustomerName!;
            return string.IsNullOrWhiteSpace(Phone) ? name : $"{name} · {Phone}";
        }
    }
}

/// <summary>The result of saving a no-bill return: what the cashier reads out and prints.</summary>
public sealed class ProvisionalResult
{
    public int Id { get; set; }

    public string Code { get; set; } = string.Empty;

    public long RefundPaisa { get; set; }

    public int ItemCount { get; set; }

    public List<string> Warnings { get; init; } = new();
}

/// <summary>One bill found by the smart lookup (9.2.1): a name, a phone or a rough date.</summary>
public sealed class BillSearchRow
{
    public int Id { get; set; }

    public string Code { get; set; } = string.Empty;

    public string? Date { get; set; }

    public string? CustomerName { get; set; }

    public string? Phone { get; set; }

    public long TotalPaisa { get; set; }

    public int ItemCount { get; set; }

    public string ItemsLabel { get; set; } = string.Empty;

    public string TotalText => Area11.Core.Utils.Money.Format(TotalPaisa);

    public string DateLabel => string.IsNullOrWhiteSpace(Date) || Date!.Length < 16 ? Date ?? string.Empty : Date![..16];
}

/// <summary>Internal read result for a complete authorized PR slip, not a cached authorization token.</summary>
public sealed class ProvisionalReceiptData
{
    public ProvisionalRow Row { get; init; } = new();
    public List<string> Lines { get; init; } = new();
}
