using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;

namespace Area11.Core.Services;

/// <summary>Owner-only, explicit preview/confirmation workflow for moving assigned stock to Unassigned.</summary>
public sealed class LocationManagementService
{
    private const double Tolerance = 0.0005d;
    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly LogService _log;

    public LocationManagementService(Database db, AuditService audit, LogService log)
    {
        _db = db;
        _audit = audit;
        _log = log;
    }

    public ServiceResult<ManualUnassignPreview> Preview(User? user, ManualUnassignInput? input)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                Owner(connection, user);
                var preview = ReadPreview(connection, input, requireConfirmation: false);
                return ServiceResult<ManualUnassignPreview>.Success(preview);
            });
        }
        catch (ValidationException exception) { return ServiceResult<ManualUnassignPreview>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The manual unassign preview could not be read.", exception);
            return ServiceResult<ManualUnassignPreview>.Fail("The manual unassign preview could not be loaded.");
        }
    }

    public ServiceResult Execute(User? user, ManualUnassignInput? input)
    {
        try
        {
            return _db.Tx<ServiceResult>(connection =>
            {
                var actor = Owner(connection, user);
                if (_db.QuerySingle<int?>(connection,
                        "SELECT id FROM physical_audit_runs WHERE status='open' ORDER BY id DESC LIMIT 1;") is not null)
                    throw new ValidationException(PhysicalAuditService.OpenAuditQuantityMessage);
                if (input?.Confirm != true)
                    throw new ValidationException("Preview the affected products, batches, bins and quantities, then explicitly confirm manual unassignment.");
                var preview = ReadPreview(connection, input, requireConfirmation: true);
                var stamp = Clock.Now();
                var beforeTotals = new Dictionary<int, double>();
                foreach (var line in preview.Lines)
                {
                    LocationCloseGuard.RequireNoOpenAuditForBin(_db, connection, line.BinId);
                    var batchTotal = _db.QuerySingle<double>(connection,
                        "SELECT qty_base FROM batches WHERE id=@id;", new { id = line.BatchId });
                    beforeTotals[line.BatchId] = batchTotal;
                    var changed = line.RemainingQtyBase <= Tolerance
                        ? _db.Execute(connection, @"
UPDATE physical_audit_locations SET active=0,updated_at=@at
WHERE id=@id AND active=1 AND assigned_qty_base=@before;",
                            new { at = stamp, id = line.LocationId, before = line.CurrentQtyBase })
                        : _db.Execute(connection, @"
UPDATE physical_audit_locations SET active=1,assigned_qty_base=@after,updated_at=@at
WHERE id=@id AND active=1 AND assigned_qty_base=@before;",
                            new { at = stamp, id = line.LocationId, after = line.RemainingQtyBase, before = line.CurrentQtyBase });
                    if (changed != 1)
                        throw new ValidationException(line.FullBinLabel + " changed before confirmation. Refresh the preview; no unassignment was committed.");
                    RecordHistory(connection, actor, line, stamp);
                }

                foreach (var pair in beforeTotals)
                {
                    var afterTotal = _db.QuerySingle<double>(connection,
                        "SELECT qty_base FROM batches WHERE id=@id;", new { id = pair.Key });
                    if (Math.Abs(afterTotal - pair.Value) > Tolerance)
                        throw new ValidationException("Manual unassignment changed Total Stock; the transaction was rolled back.");
                }
                _audit.Record(connection, actor, "Inventory", "manual_unassign", "products",
                    preview.Lines.First().ProductId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    newValue: $"{preview.TotalAffectedItems} location line(s); Total Stock unchanged",
                    details: preview.Reason);
                return ServiceResult.Success($"Manually unassigned {preview.TotalAffectedItems} location line(s); Total Stock is unchanged.");
            });
        }
        catch (ValidationException exception) { return ServiceResult.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("Manual unassignment could not be saved.", exception);
            return ServiceResult.Fail("Manual unassignment could not be saved; no location was changed.");
        }
    }

    private ManualUnassignPreview ReadPreview(SqliteConnection connection, ManualUnassignInput? input,
        bool requireConfirmation)
    {
        if (input is null || input.Lines is null || input.Lines.Count == 0)
            throw new ValidationException("Choose at least one current bin location to unassign.");
        if (input.Lines.Count > 500)
            throw new ValidationException("A manual unassign preview can contain at most 500 location lines.");
        if (requireConfirmation && string.IsNullOrWhiteSpace(input.Reason))
            throw new ValidationException("Write a reason for manual unassignment before confirming.");
        var seen = new HashSet<int>();
        var preview = new ManualUnassignPreview { Reason = input.Reason?.Trim() ?? string.Empty };
        foreach (var wanted in input.Lines)
        {
            if (wanted is null || wanted.LocationId <= 0 || !seen.Add(wanted.LocationId))
                throw new ValidationException("Choose each current location only once.");
            var row = _db.QuerySingle<ManualUnassignRow>(connection, @"
SELECT l.id AS LocationId,l.bin_id AS BinId,l.assigned_qty_base AS CurrentQtyBase,
       b.id AS BatchId,b.batch_no AS BatchNo,p.id AS ProductId,p.name AS ProductName,p.base_unit AS BaseUnit,
       c.id AS CabinetId,c.name AS CabinetName,br.row_number AS RowNumber,bc.column_number AS ColumnNumber,
       br.custom_name AS RowName,bc.custom_name AS ColumnName,bin.custom_name AS BinCustomName
FROM physical_audit_locations l
JOIN physical_audit_bins bin ON bin.id=l.bin_id
JOIN physical_audit_cabinets c ON c.id=bin.cabinet_id
JOIN physical_audit_rows br ON br.id=bin.row_id
JOIN physical_audit_columns bc ON bc.id=bin.column_id
JOIN batches b ON b.id=l.batch_id JOIN products p ON p.id=b.product_id
WHERE l.id=@locationId AND l.active=1;", new { locationId = wanted.LocationId })
                ?? throw new ValidationException("A selected location is no longer current. Refresh the preview; nothing was unassigned.");
            var quantity = wanted.QuantityBase ?? row.CurrentQtyBase;
            if (!double.IsFinite(quantity) || quantity <= Tolerance)
                throw new ValidationException(row.ProductName + ": enter a real quantity greater than zero.");
            if (quantity > row.CurrentQtyBase + Tolerance)
                throw new ValidationException(row.ProductName + ": cannot unassign " + Qty.Format(quantity)
                    + " " + row.BaseUnit + " from " + FullLabel(row) + "; only " + Qty.Format(row.CurrentQtyBase)
                    + " is currently assigned.");
            if (wanted.ExpectedQtyBase is double expected
                && Math.Abs(expected - row.CurrentQtyBase) > Tolerance)
                throw new ValidationException(FullLabel(row) + " changed after the preview. Refresh before confirming; nothing was unassigned.");
            var unassign = Math.Min(quantity, row.CurrentQtyBase);
            var remaining = Math.Max(0d, row.CurrentQtyBase - unassign);
            preview.Lines.Add(new ManualUnassignPreviewLine
            {
                LocationId = row.LocationId, BinId = row.BinId, CabinetId = row.CabinetId,
                ProductId = row.ProductId, BatchId = row.BatchId,
                ProductName = row.ProductName, BatchNo = row.BatchNo, Unit = row.BaseUnit,
                BinLabel = Label(row), FullBinLabel = FullLabel(row),
                RowNumber = row.RowNumber, ColumnNumber = row.ColumnNumber, BinCustomName = row.BinCustomName,
                Reason = preview.Reason,
                CurrentQtyBase = row.CurrentQtyBase, UnassignQtyBase = unassign, RemainingQtyBase = remaining
            });
        }
        return preview;
    }

    private void RecordHistory(SqliteConnection connection, User actor, ManualUnassignPreviewLine line, string stamp)
    {
        _db.Execute(connection, @"
INSERT INTO physical_audit_location_history(
    bin_id,cabinet_id,operation,entity_type,entity_id,row_number,column_number,
    old_row_number,old_column_number,old_custom_name,new_custom_name,
    old_label,new_label,old_full_label,new_full_label,product_id,batch_id,quantity_base,
    source_bin_id,destination_bin_id,source_label,destination_label,
    actor_id,actor_name,reason,document_reference,changed_at)
VALUES(@binId,@cabinetId,'manual_unassign','manual_unassign',@locationId,@row,@column,
       @row,@column,@custom,@custom,@label,@label,@full,@full,@productId,@batchId,@quantity,
       @binId,NULL,@full,'Unassigned',@actorId,@actorName,@reason,'Manual unassign preview',@at);",
            new
            {
                binId = line.BinId, cabinetId = line.CabinetId, locationId = line.LocationId,
                row = line.RowNumber, column = line.ColumnNumber, custom = line.BinCustomName,
                label = line.BinLabel, full = line.FullBinLabel, productId = line.ProductId,
                batchId = line.BatchId, quantity = -line.UnassignQtyBase,
                actorId = actor.Id, actorName = actor.Name, reason = line.Reason, at = stamp
            });
    }

    private User Owner(SqliteConnection connection, User? user) =>
        OwnerAccess.Require(_db, connection, user);

    private static string Label(ManualUnassignRow row) => PhysicalAuditLocationLabels.Build(
        row.RowNumber, row.ColumnNumber, row.RowName, row.ColumnName, row.BinCustomName);
    private static string FullLabel(ManualUnassignRow row) => PhysicalAuditLocationLabels.FullLabel(row.CabinetName, Label(row));

    private sealed class ManualUnassignRow
    {
        public int LocationId { get; set; }
        public int BinId { get; set; }
        public int CabinetId { get; set; }
        public int BatchId { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string BatchNo { get; set; } = string.Empty;
        public string BaseUnit { get; set; } = "unit";
        public string CabinetName { get; set; } = string.Empty;
        public int RowNumber { get; set; }
        public int ColumnNumber { get; set; }
        public string? RowName { get; set; }
        public string? ColumnName { get; set; }
        public string? BinCustomName { get; set; }
        public double CurrentQtyBase { get; set; }
    }
}
