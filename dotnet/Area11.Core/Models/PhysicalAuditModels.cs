using System.ComponentModel;
using System.Globalization;
using Area11.Core.Utils;

namespace Area11.Core.Models;

/// <summary>The three visual severities used by the physical audit board.</summary>
public enum PhysicalAuditSeverity
{
    None = 0,
    Light = 1,
    Medium = 2,
    Dark = 3
}

/// <summary>
/// Severity is deliberately not a colour-only rule. Both the number of affected items and the
/// quantity involved are considered; a large expired quantity therefore becomes darker even when
/// it belongs to one batch.
/// </summary>
public static class PhysicalAuditSeverityRules
{
    public const int MediumItemCount = 2;
    public const int DarkItemCount = 4;
    public const double MediumQuantity = 25d;
    public const double DarkQuantity = 100d;

    public static PhysicalAuditSeverity For(int itemCount, double quantity)
    {
        if (itemCount <= 0 && quantity <= 0.0005) return PhysicalAuditSeverity.None;
        if (itemCount >= DarkItemCount || quantity >= DarkQuantity) return PhysicalAuditSeverity.Dark;
        if (itemCount >= MediumItemCount || quantity >= MediumQuantity) return PhysicalAuditSeverity.Medium;
        return PhysicalAuditSeverity.Light;
    }

    public static PhysicalAuditSeverity Max(params PhysicalAuditSeverity[] values) =>
        values.Length == 0 ? PhysicalAuditSeverity.None : (PhysicalAuditSeverity)values.Max(value => (int)value);

    // The four-category board uses this fixed-arity overload as well as the params form. Besides
    // making the four inputs explicit at call sites, this keeps older source checkers honest about
    // the signature they can verify without evaluating C# params expansion.
    public static PhysicalAuditSeverity Max(PhysicalAuditSeverity first, PhysicalAuditSeverity second,
        PhysicalAuditSeverity third, PhysicalAuditSeverity fourth) =>
        (PhysicalAuditSeverity)Math.Max((int)first, Math.Max((int)second, Math.Max((int)third, (int)fourth)));
}

/// <summary>A stable row or column number. Removing a dimension deactivates it; it is not deleted.</summary>
public sealed class PhysicalAuditDimension : INotifyPropertyChanged
{
    private int _number;
    private int _sortOrder;
    private string? _customName;
    private bool _active = true;

    public event PropertyChangedEventHandler? PropertyChanged;

    public int Id { get; set; }
    /// <summary>Display position only. Number/Id remain the stable coordinate and identity.</summary>
    public int SortOrder
    {
        get => _sortOrder;
        set
        {
            if (_sortOrder == value) return;
            _sortOrder = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SortOrder)));
        }
    }
    public int Number
    {
        get => _number;
        set
        {
            if (_number == value) return;
            _number = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Number)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Label)));
        }
    }
    public string? CustomName
    {
        get => _customName;
        set
        {
            if (_customName == value) return;
            _customName = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CustomName)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Label)));
        }
    }
    public bool Active
    {
        get => _active;
        set
        {
            if (_active == value) return;
            _active = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Active)));
        }
    }
    public string Label => PhysicalAuditLocationLabels.DimensionName(Number, CustomName);
}

/// <summary>One cabinet and its owner-defined physical grid.</summary>
public sealed class PhysicalAuditCabinet
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool Active { get; set; } = true;
    public List<PhysicalAuditDimension> Rows { get; set; } = new();
    public List<PhysicalAuditDimension> Columns { get; set; } = new();
    public List<PhysicalAuditBin> Bins { get; set; } = new();

    public int RowCount => Rows.Count(row => row.Active);
    public int ColumnCount => Columns.Count(column => column.Active);
    public string DisplayName => string.IsNullOrWhiteSpace(Name) ? "Cabinet " + Id.ToString(CultureInfo.InvariantCulture) : Name;
    public string EditorDisplayName => DisplayName + (Active ? string.Empty : " (removed)");
}

/// <summary>One batch at one physical bin. A batch can occur in several bins.</summary>
public sealed class PhysicalAuditItem
{
    public int LocationId { get; set; }
    public int RunId { get; set; }
    public int BinId { get; set; }
    public int CabinetId { get; set; }
    public string CabinetName { get; set; } = string.Empty;
    public int RowNumber { get; set; }
    public int ColumnNumber { get; set; }
    public string? RowName { get; set; }
    public string? ColumnName { get; set; }
    public string? CustomName { get; set; }
    public string? NameOrder { get; set; }
    public bool UseSharedLabel { get; set; }
    public int BatchId { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string BatchNo { get; set; } = string.Empty;
    public string? ExpiryDate { get; set; }
    public string Unit { get; set; } = string.Empty;
    public double BookQtyBase { get; set; }
    /// <summary>Expected quantity while the run is open: snapshot adjusted by posted transactions.</summary>
    public double? ExpectedQtyBase { get; set; }
    /// <summary>Current location quantity. BookQtyBase remains the audit book/snapshot value.</summary>
    public double AssignedQtyBase { get; set; }
    /// <summary>Legacy audit book value, retained separately from the current assignment.</summary>
    public double AuditBookQtyBase { get; set; }
    public double TotalStockBase { get; set; }
    public double AssignedStockBase { get; set; }
    public double UnassignedQtyBase { get; set; }
    public string LocationLabel { get; set; } = string.Empty;
    public string FullLabel { get; set; } = string.Empty;
    public double? CountedQtyBase { get; set; }
    public double? VarianceQtyBase { get; set; }
    public List<PhysicalAuditMovement> Movements { get; set; } = new();
    public string? CountedAt { get; set; }
    public int? CountedById { get; set; }
    public string? CountedBy { get; set; }
    public string? Note { get; set; }
    /// <summary>Batch price first, with the product price as the existing fallback.</summary>
    public long RetailPaisa { get; set; }
    public string PriceText => Money.Format(RetailPaisa);
    public string ExpiryState => HasIssue("Expired") ? "Expired" : HasIssue("Near Expiry") ? "Near Expiry" : "OK";
    public string ExpiryWarning => HasIssue("Expired")
        ? "EXPIRED: explicit confirmation is required before assigning more quantity."
        : HasIssue("Near Expiry") ? "Near expiry: check the date before assigning." : string.Empty;

    /// <summary>Expired, Near Expiry, Shortage, Excess and Pending are the board's filter words.</summary>
    public List<string> Issues { get; set; } = new();

    public bool HasIssue(string issue) => Issues.Contains(issue, StringComparer.OrdinalIgnoreCase);
    public bool HasProblems => Issues.Any(issue => !string.Equals(issue, "Pending", StringComparison.OrdinalIgnoreCase));
    public bool IsPending => CountedQtyBase is null || HasIssue("Pending");

    public double IssueQuantity(string issue)
    {
        if (!HasIssue(issue)) return 0d;
        if (string.Equals(issue, "Shortage", StringComparison.OrdinalIgnoreCase)
            || string.Equals(issue, "Excess", StringComparison.OrdinalIgnoreCase))
            return Math.Abs(VarianceQtyBase ?? 0d);
        return Math.Max(0d, CountedQtyBase ?? BookQtyBase);
    }

    public string QuantityLabel => (CountedQtyBase ?? BookQtyBase).ToString("0.##", CultureInfo.InvariantCulture);
    public string VarianceLabel => VarianceQtyBase is null
        ? "—"
        : (VarianceQtyBase.Value > 0 ? "+" : string.Empty)
          + VarianceQtyBase.Value.ToString("0.##", CultureInfo.InvariantCulture);
}

/// <summary>One physical box/cell. Id == 0 is a transient blank cell until its first write.</summary>
public sealed class PhysicalAuditBin
{
    public int Id { get; set; }
    public int CabinetId { get; set; }
    public string CabinetName { get; set; } = string.Empty;
    public int RowId { get; set; }
    public int ColumnId { get; set; }
    public int RowNumber { get; set; }
    public int ColumnNumber { get; set; }
    public string? RowName { get; set; }
    public string? ColumnName { get; set; }
    public string? CustomName { get; set; }
    public string? NameOrder { get; set; }
    public bool UseSharedLabel { get; set; }
    /// <summary>Soft-closed bins remain readable in history but cannot receive or issue stock.</summary>
    public bool Active { get; set; } = true;
    public string? SnapshotLocationLabel { get; set; }
    public string? SnapshotFullLabel { get; set; }
    public bool Checked { get; set; }
    public string? CheckedAt { get; set; }
    public int? CheckedById { get; set; }
    public string? CheckedBy { get; set; }
    public string? Note { get; set; }
    public List<PhysicalAuditItem> Items { get; set; } = new();

    public bool IsPersistent => Id > 0;
    public string LocationLabel => !string.IsNullOrEmpty(SnapshotLocationLabel) ? SnapshotLocationLabel : (UseSharedLabel
        ? PhysicalAuditLocationLabels.Build(RowNumber, ColumnNumber, RowName, ColumnName, CustomName, NameOrder)
        : PhysicalAuditLocationLabels.Legacy(RowNumber, ColumnNumber));
    public string FullLabel => !string.IsNullOrEmpty(SnapshotFullLabel) ? SnapshotFullLabel
        : PhysicalAuditLocationLabels.FullLabel(CabinetName, LocationLabel);

    private int Count(string issue) => Items.Count(item => item.HasIssue(issue));
    private double Quantity(string issue) => Items.Where(item => item.HasIssue(issue)).Sum(item => item.IssueQuantity(issue));

    public int ExpiredCount => Count("Expired");
    public int NearExpiryCount => Count("Near Expiry");
    public int ShortageCount => Count("Shortage");
    public int ExcessCount => Count("Excess");
    public int PendingCount => Count("Pending");
    public double ExpiredQuantity => Quantity("Expired");
    public double NearExpiryQuantity => Quantity("Near Expiry");
    public double ShortageQuantity => Quantity("Shortage");
    public double ExcessQuantity => Quantity("Excess");

    public int ProblemItemCount => Items.Count(item => item.HasProblems || item.IsPending);
    public bool HasProblems => Items.Any(item => item.HasProblems);
    public bool HasPending => Items.Any(item => item.IsPending);

    public PhysicalAuditSeverity ExpiredSeverity => PhysicalAuditSeverityRules.For(ExpiredCount, ExpiredQuantity);
    public PhysicalAuditSeverity NearExpirySeverity => PhysicalAuditSeverityRules.For(NearExpiryCount, NearExpiryQuantity);
    public PhysicalAuditSeverity ShortageSeverity => PhysicalAuditSeverityRules.For(ShortageCount, ShortageQuantity);
    public PhysicalAuditSeverity ExcessSeverity => PhysicalAuditSeverityRules.For(ExcessCount, ExcessQuantity);

    public PhysicalAuditSeverity Severity => PhysicalAuditSeverityRules.Max(
        ExpiredSeverity, NearExpirySeverity, ShortageSeverity, ExcessSeverity);

    public string ProblemSummary
    {
        get
        {
            var parts = new List<string>();
            if (ExpiredCount > 0) parts.Add(ExpiredCount + " Expired");
            if (NearExpiryCount > 0) parts.Add(NearExpiryCount + " Near Expiry");
            if (ShortageCount > 0) parts.Add(ShortageCount + " Shortage");
            if (ExcessCount > 0) parts.Add(ExcessCount + " Excess");
            if (PendingCount > 0) parts.Add(PendingCount + " Pending");
            return parts.Count == 0 ? Checked ? "Matched" : "Not checked" : string.Join(", ", parts);
        }
    }

    /// <summary>White means not checked; green means checked and matched. Problems keep their
    /// severity colour after a check, while the text summary remains available without colour.</summary>
    public string StateKey => !Checked ? "White" : HasProblems ? Severity.ToString() : HasPending ? "Pending" : "Green";
    public string StateLabel => !Checked ? "Unchecked"
        : HasProblems ? Severity + " problem" : HasPending ? "Pending count" : "Checked and matched";
    public string HoverSummary => FullLabel + " · " + ProblemSummary + " · " + StateLabel;
}

/// <summary>A point-in-time audit run. RunDate, not today's clock, drives historical expiry bands.</summary>
public sealed class PhysicalAuditRun
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string RunDate { get; set; } = string.Empty;
    public string Status { get; set; } = "open";
    public string? Note { get; set; }
    public int? CreatedBy { get; set; }
    public string? CreatedByName { get; set; }
    public string CreatedAt { get; set; } = string.Empty;
    public int ItemCount { get; set; }
    public int CheckedBinCount { get; set; }
    public int ProblemCount { get; set; }
    public string DateLabel => RunDate.Length >= 10 ? RunDate[..10] : RunDate;
    public string StatusLabel => string.Equals(Status, "completed", StringComparison.OrdinalIgnoreCase) ? "Completed" : "Open";
}

/// <summary>The complete board, either current or the exact snapshot of one run.</summary>
public sealed class PhysicalAuditBoard
{
    public List<PhysicalAuditCabinet> Cabinets { get; set; } = new();
    public PhysicalAuditRun? Run { get; set; }
    public string AsOfDate { get; set; } = string.Empty;
    public bool IsHistorical => Run is not null;
    public IEnumerable<PhysicalAuditBin> AllBins => Cabinets.SelectMany(cabinet => cabinet.Bins);
}

/// <summary>One report row. Scope Run opens the run; Cabinet/Bin open the corresponding detail.</summary>
public sealed class PhysicalAuditReportRow
{
    public int RunId { get; set; }
    public string RunCode { get; set; } = string.Empty;
    public string RunDate { get; set; } = string.Empty;
    public string Scope { get; set; } = "Run";
    public int? CabinetId { get; set; }
    public string CabinetName { get; set; } = string.Empty;
    public int? BinId { get; set; }
    public string BinLabel { get; set; } = string.Empty;
    public int ItemCount { get; set; }
    public int ExpiredCount { get; set; }
    public int NearExpiryCount { get; set; }
    public int ShortageCount { get; set; }
    public int ExcessCount { get; set; }
    public int PendingCount { get; set; }
    public double ExpiredQuantity { get; set; }
    public double ShortageQuantity { get; set; }
    public PhysicalAuditSeverity Severity { get; set; }
    public string Title => Scope == "Run" ? RunCode + " · " + RunDate
        : Scope == "Cabinet" ? CabinetName
        : CabinetName + " > " + BinLabel;
    public string Summary => ExpiredCount + " Expired, " + NearExpiryCount + " Near Expiry, "
        + ShortageCount + " Shortage, " + ExcessCount + " Excess, " + PendingCount + " Pending";
}

/// <summary>An earlier discrepancy or expiry event for a medicine/batch.</summary>
public sealed class PhysicalAuditEvent
{
    public int RunId { get; set; }
    public string RunCode { get; set; } = string.Empty;
    public string RunDate { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public int BinId { get; set; }
    public string CabinetName { get; set; } = string.Empty;
    public int RowNumber { get; set; }
    public int ColumnNumber { get; set; }
    public string BinLabel { get; set; } = string.Empty;
    public string BatchNo { get; set; } = string.Empty;
    public string? ExpiryDate { get; set; }
    public double BookQtyBase { get; set; }
    public double? CountedQtyBase { get; set; }
    public double? VarianceQtyBase { get; set; }
    public string Description => EventType + " · " + BinLabel + " · book "
        + BookQtyBase.ToString("0.##", CultureInfo.InvariantCulture) + ", counted "
        + (CountedQtyBase?.ToString("0.##", CultureInfo.InvariantCulture) ?? "not counted")
        + ", variance " + (VarianceQtyBase?.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture) ?? "—");
}

/// <summary>All locations and earlier events for the clicked medicine batch.</summary>
public sealed class PhysicalAuditMedicineDetail
{
    public int ProductId { get; set; }
    public int BatchId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string BatchNo { get; set; } = string.Empty;
    public string? ExpiryDate { get; set; }
    public List<PhysicalAuditItem> Locations { get; set; } = new();
    public List<PhysicalAuditEvent> Events { get; set; } = new();
}

/// <summary>Input for one location count. Null means not counted, never an invented zero.</summary>
public sealed class PhysicalAuditCountInput
{
    public int LocationId { get; set; }
    public double? CountedQtyBase { get; set; }
    public string? Note { get; set; }
}

/// <summary>Input for assigning a batch to a physical bin.</summary>
public sealed class PhysicalAuditLocationInput
{
    public int BinId { get; set; }
    public int BatchId { get; set; }
    public double? BookQtyBase { get; set; }
    /// <summary>New name for the same base-unit quantity; BookQtyBase remains a compatibility alias.</summary>
    public double? AssignedQtyBase { get; set; }
    public string? Note { get; set; }
    public string? Reason { get; set; }
    public string? DocumentReference { get; set; }
    /// <summary>Required only when the legacy single-batch API increases an expired assignment.</summary>
    public bool ConfirmExpired { get; set; }
}

/// <summary>Owner edits to row/column names. Number is the stable coordinate, not a list index.</summary>
public sealed class PhysicalAuditLocationNameInput
{
    public int CabinetId { get; set; }
    public IReadOnlyList<PhysicalAuditDimension> Rows { get; set; } = new List<PhysicalAuditDimension>();
    public IReadOnlyList<PhysicalAuditDimension> Columns { get; set; } = new List<PhysicalAuditDimension>();
    /// <summary>Soft-removal requests. Existing bins and all history remain stored.</summary>
    public IReadOnlyList<int> RemovedRowIds { get; set; } = new List<int>();
    public IReadOnlyList<int> RemovedColumnIds { get; set; } = new List<int>();
    public string? Reason { get; set; }
    public string? DocumentReference { get; set; }
}

/// <summary>Append-only evidence for a location rename or quantity/location event.</summary>
public sealed class PhysicalAuditLocationHistory
{
    public int Id { get; set; }
    public int BinId { get; set; }
    public int CabinetId { get; set; }
    public string Operation { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public int EntityId { get; set; }
    public int RowNumber { get; set; }
    public int ColumnNumber { get; set; }
    public string? OldCustomName { get; set; }
    public string? NewCustomName { get; set; }
    public string OldLabel { get; set; } = string.Empty;
    public string NewLabel { get; set; } = string.Empty;
    public string OldFullLabel { get; set; } = string.Empty;
    public string NewFullLabel { get; set; } = string.Empty;
    public int? ProductId { get; set; }
    public int? BatchId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string BatchNo { get; set; } = string.Empty;
    public double? QuantityBase { get; set; }
    public string QuantityLabel => QuantityBase is null
        ? "—"
        : QuantityBase.Value.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture);
    public string BatchLabel => !string.IsNullOrWhiteSpace(BatchNo)
        ? BatchNo
        : BatchId?.ToString(CultureInfo.InvariantCulture) ?? "—";
    public string BinLabel => !string.IsNullOrWhiteSpace(NewFullLabel) ? NewFullLabel : OldFullLabel;
    public int? SourceBinId { get; set; }
    public int? DestinationBinId { get; set; }
    public string? SourceLabel { get; set; }
    public string? DestinationLabel { get; set; }
    public int ActorId { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string DocumentReference { get; set; } = string.Empty;
    public string ChangedAt { get; set; } = string.Empty;
}

/// <summary>Input for starting an audit run on a particular date.</summary>
public sealed class PhysicalAuditRunInput
{
    public string RunDate { get; set; } = string.Empty;
    public string? Note { get; set; }
}

/// <summary>Owner-configurable pagination for long history and report lists only.</summary>
public sealed class PhysicalAuditPage<T>
{
    public List<T> Items { get; set; } = new();
    public int Total { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 100;
    public int PageCount => Total == 0 ? 0 : (int)Math.Ceiling(Total / (double)PageSize);
}
