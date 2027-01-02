using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;
using System.Globalization;

namespace Area11.Core.Services;

public sealed partial class PhysicalAuditService
{
    private const string LocationSelect = @"
SELECT l.id AS LocationId,l.bin_id AS BinId,bin.cabinet_id AS CabinetId,c.name AS CabinetName,
       br.row_number AS RowNumber,bc.column_number AS ColumnNumber,
       br.custom_name AS RowName,bc.custom_name AS ColumnName,bin.custom_name AS CustomName,
       b.id AS BatchId,p.id AS ProductId,p.name AS ProductName,b.batch_no AS BatchNo,b.expiry_date AS ExpiryDate,
       l.assigned_qty_base AS BookQtyBase,l.assigned_qty_base AS AssignedQtyBase,l.book_qty_base AS AuditBookQtyBase,
       l.counted_qty_base AS CountedQtyBase,
       CASE WHEN l.counted_qty_base IS NULL THEN NULL ELSE l.counted_qty_base-l.assigned_qty_base END AS VarianceQtyBase,
       l.counted_at AS CountedAt,l.counted_by AS CountedById,u.name AS CountedBy,l.note AS Note
FROM physical_audit_locations l
JOIN physical_audit_bins bin ON bin.id=l.bin_id
JOIN physical_audit_cabinets c ON c.id=bin.cabinet_id
JOIN physical_audit_rows br ON br.id=bin.row_id
JOIN physical_audit_columns bc ON bc.id=bin.column_id
JOIN batches b ON b.id=l.batch_id JOIN products p ON p.id=b.product_id
LEFT JOIN users u ON u.id=l.counted_by
WHERE l.active=1 AND b.active=1 AND p.active=1
  AND bin.active=1 AND c.active=1 AND br.active=1 AND bc.active=1";

    public ServiceResult CreateCabinet(User? user, string name, int rows, int columns)
    {
        try
        {
            return _db.Tx<ServiceResult>(connection =>
            {
                var actor = WriteUser(connection, user);
                OwnerOnly(actor);
                RequireNoOpenAudit(connection);
                var cleanName = CleanText(name, 100);
                if (cleanName.Length == 0) throw new ValidationException("Give the cabinet a name.");
                if (_db.QuerySingle<int?>(connection,
                        "SELECT id FROM physical_audit_cabinets WHERE name=@name COLLATE NOCASE;", new { name = cleanName }) is not null)
                    throw new ValidationException("A cabinet with that name already exists.");
                ValidateDimensions(rows, columns);
                var stamp = Clock.Now();
                _db.Execute(connection, @"
INSERT INTO physical_audit_cabinets(name,sort_order,active,created_at,updated_at)
VALUES(@name,(SELECT IFNULL(MAX(sort_order),-1)+1 FROM physical_audit_cabinets),1,@at,@at);",
                    new { name = cleanName, at = stamp });
                var cabinetId = (int)_db.NextId(connection);
                InsertDimensions(connection, cabinetId, rows, columns);
                _audit.Record(connection, actor, "PhysicalAudit", "cabinet_created", "physical_audit_cabinets",
                    cabinetId.ToString(CultureInfo.InvariantCulture), newValue: cleanName + " · " + rows + " rows × " + columns + " columns");
                return ServiceResult.Success();
            });
        }
        catch (Exception exception) { return WriteFailure(_log, "The audit cabinet could not be created.", exception); }
    }

    /// <summary>
    /// Legacy contiguous resize/rename. Soft-removed coordinates are never silently resurrected;
    /// use the explicit layout editor for additions and removals instead.
    /// </summary>
    public ServiceResult UpdateCabinet(User? user, int cabinetId, string? name, int rows, int columns)
    {
        try
        {
            return _db.Tx<ServiceResult>(connection =>
            {
                var actor = WriteUser(connection, user);
                OwnerOnly(actor);
                RequireNoOpenAudit(connection);
                if (cabinetId <= 0 || _db.QuerySingle<int?>(connection,
                        "SELECT id FROM physical_audit_cabinets WHERE id=@id;", new { id = cabinetId }) is null)
                    throw new ValidationException("That cabinet no longer exists.");
                var cleanName = CleanText(name, 100);
                if (cleanName.Length == 0) throw new ValidationException("Give the cabinet a name.");
                if (_db.QuerySingle<int?>(connection,
                        "SELECT id FROM physical_audit_cabinets WHERE name=@name COLLATE NOCASE AND id<>@id;",
                        new { name = cleanName, id = cabinetId }) is not null)
                    throw new ValidationException("Another cabinet already uses that name.");
                ValidateDimensions(rows, columns);
                // Legacy resize uses contiguous coordinates. Never silently report success while
                // leaving a soft-removed coordinate inactive, and never fill a skipped number by
                // resurrecting it. The popup's explicit Add workflow owns that decision.
                if (LoadLayoutDimensions(connection, cabinetId, "row")
                    .Any(item => !item.Active && item.Number <= rows))
                    throw new ValidationException("That resize would reactivate a removed row. Use Edit Columns & Rows; skipped numbers are not filled.");
                if (LoadLayoutDimensions(connection, cabinetId, "column")
                    .Any(item => !item.Active && item.Number <= columns))
                    throw new ValidationException("That resize would reactivate a removed column. Use Edit Columns & Rows; skipped numbers are not filled.");
                var oldCabinetName = _db.QuerySingle<string>(connection,
                    "SELECT name FROM physical_audit_cabinets WHERE id=@id;", new { id = cabinetId })
                    ?? throw new ValidationException("That cabinet no longer exists.");
                var binsBeforeRename = string.Equals(oldCabinetName, cleanName, StringComparison.Ordinal)
                    ? new List<int>()
                    : _db.Query<int>(connection, "SELECT id FROM physical_audit_bins WHERE cabinet_id=@id ORDER BY id;",
                        new { id = cabinetId });
                var binsBefore = binsBeforeRename.Select(id => BinByIdAny(connection, id))
                    .Where(bin => bin is not null).Cast<PhysicalAuditBin>().ToList();
                var stamp = Clock.Now();
                _db.Execute(connection,
                    "UPDATE physical_audit_cabinets SET name=@name,updated_at=@at WHERE id=@id;",
                    new { name = cleanName, at = stamp, id = cabinetId });
                foreach (var dimension in LoadLayoutDimensions(connection, cabinetId, "row")
                             .Where(item => item.Active && item.Number > rows))
                    EnsureDimensionRemovable(connection, cabinetId, "row", dimension.Id,
                        LoadLayoutDimensions(connection, cabinetId, "row"));
                foreach (var dimension in LoadLayoutDimensions(connection, cabinetId, "column")
                             .Where(item => item.Active && item.Number > columns))
                    EnsureDimensionRemovable(connection, cabinetId, "column", dimension.Id,
                        LoadLayoutDimensions(connection, cabinetId, "column"));
                SyncDimensions(connection, cabinetId, rows, columns);
                foreach (var before in binsBefore)
                {
                    var after = BinByIdAny(connection, before.Id)
                        ?? throw new ValidationException("A bin changed during the cabinet rename; refresh and try again.");
                    RecordLocationHistory(connection, actor, after, "rename_cabinet", "cabinet", cabinetId,
                        before.LocationLabel, after.LocationLabel,
                        oldFullLabel: PhysicalAuditLocationLabels.FullLabel(oldCabinetName, before.LocationLabel),
                        newFullLabel: PhysicalAuditLocationLabels.FullLabel(cleanName, after.LocationLabel),
                        reason: "Owner cabinet rename; stable bin identity and old run labels retained.");
                }
                _audit.Record(connection, actor, "PhysicalAudit", "cabinet_layout_changed", "physical_audit_cabinets",
                    cabinetId.ToString(CultureInfo.InvariantCulture), newValue: cleanName + " · " + rows + " rows × " + columns + " columns",
                    details: "Removed dimensions are deactivated, not deleted; existing bins, ticks, dates and run snapshots are retained.");
                return ServiceResult.Success();
            });
        }
        catch (Exception exception) { return WriteFailure(_log, "The audit cabinet layout could not be changed.", exception); }
    }

    /// <summary>Rename only the cabinet label. Grid coordinates, bins, ticks and history are untouched.</summary>
    public ServiceResult RenameCabinet(User? user, int cabinetId, string? name)
    {
        try
        {
            return _db.Tx<ServiceResult>(connection =>
            {
                var actor = OwnerOnly(WriteUser(connection, user));
                RequireNoOpenAudit(connection);
                if (cabinetId <= 0 || _db.QuerySingle<int?>(connection,
                        "SELECT id FROM physical_audit_cabinets WHERE id=@id AND active=1;",
                        new { id = cabinetId }) is null)
                    throw new ValidationException("That cabinet is not active or no longer exists.");
                var cleanName = CleanText(name, 100);
                if (cleanName.Length == 0) throw new ValidationException("Give the cabinet a name.");
                if (_db.QuerySingle<int?>(connection,
                        "SELECT id FROM physical_audit_cabinets WHERE name=@name COLLATE NOCASE AND id<>@id;",
                        new { name = cleanName, id = cabinetId }) is not null)
                    throw new ValidationException("Another cabinet already uses that name.");
                var oldName = _db.QuerySingle<string>(connection,
                    "SELECT name FROM physical_audit_cabinets WHERE id=@id;", new { id = cabinetId })
                    ?? throw new ValidationException("That cabinet no longer exists.");
                if (string.Equals(oldName, cleanName, StringComparison.Ordinal)) return ServiceResult.Success();

                var before = _db.Query<int>(connection,
                        "SELECT id FROM physical_audit_bins WHERE cabinet_id=@id ORDER BY id;", new { id = cabinetId })
                    .Select(id => BinByIdAny(connection, id)).Where(bin => bin is not null)
                    .Cast<PhysicalAuditBin>().ToList();
                _db.Execute(connection, "UPDATE physical_audit_cabinets SET name=@name,updated_at=@at WHERE id=@id;",
                    new { name = cleanName, at = Clock.Now(), id = cabinetId });
                foreach (var oldBin in before)
                {
                    var after = BinByIdAny(connection, oldBin.Id)
                        ?? throw new ValidationException("A bin changed during the cabinet rename; refresh and try again.");
                    RecordLocationHistory(connection, actor, after, "rename_cabinet", "cabinet", cabinetId,
                        oldBin.LocationLabel, after.LocationLabel,
                        oldFullLabel: PhysicalAuditLocationLabels.FullLabel(oldName, oldBin.LocationLabel),
                        newFullLabel: PhysicalAuditLocationLabels.FullLabel(cleanName, after.LocationLabel),
                        reason: "Owner cabinet rename; stable bin identity and old run labels retained.");
                }
                _audit.Record(connection, actor, "PhysicalAudit", "cabinet_renamed", "physical_audit_cabinets",
                    cabinetId.ToString(CultureInfo.InvariantCulture), oldValue: oldName, newValue: cleanName);
                return ServiceResult.Success();
            });
        }
        catch (Exception exception) { return WriteFailure(_log, "The cabinet name could not be changed.", exception); }
    }

    /// <summary>
    /// Owner-only cabinet close/reopen. Closing deactivates exact-zero current assignments and
    /// marks only active bins as cabinet-caused closes. Reopening restores just that subset;
    /// independently closed bins and every old product-to-bin assignment remain untouched.
    /// </summary>
    public ServiceResult SetCabinetActive(User? user, int cabinetId, bool active)
    {
        try
        {
            return _db.Tx<ServiceResult>(connection =>
            {
                var actor = WriteUser(connection, user);
                OwnerOnly(actor);
                RequireNoOpenAudit(connection);
                var current = _db.QuerySingle<int?>(connection,
                    "SELECT active FROM physical_audit_cabinets WHERE id=@id;", new { id = cabinetId })
                    ?? throw new ValidationException("That cabinet no longer exists.");
                var wanted = active ? 1 : 0;
                if (current == wanted) return ServiceResult.Success();

                var stamp = Clock.Now();
                if (!active)
                {
                    LocationCloseGuard.RequireCabinetClose(_db, connection, cabinetId);
                    LocationCloseGuard.DeactivateZeroRows(_db, connection,
                        "AND bin.cabinet_id=@cabinetId", new { cabinetId }, actor,
                        "Cabinet closed; zero-quantity assignments retained as inactive evidence.");
                }

                var bins = _db.Query<int>(connection,
                    "SELECT id FROM physical_audit_bins WHERE cabinet_id=@id ORDER BY id;",
                    new { id = cabinetId })
                    .Select(id => BinByIdAny(connection, id))
                    .Where(bin => bin is not null).Cast<PhysicalAuditBin>().ToList();
                var changed = _db.Execute(connection,
                    "UPDATE physical_audit_cabinets SET active=@active,updated_at=@at WHERE id=@id AND active=@current;",
                    new { active = wanted, current, at = stamp, id = cabinetId });
                if (changed != 1) throw new ValidationException("That cabinet changed before its state could be saved.");

                if (!active)
                {
                    foreach (var bin in bins.Where(bin => bin.Active))
                    {
                        var binChanged = _db.Execute(connection, @"
UPDATE physical_audit_bins SET active=0,close_reason='cabinet',updated_at=@at
WHERE id=@id AND active=1;", new { at = stamp, id = bin.Id });
                        if (binChanged != 1) throw new ValidationException("A cabinet bin changed before its state could be saved.");
                        var after = BinByIdAny(connection, bin.Id) ?? bin;
                        RecordLocationHistory(connection, actor, after, "bin_closed_by_cabinet", "bin", bin.Id,
                            bin.LocationLabel, after.LocationLabel,
                            reason: "Closed because its cabinet closed; reopening the cabinet may restore this bin state only. Old assignments remain inactive.");
                    }
                }
                else
                {
                    // Only bins closed solely by this cabinet are eligible. A bin marked 'bin'
                    // was independently closed and stays closed across cabinet reopening.
                    var restored = _db.Query<int>(connection, @"
SELECT id FROM physical_audit_bins
WHERE cabinet_id=@id AND active=0 AND close_reason='cabinet' ORDER BY id;", new { id = cabinetId });
                    foreach (var binId in restored)
                    {
                        var before = BinByIdAny(connection, binId)
                            ?? throw new ValidationException("A cabinet bin changed before it could be reopened.");
                        if (!BinParentIsUsable(connection, binId))
                            throw new ValidationException("A cabinet-caused bin still has a closed row or column. Restore that parent first; the cabinet and all bin states remain unchanged.");
                        var binChanged = _db.Execute(connection, @"
UPDATE physical_audit_bins SET active=1,close_reason=NULL,updated_at=@at
WHERE id=@id AND active=0 AND close_reason='cabinet';", new { at = stamp, id = binId });
                        if (binChanged != 1) throw new ValidationException("A cabinet bin changed before it could be reopened.");
                        var after = BinByIdAny(connection, binId) ?? before;
                        RecordLocationHistory(connection, actor, after, "bin_reopened_with_cabinet", "bin", binId,
                            before.LocationLabel, after.LocationLabel,
                            reason: "Reopened with its cabinet. Old product-to-bin assignments were not reactivated.");
                    }
                }

                _audit.Record(connection, actor, "PhysicalAudit", active ? "cabinet_restored" : "cabinet_removed",
                    "physical_audit_cabinets", cabinetId.ToString(CultureInfo.InvariantCulture),
                    oldValue: current == 1 ? "active" : "closed",
                    newValue: active
                        ? "active; cabinet-caused bins reopened; independent bin closures and old assignments retained"
                        : "closed; zero-quantity evidence retained and active bins marked cabinet-caused",
                    details: "Closing is not deletion. Reopening never restores old location assignments automatically.");
                return ServiceResult.Success();
            });
        }
        catch (Exception exception) { return WriteFailure(_log, "The audit cabinet could not be changed.", exception); }
    }

    /// <summary>Owner-only bin close/reopen. No stock or old location row is reactivated.</summary>
    public ServiceResult SetBinActive(User? user, int binId, bool active)
    {
        try
        {
            return _db.Tx<ServiceResult>(connection =>
            {
                var actor = WriteUser(connection, user);
                OwnerOnly(actor);
                RequireNoOpenAudit(connection);
                var bin = BinByIdAny(connection, binId)
                    ?? throw new ValidationException("That bin no longer exists.");
                var wanted = active ? 1 : 0;
                var parentUsable = BinParentIsUsable(connection, binId);
                if (!bin.Active && active && !parentUsable)
                    throw new ValidationException("That bin's cabinet, row, or column is closed. Reopen the parent before reopening this bin; no state or stock was changed.");
                var closeReason = _db.QuerySingle<string?>(connection,
                    "SELECT close_reason FROM physical_audit_bins WHERE id=@id;", new { id = binId });
                if (!bin.Active && !active && string.Equals(closeReason, "cabinet", StringComparison.Ordinal))
                {
                    // An explicit second close is the owner's choice to keep this bin closed even
                    // after its cabinet reopens. Do not let the old cabinet reason restore it.
                    var reasonChanged = _db.Execute(connection, @"
UPDATE physical_audit_bins SET close_reason='bin',updated_at=@at
WHERE id=@id AND active=0 AND close_reason='cabinet';", new { at = Clock.Now(), id = binId });
                    if (reasonChanged != 1) throw new ValidationException("That bin changed before its independent closure could be saved.");
                    var independent = BinByIdAny(connection, binId) ?? bin;
                    RecordLocationHistory(connection, actor, independent, "bin_closed_independently", "bin", binId,
                        bin.LocationLabel, independent.LocationLabel,
                        reason: "Owner explicitly kept this bin closed independently; cabinet reopening will not reopen it. Old assignments remain inactive.");
                    _audit.Record(connection, actor, "PhysicalAudit", "bin_closed", "physical_audit_bins",
                        binId.ToString(CultureInfo.InvariantCulture), oldValue: "closed by cabinet",
                        newValue: "closed independently; cabinet reopening will not restore it");
                    return ServiceResult.Success();
                }
                if ((bin.Active ? 1 : 0) == wanted) return ServiceResult.Success();

                var stamp = Clock.Now();
                if (!active)
                {
                    LocationCloseGuard.RequireBinClose(_db, connection, binId);
                    LocationCloseGuard.DeactivateZeroRows(_db, connection,
                        "AND bin.id=@binId", new { binId }, actor,
                        "Bin closed independently; zero-quantity assignments retained as inactive evidence.");
                }
                var changed = _db.Execute(connection, @"
UPDATE physical_audit_bins SET active=@active,
    close_reason=CASE WHEN @active=0 THEN 'bin' ELSE NULL END,updated_at=@at
WHERE id=@id AND active=@current;", new { active = wanted, current = bin.Active ? 1 : 0, at = stamp, id = binId });
                if (changed != 1) throw new ValidationException("That bin changed before its state could be saved.");
                var after = BinByIdAny(connection, binId) ?? bin;
                RecordLocationHistory(connection, actor, after, active ? "bin_restored" : "bin_closed", "bin", binId,
                    bin.LocationLabel, after.LocationLabel,
                    reason: active
                        ? "Owner explicitly reopened this bin; old location assignments were not restored."
                        : "Owner explicitly closed this empty bin; zero-quantity evidence and history retained.");
                _audit.Record(connection, actor, "PhysicalAudit", active ? "bin_restored" : "bin_closed",
                    "physical_audit_bins", binId.ToString(CultureInfo.InvariantCulture),
                    oldValue: bin.Active ? "active" : "closed",
                    newValue: active ? "active; old location assignments were not restored" : "closed independently; history retained",
                    details: "Closing is not deletion. Reopening does not restore old location assignments.");
                return ServiceResult.Success();
            });
        }
        catch (Exception exception) { return WriteFailure(_log, "The audit bin could not be changed.", exception); }
    }

    /// <summary>Materialize a blank cell only when the owner first uses it.</summary>
    public ServiceResult EnsureBin(User? user, int cabinetId, int rowNumber, int columnNumber)
    {
        try
        {
            return _db.Tx<ServiceResult>(connection =>
            {
                var actor = OwnerOnly(WriteUser(connection, user));
                // Preparing a previously transient cell is a layout write too. Once a run is open,
                // only bins already in that run's snapshot may be used; never add a new bin behind
                // the owner's back. Assignment/tick/count to an existing snapshot bin is separate.
                RequireNoOpenAudit(connection);
                var rowExists = _db.QuerySingle<int?>(connection,
                    "SELECT id FROM physical_audit_rows WHERE cabinet_id=@cabinetId AND row_number=@number AND active=1;",
                    new { cabinetId, number = rowNumber }) is not null;
                var columnExists = _db.QuerySingle<int?>(connection,
                    "SELECT id FROM physical_audit_columns WHERE cabinet_id=@cabinetId AND column_number=@number AND active=1;",
                    new { cabinetId, number = columnNumber }) is not null;
                if (!rowExists || !columnExists)
                {
                    if (_db.QuerySingle<int?>(connection,
                            "SELECT id FROM physical_audit_runs WHERE status='open' LIMIT 1;") is not null)
                        throw new ValidationException(OpenAuditLayoutMessage);
                    throw new ValidationException("Use Add Row or Add Column in Edit Columns & Rows before preparing this cell.");
                }
                var binId = EnsureBinByCoordinates(connection, cabinetId, rowNumber, columnNumber);
                var bin = BinByIdAny(connection, binId)
                    ?? throw new ValidationException("The new bin could not be verified.");
                if (bin.Id > 0 && _db.QuerySingle<int?>(connection,
                        "SELECT id FROM physical_audit_location_history WHERE bin_id=@binId AND operation='create';",
                        new { binId }) is null)
                {
                    RecordLocationHistory(connection, actor, bin, "create", "bin", bin.Id,
                        string.Empty, bin.LocationLabel, newCustomName: bin.CustomName,
                        reason: "Owner prepared a physical bin; numeric coordinates retained.",
                        destinationBinId: bin.Id, destinationLabel: bin.FullLabel);
                }
                return ServiceResult.Success();
            });
        }
        catch (Exception exception) { return WriteFailure(_log, "The audit bin could not be prepared.", exception); }
    }

    public ServiceResult AssignStock(User? user, PhysicalAuditLocationInput input)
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
                if (input is null) throw new ValidationException("Choose a batch and bin first.");
                if (input.BatchId <= 0) throw new ValidationException("Choose a medicine batch first.");
                var bin = EnsureBinById(connection, input.BinId);
                var batch = _db.QuerySingle<PhysicalAuditItem>(connection, @"
SELECT b.id AS BatchId,p.id AS ProductId,p.name AS ProductName,b.batch_no AS BatchNo,b.expiry_date AS ExpiryDate,
       b.qty_base AS BookQtyBase,b.qty_base AS TotalStockBase,
       CAST(COALESCE((SELECT SUM(l.assigned_qty_base) FROM physical_audit_locations l WHERE l.batch_id=b.id AND l.active=1),0) AS REAL) AS AssignedStockBase,
       CAST(b.qty_base-COALESCE((SELECT SUM(l.assigned_qty_base) FROM physical_audit_locations l WHERE l.batch_id=b.id AND l.active=1),0) AS REAL) AS UnassignedQtyBase
FROM batches b JOIN products p ON p.id=b.product_id
WHERE b.id=@id AND b.active=1 AND p.active=1;", new { id = input.BatchId })
                    ?? throw new ValidationException("That medicine batch is not active.");
                if (input.AssignedQtyBase is not null && input.BookQtyBase is not null
                    && Math.Abs(input.AssignedQtyBase.Value - input.BookQtyBase.Value) > QuantityTolerance)
                    throw new ValidationException("Assigned quantity and its compatibility Book quantity must agree.");
                var book = input.AssignedQtyBase ?? input.BookQtyBase ?? batch.UnassignedQtyBase;
                if (!double.IsFinite(book) || book < 0) throw new ValidationException("Assigned quantity must be zero or more.");
                if (book > 0 && DateTime.TryParseExact(batch.ExpiryDate?.Trim() ?? string.Empty, "yyyy-MM-dd",
                        System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var expiry)
                    && expiry < Day(DateText(null)) && !input.ConfirmExpired)
                    throw new ValidationException(batch.ProductName + " / " + batch.BatchNo
                        + " is EXPIRED. Confirm the expired batch explicitly before assigning it; nothing was saved.");
                var note = CleanText(input.Note, 500);
                var existingLocationId = _db.QuerySingle<int?>(connection,
                    "SELECT id FROM physical_audit_locations WHERE bin_id=@binId AND batch_id=@batchId;",
                    new { binId = bin.Id, batchId = input.BatchId });
                var existingLocationActive = existingLocationId is null ? 0 : _db.QuerySingle<int>(connection,
                    "SELECT active FROM physical_audit_locations WHERE id=@id;", new { id = existingLocationId });
                if (existingLocationId is not null && existingLocationActive == 1)
                    throw new ValidationException("That batch is already assigned to this bin.");
                var alreadyAssigned = _db.QuerySingle<double>(connection,
                    "SELECT CAST(COALESCE(SUM(assigned_qty_base),0) AS REAL) FROM physical_audit_locations WHERE batch_id=@batchId AND active=1;",
                    new { batchId = input.BatchId });
                // Zero is evidence, not a new positive assignment. In particular, do not turn a
                // historical negative batch into an over-assignment rule while reactivating it.
                if (book > 0 && (book > batch.TotalStockBase || alreadyAssigned + book > batch.TotalStockBase))
                    throw new ValidationException("Assigned quantity cannot exceed the active batch Total Stock; Unassigned would be negative.");
                var stamp = Clock.Now();
                int locationId;
                if (existingLocationId is int reusedLocationId)
                {
                    // A previous product-editor replacement left evidence, not a current assignment.
                    // Reactivate that stable row and retain its old book/count fields for review.
                    _db.Execute(connection, @"
UPDATE physical_audit_locations
SET active=1,assigned_qty_base=@book,note=@note,updated_at=@at WHERE id=@id;",
                        new { book, note = NullIfEmpty(note), at = stamp, id = reusedLocationId });
                    locationId = reusedLocationId;
                }
                else
                {
                    _db.Execute(connection, @"
INSERT INTO physical_audit_locations(bin_id,batch_id,book_qty_base,assigned_qty_base,note,active,created_at,updated_at)
VALUES(@binId,@batchId,@book,@book,@note,1,@at,@at);",
                        new { binId = bin.Id, batchId = input.BatchId, book, note = NullIfEmpty(note), at = stamp });
                    locationId = (int)_db.NextId(connection);
                }
                var openRunId = _db.QuerySingle<int?>(connection,
                    "SELECT id FROM physical_audit_runs WHERE status='open' ORDER BY id DESC LIMIT 1;");
                if (openRunId.HasValue)
                {
                    var run = LoadRun(connection, openRunId.Value)
                        ?? throw new ValidationException("The open audit run could not be read.");
                    var locations = ReadLocations(connection, " AND l.id=@locationId", new { locationId });
                    if (locations.Count != 1)
                        throw new ValidationException("The new batch location could not be verified.");
                    UpsertRunBin(connection, run, bin, bin.Checked, bin.Note,
                        bin.CheckedAt ?? stamp, bin.CheckedById);
                    UpsertRunItem(connection, run, bin, locations[0], null, stamp, null, note);
                }
                RecordLocationHistory(connection, actor, bin, "assign", "bin", bin.Id,
                    string.Empty, bin.LocationLabel, newCustomName: bin.CustomName,
                    reason: input.Reason ?? note, documentReference: input.DocumentReference,
                    productId: batch.ProductId, batchId: batch.BatchId, quantityBase: book,
                    destinationBinId: bin.Id, destinationLabel: bin.FullLabel);
                _audit.Record(connection, actor, "PhysicalAudit", "stock_assigned", "products",
                    batch.ProductId.ToString(CultureInfo.InvariantCulture),
                    newValue: batch.BatchNo + " · " + book.ToString("0.##", CultureInfo.InvariantCulture),
                    details: "Bin " + bin.FullLabel + "; location " + locationId.ToString(CultureInfo.InvariantCulture)
                        + ". Total Stock is unchanged; quantity moved from Unassigned to this bin.");
                return ServiceResult.Success();
            });
        }
        catch (Exception exception) { return WriteFailure(_log, "The batch could not be assigned to the bin.", exception); }
    }

    public ServiceResult SetBinChecked(
        User? user, int binId, bool @checked, string? note = null, int? runId = null, string? runDate = null)
    {
        try
        {
            return _db.Tx<ServiceResult>(connection =>
            {
                var actor = WriteUser(connection, user);
                var bin = EnsureBinById(connection, binId);
                var cleanNote = CleanText(note, 500);
                var run = ResolveRun(connection, actor, runId, runDate);
                var stamp = Clock.Now();
                _db.Execute(connection, @"
UPDATE physical_audit_bins SET checked=@checked,checked_at=@at,checked_by=@by,note=@note,updated_at=@at WHERE id=@id;",
                    new { @checked = @checked ? 1 : 0, at = @checked ? stamp : (string?)null,
                        by = @checked ? actor.Id : (int?)null, note = NullIfEmpty(cleanNote), id = bin.Id });
                UpsertRunBin(connection, run, bin, @checked, cleanNote, stamp, actor.Id);
                _audit.Record(connection, actor, "PhysicalAudit", @checked ? "bin_checked" : "bin_unchecked",
                    "physical_audit_bins", bin.Id.ToString(CultureInfo.InvariantCulture),
                    newValue: (@checked ? "checked" : "unchecked") + " · " + bin.FullLabel,
                    details: "Run " + run.Code + " · " + run.RunDate);
                return ServiceResult.Success();
            });
        }
        catch (Exception exception) { return WriteFailure(_log, "The bin tick could not be saved.", exception); }
    }

    public ServiceResult SaveBinCounts(
        User? user, int binId, IReadOnlyList<PhysicalAuditCountInput>? counts, string? note = null,
        int? runId = null, string? runDate = null)
    {
        try
        {
            return _db.Tx<ServiceResult>(connection =>
            {
                var actor = WriteUser(connection, user);
                var bin = EnsureBinById(connection, binId);
                var inputs = counts ?? new List<PhysicalAuditCountInput>();
                var byLocation = new Dictionary<int, PhysicalAuditCountInput>();
                foreach (var input in inputs)
                {
                    if (input is null || input.LocationId <= 0) throw new ValidationException("A count row is missing its location.");
                    if (!byLocation.TryAdd(input.LocationId, input)) throw new ValidationException("A location was submitted twice.");
                    if (input.CountedQtyBase is { } quantity
                        && (!double.IsFinite(quantity) || quantity < 0))
                        throw new ValidationException("A physical count must be zero or more.");
                }
                var cleanNote = CleanText(note, 500);
                var run = ResolveRun(connection, actor, runId, runDate);
                if (!string.Equals(run.Status, "open", StringComparison.OrdinalIgnoreCase))
                    throw new ValidationException("This audit run is completed; open a new run for a new count.");
                var locations = ReadLocations(connection, " AND c.active=1 AND l.bin_id=@binId", new { binId = bin.Id });
                var knownIds = locations.Select(location => location.LocationId).ToHashSet();
                if (byLocation.Keys.Any(id => !knownIds.Contains(id)))
                    throw new ValidationException("A count row does not belong to this bin. Refresh and review it.");
                var stamp = Clock.Now();
                var allCounted = locations.Count > 0;
                foreach (var location in locations)
                {
                    var hasInput = byLocation.TryGetValue(location.LocationId, out var input);
                    var previousCounted = location.CountedQtyBase;
                    var counted = hasInput ? input!.CountedQtyBase : location.CountedQtyBase;
                    if (counted is null) allCounted = false;
                    if (hasInput)
                    {
                        _db.Execute(connection, @"
UPDATE physical_audit_locations
SET counted_qty_base=@counted,counted_at=@at,counted_by=@by,note=@note,updated_at=@at WHERE id=@id;",
                            new { counted, at = counted is null ? (string?)null : stamp,
                                by = counted is null ? (int?)null : actor.Id,
                                note = NullIfEmpty(CleanText(input!.Note, 500)), id = location.LocationId });
                        location.CountedQtyBase = counted;
                        var expectedForVariance = _db.QuerySingle<double?>(connection,
                            "SELECT expected_qty_base FROM physical_audit_run_items WHERE run_id=@runId AND location_id=@locationId;",
                            new { runId = run.Id, locationId = location.LocationId }) ?? location.BookQtyBase;
                        location.VarianceQtyBase = counted is null ? null : counted.Value - expectedForVariance;
                        location.CountedAt = counted is null ? null : stamp;
                        location.CountedBy = counted is null ? null : actor.Name;
                        location.Note = NullIfEmpty(CleanText(input!.Note, 500));
                        _audit.Record(connection, actor, "PhysicalAudit", "location_counted", "products",
                            location.ProductId.ToString(CultureInfo.InvariantCulture),
                            oldValue: previousCounted?.ToString("0.##", CultureInfo.InvariantCulture),
                            newValue: counted?.ToString("0.##", CultureInfo.InvariantCulture),
                            details: "Run " + run.Code + " · " + bin.FullLabel + " · batch " + location.BatchNo);
                    }
                    UpsertRunItem(connection, run, bin, location, counted, stamp, actor.Id,
                        hasInput ? CleanText(input!.Note, 500) : location.Note);
                }
                // Counting every assigned location also ticks the bin, but an empty bin cannot be
                // "all counted": it still needs its own explicit tick command. The current bin and
                // the run snapshot are separate records: persist the automatic tick in both, rather
                // than making the next current-board read look unchecked again.
                var ticked = allCounted || bin.Checked;
                if (allCounted && !bin.Checked)
                {
                    _db.Execute(connection, @"
UPDATE physical_audit_bins
SET checked=1,checked_at=@at,checked_by=@by,updated_at=@at WHERE id=@id;",
                        new { at = stamp, by = actor.Id, id = bin.Id });
                    bin.Checked = true;
                    bin.CheckedAt = stamp;
                    bin.CheckedById = actor.Id;
                }
                UpsertRunBin(connection, run, bin, ticked, cleanNote, stamp, actor.Id);
                _audit.Record(connection, actor, "PhysicalAudit", "bin_counts_saved", "physical_audit_bins",
                    bin.Id.ToString(CultureInfo.InvariantCulture), newValue: bin.FullLabel + " · " + run.Code,
                    details: cleanNote);
                return ServiceResult.Success();
            });
        }
        catch (Exception exception) { return WriteFailure(_log, "The bin counts could not be saved.", exception); }
    }

    public ServiceResult<PhysicalAuditRun> StartRun(User? user, PhysicalAuditRunInput input)
    {
        try
        {
            return _db.Tx<ServiceResult<PhysicalAuditRun>>(connection =>
            {
                var actor = WriteUser(connection, user);
                if (input is null) throw new ValidationException("Choose an audit date first.");
                var run = StartRunInside(connection, actor, input);
                return ServiceResult<PhysicalAuditRun>.Success(run);
            });
        }
        catch (Exception exception) { return WriteFailure<PhysicalAuditRun>(_log, "The audit run could not be started.", exception); }
    }

    public ServiceResult CompleteRun(User? user, int runId)
    {
        try
        {
            return _db.Tx<ServiceResult>(connection =>
            {
                var actor = WriteUser(connection, user);
                var run = LoadRun(connection, runId) ?? throw new ValidationException("That audit run no longer exists.");
                if (!string.Equals(run.Status, "open", StringComparison.OrdinalIgnoreCase))
                    throw new ValidationException("This audit run is already completed.");
                _db.Execute(connection, "UPDATE physical_audit_runs SET status='completed' WHERE id=@id;", new { id = runId });
                _audit.Record(connection, actor, "PhysicalAudit", "run_completed", "physical_audit_runs",
                    runId.ToString(CultureInfo.InvariantCulture), oldValue: "open", newValue: "completed · " + run.Code);
                return ServiceResult.Success();
            });
        }
        catch (Exception exception) { return WriteFailure(_log, "The audit run could not be completed.", exception); }
    }

    private static void ValidateDimensions(int rows, int columns)
    {
        if (rows < 1 || columns < 1) throw new ValidationException("Rows and columns must both be at least 1.");
        // These are resource guards, not a prescribed cabinet shape. The owner may choose any
        // practical dimensions; blank cells are created only when used (or when a run starts).
        if (rows > 1000 || columns > 1000 || (long)rows * columns > 100000)
            throw new ValidationException("That grid is too large for one cabinet. Use smaller rows or columns.");
    }

    private void InsertDimensions(SqliteConnection connection, int cabinetId, int rows, int columns)
    {
        for (var number = 1; number <= rows; number++)
            _db.Execute(connection,
                "INSERT INTO physical_audit_rows(cabinet_id,row_number,active,sort_order) VALUES(@cabinetId,@number,1,@number);",
                new { cabinetId, number });
        for (var number = 1; number <= columns; number++)
            _db.Execute(connection,
                "INSERT INTO physical_audit_columns(cabinet_id,column_number,active,sort_order) VALUES(@cabinetId,@number,1,@number);",
                new { cabinetId, number });
    }

    /// <summary>
    /// Compatibility resize used only by the explicit legacy UpdateCabinet API. The popup never
    /// calls this: it supplies stable IDs and a complete display-order draft instead. New dimensions
    /// receive an append-only display position; existing IDs, coordinates and names are not rewritten.
    /// </summary>
    private void SyncDimensions(SqliteConnection connection, int cabinetId, int rows, int columns)
    {
        for (var number = 1; number <= rows; number++)
        {
            var existing = _db.QuerySingle<PhysicalAuditDimension>(connection,
                "SELECT id,row_number AS Number,active,sort_order AS SortOrder FROM physical_audit_rows WHERE cabinet_id=@cabinetId AND row_number=@number;",
                new { cabinetId, number });
            if (existing is null)
            {
                var sortOrder = _db.QuerySingle<int>(connection,
                    "SELECT COALESCE(MAX(sort_order),0)+1 FROM physical_audit_rows WHERE cabinet_id=@cabinetId;",
                    new { cabinetId });
                _db.Execute(connection,
                    "INSERT INTO physical_audit_rows(cabinet_id,row_number,active,sort_order) VALUES(@cabinetId,@number,1,@sortOrder);",
                    new { cabinetId, number, sortOrder });
            }
            // A previously soft-removed dimension is not resurrected by a cabinet rename/resize.
            // It can only be changed through the explicit layout workflow.
        }
        for (var number = 1; number <= columns; number++)
        {
            var existing = _db.QuerySingle<int?>(connection,
                "SELECT id FROM physical_audit_columns WHERE cabinet_id=@cabinetId AND column_number=@number;",
                new { cabinetId, number });
            if (existing is null)
            {
                var sortOrder = _db.QuerySingle<int>(connection,
                    "SELECT COALESCE(MAX(sort_order),0)+1 FROM physical_audit_columns WHERE cabinet_id=@cabinetId;",
                    new { cabinetId });
                _db.Execute(connection,
                    "INSERT INTO physical_audit_columns(cabinet_id,column_number,active,sort_order) VALUES(@cabinetId,@number,1,@sortOrder);",
                    new { cabinetId, number, sortOrder });
            }
        }
        _db.Execute(connection, "UPDATE physical_audit_rows SET active=0 WHERE cabinet_id=@cabinetId AND row_number>@rows;",
            new { cabinetId, rows });
        _db.Execute(connection, "UPDATE physical_audit_columns SET active=0 WHERE cabinet_id=@cabinetId AND column_number>@columns;",
            new { cabinetId, columns });
    }

    private PhysicalAuditRun StartRunInside(SqliteConnection connection, User actor, PhysicalAuditRunInput input)
    {
        var date = DateText(input.RunDate);
        var note = CleanText(input.Note, 500);
        var openId = _db.QuerySingle<int?>(connection,
            "SELECT id FROM physical_audit_runs WHERE status='open' ORDER BY id DESC LIMIT 1;");
        if (openId.HasValue)
            throw new ValidationException("Complete the open audit run before starting another one.");
        var stamp = Clock.Now();
        _db.Execute(connection, @"
INSERT INTO physical_audit_runs(code,run_date,status,note,created_by,created_at)
VALUES('PA-PENDING',@date,'open',@note,@by,@at);",
            new { date, note = NullIfEmpty(note), by = actor.Id, at = stamp });
        var id = (int)_db.NextId(connection);
        var code = "PA-" + id.ToString("D4", CultureInfo.InvariantCulture);
        _db.Execute(connection, "UPDATE physical_audit_runs SET code=@code WHERE id=@id;", new { code, id });
        SnapshotRunLayout(connection, id);
        SnapshotRunItems(connection, id);
        SnapshotRunUnassigned(connection, id);
        var run = LoadRun(connection, id) ?? throw new ValidationException("The new audit run could not be verified.");
        _audit.Record(connection, actor, "PhysicalAudit", "run_started", "physical_audit_runs",
            id.ToString(CultureInfo.InvariantCulture), newValue: code + " · " + date, details: note);
        return run;
    }

    private PhysicalAuditRun ResolveRun(SqliteConnection connection, User actor, int? runId, string? runDate)
    {
        if (runId.HasValue)
        {
            var selected = LoadRun(connection, runId.Value) ?? throw new ValidationException("That audit run no longer exists.");
            if (!string.Equals(selected.Status, "open", StringComparison.OrdinalIgnoreCase))
                throw new ValidationException("This audit run is completed; open a new run for a new count.");
            return selected;
        }
        var requestedDate = string.IsNullOrWhiteSpace(runDate) ? null : DateText(runDate);
        var openId = _db.QuerySingle<int?>(connection,
            "SELECT id FROM physical_audit_runs WHERE status='open' ORDER BY id DESC LIMIT 1;");
        if (openId.HasValue)
        {
            var open = LoadRun(connection, openId.Value)!;
            if (requestedDate is null || string.Equals(open.RunDate, requestedDate, StringComparison.Ordinal)) return open;
        }
        return StartRunInside(connection, actor, new PhysicalAuditRunInput { RunDate = requestedDate ?? Clock.Today() });
    }

    private void SnapshotRunLayout(SqliteConnection connection, int runId)
    {
        var cabinets = _db.Query<PhysicalAuditCabinet>(connection,
            "SELECT id,name,sort_order AS SortOrder,active FROM physical_audit_cabinets WHERE active=1 ORDER BY sort_order,id;");
        foreach (var cabinet in cabinets)
        {
            var rows = _db.Query<PhysicalAuditDimension>(connection,
                "SELECT id,row_number AS Number,custom_name AS CustomName,active,sort_order AS SortOrder FROM physical_audit_rows WHERE cabinet_id=@id AND active=1 ORDER BY sort_order,id;",
                new { id = cabinet.Id });
            var columns = _db.Query<PhysicalAuditDimension>(connection,
                "SELECT id,column_number AS Number,custom_name AS CustomName,active,sort_order AS SortOrder FROM physical_audit_columns WHERE cabinet_id=@id AND active=1 ORDER BY sort_order,id;",
                new { id = cabinet.Id });
            foreach (var row in rows)
            foreach (var column in columns)
            {
                var binId = EnsureBinByCoordinates(connection, cabinet.Id, row.Number, column.Number,
                    forRunSnapshot: true);
                var storedBin = BinByIdAny(connection, binId);
                if (storedBin is null || !storedBin.Active) continue; // Closed bins stay out of new run snapshots.
                var bin = BinById(connection, binId)
                    ?? throw new ValidationException("The physical bin could not be verified for the run snapshot.");
                UpsertRunBin(connection, new PhysicalAuditRun { Id = runId }, bin, bin.Checked, bin.Note,
                    bin.CheckedAt ?? Clock.Now(), bin.CheckedById);
            }
        }
    }

    private void SnapshotRunItems(SqliteConnection connection, int runId)
    {
        var run = LoadRun(connection, runId) ?? throw new ValidationException("The audit run could not be read.");
        foreach (var location in ReadLocations(connection, " AND c.active=1 AND br.active=1 AND bc.active=1", null))
        {
            var bin = EnsureBinById(connection, location.BinId);
            UpsertRunItem(connection, run, bin, location, location.CountedQtyBase, location.CountedAt ?? Clock.Now(),
                location.CountedById, location.Note);
        }
    }

    private void SnapshotRunUnassigned(SqliteConnection connection, int runId)
    {
        _db.Execute(connection, @"
INSERT INTO physical_audit_run_unassigned(
    run_id,batch_id,product_id,product_name,batch_no,snapshot_qty_base,expected_qty_base)
SELECT @runId,b.id,b.product_id,p.name,b.batch_no,
       CAST(b.qty_base-COALESCE((SELECT SUM(l.assigned_qty_base) FROM physical_audit_locations l
                                 WHERE l.batch_id=b.id AND l.active=1),0) AS REAL),
       CAST(b.qty_base-COALESCE((SELECT SUM(l.assigned_qty_base) FROM physical_audit_locations l
                                 WHERE l.batch_id=b.id AND l.active=1),0) AS REAL)
FROM batches b JOIN products p ON p.id=b.product_id;",
            new { runId });
    }

    private List<PhysicalAuditItem> ReadLocations(SqliteConnection connection, string where, object? parameters)
    {
        var rows = _db.Query<PhysicalAuditItem>(connection,
            LocationSelect + where + " ORDER BY c.sort_order,c.name COLLATE NOCASE,br.sort_order,bc.sort_order,l.id;", parameters);
        foreach (var row in rows)
        {
            row.NameOrder = LocationNameOrder;
            row.UseSharedLabel = true;
            DecorateItem(row);
        }
        return rows;
    }

    private PhysicalAuditBin EnsureBinById(SqliteConnection connection, int binId)
    {
        if (binId <= 0) throw new ValidationException("Save or choose a physical bin first.");
        return BinById(connection, binId) ?? throw new ValidationException("That bin is not active in the current layout.");
    }

    private int EnsureBinByCoordinates(SqliteConnection connection, int cabinetId, int rowNumber, int columnNumber,
        bool forRunSnapshot = false)
    {
        if (cabinetId <= 0 || rowNumber < 1 || columnNumber < 1)
            throw new ValidationException("Choose a valid cabinet, row and column.");
        if (_db.QuerySingle<int?>(connection,
                "SELECT id FROM physical_audit_cabinets WHERE id=@id AND active=1;", new { id = cabinetId }) is null)
            throw new ValidationException("That cabinet is not active.");

        // A bin may be materialized only inside an already-active layout dimension. In particular,
        // preparing a blank cell must never implicitly add a row or column: those are explicit,
        // owner-reviewed layout changes and are locked while an audit run is open.
        var rowId = _db.QuerySingle<int?>(connection,
            "SELECT id FROM physical_audit_rows WHERE cabinet_id=@cabinetId AND row_number=@number AND active=1;",
            new { cabinetId, number = rowNumber });
        if (rowId is null)
        {
            if (_db.QuerySingle<int?>(connection,
                    "SELECT id FROM physical_audit_rows WHERE cabinet_id=@cabinetId AND row_number=@number;",
                    new { cabinetId, number = rowNumber }) is not null)
                throw new ValidationException("That row was removed from the layout. Refresh the layout before using it.");
            throw new ValidationException("That row is not in the current layout. Use Add Row in Edit Columns & Rows first.");
        }
        var columnId = _db.QuerySingle<int?>(connection,
            "SELECT id FROM physical_audit_columns WHERE cabinet_id=@cabinetId AND column_number=@number AND active=1;",
            new { cabinetId, number = columnNumber });
        if (columnId is null)
        {
            if (_db.QuerySingle<int?>(connection,
                    "SELECT id FROM physical_audit_columns WHERE cabinet_id=@cabinetId AND column_number=@number;",
                    new { cabinetId, number = columnNumber }) is not null)
                throw new ValidationException("That column was removed from the layout. Refresh the layout before using it.");
            throw new ValidationException("That column is not in the current layout. Use Add Column in Edit Columns & Rows first.");
        }

        var existing = _db.QuerySingle<int?>(connection,
            "SELECT id FROM physical_audit_bins WHERE cabinet_id=@cabinetId AND row_id=@rowId AND column_id=@columnId;",
            new { cabinetId, rowId, columnId });
        if (existing is not null && !forRunSnapshot)
        {
            var active = _db.QuerySingle<int?>(connection,
                "SELECT active FROM physical_audit_bins WHERE id=@id;", new { id = existing.Value });
            if (active != 1)
                throw new ValidationException("That bin is closed. Reopen it explicitly before using this coordinate; no stock or assignment was changed.");
        }
        if (existing is null)
        {
            _db.Execute(connection, @"
INSERT INTO physical_audit_bins(cabinet_id,row_id,column_id) VALUES(@cabinetId,@rowId,@columnId);",
                new { cabinetId, rowId, columnId });
            existing = (int)_db.NextId(connection);
        }
        return existing.Value;
    }

    private bool BinParentIsUsable(SqliteConnection connection, int binId) =>
        _db.QuerySingle<int?>(connection, @"
SELECT (c.active=1 AND br.active=1 AND bc.active=1)
FROM physical_audit_bins b
JOIN physical_audit_cabinets c ON c.id=b.cabinet_id
JOIN physical_audit_rows br ON br.id=b.row_id
JOIN physical_audit_columns bc ON bc.id=b.column_id
WHERE b.id=@id;", new { id = binId }) == 1;

    private PhysicalAuditBin? BinById(SqliteConnection connection, int binId)
    {
        var bin = _db.QuerySingle<PhysicalAuditBin>(connection, @"
SELECT b.id,b.cabinet_id AS CabinetId,c.name AS CabinetName,b.row_id AS RowId,b.column_id AS ColumnId,
       br.row_number AS RowNumber,bc.column_number AS ColumnNumber,
       br.custom_name AS RowName,bc.custom_name AS ColumnName,b.custom_name AS CustomName,
       b.active AS Active,b.checked,b.checked_at AS CheckedAt,b.checked_by AS CheckedById,b.note
FROM physical_audit_bins b
JOIN physical_audit_cabinets c ON c.id=b.cabinet_id AND c.active=1
JOIN physical_audit_rows br ON br.id=b.row_id AND br.active=1
JOIN physical_audit_columns bc ON bc.id=b.column_id AND bc.active=1
WHERE b.id=@id AND b.active=1;", new { id = binId });
        if (bin is not null) DecorateBin(bin);
        return bin;
    }

    private void UpsertRunBin(SqliteConnection connection, PhysicalAuditRun run, PhysicalAuditBin bin,
        bool @checked, string? note, string stamp, int? userId)
    {
        _db.Execute(connection, @"
INSERT INTO physical_audit_run_bins(run_id,bin_id,cabinet_id,cabinet_name,row_number,column_number,
       location_label,full_label,checked,checked_at,checked_by,note)
VALUES(@runId,@binId,@cabinetId,@cabinetName,@row,@column,@locationLabel,@fullLabel,@checked,@at,@by,@note)
ON CONFLICT(run_id,bin_id) DO UPDATE SET checked=excluded.checked,checked_at=excluded.checked_at,
       checked_by=excluded.checked_by,note=excluded.note;",
            new { runId = run.Id, binId = bin.Id, cabinetId = bin.CabinetId, cabinetName = bin.CabinetName,
                row = bin.RowNumber, column = bin.ColumnNumber,
                locationLabel = bin.LocationLabel, fullLabel = bin.FullLabel, @checked = @checked ? 1 : 0,
                at = @checked ? stamp : (string?)null, by = @checked ? userId : null, note = NullIfEmpty(note) });
    }

    private void UpsertRunItem(SqliteConnection connection, PhysicalAuditRun run, PhysicalAuditBin bin,
        PhysicalAuditItem location, double? counted, string stamp, int? userId, string? note)
    {
        var expected = _db.QuerySingle<double?>(connection,
            "SELECT expected_qty_base FROM physical_audit_run_items WHERE run_id=@runId AND location_id=@locationId;",
            new { runId = run.Id, locationId = location.LocationId }) ?? location.BookQtyBase;
        var variance = counted is null ? (double?)null : counted.Value - expected;
        _db.Execute(connection, @"
INSERT INTO physical_audit_run_items(run_id,location_id,bin_id,batch_id,product_id,product_name,batch_no,
       expiry_date,book_qty_base,expected_qty_base,counted_qty_base,variance_qty_base,counted_at,counted_by,note,
       cabinet_id,cabinet_name,row_number,column_number,location_label,full_label)
VALUES(@runId,@locationId,@binId,@batchId,@productId,@productName,@batchNo,@expiry,@book,@expected,@counted,
       @variance,@countedAt,@countedBy,@note,@cabinetId,@cabinetName,@row,@column,@locationLabel,@fullLabel)
ON CONFLICT(run_id,location_id) DO UPDATE SET counted_qty_base=excluded.counted_qty_base,
       variance_qty_base=excluded.variance_qty_base,counted_at=excluded.counted_at,
       counted_by=excluded.counted_by,note=excluded.note;",
            new { runId = run.Id, locationId = location.LocationId, binId = bin.Id, batchId = location.BatchId,
                productId = location.ProductId, productName = location.ProductName, batchNo = location.BatchNo,
                expiry = location.ExpiryDate, book = location.BookQtyBase, expected = location.BookQtyBase, counted, variance,
                countedAt = counted is null ? (string?)null : stamp, countedBy = counted is null ? null : userId,
                note = NullIfEmpty(note), cabinetId = bin.CabinetId, cabinetName = bin.CabinetName,
                row = bin.RowNumber, column = bin.ColumnNumber,
                locationLabel = location.LocationLabel, fullLabel = location.FullLabel });
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
