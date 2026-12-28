using Area11.Core.Data;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;

namespace Area11.Core.Services;

/// <summary>Open-audit preflight for the owner-only manual-unassign workflow.</summary>
internal static class LocationCloseGuard
{
    public static void RequireNoOpenAuditForBin(Database db, SqliteConnection connection, int binId)
    {
        var run = db.QuerySingle<string>(connection, @"
SELECT r.code FROM physical_audit_run_bins rb
JOIN physical_audit_runs r ON r.id=rb.run_id
WHERE r.status='open' AND rb.bin_id=@binId LIMIT 1;", new { binId });
        if (run is not null)
            throw new ValidationException($"Audit {run} is open for this bin. Complete the audit before closing it or manually unassigning its stock.");
    }
}
