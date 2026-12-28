using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;
using System.Globalization;

namespace Area11.Core.Services;

public sealed partial class PhysicalAuditService
{
    public const string OpenAuditLayoutMessage =
        "An open audit is still in progress. Complete or close it before changing layout or names. " +
        "پہلے audit مکمل یا بند کریں۔";

    /// <summary>
    /// Saves the popup's complete draft. Existing dimensions keep their IDs and numeric coordinates;
    /// only custom names, display order and explicit soft-removals are written. New dimensions must
    /// use the next coordinate, never fill a skipped number.
    /// </summary>
    public ServiceResult SaveLocationLayout(User? user, PhysicalAuditLocationNameInput input)
    {
        try
        {
            return _db.Tx<ServiceResult>(connection =>
            {
                var actor = OwnerOnly(WriteUser(connection, user));
                RequireNoOpenAudit(connection);
                if (input is null || input.CabinetId <= 0) throw new ValidationException("Open a cabinet first.");
                if (_db.QuerySingle<int?>(connection,
                        "SELECT id FROM physical_audit_cabinets WHERE id=@id AND active=1;",
                        new { id = input.CabinetId }) is null)
                    throw new ValidationException("That cabinet is not active or no longer exists.");

                var rows = LoadLayoutDimensions(connection, input.CabinetId, "row");
                var columns = LoadLayoutDimensions(connection, input.CabinetId, "column");
                var removedRows = RemovalIds(input.RemovedRowIds, input.Rows, rows, "row");
                var removedColumns = RemovalIds(input.RemovedColumnIds, input.Columns, columns, "column");

                // Check every removal before the first write. The transaction is a second guard if
                // another writer changes stock/history while this popup is open.
                foreach (var id in removedRows)
                    EnsureDimensionRemovable(connection, input.CabinetId, "row", id, rows);
                foreach (var id in removedColumns)
                    EnsureDimensionRemovable(connection, input.CabinetId, "column", id, columns);

                SaveLayoutDimensionSet(connection, actor, input.CabinetId, "row",
                    input.Rows, rows, removedRows, input.Reason, input.DocumentReference);
                SaveLayoutDimensionSet(connection, actor, input.CabinetId, "column",
                    input.Columns, columns, removedColumns, input.Reason, input.DocumentReference);

                // Keep the same resource guard as cabinet creation/resizing. This also prevents a
                // popup from accidentally creating an unbounded grid through repeated Add actions.
                var rowCount = _db.QuerySingle<int>(connection,
                    "SELECT COUNT(1) FROM physical_audit_rows WHERE cabinet_id=@cabinetId AND active=1;",
                    new { cabinetId = input.CabinetId });
                var columnCount = _db.QuerySingle<int>(connection,
                    "SELECT COUNT(1) FROM physical_audit_columns WHERE cabinet_id=@cabinetId AND active=1;",
                    new { cabinetId = input.CabinetId });
                ValidateDimensions(rowCount, columnCount);

                _audit.Record(connection, actor, "PhysicalAudit", "location_layout_saved",
                    "physical_audit_cabinets", input.CabinetId.ToString(CultureInfo.InvariantCulture),
                    newValue: "Owner popup layout saved; stable IDs/coordinates and history retained.",
                    details: $"Removed rows: {removedRows.Count}; removed columns: {removedColumns.Count}. " +
                        "New cells appear only from explicit Add Row/Add Column actions.");
                return ServiceResult.Success();
            });
        }
        catch (Exception exception) { return WriteFailure(_log, "The location layout could not be saved.", exception); }
    }

    private static HashSet<int> RemovalIds(IReadOnlyList<int>? ids,
        IReadOnlyList<PhysicalAuditDimension>? dimensions, IReadOnlyList<PhysicalAuditDimension> existing, string kind)
    {
        var result = new HashSet<int>(ids ?? new List<int>());
        foreach (var dimension in dimensions ?? new List<PhysicalAuditDimension>())
            if (!dimension.Active && dimension.Id > 0) result.Add(dimension.Id);
        foreach (var id in result)
        {
            var dimension = existing.FirstOrDefault(item => item.Id == id);
            if (id <= 0 || dimension is null)
                throw new ValidationException($"That {kind} no longer belongs to this cabinet. Refresh and try again.");
            if (!dimension.Active)
                throw new ValidationException($"That {kind} was already removed. Refresh the layout before trying again.");
        }
        return result;
    }

    private List<PhysicalAuditDimension> LoadLayoutDimensions(SqliteConnection connection, int cabinetId, string kind)
    {
        var table = kind == "row" ? "physical_audit_rows" : "physical_audit_columns";
        var number = kind == "row" ? "row_number" : "column_number";
        return _db.Query<PhysicalAuditDimension>(connection,
            $"SELECT id,{number} AS Number,custom_name AS CustomName,active,sort_order AS SortOrder " +
            $"FROM {table} WHERE cabinet_id=@cabinetId ORDER BY sort_order,id;", new { cabinetId });
    }

    /// <summary>
    /// Build and validate the whole dimension set before writing it. Names are cleared only for
    /// dimensions that actually change, then written in a second pass. This permits two owners to
    /// swap names in one popup without tripping the cabinet-local unique index midway through the
    /// transaction. The old bin labels are captured before that temporary clear.
    /// </summary>
    private void SaveLayoutDimensionSet(SqliteConnection connection, User actor,
        int cabinetId, string kind, IReadOnlyList<PhysicalAuditDimension>? input,
        List<PhysicalAuditDimension> existing, HashSet<int> removed, string? reason, string? documentReference,
        bool namesOnly = false)
    {
        if (namesOnly && removed.Count != 0) throw new ValidationException("The names-only API cannot remove dimensions.");
        var table = kind == "row" ? "physical_audit_rows" : "physical_audit_columns";
        var numberColumn = kind == "row" ? "row_number" : "column_number";
        var working = existing.Select(CloneDimension).ToList();
        var oldNames = existing.ToDictionary(item => item.Id, item => item.CustomName);
        foreach (var dimension in working.Where(item => removed.Contains(item.Id))) dimension.Active = false;

        var desired = new List<PhysicalAuditDimension>();
        var supplied = new HashSet<int>();
        var newDimensions = new List<PhysicalAuditDimension>();
        var changedExisting = new HashSet<int>();
        var dimensions = input ?? new List<PhysicalAuditDimension>();

        foreach (var source in dimensions)
        {
            if (source is null) throw new ValidationException($"A {kind} row is missing.");
            if (source.Id < 0 || source.Number < 0 || (namesOnly && source.Number < 1))
                throw new ValidationException($"A {kind} id and number cannot be negative.");
            if (!source.Active)
            {
                if (namesOnly) throw new ValidationException("The names-only API cannot remove dimensions.");
                continue;
            }

            PhysicalAuditDimension? existingDimension;
            if (source.Id > 0)
            {
                if (!supplied.Add(source.Id))
                    throw new ValidationException($"The same {kind} was submitted more than once.");
                existingDimension = working.FirstOrDefault(item => item.Id == source.Id)
                    ?? throw new ValidationException($"That {kind} changed while the editor was open. Refresh and try again.");
                if (!existingDimension.Active || removed.Contains(existingDimension.Id))
                    throw new ValidationException($"The removed {kind} '{existingDimension.Label}' cannot be edited. Create a new {kind} instead.");
                if (source.Number != existingDimension.Number)
                    throw new ValidationException($"A stable {kind} number cannot be changed. Refresh and try again.");
            }
            else
            {
                // Id=0 is used for a new draft row. Accept an existing active coordinate only for
                // compatibility with older name-only callers; a genuinely new number is appended.
                existingDimension = source.Number > 0
                    ? working.FirstOrDefault(item => item.Active && !removed.Contains(item.Id) && item.Number == source.Number)
                    : null;
                if (existingDimension is not null)
                {
                    if (!supplied.Add(existingDimension.Id))
                        throw new ValidationException($"The same {kind} was submitted more than once.");
                }
            }

            var requestedName = NullIfEmpty(source.CustomName);
            var oldName = existingDimension is null ? null : oldNames[existingDimension.Id];
            var cleanName = existingDimension is not null && string.Equals(oldName, requestedName, StringComparison.Ordinal)
                ? oldName // Preserve an unchanged legacy name even if it predates the current rule.
                : CleanLocationName(source.CustomName);

            if (existingDimension is null)
            {
                if (namesOnly)
                    throw new ValidationException($"That {kind} is not in the current layout. Use Add { (kind == "row" ? "Row" : "Column") } in Edit Columns & Rows first.");
                var next = kind == "row"
                    ? PhysicalAuditLayoutRules.NextRowNumber(working)
                    : PhysicalAuditLayoutRules.NextColumnNumber(working);
                if (next == int.MaxValue) throw new ValidationException("That grid has reached its maximum number.");
                if (source.Number > 0 && source.Number != next)
                    throw new ValidationException($"A new {kind} must use the next number, {next}; skipped numbers are not filled.");
                if (working.Any(item => item.Number == next))
                    throw new ValidationException($"That {kind} number already exists. Refresh and try again.");

                // Blank always means the stable numeric label. The popup may suggest a letter when
                // it creates a draft, but saving a blank draft must not silently invent a custom name.
                existingDimension = new PhysicalAuditDimension
                {
                    Id = 0, Number = next, CustomName = NullIfEmpty(cleanName), Active = true
                };
                working.Add(existingDimension);
                newDimensions.Add(existingDimension);
            }
            else
            {
                if (!string.Equals(oldName, NullIfEmpty(cleanName), StringComparison.Ordinal))
                    changedExisting.Add(existingDimension.Id);
                existingDimension.CustomName = NullIfEmpty(cleanName);
            }

            desired.Add(existingDimension);
        }

        // A partial legacy/name-only call must not reorder or remove omitted active dimensions.
        // The popup sends the complete active list, which is what enables owner display ordering.
        var omittedActive = working.Where(item => item.Active && item.Id > 0
            && !removed.Contains(item.Id) && !supplied.Contains(item.Id)).ToList();
        var completeActiveList = !namesOnly && omittedActive.Count == 0;
        if (completeActiveList)
        {
            for (var index = 0; index < desired.Count; index++) desired[index].SortOrder = index + 1;
        }
        else
        {
            var nextSort = working.Where(item => item.Active && item.Id > 0)
                .Select(item => item.SortOrder).DefaultIfEmpty(0).Max();
            foreach (var dimension in newDimensions) dimension.SortOrder = ++nextSort;
        }

        ValidateLayoutDraft(working, kind);
        var activeRows = working.Count(item => item.Active);
        var otherCount = kind == "row"
            ? _db.QuerySingle<int>(connection,
                "SELECT COUNT(1) FROM physical_audit_columns WHERE cabinet_id=@cabinetId AND active=1;",
                new { cabinetId })
            : _db.QuerySingle<int>(connection,
                "SELECT COUNT(1) FROM physical_audit_rows WHERE cabinet_id=@cabinetId AND active=1;",
                new { cabinetId });
        ValidateDimensions(kind == "row" ? activeRows : otherCount, kind == "row" ? otherCount : activeRows);

        // Capture evidence labels before the temporary NULL used for a name swap.
        var oldBins = changedExisting.ToDictionary(id => id, id => ReadDimensionBins(connection, cabinetId, kind, id)
            .Select(binId => BinByIdAny(connection, binId))
            .Where(bin => bin is not null).Cast<PhysicalAuditBin>().ToList());

        foreach (var id in removed)
            _db.Execute(connection,
                $"UPDATE {table} SET active=0 WHERE id=@id AND cabinet_id=@cabinetId AND active=1;",
                new { id, cabinetId });
        foreach (var id in changedExisting)
            _db.Execute(connection, $"UPDATE {table} SET custom_name=NULL WHERE id=@id AND cabinet_id=@cabinetId;",
                new { id, cabinetId });

        foreach (var dimension in newDimensions)
        {
            _db.Execute(connection,
                $"INSERT INTO {table}(cabinet_id,{numberColumn},custom_name,active,sort_order) " +
                "VALUES(@cabinetId,@number,NULL,1,@sortOrder);",
                new { cabinetId, number = dimension.Number, sortOrder = dimension.SortOrder });
            dimension.Id = (int)_db.NextId(connection);
        }

        foreach (var dimension in working.Where(item => changedExisting.Contains(item.Id) || newDimensions.Contains(item)))
            _db.Execute(connection, $"UPDATE {table} SET custom_name=@name WHERE id=@id AND cabinet_id=@cabinetId;",
                new { name = NullIfEmpty(dimension.CustomName), id = dimension.Id, cabinetId });

        if (completeActiveList)
        {
            foreach (var dimension in desired)
                _db.Execute(connection, $"UPDATE {table} SET sort_order=@sortOrder WHERE id=@id AND cabinet_id=@cabinetId;",
                    new { sortOrder = dimension.SortOrder, id = dimension.Id, cabinetId });
        }

        // Record one append-only entry per affected bin and changed dimension. Run snapshots and
        // their denormalized labels are never updated here.
        foreach (var id in changedExisting)
        {
            var dimension = working.Single(item => item.Id == id);
            foreach (var oldBin in oldBins[id])
            {
                var newBin = BinByIdAny(connection, oldBin.Id)
                    ?? throw new ValidationException("A location changed during the rename; refresh and try again.");
                RecordLocationHistory(connection, actor, newBin, "rename", kind, id,
                    oldBin.LocationLabel, newBin.LocationLabel, oldNames[id], NullIfEmpty(dimension.CustomName),
                    reason: reason ?? "Owner location naming; old audit labels remain in run snapshots.",
                    documentReference: documentReference);
            }
        }
    }

    private static void ValidateLayoutDraft(IReadOnlyList<PhysicalAuditDimension> dimensions, string kind)
    {
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var numbers = new HashSet<int>();
        foreach (var dimension in dimensions)
        {
            if (!numbers.Add(dimension.Number))
                throw new ValidationException($"That {kind} number already exists. Refresh and try again.");
            if (dimension.CustomName is null) continue;
            if (names.ContainsKey(dimension.CustomName))
                throw new ValidationException($"Another {kind} in this cabinet already uses that name (names are case-insensitive).");
            names.Add(dimension.CustomName, dimension.Number.ToString(CultureInfo.InvariantCulture));
        }
    }

    private List<int> ReadDimensionBins(SqliteConnection connection, int cabinetId, string kind, int id) =>
        _db.Query<int>(connection,
            $"SELECT id FROM physical_audit_bins WHERE cabinet_id=@cabinetId AND {(kind == "row" ? "row_id" : "column_id")}=@id ORDER BY id;",
            new { cabinetId, id });

    private void EnsureDimensionRemovable(SqliteConnection connection, int cabinetId, string kind, int id,
        IReadOnlyList<PhysicalAuditDimension> existing)
    {
        var dimension = existing.FirstOrDefault(item => item.Id == id)
            ?? throw new ValidationException($"That {kind} no longer exists.");
        var binIds = ReadDimensionBins(connection, cabinetId, kind, id);
        foreach (var binId in binIds)
        {
            var hasLocationEvidence = _db.QuerySingle<int>(connection,
                "SELECT COUNT(1) FROM physical_audit_locations WHERE bin_id=@binId;", new { binId }) > 0;
            var hasStock = _db.QuerySingle<double>(connection,
                "SELECT COALESCE(SUM(assigned_qty_base),0) FROM physical_audit_locations WHERE bin_id=@binId;",
                new { binId }) > QuantityTolerance;
            var hasHistory = _db.QuerySingle<int>(connection,
                    "SELECT COUNT(1) FROM physical_audit_location_history WHERE bin_id=@binId;", new { binId }) > 0
                || _db.QuerySingle<int>(connection,
                    "SELECT COUNT(1) FROM physical_audit_run_bins WHERE bin_id=@binId;", new { binId }) > 0
                || _db.QuerySingle<int>(connection,
                    "SELECT COUNT(1) FROM physical_audit_run_items WHERE bin_id=@binId;", new { binId }) > 0;
            var hasBinState = _db.QuerySingle<int>(connection,
                    "SELECT COUNT(1) FROM physical_audit_bins WHERE id=@binId AND (checked=1 OR checked_at IS NOT NULL OR note IS NOT NULL);",
                    new { binId }) > 0;
            if (!hasLocationEvidence && !hasStock && !hasHistory && !hasBinState) continue;
            var bin = BinByIdAny(connection, binId);
            var name = bin?.FullLabel ?? ("bin " + binId.ToString(CultureInfo.InvariantCulture));
            throw new ValidationException($"Cannot remove {kind} '{dimension.Label}': {name} has stock, a tick/note, or audit history. Move or retain it first.");
        }
    }

    private void RequireNoOpenAudit(SqliteConnection connection)
    {
        if (_db.QuerySingle<int?>(connection,
                "SELECT id FROM physical_audit_runs WHERE status='open' ORDER BY id DESC LIMIT 1;") is not null)
            throw new ValidationException(OpenAuditLayoutMessage);
    }

    private static string? CleanLocationName(string? value)
    {
        var error = PhysicalAuditLayoutRules.CustomNameError(value);
        if (error is not null) throw new ValidationException(error);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static PhysicalAuditDimension CloneDimension(PhysicalAuditDimension source) => new()
    {
        Id = source.Id, Number = source.Number, CustomName = source.CustomName,
        Active = source.Active, SortOrder = source.SortOrder
    };
}
