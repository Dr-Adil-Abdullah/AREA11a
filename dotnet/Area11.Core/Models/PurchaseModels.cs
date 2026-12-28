using Area11.Core.Utils;

namespace Area11.Core.Models;

public sealed class PurchaseLineInput
{
    public int ProductId { get; set; }

    /// <summary>Legacy payloads default to box; the Purchase B screen explicitly sends unit (pieces/goli).</summary>
    public string Unit { get; set; } = "box";

    public double Quantity { get; set; }

    /// <summary>Null = no caller choice (incoming stock goes to Unassigned); 0 = explicit Unassigned.</summary>
    public int? BinId { get; set; }

    public string? BatchNo { get; set; }

    /// <summary>"2027-06" or "2027-06-30".</summary>
    public string? Expiry { get; set; }

    /// <summary>Cost per base piece/goli (paisa); box/strip quantities still convert to base pieces.</summary>
    public long CostPaisa { get; set; }

    /// <summary>Retail per base piece/goli (paisa), retained on this batch and purchase line.</summary>
    public long RetailPaisa { get; set; }

    /// <summary>Free / bonus line: enters stock at cost 0, never added to the bill.</summary>
    public bool IsSample { get; set; }
}

/// <summary>A read-only rate suggestion from the latest genuine purchase line for a product.</summary>
public sealed class PurchaseRateSuggestion
{
    public int ProductId { get; init; }

    public int PurchaseId { get; init; }

    public string Code { get; init; } = string.Empty;

    public long CostPaisa { get; init; }

    public long RetailPaisa { get; init; }
}

public sealed class PurchaseInput
{
    // A direct caller retains this request (including its id) until the outcome is known.
    // Desktop uses the already-persisted draft id instead, across both posting doors.
    public Guid RequestId { get; init; } = Guid.NewGuid();

    public int SupplierId { get; set; }

    public string? SupplierInvoiceNo { get; set; }

    /// <summary>The date printed on the supplier's bill. Null keeps the legacy posting-date behavior.</summary>
    public DateTime? SupplierInvoiceDate { get; set; }

    /// <summary>Supplier bill discount in paisa. It is allocated across the charged lines on save.</summary>
    public long DiscountPaisa { get; set; }

    public List<PurchaseLineInput> Lines { get; set; } = new();

    public long PaidPaisa { get; set; }

    /// <summary>cash | online | credit | split. Unknown or explicit null is refused on a new post.</summary>
    public string? PaidMethod { get; set; } = "cash";

    /// <summary>Explicit source of an online payment. Older drafts have no wallet; never guess one.</summary>
    public string? WalletTag { get; set; }

    /// <summary>Explicit parts for a split purchase. Cash/Online are manual; only a missing Credit remainder is filled.</summary>
    public List<PaymentPart> PaymentParts { get; set; } = new();

    public string? Notes { get; set; }

    /// <summary>
    /// The owner's own purchase questions (Portion 18): field id to answer. Saved atomically with
    /// the purchase; a missing required answer refuses the post. Drafts carry these along.
    /// </summary>
    public Dictionary<int, string?> CustomAnswers { get; set; } = new();
}

public sealed class PurchaseResult
{
    public int PurchaseId { get; init; }

    public string Code { get; init; } = string.Empty;

    /// <summary>The committed supplier and payment projection used by the confirmation window.</summary>
    public string SupplierName { get; init; } = string.Empty;

    public string PaymentMethod { get; init; } = string.Empty;

    public List<PurchaseResultLine> Lines { get; init; } = new();

    public List<PaymentPart> PaymentParts { get; init; } = new();

    public long SubtotalPaisa { get; init; }

    public long DiscountPaisa { get; init; }

    public long TotalPaisa { get; init; }

    public long PaidPaisa { get; init; }

    public long DuePaisa { get; init; }

    /// <summary>Money paid above this bill. The supplier account shows any resulting advance separately.</summary>
    public long AdvancePaisa { get; init; }

    /// <summary>The supplier's resulting advance balance (negative payable), if any.</summary>
    public long SupplierAdvancePaisa { get; init; }

    public bool CostKnown { get; set; }

    public string TotalLabel => CostKnown ? Money.Format(TotalPaisa) : "hidden";

    public double Units { get; init; }

    public List<string> Warnings { get; init; } = new();
}

/// <summary>The committed line identity returned with a purchase, before the entry form resets.</summary>
public sealed class PurchaseResultLine
{
    public int ProductId { get; init; }

    public string ProductName { get; init; } = string.Empty;

    public double Quantity { get; init; }

    public string Unit { get; init; } = string.Empty;

    public string? BatchNo { get; init; }

    public string? ExpiryDate { get; init; }

    public bool IsSample { get; init; }
}

/// <summary>One line of a saved purchase invoice, for the printed copy.</summary>
public sealed class PurchaseInvoiceLine
{
    public string ProductName { get; set; } = string.Empty;

    public double QtyEntered { get; set; }

    public string Unit { get; set; } = string.Empty;

    public string? BatchNo { get; set; }

    public string? ExpiryDate { get; set; }

    public long LineTotalPaisa { get; set; }

    /// <summary>The supplier discount assigned to this line; gross value is line total plus this amount.</summary>
    public long DiscountPaisa { get; set; }

    public bool IsSample { get; set; }

    public string QtyLabel => Qty.Format(QtyEntered) + " " + Unit;
}
