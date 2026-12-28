using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;

namespace Area11.Core.Services;

/// <summary>Part 5 close preflights. Every batch and every bin is checked independently.</summary>
internal static class LocationCloseGuard
{
    private const double Tolerance = 0.0005d;

    public static void RequireProductClose(Database db, SqliteConnection connection, int productId)
    {
        RequireNoCountedProductInOpenAudit(db, connection, productId);
        var details = new List<string>();
        var batches = db.Query<BatchStockRow>(connection, @"
SELECT b.id AS BatchId,b.batch_no AS BatchNo,b.qty_base AS QtyBase,
       p.name AS ProductName,p.base_unit AS BaseUnit
FROM batches b JOIN products p ON p.id=b.product_id
WHERE b.product_id=@productId ORDER BY b.id;", new { productId });
        foreach (var batch in batches) AddBatchStockDetails(db, connection, batch, details);
        AddQuarantineDetails(db, connection, "AND r.product_id=@productId", new { productId }, details);
        ThrowIfNotEmpty("product", productId.ToString(System.Globalization.CultureInfo.InvariantCulture), details);
    }

    public static void RequireBatchClose(Database db, SqliteConnection connection, int batchId)
    {
        var batch = db.QuerySingle<BatchStockRow>(connection, @"
SELECT b.id AS BatchId,b.batch_no AS BatchNo,b.qty_base AS QtyBase,
       p.name AS ProductName,p.base_unit AS BaseUnit
FROM batches b JOIN products p ON p.id=b.product_id WHERE b.id=@batchId;", new { batchId })
            ?? throw new ValidationException("That batch no longer exists.");
        var details = new List<string>();
        AddBatchStockDetails(db, connection, batch, details);
        AddQuarantineDetails(db, connection, "AND r.batch_id=@batchId", new { batchId }, details);
        ThrowIfNotEmpty("batch " + batch.BatchNo, batch.BatchId.ToString(System.Globalization.CultureInfo.InvariantCulture), details);
    }

    public static void RequireCabinetClose(Database db, SqliteConnection connection, int cabinetId)
    {
        RequireNoOpenAuditForCabinet(db, connection, cabinetId);
        var details = new List<string>();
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
        foreach (var row in rows)
        {
            if (Math.Abs(row.QuantityBase) <= Tolerance) continue;
            details.Add($"{row.ProductName} / {row.BatchNo}: {Qty.Format(row.QuantityBase)} {row.BaseUnit} in {FullLabel(row)}");
        }
        AddQuarantineDetails(db, connection,
            "AND r.bin_id IN (SELECT id FROM physical_audit_bins WHERE cabinet_id=@cabinetId)",
            new { cabinetId }, details);
        ThrowIfNotEmpty("cabinet " + cabinetId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            cabinetId.ToString(System.Globalization.CultureInfo.InvariantCulture), details);
    }

    public static void RequireBinClose(Database db, SqliteConnection connection, int binId)
    {
        RequireNoOpenAuditForBin(db, connection, binId);
        var details = new List<string>();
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
        foreach (var row in rows)
        {
            if (Math.Abs(row.QuantityBase) <= Tolerance) continue;
            details.Add($"{row.ProductName} / {row.BatchNo}: {Qty.Format(row.QuantityBase)} {row.BaseUnit} in {FullLabel(row)}");
        }
        AddQuarantineDetails(db, connection, "AND r.bin_id=@binId", new { binId }, details);
        ThrowIfNotEmpty("bin " + binId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            binId.ToString(System.Globalization.CultureInfo.InvariantCulture), details);
    }

    public static void RequireNoOpenAuditForBin(Database db, SqliteConnection connection, int binId)
    {
        var run = db.QuerySingle<string>(connection, @"
SELECT r.code FROM physical_audit_run_bins rb
JOIN physical_audit_runs r ON r.id=rb.run_id
WHERE r.status='open' AND rb.bin_id=@binId LIMIT 1;", new { binId });
        if (run is not null)
            throw new ValidationException($"Audit {run} is open for this bin. Complete the audit before closing it or manually unassigning its stock.");
    }

    private static void RequireNoOpenAuditForCabinet(Database db, SqliteConnection connection, int cabinetId)
    {
        var run = db.QuerySingle<string>(connection, @"
SELECT r.code FROM physical_audit_run_bins rb
JOIN physical_audit_runs r ON r.id=rb.run_id
WHERE r.status='open' AND rb.cabinet_id=@cabinetId LIMIT 1;", new { cabinetId });
        if (run is not null)
            throw new ValidationException($"Audit {run} is open for this cabinet. Complete the audit before closing the cabinet or any of its bins.");
    }

    private static void RequireNoCountedProductInOpenAudit(Database db, SqliteConnection connection, int productId)
    {
        var row = db.QuerySingle<CountedProductRow>(connection, @"
SELECT r.code AS RunCode,i.product_name AS ProductName,i.cabinet_name AS CabinetName
FROM physical_audit_run_items i JOIN physical_audit_runs r ON r.id=i.run_id
WHERE r.status='open' AND i.product_id=@productId
  AND (i.counted_qty_base IS NOT NULL OR i.counted_at IS NOT NULL)
ORDER BY i.id LIMIT 1;", new { productId });
        if (row is not null)
            throw new ValidationException($"Audit {row.RunCode} has counted {row.ProductName ?? "this product"} in {row.CabinetName}. Complete that count before closing the product.");
    }

    private static void AddBatchStockDetails(Database db, SqliteConnection connection,
        BatchStockRow batch, List<string> details)
    {
        var locations = db.Query<LocationStockRow>(connection, @"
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
        double assigned = 0d;
        foreach (var row in locations)
        {
            assigned += row.QuantityBase;
            if (Math.Abs(row.QuantityBase) <= Tolerance) continue;
            details.Add($"{batch.ProductName} / {batch.BatchNo}: {Qty.Format(row.QuantityBase)} {batch.BaseUnit} in {FullLabel(row)}");
        }
        var unassigned = batch.QtyBase - assigned;
        if (Math.Abs(unassigned) > Tolerance)
            details.Add($"{batch.ProductName} / {batch.BatchNo}: {Qty.Format(unassigned)} {batch.BaseUnit} in Unassigned");
    }

    private static void AddQuarantineDetails(Database db, SqliteConnection connection, string where,
        object parameters, List<string> details)
    {
        var rows = db.Query<QuarantineStockRow>(connection, $@"
SELECT r.id AS ReturnId,r.qcode AS QCode,r.qty_base AS QuantityBase,r.bin_id AS BinId,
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
            var place = row.BinId is int binId ? FullLabel(row) : "Unassigned";
            details.Add($"{row.ProductName} / {row.BatchNo ?? "no batch"}: {Qty.Format(row.QuantityBase)} {row.BaseUnit} in quarantine {row.QCode} ({place})");
        }
    }

    private static void ThrowIfNotEmpty(string kind, string id, List<string> details)
    {
        if (details.Count == 0) return;
        throw new ValidationException($"Cannot close {kind} {id}. Non-zero stock remains; transfer it explicitly or manually unassign it to Unassigned first. " +
            "Batches and bins are checked separately and are never netted against each other. " + string.Join("; ", details));
    }

    private static string FullLabel(LocationStockRow row) => PhysicalAuditLocationLabels.FullLabel(row.CabinetName,
        PhysicalAuditLocationLabels.Build(row.RowNumber, row.ColumnNumber, row.RowName, row.ColumnName, row.BinCustomName));

    private sealed class BatchStockRow
    {
        public int BatchId { get; set; }
        public string BatchNo { get; set; } = string.Empty;
        public double QtyBase { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string BaseUnit { get; set; } = "unit";
    }

    private class LocationStockRow
    {
        public double QuantityBase { get; set; }
        public int BatchId { get; set; }
        public string BatchNo { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public string BaseUnit { get; set; } = "unit";
        public int? BinId { get; set; }
        public string CabinetName { get; set; } = string.Empty;
        public int RowNumber { get; set; }
        public int ColumnNumber { get; set; }
        public string? RowName { get; set; }
        public string? ColumnName { get; set; }
        public string? BinCustomName { get; set; }
    }

    private sealed class QuarantineStockRow : LocationStockRow
    {
        public int ReturnId { get; set; }
        public string? QCode { get; set; }
    }

    private sealed class CountedProductRow
    {
        public string RunCode { get; set; } = string.Empty;
        public string? ProductName { get; set; }
        public string CabinetName { get; set; } = string.Empty;
    }
}
