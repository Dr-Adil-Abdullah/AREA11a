using Area11.Core.Utils;

namespace Area11.Core.Models;

/// <summary>One line typed at the counter: a quantity in a chosen unit.</summary>
public sealed class SaleLineInput
{
    public int ProductId { get; set; }

    /// <summary>box | strip | base</summary>
    public string Unit { get; set; } = "base";

    public double Quantity { get; set; }

    /// <summary>Optional bin: null = no caller choice, zero = Unassigned, positive = physical bin.</summary>
    public int? BinId { get; set; }

    /// <summary>Custom price for one selected unit; 0 = retail or the explicitly accepted special rate.</summary>
    public long UnitPricePaisa { get; set; }

    /// <summary>normal | manual | discount. Legacy nonzero UnitPricePaisa also means manual.</summary>
    public string PricingMode { get; set; } = "normal";
    public string DiscountBasis { get; set; } = "profit";
    public decimal LineDiscountPercent { get; set; }
}

/// <summary>One part of a split payment: how much was paid, and by which method.</summary>
public sealed class SalePaymentInput
{
    /// <summary>cash | online | credit. Card remains readable only on legacy saved rows.</summary>
    public string Method { get; set; } = "cash";

    public long AmountPaisa { get; set; }

    /// <summary>
    /// Which wallet an online part went through (Easypaisa, JazzCash, a bank...). Empty uses the
    /// shop's first configured wallet. Ignored for cash and credit, which have no wallet behind them.
    /// </summary>
    public string? Tag { get; set; }

    /// <summary>
    /// The wallet's own transaction id for this part (Part 3). One id, or two joined the way the
    /// cashier types them ("600+400") when one bill was paid by two real transfers. It is kept on
    /// the online line and printed nowhere; a repeated id is a warning, never a block.
    /// </summary>
    public string? TransactionRef { get; set; }
}

public sealed class SaleInput
{
    public int? CustomerId { get; set; }

    /// <summary>
    /// The doctor whose prescription this bill was sold on (F-44, Spec 17.7). Must be an active
    /// customer with category 'doctor'; null / 0 = no prescription, which is most bills.
    /// </summary>
    public int? DoctorId { get; set; }

    public List<SaleLineInput> Lines { get; set; } = new();

    public decimal DiscountPercent { get; set; }
    /// <summary>Absolute allowance in integer paisa for the WHOLE bill, after all ordinary computations.</summary>
    public long ExtraDiscountPaisa { get; set; }

    /// <summary>Null uses the owner's current Settings default; explicit value is this bill only.</summary>
    public string? DiscountBasis { get; set; }
    [System.Text.Json.Serialization.JsonIgnore]
    public bool RetailDiscountConfirmed { get; set; }

    /// <summary>
    /// Explicit Yes in the counter's VIP/Doctor popup. False = normal retail; an explicit discount
    /// also keeps the sale on the retail-plus-discount path instead of combining two price rules.
    /// </summary>
    public bool UseSpecialRate { get; set; }

    /// <summary>cash | online | credit | split. New Card tender is refused; legacy bills remain readable.</summary>
    public string PaymentMethod { get; set; } = "cash";

    /// <summary>Wallet and optional wallet transaction id for a direct Online bill.</summary>
    public string? OnlineWalletTag { get; set; }
    public string? OnlineTransactionRef { get; set; }

    /// <summary>
    /// Split payment (Spec 13.3). Empty = one method from <see cref="PaymentMethod"/>. When it has
    /// rows, each row becomes its own receipt line and, for money actually received, its own row in
    /// the `payments` table. A credit row is NOT money in the drawer: it becomes `due_paisa` and the
    /// customer's khata, which is why it is never written as a payment row.
    /// </summary>
    public List<SalePaymentInput> Payments { get; set; } = new();

    /// <summary>
    /// True for the POS's staged Split flow. In that flow, the amounts are explicit: cash is tendered
    /// through <see cref="TenderedPaisa"/>, while Online and Credit are rows in <see cref="Payments"/>.
    /// An uncovered balance stays visible to Quote and is never silently assigned to cash; posting
    /// refuses until the staged parts cover the bill. Cash overage is change; per the owner's confirmed
    /// rule, Online/Credit parts may not exceed the remaining bill. Payment methods may be repeated.
    /// False preserves the legacy split-draft rule.
    /// </summary>
    public bool PaymentPlanIsExplicit { get; set; }

    /// <summary>Cash handed over by the customer; change is what is left after the cash part.</summary>
    public long TenderedPaisa { get; set; }

    /// <summary>
    /// Loyalty points the customer wants to spend on this bill (F-40). 1 point = Rs 1; the Core caps
    /// the request by his balance, by the bill and (when the below-cost lock is on) by the cost of
    /// the goods - it never refuses at the till.
    /// </summary>
    public int RedeemPoints { get; set; }

    public string? Notes { get; set; }

    /// <summary>
    /// The owner's own bill questions (Portion 18): field id to answer, as the counter panel
    /// collects them. Saved atomically with the bill; a missing required answer refuses the post.
    /// Drafts carry these along, so a parked cart keeps its answers too.
    /// </summary>
    public Dictionary<int, string?> CustomAnswers { get; set; } = new();
}

/// <summary>What the counter shows before saving — computed by the same code that saves.</summary>
public sealed class SaleQuote
{
    public string DiscountBasis { get; init; } = "profit";
    public long SubtotalPaisa { get; init; }

    public long DiscountPaisa { get; init; }

    public long TaxPaisa { get; init; }

    public long RoundPaisa { get; init; }

    public long PreExtraTotalPaisa { get; init; }
    public long ExtraDiscountPaisa { get; init; }
    public long TotalPaisa { get; init; }

    public long ChangePaisa { get; init; }

    /// <summary>The amount of the bill allocated to cash.</summary>
    public long CashPartPaisa { get; init; }

    /// <summary>The part received through online payment.</summary>
    public long OnlinePartPaisa { get; init; }

    /// <summary>The part that goes on the customer's khata.</summary>
    public long CreditPartPaisa { get; init; }

    /// <summary>For an explicit staged payment quote, the amount that still needs a payment part.</summary>
    public long PaymentRemainingPaisa { get; init; }

    /// <summary>Points actually spent on this bill (after the caps).</summary>
    public int RedeemPoints { get; init; }

    /// <summary>What those points took off the bill, in paisa.</summary>
    public long RedeemPaisa { get; init; }

    public double Units { get; init; }

    public List<SaleLinePricing> Lines { get; init; } = new();
    public List<string> Warnings { get; init; } = new();
}

public sealed class SaleResult
{
    public int SaleId { get; init; }

    public string Code { get; init; } = string.Empty;

    public long SubtotalPaisa { get; init; }

    public long DiscountPaisa { get; init; }

    public long TaxPaisa { get; init; }

    public long RoundPaisa { get; init; }

    public long PreExtraTotalPaisa { get; init; }
    public long ExtraDiscountPaisa { get; init; }
    public long TotalPaisa { get; init; }

    public long PaidPaisa { get; init; }

    /// <summary>Cash handed over, including change; zero for wholly non-cash/credit sales.</summary>
    public long CashReceivedPaisa { get; init; }

    /// <summary>Legacy non-positive tender means exact cash; the completion window must say so.</summary>
    public bool CashReceivedAssumed { get; init; }

    public long DuePaisa { get; init; }

    public long ChangePaisa { get; init; }

    /// <summary>The `sale_items.id` of every line, in cart order - a return points at these.</summary>
    public List<int> SaleItemIds { get; init; } = new();

    public List<string> Warnings { get; init; } = new();
}

/// <summary>A sale line already allocated to one batch (FEFO result).</summary>
public sealed class SaleDraftLine
{
    public int ProductId { get; init; }

    public string Name { get; init; } = string.Empty;

    public int? BatchId { get; init; }

    /// <summary>Actual bin chosen by the shared allocator; null means Unassigned.</summary>
    public int? BinId { get; set; }

    /// <summary>caller | system | original_sale | unassigned</summary>
    public string AllocationSource { get; set; } = "system";

    public string BatchNo { get; init; } = string.Empty;

    public string UnitSold { get; init; } = "base";

    public string BaseUnit { get; init; } = "unit";

    public double QtyEntered { get; init; }

    public double QtyBase { get; init; }

    public long UnitPricePaisa { get; init; }

    public long CostUnitPaisa { get; init; }

    public long GrossPaisa { get; set; }

    public long DiscountPaisa { get; set; }

    public long LineTotalPaisa { get; set; }

    /// <summary>Product-master Rx eligibility and its immutable sale-time value/points snapshots.</summary>
    public bool IsPrescription { get; init; }
    public long TaxPaisaAtSale { get; set; }
    public long NetRxValuePaisa { get; set; }
    public long DoctorPointsCenti { get; set; }

    public int InputIndex { get; init; }
    public string PricingMode { get; init; } = "normal";
    public string DiscountBasis { get; init; } = "profit";
    public decimal AppliedDiscountPercent { get; init; }

    public long LineCostPaisa => Calc.Round(CostUnitPaisa * QtyBase);
}

/// <summary>One line of a parked cart, exactly as the cashier left it (unit + quantity).</summary>
public sealed class HeldCartLine
{
    public int ProductId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Unit { get; set; } = "base";

    public double Quantity { get; set; }

    public int? BinId { get; set; }

    public long UnitPricePaisa { get; set; }
    public string PricingMode { get; set; } = "normal";
    public string DiscountBasis { get; set; } = "profit";
    public decimal LineDiscountPercent { get; set; }
}

/// <summary>A parked bill as the counter list shows it - no lines, so the list stays light.</summary>
public sealed class HeldCartSummary
{
    public int Id { get; set; }

    public string Code { get; set; } = string.Empty;

    public string? CreatedAt { get; set; }

    public string? CustomerName { get; set; }

    public long TotalPaisa { get; set; }

    public int ItemsCount { get; set; }

    public string? CashierName { get; set; }

    public string WhenLabel => CreatedAt is { Length: >= 16 } ? CreatedAt[..16] : CreatedAt ?? string.Empty;

    public string ItemsLabel => ItemsCount == 1 ? "1 line" : $"{ItemsCount} lines";

    public string TotalLabel => Money.Format(TotalPaisa);

    public string CustomerLabel => string.IsNullOrWhiteSpace(CustomerName) ? "Walk-in customer" : CustomerName!;

    public string CashierLabel => string.IsNullOrWhiteSpace(CashierName) ? "—" : CashierName!;
}

/// <summary>A parked bill brought back to the counter, lines included.</summary>
public sealed class HeldCart
{
    [System.Text.Json.Serialization.JsonIgnore]
    public EditVersion? EditVersion { get; internal set; }

    public int RecoveryDraftId { get; set; }
    public string? Notes { get; set; }

    public int Id { get; set; }

    public string Code { get; set; } = string.Empty;

    public int? CustomerId { get; set; }

    public int? DoctorId { get; set; }

    public decimal DiscountPercent { get; set; }
    /// <summary>Absolute allowance in integer paisa for the WHOLE bill, after all ordinary computations.</summary>
    public long ExtraDiscountPaisa { get; set; }
    public string? DiscountBasis { get; set; }

    public List<HeldCartLine> Lines { get; set; } = new();
}
