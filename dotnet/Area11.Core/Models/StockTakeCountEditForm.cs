using Area11.Core.Utils;

namespace Area11.Core.Models;

/// <summary>Immutable, projected displayed row and conversion context from one authorized snapshot.
/// The local edit baseline is not authorization, stock evidence or durable request identity.</summary>
public sealed class StockTakeCountEditForm
{
    public int LineId { get; }
    public int SessionId { get; }
    public int ProductId { get; }
    public double? CountedQtyBase { get; }
    public double? QtyEntered { get; }
    public string? UnitEntered { get; }
    public string? Note { get; }
    public string? CountedAt { get; }
    public string? CountedBy { get; }
    public double? DiffQtyBase { get; }
    public long? ValuePaisa { get; }
    public bool CostKnown { get; }
    public int CountedLines { get; }
    public int TotalLines { get; }
    public int DiffCount { get; }
    public long ShortPaisa { get; }
    public long ExtraPaisa { get; }
    public string ProductName { get; }
    public string BaseUnit { get; }
    public int BoxStrips { get; }
    public int StripTablets { get; }
    public bool WholeOnly { get; }
    public string PackLabel => Packs.Label(BoxStrips, StripTablets, BaseUnit);
    [System.Text.Json.Serialization.JsonIgnore]
    public EditVersion EditVersion { get; }

    internal StockTakeCountEditForm(StockTakeLine line, int sessionId, int boxStrips, int stripTablets,
        string baseUnit, bool wholeOnly, EditVersion version, StockTakeSession session)
    {
        LineId = line.Id; SessionId = sessionId; ProductId = line.ProductId;
        CountedQtyBase = line.CountedQtyBase; QtyEntered = line.QtyEntered; UnitEntered = line.UnitEntered;
        Note = line.Note; CountedAt = line.CountedAt; CountedBy = line.CountedBy; ProductName = line.ProductName;
        BoxStrips = boxStrips; StripTablets = stripTablets; BaseUnit = baseUnit; WholeOnly = wholeOnly;
        DiffQtyBase = line.DiffQtyBase; ValuePaisa = line.ValuePaisa; CostKnown = line.CostKnown;
        CountedLines = session.CountedLines; TotalLines = session.TotalLines; DiffCount = session.DiffCount;
        ShortPaisa = session.ShortPaisa; ExtraPaisa = session.ExtraPaisa;
        EditVersion = version;
    }
}
