namespace Area11.Core.Models;

/// <summary>Read-only, non-financial row in the whole-shop expiry diary.</summary>
public sealed class ExpiryDiaryRow
{
    public int BatchId { get; set; }
    public string Medicine { get; set; } = string.Empty;
    public string BatchNo { get; set; } = string.Empty;
    public string ExpiryDate { get; set; } = string.Empty;
    public double Quantity { get; set; }
    public string Band { get; set; } = string.Empty;
}

/// <summary>One batch of a medicine, as the write-off screen shows it.</summary>
public sealed class BatchRow
{
    public int Id { get; set; }

    public int ProductId { get; set; }

    public string BatchNo { get; set; } = string.Empty;

    public string? ExpiryDate { get; set; }

    public double QtyBase { get; set; }

    public long CostPaisa { get; set; }

    public bool CostKnown { get; set; }

    public string? SupplierName { get; set; }

    /// <summary>How much money is lying in this batch at purchase cost.</summary>
    public long ValuePaisa => CostKnown ? Area11.Core.Utils.Calc.Round(QtyBase * CostPaisa) : 0;

    public string QtyLabel => Area11.Core.Utils.Qty.Format(QtyBase);

    public string ValueLabel => CostKnown ? Area11.Core.Utils.Money.Format(ValuePaisa) : "hidden";

    /// <summary>"B-1 - 2027-06-30 - 40 tablet (Rs 800)" - one line in a batch drop-down.</summary>
    public string PickLabel => BatchNo + " - " + (string.IsNullOrWhiteSpace(ExpiryDate) ? "no date" : ExpiryDate!)
                               + " - " + QtyLabel + " (" + ValueLabel + ")";

    /// <summary>
    /// The owner's three bands, handed in by the service that loaded the row (F-29). The default is
    /// 365 / 180 / 90, so a screen that forgets to set it still shows the shipped scale - never a
    /// wrong band, only the original one.
    /// </summary>
    public ExpiryLevels Levels { get; set; } = ExpiryLevels.Default;

    /// <summary>EXPIRED / Level 3 / OK - worded with the bands from Settings.</summary>
    public string ExpiryLabel => Levels.LabelFor(ExpiryDate);

    /// <summary>expired / level3 / level2 / level1 / ok - for the colour triggers on screen.</summary>
    public string ExpiryTone => Area11.Core.Utils.Expiry.Tone(Levels.KindFor(ExpiryDate));

    public bool IsExpired => ExpiryLabel == "EXPIRED";
}

/// <summary>
/// What the owner is writing off, and why. `direction` is derived: a shortage is `out`, a count
/// correction that found extra is `in`.
/// </summary>
public sealed class WriteOffInput
{
    public int ProductId { get; set; }

    public int? BatchId { get; set; }

    public double QtyEntered { get; set; }

    /// <summary>box | strip | unit - the words the owner counts in.</summary>
    public string Unit { get; set; } = "unit";

    /// <summary>expired | damaged | lost | count_short | count_extra | other</summary>
    public string Reason { get; set; } = "expired";

    public string? Note { get; set; }
}

/// <summary>What the owner must read after a write-off saved.</summary>
public sealed class WriteOffResult
{
    public int AdjustmentId { get; set; }

    public long LossPaisa { get; set; }

    public bool CostKnown { get; set; }

    public string LossLabel => CostKnown ? Area11.Core.Utils.Money.Format(LossPaisa) : "hidden";

    public double QtyBase { get; set; }

    /// <summary>The stock left after the write-off; new D-93 rows cannot be below zero.</summary>
    public double StockAfterBase { get; set; }

    public List<string> Warnings { get; init; } = new();
}

/// <summary>One line of write-off history: what went, how much, at what cost, and who did it.</summary>
public sealed class WriteOffRow
{
    public int Id { get; set; }

    public string? Date { get; set; }

    public string ProductName { get; set; } = string.Empty;

    public string? BatchNo { get; set; }

    public string? ExpiryDate { get; set; }

    /// <summary>out (shortage / destroyed) or in (count found extra).</summary>
    public string? Direction { get; set; }

    public double QtyBase { get; set; }

    public double? QtyEntered { get; set; }

    public string? UnitEntered { get; set; }

    public long ValuePaisa { get; set; }

    public bool CostKnown { get; set; }

    public string Reason { get; set; } = string.Empty;

    public string? Note { get; set; }

    public string? UserName { get; set; }

    public string QtyLabel => Area11.Core.Utils.Qty.Format(QtyBase);

    public string ValueLabel => CostKnown ? Area11.Core.Utils.Money.Format(ValuePaisa) : "hidden";

    public string SignedQtyLabel => (Direction == "in" ? "+" : "-") + QtyLabel;

    public string ReasonLabel => Reason switch
    {
        "expired" => "Expired",
        "damaged" => "Broken / dropped",
        "lost" => "Lost",
        "count_short" => "Count was less",
        "count_extra" => "Count was more",
        _ => "Other"
    };

    public string DateLabel => string.IsNullOrWhiteSpace(Date) || Date!.Length < 16 ? Date ?? string.Empty : Date![..16];
}

/// <summary>Fresh, authorized preview inputs only. Not an authorization token for posting.</summary>
public sealed class BatchCostPreparation
{
    public int ProductId { get; init; }
    public string ProductName { get; init; } = string.Empty;
    public int? BatchId { get; init; }
    public string? BatchNo { get; init; }
    public double QtyBase { get; init; }
    public long CostPaisa { get; init; }
    public string BaseUnit { get; init; } = "tablet";
    public int BoxStrips { get; init; }
    public int StripTablets { get; init; }
}
