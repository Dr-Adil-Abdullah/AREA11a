using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;
using System.Globalization;

namespace Area11.Core.Services;

/// <summary>
/// Shared transactional bin allocation for sales, purchases and returns. The caller owns the
/// business document and the batches.qty_base write; this service owns the current bin row,
/// append-only allocation evidence and, while a run is open, its expected-quantity movement.
///
/// BinId null means that the caller did not supply a choice. BinId zero is an explicit Unassigned
/// choice. A positive BinId always names a physical bin; it is never a display label.
/// </summary>
internal sealed class LocationStockService
{
    private const double Tolerance = 0.0005d;
    private readonly Database _db;
    private readonly Dictionary<(int BatchId, int BinId), double> _reservedOut = new();
    private readonly Dictionary<int, double> _reservedUnassignedOut = new();

    public LocationStockService(Database db) => _db = db;

    public LocationAllocation PlanOutgoing(SqliteConnection connection, int productId, int batchId,
        double qtyBase, int? requestedBinId, string documentType)
    {
        if (requestedBinId is < 0)
            throw new ValidationException("Bin id cannot be negative. Use zero for Unassigned or choose a physical bin.");
        if (!double.IsFinite(qtyBase) || qtyBase <= 0)
            throw new ValidationException("A stock allocation needs a real quantity greater than zero.");
        var batch = ReadBatch(connection, productId, batchId);
        RequireActive(batch, "outgoing stock");
        var locations = ReadLocations(connection, batchId);
        var assigned = locations.Sum(location => location.Active == 1 ? location.QtyBase : 0d);
        var unassigned = batch.QtyBase - assigned;
        if (unassigned < -Tolerance || assigned - batch.QtyBase > Tolerance)
            throw new ValidationException(batch.ProductName + " / " + batch.BatchNo
                + ": assigned and Unassigned quantities do not reconcile with Total Stock. Reconcile the batch before moving stock.");
        var reservedUnassigned = _reservedUnassignedOut.TryGetValue(batchId, out var reserved) ? reserved : 0d;
        var reservedBatch = _reservedOut.Where(pair => pair.Key.BatchId == batchId).Sum(pair => pair.Value)
            + reservedUnassigned;
        if (qtyBase > batch.QtyBase - reservedBatch + Tolerance)
            throw new ValidationException(batch.ProductName + " / " + batch.BatchNo
                + ": the requested and earlier planned quantities exceed Total Stock "
                + Qty.Format(batch.QtyBase) + " " + batch.BaseUnit
                + "; the stock would go below zero. Nothing was allocated.");
        var availableUnassigned = unassigned - reservedUnassigned;

        LocationRow? selected = null;
        var useUnassigned = false;
        var source = "system";
        if (requestedBinId is int requested && requested > 0)
        {
            selected = locations.FirstOrDefault(location => location.BinId == requested && location.Active == 1)
                ?? throw new ValidationException(AmbiguousMessage(batch, locations, availableUnassigned)
                    + " The requested bin does not currently hold this batch.");
            source = "caller";
            RequireLocationActive(selected, batch);
        }
        else if (requestedBinId == 0)
        {
            useUnassigned = true;
            source = "caller";
        }
        else
        {
            // No caller choice: exactly one non-zero place is unambiguous. Several bins, or a bin
            // plus Unassigned, is deliberately refused instead of guessing the owner's shelf.
            var places = locations.Where(location => location.Active == 1 && location.QtyBase > Tolerance).ToList();
            if (places.Count == 1 && availableUnassigned <= Tolerance)
            {
                selected = places[0];
                RequireLocationActive(selected, batch);
            }
            else if (places.Count == 0 && availableUnassigned > Tolerance)
            {
                useUnassigned = true;
            }
            else
            {
                throw new ValidationException(AmbiguousMessage(batch, locations, availableUnassigned)
                    + " Choose a bin or Unassigned explicitly; nothing was allocated.");
            }
        }

        double available;
        if (useUnassigned)
        {
            available = availableUnassigned;
            if (available < -Tolerance)
                throw new ValidationException(batch.ProductName + " / " + batch.BatchNo
                    + ": Unassigned is already negative (" + Qty.Format(available) + " " + batch.BaseUnit
                    + "). Reconcile the batch before taking more from Unassigned.");
        }
        else
        {
            if (selected is null) throw new ValidationException("Choose a stock location first.");
            var key = (batchId, selected.BinId);
            var reservedForBin = _reservedOut.TryGetValue(key, out var value) ? value : 0d;
            available = selected.QtyBase - reservedForBin;
            if (available < -Tolerance)
                throw new ValidationException(selected.FullLabel + ": the current bin quantity is invalid. Refresh and reconcile it first.");
        }

        if (qtyBase > available + Tolerance)
        {
            var place = useUnassigned ? "Unassigned" : selected!.FullLabel;
            throw new ValidationException(batch.ProductName + " / " + batch.BatchNo + ": " + place
                + " has " + Qty.Format(Math.Max(0d, available)) + " " + batch.BaseUnit
                + ", but " + Qty.Format(qtyBase) + " was requested. Choose another location or reduce the quantity; nothing was allocated.");
        }

        var allocation = new LocationAllocation
        {
            ProductId = productId, BatchId = batchId, QtyBase = qtyBase,
            BinId = useUnassigned ? null : selected!.BinId,
            LocationId = useUnassigned ? null : selected!.LocationId,
            Direction = "out", AllocationSource = source, DocumentType = documentType,
            BaseUnit = batch.BaseUnit
        };
        Reserve(allocation);
        return allocation;
    }

    /// <summary>Plan an incoming purchase or another explicit inbound stock document.</summary>
    public LocationAllocation PlanIncoming(SqliteConnection connection, int productId, int batchId,
        double qtyBase, int? requestedBinId, string documentType, int? originalBinId = null)
    {
        if (requestedBinId is < 0)
            throw new ValidationException("Bin id cannot be negative. Use zero for Unassigned or choose a physical bin.");
        if (!double.IsFinite(qtyBase) || qtyBase <= 0)
            throw new ValidationException("A stock allocation needs a real quantity greater than zero.");
        var batch = ReadBatch(connection, productId, batchId);
        RequireActive(batch, "incoming stock");
        var locations = ReadLocations(connection, batchId);
        LocationRow? selected = null;
        var useUnassigned = false;
        var source = "unassigned";

        if (requestedBinId is int requested && requested > 0)
        {
            selected = locations.FirstOrDefault(location => location.BinId == requested && location.Active == 1);
            if (selected is null)
            {
                var bin = ReadBin(connection, requested)
                    ?? throw new ValidationException("The selected bin is closed or no longer exists. Choose an active bin.");
                selected = new LocationRow { BinId = bin.BinId, LocationId = 0, QtyBase = 0d, Active = 0 };
                CopyBin(bin, selected);
            }
            RequireLocationActive(selected, batch);
            source = "caller";
        }
        else if (requestedBinId == 0)
        {
            useUnassigned = true;
            source = "caller";
        }
        else if (originalBinId is int original && original > 0)
        {
            selected = locations.FirstOrDefault(location => location.BinId == original && location.Active == 1);
            if (selected is null)
            {
                var bin = ReadBin(connection, original)
                    ?? throw new ValidationException("The original sale bin is closed. Reactivate it or choose Unassigned explicitly; nothing was returned to stock.");
                selected = new LocationRow { BinId = bin.BinId, LocationId = 0, QtyBase = 0d, Active = 0 };
                CopyBin(bin, selected);
            }
            RequireLocationActive(selected, batch);
            source = "original_sale";
        }
        else
        {
            useUnassigned = true;
        }

        return new LocationAllocation
        {
            ProductId = productId, BatchId = batchId, QtyBase = qtyBase,
            BinId = useUnassigned ? null : selected!.BinId,
            LocationId = useUnassigned || selected!.LocationId <= 0 ? null : selected.LocationId,
            Direction = "in", AllocationSource = source, DocumentType = documentType,
            BaseUnit = batch.BaseUnit
        };
    }

    /// <summary>
    /// Resolve the original sale batch/bin for a customer return. A legacy bill with no batch and
    /// no fallback returns null so the existing honest no-batch movement path can remain intact.
    /// </summary>
    public LocationAllocation? PlanCustomerReturn(SqliteConnection connection, int saleItemId,
        int productId, int? originalBatchId, double qtyBase, int? requestedBinId)
    {
        var batchId = originalBatchId;
        if (batchId is null)
        {
            batchId = _db.QuerySingle<int?>(connection, @"
SELECT id FROM batches WHERE product_id=@productId AND active=1
ORDER BY (expiry_date IS NULL OR expiry_date='') ASC, expiry_date DESC, id DESC LIMIT 1;",
                new { productId });
            if (batchId is null)
            {
                if (requestedBinId is > 0)
                    throw new ValidationException("This old bill has no active batch for the requested bin. Nothing was returned to stock.");
                return null;
            }
        }

        var originalBinId = originalBatchId is null ? null : _db.QuerySingle<int?>(connection,
            "SELECT bin_id FROM sale_items WHERE id=@id AND product_id=@productId;",
            new { id = saleItemId, productId });
        return PlanIncoming(connection, productId, batchId.Value, qtyBase, requestedBinId,
            "customer_return", originalBinId);
    }

    public void CaptureOutgoing(SqliteConnection connection, LocationAllocation allocation)
    {
        var batch = ReadBatch(connection, allocation.ProductId, allocation.BatchId);
        RequireActive(batch, "outgoing stock");
        var locations = ReadLocations(connection, allocation.BatchId);
        var assigned = locations.Sum(location => location.Active == 1 ? location.QtyBase : 0d);
        allocation.TotalBefore = batch.QtyBase;
        allocation.AssignedBefore = assigned;
        allocation.UnassignedBefore = batch.QtyBase - assigned;
        if (allocation.BinId is int binId)
        {
            var row = locations.FirstOrDefault(location => location.BinId == binId && location.Active == 1)
                ?? throw new ValidationException("The selected bin quantity changed before posting. Refresh and try again.");
            allocation.LocationId = row.LocationId;
            allocation.BeforeQtyBase = row.QtyBase;
        }
        else
        {
            allocation.BeforeQtyBase = allocation.UnassignedBefore;
        }
    }

    /// <summary>Reduce a bin before batches.qty_base, preserving the Part 1 assignment trigger.</summary>
    public void WriteOutgoingLocation(SqliteConnection connection, LocationAllocation allocation)
    {
        if (allocation.BinId is not int binId) return;
        RequireBinUsable(ReadBin(connection, binId), allocation.BatchId);
        var row = _db.QuerySingle<LocationRow>(connection, @"
SELECT id AS LocationId,bin_id AS BinId,assigned_qty_base AS QtyBase,active AS Active
FROM physical_audit_locations WHERE id=@locationId AND bin_id=@binId AND batch_id=@batchId AND active=1;",
            new { locationId = allocation.LocationId, binId, batchId = allocation.BatchId })
            ?? throw new ValidationException("The selected bin row changed before posting. Refresh and try again.");
        if (row.QtyBase + Tolerance < allocation.QtyBase)
            throw new ValidationException("The selected bin no longer has enough quantity. Nothing was allocated.");
        var after = Math.Max(0d, row.QtyBase - allocation.QtyBase);
        if (after <= Tolerance)
        {
            // Keep the old assigned value as evidence on the inactive row, as Part 3 does. Current
            // projections exclude it; a later explicit incoming allocation resets this row.
            _db.Execute(connection, @"
UPDATE physical_audit_locations SET active=0,updated_at=@at WHERE id=@id AND active=1;",
                new { at = Clock.Now(), id = row.LocationId });
        }
        else
        {
            _db.Execute(connection, @"
UPDATE physical_audit_locations SET assigned_qty_base=@qty,updated_at=@at
WHERE id=@id AND active=1;", new { qty = after, at = Clock.Now(), id = row.LocationId });
        }
        allocation.LocationId = row.LocationId;
    }

    public void CaptureIncoming(SqliteConnection connection, LocationAllocation allocation,
        bool batchAlreadyIncludesQuantity = false)
    {
        var batch = ReadBatch(connection, allocation.ProductId, allocation.BatchId);
        RequireActive(batch, "incoming stock");
        var locations = ReadLocations(connection, allocation.BatchId);
        var assigned = locations.Sum(location => location.Active == 1 ? location.QtyBase : 0d);
        allocation.TotalBefore = batch.QtyBase - (batchAlreadyIncludesQuantity ? allocation.QtyBase : 0d);
        allocation.AssignedBefore = assigned;
        allocation.UnassignedBefore = allocation.TotalBefore - assigned;
        if (allocation.BinId is int binId)
        {
            var row = locations.FirstOrDefault(location => location.BinId == binId);
            allocation.LocationId = row?.LocationId;
            allocation.BeforeQtyBase = row is { Active: 1 } ? row.QtyBase : 0d;
        }
        else
        {
            allocation.BeforeQtyBase = allocation.UnassignedBefore;
        }
    }

    /// <summary>Increase a bin after batches.qty_base, preserving the aggregate assignment trigger.</summary>
    public void WriteIncomingLocation(SqliteConnection connection, LocationAllocation allocation)
    {
        if (allocation.BinId is not int binId) return;
        RequireBinUsable(ReadBin(connection, binId), allocation.BatchId);
        var stamp = Clock.Now();
        var row = _db.QuerySingle<LocationRow>(connection, @"
SELECT id AS LocationId,bin_id AS BinId,assigned_qty_base AS QtyBase,active AS Active
FROM physical_audit_locations WHERE bin_id=@binId AND batch_id=@batchId;",
            new { binId, batchId = allocation.BatchId });
        if (row is null)
        {
            _db.Execute(connection, @"
INSERT INTO physical_audit_locations
    (bin_id,batch_id,book_qty_base,assigned_qty_base,note,active,created_at,updated_at)
VALUES(@binId,@batchId,0,@qty,NULL,1,@at,@at);",
                new { binId, batchId = allocation.BatchId, qty = allocation.QtyBase, at = stamp });
            allocation.LocationId = (int)_db.NextId(connection);
            return;
        }
        allocation.LocationId = row.LocationId;
        if (row.Active == 1)
        {
            _db.Execute(connection, @"
UPDATE physical_audit_locations SET assigned_qty_base=assigned_qty_base+@qty,updated_at=@at
WHERE id=@id AND active=1;", new { qty = allocation.QtyBase, at = stamp, id = row.LocationId });
        }
        else
        {
            // Reactivation is explicit incoming stock, not a restoration of the old quantity.
            // counted_qty_base/counted_at/counted_by are deliberately left untouched.
            _db.Execute(connection, @"
UPDATE physical_audit_locations SET active=1,assigned_qty_base=@qty,updated_at=@at
WHERE id=@id;", new { qty = allocation.QtyBase, at = stamp, id = row.LocationId });
        }
    }

    /// <summary>Write immutable allocation and location history after the batch write has finished.</summary>
    public void Record(SqliteConnection connection, LocationAllocation allocation, User actor,
        int documentId, int documentLineId, string documentCode, string stamp)
    {
        var batch = ReadBatch(connection, allocation.ProductId, allocation.BatchId);
        var locations = ReadLocations(connection, allocation.BatchId);
        var assignedAfter = locations.Sum(location => location.Active == 1 ? location.QtyBase : 0d);
        allocation.TotalAfter = batch.QtyBase;
        allocation.AssignedAfter = assignedAfter;
        allocation.UnassignedAfter = batch.QtyBase - assignedAfter;
        if (allocation.BinId is int binId)
        {
            var row = locations.FirstOrDefault(location => location.BinId == binId);
            allocation.AfterQtyBase = row is { Active: 1 } ? row.QtyBase : 0d;
            allocation.LocationId = row?.LocationId ?? allocation.LocationId;
        }
        else
        {
            allocation.AfterQtyBase = allocation.UnassignedAfter;
        }

        _db.Execute(connection, @"
INSERT INTO transaction_stock_allocations(
    document_type,document_id,document_line_id,document_code,product_id,batch_id,location_id,bin_id,
    direction,qty_base,allocation_source,before_qty_base,after_qty_base,before_total_stock_base,
    after_total_stock_base,before_unassigned_base,after_unassigned_base,actor_id,actor_name,created_at)
VALUES(@documentType,@documentId,@documentLineId,@documentCode,@productId,@batchId,@locationId,@binId,
    @direction,@qty,@source,@beforeQty,@afterQty,@beforeTotal,@afterTotal,@beforeUnassigned,@afterUnassigned,
    @actorId,@actorName,@at);",
            new
            {
                documentType = allocation.DocumentType, documentId, documentLineId, documentCode,
                productId = allocation.ProductId, batchId = allocation.BatchId,
                locationId = allocation.LocationId, binId = allocation.BinId,
                direction = allocation.Direction, qty = allocation.QtyBase, source = allocation.AllocationSource,
                beforeQty = allocation.BeforeQtyBase, afterQty = allocation.AfterQtyBase,
                beforeTotal = allocation.TotalBefore, afterTotal = allocation.TotalAfter,
                beforeUnassigned = allocation.UnassignedBefore, afterUnassigned = allocation.UnassignedAfter,
                actorId = actor.Id, actorName = actor.Name, at = stamp
            });

        if (allocation.BinId is int historyBinId)
            WriteLocationHistory(connection, allocation, actor, documentId, documentLineId, documentCode, stamp);
        WriteOpenAuditMovement(connection, allocation, actor, documentId, documentLineId, documentCode, stamp);
    }

    private void Reserve(LocationAllocation allocation)
    {
        if (allocation.BinId is int binId)
        {
            var key = (allocation.BatchId, binId);
            _reservedOut[key] = _reservedOut.TryGetValue(key, out var old) ? old + allocation.QtyBase : allocation.QtyBase;
        }
        else
        {
            _reservedUnassignedOut[allocation.BatchId] = _reservedUnassignedOut.TryGetValue(allocation.BatchId, out var old)
                ? old + allocation.QtyBase : allocation.QtyBase;
        }
    }

    private void WriteLocationHistory(SqliteConnection connection, LocationAllocation allocation,
        User actor, int documentId, int documentLineId, string documentCode, string stamp)
    {
        var bin = ReadBin(connection, allocation.BinId!.Value)
            ?? throw new ValidationException("The allocated bin disappeared during the transaction; rollback is required.");
        var label = PhysicalAuditLocationLabels.Build(bin.RowNumber, bin.ColumnNumber,
            bin.RowName, bin.ColumnName, bin.BinCustomName, LocationOrder(connection));
        var full = PhysicalAuditLocationLabels.FullLabel(bin.CabinetName, label);
        var outgoing = allocation.Direction == "out";
        var reason = allocation.AllocationSource switch
        {
            "system" => "System chose this bin because the caller supplied no bin; no location was guessed.",
            "original_sale" => "Original sale line supplied this bin for the customer return.",
            "caller" => "Caller explicitly supplied this bin.",
            _ => "Incoming stock allocated to this bin."
        };
        _db.Execute(connection, @"
INSERT INTO physical_audit_location_history(
    bin_id,cabinet_id,operation,entity_type,entity_id,row_number,column_number,
    old_row_number,old_column_number,old_custom_name,new_custom_name,
    old_label,new_label,old_full_label,new_full_label,product_id,batch_id,quantity_base,
    source_bin_id,destination_bin_id,source_label,destination_label,
    actor_id,actor_name,reason,document_reference,changed_at)
VALUES(@binId,@cabinetId,@operation,'transaction',@entityId,@row,@column,@row,@column,
    @custom,@custom,@label,@label,@full,@full,@productId,@batchId,@quantity,
    @sourceBin,@destinationBin,@sourceLabel,@destinationLabel,@actorId,@actorName,@reason,@document,@at);",
            new
            {
                binId = bin.BinId, cabinetId = bin.CabinetId,
                operation = outgoing ? "sale_out" : "stock_in", entityId = documentLineId,
                row = bin.RowNumber, column = bin.ColumnNumber, custom = bin.BinCustomName,
                label, full, productId = allocation.ProductId, batchId = allocation.BatchId,
                quantity = outgoing ? -allocation.QtyBase : allocation.QtyBase,
                sourceBin = outgoing ? bin.BinId : (int?)null,
                destinationBin = outgoing ? (int?)null : bin.BinId,
                sourceLabel = outgoing ? full : null, destinationLabel = outgoing ? null : full,
                actorId = actor.Id, actorName = actor.Name, reason,
                document = documentCode + " · line " + documentLineId.ToString(CultureInfo.InvariantCulture), at = stamp
            });
    }

    private void WriteOpenAuditMovement(SqliteConnection connection, LocationAllocation allocation,
        User actor, int documentId, int documentLineId, string documentCode, string stamp)
    {
        var runId = _db.QuerySingle<int?>(connection,
            "SELECT id FROM physical_audit_runs WHERE status='open' ORDER BY id DESC LIMIT 1;");
        if (runId is null) return;
        var signed = allocation.Direction == "out" ? -allocation.QtyBase : allocation.QtyBase;

        if (allocation.BinId is int binId)
        {
            var locationId = allocation.LocationId ?? _db.QuerySingle<int?>(connection,
                "SELECT id FROM physical_audit_locations WHERE bin_id=@binId AND batch_id=@batchId;",
                new { binId, batchId = allocation.BatchId });
            if (locationId is null)
                throw new ValidationException("The allocated location disappeared; the audit movement could not be written.");
            var item = ReadAuditRunItem(connection, runId.Value, locationId.Value);
            if (item is null)
            {
                EnsureAuditRunItem(connection, runId.Value, allocation, locationId.Value, binId, stamp);
                item = ReadAuditRunItem(connection, runId.Value, locationId.Value)
                    ?? throw new ValidationException("The new audit snapshot row could not be verified.");
            }
            var before = item.ExpectedQtyBase ?? item.BookQtyBase;
            var after = before + signed;
            var counted = item.CountedQtyBase;
            var afterCount = item.CountedAt is not null || item.CountedQtyBase is not null;
            _db.Execute(connection, @"
UPDATE physical_audit_run_items
SET expected_qty_base=@expected,
    variance_qty_base=CASE WHEN counted_qty_base IS NULL THEN NULL ELSE counted_qty_base-@expected END
WHERE run_id=@runId AND location_id=@locationId;",
                new { expected = after, runId = runId.Value, locationId = locationId.Value });
            var bin = ReadBin(connection, binId);
            InsertAuditMovement(connection, runId.Value, locationId, binId, bin?.CabinetId,
                allocation, actor, documentId, documentLineId, documentCode, before, after,
                counted, afterCount, stamp);
            return;
        }

        // Unassigned has no location row. Its opening expectation is snapshotted with the run;
        // a batch first received during the run starts at zero rather than inventing an old count.
        var unassigned = _db.QuerySingle<UnassignedAuditRow>(connection, @"
SELECT snapshot_qty_base AS SnapshotQtyBase,expected_qty_base AS ExpectedQtyBase
FROM physical_audit_run_unassigned WHERE run_id=@runId AND batch_id=@batchId;",
            new { runId = runId.Value, batchId = allocation.BatchId });
        if (unassigned is null)
        {
            EnsureUnassignedAuditRow(connection, runId.Value, allocation);
            unassigned = _db.QuerySingle<UnassignedAuditRow>(connection, @"
SELECT snapshot_qty_base AS SnapshotQtyBase,expected_qty_base AS ExpectedQtyBase
FROM physical_audit_run_unassigned WHERE run_id=@runId AND batch_id=@batchId;",
                new { runId = runId.Value, batchId = allocation.BatchId })
                ?? throw new ValidationException("The Unassigned audit snapshot could not be verified.");
        }
        var beforeUnassigned = unassigned.ExpectedQtyBase;
        var afterUnassigned = beforeUnassigned + signed;
        _db.Execute(connection, @"
UPDATE physical_audit_run_unassigned SET expected_qty_base=@expected
WHERE run_id=@runId AND batch_id=@batchId;",
            new { expected = afterUnassigned, runId = runId.Value, batchId = allocation.BatchId });
        InsertAuditMovement(connection, runId.Value, null, null, null, allocation, actor,
            documentId, documentLineId, documentCode, beforeUnassigned, afterUnassigned,
            null, false, stamp);
    }

    private AuditRunItemRow? ReadAuditRunItem(SqliteConnection connection, int runId, int locationId) =>
        _db.QuerySingle<AuditRunItemRow>(connection, @"
SELECT expected_qty_base AS ExpectedQtyBase,book_qty_base AS BookQtyBase,
       counted_qty_base AS CountedQtyBase,counted_at AS CountedAt
FROM physical_audit_run_items WHERE run_id=@runId AND location_id=@locationId;",
            new { runId, locationId });

    private void EnsureAuditRunItem(SqliteConnection connection, int runId,
        LocationAllocation allocation, int locationId, int binId, string stamp)
    {
        var bin = ReadBin(connection, binId)
            ?? throw new ValidationException("The allocated bin disappeared during the audit write.");
        var batch = ReadBatch(connection, allocation.ProductId, allocation.BatchId);
        var label = PhysicalAuditLocationLabels.Build(bin.RowNumber, bin.ColumnNumber,
            bin.RowName, bin.ColumnName, bin.BinCustomName, LocationOrder(connection));
        var full = PhysicalAuditLocationLabels.FullLabel(bin.CabinetName, label);
        _db.Execute(connection, @"
INSERT INTO physical_audit_run_items(
    run_id,location_id,bin_id,batch_id,product_id,product_name,batch_no,expiry_date,
    book_qty_base,expected_qty_base,counted_qty_base,variance_qty_base,counted_at,counted_by,note,
    cabinet_id,cabinet_name,row_number,column_number,location_label,full_label)
VALUES(@runId,@locationId,@binId,@batchId,@productId,@productName,@batchNo,NULL,
       0,0,NULL,NULL,NULL,NULL,NULL,@cabinetId,@cabinetName,@row,@column,@label,@full);",
            new
            {
                runId, locationId, binId, batchId = allocation.BatchId,
                productId = allocation.ProductId, productName = batch.ProductName, batchNo = batch.BatchNo,
                cabinetId = bin.CabinetId, cabinetName = bin.CabinetName,
                row = bin.RowNumber, column = bin.ColumnNumber, label, full
            });
    }

    private void EnsureUnassignedAuditRow(SqliteConnection connection, int runId,
        LocationAllocation allocation)
    {
        var batch = ReadBatch(connection, allocation.ProductId, allocation.BatchId);
        _db.Execute(connection, @"
INSERT INTO physical_audit_run_unassigned(
    run_id,batch_id,product_id,product_name,batch_no,snapshot_qty_base,expected_qty_base)
VALUES(@runId,@batchId,@productId,@productName,@batchNo,0,0);",
            new
            {
                runId, batchId = allocation.BatchId, productId = allocation.ProductId,
                productName = batch.ProductName, batchNo = batch.BatchNo
            });
    }

    private void InsertAuditMovement(SqliteConnection connection, int runId, int? locationId,
        int? binId, int? cabinetId, LocationAllocation allocation, User actor,
        int documentId, int documentLineId, string documentCode, double? beforeExpected,
        double? afterExpected, double? counted, bool afterCount, string stamp)
    {
        _db.Execute(connection, @"
INSERT INTO physical_audit_movements(
    run_id,location_id,bin_id,cabinet_id,product_id,batch_id,document_type,document_id,document_line_id,
    document_code,movement_type,qty_base,allocation_source,before_expected_qty_base,after_expected_qty_base,
    counted_qty_base,after_count,actor_id,actor_name,created_at)
VALUES(@runId,@locationId,@binId,@cabinetId,@productId,@batchId,@documentType,@documentId,@documentLineId,
    @documentCode,@movementType,@qty,@source,@beforeExpected,@afterExpected,@counted,@afterCount,
    @actorId,@actorName,@at);",
            new
            {
                runId, locationId, binId, cabinetId,
                productId = allocation.ProductId, batchId = allocation.BatchId,
                documentType = allocation.DocumentType, documentId, documentLineId, documentCode,
                movementType = allocation.DocumentType,
                qty = allocation.Direction == "out" ? -allocation.QtyBase : allocation.QtyBase,
                source = allocation.AllocationSource, beforeExpected, afterExpected, counted,
                afterCount = afterCount ? 1 : 0, actorId = actor.Id, actorName = actor.Name, at = stamp
            });
    }

    private static void RequireBinUsable(BinRow? bin, int batchId)
    {
        if (bin is null || bin.BinActive != 1 || bin.CabinetActive != 1
            || bin.RowActive != 1 || bin.ColumnActive != 1)
            throw new ValidationException("The selected cabinet or bin is closed. Reactivate it explicitly before moving stock; batch "
                + batchId.ToString(System.Globalization.CultureInfo.InvariantCulture) + " was not changed.");
    }

    private BatchRow ReadBatch(SqliteConnection connection, int productId, int batchId) =>
        _db.QuerySingle<BatchRow>(connection, @"
SELECT b.id AS BatchId,b.product_id AS ProductId,p.name AS ProductName,b.batch_no AS BatchNo,
       b.qty_base AS QtyBase,p.base_unit AS BaseUnit,b.active AS BatchActive,p.active AS ProductActive
FROM batches b JOIN products p ON p.id=b.product_id WHERE b.id=@batchId AND b.product_id=@productId;",
            new { batchId, productId })
        ?? throw new ValidationException("The product or batch no longer exists. Refresh and try again.");

    private static void RequireActive(BatchRow batch, string direction)
    {
        if (batch.ProductActive != 1 || batch.BatchActive != 1)
            throw new ValidationException(batch.ProductName + " / " + batch.BatchNo
                + " is closed. Reactivate the product or batch before " + direction + "; history was not changed.");
    }

    private List<LocationRow> ReadLocations(SqliteConnection connection, int batchId) =>
        _db.Query<LocationRow>(connection, @"
SELECT l.id AS LocationId,l.bin_id AS BinId,l.assigned_qty_base AS QtyBase,l.active AS Active,
       bin.active AS BinActive,c.active AS CabinetActive,br.active AS RowActive,bc.active AS ColumnActive,
       c.name AS CabinetName,br.row_number AS RowNumber,bc.column_number AS ColumnNumber,
       br.custom_name AS RowName,bc.custom_name AS ColumnName,bin.custom_name AS BinCustomName
FROM physical_audit_locations l
JOIN physical_audit_bins bin ON bin.id=l.bin_id
JOIN physical_audit_cabinets c ON c.id=bin.cabinet_id
JOIN physical_audit_rows br ON br.id=bin.row_id
JOIN physical_audit_columns bc ON bc.id=bin.column_id
WHERE l.batch_id=@batchId ORDER BY l.id;", new { batchId });

    private BinRow? ReadBin(SqliteConnection connection, int binId) =>
        _db.QuerySingle<BinRow>(connection, @"
SELECT bin.id AS BinId,bin.cabinet_id AS CabinetId,c.name AS CabinetName,
       br.row_number AS RowNumber,bc.column_number AS ColumnNumber,
       br.custom_name AS RowName,bc.custom_name AS ColumnName,bin.custom_name AS BinCustomName,
       bin.active AS BinActive,c.active AS CabinetActive,br.active AS RowActive,bc.active AS ColumnActive
FROM physical_audit_bins bin
JOIN physical_audit_cabinets c ON c.id=bin.cabinet_id
JOIN physical_audit_rows br ON br.id=bin.row_id
JOIN physical_audit_columns bc ON bc.id=bin.column_id
WHERE bin.id=@binId;", new { binId });

    private static void RequireLocationActive(LocationRow location, BatchRow batch)
    {
        if (location.BinActive != 1 || location.CabinetActive != 1
            || location.RowActive != 1 || location.ColumnActive != 1)
            throw new ValidationException(batch.ProductName + " / " + batch.BatchNo + ": "
                + location.FullLabel + " is closed. Reactivate the cabinet/bin before using it; no stock was moved.");
    }

    private static void CopyBin(BinRow source, LocationRow target)
    {
        target.BinActive = source.BinActive; target.CabinetActive = source.CabinetActive;
        target.RowActive = source.RowActive; target.ColumnActive = source.ColumnActive;
        target.CabinetName = source.CabinetName; target.RowNumber = source.RowNumber;
        target.ColumnNumber = source.ColumnNumber; target.RowName = source.RowName;
        target.ColumnName = source.ColumnName; target.BinCustomName = source.BinCustomName;
    }

    private string LocationOrder(SqliteConnection connection) =>
        _db.QuerySingle<string>(connection,
            "SELECT value FROM settings WHERE key='audit.locationNameOrder';")
        ?? PhysicalAuditLocationLabels.ColumnFirst;

    private static string AmbiguousMessage(BatchRow batch, IEnumerable<LocationRow> locations, double unassigned)
    {
        var places = locations.Where(location => location.Active == 1 && location.QtyBase > Tolerance)
            .Select(location => location.FullLabel + "=" + Qty.Format(location.QtyBase)).ToList();
        if (unassigned > Tolerance || places.Count == 0)
            places.Add("Unassigned=" + Qty.Format(unassigned));
        return batch.ProductName + " / " + batch.BatchNo + " has more than one stock place: "
            + string.Join(", ", places) + " " + batch.BaseUnit + ".";
    }

    private sealed class BatchRow
    {
        public int BatchId { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string BatchNo { get; set; } = string.Empty;
        public double QtyBase { get; set; }
        public string BaseUnit { get; set; } = "unit";
        public int BatchActive { get; set; }
        public int ProductActive { get; set; }
    }

    private sealed class BinRow
    {
        public int BinId { get; set; }
        public int CabinetId { get; set; }
        public string CabinetName { get; set; } = string.Empty;
        public int RowNumber { get; set; }
        public int ColumnNumber { get; set; }
        public string? RowName { get; set; }
        public string? ColumnName { get; set; }
        public string? BinCustomName { get; set; }
        public int BinActive { get; set; }
        public int CabinetActive { get; set; }
        public int RowActive { get; set; }
        public int ColumnActive { get; set; }
        public string FullLabel => PhysicalAuditLocationLabels.FullLabel(CabinetName,
            PhysicalAuditLocationLabels.Build(RowNumber, ColumnNumber, RowName, ColumnName, BinCustomName));
    }

    private sealed class LocationRow
    {
        public int LocationId { get; set; }
        public int BinId { get; set; }
        public double QtyBase { get; set; }
        public int Active { get; set; }
        public int BinActive { get; set; } = 1;
        public int CabinetActive { get; set; } = 1;
        public int RowActive { get; set; } = 1;
        public int ColumnActive { get; set; } = 1;
        public string CabinetName { get; set; } = string.Empty;
        public int RowNumber { get; set; }
        public int ColumnNumber { get; set; }
        public string? RowName { get; set; }
        public string? ColumnName { get; set; }
        public string? BinCustomName { get; set; }
        public string FullLabel => PhysicalAuditLocationLabels.FullLabel(CabinetName,
            PhysicalAuditLocationLabels.Build(RowNumber, ColumnNumber, RowName, ColumnName, BinCustomName));
    }

    private sealed class AuditRunItemRow
    {
        public double? ExpectedQtyBase { get; set; }
        public double BookQtyBase { get; set; }
        public double? CountedQtyBase { get; set; }
        public string? CountedAt { get; set; }
    }

    private sealed class UnassignedAuditRow
    {
        public double SnapshotQtyBase { get; set; }
        public double ExpectedQtyBase { get; set; }
    }
}

/// <summary>Internal plan/evidence values shared by the transaction services.</summary>
internal sealed class LocationAllocation
{
    public int ProductId { get; set; }
    public int BatchId { get; set; }
    public double QtyBase { get; set; }
    public int? BinId { get; set; }
    public int? LocationId { get; set; }
    public string Direction { get; set; } = "out";
    public string AllocationSource { get; set; } = "system";
    public string DocumentType { get; set; } = string.Empty;
    public string BaseUnit { get; set; } = "unit";
    public double BeforeQtyBase { get; set; }
    public double AfterQtyBase { get; set; }
    public double TotalBefore { get; set; }
    public double TotalAfter { get; set; }
    public double AssignedBefore { get; set; }
    public double AssignedAfter { get; set; }
    public double UnassignedBefore { get; set; }
    public double UnassignedAfter { get; set; }
}
