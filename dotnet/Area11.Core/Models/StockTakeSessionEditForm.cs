namespace Area11.Core.Models;

/// <summary>Detached exact session/sheet receipt or authorized review. Defensive public copies;
/// local comparison baseline, not authorization, durable request identity or a retry ledger.</summary>
public sealed class StockTakeSessionEditForm
{
    private readonly StockTakeSession _session;
    private readonly List<StockTakeLine> _lines;
    public int SessionId => _session.Id;
    public int? SavedLineId { get; }
    public StockTakeSession Session => CopySession(_session);
    public IReadOnlyList<StockTakeLine> Lines => _lines.Select(CopyLine).ToList().AsReadOnly();
    [System.Text.Json.Serialization.JsonIgnore]
    public EditVersion EditVersion { get; }
    [System.Text.Json.Serialization.JsonIgnore]
    public EditVersion? ApplyVersion { get; }

    internal StockTakeSessionEditForm(StockTakeSession session, IEnumerable<StockTakeLine> lines,
        EditVersion version, int? savedLineId = null, EditVersion? applyVersion = null)
    {
        _session = CopySession(session); _lines = lines.Select(CopyLine).ToList();
        EditVersion = version; SavedLineId = savedLineId; ApplyVersion = applyVersion;
    }

    internal static StockTakeSession CopySession(StockTakeSession s) => new()
    {
        Id = s.Id, Code = s.Code, Date = s.Date, Status = s.Status, Room = s.Room, CategoryId = s.CategoryId,
        Note = s.Note, ItemsCount = s.ItemsCount, DiffCount = s.DiffCount, CostKnown = s.CostKnown,
        ShortPaisa = s.ShortPaisa, ExtraPaisa = s.ExtraPaisa, UserName = s.UserName,
        AppliedAt = s.AppliedAt, AppliedBy = s.AppliedBy, CountedLines = s.CountedLines, TotalLines = s.TotalLines
    };
    private static StockTakeLine CopyLine(StockTakeLine s) => new()
    {
        Id = s.Id, ProductId = s.ProductId, ProductName = s.ProductName, BatchId = s.BatchId,
        BatchNo = s.BatchNo, ExpiryDate = s.ExpiryDate, RackNo = s.RackNo, SystemQtyBase = s.SystemQtyBase,
        CountedQtyBase = s.CountedQtyBase, UnitEntered = s.UnitEntered, QtyEntered = s.QtyEntered,
        DiffQtyBase = s.DiffQtyBase, ValuePaisa = s.ValuePaisa, CostKnown = s.CostKnown,
        CountedBy = s.CountedBy, CountedAt = s.CountedAt, Note = s.Note, PhotoPath = s.PhotoPath, CountEdit = s.CountEdit
    };
}
