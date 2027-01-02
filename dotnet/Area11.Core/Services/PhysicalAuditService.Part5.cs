using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Core.Services;

public sealed partial class PhysicalAuditService
{
    /// <summary>Detailed audit evidence: opening snapshot, live expectation, count and signed movements.</summary>
    public ServiceResult<PhysicalAuditReport> AuditReport(User? user, int? runId = null)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                ReadUser(connection, user);
                var run = runId.HasValue
                    ? LoadRun(connection, runId.Value)
                    : LoadRun(connection, _db.QuerySingle<int?>(connection,
                        "SELECT id FROM physical_audit_runs ORDER BY CASE WHEN status='open' THEN 0 ELSE 1 END,id DESC LIMIT 1;") ?? 0);
                if (run is null && runId.HasValue)
                    throw new ValidationException("That audit run no longer exists.");
                if (run is null)
                    return ServiceResult<PhysicalAuditReport>.Success(new PhysicalAuditReport());

                var movements = ReadPart5Movements(connection, run.Id);
                var items = ReadRunItems(connection, new[] { run.Id })
                    .Select(item => ToPart5ReportItem(item, movements)).ToList();
                var unassigned = _db.Query<UnassignedReportRow>(connection, @"
SELECT u.batch_id AS BatchId,u.product_id AS ProductId,u.product_name AS ProductName,u.batch_no AS BatchNo,
       p.base_unit AS Unit,u.snapshot_qty_base AS SnapshotQtyBase,u.expected_qty_base AS ExpectedQtyBase,
       u.counted_qty_base AS CountedQtyBase,u.counted_at AS CountedAt
FROM physical_audit_run_unassigned u JOIN products p ON p.id=u.product_id
WHERE u.run_id=@runId ORDER BY u.batch_id;", new { runId = run.Id });
                foreach (var row in unassigned)
                {
                    items.Add(new PhysicalAuditReportItem
                    {
                        LocationId = null, BinId = null, ProductId = row.ProductId, BatchId = row.BatchId,
                        ProductName = row.ProductName, BatchNo = row.BatchNo, Unit = row.Unit,
                        LocationLabel = "Unassigned", FullLabel = "Unassigned",
                        SnapshotQtyBase = row.SnapshotQtyBase, ExpectedQtyBase = row.ExpectedQtyBase,
                        CountedQtyBase = row.CountedQtyBase, CountedAt = row.CountedAt,
                        Movements = movements.Where(movement => movement.LocationId is null
                            && movement.BatchId == row.BatchId).ToList()
                    });
                }
                return ServiceResult<PhysicalAuditReport>.Success(new PhysicalAuditReport
                {
                    RunId = run.Id, RunCode = run.Code, RunDate = run.RunDate, Status = run.Status,
                    Items = items.OrderBy(item => item.BinId is null ? 1 : 0)
                        .ThenBy(item => item.FullLabel).ThenBy(item => item.BatchId).ToList()
                });
            });
        }
        catch (Exception exception)
        {
            return ReadFailure<PhysicalAuditReport>(_log, "The detailed audit report could not be read.", exception);
        }
    }

    private static PhysicalAuditReportItem ToPart5ReportItem(PhysicalAuditItem item,
        List<PhysicalAuditMovement> movements) => new()
    {
        LocationId = item.LocationId, BinId = item.BinId, ProductId = item.ProductId, BatchId = item.BatchId,
        ProductName = item.ProductName, BatchNo = item.BatchNo, Unit = item.Unit,
        LocationLabel = item.LocationLabel, FullLabel = item.FullLabel,
        SnapshotQtyBase = item.BookQtyBase, ExpectedQtyBase = item.ExpectedQtyBase,
        CountedQtyBase = item.CountedQtyBase, CountedAt = item.CountedAt,
        Movements = movements.Where(movement => movement.RunId == item.RunId
            && movement.LocationId == item.LocationId && movement.BatchId == item.BatchId).ToList()
    };

    private List<PhysicalAuditMovement> ReadPart5Movements(Microsoft.Data.Sqlite.SqliteConnection connection, int runId) =>
        _db.Query<PhysicalAuditMovement>(connection, @"
SELECT id,run_id AS RunId,location_id AS LocationId,bin_id AS BinId,cabinet_id AS CabinetId,
       product_id AS ProductId,batch_id AS BatchId,document_type AS DocumentType,
       document_id AS DocumentId,document_line_id AS DocumentLineId,document_code AS DocumentCode,
       movement_type AS MovementType,qty_base AS QtyBase,allocation_source AS AllocationSource,
       before_expected_qty_base AS BeforeExpectedQtyBase,after_expected_qty_base AS AfterExpectedQtyBase,
       counted_qty_base AS CountedQtyBase,after_count AS AfterCount,actor_name AS ActorName,created_at AS CreatedAt
FROM physical_audit_movements WHERE run_id=@runId ORDER BY id;", new { runId });

    private void AttachPart5Movements(Microsoft.Data.Sqlite.SqliteConnection connection,
        List<PhysicalAuditItem> items)
    {
        foreach (var runId in items.Select(item => item.RunId).Distinct())
        {
            var movements = ReadPart5Movements(connection, runId);
            foreach (var item in items.Where(item => item.RunId == runId))
            {
                item.Movements = movements.Where(movement => movement.LocationId == item.LocationId
                    && movement.BatchId == item.BatchId).ToList();
                if (item.CountedQtyBase is not null && item.ExpectedQtyBase is not null)
                    item.VarianceQtyBase = item.CountedQtyBase.Value - item.ExpectedQtyBase.Value;
            }
        }
    }

    private void DecoratePart5CurrentItems(Microsoft.Data.Sqlite.SqliteConnection connection,
        List<PhysicalAuditItem> items)
    {
        var runId = _db.QuerySingle<int?>(connection,
            "SELECT id FROM physical_audit_runs WHERE status='open' ORDER BY id DESC LIMIT 1;");
        if (runId is null || items.Count == 0) return;
        var expected = _db.Query<CurrentExpectedRow>(connection, @"
SELECT location_id AS LocationId,expected_qty_base AS ExpectedQtyBase
FROM physical_audit_run_items WHERE run_id=@runId;", new { runId = runId.Value });
        foreach (var item in items)
        {
            item.RunId = runId.Value;
            var row = expected.FirstOrDefault(candidate => candidate.LocationId == item.LocationId);
            if (row is not null)
            {
                item.ExpectedQtyBase = row.ExpectedQtyBase;
                if (item.CountedQtyBase is not null && row.ExpectedQtyBase is not null)
                    item.VarianceQtyBase = item.CountedQtyBase.Value - row.ExpectedQtyBase.Value;
            }
        }
        AttachPart5Movements(connection, items);
    }

    private sealed class CurrentExpectedRow
    {
        public int LocationId { get; set; }
        public double? ExpectedQtyBase { get; set; }
    }

    private sealed class UnassignedReportRow
    {
        public int BatchId { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string BatchNo { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public double SnapshotQtyBase { get; set; }
        public double ExpectedQtyBase { get; set; }
        public double? CountedQtyBase { get; set; }
        public string? CountedAt { get; set; }
    }
}
