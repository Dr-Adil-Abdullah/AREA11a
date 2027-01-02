using Area11.Core.Data;

namespace Area11.Core.Models;

/// <summary>The owner-visible state of one line in the location-stock workbook preview.</summary>
public enum LocationStockRowState
{
    Ready,
    Same,
    Skipped,
    Error
}

/// <summary>One Excel line, including the Excel row number and a human-readable reason.</summary>
public sealed class LocationStockImportRow
{
    public int Line { get; set; }

    public string Sheet { get; set; } = string.Empty;

    public string Key { get; set; } = string.Empty;

    public LocationStockRowState State { get; set; }

    public string Message { get; set; } = string.Empty;

    public string Before { get; set; } = string.Empty;

    public string After { get; set; } = string.Empty;

    public bool IsReady => State == LocationStockRowState.Ready;

    public bool IsSame => State == LocationStockRowState.Same;

    public bool IsSkipped => State == LocationStockRowState.Skipped;

    public bool IsError => State == LocationStockRowState.Error;

    public string StateLabel => State switch
    {
        LocationStockRowState.Ready => "Change",
        LocationStockRowState.Same => "Same",
        LocationStockRowState.Skipped => "Skipped",
        _ => "Error"
    };

    public string Caption
    {
        get
        {
            var prefix = $"{Sheet} line {Line} · {Key}";
            if (IsError || IsSkipped) return prefix + " · " + Message;
            if (IsSame) return prefix + " · " + Before;
            return prefix + " · " + Before + " → " + After;
        }
    }
}

/// <summary>
/// A read-only review of an edited location workbook. The workbook and its plan stay inside Core;
/// the desktop can display rows but cannot turn them into an unauthorized database write.
/// </summary>
public sealed class LocationStockImportPreview
{
    internal Database? SourceDatabase { get; set; }

    internal XlsxWorkbook? Workbook { get; set; }

    internal bool ApplyBlocked { get; set; }

    internal string PlanToken { get; set; } = string.Empty;

    public List<LocationStockImportRow> Rows { get; init; } = new();

    internal List<LocationStockAllocation> Allocations { get; } = new();

    public int ReadyCount => Rows.Count(row => row.IsReady);

    public int SameCount => Rows.Count(row => row.IsSame);

    public int SkippedCount => Rows.Count(row => row.IsSkipped);

    public int ErrorCount => Rows.Count(row => row.IsError);

    /// <summary>Valid means understood and not rejected; skipped evidence is valid but not written.</summary>
    public int ValidCount => ReadyCount + SameCount + SkippedCount;

    public int InvalidCount => ErrorCount;

    public bool CanApply => !ApplyBlocked && ErrorCount == 0 && ReadyCount > 0;

    public string SummaryText
    {
        get
        {
            var text = $"{ValidCount} valid line(s), {InvalidCount} invalid; "
                + $"{ReadyCount} change(s), {SameCount} unchanged, {SkippedCount} skipped.";
            if (ErrorCount > 0) text += " Fix every red line; nothing can be applied.";
            else if (ReadyCount == 0) text += " There is no location change to apply.";
            else text += " Read the before → after lines, then Apply.";
            return text;
        }
    }
}

/// <summary>Internal, typed allocation plan. Unassigned rows are checked but have no DB row to update.</summary>
internal sealed class LocationStockAllocation
{
    public int Line { get; set; }

    public int BatchId { get; set; }

    public int? LocationId { get; set; }

    /// <summary>Stable inactive row to reactivate for a new Excel line; null means a new insert.</summary>
    public int? TargetLocationId { get; set; }

    public int BinId { get; set; }

    public double OldQuantity { get; set; }

    public double NewQuantity { get; set; }

    public bool IsNew { get; set; }

    public string Key { get; set; } = string.Empty;
}

/// <summary>What was committed, without claiming that total stock was edited.</summary>
public sealed class LocationStockImportOutcome
{
    public int ChangedLines { get; set; }

    public int Batches { get; set; }

    public string SummaryText => $"{ChangedLines} location line(s) changed across {Batches} batch(es), "
        + "in one owner-only transaction. Total Stock was not changed; the import is in history.";
}
