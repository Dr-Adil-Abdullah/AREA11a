using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using System.Globalization;

namespace Area11.Core.Services;

/// <summary>
/// The galla / shift (F-31, Spec 14). One drawer at a time - this is a single-counter shop.
///
/// The rule that makes this service worth having: **expected cash is rebuilt from history**, never
/// from a number the cashier typed. Opening float + cash bills + khata money received + cash a
/// supplier handed back, minus cash refunds, money paid to suppliers, shop expenses and cash the
/// owner took. The owner counts the drawer, types the number, and the app says "exact", "over by
/// Rs 50" or "short by Rs 120".
///
/// What is deliberately NOT counted: card and online payments (they never entered the drawer), and
/// credit bills (that money was never received). The supplier side counts **all** cash paid to
/// suppliers, including the part paid at the moment of a purchase, because that money left the till.
///
/// A shift is money, so the page needs the `cash` permission; the owner always has it.
/// </summary>
public sealed class ShiftService
{
    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly PermissionService _permissions;
    private readonly LogService _log;

    /// <summary>
    /// Roman point 1 (owner, 2026-12-03): the drawer cannot change hands without the receiver's own
    /// password. It is optional in the constructor only so the older internal callers that never
    /// hand over keep compiling; <see cref="Handover"/> **refuses** when it is absent rather than
    /// quietly falling back to the old "trust the drop-down" behaviour. The desktop always passes it.
    /// </summary>
    private readonly AuthService? _auth;

    /// <summary>
    /// Part 6b: the two reconciliation limits are read from Settings, so the shift must be able to
    /// see them. Optional for the same reason `auth` is: older callers that never settle keep
    /// compiling, and a settle refuses (never guesses a limit) when it is absent.
    /// </summary>
    private readonly SettingsService? _settings;

    public ShiftService(Database db, AuditService audit, PermissionService permissions, LogService log,
        AuthService? auth = null, SettingsService? settings = null)
    {
        _db = db;
        _audit = audit;
        _permissions = permissions;
        _log = log;
        _auth = auth;
        _settings = settings;
    }

    /// <summary>Current Cash reader and current senior flag; not an authorization token.</summary>
    public ServiceResult<bool> CheckAccess(User? user)
    {
        try
        {
            using var connection = _db.Open();
            var reader = RequireCash(connection, user);
            return ServiceResult<bool>.Success(reader.CanManage);
        }
        catch (ValidationException exception) { return ServiceResult<bool>.Fail(exception.Message); }
        catch (Exception) { return ServiceResult<bool>.Fail("Current Cash access could not be confirmed."); }
    }

    /// <summary>Only open/closed state for Counter/session callers; never exposes drawer money.</summary>
    public ServiceResult<bool> DrawerState(User? user)
    {
        try
        {
            using var connection = _db.Open();
            SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Cash, Modules.Pos);
            var count = Convert.ToInt64(_db.Scalar(connection, "SELECT COUNT(1) FROM shifts WHERE status = 'open';") ?? 0L);
            return ServiceResult<bool>.Success(count > 0);
        }
        catch (ValidationException exception) { return ServiceResult<bool>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("Drawer state could not be read.", exception);
            return ServiceResult<bool>.Fail("Drawer state could not be confirmed. Refresh before making a bill.");
        }
    }

    /// <summary>Failing reads are not a closed drawer or an empty certified history.</summary>
    public ServiceResult<ShiftPage> Page(User? user, int limit = 60)
    {
        if (limit < 1 || limit > 500) return ServiceResult<ShiftPage>.Fail("Choose between 1 and 500 shifts.");
        try
        {
            using var connection = _db.Open();
            var reader = RequireCash(connection, user);
            var current = ReadOpen(connection);
            if (current is not null) FillDrawer(connection, current, current.OpenedAt, Clock.Now());
            return ServiceResult<ShiftPage>.Success(new ShiftPage
            {
                Current = current,
                Previous = ReadLastCounted(connection),
                History = ReadHistory(connection, limit),
                Discrepancies = ReadDiscrepancies(connection, limit),
                CanSeePeople = reader.CanManage
            });
        }
        catch (ValidationException exception) { return ServiceResult<ShiftPage>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The drawer page could not be read.", exception);
            return ServiceResult<ShiftPage>.Fail("The drawer could not be read. Refresh; its open/closed state is not confirmed.");
        }
    }

    /// <summary>Opens the drawer with a float. Refused while another shift is open.</summary>
    public ServiceResult<ShiftMoney> Open(User user, long openingFloatPaisa, string? note)
    {
        if (openingFloatPaisa < 0)
        {
            return ServiceResult<ShiftMoney>.Fail("The opening float cannot be negative.");
        }

        try
        {
            return _db.Tx(connection =>
            {
                var reader = RequireCash(connection, user);
                if (ReadOpen(connection) is not null)
                {
                    return ServiceResult<ShiftMoney>.Fail(
                        "A shift is already open. Close it before counting the drawer again.");
                }

                var cleanNote = string.IsNullOrWhiteSpace(note) ? null : note!.Trim();
                var previous = ReadLastCounted(connection);
                var openingDifference = previous?.ActualPaisa is long counted
                    ? openingFloatPaisa - counted
                    : 0L;

                if (openingDifference != 0 && !HasDifferenceReason(cleanNote))
                {
                    return ServiceResult<ShiftMoney>.Fail(
                        $"Opening cash differs from the previous counted {Money.Format(previous!.ActualPaisa!.Value)} " +
                        $"by {Money.Format(Math.Abs(openingDifference))}. Write the reason before opening the shift.");
                }

                var at = Clock.Now();

                _db.Execute(connection, @"
INSERT INTO shifts(user_id, opened_at, opening_float_paisa, status, note)
VALUES(@userId, @at, @openingFloat, 'open', @note);",
                    new
                    {
                        userId = reader.Id,
                        at,
                        openingFloat = openingFloatPaisa,
                        note = cleanNote
                    });

                var id = (int)_db.NextId(connection);

                // Portion 14: the opening difference gets its own contract row (migration 030) - the
                // reason stops hiding inside a general note. Exact floats leave no row.
                if (openingDifference != 0 && previous?.ActualPaisa is long previousCash)
                {
                    RecordDiscrepancy(connection, id, "opening", previousCash, openingFloatPaisa,
                        openingDifference, cleanNote ?? string.Empty, at);
                }

                _audit.Record(connection, reader, "Cash", "shift_open", "shifts", id.ToString(),
                    newValue: Money.Format(openingFloatPaisa),
                    details: previous?.ActualPaisa is long previousCounted
                        ? $"Previous counted {Money.Format(previousCounted)}; opening " +
                          $"{ShiftWords.Difference(openingDifference)}; reason: {cleanNote ?? "(not required)"}"
                        : cleanNote);

                var shift = ReadOpen(connection);

                if (shift is null)
                {
                    throw new ValidationException("The shift could not be opened. Nothing was changed.");
                }

                FillDrawer(connection, shift, shift.OpenedAt, Clock.Now());
                return ServiceResult<ShiftMoney>.Success(shift);
            });
        }
        catch (ValidationException exception) { return ServiceResult<ShiftMoney>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The shift could not be opened.", exception);
            return ServiceResult<ShiftMoney>.Fail("The shift could not be opened.");
        }
    }

    /// <summary>
    /// Counts the drawer and closes the shift. The expected cash is computed here, not taken from
    /// the screen, so a wrong number on the page cannot rewrite the day.
    /// </summary>
    /// <summary>
    /// Part 6b (owner, points 8, 20 and 21): settling a money difference, on ONE half - and on ONE
    /// wallet - at a time.
    ///
    /// **The owner's two doors, in his own words.** A counting mistake changes no money and has no
    /// limit: it is a written note in `shift_notes` and the balance is left exactly as it was. A
    /// REAL difference (a bank charge, a loss) changes the balance, and only up to the limit that
    /// belongs to that half - the cash limit for the drawer, the online limit for a wallet. The two
    /// halves never borrow each other's limit, because the owner ruled that cash and online are
    /// counted separately. Within the online half, each WALLET is its own answer too (migration 055
    /// stores which one), so Easypaisa being short can never be paid for by JazzCash being exact.
    ///
    /// **What "the money moves" means, and what it does not.**
    ///   * online, real: a `settlement` row goes into the wallet's own ledger for the difference, so
    ///     the wallet's balance follows the decision (051's own promise: "Part 6 reads it and writes
    ///     the shift's balance"). That row is marked with this shift's id, so the next read of the
    ///     shift does NOT count it as a movement of the drawer's hours - the count already said what
    ///     the counter held, and adding the decision on top would subtract the same rupees twice.
    ///   * cash, real: the drawer has no ledger, so the applied figure is stored on the shift
    ///     (`shifts.cash_settled_paisa`, migration 055) and the drawer's expected figure becomes
    ///     `expected + settled`. That is what the close compares the count against, so a settled
    ///     shortfall reads as settled instead of as an open question.
    ///   * either side, counting mistake: NOTHING moves, anywhere. The row and the note are the
    ///     whole of it.
    ///
    /// **The book is the only witness, so the book is what is settled.** `expectedPaisa` is NOT a
    /// parameter: the caller says which half (and which wallet) and what the counter counted, and
    /// the expected figure is read here, inside the transaction, from the same queries the page
    /// uses. A page that showed a stale figure, or a caller that typed a comfortable one, cannot
    /// therefore settle a difference that the book never had.
    ///
    /// **Who may settle freely.** The owner, without a limit. Everyone else within it - and zero
    /// means nothing at all, so a missing setting can never read as permission.
    ///
    /// **What is never touched.** No past bill, no past shift and no printed slip is edited. The
    /// settle is a NEW witness line (`shift_difference_settlements`), and the black box keeps both
    /// the old and the new value.
    ///
    /// The permission is `payments.reconcile`, checked fresh inside the transaction so a ticket
    /// taken away a second ago cannot still settle money.
    /// </summary>
    /// <param name="tag">
    /// The wallet being settled, for `side = "online"`; ignored for cash (the drawer is one drawer).
    /// A wallet that has no row in the ledger is refused, because naming a wallet with no money in
    /// it settles nothing.
    /// </param>
    public ServiceResult<ShiftDifferenceSettlement> Settle(
        User? user, string side, string kind, long countedPaisa, string? reason,
        string stage = "closing", string? tag = null, int? displayedShift = null, long? displayedExpected = null)
    {
        var cleanSide = (side ?? string.Empty).Trim().ToLowerInvariant();
        var cleanKind = (kind ?? string.Empty).Trim().ToLowerInvariant();
        var cleanStage = (stage ?? string.Empty).Trim().ToLowerInvariant();
        var cleanReason = (reason ?? string.Empty).Trim();
        var cleanTag = (tag ?? string.Empty).Trim().ToLowerInvariant();

        if (cleanSide is not ("cash" or "online"))
        {
            return ServiceResult<ShiftDifferenceSettlement>.Fail(
                "Say which half is being settled - the drawer (cash) or a wallet (online). They are counted separately.");
        }

        if (cleanKind is not ("count" or "real"))
        {
            return ServiceResult<ShiftDifferenceSettlement>.Fail(
                "Say what kind of difference it is: a counting mistake (nothing moves) or a real difference (the money is gone).");
        }

        if (cleanStage is not ("opening" or "closing"))
        {
            return ServiceResult<ShiftDifferenceSettlement>.Fail("An opening or a closing count - nothing else.");
        }

        // Owner, point 8 and permission documentation: a reason shorter than three letters is not a
        // reason. The database's own CHECK says the same thing; this sentence is the readable half.
        if (cleanReason.Length < 3)
        {
            return ServiceResult<ShiftDifferenceSettlement>.Fail(
                "Write the reason - even three letters. A difference with no reason is money nobody can account for.");
        }

        // An online difference must name its wallet before anything is read: "online" alone is two
        // answers pretending to be one, and the whole point of Part 6b is that they are counted apart.
        if (cleanSide == "online" && cleanTag.Length == 0)
        {
            return ServiceResult<ShiftDifferenceSettlement>.Fail(
                "Say which wallet - Easypaisa, JazzCash or another one. Each wallet is counted on its own.");
        }

        // The drawer is one drawer: a tag on a cash settle is a misunderstanding, not a detail.
        if (cleanSide == "cash")
        {
            cleanTag = string.Empty;
        }

        try
        {
            return _db.Tx(connection =>
            {
                var reader = RequireCash(connection, user);

                var shift = ReadOpen(connection);
                if (shift is null)
                {
                    return ServiceResult<ShiftDifferenceSettlement>.Fail("There is no open shift to settle.");
                }

                if (_permissions.Can(reader, Modules.PaymentsReconcile) is false)
                {
                    return ServiceResult<ShiftDifferenceSettlement>.Fail(
                        "Settling a money difference needs the 'payments.reconcile' permission. Ask the owner for it.");
                }

                var book = new OnlineLedgerService(_db, _audit, _log);
                var now = Clock.Now();

                // ---- THE EXPECTED FIGURE, read from the book, in this transaction ----
                //
                // Not from the caller, and not from the page that drew the screen: a decision is only
                // as honest as the figure it was made against. The same queries the page uses are
                // used here (FillDrawer and MovementPaisa), so the two can never disagree about what
                // the shift owes.
                var window = shift.OpenedAt;
                var expected = 0L;

                if (cleanSide == "cash")
                {
                    // `expected` comes from the same FillDrawer the page draws with, already carrying
                    // any real cash settlement this shift has had.
                    expected = ReadDrawerExpected(connection, shift, window, now);
                }
                else
                {
                    // A wallet with no ledger row at all is not a wallet this shop uses - naming it
                    // would create a settlement for money that was never there.
                    if (book.TagExists(connection, cleanTag) is false)
                    {
                        return ServiceResult<ShiftDifferenceSettlement>.Fail(
                            "There is no " + cleanTag + " wallet in the book, so there is nothing to settle on it.");
                    }

                    var countFirstSecond = shift.OpenedFromShiftId is null;
                    expected = book.MovementPaisa(connection, cleanTag, window, now, countFirstSecond);

                    // A wallet already settled this shift must not be settled twice: the first
                    // decision is the record, and a second one would move the same rupees again.
                    var already = SettledOn(connection, shift.Id, cleanSide, cleanTag);
                    if (already is not null)
                    {
                        return ServiceResult<ShiftDifferenceSettlement>.Fail(
                            "The " + cleanTag + " half of this shift was already settled ("
                            + already.KindLabel + "). Settle it once - recount first if the decision changed.");
                    }
                }

                if ((displayedShift.HasValue && displayedShift != shift.Id)
                    || (displayedExpected.HasValue && displayedExpected != expected))
                    return ServiceResult<ShiftDifferenceSettlement>.Fail("The shift or wallet movement changed. Refresh and count again.");

                var difference = checked(countedPaisa - expected);

                // The limit is read HERE, inside the transaction, from the row that decides it - a
                // page that showed 500 must never be able to settle 5,000 because Settings changed
                // after it was drawn.
                var settlingFreely = reader.IsOwner;
                var limit = settlingFreely ? 0 : LimitPaisa(cleanSide == "cash"
                    ? "reconcile.cashLimit"
                    : "reconcile.onlineLimit");

                if (cleanKind == "real" && !settlingFreely)
                {
                    if (limit <= 0)
                    {
                        return ServiceResult<ShiftDifferenceSettlement>.Fail(
                            "The " + cleanSide + " limit is zero, so only the owner can settle a real difference "
                            + "on this half. Ask the owner, or record a counting mistake instead.");
                    }

                    if (Math.Abs(difference) > limit)
                    {
                        return ServiceResult<ShiftDifferenceSettlement>.Fail(
                            "A real " + cleanSide + " difference of " + Money.Format(Math.Abs(difference))
                            + " is over the limit of " + Money.Format(limit)
                            + ". Only the owner can settle more than that.");
                    }
                }

                // Zero is a real answer - the money was there after all - and it belongs to the
                // COUNTING door only: "a real difference of zero" is not a decision, it is a mistake
                // about which button was pressed.
                if (cleanKind == "real" && difference == 0)
                {
                    return ServiceResult<ShiftDifferenceSettlement>.Fail(
                        "The count matches the book exactly, so there is no real difference to settle. "
                        + "If you meant to write down a recount, record it as a counting mistake.");
                }

                // A counting mistake says "the money was there after all" - so it may only ever ADD
                // to what the drawer holds. A negative count under the counting door would write a
                // shortfall into a note that moves nothing, and the shift would read as settled while
                // the rupees are still missing. That is the one lie this door must not tell.
                if (cleanKind == "count" && difference < 0)
                {
                    return ServiceResult<ShiftDifferenceSettlement>.Fail(
                        "The count is less than the book says by " + Money.Format(-difference)
                        + ". A counting mistake can only say the money WAS there; money that is missing is "
                        + "a real difference. Choose that door, or recount.");
                }

                // ---- THE MONEY FIRST, the record after ----
                //
                // `Tx` commits whatever the callback RETURNS, including a `Fail`, so every refusal
                // must happen before the first write. The wallet's own "never below zero" rule lives
                // in here: asked after the settlement row was inserted, its refusal would be returned
                // with the row already on disk - and the second attempt would then be told the half
                // was "already settled". CI found exactly that; the order below is the fix.
                var movedPaisa = 0L;

                if (cleanKind == "real" && difference != 0)
                {
                    movedPaisa = difference;

                    if (cleanSide == "online")
                    {
                        // The wallet's own ledger carries the decision. It is written with THIS shift's
                        // id and the `settlement` cause, so `MovementPaisa` (which asks what the
                        // drawer's hours changed) skips it: the count already recorded what was there,
                        // and counting the decision too would take the same rupees twice.
                        var written = book.Write(connection, reader, new OnlineLedgerService.Line
                        {
                            Tag = cleanTag,
                            Direction = difference < 0 ? "out" : "in",
                            AmountPaisa = Math.Abs(difference),
                            Cause = "settlement",
                            ShiftId = shift.Id,
                            Note = "Shift difference settled: " + cleanReason
                        });

                        if (!written.Ok)
                        {
                            return ServiceResult<ShiftDifferenceSettlement>.Fail(written.Error!);
                        }
                    }
                    else
                    {
                        // The drawer has no ledger. The adjustment lives on the shift, and the close
                        // reads it: the money the count proved is the money the shift now expects.
                        _db.Execute(connection,
                            "UPDATE shifts SET cash_settled_paisa = cash_settled_paisa + @by WHERE id = @id;",
                            new { by = difference, id = shift.Id });
                    }
                }

                _db.Execute(connection, @"
INSERT INTO shift_difference_settlements(shift_id, stage, side, kind, tag, expected_paisa, counted_paisa,
    difference_paisa, limit_paisa, reason, user_id, user_name, created_at)
VALUES(@shiftId, @stage, @side, @kind, @tag, @expected, @counted, @difference, @limit, @reason,
    @userId, @userName, @at);",
                    new
                    {
                        shiftId = shift.Id,
                        stage = cleanStage,
                        side = cleanSide,
                        kind = cleanKind,
                        tag = cleanTag,
                        expected,
                        counted = countedPaisa,
                        difference,
                        limit,
                        reason = cleanReason,
                        userId = reader.Id,
                        userName = reader.Name,
                        at = now
                    });

                var settlementId = (int)_db.NextId(connection);

                // The owner's own sentence: "a counting mistake is a written note in shift_notes and
                // moves nothing at all". 030's `shift_discrepancies` forbids a zero difference by
                // CHECK, which is exactly why 050 created `shift_notes` - so the recount that found
                // the money after all still leaves a trace nobody can later deny.
                if (cleanKind == "count")
                {
                    _db.Execute(connection, @"
INSERT INTO shift_notes(shift_id, stage, expected_paisa, counted_paisa, note, user_id, user_name, created_at)
VALUES(@shiftId, 'online', @expected, @counted, @note, @userId, @userName, @at);",
                        new
                        {
                            shiftId = shift.Id,
                            expected,
                            counted = countedPaisa,
                            note = (cleanTag.Length == 0 ? cleanSide : cleanTag) + ": " + cleanReason,
                            userId = reader.Id,
                            userName = reader.Name,
                            at = now
                        });
                }

                _audit.Record(connection, reader, Modules.Cash, "shift_difference_settle",
                    "shift_difference_settlements", settlementId.ToString(CultureInfo.InvariantCulture),
                    oldValue: string.Empty,
                    newValue: cleanSide + (cleanTag.Length == 0 ? string.Empty : " " + cleanTag) + " "
                              + cleanKind + " " + Money.Format(difference)
                              + (cleanKind == "real"
                                  ? " (book " + Money.Format(expected) + ", counted " + Money.Format(countedPaisa)
                                    + (movedPaisa == 0 ? string.Empty : ", applied " + Money.Format(movedPaisa))
                                    + ")"
                                  : " (nothing moved)")
                              + " (limit " + (settlingFreely ? "owner" : Money.Format(limit)) + ")",
                    details: cleanReason);

                var saved = new ShiftDifferenceSettlement
                {
                    Id = settlementId,
                    ShiftId = shift.Id,
                    Stage = cleanStage,
                    Side = cleanSide,
                    Kind = cleanKind,
                    Tag = cleanTag,
                    ExpectedPaisa = expected,
                    CountedPaisa = countedPaisa,
                    DifferencePaisa = difference,
                    LimitPaisa = limit,
                    Reason = cleanReason,
                    UserName = reader.Name,
                    CreatedAt = now
                };

                return ServiceResult<ShiftDifferenceSettlement>.Success(saved);
            });
        }
        catch (ValidationException exception) { return ServiceResult<ShiftDifferenceSettlement>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("A " + cleanSide + " difference could not be settled.", exception);
            return ServiceResult<ShiftDifferenceSettlement>.Fail(
                "The difference could not be settled. Nothing was written - refresh and check the shift before trying again.");
        }
    }

    /// <summary>
    /// The real cash settlements already applied to one shift (migration 055), as one number: a
    /// shortfall is negative, an overage positive, and no settlement is zero. Read in one place so
    /// the page, the settle and the close cannot each invent their own sum.
    /// </summary>
    private long CashSettledPaisa(Microsoft.Data.Sqlite.SqliteConnection connection, int shiftId)
    {
        if (shiftId <= 0)
        {
            return 0;
        }

        var value = _db.Scalar(connection,
            "SELECT IFNULL(cash_settled_paisa, 0) FROM shifts WHERE id = @id;", new { id = shiftId });

        return Convert.ToInt64(value ?? 0L, CultureInfo.InvariantCulture);
    }

    private long CashSettledPaisaThrough(
        Microsoft.Data.Sqlite.SqliteConnection connection, int shiftId, string through)
    {
        if (shiftId <= 0) return 0;
        var value = _db.Scalar(connection, @"
SELECT IFNULL(SUM(difference_paisa), 0)
FROM shift_difference_settlements
WHERE shift_id = @shiftId AND side = 'cash' AND kind = 'real' AND created_at <= @through;",
            new { shiftId, through });
        return Convert.ToInt64(value ?? 0L, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The drawer's figures over a window, without writing them onto a shift object - the settle needs
    /// the expected figure and the already-settled adjustment in one read, inside its transaction.
    /// </summary>
    private long ReadDrawerExpected(
        Microsoft.Data.Sqlite.SqliteConnection connection, ShiftMoney shift, string from, string to)
    {
        var copy = new ShiftMoney
        {
            Id = shift.Id,
            OpeningFloatPaisa = shift.OpeningFloatPaisa,
            OpenedFromShiftId = shift.OpenedFromShiftId,
            OpenedAt = shift.OpenedAt
        };

        FillDrawer(connection, copy, from, to);

        // FillDrawer has already folded the settled cash adjustment into ExpectedPaisa, so the
        // figure returned here is the same one the page shows and the close compares against.
        return copy.ExpectedPaisa;
    }

    /// <summary>
    /// The settlement already made on one half of one shift, or null. Migration 055 added the `tag`
    /// column, so this can tell "Easypaisa was settled" from "JazzCash was settled" - a distinction
    /// the first version could not make, and the owner's rule that each wallet is counted on its own
    /// makes it necessary.
    /// </summary>
    private ShiftDifferenceSettlement? SettledOn(
        Microsoft.Data.Sqlite.SqliteConnection connection, int shiftId, string side, string tag) =>
        _db.QuerySingle<ShiftDifferenceSettlement>(connection, @"
SELECT s.id AS id, s.shift_id AS shiftId, s.stage AS stage, s.side AS side, s.kind AS kind,
       IFNULL(s.tag, '') AS tag, s.expected_paisa AS expectedPaisa, s.counted_paisa AS countedPaisa,
       s.difference_paisa AS differencePaisa, s.limit_paisa AS limitPaisa, s.reason AS reason,
       IFNULL(s.user_name, '') AS userName, s.created_at AS createdAt
FROM shift_difference_settlements s
WHERE s.shift_id = @shiftId AND s.side = @side AND IFNULL(s.tag, '') = @tag
ORDER BY s.id DESC
LIMIT 1;", new { shiftId, side, tag });

    public ServiceResult<ShiftMoney> Close(User user, long actualPaisa, string? note)
    {
        if (actualPaisa < 0)
        {
            return ServiceResult<ShiftMoney>.Fail("The counted cash cannot be negative.");
        }

        try
        {
            return _db.Tx(connection =>
            {
                var reader = RequireCash(connection, user);
                var shift = ReadOpen(connection);

                if (shift is null)
                {
                    return ServiceResult<ShiftMoney>.Fail("There is no open shift to close.");
                }

                // The person who opened the drawer closes it, or somebody senior does it for him.
                if (shift.UserId != reader.Id && !reader.CanManage)
                {
                    return ServiceResult<ShiftMoney>.Fail(
                        "Only the person who opened this shift, or the owner or a manager, can close it.");
                }

                var closedAt = Clock.Now();
                FillDrawer(connection, shift, shift.OpenedAt, closedAt);

                shift.ActualPaisa = actualPaisa;
                shift.DifferencePaisa = actualPaisa - shift.ExpectedPaisa;
                shift.Status = "closed";

                var cleanNote = string.IsNullOrWhiteSpace(note) ? null : note!.Trim();

                if (shift.DifferencePaisa != 0 && !HasDifferenceReason(cleanNote))
                {
                    return ServiceResult<ShiftMoney>.Fail(
                        $"The drawer is {shift.DifferenceLabel}. Write the reason before closing the shift; " +
                        "even a Rs 1 difference needs one.");
                }

                _db.Execute(connection, @"
UPDATE shifts
SET closed_at = @closedAt, expected_paisa = @expected, actual_paisa = @actual,
    difference_paisa = @difference, status = 'closed', note = IFNULL(@note, note)
WHERE id = @id;",
                    new
                    {
                        closedAt,
                        expected = shift.ExpectedPaisa,
                        actual = actualPaisa,
                        difference = shift.DifferencePaisa,
                        note = cleanNote,
                        id = shift.Id
                    });

                _audit.RecordChange(connection, reader, "Cash", "shift_close", "shifts", shift.Id.ToString(),
                    new { Status = "open" },
                    new
                    {
                        Status = "closed",
                        Expected = shift.ExpectedPaisa,
                        Actual = actualPaisa,
                        Difference = shift.DifferencePaisa
                    },
                    cleanNote);

                // Portion 14: the closing difference gets its own contract row (migration 030), next to
                // the audit line. An exact count leaves no row.
                if (shift.DifferencePaisa != 0)
                {
                    RecordDiscrepancy(connection, shift.Id, "closing", shift.ExpectedPaisa, actualPaisa,
                        shift.DifferencePaisa.Value, cleanNote ?? string.Empty, closedAt);
                }

                return ServiceResult<ShiftMoney>.Success(shift);
            });
        }
        catch (ValidationException exception) { return ServiceResult<ShiftMoney>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The shift could not be closed.", exception);
            return ServiceResult<ShiftMoney>.Fail("The shift could not be closed.");
        }
    }

    /// <summary>
    /// Hands the drawer from one person to the next (Spec 14.4 / 18.2, F-55). One transaction does
    /// three things that must never be separated: it counts and closes the first shift, it writes
    /// who gave it to whom, and it opens the next shift **with the counted money as its float**.
    ///
    /// Why the counted number and not the expected one: the next person did not cause the
    /// difference and must not be asked to explain it. The shortfall (or the extra) is booked
    /// against the shift that produced it, and the new shift starts clean with what is actually in
    /// the drawer. If this used the expected figure instead, every handover would hide a gap and
    /// the day's total would drift by it for ever.
    ///
    /// The new person must be on the staff list, active, and allowed to work the till - handing a
    /// drawer to somebody who cannot open it leaves the money in nobody's name.
    /// </summary>
    public ServiceResult<ShiftHandover> Handover(
        User user, User next, long countedPaisa, string? note, string receiverSecret)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(next);

        if (_auth is null)
        {
            // Never fall back to the old drop-down-is-proof behaviour. A caller that cannot prove
            // the receiver is a wiring mistake, and it must fail loudly instead of moving money.
            return ServiceResult<ShiftHandover>.Fail(
                "The drawer cannot be handed over because the password check is not connected. Nothing was changed.");
        }

        // The three refusals that need no database read and have their own words come first. The
        // Windows run found why: the preview's own guard answers "sign in with an active account"
        // for a switched-off person, which is true but not what the shop is told, and it buried the
        // sentence that names the real reason. A precise refusal must never be hidden behind a
        // generic one.
        if (next.Id == user.Id)
        {
            return ServiceResult<ShiftHandover>.Fail(
                "That is the same person. Choose who is taking the drawer.");
        }

        if (!next.Active)
        {
            return ServiceResult<ShiftHandover>.Fail(next.Name + " is switched off and cannot take the drawer.");
        }

        if (countedPaisa < 0)
        {
            return ServiceResult<ShiftHandover>.Fail("The counted cash cannot be negative.");
        }

        // Roman point 1, in the owner's order: the numbers first, then the receiver's own password.
        // The snapshot below is exactly what the dialog showed (HandoverPreview uses this same
        // reader), so a refusal is written down against the money the person actually saw.
        var snapshot = ReadDrawerForHandover(user, next);

        if (!snapshot.Ok || snapshot.Value is null)
        {
            return ServiceResult<ShiftHandover>.Fail(
                snapshot.Error ?? "There is no open shift to hand over.");
        }

        var shiftAtPreview = snapshot.Value;

        var cleanNote = string.IsNullOrWhiteSpace(note) ? null : note!.Trim();

        // The open/close rule, checked here as well so a manager who lost the till permission is
        // refused BEFORE anybody is asked for a password.
        if (shiftAtPreview.UserId != user.Id)
        {
            var senior = CheckAccess(user);
            if (!senior.Ok || senior.Value != true)
            {
                return ServiceResult<ShiftHandover>.Fail(
                    "Only the person who opened this shift, or the owner or a manager, can hand it over.");
            }
        }

        if (string.IsNullOrWhiteSpace(receiverSecret))
        {
            RecordAcceptance(user, next, shiftAtPreview, countedPaisa, accepted: false,
                reason: "No password was typed.", audit: "handover_no_password");
            return ServiceResult<ShiftHandover>.Fail(
                next.Name.Trim() + " must type his own password or PIN before the drawer can be handed over.");
        }

        // A locked name is told to wait before a password is even asked for - and no witness row is
        // written for it, because nobody was asked anything (Windows run 47228079485: the locked
        // sixth attempt was adding a sixth row to five real ones).
        var lockSeconds = _auth.HandoverLockSeconds(next.Id);

        if (lockSeconds > 0)
        {
            return ServiceResult<ShiftHandover>.Fail(
                "Too many attempts. Try again in " + lockSeconds + " seconds.");
        }

        // Checked BEFORE any money moves: a wrong password must leave the drawer exactly as it was,
        // never close the shift and then refuse. The check opens its own connection (it is the
        // sign-in path), so it cannot live inside Database.Tx below; the transaction therefore
        // re-reads the receiver's hashes, so a password changed in the same second cannot slip a
        // proven name onto a different account.
        var proof = _auth.VerifyHandoverReceiver(next.Id, receiverSecret);

        if (!proof.Ok || proof.Value is null)
        {
            RecordAcceptance(user, next, shiftAtPreview, countedPaisa, accepted: false,
                reason: "Wrong password or PIN.", audit: "handover_wrong_password");
            return ServiceResult<ShiftHandover>.Fail(
                proof.Error ?? "The password or PIN is not correct.");
        }

        try
        {
            return _db.Tx(connection =>
            {
                var reader = RequireCash(connection, user);
                var recipient = RequireCashTarget(connection, next);
                var shift = ReadOpen(connection);

                // The proof is only good for the account whose hashes were read at that second.
                RequireProvenSecret(connection, proof.Value);

                if (shift is null)
                {
                    return ServiceResult<ShiftHandover>.Fail("There is no open shift to hand over.");
                }

                // The same rule as closing: the person who opened the drawer, or somebody senior.
                if (shift.UserId != reader.Id && !reader.CanManage)
                {
                    return ServiceResult<ShiftHandover>.Fail(
                        "Only the person who opened this shift, or the owner or a manager, can hand it over.");
                }

                var at = Clock.Now();
                FillDrawer(connection, shift, shift.OpenedAt, at);

                shift.ActualPaisa = countedPaisa;
                shift.DifferencePaisa = countedPaisa - shift.ExpectedPaisa;
                shift.Status = "closed";
                shift.HandedToName = recipient.Name.Trim();

                if (shift.DifferencePaisa != 0 && !HasDifferenceReason(cleanNote))
                {
                    return ServiceResult<ShiftHandover>.Fail(
                        $"The drawer is {shift.DifferenceLabel}. Write the reason before handing over; " +
                        "the next shift will still start with the actual counted cash.");
                }

                _db.Execute(connection, @"
UPDATE shifts
SET closed_at = @at, expected_paisa = @expected, actual_paisa = @actual,
    difference_paisa = @difference, status = 'closed', note = IFNULL(@note, note),
    handed_to_user_id = @nextId, handed_to_name = @nextName
WHERE id = @id;",
                    new
                    {
                        at,
                        expected = shift.ExpectedPaisa,
                        actual = countedPaisa,
                        difference = shift.DifferencePaisa,
                        note = cleanNote,
                        nextId = recipient.Id,
                        nextName = recipient.Name.Trim(),
                        id = shift.Id
                    });

                _db.Execute(connection, @"
INSERT INTO shifts(user_id, opened_at, opening_float_paisa, status, note, opened_from_shift_id)
VALUES(@userId, @at, @openingFloat, 'open', @note, @fromId);",
                    new
                    {
                        userId = recipient.Id,
                        at,
                        openingFloat = countedPaisa,
                        note = "Handover from " + reader.Name.Trim(),
                        fromId = shift.Id
                    });

                var nextShiftId = (int)_db.NextId(connection);

                _audit.RecordChange(connection, reader, "Cash", "shift_handover", "shifts", shift.Id.ToString(),
                    new { Status = "open" },
                    new
                    {
                        Status = "closed",
                        Expected = shift.ExpectedPaisa,
                        Actual = countedPaisa,
                        Difference = shift.DifferencePaisa,
                        GivenTo = recipient.Name.Trim(),
                        AcceptedBy = recipient.Name.Trim(),
                        Proof = "own password/PIN"
                    },
                    cleanNote);

                // Roman point 1: the ONE audit line for a yes, written inside the money transaction
                // and never in the password check, so a handover that rolls back leaves no line that
                // says somebody accepted a drawer that did not move.
                _audit.Record(connection, recipient, "Cash", "handover_accept", "shifts", shift.Id.ToString(),
                    newValue: Money.Format(countedPaisa) + " accepted by " + recipient.Name.Trim());

                _audit.Record(connection, reader, "Cash", "shift_open", "shifts", nextShiftId.ToString(),
                    newValue: Money.Format(countedPaisa) + " from drawer " + shift.Id);

                // Portion 14: the handed-over drawer's difference gets its own contract row, inside
                // the same transaction. The new shift starts with the counted cash, so it never
                // owes an opening row of its own. An exact count leaves no row.
                if (shift.DifferencePaisa != 0)
                {
                    RecordDiscrepancy(connection, shift.Id, "closing", shift.ExpectedPaisa, countedPaisa,
                        shift.DifferencePaisa.Value, cleanNote ?? string.Empty, at);
                }

                var closedShift = ReadShift(connection, shift.Id)
                    ?? throw new ValidationException("The recorded handover could not be read. Nothing was changed.");

                // The stored row keeps the expected/actual/difference, but the six lines that
                // explain *how* that expected figure was reached are not columns - they are read
                // from the history. The slip prints them, so the closed shift is filled again with
                // exactly the same rule it was closed with. Without this the slip would hand the
                // next person a piece of paper full of zeros.
                FillDrawer(connection, closedShift, closedShift.OpenedAt, at);

                var openedShift = ReadShift(connection, nextShiftId);

                if (openedShift is null)
                {
                    throw new ValidationException("The next shift could not be opened. Nothing was changed.");
                }

                FillDrawer(connection, openedShift, openedShift.OpenedAt, at);

                // Roman point 1: the acceptance is written in the same transaction as the money,
                // with the seven lines the receiver was shown. A witness statement that could fail
                // on its own would let a drawer change hands with no record of consent.
                WriteAcceptance(connection, reader, recipient, closedShift, nextShiftId, countedPaisa,
                    accepted: true, reason: cleanNote, at);

                return ServiceResult<ShiftHandover>.Success(new ShiftHandover
                {
                    From = closedShift,
                    To = openedShift,
                    GivenBy = reader.Name.Trim(),
                    GivenTo = recipient.Name.Trim(),
                    GivenAt = at
                });
            });
        }
        catch (ValidationException exception) { return ServiceResult<ShiftHandover>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The shift could not be handed over.", exception);
            return ServiceResult<ShiftHandover>.Fail("The shift could not be handed over. Nothing was changed.");
        }
    }

    /// <summary>
    /// Roman point 1, second half (owner's answer 4A, D-147/D-148): the next person takes over a
    /// drawer that was **left open** - and only such a drawer.
    ///
    /// One transaction does four things that must never be separated:
    ///   1. the old drawer is counted and closed with **the exact arithmetic <see cref="Close"/>
    ///      uses** (the same <see cref="FillDrawer"/> call, the same difference rule, the same reason
    ///      demand, the same discrepancy row) - the difference stays on the shift that produced it;
    ///   2. the new person's own drawer is opened with **what he counted** as its float, never with
    ///      the expected figure, so he is not asked to explain somebody else's money;
    ///   3. the leave record gets its three takeover columns (**added**, never rewritten);
    ///   4. one audit line names who took over whose drawer, at what count, and which evidence row
    ///      justified it.
    ///
    /// The gate that keeps an owner password out of this model and keeps a drawer from being
    /// snatched: **no leave record, no takeover.** A drawer that was never walked away from can only
    /// be closed by the person who opened it, or by the owner/manager through <see cref="Close"/> -
    /// exactly as before. This method never accepts a password, because it never needs one.
    /// </summary>
    public ServiceResult<ShiftTakeover> TakeOver(User user, long countedPaisa, string? note)
    {
        if (countedPaisa < 0)
        {
            return ServiceResult<ShiftTakeover>.Fail("The counted cash cannot be negative.");
        }

        try
        {
            return _db.Tx(connection =>
            {
                var reader = RequireCash(connection, user);
                var shift = ReadOpen(connection);

                if (shift is null)
                {
                    return ServiceResult<ShiftTakeover>.Fail("There is no open drawer to take over.");
                }

                // Answer 3A: the old person's drawer is his own. The person standing here is the new
                // one - taking over your own drawer is a plain close, and saying so is clearer than
                // opening a second drawer under the same name.
                if (shift.UserId == reader.Id)
                {
                    return ServiceResult<ShiftTakeover>.Fail(
                        "This drawer is yours. Count it and close it on the Shift (galla) page.");
                }

                var leave = ReadLiveLeave(connection, shift.Id);

                if (leave is null)
                {
                    return ServiceResult<ShiftTakeover>.Fail(
                        "This drawer was not left open - " + shift.OpenedBy.Trim() +
                        " is still responsible for it. Only the person who opened it, or the owner or a " +
                        "manager, can close it.");
                }

                var at = Clock.Now();
                FillDrawer(connection, shift, shift.OpenedAt, at);

                shift.ActualPaisa = countedPaisa;
                shift.DifferencePaisa = countedPaisa - shift.ExpectedPaisa;
                shift.Status = "closed";

                var cleanNote = string.IsNullOrWhiteSpace(note) ? null : note!.Trim();

                // The same sentence Close uses, so the two doors cannot ask for different proof.
                if (shift.DifferencePaisa != 0 && !HasDifferenceReason(cleanNote))
                {
                    return ServiceResult<ShiftTakeover>.Fail(
                        $"The drawer is {shift.DifferenceLabel}. Write the reason before taking it over; " +
                        "even a Rs 1 difference needs one.");
                }

                _db.Execute(connection, @"
UPDATE shifts
SET closed_at = @closedAt, expected_paisa = @expected, actual_paisa = @actual,
    difference_paisa = @difference, status = 'closed', note = IFNULL(@note, note)
WHERE id = @id;",
                    new
                    {
                        closedAt = at,
                        expected = shift.ExpectedPaisa,
                        actual = countedPaisa,
                        difference = shift.DifferencePaisa,
                        note = cleanNote,
                        id = shift.Id
                    });

                _audit.RecordChange(connection, reader, "Cash", "shift_close", "shifts", shift.Id.ToString(),
                    new { Status = "open" },
                    new
                    {
                        Status = "closed",
                        Expected = shift.ExpectedPaisa,
                        Actual = countedPaisa,
                        Difference = shift.DifferencePaisa
                    },
                    cleanNote);

                if (shift.DifferencePaisa != 0)
                {
                    RecordDiscrepancy(connection, shift.Id, "closing", shift.ExpectedPaisa, countedPaisa,
                        shift.DifferencePaisa.Value, cleanNote ?? string.Empty, at);
                }

                // The new drawer starts from the counted money (the handover rule): the person who
                // counts the drawer is not the person who has to explain the gap that was there
                // before he arrived.
                _db.Execute(connection, @"
INSERT INTO shifts(user_id, opened_at, opening_float_paisa, status, note, opened_from_shift_id)
VALUES(@userId, @at, @openingFloat, 'open', @note, @fromId);",
                    new
                    {
                        userId = reader.Id,
                        at,
                        openingFloat = countedPaisa,
                        note = "Taken over from " + shift.OpenedBy.Trim(),
                        fromId = shift.Id
                    });

                var nextShiftId = (int)_db.NextId(connection);

                // Evidence is ADDED to, never rewritten: the same row the leaver produced now says
                // who dealt with his drawer, when, and at what count.
                _db.Execute(connection, @"
UPDATE shift_leave_records
SET taken_over_at = @at, taken_over_by = @by, taken_over_by_name = @byName, taken_over_paisa = @counted
WHERE id = @id;",
                    new
                    {
                        at,
                        by = reader.Id,
                        byName = reader.Name.Trim(),
                        counted = countedPaisa,
                        id = leave.Id
                    });

                _audit.Record(connection, reader, "Cash", "shift_takeover", "shifts",
                    shift.Id.ToString(),
                    oldValue: "left open: " + leave.SummaryLabel,
                    newValue: Money.Format(countedPaisa) + " counted; " +
                              ShiftWords.Difference(shift.DifferencePaisa) + "; new drawer " + nextShiftId,
                    details: leave.DoorLabel + "; how: " + leave.HowLabel +
                             (cleanNote is null ? string.Empty : "; reason: " + cleanNote));

                _audit.Record(connection, reader, "Cash", "shift_open", "shifts", nextShiftId.ToString(),
                    newValue: Money.Format(countedPaisa) + " from drawer " + shift.Id);

                var closedShift = ReadShift(connection, shift.Id)
                    ?? throw new ValidationException("The recorded takeover could not be read. Nothing was changed.");

                FillDrawer(connection, closedShift, closedShift.OpenedAt, at);

                var openedShift = ReadShift(connection, nextShiftId)
                    ?? throw new ValidationException("The next drawer could not be opened. Nothing was changed.");

                FillDrawer(connection, openedShift, openedShift.OpenedAt, at);

                return ServiceResult<ShiftTakeover>.Success(new ShiftTakeover
                {
                    From = closedShift,
                    To = openedShift,
                    TakenBy = reader.Name.Trim(),
                    TakenAt = at,
                    Evidence = leave
                });
            });
        }
        catch (ValidationException exception) { return ServiceResult<ShiftTakeover>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The drawer could not be taken over.", exception);
            return ServiceResult<ShiftTakeover>.Fail(
                "The drawer could not be taken over. Nothing was changed.");
        }
    }

    /// <summary>
    /// What the warning box shows about the **caller's own** open drawer (owner's answer 1A), and
    /// what the takeover box shows about a drawer that was left open.
    ///
    /// Deliberately needs **no Cash permission**: every signed-in person must see the warning about
    /// his own drawer - a permission that hid it would let the one person who has to be warned skip
    /// the box. Reading is not working the drawer; every write still goes through
    /// <see cref="Close"/> or <see cref="TakeOver"/>, which do require Cash.
    ///
    /// "Own" is the point: a person who never opened a drawer sees nothing, and a person whose own
    /// drawer is open is never shown somebody else's number.
    /// </summary>
    public ServiceResult<ShiftLeaveView> PendingLeave(User? user)
    {
        if (user is null || !user.Active || user.Id <= 0)
        {
            return ServiceResult<ShiftLeaveView>.Fail("Sign in with an active account to work the drawer.");
        }

        try
        {
            using var connection = _db.Open();
            var shift = ReadOpen(connection);

            // No drawer open, or the drawer is somebody else's: nothing to warn THIS person about.
            // (His leave of another person's drawer cannot exist: he never pressed that door.)
            if (shift is null || shift.UserId != user.Id)
            {
                return ServiceResult<ShiftLeaveView>.Success(new ShiftLeaveView());
            }

            FillDrawer(connection, shift, shift.OpenedAt, Clock.Now());

            var live = ReadLiveLeave(connection, shift.Id);

            return ServiceResult<ShiftLeaveView>.Success(new ShiftLeaveView
            {
                Open = shift,
                LiveEvidence = live,
                OwnerName = shift.OpenedBy.Trim(),
                IsMine = true
            });
        }
        catch (Exception exception)
        {
            // The box is a warning, not a lock (answer 1A): a drawer that cannot be read leaves the
            // person free to go, and the sign-in note still tells the next person to look.
            _log.Error("The open drawer could not be read for the leave warning.", exception);
            return ServiceResult<ShiftLeaveView>.Fail(
                "The open drawer could not be read. The drawer's state is not confirmed.");
        }
    }

    /// <summary>
    /// The open drawer as **anybody** may see it, with its owner's name (risk 2, answer 7A). Two
    /// callers need exactly this and nothing more: the sign-in window's close (nobody is signed in, so
    /// the box cannot be "yours" - it names the drawer's owner) and the counter's blocked message (a
    /// drawer left open by somebody else is not this person's, and the sentence must say whose it is).
    /// Returns null when no drawer is open.
    ///
    /// This is the one caller that sees somebody else's drawer in the warning, and that is on purpose:
    /// the only other way out of the app is this window, and leaving a drawer open from here must be
    /// written down like every other door. Nobody may CLOSE the drawer from here - there is no signed
    /// in person to count it (answer 2A) - so the box shows only "leave anyway".
    /// </summary>
    public ShiftLeaveView? OpenDrawerForAnyone()
    {
        try
        {
            using var connection = _db.Open();
            var shift = ReadOpen(connection);

            if (shift is null)
            {
                return null;
            }

            FillDrawer(connection, shift, shift.OpenedAt, Clock.Now());

            return new ShiftLeaveView
            {
                Open = shift,
                LiveEvidence = ReadLiveLeave(connection, shift.Id),
                OwnerName = shift.OpenedBy.Trim(),
                IsMine = false
            };
        }
        catch (Exception exception)
        {
            // Same rule as PendingLeave: the warning must never be the thing that traps a person.
            _log.Error("The open drawer could not be read for the sign-in window warning.", exception);
            return null;
        }
    }

    /// <summary>
    /// Every live leave record - the bell's alert and the Shift page banner read this (owner's
    /// answer 6A: the alert stays until a person deals with it, never on a timer).
    /// Owners and managers only, because the alert is theirs.
    /// </summary>
    public ServiceResult<List<ShiftLeaveRecord>> LiveLeaves(User? user)
    {
        if (user is null || !user.Active || user.Id <= 0 || !user.CanManage)
        {
            return ServiceResult<List<ShiftLeaveRecord>>.Fail(
                "Only the owner or a manager sees the drawers people walked away from.");
        }

        try
        {
            using var connection = _db.Open();

            return ServiceResult<List<ShiftLeaveRecord>>.Success(_db.Query<ShiftLeaveRecord>(connection, @"
SELECT l.id AS id, l.left_at AS leftAt, l.shift_id AS shiftId, l.user_id AS userId,
       l.user_name AS userName, l.expected_paisa AS expectedPaisa, l.door AS door, l.how AS how,
       l.warning_shown AS warningShown, l.taken_over_at AS takenOverAt,
       l.taken_over_by AS takenOverBy, l.taken_over_by_name AS takenOverByName,
       l.taken_over_paisa AS takenOverPaisa
FROM shift_leave_records l
JOIN shifts s ON s.id = l.shift_id AND s.status = 'open'
WHERE l.taken_over_at IS NULL
ORDER BY l.left_at DESC, l.id DESC;").ToList());
        }
        catch (Exception exception)
        {
            _log.Error("The drawers left open could not be read.", exception);
            return ServiceResult<List<ShiftLeaveRecord>>.Fail(
                "The drawers left open could not be read.");
        }
    }

    /// <summary>
    /// Whether a drawer that was walked away from is still open, for the counter and the Shift page
    /// (owner's answer 4A: no bill on a drawer somebody else walked away from). Reads on one
    /// connection and never throws: callers that must not stop the shop read the failure as "none".
    /// </summary>
    public ShiftLeaveRecord? LiveLeaveForOpenDrawer(Microsoft.Data.Sqlite.SqliteConnection connection)
    {
        var shift = ReadOpen(connection);
        return shift is null ? null : ReadLiveLeave(connection, shift.Id);
    }

    /// <summary>
    /// The open drawer, or null - on the caller's connection and inside its transaction. Exposed for
    /// <see cref="ShiftLeaveService"/> so the witness row and the Shift page read the SAME row through
    /// the SAME query; it is a reader and changes nothing. (The first CI run of the leave work failed
    /// to compile because the leave service called the private <c>ReadOpen</c> - a real gap the static
    /// gate cannot see, found by the compiler exactly as it should be.)
    /// </summary>
    public ShiftMoney? OpenDrawerFor(Microsoft.Data.Sqlite.SqliteConnection connection) => ReadOpen(connection);

    /// <summary>
    /// The expected money for an open drawer, rebuilt with the **same** <see cref="FillDrawer"/> rule
    /// the page and the close use, on the caller's connection and inside its transaction. Exposed for
    /// <see cref="ShiftLeaveService"/>, which must store the figure that was true at that second.
    /// This does not change the arithmetic; it only lets the witness row read it.
    /// </summary>
    public long ExpectedFor(Microsoft.Data.Sqlite.SqliteConnection connection, ShiftMoney shift)
    {
        FillDrawer(connection, shift, shift.OpenedAt, Clock.Now());
        return shift.ExpectedPaisa;
    }

    /// <summary>Expected drawer balance at a recorded timestamp, for an authorized read-only ledger walk.</summary>
    public long ExpectedForAt(Microsoft.Data.Sqlite.SqliteConnection connection, int shiftId, string through)
    {
        var shift = ReadShift(connection, shiftId);
        if (shift is null || string.CompareOrdinal(shift.OpenedAt, through) > 0) return 0;
        FillDrawer(connection, shift, shift.OpenedAt, through);
        return shift.ExpectedPaisa;
    }

    /// <summary>The live leave row for one drawer - the single reader every door shares.</summary>
    private ShiftLeaveRecord? ReadLiveLeave(Microsoft.Data.Sqlite.SqliteConnection connection, int shiftId) =>
        _db.QuerySingle<ShiftLeaveRecord>(connection, @"
SELECT l.id AS id, l.left_at AS leftAt, l.shift_id AS shiftId, l.user_id AS userId,
       l.user_name AS userName, l.expected_paisa AS expectedPaisa, l.door AS door, l.how AS how,
       l.warning_shown AS warningShown, l.taken_over_at AS takenOverAt,
       l.taken_over_by AS takenOverBy, l.taken_over_by_name AS takenOverByName,
       l.taken_over_paisa AS takenOverPaisa
FROM shift_leave_records l
WHERE l.shift_id = @shiftId AND l.taken_over_at IS NULL
ORDER BY l.id DESC
LIMIT 1;", new { shiftId });

    /// <summary>
    /// Roman point 1: the drawer as the receiving person must see it **before** typing anything.
    /// Same reader, same arithmetic and the same authorization as the handover itself, so the box on
    /// the screen and the money that later moves can never be two different stories. Read-only.
    /// </summary>
    public ServiceResult<ShiftMoney> HandoverPreview(User? user, User next)
    {
        ArgumentNullException.ThrowIfNull(next);

        if (user is null)
        {
            return ServiceResult<ShiftMoney>.Fail("Sign in with an active account to work the drawer.");
        }

        return ReadDrawerForHandover(user, next);
    }

    private ServiceResult<ShiftMoney> ReadDrawerForHandover(User user, User next)
    {
        try
        {
            using var connection = _db.Open();
            var reader = RequireCash(connection, user);
            RequireCashTarget(connection, next);
            var shift = ReadOpen(connection);

            if (shift is null)
            {
                return ServiceResult<ShiftMoney>.Fail("There is no open shift to hand over.");
            }

            if (shift.UserId != reader.Id && !reader.CanManage)
            {
                return ServiceResult<ShiftMoney>.Fail(
                    "Only the person who opened this shift, or the owner or a manager, can hand it over.");
            }

            FillDrawer(connection, shift, shift.OpenedAt, Clock.Now());
            return ServiceResult<ShiftMoney>.Success(shift);
        }
        catch (ValidationException exception)
        {
            return ServiceResult<ShiftMoney>.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("The drawer could not be read for a handover.", exception);
            return ServiceResult<ShiftMoney>.Fail(
                "The drawer could not be read. Refresh the page before handing it over.");
        }
    }

    /// <summary>
    /// Who counted the drawer, and how far each person's counts landed from what the bills said
    /// (F-56, Spec 7.2.7). Read-only: it opens no till and changes no row.
    ///
    /// **Why per person and not per day.** A single short count is noise - a note miscounted, a
    /// rupee that rolled under the tray. The same person short in three counts out of five is a
    /// pattern, and a daily report cannot show it because every day starts from zero. Adding one
    /// person's differences over a month is the only arithmetic that reveals it.
    ///
    /// **Who may ask.** Cash permission *and* a manager or the owner: this is the page that says
    /// somebody's drawer was short, and that is a conversation for the person who runs the shop.
    /// A cashier who may open the till still may not read his colleagues' differences.
    ///
    /// **Short and over stay apart** (the same rule as the books check, F-54): one net number would
    /// let a drawer that leaks cancel a drawer that hoards, and the shop would read "no problem".
    /// </summary>
    public ServiceResult<ShiftPersonReport> ByPerson(User? user, int days = 30)
    {
        if (days < 1 || days > 3650)
        {
            return ServiceResult<ShiftPersonReport>.Fail("Choose a window between 1 and 3650 days.");
        }

        try
        {
            using var connection = _db.Open();
            var reader = RequireCash(connection, user);
            if (!reader.CanManage)
                return ServiceResult<ShiftPersonReport>.Fail("Only the owner or a manager can see who was short on the drawer.");

            // A closed shift always has both numbers: Close() writes them in the same statement that
            // marks the row closed. The filter is belt-and-braces for a file written by something
            // else - a shift with no counted cash has no difference and must not be counted as zero.
            var people = _db.Query<ShiftPersonSummary>(connection, @"
SELECT s.user_id AS userId, IFNULL(u.name, '(removed)') AS name,
       COUNT(1) AS closedShifts,
       IFNULL(SUM(s.expected_paisa), 0) AS expectedPaisa,
       IFNULL(SUM(s.actual_paisa), 0) AS countedPaisa,
       IFNULL(SUM(s.actual_paisa - s.expected_paisa), 0) AS differencePaisa,
       SUM(CASE WHEN s.actual_paisa - s.expected_paisa < 0 THEN 1 ELSE 0 END) AS shortCount,
       SUM(CASE WHEN s.actual_paisa - s.expected_paisa > 0 THEN 1 ELSE 0 END) AS overCount,
       SUM(CASE WHEN s.actual_paisa = s.expected_paisa THEN 1 ELSE 0 END) AS exactCount,
       IFNULL(MIN(CASE WHEN s.actual_paisa < s.expected_paisa
                       THEN s.expected_paisa - s.actual_paisa END), 0) AS worstShortPaisa,
       IFNULL(MAX(CASE WHEN s.actual_paisa > s.expected_paisa
                       THEN s.actual_paisa - s.expected_paisa END), 0) AS worstOverPaisa
FROM shifts s
LEFT JOIN users u ON u.id = s.user_id
WHERE s.status = 'closed'
  AND s.actual_paisa IS NOT NULL
  AND s.expected_paisa IS NOT NULL
  AND IFNULL(s.closed_at, s.opened_at) >= datetime('now', 'localtime', @cut)
GROUP BY s.user_id, u.name
ORDER BY ABS(IFNULL(SUM(s.actual_paisa - s.expected_paisa), 0)) DESC, IFNULL(u.name, '') COLLATE NOCASE;",
                new { cut = "-" + days + " days" });

            // The shop's short and over are added up from the SHIFT ROWS, not from the people above.
            // Why: a person can be short in one count and over in another, and their row shows one
            // net number - which is right for "where does this person stand" and wrong for "how much
            // did the shop lose". Adding the nets would report a shop that was short Rs 500 once and
            // over Rs 200 once as simply "Rs 300 short", and both facts would be gone. The first
            // version of this method did exactly that, and a real SQLite file showed it in one run.
            var shop = _db.QuerySingle<ShopTotals>(connection, @"
SELECT COUNT(1) AS closedShifts,
       IFNULL(SUM(s.expected_paisa), 0) AS expectedPaisa,
       IFNULL(SUM(s.actual_paisa), 0) AS countedPaisa,
       IFNULL(SUM(CASE WHEN s.actual_paisa < s.expected_paisa
                       THEN s.expected_paisa - s.actual_paisa ELSE 0 END), 0) AS missingPaisa,
       IFNULL(SUM(CASE WHEN s.actual_paisa > s.expected_paisa
                       THEN s.actual_paisa - s.expected_paisa ELSE 0 END), 0) AS tooMuchPaisa
FROM shifts s
WHERE s.status = 'closed'
  AND s.actual_paisa IS NOT NULL
  AND s.expected_paisa IS NOT NULL
  AND IFNULL(s.closed_at, s.opened_at) >= datetime('now', 'localtime', @cut);",
                new { cut = "-" + days + " days" });

            var report = new ShiftPersonReport
            {
                Days = days,
                People = people,
                ClosedShifts = shop?.ClosedShifts ?? 0,
                ExpectedPaisa = shop?.ExpectedPaisa ?? 0,
                CountedPaisa = shop?.CountedPaisa ?? 0,
                MissingPaisa = shop?.MissingPaisa ?? 0,
                TooMuchPaisa = shop?.TooMuchPaisa ?? 0
            };

            return ServiceResult<ShiftPersonReport>.Success(report);
        }
        catch (ValidationException exception) { return ServiceResult<ShiftPersonReport>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The per-person shift report could not be read.", exception);
            return ServiceResult<ShiftPersonReport>.Fail("The shift report could not be read.");
        }
    }

    private List<ShiftDiscrepancy> ReadDiscrepancies(Microsoft.Data.Sqlite.SqliteConnection connection, int limit) =>
        _db.Query<ShiftDiscrepancy>(connection, @"
SELECT d.id AS id, d.shift_id AS shiftId, d.stage AS stage,
       d.expected_paisa AS expectedPaisa, d.counted_paisa AS countedPaisa,
       d.difference_paisa AS differencePaisa, d.reason AS reason,
       d.alerted_at AS alertedAt, d.created_at AS createdAt,
       IFNULL(u.name, '(removed)') AS openedBy, s.opened_at AS openedAt
FROM shift_discrepancies d
JOIN shifts s ON s.id = d.shift_id
LEFT JOIN users u ON u.id = s.user_id
ORDER BY d.id DESC
LIMIT @limit;", new { limit });

    private List<ShiftMoney> ReadHistory(Microsoft.Data.Sqlite.SqliteConnection connection, int limit) =>
        _db.Query<ShiftMoney>(connection, @"
SELECT s.id AS id, s.opened_at AS openedAt, IFNULL(u.name, '') AS openedBy,
       s.opening_float_paisa AS openingFloatPaisa, IFNULL(s.expected_paisa, 0) AS expectedPaisa,
       s.actual_paisa AS actualPaisa, s.difference_paisa AS differencePaisa,
       s.status AS status, s.note AS note, s.handed_to_name AS handedToName,
       s.opened_from_shift_id AS openedFromShiftId
FROM shifts s
LEFT JOIN users u ON u.id = s.user_id
ORDER BY s.id DESC
LIMIT @limit;", new { limit });

    // Same connection is essential inside Database.Tx: PermissionService.Can opens another
    // connection, while Database attaches its active transaction to commands. Do not turn that
    // cross-connection error into a role-default grant/refusal for a delegated Cash operator.
    private User RequireCash(Microsoft.Data.Sqlite.SqliteConnection connection, User? actor)
    {
        _db.Sessions.Require(actor);
        var current = RequireCashTarget(connection, actor);
        _db.Sessions.Carry(actor, current);
        return current;
    }

    private User RequireCashTarget(Microsoft.Data.Sqlite.SqliteConnection connection, User? actor)
    {
        if (actor is not { Active: true } || actor.Id <= 0)
            throw new ValidationException("Sign in with an active account to work the drawer.");
        var current = _db.QuerySingle<User>(connection,
            "SELECT id, name, role, active FROM users WHERE id = @id;", new { id = actor.Id });
        if (current is not { Active: true } || current.Kind != actor.Kind)
            throw new ValidationException("The account has changed. Sign in again before working the drawer.");
        if (current.IsOwner) return current;
        var grant = _db.QuerySingle<int?>(connection,
            "SELECT allowed FROM user_permissions WHERE user_id = @userId AND module_key = @module;",
            new { userId = current.Id, module = Modules.Cash });
        if (!(grant is int saved ? saved != 0 : PermissionService.RoleDefault(current.Kind, Modules.Cash)))
            throw new ValidationException("You do not have permission to work the drawer.");
        return current;
    }

    /// <summary>
    /// Roman point 1: the receiver's own password must still belong to the same stored hashes
    /// inside the money transaction. The answer checked before was read on another connection, so
    /// this compares the two hashes again - a password changed in between refuses the handover
    /// instead of putting one account's proof on another account's drawer.
    /// </summary>
    private void RequireProvenSecret(Microsoft.Data.Sqlite.SqliteConnection connection, HandoverProof proof)
    {
        var current = _db.QuerySingle<SecretRow>(connection,
            "SELECT password_hash AS passwordHash, pin_hash AS pinHash FROM users WHERE id = @id;",
            new { id = proof.User.Id });

        if (current is null
            || !string.Equals(AuthService.SecretStamp(current.PasswordHash, current.PinHash),
                              proof.Stamp, StringComparison.Ordinal))
        {
            throw new ValidationException(
                "The account or password changed while the drawer was being handed over. Sign in again.");
        }
    }

    /// <summary>
    /// The refusal side of the same rule. A refusal must be written down for the same reason the
    /// acceptance is: the shop asks later who was offered the drawer and said no. This is a separate
    /// short transaction and it never throws - a witness line that cannot be written must not turn
    /// a wrong password into a successful handover.
    /// </summary>
    private void RecordAcceptance(
        User giver, User next, ShiftMoney drawer, long countedPaisa, bool accepted, string? reason,
        string audit)
    {
        try
        {
            _db.Tx(connection =>
            {
                // A refusal never opened a drawer, so there is no next shift to point at. The
                // money stays exactly as it was offered: "what was this person shown when he said
                // no" is the whole point of keeping the row. Only `accepted`/`next_shift_id` say
                // that nothing moved.
                WriteAcceptance(connection, giver, next, drawer, null, countedPaisa,
                    accepted, reason, Clock.Now());

                // The black box line lives in the SAME transaction as the witness row, so a refusal
                // can never appear in one and vanish from the other. A failed handover writes
                // nothing at all unless this row is written.
                _audit.Record(connection, giver, "Cash", audit, "shifts", drawer.Id.ToString(),
                    oldValue: null, newValue: null,
                    details: next.Name.Trim() + " was offered the drawer and the answer was no: "
                             + (reason ?? string.Empty));

                return true;
            });
        }
        catch (Exception exception)
        {
            _log.Error("The refused handover could not be written down.", exception);
        }
    }

    /// <summary>
    /// Roman point 1: the receiver looked at the money and pressed «I do not accept». The service
    /// writes that down - the owner's rule is that a refusal must never silently vanish - and
    /// touches nothing else: no shift is closed, no drawer is opened, no password is asked for.
    ///
    /// This is deliberately a separate entry point from <see cref="Handover"/>: a refusal is not a
    /// failed handover, and it must be recordable even though no secret exists to check. The row
    /// carries the same offer snapshot the box showed (`accepted = 0`, `next_shift_id` NULL), so the
    /// shop can answer "who was offered this drawer and said no" months later.
    /// </summary>
    public ServiceResult<bool> DeclineHandover(User? user, User? next, string? reason)
    {
        ArgumentNullException.ThrowIfNull(next);

        if (user is null)
        {
            return ServiceResult<bool>.Fail("Sign in with an active account to work the drawer.");
        }

        if (next.Id == user.Id)
        {
            return ServiceResult<bool>.Fail("That is the same person.");
        }

        var snapshot = ReadDrawerForHandover(user, next);

        if (!snapshot.Ok || snapshot.Value is null)
        {
            return ServiceResult<bool>.Fail(
                snapshot.Error ?? "There is no open shift to hand over.");
        }

        // The giver's own count is not known here (nobody counted for a refusal), so the offer is
        // recorded at the figure the box itself printed as "Expected in the drawer" - the only
        // number both people saw.
        var clean = string.IsNullOrWhiteSpace(reason) ? "The receiver did not accept the drawer." : reason!.Trim();

        try
        {
            _db.Tx(connection =>
            {
                WriteAcceptance(connection, user, next, snapshot.Value, null,
                    snapshot.Value.ExpectedPaisa, false, clean, Clock.Now());

                // The same black box line as an acceptance, so "who was asked" is one search away
                // whether the answer was yes or no.
                _audit.RecordChange(connection, user, "Cash", "handover_refused", "shifts",
                    snapshot.Value.Id.ToString(), null, new { To = next.Name.Trim(), Refused = true }, clean);

                return true;
            });

            return ServiceResult<bool>.Success(true);
        }
        catch (ValidationException exception) { return ServiceResult<bool>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The refused handover could not be written down.", exception);
            return ServiceResult<bool>.Fail("The refusal could not be written down. Nothing was changed.");
        }
    }

    /// <summary>
    /// One INSERT, used by both sides, so an acceptance and a refusal can never disagree about
    /// which columns exist or what they mean. The money columns are the SAME on both sides - the
    /// offer as it stood on the screen. What tells them apart is `accepted` and `next_shift_id`:
    /// a refusal has no next shift because none was opened, not because no money was shown. Writing
    /// zeros on a refusal would also break 048's own rule (difference = counted - expected) and the
    /// row would be lost in the catch below - silently, which is the one thing the owner forbade.
    /// </summary>
    private void WriteAcceptance(
        Microsoft.Data.Sqlite.SqliteConnection connection, User giver, User recipient,
        ShiftMoney? drawer, int? nextShiftId, long countedPaisa, bool accepted, string? reason, string at)
    {
        var expected = drawer?.ExpectedPaisa ?? 0L;
        var counted = countedPaisa;
        var difference = counted - expected;

        _db.Execute(connection, @"
INSERT INTO shift_handover_acceptances(
    taken_at, from_user_id, from_name, to_user_id, to_name, accepted,
    opening_float_paisa, cash_sales_paisa, cash_collections_paisa, supplier_cash_in_paisa,
    supplier_cash_out_paisa, cash_refunds_paisa, expenses_paisa, drawings_paisa,
    expected_paisa, counted_paisa, difference_paisa, reason, opened_shift_id, next_shift_id)
VALUES(@at, @fromId, @fromName, @toId, @toName, @accepted,
    @float, @sales, @collections, @supplierIn, @supplierOut, @refunds, @expenses, @drawings,
    @expected, @counted, @difference, @reason, @shiftId, @nextShiftId);",
            new
            {
                at,
                fromId = giver.Id,
                fromName = (giver.Name ?? string.Empty).Trim(),
                toId = recipient.Id,
                toName = (recipient.Name ?? string.Empty).Trim(),
                accepted = accepted ? 1 : 0,
                @float = drawer?.OpeningFloatPaisa ?? 0L,
                sales = drawer?.CashSalesPaisa ?? 0L,
                collections = drawer?.CashCollectionsPaisa ?? 0L,
                supplierIn = drawer?.SupplierCashInPaisa ?? 0L,
                supplierOut = drawer?.SupplierCashOutPaisa ?? 0L,
                refunds = drawer?.CashRefundsPaisa ?? 0L,
                expenses = drawer?.ExpensesPaisa ?? 0L,
                drawings = drawer?.DrawingsPaisa ?? 0L,
                expected,
                counted,
                difference,
                reason = string.IsNullOrWhiteSpace(reason) ? null : reason!.Trim(),
                shiftId = drawer?.Id,
                nextShiftId
            });
    }

    /// <summary>The last answers for one person, newest first - for the Shift page and the tests.</summary>
    public ServiceResult<List<ShiftHandoverAcceptance>> AcceptanceHistory(User? user, int days = 30, int limit = 20)
    {
        if (days < 1 || days > 3650)
        {
            return ServiceResult<List<ShiftHandoverAcceptance>>.Fail("Choose a window between 1 and 3650 days.");
        }

        if (limit < 1 || limit > 200)
        {
            return ServiceResult<List<ShiftHandoverAcceptance>>.Fail("Choose between 1 and 200 rows.");
        }

        try
        {
            using var connection = _db.Open();
            var reader = RequireCash(connection, user);
            if (!reader.CanManage)
            {
                return ServiceResult<List<ShiftHandoverAcceptance>>.Fail(
                    "Only the owner or a manager can see who accepted the drawer.");
            }

            var rows = _db.Query<ShiftHandoverAcceptance>(connection, @"
SELECT taken_at AS takenAt, from_user_id AS fromUserId, from_name AS fromName,
       to_user_id AS toUserId, to_name AS toName, accepted AS accepted,
       opening_float_paisa AS openingFloatPaisa, cash_sales_paisa AS cashSalesPaisa,
       cash_collections_paisa AS cashCollectionsPaisa, supplier_cash_in_paisa AS supplierCashInPaisa,
       supplier_cash_out_paisa AS supplierCashOutPaisa, cash_refunds_paisa AS cashRefundsPaisa,
       expenses_paisa AS expensesPaisa, drawings_paisa AS drawingsPaisa,
       expected_paisa AS expectedPaisa, counted_paisa AS countedPaisa,
       difference_paisa AS differencePaisa, reason AS reason,
       opened_shift_id AS openedShiftId, next_shift_id AS nextShiftId
FROM shift_handover_acceptances
WHERE taken_at >= @from
ORDER BY id DESC
LIMIT @limit;", new { from = Clock.DateDaysAgo(days), limit });

            return ServiceResult<List<ShiftHandoverAcceptance>>.Success(rows);
        }
        catch (ValidationException exception)
        {
            return ServiceResult<List<ShiftHandoverAcceptance>>.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("The handover answers could not be read.", exception);
            return ServiceResult<List<ShiftHandoverAcceptance>>.Fail(
                "The handover answers could not be read. Refresh or sign in again.");
        }
    }

    /// <summary>Only the two hashes, for the "did the account change under us" compare.</summary>
    internal sealed class SecretRow
    {
        public string? PasswordHash { get; set; }

        public string? PinHash { get; set; }
    }

    private static bool HasDifferenceReason(string? note) =>
        !string.IsNullOrWhiteSpace(note) && note.Trim().Length >= 3;

    /// <summary>
    /// Portion 14: one row in the `shift_discrepancies` contract (migration 030). Called only when
    /// the difference is non-zero and a reason was already demanded, so the CHECKs cannot fail;
    /// `alerted_at` marks the moment the alert board can see it.
    /// </summary>
    private void RecordDiscrepancy(
        Microsoft.Data.Sqlite.SqliteConnection connection, int shiftId, string stage, long expectedPaisa,
        long countedPaisa, long differencePaisa, string reason, string at)
    {
        _db.Execute(connection, @"
INSERT INTO shift_discrepancies(shift_id, stage, expected_paisa, counted_paisa, difference_paisa,
                               reason, alerted_at)
VALUES(@shiftId, @stage, @expected, @counted, @difference, @reason, @at);",
            new
            {
                shiftId,
                stage,
                expected = expectedPaisa,
                counted = countedPaisa,
                difference = differencePaisa,
                reason,
                at
            });
    }

    private ShiftMoney? ReadLastCounted(Microsoft.Data.Sqlite.SqliteConnection connection) =>
        _db.QuerySingle<ShiftMoney>(connection, @"
SELECT s.id AS id, s.user_id AS userId, s.opened_at AS openedAt, IFNULL(u.name, '') AS openedBy,
       s.opening_float_paisa AS openingFloatPaisa, IFNULL(s.expected_paisa, 0) AS expectedPaisa,
       s.actual_paisa AS actualPaisa, s.difference_paisa AS differencePaisa,
       s.status AS status, s.note AS note, s.handed_to_name AS handedToName,
       s.opened_from_shift_id AS openedFromShiftId
FROM shifts s
LEFT JOIN users u ON u.id = s.user_id
WHERE s.status = 'closed' AND s.actual_paisa IS NOT NULL
ORDER BY s.id DESC
LIMIT 1;");

    private ShiftMoney? ReadOpen(Microsoft.Data.Sqlite.SqliteConnection connection) =>
        _db.QuerySingle<ShiftMoney>(connection, @"
SELECT s.id AS id, s.user_id AS userId, s.opened_at AS openedAt, IFNULL(u.name, '') AS openedBy,
       s.opening_float_paisa AS openingFloatPaisa, IFNULL(s.expected_paisa, 0) AS expectedPaisa,
       s.status AS status, s.note AS note, s.handed_to_name AS handedToName,
       s.opened_from_shift_id AS openedFromShiftId
FROM shifts s
LEFT JOIN users u ON u.id = s.user_id
WHERE s.status = 'open'
ORDER BY s.id DESC
LIMIT 1;");

    /// <summary>One shift by its number, open or closed - the handover reads both halves this way.</summary>
    private ShiftMoney? ReadShift(Microsoft.Data.Sqlite.SqliteConnection connection, int id) =>
        _db.QuerySingle<ShiftMoney>(connection, @"
SELECT s.id AS id, s.user_id AS userId, s.opened_at AS openedAt, IFNULL(u.name, '') AS openedBy,
       s.opening_float_paisa AS openingFloatPaisa, IFNULL(s.expected_paisa, 0) AS expectedPaisa,
       s.actual_paisa AS actualPaisa, s.difference_paisa AS differencePaisa,
       s.status AS status, s.note AS note, s.handed_to_name AS handedToName,
       s.opened_from_shift_id AS openedFromShiftId
FROM shifts s
LEFT JOIN users u ON u.id = s.user_id
WHERE s.id = @id;", new { id });

    /// <summary>
    /// Fills the six money lines from the history between two timestamps. Every line is its own
    /// sub-select so one empty table can never hide another line.
    ///
    /// **The boundary is decided by the row, not by the caller.** A shift that was opened by a
    /// handover does not count the second it was opened in: that second already belongs to the
    /// drawer the previous person counted. Every other shift counts its opening second, exactly as
    /// it always has. This is why the rule lives here instead of in a parameter - the same shift is
    /// read again when the page refreshes, when it is closed and when its slip is printed, and all
    /// four readings must agree.
    ///
    /// Why the closing side stays inclusive: a normal close has always counted `[opened, closed]`,
    /// and a handover must report the same number a plain close would for the same rows - otherwise
    /// the same drawer says 800 on one button and 500 on the other, and the owner trusts neither.
    /// So a bill stamped in the same second as the handover belongs to the **closing** shift. It
    /// can only belong to one of them, and giving it to the person whose counted cash was taken
    /// after it is the ordering that really happens: ring the bill, then count, then hand over.
    /// </summary>
    private void FillDrawer(
        Microsoft.Data.Sqlite.SqliteConnection connection,
        ShiftMoney shift,
        string from,
        string to)
    {
        var sql = @"
SELECT
  IFNULL((SELECT SUM(p.amount_paisa) FROM payments p
          WHERE p.method = 'cash' AND p.sale_id IS NOT NULL
            AND p.date >= @from AND p.date <= @to
            AND (p.shift_id = @shiftId OR p.shift_id IS NULL)), 0) AS cashSalesPaisa,
  IFNULL((SELECT SUM(p.amount_paisa) FROM payments p
          WHERE p.method = 'cash' AND p.sale_id IS NULL AND p.customer_id IS NOT NULL
            AND p.provisional_return_id IS NULL
            AND p.date >= @from AND p.date <= @to
            AND (p.shift_id = @shiftId OR p.shift_id IS NULL)), 0) AS cashCollectionsPaisa,
  IFNULL((SELECT SUM(p.amount_paisa) FROM payments p
          WHERE p.method = 'cash' AND p.supplier_id IS NOT NULL
            AND p.date >= @from AND p.date <= @to
            AND (p.shift_id = @shiftId OR p.shift_id IS NULL)), 0) AS supplierCashOutPaisa,
  IFNULL((SELECT SUM(r.cash_refund_paisa) FROM sale_returns r
          WHERE r.date >= @from AND r.date <= @to
            AND (r.shift_id = @shiftId OR r.shift_id IS NULL)), 0)
  + IFNULL((SELECT -SUM(p.amount_paisa) FROM payments p
            WHERE p.provisional_return_id IS NOT NULL AND p.amount_paisa < 0
              AND p.date >= @from AND p.date <= @to
              AND (p.shift_id = @shiftId OR p.shift_id IS NULL)), 0) AS cashRefundsPaisa,
  IFNULL((SELECT SUM(CASE WHEN sr.refund_method = 'split' THEN sr.cash_refund_paisa
                          WHEN sr.settled = 1 OR sr.refund_method = 'cash' THEN sr.total_paisa
                          ELSE 0 END) FROM supplier_returns sr
          WHERE sr.date >= @from AND sr.date <= @to
            AND (sr.shift_id = @shiftId OR sr.shift_id IS NULL)), 0) AS supplierCashInPaisa,
  -- F-32: money the shop spent (rent, tea, a repair) and cash the owner took both left the till.
  -- A GOODS drawing is deliberately absent: the medicine left the shelf, not the drawer.
  --
  -- Part 5, and this line was the lie: an expense paid from a wallet or a card never touched the
  -- drawer, so counting it here made the cashier look short by money that was never in the till.
  -- Old unlinked rows retain their date-window fallback. New rows use shift_id, while cash posted
  -- without an active drawer has shift_excluded=1 so it cannot leak into a later count at the same
  -- second the next shift opens.
  IFNULL((SELECT SUM(e.amount_paisa) FROM expenses e
          WHERE IFNULL(e.paid_method, 'cash') = 'cash' AND e.shift_excluded = 0
            AND e.date >= @from AND e.date <= @to
            AND (e.shift_id = @shiftId OR e.shift_id IS NULL)), 0) AS expensesPaisa,
  IFNULL((SELECT SUM(d.amount_paisa) FROM owner_drawings d
          WHERE d.type = 'cash' AND IFNULL(d.paid_method, 'cash') = 'cash' AND d.shift_excluded = 0
            AND d.date >= @from AND d.date <= @to
            AND (d.shift_id = @shiftId OR d.shift_id IS NULL)), 0) AS drawingsPaisa,
  IFNULL((SELECT SUM(m.drawer_effect_paisa) FROM cash_movements m
          WHERE m.shift_id = @shiftId AND m.created_at >= @from AND m.created_at <= @to), 0) AS cashMovementsPaisa;";

        if (shift.OpenedFromShiftId is not null)
        {
            sql = sql.Replace(">= @from", "> @from", StringComparison.Ordinal);
        }

        var drawer = _db.QuerySingle<ShiftMoney>(connection, sql, new { from, to, shiftId = shift.Id });

        shift.CashSalesPaisa = drawer?.CashSalesPaisa ?? 0;
        shift.CashCollectionsPaisa = drawer?.CashCollectionsPaisa ?? 0;
        shift.SupplierCashOutPaisa = drawer?.SupplierCashOutPaisa ?? 0;
        shift.CashRefundsPaisa = drawer?.CashRefundsPaisa ?? 0;
        shift.SupplierCashInPaisa = drawer?.SupplierCashInPaisa ?? 0;
        shift.ExpensesPaisa = drawer?.ExpensesPaisa ?? 0;
        shift.DrawingsPaisa = drawer?.DrawingsPaisa ?? 0;
        shift.CashMovementsPaisa = drawer?.CashMovementsPaisa ?? 0;

        shift.ExpectedPaisa = shift.OpeningFloatPaisa + shift.CashSalesPaisa + shift.CashCollectionsPaisa
                              + shift.SupplierCashInPaisa - shift.CashRefundsPaisa - shift.SupplierCashOutPaisa
                              - shift.ExpensesPaisa - shift.DrawingsPaisa + shift.CashMovementsPaisa;

        // Part 6b, and 051's own promise ("Part 6 reads it and writes the shift's balance"): a real
        // cash difference already settled is part of what the drawer now expects. The adjustment is
        // read here rather than passed in, because every one of the fourteen callers asks the same
        // question - "what should this drawer hold?" - and the answer must not depend on which one
        // asked. A counting mistake is zero by construction, so it changes nothing here.
        shift.CashSettledPaisa = CashSettledPaisaThrough(connection, shift.Id, to);
        shift.ExpectedPaisa += shift.CashSettledPaisa;

        FillWallets(connection, shift, from, to);
    }

    /// <summary>
    /// Part 6b (owner, points 8, 20 and 21): the online half of the shift, one line per wallet.
    ///
    /// The owner's rule was that cash and online are counted separately and have SEPARATE limits, so
    /// each wallet is its own answer here - Easypaisa never borrows JazzCash's limit, and neither
    /// borrows the drawer's. The figure is the MOVEMENT, not the balance: a wallet's balance is a
    /// lifetime total and money that sat there before the shift began is not this shift's money.
    ///
    /// The limit is read here so the page can show it beside each wallet, and the settle re-reads it
    /// inside its own transaction (a limit edited in between must never be bypassed by a stale page).
    /// </summary>
    private void FillWallets(Microsoft.Data.Sqlite.SqliteConnection connection, ShiftMoney shift, string from, string to)
    {
        var book = new OnlineLedgerService(_db, _audit, _log);
        var cashLimit = LimitPaisa("reconcile.cashLimit");
        var onlineLimit = LimitPaisa("reconcile.onlineLimit");
        var countFirstSecond = shift.OpenedFromShiftId is null;

        // What each wallet was ALREADY settled as this shift. The settle skips `settlement` rows when
        // it reads movement, so this is where the decision is re-attached for the page - otherwise a
        // settled wallet would look unsettled the moment the screen refreshed, and the same shortfall
        // could be settled twice.
        var settled = _db.Query<SettledTagRow>(connection, @"
SELECT IFNULL(tag, '') AS Tag, kind AS Kind, expected_paisa AS ExpectedPaisa, counted_paisa AS CountedPaisa,
       difference_paisa AS DifferencePaisa
FROM shift_difference_settlements
WHERE shift_id = @shiftId AND side = 'online' AND IFNULL(tag, '') <> ''
ORDER BY id DESC;", new { shiftId = shift.Id });

        shift.Wallets = book.Balances(connection)
            .Select(wallet =>
            {
                var answer = settled.FirstOrDefault(row => row.Tag == wallet.Tag);

                return new ShiftWallet
                {
                    Tag = wallet.Tag,
                    MovedPaisa = book.MovementPaisa(connection, wallet.Tag, from, to, countFirstSecond),
                    BalancePaisa = wallet.BalancePaisa,
                    LimitPaisa = onlineLimit,

                    // A settled wallet keeps the number the counter counted, and says which door it
                    // went through - so the page can say "settled as a counting mistake" instead of
                    // showing an empty Counted box that invites a second settle.
                    CountedPaisa = answer?.CountedPaisa,
                    SettledKind = answer?.Kind
                };
            })
            .ToList();

        // The drawer's own limit travels on the shift, so one page can show both halves without
        // asking Settings twice and getting two answers if it changed in between.
        shift.CashLimitPaisa = cashLimit;
    }



    /// <summary>
    /// A limit is stored in RUPEES (the unit the owner speaks) and compared in PAISA, exactly like
    /// every other limit in this program. A broken or missing value is zero, and zero means "a
    /// non-owner settles nothing" - absence of a setting must never read as permission.
    /// </summary>
    private long LimitPaisa(string key)
    {
        if (_settings is null)
        {
            return 0;
        }

        var rupees = _settings.GetDouble(key, 0);
        if (rupees <= 0)
        {
            return 0;
        }

        return Calc.Round(rupees * 100);
    }

    /// <summary>
    /// The shop's own totals over the window - one row, read straight from the shift rows.
    /// Named to match the SELECT aliases exactly: a column with no property is dropped silently.
    /// </summary>
    private sealed class ShopTotals
    {
        public int ClosedShifts { get; set; }

        public long ExpectedPaisa { get; set; }

        public long CountedPaisa { get; set; }

        public long MissingPaisa { get; set; }

        public long TooMuchPaisa { get; set; }
    }
}

/// <summary>
/// One wallet's settled answer, read back for the shift page (migration 055). Public on purpose:
/// Dapper builds rows from public types, and a nested private one is the kind of "works on my
/// machine" that only shows up three minutes into CI.
/// </summary>
public sealed class SettledTagRow
{
    public string Tag { get; set; } = string.Empty;

    public string Kind { get; set; } = string.Empty;

    public long ExpectedPaisa { get; set; }

    public long CountedPaisa { get; set; }

    public long DifferencePaisa { get; set; }
}
