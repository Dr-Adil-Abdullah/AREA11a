using Area11.Core.Utils;

namespace Area11.Core.Models;

/// <summary>
/// What the person taking the drawer was **shown and answered** (Roman point 1, owner 2026-12-03).
///
/// This is a witness statement, not a copy of the books. The shift row says what the shop counted;
/// this row says what the SECOND person saw on the screen at the moment he typed his password, and
/// whether he accepted. If the books are corrected later (a time fix, a repair), the two can drift -
/// and the drift itself is evidence, so nothing here is ever recomputed or rewritten.
///
/// The accepted row and the refused row are the same shape on purpose: "who was offered the drawer
/// and said no" is a question a shop asks later, so a refusal is kept with the same seven lines the
/// person was looking at when he refused.
/// </summary>
public sealed class ShiftHandoverAcceptance
{
    /// <summary>When the receiver answered (shop-local stamp, the same clock as every other row).</summary>
    public string TakenAt { get; set; } = string.Empty;

    public int? FromUserId { get; set; }

    /// <summary>The name of the person who was giving the drawer (stored, not joined - the roster changes).</summary>
    public string FromName { get; set; } = string.Empty;

    public int ToUserId { get; set; }

    /// <summary>The name of the person who was taking the drawer - the name the password belonged to.</summary>
    public string ToName { get; set; } = string.Empty;

    /// <summary>True only when a real password/PIN was verified and the person pressed accept.</summary>
    public bool Accepted { get; set; }

    public long OpeningFloatPaisa { get; set; }

    public long CashSalesPaisa { get; set; }

    public long CashCollectionsPaisa { get; set; }

    public long SupplierCashInPaisa { get; set; }

    public long SupplierCashOutPaisa { get; set; }

    public long CashRefundsPaisa { get; set; }

    public long ExpensesPaisa { get; set; }

    public long DrawingsPaisa { get; set; }

    /// <summary>What the drawer should have held, as it stood on the screen.</summary>
    public long ExpectedPaisa { get; set; }

    /// <summary>What the giver said was in the drawer.</summary>
    public long CountedPaisa { get; set; }

    public long DifferencePaisa { get; set; }

    /// <summary>Why the person refused, or the giver's note when he accepted.</summary>
    public string? Reason { get; set; }

    /// <summary>The shift that was being handed over.</summary>
    public int? OpenedShiftId { get; set; }

    /// <summary>The drawer opened with the counted money - null when the person refused.</summary>
    public int? NextShiftId { get; set; }

    public string CountedLabel => Money.Format(CountedPaisa);

    public string ExpectedLabel => Money.Format(ExpectedPaisa);

    public string DifferenceLabel => ShiftWords.Difference(DifferencePaisa);

    public string WhenLabel => TakenAt.Length >= 16 ? TakenAt[..16] : TakenAt;

    /// <summary>One line for the page: "Bilal accepted Rs 800.00 from Owner" / "... did not accept ...".</summary>
    public string Sentence => Accepted
        ? ToName + " accepted " + CountedLabel + " from " + FromName + " at " + WhenLabel + "."
        : ToName + " did NOT accept the drawer from " + FromName + " at " + WhenLabel + ".";

    /// <summary>The same seven lines the slip prints, for the refusal sentence and the tests.</summary>
    public string LinesSummary =>
        "Float " + Money.Format(OpeningFloatPaisa)
        + " + cash bills " + Money.Format(CashSalesPaisa)
        + " + khata " + Money.Format(CashCollectionsPaisa)
        + " + from supplier " + Money.Format(SupplierCashInPaisa)
        + " - refunds " + Money.Format(CashRefundsPaisa)
        + " - to suppliers " + Money.Format(SupplierCashOutPaisa)
        + " - expenses " + Money.Format(ExpensesPaisa)
        + " - owner took " + Money.Format(DrawingsPaisa);
}
