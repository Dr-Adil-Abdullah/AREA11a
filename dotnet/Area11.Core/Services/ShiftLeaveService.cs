using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Core.Services;

/// <summary>
/// Leaving the shop with your own drawer open (Roman point 1, owner's eight answers, all A -
/// D-147/D-148). The owner's rule in his own words: **"چلنے دو، مگر لکھ کر چلنے دو"** - let the shop
/// run, but let it run in writing.
///
/// The shop must never stop, so a person may always walk away. But the walk-away is **written**:
///
///   • <see cref="Record"/> writes the witness row (who, when, which drawer, the expected money, which
///     door, what he pressed) inside one transaction. **If the row cannot be written the exit is
///     refused** (his answer 7A): there is no leave without evidence, because a leave with no
///     evidence would let the next person take a drawer over with nothing to point at.
///   • The row is only ever ADDED to (the takeover columns). Nothing here deletes or rewrites a row;
///     history is not edited (owner's standing rule).
///
/// Why this is its own service and not part of <see cref="ShiftService"/>: three different windows
/// write it (the shell's sign-out, the app's close, the sign-in window's close) and none of them may
/// require the `cash` permission to do it - the warning is for everyone, and a cashier without the
/// till permission must still be able to sign out. Reading the drawer and writing the row need no
/// Drawer permission; every path that *moves money* still goes through <see cref="ShiftService"/>.
///
/// The clock, the names and the money are the shop's own: the expected figure is rebuilt by the same
/// <c>FillDrawer</c> rule the Shift page uses, inside the same transaction, so the box on the screen
/// and the stored row can only differ if new money moved while the box was open - and then the
/// stored row is the one that was true at that second.
public sealed class ShiftLeaveService
{
    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly ShiftService _shifts;
    private readonly LogService _log;

    public ShiftLeaveService(Database db, AuditService audit, ShiftService shifts, LogService log)
    {
        _db = db;
        _audit = audit;
        _shifts = shifts;
        _log = log;
    }

    /// <summary>
    /// Writes the witness row for leaving a drawer open, and returns it. Called by all three doors
    /// **before** the sign-out/close happens: a refused write must leave the person inside the app
    /// with the box still open on the screen.
    ///
    /// A drawer that is not the caller's own, or no open drawer at all, is not an error - it is the
    /// ordinary case and answers "nothing to record". The one real refusal is the database: no row,
    /// no exit.
    /// </summary>
    public ServiceResult<ShiftLeaveRecord> Record(User? user, string? door, string? how)
    {
        var cleanDoor = (door ?? string.Empty).Trim();
        var cleanHow = (how ?? string.Empty).Trim();

        if (!ShiftLeaveRecord.Doors.Contains(cleanDoor) || cleanDoor == ShiftLeaveRecord.DoorCrash)
        {
            return ServiceResult<ShiftLeaveRecord>.Fail(
                "That is not one of the ways out this record understands.");
        }

        if (cleanHow != ShiftLeaveRecord.HowAnyway && cleanHow != ShiftLeaveRecord.HowCross)
        {
            return ServiceResult<ShiftLeaveRecord>.Fail(
                "Only a deliberate press can be recorded as a leave.");
        }

        try
        {
            return _db.Tx(connection =>
            {
                var shift = _shifts.OpenDrawerFor(connection);

                if (shift is null)
                {
                    return ServiceResult<ShiftLeaveRecord>.Success(null!);
                }

                if (user is null || !user.Active || user.Id <= 0)
                {
                    // The sign-in window: nobody is signed in, so we cannot say who pressed. The row
                    // is written all the same (the drawer stays open and the next person needs the
                    // evidence), and it is stored against the drawer's owner - the person whose money
                    // is in the drawer. A name that is missing must not stop a leave.
                    return Write(connection, shift, null, shift.OpenedBy.Trim(), cleanDoor, cleanHow);
                }

                // Only your own drawer. Somebody else's open drawer is not yours to "leave": you
                // never opened it, and closing it is not your door either (owner's answer 2A).
                if (shift.UserId != user.Id)
                {
                    return ServiceResult<ShiftLeaveRecord>.Success(null!);
                }

                return Write(connection, shift, user.Id, user.Name.Trim(), cleanDoor, cleanHow);
            });
        }
        catch (ValidationException exception) { return ServiceResult<ShiftLeaveRecord>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The drawer's leave record could not be written; the exit was refused.", exception);
            return ServiceResult<ShiftLeaveRecord>.Fail(
                "The leave could not be written down, so you have not been let go. The shop keeps a " +
                "record of every open drawer - try again; if it keeps failing, check the database.");
        }
    }

    private ServiceResult<ShiftLeaveRecord> Write(
        Microsoft.Data.Sqlite.SqliteConnection connection, ShiftMoney shift, int? userId, string userName,
        string door, string how)
    {
        var existing = _db.QuerySingle<ShiftLeaveRecord>(connection, @"
SELECT l.id AS id, l.left_at AS leftAt, l.shift_id AS shiftId, l.user_id AS userId,
       l.user_name AS userName, l.expected_paisa AS expectedPaisa, l.door AS door, l.how AS how,
       l.warning_shown AS warningShown, l.taken_over_at AS takenOverAt,
       l.taken_over_by AS takenOverBy, l.taken_over_by_name AS takenOverByName,
       l.taken_over_paisa AS takenOverPaisa
FROM shift_leave_records l
WHERE l.shift_id = @shiftId AND l.taken_over_at IS NULL
ORDER BY l.id DESC LIMIT 1;", new { shiftId = shift.Id });

        if (existing is not null)
        {
            // Pressing "leave anyway" twice is one piece of evidence, not two. The second press gets
            // the first row back instead of a duplicate (the partial unique index would refuse it
            // anyway - this answers with a sentence rather than an SQL error).
            return ServiceResult<ShiftLeaveRecord>.Success(existing,
                "Your leave was already written down at " + existing.LeftLabel + ".");
        }

        var at = Clock.Now();
        var expected = _shifts.ExpectedFor(connection, shift);

        _db.Execute(connection, @"
INSERT INTO shift_leave_records(left_at, shift_id, user_id, user_name, expected_paisa, door, how,
                                warning_shown)
VALUES(@at, @shiftId, @userId, @userName, @expected, @door, @how, 1);",
            new
            {
                at,
                shiftId = shift.Id,
                userId,
                userName,
                expected,
                door,
                how
            });

        var id = (int)_db.NextId(connection);

        // The audit line is written in the same transaction. If either write fails, the whole thing
        // rolls back and the caller is told the leave was not recorded - no half-evidence.
        _audit.Record(connection, userId is int actorId ? new User { Id = actorId, Name = userName } : null,
            "Cash", "shift_leave", "shift_leave_records", id.ToString(),
            oldValue: "drawer #" + shift.Id + " open, " + Money.Format(expected) + " expected",
            newValue: "left via " + door + " (" + how + ")",
            details: "warning box shown; nobody counted the drawer");

        return ServiceResult<ShiftLeaveRecord>.Success(new ShiftLeaveRecord
        {
            Id = id,
            LeftAt = at,
            ShiftId = shift.Id,
            UserId = userId,
            UserName = userName,
            ExpectedPaisa = expected,
            Door = door,
            How = how,
            WarningShown = true
        });
    }

    /// <summary>
    /// The crash door (the spec's risk 2): a killed app, a power cut or a Windows shutdown passes no
    /// window, so no box can ask anything and no row is written - and with no row there is no
    /// takeover, which would lock the shop until the leaver returns.
    ///
    /// So at the **next sign-in**: if the open drawer belongs to somebody else and carries no live
    /// leave row, write it as <c>crash</c>/<c>not_stated</c>. This is not a claim that a button was
    /// pressed - the columns say exactly what is known ("no sign-out"), and the CHECK constraint in
    /// migration 049 allows that pair and nothing else. The lock (7A) is untouched: nobody was
    /// stopped from leaving, because nobody was here to try.
    ///
    /// Returns the row it wrote, or null when there was nothing to write. Never throws.
    /// </summary>
    public ShiftLeaveRecord? RecordIfCrashed(User? user)
    {
        if (user is null || !user.Active || user.Id <= 0)
        {
            return null;
        }

        try
        {
            return _db.Tx(connection =>
            {
                var shift = _shifts.OpenDrawerFor(connection);

                if (shift is null || shift.UserId == user.Id)
                {
                    return (ShiftLeaveRecord?)null;
                }

                if (_db.QuerySingle<ShiftLeaveRecord>(connection, @"
SELECT l.id AS id FROM shift_leave_records l
WHERE l.shift_id = @shiftId AND l.taken_over_at IS NULL LIMIT 1;", new { shiftId = shift.Id }) is not null)
                {
                    return null;
                }

                var at = Clock.Now();
                var expected = _shifts.ExpectedFor(connection, shift);

                _db.Execute(connection, @"
INSERT INTO shift_leave_records(left_at, shift_id, user_id, user_name, expected_paisa, door, how,
                                warning_shown)
VALUES(@at, @shiftId, @userId, @userName, @expected, 'crash', 'not_stated', 0);",
                    new
                    {
                        at,
                        shiftId = shift.Id,
                        userId = shift.UserId,
                        userName = shift.OpenedBy.Trim(),
                        expected
                    });

                var id = (int)_db.NextId(connection);

                _audit.Record(connection, null, "Cash", "shift_leave_crash", "shift_leave_records",
                    id.ToString(),
                    oldValue: "drawer #" + shift.Id + " open, " + Money.Format(expected) + " expected",
                    newValue: "no sign-out found at the next sign-in (" + user.Name.Trim() + ")",
                    details: "written automatically so the takeover door is not locked by a crash");

                return _db.QuerySingle<ShiftLeaveRecord>(connection, @"
SELECT l.id AS id, l.left_at AS leftAt, l.shift_id AS shiftId, l.user_id AS userId,
       l.user_name AS userName, l.expected_paisa AS expectedPaisa, l.door AS door, l.how AS how,
       l.warning_shown AS warningShown, l.taken_over_at AS takenOverAt,
       l.taken_over_by AS takenOverBy, l.taken_over_by_name AS takenOverByName,
       l.taken_over_paisa AS takenOverPaisa
FROM shift_leave_records l WHERE l.id = @id;", new { id });
            });
        }
        catch (Exception exception)
        {
            // Same rule as the sign-in note: a record that cannot be written must not stop a sign-in.
            _log.Error("A drawer left open with no sign-out could not be recorded.", exception);
            return null;
        }
    }
}
