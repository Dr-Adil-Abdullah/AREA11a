namespace Area11.Core.Models;

/// <summary>One line the cashier wants back: which bill line, and how much of it.</summary>
public sealed class ReturnLineInput
{
    public int SaleItemId { get; set; }

    /// <summary>Quantity in BASE units (tablets), the unit the stock is kept in.</summary>
    public double QtyBase { get; set; }

    /// <summary>Null uses the original sale bin when known, otherwise Unassigned; 0 is explicit Unassigned.</summary>
    public int? BinId { get; set; }
}

public sealed class ReturnInput
{
    public int SaleId { get; set; }

    public List<ReturnLineInput> Lines { get; set; } = new();

    /// <summary>defective | expired | changed mind | wrong medicine | other</summary>
    public string Reason { get; set; } = "changed mind";

    public string? Note { get; set; }

    /// <summary>
    /// True = the goods go back on the shelf at once (U-32, the default). False = the goods go to
    /// quarantine with their own Q-number and only come back if someone decides so (U-34).
    /// </summary>
    public bool Restock { get; set; } = true;

    /// <summary>
    /// How the money goes back, chosen **at the counter, at refund time** (owner, point 7):
    ///   cash   - out of the drawer (the old behaviour, and the default when nothing is chosen);
    ///   online - back through a wallet, only after the money has really left (see WriteOnlineRefund);
    ///   product - no money moves: the value is exchanged for goods.
    /// Card is refused by new write paths; other unknown legacy words fall back to cash, because a refund must never be stuck for a word.
    ///
    /// The khata part is NOT a method: it is the logic's own decision (an unpaid bill is reduced
    /// before any money is handed back), and the owner kept that rule unchanged.
    /// </summary>
    public string RefundMethod { get; set; } = "cash";

    /// <summary>The wallet used when <see cref="RefundMethod"/> is online, and the wallet's id for it.</summary>
    public string? RefundTag { get; set; }

    /// <summary>Customer Khata is reduced only when the operator explicitly confirms this return's offset.</summary>
    public bool ConfirmCustomerKhataOffset { get; set; }

    public string? RefundTransactionRef { get; set; }

    /// <summary>
    /// C3 explicit return split. When true, <see cref="RefundMethod"/> must be "split" and the
    /// server derives the return total from the selected bill lines before validating these parts.
    /// Legacy callers leave this false and retain the existing direct cash/online/product behavior.
    /// </summary>
    public bool PaymentPlanIsExplicit { get; set; }

    /// <summary>cash | online | credit | goods parts for the explicit C3 split path.</summary>
    public List<PaymentPart> PaymentParts { get; set; } = new();
}

/// <summary>
/// One bill line as the return screen shows it: what was sold, what already came back, what is
/// still returnable, and what a full return of the remainder would refund.
/// </summary>
/// <remarks>
/// Deliberately NOT sealed. <c>ReturnService.ItemRow</c> derives from it to add the batch id that
/// the refund planner needs, and the screen still receives it as a plain option. Sealing it broke
/// the first real build with CS0509 ("cannot derive from sealed type") - a compile error the static
/// checker cannot see, so <c>tools/check_repo.py</c> now refuses any class that derives from a
/// sealed one.
/// </remarks>
public class ReturnLineOption
{
    public int SaleItemId { get; set; }

    public int ProductId { get; set; }

    /// <summary>Original sale bin, when the bill recorded one; null means Unassigned/unknown.</summary>
    public int? BinId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string UnitSold { get; set; } = "base";

    /// <summary>Sold quantity in the unit the customer bought (2 strips).</summary>
    public double QtyEntered { get; set; }

    /// <summary>Sold quantity in base units (tablets).</summary>
    public double QtyBase { get; set; }

    public double AlreadyReturnedBase { get; set; }

    public long LineTotalPaisa { get; set; }

    public long AlreadyRefundedPaisa { get; set; }

    public double RemainingBase => Math.Max(0, QtyBase - AlreadyReturnedBase);

    public long RemainingPaisa => Math.Max(0, LineTotalPaisa - AlreadyRefundedPaisa);

    /// <summary>How many units the customer can still hand back, in the unit they bought.</summary>
    public double RemainingUnits => QtyBase <= 0 ? 0 : RemainingBase / (QtyBase / Math.Max(QtyEntered, 0.000001));

    public bool CanReturn => RemainingBase > 0.0005;

    public string SoldLabel => $"{Utils.Qty.Format(QtyEntered)} {Utils.Packs.Display(UnitSold)}";

    public string ReturnedLabel => Utils.Qty.Format(AlreadyReturnedBase);

    public string RemainingLabel => $"{Utils.Qty.Format(RemainingUnits)} {Utils.Packs.Display(UnitSold)}";

    public string RemainingMoneyLabel => Utils.Money.Format(RemainingPaisa);
}

/// <summary>What the screen shows before the cashier presses Refund.</summary>
public sealed class ReturnQuote
{
    public long RefundPaisa { get; init; }

    public long CashPaisa { get; init; }

    public long CreditReducedPaisa { get; init; }

    /// <summary>Part of the refund that went back through a wallet (never opens the drawer).</summary>
    public long OnlinePaisa { get; init; }

    /// <summary>Value settled as an exchange for goods in an explicit C3 split.</summary>
    public long GoodsPaisa { get; init; }

    /// <summary>cash | online | product | split - what the counter chose, echoed for the screen.</summary>
    public string RefundMethod { get; init; } = "cash";

    /// <summary>
    /// The bill's total remaining refundable value: cash that can still go back PLUS khata that can
    /// still be reduced. It is deliberately not labelled as a cash-only amount.
    /// </summary>
    public long RefundablePaisa { get; init; }

    public List<string> Warnings { get; init; } = new();
}

public sealed class ReturnResult
{
    public int ReturnId { get; init; }

    public string Code { get; init; } = string.Empty;

    public long RefundPaisa { get; init; }

    public long CashPaisa { get; init; }

    public long CreditReducedPaisa { get; init; }

    /// <summary>Part of the refund that went back through a wallet.</summary>
    public long OnlinePaisa { get; init; }

    /// <summary>Value settled as an exchange for goods in an explicit C3 split.</summary>
    public long GoodsPaisa { get; init; }

    public string RefundMethod { get; init; } = "cash";

    /// <summary>The permanent quarantine numbers created by this return (empty when restocked).</summary>
    public List<string> QuarantineCodes { get; init; } = new();

    public List<string> Warnings { get; init; } = new();
}

/// <summary>One return line whose promised online payout has not yet left its wallet.</summary>
public sealed class PendingOnlineRefund
{
    /// <summary>The first immutable return row, used as the stable anchor for this payout.</summary>
    public int ReturnId { get; set; }
    public string ReturnCode { get; set; } = string.Empty;
    public string SaleCode { get; set; } = string.Empty;
    public string Date { get; set; } = string.Empty;
    public string WalletTag { get; set; } = string.Empty;
    public long AmountPaisa { get; set; }
    public long UnsettledPaisa { get; set; }
    public int OnlineLineCount { get; set; }
    public bool HasWalletMismatch { get; set; }
    public bool HasAmountMismatch { get; set; }
    public int AgeDays { get; set; }
    public string AmountLabel => Utils.Money.Format(AmountPaisa);
    public string WalletLabel => string.IsNullOrWhiteSpace(WalletTag) ? "Wallet not recorded" : WalletTag;
    public string DisplayLabel => ReturnCode + " · " + WalletLabel + " · " + AmountLabel + " · " + Date;
    public string AgeLabel => AgeDays == 0 ? "Today" : AgeDays + (AgeDays == 1 ? " day old" : " days old");
    public bool IsReadyToPay => AmountPaisa > 0 && !HasWalletMismatch && !HasAmountMismatch && !string.IsNullOrWhiteSpace(WalletTag);
    public string DataWarning => HasAmountMismatch ? "Stored amount mismatch — check the books before paying."
        : HasWalletMismatch ? "More than one wallet recorded — check the books before paying."
        : string.IsNullOrWhiteSpace(WalletTag) ? "No wallet is recorded — check the original return."
        : string.Empty;
    public bool IsPastPendingDays(int pendingDays) => pendingDays > 0 && AgeDays >= pendingDays;
}

/// <summary>One row of the quarantine list / history (U-34).</summary>
public sealed class QuarantineItem
{
    public int ReturnId { get; set; }

    public int ProductId { get; set; }

    public int? BatchId { get; set; }

    public int? BinId { get; set; }

    public string? QCode { get; set; }

    public string? ReturnCode { get; set; }

    public string? ProductName { get; set; }

    public double QtyBase { get; set; }

    public string? UnitSold { get; set; }

    public double QtyEntered { get; set; }

    public string? Date { get; set; }

    public string? Reason { get; set; }

    public string Disposition { get; set; } = "quarantine";

    public string? DisposedAt { get; set; }

    public string? DisposedBy { get; set; }

    public string? DisposedNote { get; set; }

    public string QuantityLabel => $"{Utils.Qty.Format(QtyEntered > 0 ? QtyEntered : QtyBase)} {Utils.Packs.Display(UnitSold)}";

    public string DispositionLabel => Disposition switch
    {
        "restocked" => "Back in stock",
        "expired" => "Damaged / expired",
        "sold" => "Sold on",
        _ => "In quarantine"
    };

    public bool IsPending => string.Equals(Disposition, "quarantine", StringComparison.OrdinalIgnoreCase);
}
