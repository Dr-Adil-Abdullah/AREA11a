using System.Globalization;

namespace Area11.Core.Models;

/// <summary>One persistent, active bin offered by the Transfer destination dropdown.</summary>
public sealed class PhysicalAuditTransferBinChoice
{
    public int BinId { get; set; }
    public int CabinetId { get; set; }
    public string CabinetName { get; set; } = string.Empty;
    public int RowNumber { get; set; }
    public int ColumnNumber { get; set; }
    public string? RowName { get; set; }
    public string? ColumnName { get; set; }
    public string? CustomName { get; set; }
    public string LocationLabel { get; set; } = string.Empty;
    public string DisplayName => CabinetName + " / " + LocationLabel;
}

/// <summary>One batch and its independently entered quantity in a Transfer draft.</summary>
public sealed class PhysicalAuditTransferLineInput
{
    public int BatchId { get; set; }
    public double QuantityBase { get; set; }
}

/// <summary>A complete multi-batch transfer. Quantities are base units, never pack conversions.</summary>
public sealed class PhysicalAuditTransferInput
{
    public int SourceBinId { get; set; }
    public int DestinationBinId { get; set; }
    public IReadOnlyList<PhysicalAuditTransferLineInput> Lines { get; set; } = new List<PhysicalAuditTransferLineInput>();
    public string? Reason { get; set; }
    public string? DocumentReference { get; set; }
}

/// <summary>Read-only before/after projection for one transferred batch.</summary>
public sealed class PhysicalAuditTransferLinePreview
{
    public int BatchId { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string BatchNo { get; set; } = string.Empty;
    public double QuantityBase { get; set; }
    public double SourceQuantityBefore { get; set; }
    public double SourceQuantityAfter { get; set; }
    public double DestinationQuantityBefore { get; set; }
    public double DestinationQuantityAfter { get; set; }
    public double TotalStockBefore { get; set; }
    public double TotalStockAfter { get; set; }
    public double UnassignedBefore { get; set; }
    public double UnassignedAfter { get; set; }
    public string SourceBeforeLabel => SourceQuantityBefore.ToString("0.##", CultureInfo.InvariantCulture);
    public string SourceAfterLabel => SourceQuantityAfter.ToString("0.##", CultureInfo.InvariantCulture);
    public string DestinationBeforeLabel => DestinationQuantityBefore.ToString("0.##", CultureInfo.InvariantCulture);
    public string DestinationAfterLabel => DestinationQuantityAfter.ToString("0.##", CultureInfo.InvariantCulture);
    public string QuantityLabel => QuantityBase.ToString("0.##", CultureInfo.InvariantCulture);
    public string TotalStockLabel => TotalStockBefore.ToString("0.##", CultureInfo.InvariantCulture)
        + " → " + TotalStockAfter.ToString("0.##", CultureInfo.InvariantCulture);
    public string UnassignedLabel => UnassignedBefore.ToString("0.##", CultureInfo.InvariantCulture)
        + " → " + UnassignedAfter.ToString("0.##", CultureInfo.InvariantCulture);
}

/// <summary>The exact preview shown before TransferStock commits; preview itself writes nothing.</summary>
public sealed class PhysicalAuditTransferPreview
{
    public int SourceBinId { get; set; }
    public int DestinationBinId { get; set; }
    public string SourceLabel { get; set; } = string.Empty;
    public string DestinationLabel { get; set; } = string.Empty;
    public List<PhysicalAuditTransferLinePreview> Lines { get; set; } = new();
    public bool TotalStockUnchanged => Lines.All(line =>
        Math.Abs(line.TotalStockBefore - line.TotalStockAfter) <= 0.0005d);
    public bool UnassignedUnchanged => Lines.All(line =>
        Math.Abs(line.UnassignedBefore - line.UnassignedAfter) <= 0.0005d);
}

/// <summary>Owner-only adjustment request. Expected old quantity is an optimistic concurrency guard.</summary>
public sealed class PhysicalAuditAdjustmentInput
{
    public int BinId { get; set; }
    public int BatchId { get; set; }
    /// <summary>Null is allowed for a read-only preview; Save supplies the previewed old quantity.</summary>
    public double? ExpectedOldQuantityBase { get; set; }
    public double RecountedQuantityBase { get; set; }
    /// <summary>Optional second check that the previewed difference was not edited accidentally.</summary>
    public double? ExpectedDifferenceBase { get; set; }
    public string? Reason { get; set; }
    public string? DocumentReference { get; set; }
}

/// <summary>Read-only recount projection. A zero difference is shown but cannot be saved as Adjustment.</summary>
public sealed class PhysicalAuditAdjustmentPreview
{
    public int BinId { get; set; }
    public int BatchId { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string BatchNo { get; set; } = string.Empty;
    public string BinLabel { get; set; } = string.Empty;
    public double OldQuantityBase { get; set; }
    public double NewQuantityBase { get; set; }
    public double DifferenceBase => NewQuantityBase - OldQuantityBase;
    public double OldTotalStockBase { get; set; }
    public double NewTotalStockBase { get; set; }
    public double OldUnassignedBase { get; set; }
    public double NewUnassignedBase { get; set; }
    public double? PreviousCountedQuantityBase { get; set; }
    public string OldQuantityLabel => OldQuantityBase.ToString("0.##", CultureInfo.InvariantCulture);
    public string NewQuantityLabel => NewQuantityBase.ToString("0.##", CultureInfo.InvariantCulture);
    public string DifferenceLabel => (DifferenceBase > 0 ? "+" : string.Empty)
        + DifferenceBase.ToString("0.##", CultureInfo.InvariantCulture);
    public string TotalStockLabel => OldTotalStockBase.ToString("0.##", CultureInfo.InvariantCulture)
        + " → " + NewTotalStockBase.ToString("0.##", CultureInfo.InvariantCulture);
    public string UnassignedLabel => OldUnassignedBase.ToString("0.##", CultureInfo.InvariantCulture)
        + " → " + NewUnassignedBase.ToString("0.##", CultureInfo.InvariantCulture);
}

/// <summary>Append-only owner adjustment evidence, separate from the location history rows.</summary>
public sealed class PhysicalAuditAdjustmentRecord
{
    public int Id { get; set; }
    public int BinId { get; set; }
    public int CabinetId { get; set; }
    public int BatchId { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string BatchNo { get; set; } = string.Empty;
    public string BinLabel { get; set; } = string.Empty;
    public int ActorId { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string DocumentReference { get; set; } = string.Empty;
    public double OldQuantityBase { get; set; }
    public double NewQuantityBase { get; set; }
    public double DifferenceBase { get; set; }
    public double? PreviousCountedQuantityBase { get; set; }
    public double RecountedQuantityBase { get; set; }
    public double OldTotalStockBase { get; set; }
    public double NewTotalStockBase { get; set; }
    public int MovementId { get; set; }
    public string ChangedAt { get; set; } = string.Empty;
    public string OldQuantityLabel => OldQuantityBase.ToString("0.##", CultureInfo.InvariantCulture);
    public string NewQuantityLabel => NewQuantityBase.ToString("0.##", CultureInfo.InvariantCulture);
    public string DifferenceLabel => (DifferenceBase > 0 ? "+" : string.Empty)
        + DifferenceBase.ToString("0.##", CultureInfo.InvariantCulture);
    public string ProductBatchLabel => ProductName + " / " + BatchNo;
}
