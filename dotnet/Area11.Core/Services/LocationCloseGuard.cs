using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;

namespace Area11.Core.Services;

/// <summary>
/// Owner lifecycle preflights. Product, batch, cabinet and bin are separate soft-close records:
/// a close never deletes history and never moves stock to Unassigned automatically.
/// </summary>
internal static class LocationCloseGuard
{
    public static void RequireProductClose(Database db, SqliteConnection connection, int productId)
    {
        RequireNoOpenAuditForProduct(db, connection, productId);
        var batches = db.Query<BatchStockRow>(connection, @"
SELECT b.id AS BatchId,b.batch_no AS BatchNo,b.qty_base AS QtyBase,
       p.name AS ProductName,p.base_unit AS BaseUnit
FROM batches b JOIN products p ON p.id=b.product_id
WHERE b.product_id=@productId ORDER BY b.id;", new { productId });
        var details = new List<string>();
        foreach (var batch in batches)
            AddBatchLocationDetails(db, connection, batch, details);
        AddQuarantineDetails(db, connection, "AND r.product_id=@productId", new { productId }, details);
        ThrowIfNotEmpty("product", Id(productId),
            "Every active assigned bin quantity must be zero; Unassigned stock is not moved automatically.", details);
    }

    public static void RequireBatchClose(Database db, SqliteConnection connection, int batchId)
    {
        RequireNoOpenAuditForBatch(db, connection, batchId);
        var batch = db.QuerySingle<BatchStockRow>(connection, @"
SELECT b.id AS BatchId,b.batch_no AS BatchNo,b.qty_base AS QtyBase,
       p.name AS ProductName,p.base_unit AS BaseUnit
FROM batches b JOIN products p ON p.id=b.product_id WHERE b.id=@batchId;", new { batchId })
            ?? throw new ValidationException("That batch no longer exists.");
        var details = new List<string>();
        AddBatchLocationDetails(db, connection, batch, details);
        AddQuarantineDetails(db, connection, "AND r.batch_id=@batchId", new { batchId }, details);
        ThrowIfNotEmpty("batch " + batch.BatchNo, Id(batch.BatchId),
            "Every active assigned bin quantity for this batch must be zero; Unassigned stock is not moved automatically.", details);
    }

    public static void RequireCabinetClose(Database db, SqliteConnection connection, int cabinetId)
    {
        RequireNoOpenAuditForCabinet(db, connection, cabinetId);
        var bins = db.Query<BinStockRow>(connection, @"
SELECT bin.id AS BinId,bin.cabinet_id AS CabinetId,c.name AS CabinetName,
       br.row_number AS RowNumber,bc.column_number AS ColumnNumber,
       br.custom_name AS RowName,bc.custom_name AS ColumnName,bin.custom_name AS BinCustomName
FROM physical_audit_bins bin
JOIN physical_audit_cabinets c ON c.id=bin.cabinet_id
JOIN physical_audit_rows br ON br.id=bin.row_id
JOIN physical_audit_columns bc ON bc.id=bin.column_id
WHERE bin.cabinet_id=@cabinetId ORDER BY bin.id;", new { cabinetId });
        var rows = db.Query<LocationStockRow>(connection, @"
SELECT l.assigned_qty_base AS QuantityBase,l.batch_id AS BatchId,b.batch_no AS BatchNo,
       p.name AS ProductName,p.base_unit AS BaseUnit,bin.id AS BinId,c.name AS CabinetName,
       br.row_number AS RowNumber,bc.column_number AS ColumnNumber,
       br.custom_name AS RowName,bc.custom_name AS ColumnName,bin.custom_name AS BinCustomName
FROM physical_audit_locations l
JOIN physical_audit_bins bin ON bin.id=l.bin_id
JOIN physical_audit_cabinets c ON c.id=bin.cabinet_id
JOIN physical_audit_rows br ON br.id=bin.row_id
JOIN physical_audit_columns bc ON bc.id=bin.column_id
JOIN batches b ON b.id=l.batch_id JOIN products p ON p.id=b.product_id
WHERE bin.cabinet_id=@cabinetId AND l.active=1 ORDER BY bin.id,l.id;", new { cabinetId });
        var byBin = rows.GroupBy(row => row.BinId).ToDictionary(group => group.Key, group => group.ToList());
        var details = new List<string>();
        // Do not sum a cabinet's bins: one non-empty bin is enough to refuse the close, even when
        // another bin has a cancelling negative quantity.
        foreach (var bin in bins)
        {
            if (!byBin.TryGetValue(bin.BinId, out var locations)) continue;
            foreach (var row in locations)
            {
                if (IsEmpty(row.QuantityBase)) continue;
                details.Add(FullLabel(row) + ": " + row.ProductName + " / " + row.BatchNo + " = "
                    + Quantity(row.QuantityBase, row.BaseUnit));
            }
        }
        AddQuarantineDetails(db, connection,
            "AND r.bin_id IN (SELECT id FROM physical_audit_bins WHERE cabinet_id=@cabinetId)",
            new { cabinetId }, details);
        ThrowIfNotEmpty("cabinet", Id(cabinetId),
            "Every active assigned quantity in each bin must be zero; each bin is checked separately and negative quantities are refused too.", details);
    }

    public static void RequireBinClose(Database db, SqliteConnection connection, int binId)
    {
        RequireNoOpenAuditForBin(db, connection, binId);
        var rows = db.Query<LocationStockRow>(connection, @"
SELECT l.assigned_qty_base AS QuantityBase,l.batch_id AS BatchId,b.batch_no AS BatchNo,
       p.name AS ProductName,p.base_unit AS BaseUnit,bin.id AS BinId,c.name AS CabinetName,
       br.row_number AS RowNumber,bc.column_number AS ColumnNumber,
       br.custom_name AS RowName,bc.custom_name AS ColumnName,bin.custom_name AS BinCustomName
FROM physical_audit_locations l
JOIN physical_audit_bins bin ON bin.id=l.bin_id
JOIN physical_audit_cabinets c ON c.id=bin.cabinet_id
JOIN physical_audit_rows br ON br.id=bin.row_id
JOIN physical_audit_columns bc ON bc.id=bin.column_id
JOIN batches b ON b.id=l.batch_id JOIN products p ON p.id=b.product_id
WHERE bin.id=@binId AND l.active=1 ORDER BY l.id;", new { binId });
        var details = new List<string>();
        foreach (var row in rows)
        {
            if (IsEmpty(row.QuantityBase)) continue;
            details.Add(row.ProductName + " / " + row.BatchNo + " = "
                + Quantity(row.QuantityBase, row.BaseUnit) + " in " + FullLabel(row));
        }
        AddQuarantineDetails(db, connection, "AND r.bin_id=@binId", new { binId }, details);
        ThrowIfNotEmpty("bin", Id(binId),
            "Every active assigned quantity in this bin must be zero; positive and negative quantities are both refused.", details);
    }

    public static void RequireNoOpenAuditForProduct(Database db, SqliteConnection connection, int productId)
    {
        var run = db.QuerySingle<string>(connection, @"
SELECT r.code FROM physical_audit_runs r
WHERE r.status='open' AND (
    EXISTS (SELECT 1 FROM physical_audit_run_items i WHERE i.run_id=r.id AND i.product_id=@productId)
    OR EXISTS (SELECT 1 FROM physical_audit_run_unassigned u WHERE u.run_id=r.id AND u.product_id=@productId))
ORDER BY r.id LIMIT 1;", new { productId });
        if (run is not null)
            throw new ValidationException($"Audit {run} is open for this product. Complete that count before closing the product; stock and history were not changed.");
    }

    public static void RequireNoOpenAuditForBatch(Database db, SqliteConnection connection, int batchId)
    {
        var run = db.QuerySingle<string>(connection, @"
SELECT r.code FROM physical_audit_runs r
WHERE r.status='open' AND (
    EXISTS (SELECT 1 FROM physical_audit_run_items i WHERE i.run_id=r.id AND i.batch_id=@batchId)
    OR EXISTS (SELECT 1 FROM physical_audit_run_unassigned u WHERE u.run_id=r.id AND u.batch_id=@batchId))
ORDER BY r.id LIMIT 1;", new { batchId });
        if (run is not null)
            throw new ValidationException($"Audit {run} is open for this batch. Complete that count before closing the batch; stock and history were not changed.");
    }

    public static void RequireNoOpenAuditForCabinet(Database db, SqliteConnection connection, int cabinetId)
    {
        var run = db.QuerySingle<string>(connection, @"
SELECT r.code FROM physical_audit_runs r
WHERE r.status='open' AND (
    EXISTS (SELECT 1 FROM physical_audit_run_bins rb WHERE rb.run_id=r.id AND rb.cabinet_id=@cabinetId)
    OR EXISTS (SELECT 1 FROM physical_audit_run_items i WHERE i.run_id=r.id AND i.cabinet_id=@cabinetId))
ORDER BY r.id LIMIT 1;", new { cabinetId });
        if (run is not null)
            throw new ValidationException($"Audit {run} is open for this cabinet. Complete the audit before closing the cabinet or any of its bins.");
    }

    public static void RequireNoOpenAuditForBin(Database db, SqliteConnection connection, int binId)
    {
        var run = db.QuerySingle<string>(connection, @"
SELECT r.code FROM physical_audit_runs r
WHERE r.status='open' AND (
    EXISTS (SELECT 1 FROM physical_audit_run_bins rb WHERE rb.run_id=r.id AND rb.bin_id=@binId)
    OR EXISTS (SELECT 1 FROM physical_audit_run_items i WHERE i.run_id=r.id AND i.bin_id=@binId))
ORDER BY r.id LIMIT 1;", new { binId });
        if (run is not null)
            throw new ValidationException($"Audit {run} is open for this bin. Complete the audit before closing it or manually unassigning its stock.");
    }

    /// <summary>
    /// Close-time cleanup for exact-zero rows only. The caller has already refused every non-zero
    /// or invalid quantity; this second check keeps future callers from silently skipping one.
    /// Each row keeps its old quantity as evidence and gets an append-only actor/timestamp record.
    /// </summary>
    public static void DeactivateZeroRows(Database db, SqliteConnection connection, string where,
        object parameters, User actor, string reason)
    {
        var rows = db.Query<CloseLocationRow>(connection, $@"
SELECT l.id AS LocationId,l.bin_id AS BinId,l.batch_id AS BatchId,b.product_id AS ProductId,
       l.assigned_qty_base AS QuantityBase,bin.cabinet_id AS CabinetId,c.name AS CabinetName,
       br.row_number AS RowNumber,bc.column_number AS ColumnNumber,
       br.custom_name AS RowName,bc.custom_name AS ColumnName,bin.custom_name AS BinCustomName
FROM physical_audit_locations l
JOIN physical_audit_bins bin ON bin.id=l.bin_id
JOIN physical_audit_cabinets c ON c.id=bin.cabinet_id
JOIN physical_audit_rows br ON br.id=bin.row_id
JOIN physical_audit_columns bc ON bc.id=bin.column_id
JOIN batches b ON b.id=l.batch_id JOIN products p ON p.id=b.product_id
WHERE l.active=1 {where} ORDER BY l.id;", parameters);
        foreach (var row in rows)
        {
            if (!double.IsFinite(row.QuantityBase) || row.QuantityBase != 0d)
                throw new ValidationException("Cannot close while a location has a non-zero or invalid quantity. Review it and use explicit unassignment first.");
        }

        var stamp = Clock.Now();
        foreach (var row in rows)
        {
            var changed = db.Execute(connection, @"
UPDATE physical_audit_locations SET active=0,updated_at=@at
WHERE id=@id AND active=1 AND assigned_qty_base=0;",
                new { at = stamp, id = row.LocationId });
            if (changed != 1)
                throw new ValidationException("A zero-quantity location changed before it could be closed; no close was committed.");

            var label = PhysicalAuditLocationLabels.Build(row.RowNumber, row.ColumnNumber,
                row.RowName, row.ColumnName, row.BinCustomName);
            var fullLabel = PhysicalAuditLocationLabels.FullLabel(row.CabinetName, label);
            db.Execute(connection, @"
INSERT INTO physical_audit_location_history(
    bin_id,cabinet_id,operation,entity_type,entity_id,row_number,column_number,
    old_row_number,old_column_number,old_custom_name,new_custom_name,
    old_label,new_label,old_full_label,new_full_label,product_id,batch_id,quantity_base,
    source_bin_id,destination_bin_id,source_label,destination_label,
    actor_id,actor_name,reason,document_reference,changed_at)
VALUES(@binId,@cabinetId,'close_zero_deactivate','location',@locationId,
    @rowNumber,@columnNumber,@rowNumber,@columnNumber,@customName,@customName,
    @label,@label,@fullLabel,@fullLabel,@productId,@batchId,0,
    NULL,NULL,NULL,NULL,@actorId,@actorName,@reason,'',@at);",
                new
                {
                    binId = row.BinId, cabinetId = row.CabinetId, locationId = row.LocationId,
                    rowNumber = row.RowNumber, columnNumber = row.ColumnNumber,
                    customName = row.BinCustomName, label, fullLabel,
                    productId = row.ProductId, batchId = row.BatchId,
                    actorId = actor.Id, actorName = actor.Name ?? string.Empty,
                    reason = reason ?? string.Empty, at = stamp
                });
        }
    }

    private static void AddBatchLocationDetails(Database db, SqliteConnection connection,
        BatchStockRow batch, List<string> details)
    {
        var rows = db.Query<LocationStockRow>(connection, @"
SELECT l.assigned_qty_base AS QuantityBase,l.batch_id AS BatchId,b.batch_no AS BatchNo,
       p.name AS ProductName,p.base_unit AS BaseUnit,bin.id AS BinId,c.name AS CabinetName,
       br.row_number AS RowNumber,bc.column_number AS ColumnNumber,
       br.custom_name AS RowName,bc.custom_name AS ColumnName,bin.custom_name AS BinCustomName
FROM physical_audit_locations l
JOIN physical_audit_bins bin ON bin.id=l.bin_id
JOIN physical_audit_cabinets c ON c.id=bin.cabinet_id
JOIN physical_audit_rows br ON br.id=bin.row_id
JOIN physical_audit_columns bc ON bc.id=bin.column_id
JOIN batches b ON b.id=l.batch_id JOIN products p ON p.id=b.product_id
WHERE l.batch_id=@batchId AND l.active=1 ORDER BY l.id;", new { batchId = batch.BatchId });
        foreach (var row in rows)
        {
            if (IsEmpty(row.QuantityBase)) continue;
            details.Add(FullLabel(row) + ": " + Quantity(row.QuantityBase, row.BaseUnit));
        }
    }

    private static void AddQuarantineDetails(Database db, SqliteConnection connection,
        string where, object parameters, List<string> details)
    {
        var rows = db.Query<QuarantineStockRow>(connection, $@"
SELECT r.id AS ReturnId,r.qcode AS QCode,r.qty_base AS QtyBase,r.bin_id AS BinId,
       b.batch_no AS BatchNo,p.name AS ProductName,p.base_unit AS BaseUnit,
       c.name AS CabinetName,br.row_number AS RowNumber,bc.column_number AS ColumnNumber,
       br.custom_name AS RowName,bc.custom_name AS ColumnName,bin.custom_name AS BinCustomName
FROM sale_returns r
JOIN products p ON p.id=r.product_id
LEFT JOIN batches b ON b.id=r.batch_id
LEFT JOIN physical_audit_bins bin ON bin.id=r.bin_id
LEFT JOIN physical_audit_cabinets c ON c.id=bin.cabinet_id
LEFT JOIN physical_audit_rows br ON br.id=bin.row_id
LEFT JOIN physical_audit_columns bc ON bc.id=bin.column_id
WHERE r.disposition='quarantine' {where} ORDER BY r.id;", parameters);
        foreach (var row in rows)
        {
            if (IsEmpty(row.QtyBase)) continue;
            var place = row.BinId is int binId && row.CabinetName is not null
                ? FullLabel(row) + " (bin " + binId.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")"
                : "Unassigned";
            details.Add(row.ProductName + " / " + (row.BatchNo ?? "no batch") + ": "
                + Quantity(row.QtyBase, row.BaseUnit) + " in quarantine " + row.QCode + " (" + place + ")");
        }
    }

    // A close is an exact-zero operation. Historical tolerance is for quantity editing/display;
    // it must never make a small positive or negative assignment disappear when an entity closes.
    private static bool IsEmpty(double quantity) =>
        double.IsFinite(quantity) && quantity == 0d;

    private static string Quantity(double quantity, string unit) =>
        double.IsFinite(quantity) ? Qty.Format(quantity) + " " + unit : "invalid quantity " + unit;

    private static string FullLabel(LocationStockRow row) => PhysicalAuditLocationLabels.FullLabel(
        row.CabinetName, PhysicalAuditLocationLabels.Build(row.RowNumber, row.ColumnNumber,
            row.RowName, row.ColumnName, row.BinCustomName));

    private static string FullLabel(BinStockRow row) => PhysicalAuditLocationLabels.FullLabel(
        row.CabinetName, PhysicalAuditLocationLabels.Build(row.RowNumber, row.ColumnNumber,
            row.RowName, row.ColumnName, row.BinCustomName));

    private static string FullLabel(QuarantineStockRow row) => PhysicalAuditLocationLabels.FullLabel(
        row.CabinetName ?? "Cabinet", PhysicalAuditLocationLabels.Build(row.RowNumber, row.ColumnNumber,
            row.RowName, row.ColumnName, row.BinCustomName));

    private static void ThrowIfNotEmpty(string kind, string id, string requirement, List<string> details)
    {
        if (details.Count == 0) return;
        throw new ValidationException("Cannot close " + kind + " " + id + ". " + requirement
            + " Remaining stock/assigned quantities: " + string.Join("; ", details)
            + ". Resolve each remaining quantity explicitly (including the owner-only manual Unassign workflow when appropriate); nothing was deleted, moved to Unassigned, or automatically unassigned.");
    }

    private static string Id(int id) => id.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private sealed class CloseLocationRow
    {
        public int LocationId { get; set; }
        public int BinId { get; set; }
        public int CabinetId { get; set; }
        public int ProductId { get; set; }
        public int BatchId { get; set; }
        public double QuantityBase { get; set; }
        public string CabinetName { get; set; } = string.Empty;
        public int RowNumber { get; set; }
        public int ColumnNumber { get; set; }
        public string? RowName { get; set; }
        public string? ColumnName { get; set; }
        public string? BinCustomName { get; set; }
    }

    private sealed class BatchStockRow
    {
        public int BatchId { get; set; }
        public string BatchNo { get; set; } = string.Empty;
        public double QtyBase { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string BaseUnit { get; set; } = "unit";
    }

    private sealed class BinStockRow
    {
        public int BinId { get; set; }
        public int CabinetId { get; set; }
        public string CabinetName { get; set; } = string.Empty;
        public int RowNumber { get; set; }
        public int ColumnNumber { get; set; }
        public string? RowName { get; set; }
        public string? ColumnName { get; set; }
        public string? BinCustomName { get; set; }
    }

    private sealed class LocationStockRow
    {
        public double QuantityBase { get; set; }
        public int BatchId { get; set; }
        public string BatchNo { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public string BaseUnit { get; set; } = "unit";
        public int BinId { get; set; }
        public string CabinetName { get; set; } = string.Empty;
        public int RowNumber { get; set; }
        public int ColumnNumber { get; set; }
        public string? RowName { get; set; }
        public string? ColumnName { get; set; }
        public string? BinCustomName { get; set; }
    }

    private sealed class QuarantineStockRow
    {
        public int ReturnId { get; set; }
        public string? QCode { get; set; }
        public double QtyBase { get; set; }
        public int? BinId { get; set; }
        public string? BatchNo { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string BaseUnit { get; set; } = "unit";
        public string? CabinetName { get; set; }
        public int RowNumber { get; set; }
        public int ColumnNumber { get; set; }
        public string? RowName { get; set; }
        public string? ColumnName { get; set; }
        public string? BinCustomName { get; set; }
    }
}
