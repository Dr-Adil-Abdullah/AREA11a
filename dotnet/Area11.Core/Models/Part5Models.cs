using System.Globalization;

namespace Area11.Core.Models;

/// <summary>One immutable sale/purchase/return movement in an open physical audit.</summary>
public sealed class PhysicalAuditMovement
{
    public int Id { get; set; }
    public int RunId { get; set; }
    public int? LocationId { get; set; }
    public int? BinId { get; set; }
    public int? CabinetId { get; set; }
    public int ProductId { get; set; }
    public int BatchId { get; set; }
    public string DocumentType { get; set; } = string.Empty;
    public int DocumentId { get; set; }
    public int DocumentLineId { get; set; }
    public string DocumentCode { get; set; } = string.Empty;
    public string MovementType { get; set; } = string.Empty;
    public double QtyBase { get; set; }
    public string AllocationSource { get; set; } = string.Empty;
    public double? BeforeExpectedQtyBase { get; set; }
    public double? AfterExpectedQtyBase { get; set; }
    public double? CountedQtyBase { get; set; }
    public bool AfterCount { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public string CreatedAt { get; set; } = string.Empty;
    public string QuantityLabel => (QtyBase > 0 ? "+" : string.Empty)
        + QtyBase.ToString("0.##", CultureInfo.InvariantCulture);
    public string PhaseLabel => AfterCount ? "after counting" : "during audit";
}

/// <summary>Snapshot, live expectation, count and movement evidence for one audit bin/batch.</summary>
public sealed class PhysicalAuditReportItem
{
    public int? LocationId { get; set; }
    public int? BinId { get; set; }
    public int ProductId { get; set; }
    public int BatchId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string BatchNo { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public string LocationLabel { get; set; } = string.Empty;
    public string FullLabel { get; set; } = string.Empty;
    public double SnapshotQtyBase { get; set; }
    public double? ExpectedQtyBase { get; set; }
    public double? CountedQtyBase { get; set; }
    public double? DifferenceQtyBase => CountedQtyBase is null || ExpectedQtyBase is null
        ? null : CountedQtyBase.Value - ExpectedQtyBase.Value;
    public string? CountedAt { get; set; }
    public List<PhysicalAuditMovement> Movements { get; set; } = new();
    public int MovementsDuringAudit => Movements.Count(movement => !movement.AfterCount);
    public int MovementsAfterCounting => Movements.Count(movement => movement.AfterCount);
}

public sealed class PhysicalAuditReport
{
    public int RunId { get; set; }
    public string RunCode { get; set; } = string.Empty;
    public string RunDate { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public List<PhysicalAuditReportItem> Items { get; set; } = new();
}

public sealed class ManualUnassignLineInput
{
    public int LocationId { get; set; }
    /// <summary>Null means the whole current bin quantity; a partial value leaves the remainder assigned.</summary>
    public double? QuantityBase { get; set; }
    /// <summary>Optional stale-preview fingerprint; when supplied it is rechecked inside the write.</summary>
    public double? ExpectedQtyBase { get; set; }
}

public sealed class ManualUnassignInput
{
    public List<ManualUnassignLineInput> Lines { get; set; } = new();
    public string? Reason { get; set; }
    /// <summary>The UI must show Preview first; the service repeats all checks at save time.</summary>
    public bool Confirm { get; set; }
}

public sealed class ManualUnassignPreviewLine
{
    public int LocationId { get; set; }
    public int BinId { get; set; }
    public int CabinetId { get; set; }
    public int ProductId { get; set; }
    public int BatchId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string BatchNo { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public string BinLabel { get; set; } = string.Empty;
    public string FullBinLabel { get; set; } = string.Empty;
    public int RowNumber { get; set; }
    public int ColumnNumber { get; set; }
    public string? BinCustomName { get; set; }
    public string Reason { get; set; } = string.Empty;
    public double CurrentQtyBase { get; set; }
    public double UnassignQtyBase { get; set; }
    public double RemainingQtyBase { get; set; }
}

public sealed class ManualUnassignPreview
{
    public List<ManualUnassignPreviewLine> Lines { get; set; } = new();
    public int TotalAffectedItems => Lines.Count;
    public double TotalAffectedQtyBase => Lines.Sum(line => line.UnassignQtyBase);
    public string Reason { get; set; } = string.Empty;
}
