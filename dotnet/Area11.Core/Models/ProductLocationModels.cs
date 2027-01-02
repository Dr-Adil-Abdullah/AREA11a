using Area11.Core.Utils;

namespace Area11.Core.Models;

/// <summary>One requested cabinet/bin/batch assignment. IDs are never inferred from display text.</summary>
public sealed class ProductLocationLineInput
{
    /// <summary>The row loaded from the current editor, when there is one. It is a stale-row check, not a name.</summary>
    public int? LocationId { get; set; }
    public int CabinetId { get; set; }
    public int BinId { get; set; }
    public int BatchId { get; set; }
    public double QuantityBase { get; set; }
    public string? Note { get; set; }
}

/// <summary>A current batch/bin assignment with the batch facts needed by the editor and POS detail.</summary>
public sealed class ProductLocationLine
{
    public int LocationId { get; set; }
    public bool Active { get; set; } = true;
    public string? Note { get; set; }
    public int ProductId { get; set; }
    public int CabinetId { get; set; }
    public string CabinetName { get; set; } = string.Empty;
    public int BinId { get; set; }
    public int BatchId { get; set; }
    public string BatchNo { get; set; } = string.Empty;
    public string? ExpiryDate { get; set; }
    public double QuantityBase { get; set; }
    public double TotalStockBase { get; set; }
    public double AssignedStockBase { get; set; }
    public double UnassignedStockBase { get; set; }
    public long RetailPaisa { get; set; }
    public int RowNumber { get; set; }
    public int ColumnNumber { get; set; }
    public string? RowName { get; set; }
    public string? ColumnName { get; set; }
    public string? BinCustomName { get; set; }
    public string NameOrder { get; set; } = PhysicalAuditLocationLabels.ColumnFirst;

    public string BinLabel => PhysicalAuditLocationLabels.Build(
        RowNumber, ColumnNumber, RowName, ColumnName, BinCustomName, NameOrder);
    public string LocationLabel => CabinetName + " " + BinLabel;
    public string QuantityLabel => Qty.Format(QuantityBase);
    public string BatchTotalLabel => Qty.Format(TotalStockBase);
    public string AssignedLabel => Qty.Format(AssignedStockBase);
    public string UnassignedLabel => Qty.Format(UnassignedStockBase);
    public string RetailText => Money.Format(RetailPaisa);
    public string FullLocationLabel => LocationLabel + " in " + QuantityLabel;
    public string SearchText => string.Join(" ", CabinetName, RowName, ColumnName, BinCustomName,
        BinLabel, LocationLabel, BatchNo, ExpiryDate ?? string.Empty, QuantityLabel,
        BatchTotalLabel, AssignedLabel, UnassignedLabel, FullLocationLabel);

}

/// <summary>An existing cabinet choice. Bins belong to this cabinet and are filtered by the editor.</summary>
public sealed class ProductLocationCabinetOption
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool Active { get; set; } = true;
    public List<ProductLocationBinOption> Bins { get; set; } = new();
    public string DisplayName => Name + (Active ? string.Empty : " (inactive)");
}

/// <summary>An existing physical bin choice; no text-only cabinet or bin creation is possible.</summary>
public sealed class ProductLocationBinOption
{
    public int Id { get; set; }
    public int CabinetId { get; set; }
    public string CabinetName { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public bool Active { get; set; } = true;
    public string DisplayName => Label + (Active ? string.Empty : " (inactive)");
    public string FullLabel => CabinetName + " " + Label;
}

/// <summary>An existing batch choice with its live stock projection.</summary>
public sealed class ProductLocationBatchOption
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string BatchNo { get; set; } = string.Empty;
    public string? ExpiryDate { get; set; }
    public double TotalStockBase { get; set; }
    public double AssignedStockBase { get; set; }
    public double UnassignedStockBase { get; set; }
    public long RetailPaisa { get; set; }
    public bool Active { get; set; } = true;
    public string ExpiryLabel => string.IsNullOrWhiteSpace(ExpiryDate) ? "no expiry date" : ExpiryDate;
    public string DisplayName => BatchNo + " · " + ExpiryLabel
        + (Active ? string.Empty : " (closed)");
    public string StateLabel => Active ? "Active" : "Closed — reopen explicitly";
    public string ActionLabel => Active ? "Close batch" : "Reopen batch";
    public string TotalStockLabel => Qty.Format(TotalStockBase);
    public string UnassignedLabel => Qty.Format(UnassignedStockBase);
    public string RetailText => Money.Format(RetailPaisa);
}

/// <summary>One coherent read snapshot for the Product Edit → Locations tab.</summary>
public sealed class ProductLocationEditorData
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string BaseUnit { get; set; } = "tablet";
    public double TotalStockBase { get; set; }
    public double AssignedBase { get; set; }
    public double UnassignedBase => TotalStockBase - AssignedBase;
    public List<ProductLocationCabinetOption> Cabinets { get; set; } = new();
    public List<ProductLocationBatchOption> Batches { get; set; } = new();
    public List<ProductLocationLine> Lines { get; set; } = new();
    public string TotalStockLabel => Qty.Format(TotalStockBase);
    public string AssignedLabel => Qty.Format(AssignedBase);
    public string UnassignedLabel => Qty.Format(UnassignedBase);
}
