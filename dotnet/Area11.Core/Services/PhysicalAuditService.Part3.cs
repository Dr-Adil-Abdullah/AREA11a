using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;
using System.Globalization;

namespace Area11.Core.Services;

public sealed partial class PhysicalAuditService
{
    public const string OpenAuditQuantityMessage =
        "An audit is open. Complete or close the audit before adding or removing bin quantities. " +
        "پہلے audit مکمل یا بند کریں۔";

    /// <summary>Instant, name-only search over active products with at least one active batch.</summary>
    public ServiceResult<List<PhysicalAuditProductChoice>> ProductChoices(User? user, string? term = null)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                ReadUser(connection, user);
                var text = CleanText(term, 100);
                var rows = _db.Query<PhysicalAuditProductChoice>(connection, @"
SELECT p.id AS ProductId,p.name AS ProductName,
       (SELECT COUNT(1) FROM batches b WHERE b.product_id=p.id AND b.active=1) AS BatchCount
FROM products p
WHERE p.active=1
  AND EXISTS (SELECT 1 FROM batches b WHERE b.product_id=p.id AND b.active=1)
  AND (@term='' OR p.name LIKE @pattern)
ORDER BY p.name COLLATE NOCASE,p.id
LIMIT 100;", new { term = text, pattern = "%" + text + "%" });
                return ServiceResult<List<PhysicalAuditProductChoice>>.Success(rows);
            });
        }
        catch (Exception exception)
        {
            return ReadFailure<List<PhysicalAuditProductChoice>>(_log, "The product picker could not be read.", exception);
        }
    }

    /// <summary>Every active batch of one active product, including an explicit expired warning.</summary>
    public ServiceResult<List<PhysicalAuditBatchOption>> BatchOptions(User? user, int productId, string? term = null)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                ReadUser(connection, user);
                if (productId <= 0) throw new ValidationException("Choose an existing product first.");
                if (_db.QuerySingle<int?>(connection,
                        "SELECT id FROM products WHERE id=@id AND active=1;", new { id = productId }) is null)
                    throw new ValidationException("That product is closed or no longer exists. Choose an active product.");
                var text = CleanText(term, 100);
                var rows = _db.Query<PhysicalAuditBatchOption>(connection, @"
SELECT b.id AS BatchId,b.product_id AS ProductId,p.name AS ProductName,b.batch_no AS BatchNo,
       b.expiry_date AS ExpiryDate,
       CASE WHEN b.retail_paisa>0 THEN b.retail_paisa ELSE p.retail_paisa END AS RetailPaisa,
       b.qty_base AS TotalStockBase,
       CAST(b.qty_base-COALESCE((SELECT SUM(l.assigned_qty_base) FROM physical_audit_locations l
                                WHERE l.batch_id=b.id AND l.active=1),0) AS REAL) AS UnassignedQtyBase
FROM batches b JOIN products p ON p.id=b.product_id
WHERE b.product_id=@productId AND b.active=1 AND p.active=1
  AND (@term='' OR b.batch_no LIKE @pattern)
ORDER BY b.expiry_date,b.id;", new { productId, term = text, pattern = "%" + text + "%" });
                var today = Day(DateText(null));
                foreach (var row in rows)
                {
                    if (!DateTime.TryParseExact(row.ExpiryDate?.Trim() ?? string.Empty, "yyyy-MM-dd",
                            CultureInfo.InvariantCulture, DateTimeStyles.None, out var expiry)) continue;
                    row.IsExpired = expiry < today;
                    row.IsNearExpiry = !row.IsExpired && expiry <= today.AddDays(ExpiryBands.Level3Days);
                }
                return ServiceResult<List<PhysicalAuditBatchOption>>.Success(rows);
            });
        }
        catch (Exception exception)
        {
            return ReadFailure<List<PhysicalAuditBatchOption>>(_log, "The batch picker could not be read.", exception);
        }
    }

    /// <summary>
    /// Read the same current or historical board used by the map. A transient cell is identified by
    /// its cabinet/row/column and is not inserted until Save. Quantity editing is never allowed for
    /// a historical run, an open audit, or a user without location-quantity permission.
    /// </summary>
    public ServiceResult<PhysicalAuditBinStockDetail> BinStockDetail(
        User? user, int binId, int? cabinetId = null, int? rowNumber = null, int? columnNumber = null,
        int? runId = null, string? asOfDate = null)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                var actor = ReadUser(connection, user);
                PhysicalAuditBoard board;
                if (runId.HasValue)
                {
                    var run = LoadRun(connection, runId.Value)
                        ?? throw new ValidationException("That audit run no longer exists.");
                    board = ReadHistoricalBoard(connection, run);
                }
                else
                {
                    board = ReadCurrentBoard(connection, DateText(asOfDate));
                }

                var bin = binId > 0
                    ? board.AllBins.FirstOrDefault(item => item.Id == binId)
                    : board.AllBins.FirstOrDefault(item => item.CabinetId == cabinetId
                        && item.RowNumber == rowNumber && item.ColumnNumber == columnNumber);
                // A closed persisted bin is deliberately absent from the current board. Keep a
                // read-only recovery path by stable id; it can never be used as a stock write target.
                var recovery = false;
                if (bin is null && !runId.HasValue && binId > 0)
                {
                    bin = BinByIdAny(connection, binId);
                    recovery = bin is not null;
                }
                if (bin is null) throw new ValidationException("That bin is not in the current or selected historical layout.");
                if (!runId.HasValue)
                {
                    if (recovery)
                    {
                        // The active board omits this stable bin (or its closed parent). Show its
                        // retained location rows only as evidence; never reactivate them here.
                        bin.Items = ReadBinEvidenceItems(connection, bin);
                        foreach (var item in bin.Items) EnrichPart3Batch(connection, item, includeClosed: true);
                    }
                    else
                    {
                        foreach (var item in bin.Items) EnrichPart3Batch(connection, item);
                    }
                }

                var openRunId = runId.HasValue ? null : _db.QuerySingle<int?>(connection,
                    "SELECT id FROM physical_audit_runs WHERE status='open' ORDER BY id DESC LIMIT 1;");
                var parentUsable = runId.HasValue || bin.Id <= 0 || BinParentIsUsable(connection, bin.Id);
                var usableLocation = runId.HasValue || bin.Id <= 0 || BinById(connection, bin.Id) is not null;
                var canManage = openRunId is null && usableLocation && bin.Active && (actor.IsOwner
                    || string.Equals(actor.Role, "manager", StringComparison.OrdinalIgnoreCase)
                    || _permissions.Can(actor, Modules.LocationManage));
                var historical = runId.HasValue;
                var closeReason = bin.Id > 0
                    ? _db.QuerySingle<string?>(connection,
                        "SELECT close_reason FROM physical_audit_bins WHERE id=@id;", new { id = bin.Id })
                    : null;
                var canKeepClosedIndependently = actor.IsOwner && !historical && openRunId is null
                    && bin.Id > 0 && !bin.Active
                    && string.Equals(closeReason, "cabinet", StringComparison.Ordinal);
                var readOnly = recovery || historical || openRunId is not null || !canManage;
                var reason = historical
                    ? "Historical audit details are read-only. Open the current board to relocate quantities."
                    : openRunId is not null
                        ? OpenAuditQuantityMessage
                        : !parentUsable
                            ? "This bin's cabinet, row, or column is closed. Reopen that parent before changing this bin or its stock."
                            : !bin.Active
                                ? "This bin is closed. Reopen it explicitly before adding or changing stock; its history and old assignments were not reactivated."
                                : !usableLocation
                                    ? "This bin's cabinet, row, or column is closed. Reopen that owner lifecycle control before adding or changing stock."
                                    : !canManage
                                    ? "Your role does not have permission to add or remove bin quantities. Ask the owner or a location manager."
                                    : string.Empty;
                return ServiceResult<PhysicalAuditBinStockDetail>.Success(new PhysicalAuditBinStockDetail
                {
                    Bin = bin,
                    Items = bin.Items,
                    History = historical || bin.Id <= 0
                        ? new List<PhysicalAuditLocationHistory>()
                        : ReadPart3History(connection, bin.Id),
                    Adjustments = historical || bin.Id <= 0
                        ? new List<PhysicalAuditAdjustmentRecord>()
                        : ReadPart4AdjustmentRecords(connection, bin.Id),
                    IsHistorical = historical,
                    IsRecovery = recovery,
                    IsReadOnly = readOnly,
                    CanManageStock = canManage && !historical && !recovery,
                    CanChangeBinState = actor.IsOwner && !historical && openRunId is null && bin.Id > 0 && parentUsable,
                    CanKeepClosedIndependently = canKeepClosedIndependently,
                    ReadOnlyReason = reason
                });
            });
        }
        catch (Exception exception)
        {
            return ReadFailure<PhysicalAuditBinStockDetail>(_log, "The bin stock detail could not be read.", exception);
        }
    }

    /// <summary>
    /// Owner-only recovery entries for soft-closed bins. These bins are deliberately not in the
    /// current board; this list is only a route back to their read-only history and lifecycle control.
    /// </summary>
    public ServiceResult<List<PhysicalAuditBin>> ClosedBinRecovery(User? user)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                OwnerOnly(ReadUser(connection, user));
                var rows = _db.Query<PhysicalAuditBin>(connection, @"
SELECT b.id,b.cabinet_id AS CabinetId,c.name AS CabinetName,b.row_id AS RowId,b.column_id AS ColumnId,
       br.row_number AS RowNumber,bc.column_number AS ColumnNumber,
       br.custom_name AS RowName,bc.custom_name AS ColumnName,b.custom_name AS CustomName,
       b.active AS Active,b.checked,b.checked_at AS CheckedAt,b.checked_by AS CheckedById,b.note
FROM physical_audit_bins b
JOIN physical_audit_cabinets c ON c.id=b.cabinet_id
JOIN physical_audit_rows br ON br.id=b.row_id
JOIN physical_audit_columns bc ON bc.id=b.column_id
WHERE b.active=0
ORDER BY c.name COLLATE NOCASE,c.id,br.row_number,bc.column_number,b.id;");
                foreach (var row in rows) DecorateBin(row);
                return ServiceResult<List<PhysicalAuditBin>>.Success(rows);
            });
        }
        catch (Exception exception)
        {
            return ReadFailure<List<PhysicalAuditBin>>(_log, "Closed-bin recovery could not be read.", exception);
        }
    }

    private List<PhysicalAuditItem> ReadBinEvidenceItems(SqliteConnection connection, PhysicalAuditBin bin)
    {
        var rows = _db.Query<PhysicalAuditItem>(connection, @"
SELECT l.id AS LocationId,l.bin_id AS BinId,b.id AS BatchId,p.id AS ProductId,p.name AS ProductName,
       b.batch_no AS BatchNo,b.expiry_date AS ExpiryDate,
       l.assigned_qty_base AS BookQtyBase,l.assigned_qty_base AS AssignedQtyBase,l.book_qty_base AS AuditBookQtyBase,
       l.counted_qty_base AS CountedQtyBase,
       CASE WHEN l.counted_qty_base IS NULL THEN NULL ELSE l.counted_qty_base-l.assigned_qty_base END AS VarianceQtyBase,
       l.counted_at AS CountedAt,l.counted_by AS CountedById,u.name AS CountedBy,l.note AS Note
FROM physical_audit_locations l
JOIN batches b ON b.id=l.batch_id
JOIN products p ON p.id=b.product_id
LEFT JOIN users u ON u.id=l.counted_by
WHERE l.bin_id=@binId ORDER BY l.id;", new { binId = bin.Id });
        foreach (var row in rows)
        {
            row.NameOrder = LocationNameOrder;
            row.UseSharedLabel = true;
            DecorateItem(row, bin);
            Classify(row, DateText(null));
        }
        return rows;
    }

    private void EnrichPart3Batch(SqliteConnection connection, PhysicalAuditItem item, bool includeClosed = false)
    {
        var stock = _db.QuerySingle<PhysicalAuditItem>(connection, @"
SELECT b.qty_base AS TotalStockBase,
       CAST(COALESCE((SELECT SUM(l.assigned_qty_base) FROM physical_audit_locations l
                      WHERE l.batch_id=b.id AND l.active=1),0) AS REAL) AS AssignedStockBase,
       CAST(b.qty_base-COALESCE((SELECT SUM(l.assigned_qty_base) FROM physical_audit_locations l
                      WHERE l.batch_id=b.id AND l.active=1),0) AS REAL) AS UnassignedQtyBase,
       CASE WHEN b.retail_paisa>0 THEN b.retail_paisa ELSE p.retail_paisa END AS RetailPaisa
FROM batches b JOIN products p ON p.id=b.product_id
WHERE b.id=@id AND (@includeClosed=1 OR (b.active=1 AND p.active=1));",
            new { id = item.BatchId, includeClosed = includeClosed ? 1 : 0 });
        if (stock is null) return;
        item.TotalStockBase = stock.TotalStockBase;
        item.AssignedStockBase = stock.AssignedStockBase;
        item.UnassignedQtyBase = stock.UnassignedQtyBase;
        item.RetailPaisa = stock.RetailPaisa;
    }

    private List<PhysicalAuditLocationHistory> ReadPart3History(SqliteConnection connection, int binId)
    {
        return _db.Query<PhysicalAuditLocationHistory>(connection, @"
SELECT h.id,h.bin_id AS BinId,h.cabinet_id AS CabinetId,h.operation,h.entity_type AS EntityType,
       h.entity_id AS EntityId,h.row_number AS RowNumber,h.column_number AS ColumnNumber,
       h.old_custom_name AS OldCustomName,h.new_custom_name AS NewCustomName,
       h.old_label AS OldLabel,h.new_label AS NewLabel,h.old_full_label AS OldFullLabel,h.new_full_label AS NewFullLabel,
       h.product_id AS ProductId,h.batch_id AS BatchId,p.name AS ProductName,b.batch_no AS BatchNo,
       h.quantity_base AS QuantityBase,h.source_bin_id AS SourceBinId,h.destination_bin_id AS DestinationBinId,
       h.source_label AS SourceLabel,h.destination_label AS DestinationLabel,
       h.actor_id AS ActorId,h.actor_name AS ActorName,h.reason,h.document_reference AS DocumentReference,h.changed_at AS ChangedAt
FROM physical_audit_location_history h
LEFT JOIN batches b ON b.id=h.batch_id
LEFT JOIN products p ON p.id=h.product_id
WHERE h.bin_id=@binId ORDER BY h.id DESC LIMIT 1000;", new { binId });
    }

    /// <summary>
    /// Save desired bin quantities without ever updating batches.qty_base. A positive delta draws
    /// from Unassigned; a negative delta returns quantity to Unassigned. All rows are validated
    /// before the first location write, and the transaction rolls back on any error.
    /// </summary>
    public ServiceResult SaveBinStock(User? user, PhysicalAuditBinStockInput input)
    {
        try
        {
            return _db.Tx<ServiceResult>(connection =>
            {
                var actor = LocationWriteUser(connection, user);
                RequireLocationManager(_permissions, actor);
                if (_db.QuerySingle<int?>(connection,
                        "SELECT id FROM physical_audit_runs WHERE status='open' ORDER BY id DESC LIMIT 1;") is not null)
                    throw new ValidationException(OpenAuditQuantityMessage);
                if (input is null) throw new ValidationException("Open a bin before saving quantities.");
                var quantities = input.Quantities ?? new List<PhysicalAuditBinQuantityInput>();
                if (quantities.Count > 500) throw new ValidationException("A bin can have at most 500 batch rows in one save.");
                var seen = new HashSet<int>();
                foreach (var quantity in quantities)
                {
                    if (quantity is null || quantity.BatchId <= 0)
                        throw new ValidationException("Choose an existing batch for every quantity row.");
                    if (!seen.Add(quantity.BatchId))
                        throw new ValidationException("The same batch cannot appear twice in one bin draft.");
                    if (!double.IsFinite(quantity.QuantityBase) || quantity.QuantityBase < 0)
                        throw new ValidationException("Quantity must be a real number zero or more.");
                }

                PhysicalAuditBin bin;
                if (input.BinId > 0)
                {
                    bin = EnsureBinById(connection, input.BinId);
                }
                else
                {
                    var binId = EnsureBinByCoordinates(connection, input.CabinetId, input.RowNumber, input.ColumnNumber);
                    bin = BinById(connection, binId)
                        ?? throw new ValidationException("The saved bin could not be verified in the current layout.");
                }
                var rows = _db.Query<Part3LocationRow>(connection, @"
SELECT id AS LocationId,bin_id AS BinId,batch_id AS BatchId,assigned_qty_base AS AssignedQtyBase,
       active,note
FROM physical_audit_locations WHERE bin_id=@binId;", new { binId = bin.Id });
                var byBatch = rows.ToDictionary(row => row.BatchId);
                var plans = new List<Part3StockPlan>();
                var today = Day(DateText(null));

                // Validate the complete draft before writing any row. Omitted existing rows are
                // deliberately untouched; a listed zero is an explicit removal.
                foreach (var requested in quantities)
                {
                    byBatch.TryGetValue(requested.BatchId, out var row);
                    var batch = _db.QuerySingle<Part3BatchRow>(connection, @"
SELECT b.id AS BatchId,b.product_id AS ProductId,p.name AS ProductName,b.batch_no AS BatchNo,
       b.expiry_date AS ExpiryDate,b.qty_base AS TotalStockBase,b.active AS BatchActive,p.active AS ProductActive,
       CASE WHEN b.retail_paisa>0 THEN b.retail_paisa ELSE p.retail_paisa END AS RetailPaisa
FROM batches b JOIN products p ON p.id=b.product_id WHERE b.id=@id;", new { id = requested.BatchId })
                        ?? throw new ValidationException("That batch no longer exists. Refresh the picker.");
                    var oldQuantity = row is { Active: 1 } ? row.AssignedQtyBase : 0d;
                    var desired = requested.QuantityBase;
                    if (row is null && desired <= QuantityTolerance) continue;
                    if (row is { Active: 0 } && desired <= QuantityTolerance) continue;
                    if (row is { Active: 1 } && Math.Abs(desired - oldQuantity) <= QuantityTolerance) continue;

                    // A closed product/batch can be removed completely, but cannot be newly or
                    // partially assigned. This also prevents the database trigger from silently
                    // turning a closed batch into a different stock state.
                    if (desired > QuantityTolerance && (batch.ProductActive != 1 || batch.BatchActive != 1))
                        throw new ValidationException(batch.ProductName + " / " + batch.BatchNo
                            + " is closed. Choose an active product and batch; only a complete removal is allowed.");
                    var expiry = DateTime.MinValue;
                    var hasExpiry = DateTime.TryParseExact(batch.ExpiryDate?.Trim() ?? string.Empty, "yyyy-MM-dd",
                        CultureInfo.InvariantCulture, DateTimeStyles.None, out expiry);
                    if (hasExpiry && expiry < today && desired > oldQuantity + QuantityTolerance && !requested.ConfirmExpired)
                        throw new ValidationException(batch.ProductName + " / " + batch.BatchNo
                            + " is EXPIRED. Confirm the expired batch explicitly before assigning more quantity; nothing was saved.");

                    var assigned = _db.QuerySingle<double>(connection, @"
SELECT CAST(COALESCE(SUM(assigned_qty_base),0) AS REAL)
FROM physical_audit_locations WHERE batch_id=@batchId AND active=1;", new { batchId = requested.BatchId });
                    var otherAssigned = assigned - oldQuantity;
                    var unassigned = batch.TotalStockBase - assigned;
                    var requestedMove = desired - oldQuantity;
                    if (requestedMove > unassigned + QuantityTolerance)
                        throw new ValidationException(batch.ProductName + " / " + batch.BatchNo
                            + ": quantity above Unassigned. Requested move " + requestedMove.ToString("0.##", CultureInfo.InvariantCulture)
                            + " exceeds available Unassigned " + unassigned.ToString("0.##", CultureInfo.InvariantCulture)
                            + ". Total Stock " + batch.TotalStockBase.ToString("0.##", CultureInfo.InvariantCulture)
                            + " will not change; nothing was saved.");
                    if (otherAssigned + desired > batch.TotalStockBase + QuantityTolerance)
                        throw new ValidationException(batch.ProductName + " / " + batch.BatchNo
                            + ": the new bin quantity would exceed Total Stock. Total Stock will not change; nothing was saved.");

                    plans.Add(new Part3StockPlan
                    {
                        Row = row, Batch = batch, OldQuantity = oldQuantity,
                        Desired = desired, Delta = desired - oldQuantity
                    });
                }

                var note = CleanText(input.Note, 500);
                var reason = CleanText(input.Reason, 500);
                var document = CleanText(input.DocumentReference, 200);
                var stamp = Clock.Now();
                foreach (var plan in plans)
                {
                    if (plan.Row is null)
                    {
                        _db.Execute(connection, @"
INSERT INTO physical_audit_locations
    (bin_id,batch_id,book_qty_base,assigned_qty_base,note,active,created_at,updated_at)
VALUES(@binId,@batchId,@quantity,@quantity,@note,1,@at,@at);",
                            new { binId = bin.Id, batchId = plan.Batch.BatchId,
                                quantity = plan.Desired, note = NullIfEmpty(note), at = stamp });
                    }
                    else if (plan.Desired <= QuantityTolerance)
                    {
                        // Keep the old quantity as evidence on the inactive row; active projections
                        // exclude it, so the quantity returns to Unassigned without deleting history.
                        _db.Execute(connection, @"
UPDATE physical_audit_locations SET active=0,updated_at=@at WHERE id=@id AND active=1;",
                            new { at = stamp, id = plan.Row.LocationId });
                    }
                    else
                    {
                        _db.Execute(connection, @"
UPDATE physical_audit_locations
SET active=1,assigned_qty_base=@quantity,note=@note,updated_at=@at WHERE id=@id;",
                            new { quantity = plan.Desired,
                                note = input.Note is null ? plan.Row.Note : NullIfEmpty(note),
                                at = stamp, id = plan.Row.LocationId });
                    }

                    var operation = plan.Delta > QuantityTolerance
                        ? plan.OldQuantity <= QuantityTolerance ? "assign" : "quantity_increase"
                        : plan.Desired <= QuantityTolerance ? "remove" : "quantity_decrease";
                    RecordLocationHistory(connection, actor, bin, operation, "bin", bin.Id,
                        bin.LocationLabel, bin.LocationLabel,
                        reason: reason.Length > 0 ? reason : note,
                        documentReference: document,
                        productId: plan.Batch.ProductId, batchId: plan.Batch.BatchId,
                        quantityBase: plan.Delta,
                        sourceBinId: plan.Delta < 0 ? bin.Id : null,
                        destinationBinId: plan.Delta > 0 ? bin.Id : null,
                        sourceLabel: plan.Delta < 0 ? bin.FullLabel : null,
                        destinationLabel: plan.Delta > 0 ? bin.FullLabel : null,
                        oldFullLabel: bin.FullLabel, newFullLabel: bin.FullLabel);
                }

                // Verify both sides of the invariant after the writes. No batch stock field is ever
                // updated by this method: relocation cannot create or destroy total stock.
                foreach (var plan in plans)
                {
                    var total = _db.QuerySingle<double>(connection,
                        "SELECT qty_base FROM batches WHERE id=@id;", new { id = plan.Batch.BatchId });
                    if (Math.Abs(total - plan.Batch.TotalStockBase) > QuantityTolerance)
                        throw new ValidationException("Total Stock changed unexpectedly; the transaction was rolled back.");
                    var assigned = _db.QuerySingle<double>(connection, @"
SELECT CAST(COALESCE(SUM(assigned_qty_base),0) AS REAL)
FROM physical_audit_locations WHERE batch_id=@batchId AND active=1;", new { batchId = plan.Batch.BatchId });
                    if (assigned > total + QuantityTolerance)
                        throw new ValidationException("Assigned quantity exceeds Total Stock; the transaction was rolled back.");
                }

                if (plans.Count > 0)
                {
                    _audit.Record(connection, actor, "PhysicalAudit", "bin_stock_saved", "physical_audit_bins",
                        bin.Id.ToString(CultureInfo.InvariantCulture),
                        oldValue: string.Join(" · ", plans.Select(plan => plan.Batch.BatchNo + " " + plan.OldQuantity.ToString("0.##", CultureInfo.InvariantCulture))),
                        newValue: string.Join(" · ", plans.Select(plan => plan.Batch.BatchNo + " " + plan.Desired.ToString("0.##", CultureInfo.InvariantCulture))),
                        details: "Quantity moved only between Unassigned and " + bin.FullLabel
                            + ". Total Stock is unchanged; this is relocation, not Adjustment.");
                }
                return ServiceResult.Success();
            });
        }
        catch (Exception exception) { return WriteFailure(_log, "The bin quantities could not be saved.", exception); }
    }

    private sealed class Part3LocationRow
    {
        public int LocationId { get; set; }
        public int BinId { get; set; }
        public int BatchId { get; set; }
        public double AssignedQtyBase { get; set; }
        public int Active { get; set; }
        public string? Note { get; set; }
    }

    private sealed class Part3BatchRow
    {
        public int BatchId { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string BatchNo { get; set; } = string.Empty;
        public string? ExpiryDate { get; set; }
        public double TotalStockBase { get; set; }
        public int BatchActive { get; set; }
        public int ProductActive { get; set; }
        public long RetailPaisa { get; set; }
    }

    private sealed class Part3StockPlan
    {
        public Part3LocationRow? Row { get; set; }
        public Part3BatchRow Batch { get; set; } = new();
        public double OldQuantity { get; set; }
        public double Desired { get; set; }
        public double Delta { get; set; }
    }
}
