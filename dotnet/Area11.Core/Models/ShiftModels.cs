using Area11.Core.Utils;

namespace Area11.Core.Models;

/// <summary>
/// The words the shop uses for a drawer's difference, in one place (F-31, F-56).
///
/// "exact", "over by Rs 50", "short by Rs 120" is a sentence the owner reads on the shift page,
/// on the handover slip and in the per-person report. Writing it three times would let the three
/// drift, and the one that drifted would be the one he trusted.
/// </summary>
public static class ShiftWords
{
    public static string Difference(long? paisa) => paisa switch
    {
        null => "-",
        0L => "exact",
        > 0 => "over by " + Money.Format(paisa.Value),
        _ => "short by " + Money.Format(-paisa.Value)
    };

    /// <summary>"3 short, 1 over" - how often it happened, when it did at all.</summary>
    public static string Counts(int shortCount, int overCount, int exactCount)
    {
        var parts = new List<string>();

        // "1 short" reads correctly in English, so the number is never special-cased into "short".
        if (shortCount > 0)
        {
            parts.Add(shortCount + " short");
        }

        if (overCount > 0)
        {
            parts.Add(overCount + " over");
        }

        if (parts.Count > 0)
        {
            return string.Join(", ", parts);
        }

        return exactCount == 0 ? "-" : exactCount + " exact";
    }
}

/// <summary>
/// One shift (galla) - from the moment the drawer is opened with a float until it is counted and
/// closed (F-31, Spec 14). The six money lines are read from the history, never typed by hand:
///
///   in  : the float the drawer started with, cash bills, khata money received, cash a supplier
///         handed back for goods;
///   out : cash refunds to customers, money paid to suppliers (including the amount paid at the
///         moment of a purchase), **shop expenses** and **cash the owner took** (F-32).
///
/// Cards and online money are **not** here: they never entered the drawer.
/// </summary>
/// <summary>
/// One wallet's half of a shift: what the book says moved while the shift was open, and - when
/// the shift is being closed - what the counter counted and the difference between them.
///
/// **Why a movement and not a balance.** The wallet's balance is a lifetime total; a shift asks
/// what THESE hours changed. Money that sat in Easypaisa before the shift began is not this
/// shift's money, and counting it would make every close look wrong by the size of the float.
/// The movement is read from the same CASE that computes the balance (never a second formula).
/// </summary>
public sealed class ShiftWallet
{
    public string Tag { get; set; } = string.Empty;

    /// <summary>What the book says moved in this wallet during the shift (can be negative).</summary>
    public long MovedPaisa { get; set; }

    /// <summary>What the counter counted. Null until somebody counts it.</summary>
    public long? CountedPaisa { get; set; }

    /// <summary>
    /// Which door this wallet's difference went through - `count`, `real`, or null when it has not
    /// been settled yet (migration 055). The page needs this: a settled wallet must not show an
    /// empty Counted box, because an empty box invites the same shortfall to be settled twice.
    /// </summary>
    public string? SettledKind { get; set; }

    /// <summary>True when this wallet's half of the shift already has a decision on it.</summary>
    public bool IsSettled => !string.IsNullOrWhiteSpace(SettledKind);

    /// <summary>counted - moved. Positive = more money than the book says, negative = short.</summary>
    public long? DifferencePaisa => CountedPaisa is null ? null : CountedPaisa - MovedPaisa;

    /// <summary>The limit that applies to this half, in paisa, for this person (owner may settle freely).</summary>
    public long LimitPaisa { get; set; }

    /// <summary>The wallet's live balance, so the page can show it beside the shift's own figure.</summary>
    public long BalancePaisa { get; set; }

    public string MovedText => Area11.Core.Utils.Money.Format(MovedPaisa);

    public string CountedText => CountedPaisa is null ? "-" : Area11.Core.Utils.Money.Format(CountedPaisa.Value);

    public string DifferenceText => DifferencePaisa is null ? "-" : Area11.Core.Utils.Money.Format(DifferencePaisa.Value);

    public string BalanceText => Area11.Core.Utils.Money.Format(BalancePaisa);
}

/// <summary>
/// One settled difference - the owner's own record of a decision made after a recount (points 8,
/// 20 and 21). It never edits a past bill, a past shift or a printed slip: it is a NEW witness line.
///
/// `kind = count` means "the money was there after all": nothing moves, and the row exists so the
/// recount leaves a trace. `kind = real` means the money is gone, and only then does the balance
/// follow - up to the limit that belongs to this half, which is why `limit_paisa` is stored with it:
/// a decision is only honest if the paper shows the limit it was made under.
/// </summary>
public sealed class ShiftDifferenceSettlement
{
    public int Id { get; set; }

    public int ShiftId { get; set; }

    /// <summary>opening | closing - which count decided it.</summary>
    public string Stage { get; set; } = "closing";

    /// <summary>cash | online - the two halves are counted separately and never share a limit.</summary>
    public string Side { get; set; } = "cash";

    /// <summary>
    /// WHICH WALLET, for an online settlement (migration 055). Empty for cash - the drawer is one
    /// drawer. Without this word, "online: real, -300" cannot be read back: Easypaisa can be short
    /// while JazzCash is exact, and the two answers must never blur into one.
    /// </summary>
    public string Tag { get; set; } = string.Empty;

    /// <summary>count | real.</summary>
    public string Kind { get; set; } = "count";

    public long ExpectedPaisa { get; set; }

    public long CountedPaisa { get; set; }

    public long DifferencePaisa { get; set; }

    /// <summary>The limit that applied when it was settled; 0 for the owner (no limit).</summary>
    public long LimitPaisa { get; set; }

    public string Reason { get; set; } = string.Empty;

    public string? UserName { get; set; }

    public string CreatedAt { get; set; } = string.Empty;

    public bool MovesMoney => Kind == "real";

    public string SideLabel => Side == "online" ? "Online" : "Cash";

    public string KindLabel => Kind == "real" ? "Real difference - the money is gone" : "Counting mistake - nothing moved";

    public string DifferenceText => Area11.Core.Utils.Money.Format(DifferencePaisa);

    public string ExpectedText => Area11.Core.Utils.Money.Format(ExpectedPaisa);

    public string CountedText => Area11.Core.Utils.Money.Format(CountedPaisa);
}

public sealed class ShiftMoney
{
    public int Id { get; set; }

    /// <summary>Who opened the drawer - only that person (or a manager) may close it.</summary>
    public int UserId { get; set; }

    public string OpenedAt { get; set; } = string.Empty;

    public string OpenedBy { get; set; } = string.Empty;

    public long OpeningFloatPaisa { get; set; }

    public long CashSalesPaisa { get; set; }

    public long CashCollectionsPaisa { get; set; }

    public long SupplierCashInPaisa { get; set; }

    public long SupplierCashOutPaisa { get; set; }

    public long CashRefundsPaisa { get; set; }

    /// <summary>Rent, electricity, tea, a repair - money that left the till (F-32).</summary>
    public long ExpensesPaisa { get; set; }

    /// <summary>Cash the owner took for himself. A goods drawing is NOT here: no money moved.</summary>
    public long DrawingsPaisa { get; set; }

    /// <summary>Net physical-cash movement between the till and Safe during this shift.</summary>
    public long CashMovementsPaisa { get; set; }

    /// <summary>
    /// The online half of this shift, one line per wallet (Part 6b; owner, points 8, 20 and 21).
    /// Cash and online are counted SEPARATELY, so a wallet's answer never mixes with the drawer's.
    /// Empty until the shift's hours are read, which is the same rule the cash figures follow.
    /// </summary>
    public List<ShiftWallet> Wallets { get; set; } = new();

    /// <summary>The drawer's own reconciliation limit in paisa (owner settles freely; others within it).</summary>
    public long CashLimitPaisa { get; set; }

    /// <summary>
    /// What real cash settlements have already put back into (or taken out of) this shift's figure
    /// (migration 055). A shortfall is negative, an overage positive, and a counting mistake is
    /// zero - because a counting mistake moves nothing at all. The page shows the drawer's answer as
    /// `ExpectedPaisa + CashSettledPaisa`, which is what Close compares the count against.
    /// </summary>
    public long CashSettledPaisa { get; set; }

    /// <summary>What the drawer should hold: float + everything in - everything out.</summary>
    public long ExpectedPaisa { get; set; }

    /// <summary>What the owner counted. Null while the shift is still open.</summary>
    public long? ActualPaisa { get; set; }

    /// <summary>actual - expected. Positive = extra money, negative = short.</summary>
    public long? DifferencePaisa { get; set; }

    public string Status { get; set; } = "open";

    public string? Note { get; set; }

    /// <summary>The person this drawer was handed to (migration 009). Null when it was simply closed.</summary>
    public string? HandedToName { get; set; }

    /// <summary>The shift this one was opened from - the other half of a handover (migration 009).</summary>
    public int? OpenedFromShiftId { get; set; }

    /// <summary>True when this shift ended by changing hands rather than by closing the shop.</summary>
    public bool WasHandedOver => !string.IsNullOrWhiteSpace(HandedToName);

    /// <summary>"Handed to Bilal" / "Came from drawer 12" - the two halves of the chain, in words.</summary>
    public string HandoverLabel
    {
        get
        {
            var parts = new List<string>();

            if (WasHandedOver)
            {
                parts.Add("handed to " + HandedToName!.Trim());
            }

            if (OpenedFromShiftId is int from)
            {
                parts.Add("came from drawer " + from);
            }

            return parts.Count == 0 ? "-" : string.Join(", ", parts);
        }
    }

    public bool IsOpen => Status == "open";

    public string StatusLabel => IsOpen ? "Open" : "Closed";

    public long MoneyInPaisa =>
        OpeningFloatPaisa + CashSalesPaisa + CashCollectionsPaisa + SupplierCashInPaisa
        + Math.Max(0, CashMovementsPaisa);

    public long MoneyOutPaisa => CashRefundsPaisa + SupplierCashOutPaisa + ExpensesPaisa + DrawingsPaisa
        + Math.Max(0, -CashMovementsPaisa);

    public string OpenedLabel => OpenedAt.Length >= 16 ? OpenedAt[..16] : OpenedAt;

    public string FloatLabel => Money.Format(OpeningFloatPaisa);

    public string CashSalesLabel => Money.Format(CashSalesPaisa);

    public string CollectionsLabel => Money.Format(CashCollectionsPaisa);

    public string SupplierInLabel => Money.Format(SupplierCashInPaisa);

    public string SupplierOutLabel => Money.Format(SupplierCashOutPaisa);

    public string RefundsLabel => Money.Format(CashRefundsPaisa);

    public string ExpensesLabel => Money.Format(ExpensesPaisa);

    public string DrawingsLabel => Money.Format(DrawingsPaisa);

    public string CashMovementsLabel => Money.Format(CashMovementsPaisa);

    public string ExpectedLabel => Money.Format(ExpectedPaisa);

    public string ActualLabel => ActualPaisa is long actual ? Money.Format(actual) : "-";

    /// <summary>The sentence the owner reads before he signs the day off: exact, over, or short.</summary>
    public string DifferenceLabel => ShiftWords.Difference(DifferencePaisa);

    public bool IsShort => DifferencePaisa < 0;

    public bool IsExact => DifferencePaisa == 0;

    /// <summary>Sidebar line: "Opened 21 Oct 09:00 by Owner".</summary>
    public string HeaderLabel => IsOpen
        ? "Opened " + OpenedLabel + " by " + OpenedBy
        : "Closed - opened " + OpenedLabel + " by " + OpenedBy;

    public string NoteLabel => string.IsNullOrWhiteSpace(Note) ? "-" : Note!;
}


/// <summary>
/// One person's record of the drawer over a window (F-56, Spec 7.2.7 - *"a per-user shift report"*,
/// which the original spec listed as not built).
///
/// Why this is a money feature and not a chart: the difference on a shift is written against the
/// person who counted it, and **the only way a shop notices a pattern is to add the differences of
/// one person over time**. A single Rs 20 short is noise; twelve of them is a drawer that is being
/// opened between counts. The report never blames anybody - it repeats what the shift rows already
/// say, in the order a shopkeeper asks it: who, how many shifts, how much was expected, how much
/// was counted, and how far apart those two numbers were.
/// </summary>
public sealed class ShiftPersonSummary
{
    public int UserId { get; set; }

    /// <summary>The name on the shift rows; "(removed)" when the staff row itself was deleted.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>How many closed drawers this person counted in the window.</summary>
    public int ClosedShifts { get; set; }

    public long ExpectedPaisa { get; set; }

    public long CountedPaisa { get; set; }

    /// <summary>Counted − expected over the whole window: positive means extra money, negative means short.</summary>
    public long DifferencePaisa { get; set; }

    public int ShortCount { get; set; }

    public int OverCount { get; set; }

    public int ExactCount { get; set; }

    /// <summary>The most short in one count, as a positive number (0 when never short).</summary>
    public long WorstShortPaisa { get; set; }

    /// <summary>The most over in one count (0 when never over).</summary>
    public long WorstOverPaisa { get; set; }

    public string ShiftsLabel => ClosedShifts + (ClosedShifts == 1 ? " shift" : " shifts");

    public string ExpectedLabel => Money.Format(ExpectedPaisa);

    public string CountedLabel => Money.Format(CountedPaisa);

    public string DifferenceLabel => ShiftWords.Difference(DifferencePaisa);

    /// <summary>"3 short, 1 over" - the pattern, when there is one. "-" when every count was exact.</summary>
    public string PatternLabel => ShiftWords.Counts(ShortCount, OverCount, ExactCount);

    /// <summary>"Rs 120" - the worst single shortfall, or "-" when there was none.</summary>
    public string WorstShortLabel => WorstShortPaisa > 0 ? Money.Format(WorstShortPaisa) : "-";

    /// <summary>"Rs 30" - the biggest extra ever found in that person's drawer.</summary>
    public string WorstOverLabel => WorstOverPaisa > 0 ? Money.Format(WorstOverPaisa) : "-";

    public bool IsShort => DifferencePaisa < 0;

    public bool IsClean => DifferencePaisa == 0;
}

/// <summary>
/// Everybody's drawers over one window, with the shop's own totals (F-56).
///
/// The totals are kept apart the same way the books check keeps them (F-54): **short and over are
/// two numbers, never one**. A shop that was short Rs 500 on one counter and over Rs 500 on another
/// is not a shop with no problem - it is a shop where one drawer is leaking and another is holding
/// the leak. A single net figure would hide exactly the thing the owner is looking for.
/// </summary>
public sealed class ShiftPersonReport
{
    /// <summary>One row per person, worst net difference first - the person who needs a word is at the top.</summary>
    public List<ShiftPersonSummary> People { get; set; } = new();

    public int Days { get; set; } = 30;

    public int ClosedShifts { get; set; }

    public long ExpectedPaisa { get; set; }

    public long CountedPaisa { get; set; }

    /// <summary>Counted − expected over the whole shop. Positive = more cash than the bills explain.</summary>
    public long DifferencePaisa { get; set; }

    /// <summary>Everything the shop was short, added up as a positive number.</summary>
    public long MissingPaisa { get; set; }

    /// <summary>Everything the shop was over, added up as a positive number. Never netted off.</summary>
    public long TooMuchPaisa { get; set; }

    public bool AnyShifts => ClosedShifts > 0;

    /// <summary>How many people counted a drawer in the window.</summary>
    public int PeopleCount => People.Count;

    public string WindowLabel => "Last " + Days + " days";

    public string ExpectedLabel => Money.Format(ExpectedPaisa);

    public string CountedLabel => Money.Format(CountedPaisa);

    public string DifferenceLabel => ShiftWords.Difference(DifferencePaisa);

    /// <summary>
    /// The sentence under the table. It says what was looked at and what it found, in that order,
    /// because "0 people" and "everybody exact" look identical in a table and are not the same news.
    /// </summary>
    public string Sentence
    {
        get
        {
            if (!AnyShifts)
            {
                return "No drawer has been counted in the " + Days + " days - nothing to compare yet.";
            }

            var people = PeopleCount == 1 ? "1 person" : PeopleCount + " people";
            var shifts = ClosedShifts == 1 ? "1 closed shift" : ClosedShifts + " closed shifts";

            var money = MissingPaisa == 0 && TooMuchPaisa == 0
                ? "every count was exact."
                : Money.Format(MissingPaisa) + " short, " + Money.Format(TooMuchPaisa) + " over.";

            return WindowLabel + ": " + shifts + " counted by " + people + " - " + money;
        }
    }
}

/// <summary>
/// Portion 14: one drawer difference that needed a reason - the readable face of the
/// `shift_discrepancies` contract (migration 030). Opening rows compare the float with the last
/// counted cash; closing rows compare the count with the rebuilt expected. Short and over are both
/// kept; an exact drawer leaves no row.
/// </summary>
public sealed class ShiftDiscrepancy
{
    public int Id { get; set; }

    public int ShiftId { get; set; }

    /// <summary>opening | closing</summary>
    public string Stage { get; set; } = string.Empty;

    public long ExpectedPaisa { get; set; }

    public long CountedPaisa { get; set; }

    /// <summary>counted - expected. Positive = extra money, negative = short.</summary>
    public long DifferencePaisa { get; set; }

    public string Reason { get; set; } = string.Empty;

    public string? AlertedAt { get; set; }

    public string? CreatedAt { get; set; }

    public string OpenedBy { get; set; } = string.Empty;

    public string OpenedAt { get; set; } = string.Empty;

    public bool IsShort => DifferencePaisa < 0;

    public string StageLabel => Stage == "opening" ? "Opening" : "Closing";

    public string DifferenceLabel => ShiftWords.Difference(DifferencePaisa);

    public string ExpectedLabel => Money.Format(ExpectedPaisa);

    public string CountedLabel => Money.Format(CountedPaisa);

    public string WhenLabel => string.IsNullOrWhiteSpace(CreatedAt) || CreatedAt!.Length < 16
        ? (CreatedAt ?? string.Empty)
        : CreatedAt[..16];
}

/// <summary>Authorized drawer read; a failure has no Page, a successfully closed drawer has Current null.</summary>
public sealed class ShiftPage
{
    public ShiftMoney? Current { get; init; }
    public ShiftMoney? Previous { get; init; }
    public List<ShiftMoney> History { get; init; } = new();
    public List<ShiftDiscrepancy> Discrepancies { get; init; } = new();
    public bool CanSeePeople { get; init; }
}

/// <summary>
/// What the leave-warning box shows (Roman point 1, owner's answer 1A): the **caller's own** open
/// drawer, the money expected in it, and - when one exists - the live leave record for it.
///
/// Empty is the normal case: no drawer open, or the open drawer belongs to somebody else, and then
/// the box never appears. That guard is the privacy half of "every person sees his own box": a
/// cashier is never shown another person's number.
/// </summary>
public sealed class ShiftLeaveView
{
    /// <summary>The caller's own open drawer, or null when there is nothing to warn about.</summary>
    public ShiftMoney? Open { get; set; }

    /// <summary>The leave evidence for this drawer, when a previous press already wrote it.</summary>
    public ShiftLeaveRecord? LiveEvidence { get; set; }

    public string OwnerName { get; set; } = string.Empty;

    /// <summary>True only when the open drawer belongs to the caller.</summary>
    public bool IsMine { get; set; }

    public bool HasWarning => Open is not null && IsMine;

    public long ExpectedPaisa => Open?.ExpectedPaisa ?? 0;

    public string ExpectedLabel => Open?.ExpectedLabel ?? Money.Format(0);

    /// <summary>"Bilal opened this drawer at 12:40, expected Rs 500" - the one sentence the box shows.</summary>
    public string WarningLabel => Open is null
        ? string.Empty
        : OwnerName + " opened this drawer at " + Open.OpenedLabel + " - " + ExpectedLabel + " expected";
}

/// <summary>
/// A drawer taken over after its person walked away (owner's answer 4A). Both halves are returned so
/// the page can show what was closed and what was opened, and <see cref="Evidence"/> is the leave row
/// that justified the takeover - the same row, now saying who dealt with the drawer and at what count.
/// </summary>
public sealed class ShiftTakeover
{
    /// <summary>The drawer that was left open, now closed with the new count.</summary>
    public ShiftMoney From { get; set; } = new();

    /// <summary>The new person's own drawer, opened with the counted money as its float.</summary>
    public ShiftMoney To { get; set; } = new();

    public string TakenBy { get; set; } = string.Empty;

    public string TakenAt { get; set; } = string.Empty;

    /// <summary>The evidence row, as it stood after the takeover columns were added.</summary>
    public ShiftLeaveRecord Evidence { get; set; } = new();
}
