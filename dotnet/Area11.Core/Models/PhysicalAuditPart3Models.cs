using Area11.Core.Utils;

namespace Area11.Core.Models;

/// <summary>An active product in the instant existing-product picker. No product is created here.</summary>
public sealed class PhysicalAuditProductChoice
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public int BatchCount { get; set; }
    public string DisplayName => ProductName + " · " + BatchCount + " active batch(es)";
}

/// <summary>One active batch and its live stock projection for the Add Existing Product picker.</summary>
public sealed class PhysicalAuditBatchOption
{
    public int BatchId { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string BatchNo { get; set; } = string.Empty;
    public string? ExpiryDate { get; set; }
    public long RetailPaisa { get; set; }
    public double TotalStockBase { get; set; }
    public double UnassignedQtyBase { get; set; }
    public bool IsExpired { get; set; }
    public bool IsNearExpiry { get; set; }

    public string ExpiryState => IsExpired ? "Expired" : IsNearExpiry ? "Near Expiry" : "OK";
    public string PriceText => Money.Format(RetailPaisa);
    public string TotalStockLabel => Qty.Format(TotalStockBase);
    public string UnassignedLabel => Qty.Format(UnassignedQtyBase);
    public string WarningText => IsExpired
        ? "EXPIRED: explicit confirmation is required before assigning any quantity."
        : IsNearExpiry ? "Near expiry: check the date before assigning." : string.Empty;
}

/// <summary>A coherent read-only bin snapshot used by the large Part 3 details popup.</summary>
public sealed class PhysicalAuditBinStockDetail
{
    public PhysicalAuditBin Bin { get; set; } = new();
    public List<PhysicalAuditItem> Items { get; set; } = new();
    public List<PhysicalAuditLocationHistory> History { get; set; } = new();
    public List<PhysicalAuditAdjustmentRecord> Adjustments { get; set; } = new();
    public bool IsHistorical { get; set; }
    /// <summary>True when a stable bin was recovered outside the active board; rows are evidence only.</summary>
    public bool IsRecovery { get; set; }
    public bool IsReadOnly { get; set; }
    public bool CanManageStock { get; set; }
    /// <summary>Owner-only current-bin lifecycle control; independent of quantity permission.</summary>
    public bool CanChangeBinState { get; set; }
    /// <summary>Owner may explicitly make a cabinet-caused closure independent while its parent is closed.</summary>
    public bool CanKeepClosedIndependently { get; set; }
    public string ReadOnlyReason { get; set; } = string.Empty;
}

/// <summary>Desired quantity for one batch in one bin. Zero removes a current bin assignment.</summary>
public sealed class PhysicalAuditBinQuantityInput
{
    public int BatchId { get; set; }
    public double QuantityBase { get; set; }
    /// <summary>Explicit owner acknowledgement for an expired batch; never inferred by the UI.</summary>
    public bool ConfirmExpired { get; set; }
}

/// <summary>Complete draft for one bin. Omitted existing batches remain unchanged; zero removes one.</summary>
public sealed class PhysicalAuditBinStockInput
{
    public int BinId { get; set; }
    /// <summary>Coordinates are used only when BinId is zero (a transient map cell).</summary>
    public int CabinetId { get; set; }
    public int RowNumber { get; set; }
    public int ColumnNumber { get; set; }
    public IReadOnlyList<PhysicalAuditBinQuantityInput> Quantities { get; set; } = new List<PhysicalAuditBinQuantityInput>();
    public string? Note { get; set; }
    public string? Reason { get; set; }
    public string? DocumentReference { get; set; }
}
