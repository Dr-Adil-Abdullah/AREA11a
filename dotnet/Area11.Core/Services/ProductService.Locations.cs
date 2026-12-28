using Area11.Core.Models;
using Area11.Core.Utils;
using Dapper;
using Microsoft.Data.Sqlite;
using System.Globalization;

namespace Area11.Core.Services;

/// <summary>
/// Product location reads and the location half of ProductService's one-transaction writes.
/// Display text is never an identifier: every write resolves existing cabinet, bin and batch IDs.
/// </summary>
public sealed partial class ProductService
{
    private const double LocationQuantityTolerance = 0.0005d;

    private const string ProductLocationLineSelect = @"
SELECT l.id AS LocationId,l.active AS Active,l.note AS Note,
       b.product_id AS ProductId,c.id AS CabinetId,c.name AS CabinetName,
       bin.id AS BinId,b.id AS BatchId,b.batch_no AS BatchNo,b.expiry_date AS ExpiryDate,
       l.assigned_qty_base AS QuantityBase,b.qty_base AS TotalStockBase,
       CAST(COALESCE((SELECT SUM(x.assigned_qty_base) FROM physical_audit_locations x
                      WHERE x.batch_id=b.id AND x.active=1),0) AS REAL) AS AssignedStockBase,
       CAST(b.qty_base-COALESCE((SELECT SUM(x.assigned_qty_base) FROM physical_audit_locations x
                      WHERE x.batch_id=b.id AND x.active=1),0) AS REAL) AS UnassignedStockBase,
       CASE WHEN b.retail_paisa>0 THEN b.retail_paisa ELSE p.retail_paisa END AS RetailPaisa,
       br.row_number AS RowNumber,bc.column_number AS ColumnNumber,
       br.custom_name AS RowName,bc.custom_name AS ColumnName,bin.custom_name AS BinCustomName
FROM physical_audit_locations l
JOIN physical_audit_bins bin ON bin.id=l.bin_id
JOIN physical_audit_cabinets c ON c.id=bin.cabinet_id
JOIN physical_audit_rows br ON br.id=bin.row_id
JOIN physical_audit_columns bc ON bc.id=bin.column_id
JOIN batches b ON b.id=l.batch_id
JOIN products p ON p.id=b.product_id";

    private string ProductLocationNameOrder => PhysicalAuditLocationLabels.NormalizeOrder(
        _settings?.GetString(PhysicalAuditLocationLabels.SettingKey));

    /// <summary>One grouped location read for a product list or the already-in-memory POS catalog.</summary>
    private void DecorateProductLocations(SqliteConnection connection, IEnumerable<Product> products)
    {
        var rows = products.ToList();
        if (rows.Count == 0) return;
        var ids = rows.Select(product => product.Id).Where(id => id > 0).Distinct().ToArray();
        var locations = ids.Length == 0
            ? new List<ProductLocationLine>()
            : ReadLocationLines(connection, null, ids, includeInactive: false, currentOnly: true);

        foreach (var product in rows)
        {
            var productLocations = locations.Where(line => line.ProductId == product.Id).ToList();
            product.AssignedStockBase = productLocations.Sum(line => line.QuantityBase);
            product.HasCurrentLocations = productLocations.Count > 0;
            product.LocationSearchText = string.Join(" ", productLocations.Select(line => line.SearchText));
            product.LocationSummary = productLocations.Count == 0
                ? "Not placed"
                : string.Join(" · ", productLocations
                    .GroupBy(line => new { line.CabinetId, line.BinId })
                    .Select(group =>
                    {
                        var first = group.First();
                        return first.CabinetName + " " + first.BinLabel + " in "
                            + Qty.Format(group.Sum(line => line.QuantityBase));
                    }));
        }
    }

    /// <summary>Current batch/bin rows for a read-only product detail window or the counter.</summary>
    public ServiceResult<List<ProductLocationLine>> GetLocationLines(User? user, int productId,
        ProductReadPurpose purpose = ProductReadPurpose.Catalog)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                ProductReadAccess.Require(_db, connection, _permissions, user, purpose);
                if (productId <= 0) throw new ValidationException("Choose a product first.");
                var rows = ReadLocationLines(connection, productId, null, includeInactive: false, currentOnly: true);
                return ServiceResult<List<ProductLocationLine>>.Success(rows);
            });
        }
        catch (ValidationException exception) { return ServiceResult<List<ProductLocationLine>>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("Product locations could not be read.", exception);
            return ServiceResult<List<ProductLocationLine>>.Fail("The product locations could not be loaded.");
        }
    }

    /// <summary>
    /// Read-only choices for a transaction line. The caller's module purpose is checked, but this
    /// does not grant location-management authority. Zero bin id is the UI's explicit Unassigned choice.
    /// </summary>
    public ServiceResult<ProductLocationEditorData> GetLocationChoices(User? user,
        ProductReadPurpose purpose, int? productId = null)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                ProductReadAccess.Require(_db, connection, _permissions, user, purpose);
                if (productId is <= 0) productId = null;
                var data = new ProductLocationEditorData { ProductId = productId ?? 0 };
                data.Cabinets = ReadLocationCabinetOptions(connection);
                if (productId is int id)
                {
                    data.Batches = ReadLocationBatchOptions(connection, id).Where(batch => batch.Active).ToList();
                    data.Lines = ReadLocationLines(connection, id, null, includeInactive: false, currentOnly: true);
                    data.AssignedBase = data.Lines.Sum(line => line.QuantityBase);
                }
                return ServiceResult<ProductLocationEditorData>.Success(data);
            });
        }
        catch (ValidationException exception) { return ServiceResult<ProductLocationEditorData>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The transaction location choices could not be read.", exception);
            return ServiceResult<ProductLocationEditorData>.Fail("The location choices could not be loaded.");
        }
    }

    /// <summary>
    /// The complete editor snapshot: existing ID choices, current lines and stock projections.
    /// ProductId zero is used only for a new product, which cannot have batches before it is saved.
    /// </summary>
    public ServiceResult<ProductLocationEditorData> GetLocationEditor(User? user, int productId)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                RequireProductWriter(connection, user);
                if (productId < 0) throw new ValidationException("Choose a valid product.");
                var data = new ProductLocationEditorData { ProductId = productId };
                if (productId > 0)
                {
                    var product = _db.QuerySingle<ProductLocationProductRow>(connection,
                        "SELECT id,name,base_unit AS BaseUnit FROM products WHERE id=@id;", new { id = productId })
                        ?? throw new ValidationException("That product no longer exists.");
                    data.ProductName = product.Name;
                    data.BaseUnit = product.BaseUnit;
                    data.TotalStockBase = _db.QuerySingle<double>(connection,
                        "SELECT CAST(COALESCE(SUM(qty_base),0) AS REAL) FROM batches WHERE product_id=@id AND active=1;",
                        new { id = productId });
                    data.Batches = ReadLocationBatchOptions(connection, productId);
                    data.Lines = ReadLocationLines(connection, productId, null, includeInactive: false, currentOnly: false);
                    data.AssignedBase = data.Lines.Sum(line => line.QuantityBase);
                }
                data.Cabinets = ReadLocationCabinetOptions(connection);
                return ServiceResult<ProductLocationEditorData>.Success(data);
            });
        }
        catch (ValidationException exception) { return ServiceResult<ProductLocationEditorData>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The product location editor could not be loaded.", exception);
            return ServiceResult<ProductLocationEditorData>.Fail("The location editor could not be loaded. Refresh before saving.");
        }
    }

    private List<ProductLocationLine> ReadLocationLines(SqliteConnection connection, int? productId,
        IReadOnlyCollection<int>? productIds, bool includeInactive, bool currentOnly)
    {
        if (productIds is { } ids && ids.Count == 0) return new List<ProductLocationLine>();
        var sql = ProductLocationLineSelect + " WHERE 1=1";
        var args = new DynamicParameters();
        if (productId is int id)
        {
            sql += " AND b.product_id=@productId";
            args.Add("productId", id);
        }
        if (productIds is { } wanted)
        {
            sql += " AND b.product_id IN (SELECT value FROM json_each(@productIds))";
            args.Add("productIds", System.Text.Json.JsonSerializer.Serialize(wanted));
        }
        if (!includeInactive) sql += " AND l.active=1";
        if (currentOnly)
        {
            // A deactivated cabinet/row/column is history, not a current shelf location. The
            // editor can still read its active assignment so the owner can move it deliberately.
            sql += " AND b.active=1 AND p.active=1 AND bin.active=1 AND c.active=1 AND br.active=1 AND bc.active=1";
        }
        sql += " ORDER BY b.product_id,c.sort_order,c.name,br.sort_order,bc.sort_order,l.id;";
        var rows = _db.Query<ProductLocationLine>(connection, sql, args);
        foreach (var row in rows) row.NameOrder = ProductLocationNameOrder;
        return rows;
    }

    private List<ProductLocationCabinetOption> ReadLocationCabinetOptions(SqliteConnection connection)
    {
        var cabinets = _db.Query<ProductLocationCabinetOption>(connection,
            "SELECT id,name,active AS Active FROM physical_audit_cabinets ORDER BY sort_order,name COLLATE NOCASE,id;");
        var binRows = _db.Query<LocationBinOptionRow>(connection, @"
SELECT bin.id AS Id,bin.cabinet_id AS CabinetId,c.name AS CabinetName,
       br.row_number AS RowNumber,bc.column_number AS ColumnNumber,
       br.custom_name AS RowName,bc.custom_name AS ColumnName,bin.custom_name AS BinCustomName,
       (bin.active=1 AND c.active=1 AND br.active=1 AND bc.active=1) AS Active
FROM physical_audit_bins bin
JOIN physical_audit_cabinets c ON c.id=bin.cabinet_id
JOIN physical_audit_rows br ON br.id=bin.row_id
JOIN physical_audit_columns bc ON bc.id=bin.column_id
ORDER BY c.sort_order,c.name COLLATE NOCASE,br.sort_order,bc.sort_order,bin.id;");
        foreach (var row in binRows)
        {
            var cabinet = cabinets.FirstOrDefault(item => item.Id == row.CabinetId);
            if (cabinet is null) continue;
            var label = PhysicalAuditLocationLabels.Build(row.RowNumber, row.ColumnNumber,
                row.RowName, row.ColumnName, row.BinCustomName, ProductLocationNameOrder);
            cabinet.Bins.Add(new ProductLocationBinOption
            {
                Id = row.Id, CabinetId = row.CabinetId, CabinetName = row.CabinetName,
                Label = label, Active = row.Active
            });
        }
        return cabinets;
    }

    private List<ProductLocationBatchOption> ReadLocationBatchOptions(SqliteConnection connection, int productId)
    {
        return _db.Query<ProductLocationBatchOption>(connection, @"
SELECT b.id AS Id,b.product_id AS ProductId,b.batch_no AS BatchNo,b.expiry_date AS ExpiryDate,
       b.qty_base AS TotalStockBase,b.active AS Active,
       CAST(COALESCE((SELECT SUM(l.assigned_qty_base) FROM physical_audit_locations l
                      WHERE l.batch_id=b.id AND l.active=1),0) AS REAL) AS AssignedStockBase,
       CAST(b.qty_base-COALESCE((SELECT SUM(l.assigned_qty_base) FROM physical_audit_locations l
                      WHERE l.batch_id=b.id AND l.active=1),0) AS REAL) AS UnassignedStockBase,
       CASE WHEN b.retail_paisa>0 THEN b.retail_paisa ELSE p.retail_paisa END AS RetailPaisa
FROM batches b JOIN products p ON p.id=b.product_id
WHERE b.product_id=@productId
ORDER BY (b.expiry_date IS NULL OR b.expiry_date='') ASC,b.expiry_date ASC,b.id;", new { productId });
    }

    /// <summary>Preflight every line before the product writer changes any field.</summary>
    private void ValidateProductLocationInputs(SqliteConnection connection, int productId,
        IReadOnlyList<ProductLocationLineInput>? inputs, bool isCreate)
    {
        if (inputs is null) return;
        if (isCreate)
        {
            if (inputs.Count > 0)
                throw new ValidationException("A new product has no batches yet. Save it first, then add locations in Product Edit → Locations.");
            return;
        }
        if (productId <= 0) throw new ValidationException("Choose an existing product to edit.");
        if (inputs.Count > 500) throw new ValidationException("A product can have at most 500 location lines in one save.");

        var pairs = new HashSet<(int BinId, int BatchId)>();
        var locationIds = new HashSet<int>();
        var batchTotals = new Dictionary<int, double>();
        var batchStock = new Dictionary<int, double>();
        foreach (var line in inputs)
        {
            if (line is null) throw new ValidationException("A location line is missing.");
            if (line.CabinetId <= 0 || line.BinId <= 0 || line.BatchId <= 0)
                throw new ValidationException("Choose Cabinet → Bin → Batch for every location line. Typed text cannot create a cabinet or bin.");
            if (line.LocationId is int suppliedLocationId && suppliedLocationId <= 0)
                throw new ValidationException("The location row is stale. Refresh the editor before saving.");
            if (line.LocationId is int knownLocationId && !locationIds.Add(knownLocationId))
                throw new ValidationException("The same location row was submitted twice.");
            if (!double.IsFinite(line.QuantityBase) || line.QuantityBase < 0)
                throw new ValidationException("Location quantity must be a real number zero or more.");
            if (line.Note?.Length > 500)
                throw new ValidationException("A location note cannot be longer than 500 characters.");
            if (!pairs.Add((line.BinId, line.BatchId)))
                throw new ValidationException("The same bin and batch cannot appear on two location lines.");

            var bin = _db.QuerySingle<LocationBinValidation>(connection, @"
SELECT bin.cabinet_id AS CabinetId,bin.active AS BinActive,c.active AS CabinetActive,br.active AS RowActive,bc.active AS ColumnActive
FROM physical_audit_bins bin
JOIN physical_audit_cabinets c ON c.id=bin.cabinet_id
JOIN physical_audit_rows br ON br.id=bin.row_id
JOIN physical_audit_columns bc ON bc.id=bin.column_id
WHERE bin.id=@binId AND bin.cabinet_id=@cabinetId;",
                new { binId = line.BinId, cabinetId = line.CabinetId });
            if (bin is null)
                throw new ValidationException("Choose an existing bin from the selected cabinet. Typed text cannot create a cabinet or bin.");
            if (bin.BinActive != 1 || bin.CabinetActive != 1 || bin.RowActive != 1 || bin.ColumnActive != 1)
                throw new ValidationException("The selected cabinet or bin is inactive. Choose an active location or restore it first.");

            if (!batchStock.TryGetValue(line.BatchId, out var totalStock))
            {
                var batch = _db.QuerySingle<LocationBatchValidation>(connection,
                    "SELECT product_id AS ProductId,qty_base AS QtyBase,active AS Active FROM batches WHERE id=@batchId;",
                    new { batchId = line.BatchId });
                if (batch is null || batch.ProductId != productId)
                    throw new ValidationException("Choose a batch that belongs to this product.");
                if (batch.Active != 1)
                    throw new ValidationException("The selected batch is inactive. Choose an active batch.");
                totalStock = batch.QtyBase;
                batchStock[line.BatchId] = totalStock;
            }
            var newTotal = batchTotals.TryGetValue(line.BatchId, out var previous) ? previous + line.QuantityBase : line.QuantityBase;
            if (!double.IsFinite(newTotal)
                || (newTotal > 0 && newTotal > totalStock + LocationQuantityTolerance))
                throw new ValidationException("Assigned quantity cannot exceed the batch Total Stock; Unassigned would be negative.");
            batchTotals[line.BatchId] = newTotal;

            if (line.LocationId is int locationId)
            {
                var ownedRow = _db.QuerySingle<LocationRowValidation>(connection,
                    @"SELECT l.id AS LocationId,l.bin_id AS BinId,l.batch_id AS BatchId,l.active AS Active
                      FROM physical_audit_locations l
                      JOIN batches b ON b.id=l.batch_id
                      WHERE l.id=@locationId AND b.product_id=@productId;",
                    new { locationId, productId });
                if (ownedRow is null)
                    throw new ValidationException("A location row belongs to another product or no longer exists. Refresh before saving.");
                if (ownedRow.Active != 1)
                    throw new ValidationException("A location row is no longer current. Refresh the editor before saving; no changes were made.");
            }

            // LocationId identifies the row loaded in this editor line. A brand-new line must not
            // claim an active pair either: the database uniqueness constraint is only a backstop,
            // not the owner-facing validation. An inactive target row is evidence and may be
            // reactivated deliberately by a new line or by moving the row loaded in this editor.
            var targetRow = _db.QuerySingle<LocationRowValidation>(connection,
                @"SELECT l.id AS LocationId,l.bin_id AS BinId,l.batch_id AS BatchId,l.active AS Active
                  FROM physical_audit_locations l
                  JOIN batches b ON b.id=l.batch_id
                  WHERE l.bin_id=@binId AND l.batch_id=@batchId AND b.product_id=@productId;",
                new { binId = line.BinId, batchId = line.BatchId, productId });
            if (targetRow is { Active: 1 } &&
                (line.LocationId is null || targetRow.LocationId != line.LocationId.Value))
                throw new ValidationException("That batch is already assigned to this bin. Refresh the editor before saving; no changes were made.");
        }
    }

    /// <summary>
    /// Replace the current set without deleting evidence. Only rows that actually changed are
    /// deactivated/reactivated; an identical save is a no-op. All writes stay in the product
    /// writer's transaction, and replaced rows remain in physical_audit_locations with active=0.
    /// </summary>
    private bool SaveProductLocationsInTransaction(SqliteConnection connection, User actor, int productId,
        IReadOnlyList<ProductLocationLineInput> inputs)
    {
        var existing = ReadLocationLines(connection, productId, null, includeInactive: true, currentOnly: false);
        if (existing.Count == 0 && inputs.Count == 0) return false;
        var oldActive = existing.Where(line => line.Active).ToDictionary(line => (line.BinId, line.BatchId));
        var existingByPair = existing.ToDictionary(line => (line.BinId, line.BatchId));
        var existingById = existing.ToDictionary(line => line.LocationId);
        var desiredPairs = inputs.Select(line => (line.BinId, line.BatchId)).ToHashSet();
        foreach (var old in oldActive.Values)
        {
            var pair = (old.BinId, old.BatchId);
            if (!desiredPairs.Contains(pair))
            {
                var explicitSameBatchMove = inputs.Any(line => line.LocationId == old.LocationId
                    && line.BatchId == old.BatchId && line.QuantityBase + LocationQuantityTolerance >= old.QuantityBase);
                if (!explicitSameBatchMove)
                    throw new ValidationException("Use the separate Manual unassign preview and confirmation to remove a location or reduce assigned quantity. No stock was changed.");
            }
            else
            {
                var input = inputs.First(line => (line.BinId, line.BatchId) == pair);
                if (input.QuantityBase + LocationQuantityTolerance < old.QuantityBase)
                    throw new ValidationException("Use the separate Manual unassign preview and confirmation to reduce assigned quantity. No stock was changed.");
            }
        }

        var desiredNotes = new Dictionary<(int BinId, int BatchId), string?>();
        foreach (var line in inputs)
        {
            var pair = (line.BinId, line.BatchId);
            existingByPair.TryGetValue(pair, out var targetRow);
            var sourceRow = line.LocationId is int locationId && existingById.TryGetValue(locationId, out var savedSource)
                ? savedSource
                : null;
            // A moved line carries its own note. A brand-new/reactivated line without an ID keeps
            // the note on the historical row it is returning to.
            var noteRow = sourceRow ?? targetRow;
            desiredNotes[pair] = line.Note is null
                ? noteRow?.Note
                : NullIfEmpty(line.Note.Trim());
        }

        var deactivateIds = new List<int>();
        foreach (var old in oldActive.Values)
        {
            var pair = (old.BinId, old.BatchId);
            if (!desiredPairs.Contains(pair))
            {
                deactivateIds.Add(old.LocationId);
                continue;
            }
            var input = inputs.First(line => (line.BinId, line.BatchId) == pair);
            if (Math.Abs(old.QuantityBase - input.QuantityBase) > LocationQuantityTolerance
                || !string.Equals(old.Note, desiredNotes[pair], StringComparison.Ordinal))
            {
                deactivateIds.Add(old.LocationId);
            }
        }

        var writes = inputs.Where(line =>
        {
            var pair = (line.BinId, line.BatchId);
            if (!existingByPair.TryGetValue(pair, out var oldRow)) return true;
            return !oldRow.Active
                   || Math.Abs(oldRow.QuantityBase - line.QuantityBase) > LocationQuantityTolerance
                   || !string.Equals(oldRow.Note, desiredNotes[pair], StringComparison.Ordinal);
        }).ToList();

        if (deactivateIds.Count == 0 && writes.Count == 0) return false;
        var stamp = Clock.Now();

        // Deactivate every old row that will be changed before reactivating any row. This keeps
        // the database aggregate trigger valid even when quantities move between bins in one save.
        foreach (var id in deactivateIds)
        {
            _db.Execute(connection, @"
UPDATE physical_audit_locations SET active=0,updated_at=@at WHERE id=@id AND active=1;",
                new { at = stamp, id });
        }

        foreach (var line in writes)
        {
            var pair = (line.BinId, line.BatchId);
            var note = desiredNotes[pair];
            if (existingByPair.TryGetValue(pair, out var oldRow))
            {
                _db.Execute(connection, @"
UPDATE physical_audit_locations
SET active=1,assigned_qty_base=@quantity,note=@note,updated_at=@at
WHERE id=@id;", new { quantity = line.QuantityBase, note, at = stamp, id = oldRow.LocationId });
            }
            else
            {
                _db.Execute(connection, @"
INSERT INTO physical_audit_locations
    (bin_id,batch_id,book_qty_base,assigned_qty_base,note,active,created_at,updated_at)
VALUES(@binId,@batchId,@quantity,@quantity,@note,1,@at,@at);",
                    new { binId = line.BinId, batchId = line.BatchId, quantity = line.QuantityBase, note, at = stamp });
            }
        }

        var current = ReadLocationLines(connection, productId, null, includeInactive: false, currentOnly: false)
            .ToDictionary(line => (line.BinId, line.BatchId));
        foreach (var old in oldActive.Values)
        {
            var pair = (old.BinId, old.BatchId);
            if (!desiredPairs.Contains(pair))
                RecordProductLocationHistory(connection, actor, productId, old, null, "unassign");
        }
        foreach (var input in writes)
        {
            var pair = (input.BinId, input.BatchId);
            if (!current.TryGetValue(pair, out var newLine))
                throw new ValidationException("A saved location line could not be verified. Refresh before retrying.");
            existingByPair.TryGetValue(pair, out var oldLine);
            if (oldLine is null || !oldLine.Active)
                RecordProductLocationHistory(connection, actor, productId, null, newLine, "assign");
            else
                RecordProductLocationHistory(connection, actor, productId, oldLine, newLine, "update");
        }

        _audit.Record(connection, actor, "Inventory", "product_locations_saved", "products",
            productId.ToString(CultureInfo.InvariantCulture),
            oldValue: LocationChangeSummary(oldActive.Values),
            newValue: LocationChangeSummary(current.Values),
            details: "Product fields and all location lines were committed in one transaction; replaced rows were soft-deactivated, not deleted.");
        return true;
    }

    private static string LocationChangeSummary(IEnumerable<ProductLocationLine> lines) =>
        string.Join(" · ", lines.Select(line => line.FullLocationLabel
                + (string.IsNullOrWhiteSpace(line.Note) ? string.Empty : " · note: " + line.Note))
            .OrderBy(text => text, StringComparer.Ordinal));

    private void RecordProductLocationHistory(SqliteConnection connection, User actor, int productId,
        ProductLocationLine? oldLine, ProductLocationLine? newLine, string operation)
    {
        var bin = newLine ?? oldLine ?? throw new ValidationException("A location history row needs a bin.");
        var batchId = newLine?.BatchId ?? oldLine?.BatchId ?? 0;
        if (batchId <= 0) throw new ValidationException("A location history row needs a batch.");
        _db.Execute(connection, @"
INSERT INTO physical_audit_location_history(
    bin_id,cabinet_id,operation,entity_type,entity_id,row_number,column_number,
    old_row_number,old_column_number,old_custom_name,new_custom_name,
    old_label,new_label,old_full_label,new_full_label,product_id,batch_id,quantity_base,
    source_bin_id,destination_bin_id,source_label,destination_label,
    actor_id,actor_name,reason,document_reference,changed_at)
VALUES(@binId,@cabinetId,@operation,'product_location',@productId,@row,@column,
       @oldRow,@oldColumn,@oldCustom,@newCustom,@oldLabel,@newLabel,@oldFull,@newFull,
       @productId,@batchId,@quantity,@sourceBin,@destinationBin,@sourceLabel,@destinationLabel,
       @actorId,@actorName,'Product Edit → Locations','',@at);",
            new
            {
                binId = bin.BinId, cabinetId = bin.CabinetId, operation, productId,
                row = bin.RowNumber, column = bin.ColumnNumber,
                oldRow = oldLine?.RowNumber ?? bin.RowNumber, oldColumn = oldLine?.ColumnNumber ?? bin.ColumnNumber,
                oldCustom = oldLine?.BinCustomName, newCustom = newLine?.BinCustomName,
                oldLabel = oldLine?.BinLabel ?? string.Empty, newLabel = newLine?.BinLabel ?? string.Empty,
                oldFull = oldLine?.FullLocationLabel ?? string.Empty, newFull = newLine?.FullLocationLabel ?? string.Empty,
                batchId, quantity = newLine?.QuantityBase ?? oldLine?.QuantityBase ?? 0d,
                sourceBin = oldLine?.BinId, destinationBin = newLine?.BinId,
                sourceLabel = oldLine?.FullLocationLabel, destinationLabel = newLine?.FullLocationLabel,
                actorId = actor.Id, actorName = actor.Name, at = Clock.Now()
            });
    }

    private sealed class ProductLocationProductRow
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string BaseUnit { get; set; } = "tablet";
    }

    private sealed class LocationBinOptionRow
    {
        public int Id { get; set; }
        public int CabinetId { get; set; }
        public string CabinetName { get; set; } = string.Empty;
        public int RowNumber { get; set; }
        public int ColumnNumber { get; set; }
        public string? RowName { get; set; }
        public string? ColumnName { get; set; }
        public string? BinCustomName { get; set; }
        public bool Active { get; set; }
    }

    private sealed class LocationBinValidation
    {
        public int CabinetId { get; set; }
        public int BinActive { get; set; }
        public int CabinetActive { get; set; }
        public int RowActive { get; set; }
        public int ColumnActive { get; set; }
    }

    private sealed class LocationBatchValidation
    {
        public int ProductId { get; set; }
        public double QtyBase { get; set; }
        public int Active { get; set; }
    }

    private sealed class LocationRowValidation
    {
        public int LocationId { get; set; }
        public int BinId { get; set; }
        public int BatchId { get; set; }
        public int Active { get; set; }
    }
}
