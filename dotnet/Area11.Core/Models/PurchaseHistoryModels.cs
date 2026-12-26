using System.Globalization;
using Area11.Core.Utils;

namespace Area11.Core.Models;

/// <summary>One saved delivery in the Stock → Purchase Bills list.</summary>
public sealed class PurchaseHistoryRow
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;

    /// <summary>The supplier invoice date (or the posting stamp for older entries).</summary>
    public string Date { get; set; } = string.Empty;

    /// <summary>When this delivery was actually entered into the shop database.</summary>
    public string CreatedAt { get; set; } = string.Empty;

    public string SupplierInvoiceNo { get; set; } = string.Empty;
    public string Supplier { get; set; } = string.Empty;
    public string SupplierPhone { get; set; } = string.Empty;
    public string ItemDetails { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public int Items { get; set; }

    /// <summary>cash | online | credit | split, or legacy when an older row has no stored plan.</summary>
    public string Method { get; set; } = "legacy";

    /// <summary>paid | partial | unpaid | advance | void, derived without rewriting the bill.</summary>
    public string Status { get; set; } = "paid";

    /// <summary>False means money and payment details must not be disclosed to this reader.</summary>
    public bool CostKnown { get; set; } = true;

    public long SubtotalPaisa { get; set; }
    public long DiscountPaisa { get; set; }
    public long TotalPaisa { get; set; }
    public long PaidPaisa { get; set; }
    public long DuePaisa { get; set; }
    public long AdvancePaisa { get; set; }

    public string WhenLabel => PurchaseHistoryText.When(
        CreatedAt.Length >= 16 ? CreatedAt : Date);

    public string EnteredLabel => PurchaseHistoryText.When(CreatedAt);
    public string SupplierDateLabel => PurchaseHistoryText.When(Date);

    public string SupplierLabel => string.IsNullOrWhiteSpace(Supplier) ? "Unknown supplier" : Supplier;

    public string SupplierInvoiceLabel => string.IsNullOrWhiteSpace(SupplierInvoiceNo)
        ? "No supplier bill number" : SupplierInvoiceNo;

    public string ItemsLabel => Items.ToString(CultureInfo.InvariantCulture)
        + (Items == 1 ? " line" : " lines");

    public string ItemDetailsLabel => string.IsNullOrWhiteSpace(ItemDetails) ? "—" : ItemDetails;

    public string SubtotalLabel => CostKnown ? Money.Format(SubtotalPaisa) : "hidden";
    public string DiscountLabel => CostKnown ? Money.Format(DiscountPaisa) : "hidden";
    public string TotalLabel => CostKnown ? Money.Format(TotalPaisa) : "hidden";
    public string PaidLabel => CostKnown ? Money.Format(PaidPaisa) : "hidden";
    public string DueLabel => !CostKnown ? "hidden" : DuePaisa == 0 ? "-" : Money.Format(DuePaisa);
    public string AdvanceLabel => CostKnown ? Money.Format(AdvancePaisa) : "hidden";
    public string MethodLabel => CostKnown ? PurchaseHistoryText.Method(Method) : "hidden";
    public string StatusLabel => CostKnown
        ? PurchaseHistoryText.Status(Status, TotalPaisa, PaidPaisa, DuePaisa, AdvancePaisa)
        : "hidden";
    public bool HasDue => CostKnown && DuePaisa > 0;
    public bool HasAdvance => CostKnown && AdvancePaisa > 0;
    public bool HasDiscount => CostKnown && DiscountPaisa > 0;
    public bool HasNotes => !string.IsNullOrWhiteSpace(Notes);
}

/// <summary>One product line exactly as stored on the purchase, including its batch evidence.</summary>
public sealed class PurchaseHistoryLine
{
    public int Id { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public double QtyEntered { get; set; }
    public string Unit { get; set; } = string.Empty;
    public double QtyBase { get; set; }
    public string? BatchNo { get; set; }
    public string? ExpiryDate { get; set; }
    public bool IsSample { get; set; }
    public bool CostKnown { get; set; } = true;
    public long CostPaisa { get; set; }
    public long RetailPaisa { get; set; }
    public long LineTotalPaisa { get; set; }
    public long DiscountPaisa { get; set; }

    public string QtyLabel => Qty.Format(QtyEntered) + " " + Unit;
    public string BaseQtyLabel => Qty.Format(QtyBase) + " base";
    public string RateLabel => CostKnown ? Money.Format(CostPaisa) : "hidden";
    public string RetailLabel => CostKnown ? Money.Format(RetailPaisa) : "hidden";
    public string TotalLabel => CostKnown ? Money.Format(LineTotalPaisa) : "hidden";
    public string DiscountLabel => CostKnown ? Money.Format(DiscountPaisa) : "hidden";
    public string BatchLabel => string.IsNullOrWhiteSpace(BatchNo) ? "No batch" : BatchNo!;
    public string ExpiryLabel => string.IsNullOrWhiteSpace(ExpiryDate) ? "No expiry" : ExpiryDate!;
    public string NameLabel => ProductName + (IsSample ? " (free sample)" : string.Empty);
}

/// <summary>An actual cash/online payment row written with the purchase posting.</summary>
public sealed class PurchaseHistoryPayment
{
    public string Date { get; set; } = string.Empty;
    public string Method { get; set; } = string.Empty;
    public long AmountPaisa { get; set; }
    public string Note { get; set; } = string.Empty;
    public bool AmountKnown { get; set; } = true;

    public string WhenLabel => AmountKnown ? PurchaseHistoryText.When(Date) : "hidden";
    public string MethodLabel => AmountKnown ? PurchaseHistoryText.Method(Method) : "hidden";
    public string AmountLabel => AmountKnown ? Money.Format(AmountPaisa) : "hidden";
}

/// <summary>The complete bill-like detail loaded when a history row is selected.</summary>
public sealed class PurchaseHistoryDetail
{
    public PurchaseHistoryRow Purchase { get; set; } = new();
    public List<PurchaseHistoryLine> Lines { get; } = new();
    public List<PurchaseHistoryPayment> Payments { get; } = new();

    public string TitleLabel => "Purchase " + Purchase.Code + " · " + Purchase.SupplierLabel;
    public bool HasPayments => Payments.Count > 0;

    public string PaymentNote
    {
        get
        {
            if (!Purchase.CostKnown) return "Payment details need View Purchase Cost and the main financial-visibility switch.";
            if (Purchase.Method == "legacy") return "This older bill has no stored payment plan; any actual payment rows are listed separately, and no method is guessed.";
            if (HasPayments) return "Actual money rows written with this purchase posting.";
            if (Purchase.PaidPaisa == 0) return "No money moved when this purchase was posted.";
            return "No separate payment row was stored for this bill.";
        }
    }
}

/// <summary>A bounded, newest-first page of purchase bills and its visible totals.</summary>
public sealed class PurchaseHistoryPage
{
    public List<PurchaseHistoryRow> Rows { get; } = new();
    public bool IsTruncated { get; set; }
    public bool CostKnown { get; set; } = true;
    public string FilterProblem { get; set; } = string.Empty;
    public long TotalPaisa { get; set; }
    public long DuePaisa { get; set; }

    public bool IsEmpty => Rows.Count == 0;
    public string CountLabel => Rows.Count.ToString(CultureInfo.InvariantCulture)
        + (Rows.Count == 1 ? " purchase bill" : " purchase bills")
        + (IsTruncated ? " — showing the first 500; narrow the dates or search" : string.Empty);
    public string TotalLabel => CostKnown ? Money.Format(TotalPaisa) : "hidden";
    public string DueLabel => !CostKnown ? "hidden" : DuePaisa == 0 ? "-" : Money.Format(DuePaisa);
}

/// <summary>Search, inclusive entry-date range, original payment plan and bill-state filters.</summary>
public sealed class PurchaseHistoryFilter
{
    public string Search { get; set; } = string.Empty;
    public string From { get; set; } = string.Empty;
    public string To { get; set; } = string.Empty;
    public string Method { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
}

public sealed class PurchaseHistoryAccess
{
    public bool CostKnown { get; set; }
}

internal static class PurchaseHistoryText
{
    internal static string Method(string? method) => (method ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "cash" => "Cash",
        "online" => "Online",
        "credit" => "Credit / khata",
        "split" => "Split",
        "card" => "Card (historical)",
        "legacy" => "Not recorded (older bill)",
        _ => string.IsNullOrWhiteSpace(method) ? "Not recorded" : method!.Trim()
    };

    internal static string Status(string status, long total, long paid, long due, long advance)
    {
        if (status is "void" or "voided") return "Void";
        if (status == "partial") return "Part paid";
        if (status == "unpaid") return "Unpaid";
        if (status == "advance") return "Paid + supplier advance";
        if (total == 0 && paid == 0 && due == 0 && advance == 0) return "No charge";
        return "Paid";
    }

    internal static string When(string? value)
    {
        var clean = value?.Trim() ?? string.Empty;
        if (DateTime.TryParse(clean, CultureInfo.InvariantCulture, DateTimeStyles.None, out var at))
        {
            return clean.Length <= 10
                ? at.ToString("dd MMM yyyy", CultureInfo.InvariantCulture)
                : at.ToString("dd MMM yyyy, h:mm tt", CultureInfo.InvariantCulture);
        }
        return clean.Length >= 16 ? clean[..16] : clean;
    }
}
