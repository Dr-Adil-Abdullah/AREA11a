using Area11.Core.Data;
using Area11.Core.Models;
using Microsoft.Data.Sqlite;

namespace Area11.Core.Services;

/// <summary>
/// Strict transactional gate for physical-cash routes that require an active, taken-over shift.
/// Cash expenses, owner drawings and Doctor-bonus payouts are explicit exceptions: they use
/// CurrentOpenShiftId and mark unshifted rows excluded instead of refusing them.
/// </summary>
public static class CashShiftGuard
{
    /// <summary>Current shift for document provenance, excluding a drawer formally left open but not taken over.</summary>
    public static int? CurrentOpenShiftId(Database db, SqliteConnection connection) =>
        db.QuerySingle<int?>(connection, @"
SELECT s.id FROM shifts s
WHERE s.status = 'open'
  AND NOT EXISTS (SELECT 1 FROM shift_leave_records l WHERE l.shift_id = s.id AND l.taken_over_at IS NULL)
ORDER BY s.id DESC LIMIT 1;");

    public static int RequireOpenShift(Database db, SqliteConnection connection, string movementLabel = "cash")
    {
        var shift = db.QuerySingle<OpenShiftRow>(connection, @"
SELECT s.id AS id, IFNULL(u.name, 'another cashier') AS userName
FROM shifts s LEFT JOIN users u ON u.id = s.user_id
WHERE s.status = 'open' ORDER BY s.id DESC LIMIT 1;");
        if (shift is null)
            throw new ValidationException("No cash shift is open. Open the shift before recording this " + movementLabel + ".");

        var left = db.QuerySingle<string>(connection, @"
SELECT user_name FROM shift_leave_records
WHERE shift_id = @shiftId AND taken_over_at IS NULL
ORDER BY id DESC LIMIT 1;", new { shiftId = shift.Id });
        if (!string.IsNullOrWhiteSpace(left))
            throw new ValidationException("The drawer is still marked as left open by " + left.Trim()
                + ". Count and take it over on the Shift page before recording this " + movementLabel + ".");
        return shift.Id;
    }

    /// <summary>Cash is divided into two shifts by the receiver's count, never by wall-clock date.</summary>
    public static int RequireOpenShift(Database db, SqliteConnection connection, string movementLabel, long amountPaisa)
    {
        if (amountPaisa <= 0)
            throw new ValidationException("The amount must be more than zero.");
        return RequireOpenShift(db, connection, movementLabel);
    }

    private sealed class OpenShiftRow
    {
        public int Id { get; set; }
        public string UserName { get; set; } = string.Empty;
    }
}
