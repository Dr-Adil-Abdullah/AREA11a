using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;
using System.Globalization;

namespace Area11.Core.Services;

public sealed partial class PhysicalAuditService
{
    private string LocationNameOrder => PhysicalAuditLocationLabels.NormalizeOrder(
        _settings.GetString(PhysicalAuditLocationLabels.SettingKey));

    /// <summary>The current owner-selected order, exposed for the naming-screen preview.</summary>
    public string LocationNameOrderSetting => LocationNameOrder;

    private User LocationWriteUser(SqliteConnection connection, User? user)
    {
        _db.RequireWriteTransaction(connection);
        return SnapshotReadAccess.Require(_db, connection, _permissions, user,
            Modules.StockTake, Modules.LocationManage);
    }

    private static void RequireLocationManager(PermissionService permissions, User actor)
    {
        if (!actor.IsOwner && !string.Equals(actor.Role, "manager", StringComparison.OrdinalIgnoreCase)
            && !permissions.Can(actor, Modules.LocationManage))
            throw new ValidationException("Only the owner, a manager, or staff granted location access can assign or transfer stock.");
    }

    private void DecorateBin(PhysicalAuditBin bin)
    {
        bin.NameOrder = LocationNameOrder;
        bin.UseSharedLabel = true;
    }

    private void DecorateItem(PhysicalAuditItem item, PhysicalAuditBin? bin = null)
    {
        if (bin is not null)
        {
            item.LocationLabel = bin.LocationLabel;
            item.FullLabel = bin.FullLabel;
            item.CabinetName = bin.CabinetName;
            item.RowNumber = bin.RowNumber;
            item.ColumnNumber = bin.ColumnNumber;
        }
        else if (item.UseSharedLabel)
        {
            item.NameOrder ??= LocationNameOrder;
            item.LocationLabel = PhysicalAuditLocationLabels.Build(item.RowNumber, item.ColumnNumber,
                item.RowName, item.ColumnName, item.CustomName, item.NameOrder);
            item.FullLabel = PhysicalAuditLocationLabels.FullLabel(item.CabinetName, item.LocationLabel);
        }
        if (string.IsNullOrEmpty(item.LocationLabel))
            item.LocationLabel = PhysicalAuditLocationLabels.Legacy(item.RowNumber, item.ColumnNumber);
        if (string.IsNullOrEmpty(item.FullLabel))
            item.FullLabel = PhysicalAuditLocationLabels.FullLabel(item.CabinetName, item.LocationLabel);
    }

    private PhysicalAuditBin? BinByIdAny(SqliteConnection connection, int binId)
    {
        var bin = _db.QuerySingle<PhysicalAuditBin>(connection, @"
SELECT b.id,b.cabinet_id AS CabinetId,c.name AS CabinetName,b.row_id AS RowId,b.column_id AS ColumnId,
       br.row_number AS RowNumber,bc.column_number AS ColumnNumber,
       br.custom_name AS RowName,bc.custom_name AS ColumnName,b.custom_name AS CustomName,
       b.checked,b.checked_at AS CheckedAt,b.checked_by AS CheckedById,b.note
FROM physical_audit_bins b
JOIN physical_audit_cabinets c ON c.id=b.cabinet_id
JOIN physical_audit_rows br ON br.id=b.row_id
JOIN physical_audit_columns bc ON bc.id=b.column_id
WHERE b.id=@id;", new { id = binId });
        if (bin is not null) DecorateBin(bin);
        return bin;
    }

    private void RecordLocationHistory(
        SqliteConnection connection,
        User actor,
        PhysicalAuditBin bin,
        string operation,
        string entityType,
        int entityId,
        string oldLabel,
        string newLabel,
        string? oldCustomName = null,
        string? newCustomName = null,
        string? reason = null,
        string? documentReference = null,
        int? productId = null,
        int? batchId = null,
        double? quantityBase = null,
        int? sourceBinId = null,
        int? destinationBinId = null,
        string? sourceLabel = null,
        string? destinationLabel = null,
        string? oldFullLabel = null,
        string? newFullLabel = null)
    {
        var oldFull = oldFullLabel ?? (string.IsNullOrEmpty(oldLabel) ? string.Empty
            : PhysicalAuditLocationLabels.FullLabel(bin.CabinetName, oldLabel));
        var newFull = newFullLabel ?? (string.IsNullOrEmpty(newLabel) ? string.Empty
            : PhysicalAuditLocationLabels.FullLabel(bin.CabinetName, newLabel));
        _db.Execute(connection, @"
INSERT INTO physical_audit_location_history(
    bin_id,cabinet_id,operation,entity_type,entity_id,row_number,column_number,
    old_row_number,old_column_number,old_custom_name,new_custom_name,
    old_label,new_label,old_full_label,new_full_label,product_id,batch_id,quantity_base,
    source_bin_id,destination_bin_id,source_label,destination_label,
    actor_id,actor_name,reason,document_reference,changed_at)
VALUES(@binId,@cabinetId,@operation,@entityType,@entityId,@row,@column,@oldRow,@oldColumn,
    @oldCustom,@newCustom,@oldLabel,@newLabel,@oldFull,@newFull,@productId,@batchId,@quantity,
    @sourceBin,@destinationBin,@sourceLabel,@destinationLabel,@actorId,@actorName,@reason,@document,@at);",
            new
            {
                binId = bin.Id, cabinetId = bin.CabinetId, operation, entityType, entityId,
                row = bin.RowNumber, column = bin.ColumnNumber, oldRow = bin.RowNumber, oldColumn = bin.ColumnNumber,
                oldCustom = NullIfEmpty(oldCustomName), newCustom = NullIfEmpty(newCustomName),
                oldLabel, newLabel, oldFull, newFull, productId, batchId, quantity = quantityBase,
                sourceBin = sourceBinId, destinationBin = destinationBinId, sourceLabel, destinationLabel,
                actorId = actor.Id, actorName = actor.Name, reason = CleanText(reason, 500),
                document = CleanText(documentReference, 200), at = Clock.Now()
            });
    }

    /// <summary>Saves owner row/column names without renumbering any coordinate. Missing numbers and
    /// skipped numbers remain skipped; blank names mean automatic numeric names.</summary>
    public ServiceResult SaveLocationNames(User? user, PhysicalAuditLocationNameInput input)
    {
        try
        {
            return _db.Tx<ServiceResult>(connection =>
            {
                var actor = OwnerOnly(WriteUser(connection, user));
                if (input is null || input.CabinetId <= 0) throw new ValidationException("Open a cabinet first.");
                if (_db.QuerySingle<int?>(connection, "SELECT id FROM physical_audit_cabinets WHERE id=@id;",
                        new { id = input.CabinetId }) is null)
                    throw new ValidationException("That cabinet no longer exists.");
                SaveDimensionNames(connection, actor, input.CabinetId, "row", input.Rows,
                    input.Reason, input.DocumentReference);
                SaveDimensionNames(connection, actor, input.CabinetId, "column", input.Columns,
                    input.Reason, input.DocumentReference);
                _audit.Record(connection, actor, "PhysicalAudit", "location_names_saved",
                    "physical_audit_cabinets", input.CabinetId.ToString(CultureInfo.InvariantCulture),
                    newValue: "Row/column names saved; numeric coordinates and bin ids retained.");
                return ServiceResult.Success();
            });
        }
        catch (Exception exception) { return WriteFailure(_log, "The location names could not be saved.", exception); }
    }

    private void SaveDimensionNames(SqliteConnection connection, User actor, int cabinetId,
        string kind, IReadOnlyList<PhysicalAuditDimension>? dimensions,
        string? reason = null, string? documentReference = null)
    {
        if (dimensions is null) return;
        var table = kind == "row" ? "physical_audit_rows" : "physical_audit_columns";
        var numberColumn = kind == "row" ? "row_number" : "column_number";
        foreach (var dimension in dimensions)
        {
            if (dimension.Number < 1) throw new ValidationException("Row and column numbers must be positive.");
            var cleanName = CleanText(dimension.CustomName, 60);
            var existing = kind == "row"
                ? _db.QuerySingle<PhysicalAuditDimension>(connection,
                    $"SELECT id,row_number AS Number,custom_name AS CustomName,active FROM {table} WHERE cabinet_id=@cabinetId AND row_number=@number;",
                    new { cabinetId, number = dimension.Number })
                : _db.QuerySingle<PhysicalAuditDimension>(connection,
                    $"SELECT id,column_number AS Number,custom_name AS CustomName,active FROM {table} WHERE cabinet_id=@cabinetId AND column_number=@number;",
                    new { cabinetId, number = dimension.Number });
            if (existing is null)
            {
                if (!dimension.Active) continue;
                _db.Execute(connection, $"INSERT INTO {table}(cabinet_id,{numberColumn},custom_name,active) VALUES(@cabinetId,@number,@name,1);",
                    new { cabinetId, number = dimension.Number, name = NullIfEmpty(cleanName) });
                continue;
            }
            if (cleanName.Length > 0)
            {
                var duplicate = _db.QuerySingle<int?>(connection,
                    $"SELECT id FROM {table} WHERE cabinet_id=@cabinetId AND custom_name=@name COLLATE NOCASE AND id<>@id;",
                    new { cabinetId, name = cleanName, id = existing.Id });
                if (duplicate is not null)
                    throw new ValidationException($"Another {(kind == "row" ? "row" : "column")} in this cabinet already uses that name.");
            }
            var oldName = existing.CustomName;
            // This API edits names only. Active/layout changes stay in UpdateCabinet, so a
            // name-only form can never accidentally reactivate a skipped dimension.
            if (string.Equals(oldName, NullIfEmpty(cleanName), StringComparison.Ordinal)) continue;
            var bins = _db.Query<int>(connection,
                $"SELECT id FROM physical_audit_bins WHERE cabinet_id=@cabinetId AND {(kind == "row" ? "row_id" : "column_id")}=@id ORDER BY id;",
                new { cabinetId, id = existing.Id });
            var before = bins.Select(id => BinByIdAny(connection, id)).Where(bin => bin is not null).Cast<PhysicalAuditBin>().ToList();
            _db.Execute(connection, $"UPDATE {table} SET custom_name=@name WHERE id=@id;",
                new { name = NullIfEmpty(cleanName), id = existing.Id });
            foreach (var oldBin in before)
            {
                var newBin = BinByIdAny(connection, oldBin.Id)
                    ?? throw new ValidationException("A location changed during the rename; refresh and try again.");
                RecordLocationHistory(connection, actor, newBin, "rename",
                    kind, existing.Id, oldBin.LocationLabel, newBin.LocationLabel, oldName, NullIfEmpty(cleanName),
                    reason: string.IsNullOrWhiteSpace(reason)
                        ? "Owner location naming; old audit labels remain in run snapshots." : reason,
                    documentReference: documentReference);
            }
        }
    }

    /// <summary>Rename one stable bin. Empty/whitespace means Clear to Auto, never a new bin.</summary>
    public ServiceResult RenameBin(User? user, int binId, string? customName,
        string? reason = null, string? documentReference = null)
    {
        try
        {
            return _db.Tx<ServiceResult>(connection =>
            {
                var actor = OwnerOnly(WriteUser(connection, user));
                var before = BinByIdAny(connection, binId)
                    ?? throw new ValidationException("That bin no longer exists.");
                var cleanName = CleanText(customName, 60);
                if (cleanName.Length > 0)
                {
                    var duplicate = _db.QuerySingle<int?>(connection,
                        "SELECT id FROM physical_audit_bins WHERE cabinet_id=@cabinetId AND custom_name=@name COLLATE NOCASE AND id<>@id;",
                        new { cabinetId = before.CabinetId, name = cleanName, id = binId });
                    if (duplicate is not null)
                        throw new ValidationException("Another bin in this cabinet already uses that name (names are case-insensitive).");
                }
                var operation = cleanName.Length == 0 ? "clear_auto" : "rename";
                if (string.Equals(before.CustomName, NullIfEmpty(cleanName), StringComparison.Ordinal))
                    return ServiceResult.Success();
                _db.Execute(connection, "UPDATE physical_audit_bins SET custom_name=@name,updated_at=@at WHERE id=@id;",
                    new { name = NullIfEmpty(cleanName), at = Clock.Now(), id = binId });
                var after = BinByIdAny(connection, binId)
                    ?? throw new ValidationException("The renamed bin could not be verified.");
                RecordLocationHistory(connection, actor, after, operation, "bin", binId,
                    before.LocationLabel, after.LocationLabel, before.CustomName, NullIfEmpty(cleanName),
                    reason, documentReference);
                _audit.Record(connection, actor, "PhysicalAudit", operation, "physical_audit_bins",
                    binId.ToString(CultureInfo.InvariantCulture), oldValue: before.FullLabel, newValue: after.FullLabel,
                    details: CleanText(reason, 500));
                return ServiceResult.Success();
            });
        }
        catch (Exception exception) { return WriteFailure(_log, "The bin name could not be changed.", exception); }
    }

    public ServiceResult<List<PhysicalAuditLocationHistory>> LocationHistory(User? user, int? binId = null, int? cabinetId = null)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                ReadUser(connection, user);
                var sql = @"SELECT id,bin_id AS BinId,cabinet_id AS CabinetId,operation,entity_type AS EntityType,
       entity_id AS EntityId,row_number AS RowNumber,column_number AS ColumnNumber,
       old_custom_name AS OldCustomName,new_custom_name AS NewCustomName,
       old_label AS OldLabel,new_label AS NewLabel,old_full_label AS OldFullLabel,new_full_label AS NewFullLabel,
       product_id AS ProductId,batch_id AS BatchId,quantity_base AS QuantityBase,
       source_bin_id AS SourceBinId,destination_bin_id AS DestinationBinId,
       source_label AS SourceLabel,destination_label AS DestinationLabel,
       actor_id AS ActorId,actor_name AS ActorName,reason,document_reference AS DocumentReference,changed_at AS ChangedAt
FROM physical_audit_location_history WHERE (@binId IS NULL OR bin_id=@binId) AND (@cabinetId IS NULL OR cabinet_id=@cabinetId)
ORDER BY id DESC LIMIT 1000;";
                return ServiceResult<List<PhysicalAuditLocationHistory>>.Success(_db.Query<PhysicalAuditLocationHistory>(connection, sql,
                    new { binId, cabinetId }));
            });
        }
        catch (Exception exception) { return ReadFailure<List<PhysicalAuditLocationHistory>>(_log, "Location history could not be read.", exception); }
    }
}
