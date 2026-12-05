using Area11.Core.Utils;

namespace Area11.Core.Models;

/// <summary>
/// A drawer that was left open when its person walked away (Roman point 1, owner 2026-12-03, all
/// eight answers A - D-147/D-148).
///
/// The row is a **witness statement**, not a copy of the books: it says what the person was shown on
/// the screen at that second - the drawer, the expected money, which of the three doors he used - and
/// nothing here is ever recomputed. If the shift row is later corrected the drift itself is evidence,
/// which is exactly why 048's acceptance rows freeze their seven lines too.
///
/// Two rules hang off this row, and they are the whole point of keeping it:
///
///   • **No row, no exit.** The person may always leave ("let the shop run"), but the leave is
///     written in the same transaction as the decision; if the write fails the exit is refused.
///   • **No row, no takeover.** The next person may take the drawer over only when this row exists -
///     that is what keeps an owner password out of the takeover and keeps a drawer from being
///     snatched from its opener.
///
/// The word "left" is used carefully. A row with <c>How = "not_stated"</c> is **not** a claim that
/// somebody pressed a button: it is what the next sign-in found after a crash, a power cut or a
/// Windows shutdown, where no door could ask anything (the spec, risk 2). It exists so a power cut
/// cannot lock the takeover door for ever.
/// </summary>
public sealed class ShiftLeaveRecord
{
    public int Id { get; set; }

    /// <summary>When the leave was recorded (shop-local stamp, same clock as every other row).</summary>
    public string LeftAt { get; set; } = string.Empty;

    /// <summary>The drawer that was open when the person left.</summary>
    public int ShiftId { get; set; }

    /// <summary>Who pressed the button. NULL only for the 'login_window' door, where nobody is signed in.</summary>
    public int? UserId { get; set; }

    /// <summary>
    /// The name stored with the row - the **drawer's owner** when somebody is signed in, and the
    /// drawer's owner on the sign-in window too (his money is in the drawer; "who pressed" is
    /// <see cref="UserId"/>, which is null there).
    /// </summary>
    public string UserName { get; set; } = string.Empty;

    /// <summary>What the drawer should have held at that second.</summary>
    public long ExpectedPaisa { get; set; }

    /// <summary>One of <see cref="Doors"/>: the way out that was used (or 'crash' when none could be).</summary>
    public string Door { get; set; } = DoorLogout;

    /// <summary>One of <see cref="Hows"/>.</summary>
    public string How { get; set; } = HowAnyway;

    /// <summary>True when the warning box was actually on the screen behind this row.</summary>
    public bool WarningShown { get; set; }

    public string? TakenOverAt { get; set; }

    public int? TakenOverBy { get; set; }

    public string? TakenOverByName { get; set; }

    public long? TakenOverPaisa { get; set; }

    public const string DoorLogout = "logout";
    public const string DoorClose = "close";
    public const string DoorLoginWindow = "login_window";
    public const string DoorCrash = "crash";

    public const string HowAnyway = "anyway";
    public const string HowCross = "cross";
    public const string HowNotStated = "not_stated";

    public static readonly IReadOnlyList<string> Doors =
        new[] { DoorLogout, DoorClose, DoorLoginWindow, DoorCrash };

    public static readonly IReadOnlyList<string> Hows =
        new[] { HowAnyway, HowCross, HowNotStated };

    /// <summary>
    /// True while the drawer this row speaks about has not been dealt with. The bell shows the alert
    /// only for a live row: the owner or a manager closing the drawer himself ends the alert, and
    /// the row stays as evidence (nothing is ever deleted).
    /// </summary>
    public bool IsLive => TakenOverAt is null;

    public long ExpectedRupees => ExpectedPaisa / 100;

    public string ExpectedLabel => Money.Format(ExpectedPaisa);

    /// <summary>"Today 12:40" style is the page's business; this is the raw stamp cut to the minute.</summary>
    public string LeftLabel => LeftAt.Length >= 16 ? LeftAt[..16] : LeftAt;

    /// <summary>
    /// "Bilal left the drawer open at 12:40 - Rs 500 expected" - the one sentence the bell, the
    /// Shift page banner and the takeover box all read, so the three can never disagree.
    /// </summary>
    public string SummaryLabel => Door == DoorCrash
        ? "Drawer #" + ShiftId + " was found open with no sign-out (" + UserName.Trim() + ") at " +
          LeftLabel + " - " + ExpectedLabel + " expected"
        : UserName.Trim() + " left the drawer open at " + LeftLabel + " - " + ExpectedLabel + " expected";

    public string DoorLabel => Door switch
    {
        DoorLogout => "signed out",
        DoorClose => "closed the app",
        DoorLoginWindow => "closed the sign-in window",
        DoorCrash => "no sign-out (crash or power cut)",
        _ => Door
    };

    public string HowLabel => How switch
    {
        HowAnyway => "choose to leave anyway",
        HowCross => "closed the box on the X",
        HowNotStated => "not stated",
        _ => How
    };
}
