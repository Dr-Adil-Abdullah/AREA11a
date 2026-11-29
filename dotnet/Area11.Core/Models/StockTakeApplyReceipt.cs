namespace Area11.Core.Models;

/// <summary>Exact projected stored Apply result. Detached copies, not a retry identity/ledger.</summary>
public sealed class StockTakeApplyReceipt
{
    public StockTakeSessionEditForm Sheet { get; }
    public int SessionId => Sheet.SessionId;
    public StockTakeSession Session => Sheet.Session;
    public IReadOnlyList<int> CountedLineIds { get; }
    public int NewBatches { get; }
    public IReadOnlyList<string> Warnings { get; }

    internal StockTakeApplyReceipt(StockTakeSessionEditForm sheet, IEnumerable<int> countedLineIds,
        int newBatches, IEnumerable<string> warnings)
    {
        Sheet = sheet;
        CountedLineIds = Array.AsReadOnly(countedLineIds.ToArray());
        NewBatches = newBatches;
        Warnings = Array.AsReadOnly(warnings.ToArray());
    }
}

/// <summary>Current/pinned session, sheet and history from ONE authorized snapshot.
/// Success with Current null means verified empty; failure never means an empty shop.</summary>
public sealed class StockTakeReviewForm
{
    private readonly List<StockTakeSession> _history;
    public StockTakeSessionEditForm? Current { get; }
    public IReadOnlyList<StockTakeSession> History => _history.Select(StockTakeSessionEditForm.CopySession).ToList().AsReadOnly();

    internal StockTakeReviewForm(StockTakeSessionEditForm? current, IEnumerable<StockTakeSession> history)
    {
        Current = current;
        _history = history.Select(StockTakeSessionEditForm.CopySession).ToList();
    }
}
