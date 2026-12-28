using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;
using System.Globalization;

namespace Area11.Core.Services;

public sealed partial class PhysicalAuditService
{
    /// <summary>Persistent active bins for the non-editable Transfer destination dropdown.</summary>
    public ServiceResult<List<PhysicalAuditTransferBinChoice>> TransferBinChoices(User? user, int? cabinetId = null)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                ReadUser(connection, user);
                var rows = _db.Query<PhysicalAuditTransferBinChoice>(connection, @"
SELECT bin.id AS BinId,bin.cabinet_id AS CabinetId,c.name AS CabinetName,
       br.row_number AS RowNumber,bc.column_number AS ColumnNumber,
       br.custom_name AS RowName,bc.custom_name AS ColumnName,bin.custom_name AS CustomName
FROM physical_audit_bins bin
JOIN physical_audit_cabinets c ON c.id=bin.cabinet_id AND c.active=1
JOIN physical_audit_rows br ON br.id=bin.row_id AND br.active=1
JOIN physical_audit_columns bc ON bc.id=bin.column_id AND bc.active=1
WHERE bin.active=1 AND (@cabinetId IS NULL OR bin.cabinet_id=@cabinetId)
ORDER BY c.sort_order,c.name COLLATE NOCASE,br.sort_order,bc.sort_order,bin.id;",
                    new { cabinetId });
                foreach (var row in rows)
                {
                    row.LocationLabel = PhysicalAuditLocationLabels.Build(row.RowNumber, row.ColumnNumber,
                        row.RowName, row.ColumnName, row.CustomName, LocationNameOrder);
                }
                return ServiceResult<List<PhysicalAuditTransferBinChoice>>.Success(rows);
            });
        }
        catch (Exception exception)
        {
            return ReadFailure<List<PhysicalAuditTransferBinChoice>>(_log, "Transfer destinations could not be read.", exception);
        }
    }

    /// <summary>Read-only multi-batch Transfer preview. No bin, quantity, stock, or history row is written.</summary>
    public ServiceResult<PhysicalAuditTransferPreview> PreviewTransfer(User? user, PhysicalAuditTransferInput input)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                var actor = ReadUser(connection, user);
                RequireLocationManager(_permissions, actor);
                RequirePart4NoOpenAudit(connection);
                return ServiceResult<PhysicalAuditTransferPreview>.Success(
                    Part4TransferPreview(BuildTransferPlan(connection, input)));
            });
        }
        catch (Exception exception)
        {
            return ReadFailure<PhysicalAuditTransferPreview>(_log, "The transfer preview could not be read.", exception);
        }
    }

    /// <summary>
    /// Move one or more batches in one immediate transaction. Source rows are reduced first, which
    /// keeps the existing aggregate assignment trigger valid; Total Stock is never updated here.
    /// </summary>
    public ServiceResult<PhysicalAuditTransferPreview> TransferStock(User? user, PhysicalAuditTransferInput input)
    {
        try
        {
            return _db.Tx<ServiceResult<PhysicalAuditTransferPreview>>(connection =>
            {
                var actor = LocationWriteUser(connection, user);
                RequireLocationManager(_permissions, actor);
                RequirePart4NoOpenAudit(connection);
                var plan = BuildTransferPlan(connection, input);
                var stamp = Clock.Now();
                foreach (var line in plan.Lines)
                {
                    WritePart4TransferSource(connection, line, stamp);
                    WritePart4TransferDestination(connection, line, stamp);
                    VerifyPart4TransferInvariant(connection, line);
                    RecordPart4TransferHistory(connection, actor, plan, line);
                }
                return ServiceResult<PhysicalAuditTransferPreview>.Success(Part4TransferPreview(plan));
            });
        }
        catch (Exception exception)
        {
            return WriteFailure<PhysicalAuditTransferPreview>(_log, "The bin transfer could not be saved.", exception);
        }
    }

    private void RequirePart4NoOpenAudit(SqliteConnection connection)
    {
        if (_db.QuerySingle<int?>(connection,
                "SELECT id FROM physical_audit_runs WHERE status='open' ORDER BY id DESC LIMIT 1;") is not null)
            throw new ValidationException(OpenAuditQuantityMessage
                + " Transfer and Adjustment are disabled until the audit is complete or closed.");
    }

    private static User RequirePart4AdjustmentOwner(User actor)
    {
        if (!actor.IsOwner)
            throw new ValidationException("Only the owner can save an Adjustment recount or stock correction.");
        return actor;
    }

    private User Part4AdjustmentWriteUser(SqliteConnection connection, User? user) =>
        RequirePart4AdjustmentOwner(LocationWriteUser(connection, user));

    private User Part4AdjustmentReadUser(SqliteConnection connection, User? user) =>
        RequirePart4AdjustmentOwner(ReadUser(connection, user));

    private Part4TransferPlan BuildTransferPlan(SqliteConnection connection, PhysicalAuditTransferInput? input)
    {
        if (input is null) throw new ValidationException("Open a Transfer draft first.");
        if (input.SourceBinId <= 0 || input.DestinationBinId <= 0)
            throw new ValidationException("Choose a saved source bin and a destination bin from the dropdowns.");
        if (input.SourceBinId == input.DestinationBinId)
            throw new ValidationException("Source and destination must be different bins. Nothing was transferred.");
        var source = EnsureBinById(connection, input.SourceBinId);
        var destination = EnsureBinById(connection, input.DestinationBinId);
        var inputs = input.Lines ?? new List<PhysicalAuditTransferLineInput>();
        if (inputs.Count == 0) throw new ValidationException("Select at least one source batch to transfer.");
        if (inputs.Count > 500) throw new ValidationException("A transfer can contain at most 500 batch lines.");
        var seen = new HashSet<int>();
        var plan = new Part4TransferPlan { Source = source, Destination = destination, Input = input };
        foreach (var line in inputs)
        {
            if (line is null || line.BatchId <= 0)
                throw new ValidationException("Choose an existing batch for every Transfer line.");
            if (!seen.Add(line.BatchId))
                throw new ValidationException("The same batch cannot appear twice in one Transfer. Use one line per batch.");
            if (!double.IsFinite(line.QuantityBase) || line.QuantityBase <= 0)
                throw new ValidationException("Each Transfer quantity must be a real number greater than zero.");
            var batch = ReadPart4Batch(connection, line.BatchId)
                ?? throw new ValidationException("That batch is closed or no longer exists. Refresh and choose again.");
            if (batch.BatchActive != 1 || batch.ProductActive != 1 || batch.TotalStockBase < -QuantityTolerance)
                throw new ValidationException(batch.ProductName + " / " + batch.BatchNo
                    + " cannot be transferred in its current closed or historical-negative state.");
            var sourceRow = _db.QuerySingle<Part4LocationRow>(connection, @"
SELECT id AS LocationId,bin_id AS BinId,batch_id AS BatchId,assigned_qty_base AS AssignedQtyBase,
       active,note,book_qty_base AS BookQtyBase,counted_qty_base AS CountedQtyBase,counted_at AS CountedAt
FROM physical_audit_locations WHERE bin_id=@binId AND batch_id=@batchId AND active=1;",
                new { binId = source.Id, batchId = line.BatchId });
            if (sourceRow is null || sourceRow.AssignedQtyBase <= QuantityTolerance)
                throw new ValidationException(batch.ProductName + " / " + batch.BatchNo
                    + " is not currently assigned to the source bin. Refresh the source bin.");
            if (line.QuantityBase > sourceRow.AssignedQtyBase + QuantityTolerance)
                throw new ValidationException(batch.ProductName + " / " + batch.BatchNo
                    + ": requested " + line.QuantityBase.ToString("0.##", CultureInfo.InvariantCulture)
                    + " exceeds available source quantity " + sourceRow.AssignedQtyBase.ToString("0.##", CultureInfo.InvariantCulture)
                    + ". Nothing was transferred.");
            var destinationRow = _db.QuerySingle<Part4LocationRow>(connection, @"
SELECT id AS LocationId,bin_id AS BinId,batch_id AS BatchId,assigned_qty_base AS AssignedQtyBase,
       active,note,book_qty_base AS BookQtyBase,counted_qty_base AS CountedQtyBase,counted_at AS CountedAt
FROM physical_audit_locations WHERE bin_id=@binId AND batch_id=@batchId;",
                new { binId = destination.Id, batchId = line.BatchId });
            var destinationBefore = destinationRow is { Active: 1 } ? destinationRow.AssignedQtyBase : 0d;
            if (destinationBefore + line.QuantityBase > batch.TotalStockBase + QuantityTolerance)
                throw new ValidationException(batch.ProductName + " / " + batch.BatchNo
                    + ": the destination would exceed Total Stock. Choose a smaller quantity; nothing was transferred.");
            var assignedBefore = _db.QuerySingle<double>(connection, @"
SELECT CAST(COALESCE(SUM(assigned_qty_base),0) AS REAL)
FROM physical_audit_locations WHERE batch_id=@batchId AND active=1;", new { batchId = line.BatchId });
            var sourceBefore = sourceRow.AssignedQtyBase;
            var sourceAfter = Math.Max(0d, sourceBefore - line.QuantityBase);
            var destinationAfter = destinationBefore + line.QuantityBase;
            plan.Lines.Add(new Part4TransferLinePlan
            {
                Input = line, Batch = batch, SourceRow = sourceRow, DestinationRow = destinationRow,
                PlanDestinationId = destination.Id,
                SourceBefore = sourceBefore, SourceAfter = sourceAfter,
                DestinationBefore = destinationBefore, DestinationAfter = destinationAfter,
                TotalBefore = batch.TotalStockBase, TotalAfter = batch.TotalStockBase,
                AssignedBefore = assignedBefore, AssignedAfter = assignedBefore,
                UnassignedBefore = batch.TotalStockBase - assignedBefore,
                UnassignedAfter = batch.TotalStockBase - assignedBefore
            });
        }
        return plan;
    }

    private void WritePart4TransferSource(SqliteConnection connection, Part4TransferLinePlan line, string stamp)
    {
        var row = line.SourceRow ?? throw new ValidationException("The source location changed; refresh and try again.");
        var changed = line.SourceAfter <= QuantityTolerance
            ? _db.Execute(connection, @"
UPDATE physical_audit_locations SET active=0,updated_at=@at
WHERE id=@id AND active=1 AND assigned_qty_base=@before;",
                new { at = stamp, id = row.LocationId, before = line.SourceBefore })
            : _db.Execute(connection, @"
UPDATE physical_audit_locations
SET active=1,assigned_qty_base=@quantity,updated_at=@at
WHERE id=@id AND active=1 AND assigned_qty_base=@before;",
                new { quantity = line.SourceAfter, at = stamp, id = row.LocationId, before = line.SourceBefore });
        if (changed != 1) throw new ValidationException("The source quantity changed before Transfer. Refresh and try again.");
    }

    private void WritePart4TransferDestination(SqliteConnection connection, Part4TransferLinePlan line, string stamp)
    {
        var row = line.DestinationRow;
        if (row is null)
        {
            _db.Execute(connection, @"
INSERT INTO physical_audit_locations
    (bin_id,batch_id,book_qty_base,assigned_qty_base,note,active,created_at,updated_at)
VALUES(@binId,@batchId,@quantity,@quantity,NULL,1,@at,@at);",
                new { binId = line.PlanDestinationId, batchId = line.Batch.BatchId,
                    quantity = line.Input.QuantityBase, at = stamp });
            return;
        }
        var changed = _db.Execute(connection, @"
UPDATE physical_audit_locations
SET active=1,assigned_qty_base=@quantity,updated_at=@at WHERE id=@id;",
            new { quantity = line.DestinationAfter, at = stamp, id = row.LocationId });
        if (changed != 1) throw new ValidationException("The destination location could not be updated; nothing was transferred.");
    }

    private void VerifyPart4TransferInvariant(SqliteConnection connection, Part4TransferLinePlan line)
    {
        var total = _db.QuerySingle<double>(connection,
            "SELECT qty_base FROM batches WHERE id=@id;", new { id = line.Batch.BatchId });
        var assigned = _db.QuerySingle<double>(connection, @"
SELECT CAST(COALESCE(SUM(assigned_qty_base),0) AS REAL)
FROM physical_audit_locations WHERE batch_id=@batchId AND active=1;", new { batchId = line.Batch.BatchId });
        if (Math.Abs(total - line.TotalBefore) > QuantityTolerance
            || Math.Abs(assigned - line.AssignedBefore) > QuantityTolerance)
            throw new ValidationException("Transfer changed Total Stock or combined Assigned quantity unexpectedly; the transaction was rolled back.");
        line.TotalAfter = total;
        line.AssignedAfter = assigned;
        line.UnassignedAfter = total - assigned;
    }

    private void RecordPart4TransferHistory(SqliteConnection connection, User actor,
        Part4TransferPlan plan, Part4TransferLinePlan line)
    {
        var reason = CleanText(plan.Input.Reason, 500);
        var document = CleanText(plan.Input.DocumentReference, 200);
        RecordLocationHistory(connection, actor, plan.Source, "transfer_out", "bin", plan.Source.Id,
            plan.Source.LocationLabel, plan.Source.LocationLabel,
            reason: reason, documentReference: document,
            productId: line.Batch.ProductId, batchId: line.Batch.BatchId,
            quantityBase: -line.Input.QuantityBase,
            sourceBinId: plan.Source.Id, destinationBinId: plan.Destination.Id,
            sourceLabel: plan.Source.FullLabel, destinationLabel: plan.Destination.FullLabel,
            oldFullLabel: plan.Source.FullLabel, newFullLabel: plan.Source.FullLabel);
        RecordLocationHistory(connection, actor, plan.Destination, "transfer_in", "bin", plan.Destination.Id,
            plan.Destination.LocationLabel, plan.Destination.LocationLabel,
            reason: reason, documentReference: document,
            productId: line.Batch.ProductId, batchId: line.Batch.BatchId,
            quantityBase: line.Input.QuantityBase,
            sourceBinId: plan.Source.Id, destinationBinId: plan.Destination.Id,
            sourceLabel: plan.Source.FullLabel, destinationLabel: plan.Destination.FullLabel,
            oldFullLabel: plan.Destination.FullLabel, newFullLabel: plan.Destination.FullLabel);
        _audit.Record(connection, actor, "PhysicalAudit", "stock_transferred", "physical_audit_bins",
            plan.Source.Id.ToString(CultureInfo.InvariantCulture),
            oldValue: line.SourceBefore.ToString("0.##", CultureInfo.InvariantCulture),
            newValue: line.SourceAfter.ToString("0.##", CultureInfo.InvariantCulture),
            details: line.Batch.ProductName + " / " + line.Batch.BatchNo + " · "
                + line.Input.QuantityBase.ToString("0.##", CultureInfo.InvariantCulture) + " → "
                + plan.Destination.FullLabel + ". Total Stock and Unassigned are unchanged.");
    }

    private static PhysicalAuditTransferPreview Part4TransferPreview(Part4TransferPlan plan) => new()
    {
        SourceBinId = plan.Source.Id, DestinationBinId = plan.Destination.Id,
        SourceLabel = plan.Source.FullLabel, DestinationLabel = plan.Destination.FullLabel,
        Lines = plan.Lines.Select(line => new PhysicalAuditTransferLinePreview
        {
            BatchId = line.Batch.BatchId, ProductId = line.Batch.ProductId,
            ProductName = line.Batch.ProductName, BatchNo = line.Batch.BatchNo,
            QuantityBase = line.Input.QuantityBase,
            SourceQuantityBefore = line.SourceBefore, SourceQuantityAfter = line.SourceAfter,
            DestinationQuantityBefore = line.DestinationBefore, DestinationQuantityAfter = line.DestinationAfter,
            TotalStockBefore = line.TotalBefore, TotalStockAfter = line.TotalAfter,
            UnassignedBefore = line.UnassignedBefore, UnassignedAfter = line.UnassignedAfter
        }).ToList()
    };

    /// <summary>Read-only Adjustment projection from a recount quantity; no stock or count is written.</summary>
    public ServiceResult<PhysicalAuditAdjustmentPreview> PreviewAdjustment(User? user, int binId,
        int batchId, double recountedQuantityBase)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                Part4AdjustmentReadUser(connection, user);
                RequirePart4NoOpenAudit(connection);
                var plan = BuildPart4AdjustmentPlan(connection, new PhysicalAuditAdjustmentInput
                {
                    BinId = binId, BatchId = batchId, RecountedQuantityBase = recountedQuantityBase
                }, forWrite: false);
                return ServiceResult<PhysicalAuditAdjustmentPreview>.Success(Part4AdjustmentPreview(plan));
            });
        }
        catch (Exception exception)
        {
            return ReadFailure<PhysicalAuditAdjustmentPreview>(_log, "The Adjustment preview could not be read.", exception);
        }
    }

    /// <summary>
    /// Save only the recount/count fields. This method deliberately never updates assigned quantity,
    /// batches.qty_base, stock_movements, or stock_adjustments; Adjustment is a separate owner action.
    /// </summary>
    public ServiceResult SaveRecount(User? user, int binId, int batchId, double countedQuantityBase, string? note = null)
    {
        try
        {
            return _db.Tx<ServiceResult>(connection =>
            {
                var actor = Part4AdjustmentWriteUser(connection, user);
                RequirePart4NoOpenAudit(connection);
                var plan = BuildPart4AdjustmentPlan(connection, new PhysicalAuditAdjustmentInput
                {
                    BinId = binId, BatchId = batchId, RecountedQuantityBase = countedQuantityBase
                }, forWrite: false);
                var cleanNote = note is null ? null : NullIfEmpty(CleanText(note, 500));
                var stamp = Clock.Now();
                var changed = _db.Execute(connection, @"
UPDATE physical_audit_locations
SET counted_qty_base=@counted,counted_at=@at,counted_by=@by,
    note=CASE WHEN @note IS NULL THEN note ELSE @note END,updated_at=@at
WHERE id=@id AND active=1 AND assigned_qty_base=@old;",
                    new { counted = countedQuantityBase, at = stamp, by = actor.Id, note = cleanNote,
                        id = plan.Location.LocationId, old = plan.OldQuantity });
                if (changed != 1) throw new ValidationException("The bin quantity changed during recount. Refresh and try again.");
                _audit.Record(connection, actor, "PhysicalAudit", "recount_saved", "physical_audit_locations",
                    plan.Location.LocationId.ToString(CultureInfo.InvariantCulture),
                    oldValue: plan.PreviousCountedQuantityBase?.ToString("0.##", CultureInfo.InvariantCulture),
                    newValue: countedQuantityBase.ToString("0.##", CultureInfo.InvariantCulture),
                    details: plan.Bin.FullLabel + " · " + plan.Batch.ProductName + " / " + plan.Batch.BatchNo
                        + ". Recount only: bin quantity, Total Stock and Unassigned were not changed.");
                return ServiceResult.Success();
            });
        }
        catch (Exception exception) { return WriteFailure(_log, "The recount could not be saved.", exception); }
    }

    /// <summary>Owner-only atomic recount Adjustment: bin quantity and Total Stock move by the same delta.</summary>
    public ServiceResult<PhysicalAuditAdjustmentRecord> AdjustStock(User? user, PhysicalAuditAdjustmentInput input)
    {
        try
        {
            return _db.Tx<ServiceResult<PhysicalAuditAdjustmentRecord>>(connection =>
            {
                var actor = Part4AdjustmentWriteUser(connection, user);
                RequirePart4NoOpenAudit(connection);
                var plan = BuildPart4AdjustmentPlan(connection, input, forWrite: true);
                var stamp = Clock.Now();
                var difference = plan.Difference;
                // The existing SQLite triggers inspect the other side of each write. Decrease the
                // location first; increase Total Stock first. This ordering is essential for a
                // fully assigned batch and for an increase larger than the old Unassigned balance.
                if (difference < 0)
                {
                    WritePart4AdjustmentLocation(connection, plan, actor, stamp);
                    WritePart4AdjustmentTotal(connection, plan);
                }
                else
                {
                    WritePart4AdjustmentTotal(connection, plan);
                    WritePart4AdjustmentLocation(connection, plan, actor, stamp);
                }
                VerifyPart4AdjustmentInvariant(connection, plan);
                var movementId = WritePart4AdjustmentLedger(connection, plan, actor, stamp);
                var record = WritePart4AdjustmentRecord(connection, plan, actor, movementId, stamp);
                RecordLocationHistory(connection, actor, plan.Bin,
                    difference < 0 ? "adjustment_decrease" : "adjustment_increase", "bin", plan.Bin.Id,
                    plan.Bin.LocationLabel, plan.Bin.LocationLabel,
                    reason: plan.Reason, documentReference: plan.DocumentReference,
                    productId: plan.Batch.ProductId, batchId: plan.Batch.BatchId,
                    quantityBase: difference, sourceBinId: plan.Bin.Id, destinationBinId: plan.Bin.Id,
                    sourceLabel: plan.Bin.FullLabel, destinationLabel: plan.Bin.FullLabel,
                    oldFullLabel: plan.Bin.FullLabel, newFullLabel: plan.Bin.FullLabel);
                _audit.Record(connection, actor, "PhysicalAudit", "stock_adjusted", "physical_audit_adjustments",
                    record.Id.ToString(CultureInfo.InvariantCulture),
                    oldValue: plan.OldQuantity.ToString("0.##", CultureInfo.InvariantCulture),
                    newValue: plan.NewQuantity.ToString("0.##", CultureInfo.InvariantCulture),
                    details: plan.Reason + " · " + plan.Bin.FullLabel + " · " + plan.Batch.ProductName
                        + " / " + plan.Batch.BatchNo + " · Total Stock "
                        + plan.OldTotal.ToString("0.##", CultureInfo.InvariantCulture) + " → "
                        + plan.NewTotal.ToString("0.##", CultureInfo.InvariantCulture));
                return ServiceResult<PhysicalAuditAdjustmentRecord>.Success(record);
            });
        }
        catch (Exception exception)
        {
            return WriteFailure<PhysicalAuditAdjustmentRecord>(_log, "The stock Adjustment could not be saved.", exception);
        }
    }

    private Part4AdjustmentPlan BuildPart4AdjustmentPlan(SqliteConnection connection,
        PhysicalAuditAdjustmentInput? input, bool forWrite)
    {
        if (input is null) throw new ValidationException("Open an Adjustment draft first.");
        if (input.BinId <= 0 || input.BatchId <= 0)
            throw new ValidationException("Choose a saved bin and a batch before Adjustment.");
        if (!double.IsFinite(input.RecountedQuantityBase) || input.RecountedQuantityBase < 0)
            throw new ValidationException("Recounted quantity must be a real number zero or more.");
        var bin = EnsureBinById(connection, input.BinId);
        var batch = ReadPart4Batch(connection, input.BatchId)
            ?? throw new ValidationException("That batch is closed or no longer exists. Choose an active batch.");
        if (batch.BatchActive != 1 || batch.ProductActive != 1)
            throw new ValidationException("That batch or product is closed. Choose an active batch.");
        var location = _db.QuerySingle<Part4LocationRow>(connection, @"
SELECT id AS LocationId,bin_id AS BinId,batch_id AS BatchId,assigned_qty_base AS AssignedQtyBase,
       active,note,book_qty_base AS BookQtyBase,counted_qty_base AS CountedQtyBase,counted_at AS CountedAt
FROM physical_audit_locations WHERE bin_id=@binId AND batch_id=@batchId;",
            new { binId = bin.Id, batchId = batch.BatchId });
        if (location is null || location.Active != 1)
            throw new ValidationException("Choose a batch currently assigned to this bin. A batch is required.");
        var old = location.AssignedQtyBase;
        if (!double.IsFinite(old) || old < 0)
            throw new ValidationException("The current bin quantity is invalid. Refresh before Adjustment.");
        var expectedOld = input.ExpectedOldQuantityBase ?? old;
        if (!double.IsFinite(expectedOld) || expectedOld < 0
            || Math.Abs(expectedOld - old) > QuantityTolerance)
            throw new ValidationException("The bin quantity changed after the recount preview. Refresh and preview again; nothing was adjusted.");
        var newQuantity = input.RecountedQuantityBase;
        var difference = newQuantity - old;
        if (input.ExpectedDifferenceBase is { } expectedDifference
            && (!double.IsFinite(expectedDifference) || Math.Abs(expectedDifference - difference) > QuantityTolerance))
            throw new ValidationException("The recount difference changed after preview. Preview the current recount again.");
        var oldTotal = batch.TotalStockBase;
        var oldAssigned = _db.QuerySingle<double>(connection, @"
SELECT CAST(COALESCE(SUM(assigned_qty_base),0) AS REAL)
FROM physical_audit_locations WHERE batch_id=@batchId AND active=1;", new { batchId = batch.BatchId });
        var newTotal = oldTotal + difference;
        var newAssigned = oldAssigned + difference;
        var reason = CleanText(input.Reason, 500);
        var document = CleanText(input.DocumentReference, 200);
        if (forWrite)
        {
            if (reason.Length == 0) throw new ValidationException("Give a mandatory reason for this Adjustment. Nothing was changed.");
            if (Math.Abs(difference) <= QuantityTolerance)
                throw new ValidationException("The recount has no difference. Save the recount only, or enter the actual counted quantity.");
            if (newQuantity < 0 || newTotal < -QuantityTolerance || newAssigned < -QuantityTolerance
                || newTotal < newAssigned - QuantityTolerance)
                throw new ValidationException("This Adjustment would make bin quantity, Total Stock, or Assigned stock below zero. Nothing was changed.");
            if (UnitPolicy.RequiresWhole(_db, connection, batch.BaseUnit)
                && (!Qty.IsWhole(newQuantity) || !Qty.IsWhole(Math.Abs(difference))))
                throw new ValidationException(batch.ProductName + ": Adjustment uses whole " + batch.BaseUnit
                    + " units; strength is not a stock division. Nothing was changed.");
            var duplicate = _db.QuerySingle<int?>(connection, @"
SELECT id FROM physical_audit_adjustments
WHERE bin_id=@binId AND batch_id=@batchId AND old_quantity_base=@old AND new_quantity_base=@new;",
                new { binId = bin.Id, batchId = batch.BatchId, old, @new = newQuantity });
            if (duplicate is not null)
                throw new ValidationException("This exact recount difference was already adjusted for this bin and batch. Nothing was changed twice.");
        }
        return new Part4AdjustmentPlan
        {
            Bin = bin, Batch = batch, Location = location, Input = input,
            OldQuantity = old, NewQuantity = newQuantity, Difference = difference,
            OldTotal = oldTotal, NewTotal = newTotal, OldAssigned = oldAssigned, NewAssigned = newAssigned,
            OldUnassigned = oldTotal - oldAssigned, NewUnassigned = newTotal - newAssigned,
            PreviousCountedQuantityBase = location.CountedQtyBase,
            Reason = reason, DocumentReference = document
        };
    }

    private static PhysicalAuditAdjustmentPreview Part4AdjustmentPreview(Part4AdjustmentPlan plan) => new()
    {
        BinId = plan.Bin.Id, BatchId = plan.Batch.BatchId, ProductId = plan.Batch.ProductId,
        ProductName = plan.Batch.ProductName, BatchNo = plan.Batch.BatchNo, BinLabel = plan.Bin.FullLabel,
        OldQuantityBase = plan.OldQuantity, NewQuantityBase = plan.NewQuantity,
        OldTotalStockBase = plan.OldTotal, NewTotalStockBase = plan.NewTotal,
        OldUnassignedBase = plan.OldUnassigned, NewUnassignedBase = plan.NewUnassigned,
        PreviousCountedQuantityBase = plan.PreviousCountedQuantityBase
    };

    private void WritePart4AdjustmentLocation(SqliteConnection connection, Part4AdjustmentPlan plan,
        User actor, string stamp)
    {
        var changed = plan.NewQuantity <= QuantityTolerance
            ? _db.Execute(connection, @"
UPDATE physical_audit_locations
SET active=0,counted_qty_base=@counted,counted_at=@at,counted_by=@by,updated_at=@at
WHERE id=@id AND active=1 AND assigned_qty_base=@old;",
                new { counted = plan.NewQuantity, at = stamp, by = actor.Id,
                    id = plan.Location.LocationId, old = plan.OldQuantity })
            : _db.Execute(connection, @"
UPDATE physical_audit_locations
SET active=1,assigned_qty_base=@quantity,counted_qty_base=@counted,
    counted_at=@at,counted_by=@by,updated_at=@at
WHERE id=@id AND active=1 AND assigned_qty_base=@old;",
                new { quantity = plan.NewQuantity, counted = plan.NewQuantity, at = stamp, by = actor.Id,
                    id = plan.Location.LocationId, old = plan.OldQuantity });
        if (changed != 1) throw new ValidationException("The bin quantity changed before Adjustment. Refresh and try again.");
    }

    private void WritePart4AdjustmentTotal(SqliteConnection connection, Part4AdjustmentPlan plan)
    {
        if (plan.Difference < 0)
        {
            // D-93 remains the single door for every ordinary decrement. The location was already
            // reduced above, so the existing assignment trigger also sees the corrected bin row.
            var after = StockPolicy.Decrease(_db, connection, plan.Batch.ProductId, plan.Batch.BatchId,
                Math.Abs(plan.Difference), plan.Batch.ProductName, plan.Batch.BaseUnit,
                "physical audit Adjustment");
            if (Math.Abs(after - plan.NewTotal) > QuantityTolerance)
                throw new ValidationException("Total Stock did not match the Adjustment preview; nothing was committed.");
            return;
        }
        var changed = _db.Execute(connection, @"
UPDATE batches SET qty_base = qty_base + @qty
WHERE id=@id AND active=1 AND qty_base=@oldTotal;",
            new { qty = plan.Difference, id = plan.Batch.BatchId, oldTotal = plan.OldTotal });
        if (changed != 1) throw new ValidationException("Total Stock changed before Adjustment. Refresh and try again.");
    }

    private void VerifyPart4AdjustmentInvariant(SqliteConnection connection, Part4AdjustmentPlan plan)
    {
        var total = _db.QuerySingle<double>(connection,
            "SELECT qty_base FROM batches WHERE id=@id;", new { id = plan.Batch.BatchId });
        var assigned = _db.QuerySingle<double>(connection, @"
SELECT CAST(COALESCE(SUM(assigned_qty_base),0) AS REAL)
FROM physical_audit_locations WHERE batch_id=@batchId AND active=1;", new { batchId = plan.Batch.BatchId });
        if (Math.Abs(total - plan.NewTotal) > QuantityTolerance
            || Math.Abs(assigned - plan.NewAssigned) > QuantityTolerance
            || total < -QuantityTolerance || assigned < -QuantityTolerance
            || assigned > total + QuantityTolerance)
            throw new ValidationException("Adjustment did not leave bin quantity and Total Stock consistent; the transaction was rolled back.");
        plan.NewTotal = total;
        plan.NewAssigned = assigned;
        plan.NewUnassigned = total - assigned;
    }

    private int WritePart4AdjustmentLedger(SqliteConnection connection, Part4AdjustmentPlan plan,
        User actor, string stamp)
    {
        var note = plan.Reason + " · " + plan.Bin.FullLabel + " · old "
            + plan.OldQuantity.ToString("0.##", CultureInfo.InvariantCulture) + " → new "
            + plan.NewQuantity.ToString("0.##", CultureInfo.InvariantCulture);
        _db.Execute(connection, @"
INSERT INTO stock_movements(product_id,batch_id,type,qty_base,ref_type,ref_code,note,user_id,created_at)
VALUES(@productId,@batchId,'adjust',@difference,'physical_audit',@reference,@note,@userId,@at);",
            new { productId = plan.Batch.ProductId, batchId = plan.Batch.BatchId,
                difference = plan.Difference, reference = "BIN-" + plan.Bin.Id + "-BATCH-" + plan.Batch.BatchId,
                note, userId = actor.Id, at = stamp });
        return (int)_db.NextId(connection);
    }

    private PhysicalAuditAdjustmentRecord WritePart4AdjustmentRecord(SqliteConnection connection,
        Part4AdjustmentPlan plan, User actor, int movementId, string stamp)
    {
        var quantity = Math.Abs(plan.Difference);
        var cost = plan.Batch.CostPaisa > 0 ? plan.Batch.CostPaisa : 0L;
        var value = Calc.Round(quantity * cost);
        _db.Execute(connection, @"
INSERT INTO physical_audit_adjustments(
    bin_id,cabinet_id,batch_id,product_id,actor_id,actor_name,reason,document_reference,
    old_quantity_base,new_quantity_base,difference_qty_base,previous_counted_qty_base,recounted_qty_base,
    old_total_stock_base,new_total_stock_base,movement_id,changed_at)
VALUES(@binId,@cabinetId,@batchId,@productId,@actorId,@actorName,@reason,@document,
    @oldQuantity,@newQuantity,@difference,@previousCounted,@recounted,@oldTotal,@newTotal,@movementId,@at);",
            new { binId = plan.Bin.Id, cabinetId = plan.Bin.CabinetId, batchId = plan.Batch.BatchId,
                productId = plan.Batch.ProductId, actorId = actor.Id, actorName = actor.Name,
                reason = plan.Reason, document = plan.DocumentReference,
                oldQuantity = plan.OldQuantity, newQuantity = plan.NewQuantity, difference = plan.Difference,
                previousCounted = plan.PreviousCountedQuantityBase, recounted = plan.NewQuantity,
                oldTotal = plan.OldTotal, newTotal = plan.NewTotal, movementId, at = stamp });
        var id = (int)_db.NextId(connection);
        _db.Execute(connection, @"
INSERT INTO stock_adjustments(date,product_id,batch_id,direction,qty_base,unit_entered,qty_entered,
                             value_paisa,reason,note,user_id,movement_id,created_at)
VALUES(@at,@productId,@batchId,@direction,@quantity,@unit,@quantity,@value,@reason,@note,@userId,@movementId,@at);",
            new { at = stamp, productId = plan.Batch.ProductId, batchId = plan.Batch.BatchId,
                direction = plan.Difference < 0 ? "out" : "in", quantity,
                unit = plan.Batch.BaseUnit, value, reason = plan.Difference < 0 ? StockService.ReasonCountShort : StockService.ReasonCountExtra,
                note = plan.Reason + " · bin " + plan.Bin.FullLabel, userId = actor.Id, movementId });
        return ReadPart4AdjustmentRecords(connection, id: id).Single();
    }

    /// <summary>Append-only Adjustment history, including actor, time, reason and old/new quantities.</summary>
    public ServiceResult<List<PhysicalAuditAdjustmentRecord>> AdjustmentRecords(User? user,
        int? binId = null, int? batchId = null)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                ReadUser(connection, user);
                return ServiceResult<List<PhysicalAuditAdjustmentRecord>>.Success(
                    ReadPart4AdjustmentRecords(connection, binId, batchId));
            });
        }
        catch (Exception exception)
        {
            return ReadFailure<List<PhysicalAuditAdjustmentRecord>>(_log, "Adjustment history could not be read.", exception);
        }
    }

    private List<PhysicalAuditAdjustmentRecord> ReadPart4AdjustmentRecords(SqliteConnection connection,
        int? binId = null, int? batchId = null, int? id = null)
    {
        var rows = _db.Query<PhysicalAuditAdjustmentRecord>(connection, @"
SELECT a.id,a.bin_id AS BinId,a.cabinet_id AS CabinetId,a.batch_id AS BatchId,a.product_id AS ProductId,
       p.name AS ProductName,b.batch_no AS BatchNo,a.actor_id AS ActorId,a.actor_name AS ActorName,
       a.reason,a.document_reference AS DocumentReference,
       a.old_quantity_base AS OldQuantityBase,a.new_quantity_base AS NewQuantityBase,
       a.difference_qty_base AS DifferenceBase,a.previous_counted_qty_base AS PreviousCountedQuantityBase,
       a.recounted_qty_base AS RecountedQuantityBase,a.old_total_stock_base AS OldTotalStockBase,
       a.new_total_stock_base AS NewTotalStockBase,a.movement_id AS MovementId,a.changed_at AS ChangedAt
FROM physical_audit_adjustments a
JOIN products p ON p.id=a.product_id JOIN batches b ON b.id=a.batch_id
WHERE (@binId IS NULL OR a.bin_id=@binId) AND (@batchId IS NULL OR a.batch_id=@batchId)
  AND (@id IS NULL OR a.id=@id)
ORDER BY a.id DESC LIMIT 1000;", new { binId, batchId, id });
        foreach (var row in rows)
        {
            var bin = BinByIdAny(connection, row.BinId);
            row.BinLabel = bin?.FullLabel ?? ("Bin " + row.BinId.ToString(CultureInfo.InvariantCulture));
        }
        return rows;
    }

    private Part4BatchRow? ReadPart4Batch(SqliteConnection connection, int batchId)
    {
        return _db.QuerySingle<Part4BatchRow>(connection, @"
SELECT b.id AS BatchId,b.product_id AS ProductId,p.name AS ProductName,b.batch_no AS BatchNo,
       b.qty_base AS TotalStockBase,b.active AS BatchActive,p.active AS ProductActive,
       p.base_unit AS BaseUnit,p.cost_paisa AS CostPaisa,
       CASE WHEN b.retail_paisa>0 THEN b.retail_paisa ELSE p.retail_paisa END AS RetailPaisa
FROM batches b JOIN products p ON p.id=b.product_id WHERE b.id=@id;", new { id = batchId });
    }

    private sealed class Part4LocationRow
    {
        public int LocationId { get; set; }
        public int BinId { get; set; }
        public int BatchId { get; set; }
        public double AssignedQtyBase { get; set; }
        public int Active { get; set; }
        public string? Note { get; set; }
        public double BookQtyBase { get; set; }
        public double? CountedQtyBase { get; set; }
        public string? CountedAt { get; set; }
    }

    private sealed class Part4BatchRow
    {
        public int BatchId { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string BatchNo { get; set; } = string.Empty;
        public double TotalStockBase { get; set; }
        public int BatchActive { get; set; }
        public int ProductActive { get; set; }
        public string BaseUnit { get; set; } = string.Empty;
        public long CostPaisa { get; set; }
        public long RetailPaisa { get; set; }
    }

    private sealed class Part4TransferPlan
    {
        public PhysicalAuditTransferInput Input { get; set; } = new();
        public PhysicalAuditBin Source { get; set; } = new();
        public PhysicalAuditBin Destination { get; set; } = new();
        public List<Part4TransferLinePlan> Lines { get; set; } = new();
    }

    private sealed class Part4TransferLinePlan
    {
        public PhysicalAuditTransferLineInput Input { get; set; } = new();
        public Part4BatchRow Batch { get; set; } = new();
        public Part4LocationRow? SourceRow { get; set; }
        public Part4LocationRow? DestinationRow { get; set; }
        public int PlanDestinationId { get; set; }
        public double SourceBefore { get; set; }
        public double SourceAfter { get; set; }
        public double DestinationBefore { get; set; }
        public double DestinationAfter { get; set; }
        public double TotalBefore { get; set; }
        public double TotalAfter { get; set; }
        public double AssignedBefore { get; set; }
        public double AssignedAfter { get; set; }
        public double UnassignedBefore { get; set; }
        public double UnassignedAfter { get; set; }
    }

    private sealed class Part4AdjustmentPlan
    {
        public PhysicalAuditAdjustmentInput Input { get; set; } = new();
        public PhysicalAuditBin Bin { get; set; } = new();
        public Part4BatchRow Batch { get; set; } = new();
        public Part4LocationRow Location { get; set; } = new();
        public double OldQuantity { get; set; }
        public double NewQuantity { get; set; }
        public double Difference { get; set; }
        public double OldTotal { get; set; }
        public double NewTotal { get; set; }
        public double OldAssigned { get; set; }
        public double NewAssigned { get; set; }
        public double OldUnassigned { get; set; }
        public double NewUnassigned { get; set; }
        public double? PreviousCountedQuantityBase { get; set; }
        public string Reason { get; set; } = string.Empty;
        public string DocumentReference { get; set; } = string.Empty;
    }
}
