using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;

namespace Area11.Core.Services;

/// <summary>
/// Owner-only Excel reconstruction and relocation of existing batch quantities between physical bins.
/// This is deliberately separate from the general workbook editor: no stock, price, balance, secret,
/// counter or product/purchase workflow is editable through this file.
/// </summary>
public sealed class LocationStockWorkbookService
{
    private const double Tolerance = 0.0005d;
    private const string SnapshotHeading = "Snapshot (do not edit)";

    private static readonly HashSet<string> NumericHeadings = new(StringComparer.OrdinalIgnoreCase)
    {
        "Cabinet Id", "Sort Order", "Active", "Bin Id", "Row", "Column", "Row Active", "Column Active",
        "Cabinet Active", "Product Id", "Category Id", "Company Id", "Box strips", "Strip tablets", "Cost",
        "Retail", "VIP price", "Doctor price", "Reorder level", "Track expiry", "Batch Id", "Total Stock",
        "Sample", "Supplier Id", "Purchase Id", "Location Id", "Quantity", "Original Quantity (do not edit)",
        "Batch Total Stock (do not edit)", "Batch Active"
    };

    private static readonly HashSet<string> FlagHeadings = new(StringComparer.OrdinalIgnoreCase)
    {
        "Active", "Row Active", "Column Active", "Cabinet Active", "Batch Active"
    };

    private static readonly string[] CabinetHeadings =
        { "Cabinet Id", "Name", "Sort Order", "Active", SnapshotHeading };

    private static readonly string[] BinHeadings =
    {
        "Bin Id", "Cabinet Id", "Cabinet Name", "Row", "Row Name", "Column", "Column Name",
        "Bin Name", "Full Name", "Active", "Cabinet Active", "Row Active", "Column Active", SnapshotHeading
    };

    private static readonly string[] ProductHeadings =
    {
        "Product Id", "Name", "Generic", "Brand", "Barcode", "Category Id", "Company Id", "Rack",
        "Room", "Pack", "Base Unit", "Box strips", "Strip tablets", "Cost", "Retail", "VIP price",
        "Doctor price", "Reorder level", "Track expiry", "Active", SnapshotHeading
    };

    private static readonly string[] BatchHeadings =
    {
        "Batch Id", "Product Id", "Batch no", "Expiry", "Total Stock", "Cost", "Retail", "VIP price",
        "Doctor price", "Sample", "Supplier Id", "Purchase Id", "Active", SnapshotHeading
    };

    private static readonly string[] LocationHeadings =
    {
        "Location Id", "Product Id", "Product Name", "Batch Id", "Batch No", "Cabinet Id",
        "Cabinet Name", "Bin Id", "Bin Name", "Location Type", "Location", "Quantity",
        "Original Quantity (do not edit)", "Batch Total Stock (do not edit)", "Row Active", "Batch Active",
        SnapshotHeading
    };

    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly LogService _log;

    public LocationStockWorkbookService(Database db, AuditService audit, LogService log)
    {
        _db = db;
        _audit = audit;
        _log = log;
    }

    public bool CanUse(User? user) => user is { Active: true, IsOwner: true };

    /// <summary>Export identity, layout, catalogue/batch facts and every current/historical location row.</summary>
    public ServiceResult<byte[]> Export(User? user)
    {
        if (!CanUse(user)) return ServiceResult<byte[]>.Fail("Only the active owner can export location stock.");
        try
        {
            return _db.Snapshot(connection =>
            {
                OwnerAccess.Require(_db, connection, user);
                var data = LoadData(connection);
                return ServiceResult<byte[]>.Success(XlsxFile.Write(BuildWorkbook(data)));
            });
        }
        catch (ValidationException exception)
        {
            return ServiceResult<byte[]>.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("The location-stock Excel export could not be written.", exception);
            return ServiceResult<byte[]>.Fail("The location-stock Excel workbook could not be written. No shop data was changed.");
        }
    }

    /// <summary>Parse and review a workbook without writing anything to the shop.</summary>
    public ServiceResult<LocationStockImportPreview> PreviewImport(User? user, byte[] bytes)
    {
        if (!CanUse(user)) return ServiceResult<LocationStockImportPreview>.Fail("Only the active owner can preview location stock import.");
        try
        {
            var workbook = XlsxFile.Read(bytes);
            return _db.Snapshot(connection =>
            {
                OwnerAccess.Require(_db, connection, user);
                RequireNoOpenAudit(connection);
                var preview = BuildPreview(connection, workbook);
                preview.SourceDatabase = _db;
                preview.Workbook = workbook;
                return ServiceResult<LocationStockImportPreview>.Success(preview);
            });
        }
        catch (InvalidDataException exception)
        {
            return ServiceResult<LocationStockImportPreview>.Fail("The Excel workbook could not be read. " + exception.Message);
        }
        catch (ValidationException exception)
        {
            return ServiceResult<LocationStockImportPreview>.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("The location-stock Excel preview could not be read.", exception);
            return ServiceResult<LocationStockImportPreview>.Fail("The location-stock Excel preview could not be read. Nothing was changed.");
        }
    }

    /// <summary>
    /// Recheck the exact reviewed plan inside one write transaction. A preview can never be replayed
    /// after a commit, and a concurrent quantity/layout/count change invalidates it.
    /// </summary>
    public ServiceResult<LocationStockImportOutcome> ApplyImport(User? user, LocationStockImportPreview? preview)
    {
        if (!CanUse(user)) return Refuse("Only the active owner can apply location stock import.");
        if (preview is null || !ReferenceEquals(preview.SourceDatabase, _db) || preview.Workbook is null)
            return Refuse("Choose and preview the location workbook again. Nothing was changed.");
        if (preview.ApplyBlocked || !preview.CanApply)
            return Refuse("This preview is already applied, blocked, or has errors. Preview a fresh export; nothing was changed.");

        var observation = new TransactionOutcome();
        var committed = false;
        LocationStockImportOutcome? outcome = null;
        try
        {
            preview.ApplyBlocked = true;
            outcome = _db.Tx(connection =>
            {
                var actor = OwnerAccess.Require(_db, connection, user);
                RequireNoOpenAudit(connection);

                // Build a second review against the current transaction snapshot. It must be exactly
                // the plan the owner saw, not merely a file with the same name.
                var fresh = BuildPreview(connection, preview.Workbook);
                if (fresh.ErrorCount > 0)
                {
                    var reason = fresh.Rows.First(row => row.IsError).Caption;
                    throw new ValidationException("The workbook no longer matches the shop: " + reason
                        + " Preview a fresh export; nothing was changed.");
                }
                if (!string.Equals(fresh.PlanToken, preview.PlanToken, StringComparison.Ordinal))
                    throw new ValidationException("The shop or workbook changed after preview. Preview a fresh export; nothing was changed.");

                // Use the allocations rebuilt from the current transaction snapshot. WritePlan
                // assigns database IDs while writing; never mutate the reviewed preview's plan,
                // especially when a later statement rolls the transaction back.
                return WritePlan(connection, actor, fresh.Allocations);
            }, observation);
            committed = true;
            preview.ApplyBlocked = true;
            return ServiceResult<LocationStockImportOutcome>.Success(outcome);
        }
        catch (Exception exception)
        {
            var noCommit = observation.NoCommitConfirmed;
            if (noCommit) preview.ApplyBlocked = false;
            if (!committed && exception is not ValidationException)
                _log.Error("The location-stock Excel import did not finish safely.", exception);

            if (committed && outcome is not null)
                return ServiceResult<LocationStockImportOutcome>.Success(outcome,
                    "SAVED. The import committed but the local result could not be refreshed; verify history before any retry.");

            var message = noCommit
                ? exception is ValidationException validation
                    ? validation.Message
                    : "The import was rolled back; no stock was changed. Preview again before retrying."
                : "The import outcome is unconfirmed. Verify history and current quantities before retrying; do not apply this preview again.";
            return new ServiceResult<LocationStockImportOutcome> { Error = message, NoCommitConfirmed = noCommit };
        }
    }

    private static ServiceResult<LocationStockImportOutcome> Refuse(string message) =>
        new() { Error = message, NoCommitConfirmed = true };

    private void RequireNoOpenAudit(SqliteConnection connection)
    {
        if (_db.QuerySingle<int?>(connection,
                "SELECT id FROM physical_audit_runs WHERE status='open' ORDER BY id DESC LIMIT 1;") is not null)
            throw new ValidationException("Counting is running. Complete the open audit run before importing locations; nothing was changed.");
    }

    // ============================== coherent export data ==============================

    private WorkbookData LoadData(SqliteConnection connection)
    {
        var data = new WorkbookData
        {
            Cabinets = _db.Query<CabinetState>(connection, @"
SELECT id AS Id,name AS Name,sort_order AS SortOrder,active AS Active
FROM physical_audit_cabinets ORDER BY id;").ToList(),
            Bins = _db.Query<BinState>(connection, @"
SELECT bin.id AS Id,bin.cabinet_id AS CabinetId,c.name AS CabinetName,
       br.row_number AS RowNumber,br.custom_name AS RowName,
       bc.column_number AS ColumnNumber,bc.custom_name AS ColumnName,
       bin.custom_name AS CustomName,bin.active AS Active,
       c.active AS CabinetActive,br.active AS RowActive,bc.active AS ColumnActive
FROM physical_audit_bins bin
JOIN physical_audit_cabinets c ON c.id=bin.cabinet_id
JOIN physical_audit_rows br ON br.id=bin.row_id
JOIN physical_audit_columns bc ON bc.id=bin.column_id
ORDER BY bin.id;").ToList(),
            Products = _db.Query<ProductState>(connection, @"
SELECT id AS Id,name AS Name,generic AS Generic,brand AS Brand,barcode AS Barcode,
       category_id AS CategoryId,company_id AS CompanyId,rack_no AS Rack,room AS Room,
       pack_size_label AS Pack,base_unit AS BaseUnit,box_strips AS BoxStrips,
       strip_tablets AS StripTablets,cost_paisa AS CostPaisa,retail_paisa AS RetailPaisa,
       vip_paisa AS VIPPaisa,doctor_paisa AS DoctorPaisa,reorder_level AS ReorderLevel,
       track_expiry AS TrackExpiry,active AS Active
FROM products ORDER BY id;").ToList(),
            Batches = _db.Query<BatchState>(connection, @"
SELECT b.id AS Id,b.product_id AS ProductId,p.name AS ProductName,b.batch_no AS BatchNo,
       b.expiry_date AS ExpiryDate,b.qty_base AS TotalStockBase,b.cost_paisa AS CostPaisa,
       b.retail_paisa AS RetailPaisa,b.vip_paisa AS VIPPaisa,b.doctor_paisa AS DoctorPaisa,
       b.is_sample AS IsSample,b.supplier_id AS SupplierId,b.purchase_id AS PurchaseId,b.active AS Active,
       CAST(COALESCE((SELECT SUM(l.assigned_qty_base) FROM physical_audit_locations l
                      WHERE l.batch_id=b.id AND l.active=1),0) AS REAL) AS AssignedStockBase
FROM batches b JOIN products p ON p.id=b.product_id ORDER BY b.id;").ToList(),
            Locations = _db.Query<LocationState>(connection, @"
SELECT id AS Id,bin_id AS BinId,batch_id AS BatchId,assigned_qty_base AS Quantity,active AS Active
FROM physical_audit_locations ORDER BY id;").ToList()
        };
        data.CabinetById = data.Cabinets.ToDictionary(row => row.Id);
        data.BinById = data.Bins.ToDictionary(row => row.Id);
        data.ProductById = data.Products.ToDictionary(row => row.Id);
        data.BatchById = data.Batches.ToDictionary(row => row.Id);
        return data;
    }

    private static XlsxWorkbook BuildWorkbook(WorkbookData data)
    {
        var workbook = new XlsxWorkbook();
        workbook.Sheets.Add(CabinetsSheet(data.Cabinets));
        workbook.Sheets.Add(BinsSheet(data.Bins));
        workbook.Sheets.Add(ProductsSheet(data.Products));
        workbook.Sheets.Add(BatchesSheet(data.Batches));
        workbook.Sheets.Add(LocationsSheet(data));
        workbook.Sheets.Add(InstructionsSheet());
        return workbook;
    }

    private static XlsxSheet CabinetsSheet(IEnumerable<CabinetState> source)
    {
        var rows = source.OrderBy(row => row.Id).Select(row =>
        {
            var values = new object?[] { row.Id, row.Name, row.SortOrder, row.Active };
            return WithSnapshot("cabinet", values);
        });
        return Sheet("Cabinets", CabinetHeadings, rows);
    }

    private static XlsxSheet BinsSheet(IEnumerable<BinState> source)
    {
        var rows = source.OrderBy(row => row.Id).Select(row =>
        {
            var values = new object?[]
            {
                row.Id, row.CabinetId, row.CabinetName, row.RowNumber, row.RowName,
                row.ColumnNumber, row.ColumnName, row.LocationLabel, row.FullLabel, row.Active,
                row.CabinetActive, row.RowActive, row.ColumnActive
            };
            return WithSnapshot("bin", values);
        });
        return Sheet("Bins", BinHeadings, rows);
    }

    private static XlsxSheet ProductsSheet(IEnumerable<ProductState> source)
    {
        var rows = source.OrderBy(row => row.Id).Select(row =>
        {
            var values = new object?[]
            {
                row.Id, row.Name, row.Generic, row.Brand, row.Barcode, row.CategoryId, row.CompanyId,
                row.Rack, row.Room, row.Pack, row.BaseUnit, row.BoxStrips, row.StripTablets,
                row.CostPaisa, row.RetailPaisa, row.VIPPaisa, row.DoctorPaisa, row.ReorderLevel,
                row.TrackExpiry, row.Active
            };
            return WithSnapshot("product", values);
        });
        return Sheet("Products", ProductHeadings, rows);
    }

    private static XlsxSheet BatchesSheet(IEnumerable<BatchState> source)
    {
        var rows = source.OrderBy(row => row.Id).Select(row =>
        {
            var values = new object?[]
            {
                row.Id, row.ProductId, row.BatchNo, row.ExpiryDate, row.TotalStockBase,
                row.CostPaisa, row.RetailPaisa, row.VIPPaisa, row.DoctorPaisa, row.IsSample,
                row.SupplierId, row.PurchaseId, row.Active
            };
            return WithSnapshot("batch", values);
        });
        return Sheet("Batches", BatchHeadings, rows);
    }

    private static XlsxSheet LocationsSheet(WorkbookData data)
    {
        var rows = new List<List<string>>();
        foreach (var location in data.Locations.OrderBy(row => row.Id))
        {
            var batch = data.BatchById[location.BatchId];
            var bin = data.BinById[location.BinId];
            var values = LocationValues(location.Id, batch, bin, location.Quantity, location.Quantity,
                location.Active, "Bin");
            rows.Add(WithSnapshot("location", values));
        }
        foreach (var batch in data.Batches.OrderBy(row => row.Id))
        {
            var unassigned = batch.TotalStockBase - batch.AssignedStockBase;
            var values = LocationValues(0, batch, null, unassigned, unassigned, 1, "Unassigned");
            rows.Add(WithSnapshot("unassigned", values));
        }
        return Sheet("Locations", LocationHeadings, rows);
    }

    private static object?[] LocationValues(int locationId, BatchState batch, BinState? bin,
        double quantity, double originalQuantity, int rowActive, string type)
    {
        var isUnassigned = type == "Unassigned";
        return new object?[]
        {
            locationId, batch.ProductId, batch.ProductName, batch.Id, batch.BatchNo,
            isUnassigned ? 0 : bin!.CabinetId, isUnassigned ? "Unassigned" : bin!.CabinetName,
            isUnassigned ? 0 : bin!.Id, isUnassigned ? "Unassigned" : bin!.LocationLabel,
            type, isUnassigned ? "Unassigned" : bin!.FullLabel, quantity, originalQuantity,
            batch.TotalStockBase, rowActive, batch.Active
        };
    }

    private static XlsxSheet InstructionsSheet()
    {
        var sheet = new XlsxSheet { Name = "Instructions" };
        sheet.Rows.Add(new List<string> { "Location stock workbook — owner only" });
        sheet.Rows.Add(new List<string> { "Cabinets, Bins, Products and Batches are read-only evidence. Do not edit their IDs, names, totals or snapshots." });
        sheet.Rows.Add(new List<string> { "On Locations, edit only Quantity. Use 0 for none; do not delete an exported row. Unassigned is the quantity not assigned to a physical bin." });
        sheet.Rows.Add(new List<string> { "For each batch: Bin quantities + Unassigned must equal the existing Batch Total Stock. Total Stock is never changed by import." });
        sheet.Rows.Add(new List<string> { "To use a new existing bin, add a Bin row with Location Id = 0, a blank Snapshot, the correct Batch Id/Bin Id and names, Original Quantity = 0, and adjust Unassigned." });
        sheet.Rows.Add(new List<string> { "Preview first. Any Error line blocks the whole import. Edits to closed cabinet/bin/row/column, an open count, duplicates, stale rows and sum mismatches are refused; unchanged closed/inactive evidence is skipped." });
        sheet.Rows.Add(new List<string> { "Apply is owner-only, one transaction, and writes location history plus the black box. Re-export after a successful apply." });
        return sheet;
    }

    private static XlsxSheet Sheet(string name, IReadOnlyList<string> headings, IEnumerable<List<string>> rows)
    {
        var sheet = new XlsxSheet { Name = name };
        sheet.Rows.Add(headings.ToList());
        sheet.Rows.AddRange(rows);
        return sheet;
    }

    private static List<string> WithSnapshot(string domain, IEnumerable<object?> values)
    {
        var source = values.ToList();
        var snapshot = Fingerprint(new object?[] { domain }.Concat(source));
        return source.Select(Cell).Concat(new[] { snapshot }).ToList();
    }

    private static string Cell(object? value) => value switch
    {
        null => string.Empty,
        bool boolean => boolean ? "1" : "0",
        double number => number.ToString("R", CultureInfo.InvariantCulture),
        float number => number.ToString("R", CultureInfo.InvariantCulture),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
    };

    private static string Fingerprint(IEnumerable<object?> values)
    {
        var text = new StringBuilder();
        foreach (var value in values)
        {
            var cell = Cell(value);
            text.Append(cell.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(cell).Append('|');
        }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    // ============================== preview and validation ==============================

    private LocationStockImportPreview BuildPreview(SqliteConnection connection, XlsxWorkbook workbook)
    {
        var data = LoadData(connection);
        var preview = new LocationStockImportPreview();
        ValidateReadOnlySheet(workbook, "Cabinets", CabinetsSheet(data.Cabinets), preview);
        ValidateReadOnlySheet(workbook, "Bins", BinsSheet(data.Bins), preview);
        ValidateReadOnlySheet(workbook, "Products", ProductsSheet(data.Products), preview);
        ValidateReadOnlySheet(workbook, "Batches", BatchesSheet(data.Batches), preview);
        ValidateLocations(workbook, data, preview);
        preview.PlanToken = MakePlanToken(preview);
        return preview;
    }

    private static void ValidateReadOnlySheet(XlsxWorkbook workbook, string name, XlsxSheet expected,
        LocationStockImportPreview preview)
    {
        var actual = workbook.Sheet(name);
        if (actual is null)
        {
            Error(preview, name, 1, name, "The required worksheet is missing.");
            return;
        }
        if (actual.Rows.Count == 0)
        {
            Error(preview, name, 1, name, "The worksheet is empty; its headings are missing.");
            return;
        }

        var map = CsvReader.HeaderMap(actual.Rows[0]);
        if (!HasHeadings(actual.Rows[0], expected.Rows[0], map))
        {
            Error(preview, name, 1, name, "One or more required headings are missing or duplicated.");
            return;
        }

        var expectedRows = expected.Rows.Skip(1).ToDictionary(row => row[0], StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 1; index < actual.Rows.Count; index++)
        {
            var row = actual.Rows[index];
            if (row.All(string.IsNullOrWhiteSpace)) continue;
            var line = index + 1;
            var id = Value(row, map, expected.Rows[0][0]).Trim();
            if (!seen.Add(id))
            {
                Error(preview, name, line, id, "Duplicate row ID; each exported row must appear once.");
                continue;
            }
            if (!expectedRows.TryGetValue(id, out var expectedRow))
            {
                Error(preview, name, line, id, "This ID is not in the current shop; export a fresh workbook.");
                continue;
            }
            for (var column = 0; column < expected.Rows[0].Count; column++)
            {
                var heading = expected.Rows[0][column];
                var actualValue = Value(row, map, heading);
                var expectedValue = column < expectedRow.Count ? expectedRow[column] : string.Empty;
                if (heading == SnapshotHeading)
                {
                    if (!string.Equals(actualValue, expectedValue, StringComparison.Ordinal))
                        Error(preview, name, line, id, "The snapshot changed; export a fresh workbook.");
                }
                else if (!SameCell(actualValue, expectedValue, heading))
                {
                    Error(preview, name, line, id,
                        $"{heading} is read-only and does not match the shop; use the relevant editor, not Excel.");
                }
            }
        }
        foreach (var missing in expectedRows.Keys.Where(id => !seen.Contains(id)))
            Error(preview, name, 1, missing, "An exported row is missing; restore it or export a fresh workbook.");
    }

    private static void ValidateLocations(XlsxWorkbook workbook, WorkbookData data,
        LocationStockImportPreview preview)
    {
        var actual = workbook.Sheet("Locations");
        if (actual is null)
        {
            Error(preview, "Locations", 1, "Locations", "The required Locations worksheet is missing.");
            return;
        }
        var expectedSheet = LocationsSheet(data);
        if (actual.Rows.Count == 0)
        {
            Error(preview, "Locations", 1, "Locations", "The worksheet is empty; its headings are missing.");
            return;
        }
        var map = CsvReader.HeaderMap(actual.Rows[0]);
        if (!HasHeadings(actual.Rows[0], LocationHeadings, map))
        {
            Error(preview, "Locations", 1, "Locations", "One or more required Locations headings are missing or duplicated.");
            return;
        }

        var expectedRows = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var row in expectedSheet.Rows.Skip(1))
        {
            var mapExpected = CsvReader.HeaderMap(expectedSheet.Rows[0]);
            var type = Value(row, mapExpected, "Location Type");
            var batchId = Value(row, mapExpected, "Batch Id");
            var key = type == "Unassigned" ? "U:" + batchId : "L:" + Value(row, mapExpected, "Location Id");
            expectedRows[key] = row;
        }

        var parsed = new List<ParsedLocationRow>();
        var seenExpected = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 1; index < actual.Rows.Count; index++)
        {
            var cells = actual.Rows[index];
            if (cells.All(string.IsNullOrWhiteSpace)) continue;
            var line = index + 1;
            var item = new ParsedLocationRow { Line = line, Cells = cells, Map = map };
            parsed.Add(item);
            ParseLocationRow(item, data, expectedRows, seenExpected, preview);
        }

        // A missing exported row is not silently interpreted as zero. The owner can set Quantity to 0.
        foreach (var key in expectedRows.Keys.Where(key => !seenExpected.Contains(key)))
            Error(preview, "Locations", 1, key, "An exported location row is missing; restore it or set its Quantity to 0 in a fresh export.");

        // Duplicate current/new batch-bin (and duplicate Unassigned) lines are never summed into
        // a double write. An unchanged inactive historical row is evidence, not a second current
        // allocation: one deliberate new line may reactivate that stable row. Two new/current
        // lines for the same pair are still always refused.
        var duplicateBatches = new HashSet<int>();
        foreach (var group in parsed.Where(item => item.BatchId > 0)
                     .GroupBy(item => item.BatchId + "|" + item.BinId))
        {
            var current = group.Where(item => item.IsNew || item.IsCurrent).ToList();
            if (current.Count <= 1) continue;
            foreach (var item in current)
            {
                duplicateBatches.Add(item.BatchId);
                MarkError(item, "Duplicate entry for this batch and bin/Unassigned; each current line must appear once.");
                item.Allocation = null;
            }
        }

        // Only current rows participate in conservation. A batch already refused for duplicates
        // is not also given a misleading secondary sum error caused by removing those rows. Inactive evidence rows stay visible but do
        // not inflate the sum. Every affected Excel line gets the actual and expected totals.
        foreach (var group in parsed.Where(item => item.BatchId > 0 && item.BatchActive == 1
                         && item.QuantityValid && item.IsCurrent && !duplicateBatches.Contains(item.BatchId))
                         .GroupBy(item => item.BatchId))
        {
            if (!data.BatchById.TryGetValue(group.Key, out var batch)) continue;
            var sum = group.Sum(item => item.Quantity);
            if (Math.Abs(sum - batch.TotalStockBase) > Tolerance)
            {
                var reason = $"Excel quantities total {QtyText(sum)}; actual batch Total Stock is {QtyText(batch.TotalStockBase)}. "
                    + "Correct the bin and Unassigned quantities; total stock will not be changed.";
                foreach (var item in group) MarkError(item, reason);
            }
        }

        foreach (var item in parsed)
        {
            if (item.HasError)
            {
                item.Allocation = null;
                continue;
            }
            var changed = Math.Abs(item.Quantity - item.OldQuantity) > Tolerance;
            var productActive = item.Batch is not null
                && data.ProductById.TryGetValue(item.Batch.ProductId, out var product) && product.Active == 1;
            var inactive = item.BatchActive != 1 || !productActive || (!item.IsNew && item.RowActive != 1);
            if (inactive)
            {
                if (changed)
                    MarkError(item, "This batch/location is inactive. Edit is refused; unchanged evidence is only skipped. Use a fresh export and an active location.");
                else
                {
                    item.PreviewRow.State = LocationStockRowState.Skipped;
                    item.PreviewRow.Message = "Inactive batch/location evidence; unchanged and not applied.";
                }
                item.Allocation = null;
                continue;
            }
            if (item.Type == "Bin" && item.Bin is not null && !item.Bin.Usable)
            {
                if (item.IsNew || changed)
                    MarkError(item, "The cabinet, bin, row or column is closed; the quantity edit is refused. Choose an active location.");
                else
                {
                    item.PreviewRow.State = LocationStockRowState.Skipped;
                    item.PreviewRow.Message = "Closed location evidence; unchanged and not applied.";
                }
                item.Allocation = null;
                continue;
            }
            if (item.IsNew && Math.Abs(item.Quantity) <= Tolerance)
            {
                item.PreviewRow.State = LocationStockRowState.Skipped;
                item.PreviewRow.Message = "Zero new line; no location row will be created.";
                continue;
            }
            if (!changed)
            {
                item.PreviewRow.State = LocationStockRowState.Same;
                item.PreviewRow.Before = QtyText(item.OldQuantity);
            }
            else
            {
                item.PreviewRow.State = LocationStockRowState.Ready;
                item.PreviewRow.Before = QtyText(item.OldQuantity);
                item.PreviewRow.After = QtyText(item.Quantity);
            }
            if (item.Type == "Bin")
            {
                item.Allocation = new LocationStockAllocation
                {
                    Line = item.Line, BatchId = item.BatchId, LocationId = item.LocationId > 0 ? item.LocationId : null,
                    TargetLocationId = item.TargetLocationId,
                    BinId = item.BinId, OldQuantity = item.OldQuantity, NewQuantity = item.Quantity,
                    IsNew = item.IsNew, Key = item.BatchId + "|" + item.BinId
                };
                preview.Allocations.Add(item.Allocation);
            }
        }
    }

    private static void ParseLocationRow(ParsedLocationRow item, WorkbookData data,
        IReadOnlyDictionary<string, List<string>> expectedRows, ISet<string> seenExpected,
        LocationStockImportPreview preview)
    {
        var row = item.Cells;
        var map = item.Map;
        var locationIdValid = TryPositiveInt(Value(row, map, "Location Id"), true, out var locationId);
        var batchIdValid = TryPositiveInt(Value(row, map, "Batch Id"), false, out var batchId);
        var binIdValid = TryPositiveInt(Value(row, map, "Bin Id"), true, out var binId);
        var productIdValid = TryPositiveInt(Value(row, map, "Product Id"), false, out var productId);
        var cabinetIdValid = TryPositiveInt(Value(row, map, "Cabinet Id"), true, out var cabinetId);
        var rowActiveValid = TryFlag(Value(row, map, "Row Active"), out var rowActive);
        var batchActiveValid = TryFlag(Value(row, map, "Batch Active"), out var batchActive);
        var type = Value(row, map, "Location Type").Trim();
        item.LocationId = locationId;
        item.BatchId = batchId;
        item.BinId = binId;
        item.ProductId = productId;
        item.CabinetId = cabinetId;
        item.Type = type;
        item.RowActive = rowActive;
        item.BatchActive = batchActive;
        item.IsCurrent = type == "Unassigned" || item.RowActive == 1;
        item.Key = $"batch {batchId} · {type} · bin {binId}";

        var previewRow = new LocationStockImportRow
        {
            Line = item.Line, Sheet = "Locations", Key = item.Key, State = LocationStockRowState.Same
        };
        item.PreviewRow = previewRow;
        preview.Rows.Add(previewRow);

        // Do not let a malformed ID or flag collapse to zero and turn an exported/stale row into
        // a seemingly new allocation. In particular, Location Id is the identity used to find
        // historical evidence; a negative or non-numeric value must never mean "new".
        if (!locationIdValid || !batchIdValid || !binIdValid || !productIdValid || !cabinetIdValid)
        {
            MarkError(item, "Location, batch, product, cabinet and bin IDs must be valid non-negative integers; required IDs must be positive.");
            return;
        }
        if (!rowActiveValid || !batchActiveValid)
        {
            MarkError(item, "Row Active and Batch Active must each be 0 or 1.");
            return;
        }

        if (batchId <= 0 || productId <= 0 || (type != "Bin" && type != "Unassigned"))
        {
            MarkError(item, "Batch Id, Product Id and Location Type (Bin or Unassigned) are required.");
            return;
        }
        if (type == "Unassigned" && (locationId != 0 || binId != 0 || cabinetId != 0))
        {
            MarkError(item, "Unassigned must have Location Id = 0, Bin Id = 0 and Cabinet Id = 0.");
            return;
        }
        if (type == "Bin" && binId <= 0)
        {
            MarkError(item, "A Bin row needs a positive Bin Id.");
            return;
        }

        var key = type == "Unassigned" ? "U:" + batchId : locationId > 0 ? "L:" + locationId : "N:" + item.Line;
        if (expectedRows.TryGetValue(key, out var expected))
        {
            seenExpected.Add(key);
            item.IsNew = false;
            var expectedMap = CsvReader.HeaderMap(LocationHeadings);
            for (var column = 0; column < LocationHeadings.Length; column++)
            {
                var heading = LocationHeadings[column];
                if (heading == "Quantity") continue; // the one editable value
                var actualValue = Value(row, map, heading);
                var expectedValue = column < expected.Count ? expected[column] : string.Empty;
                if (heading == SnapshotHeading)
                {
                    if (!string.Equals(actualValue, expectedValue, StringComparison.Ordinal))
                        MarkError(item, "The snapshot changed or this row was already applied; export a fresh workbook.");
                }
                else if (!SameCell(actualValue, expectedValue, heading))
                {
                    MarkError(item, $"{heading} does not match the exported/current row; only Quantity may be edited.");
                }
            }
            item.OldQuantity = Number(Value(expected, expectedMap, "Original Quantity (do not edit)"));
            item.Expected = expected;
        }
        else if (key.StartsWith("L:", StringComparison.Ordinal) || key.StartsWith("U:", StringComparison.Ordinal))
        {
            MarkError(item, "This exported location row no longer exists; export a fresh workbook.");
            return;
        }
        else
        {
            item.IsNew = true;
            var snapshot = Value(row, map, SnapshotHeading).Trim();
            var original = Value(row, map, "Original Quantity (do not edit)").Trim();
            var originalValid = TryQuantity(original, out var originalQuantity)
                && Math.Abs(originalQuantity) <= Tolerance;
            if (snapshot.Length != 0 || !originalValid)
            {
                MarkError(item, "A new Bin row needs a blank Snapshot and a numeric Original Quantity = 0.");
                return;
            }
            if (!data.BatchById.TryGetValue(batchId, out var batch) || batch.ProductId != productId)
            {
                MarkError(item, "Batch Id and Product Id do not belong together; use the exported IDs.");
                return;
            }
            if (!data.BinById.TryGetValue(binId, out var bin) || bin.CabinetId != cabinetId)
            {
                MarkError(item, "Cabinet Id and Bin Id do not belong together; use the exported layout IDs.");
                return;
            }
            var historical = data.Locations.FirstOrDefault(row => row.BatchId == batchId && row.BinId == binId);
            if (historical is { Active: 1 })
            {
                MarkError(item, "That batch/bin is already active; edit its exported row instead of adding a duplicate.");
                return;
            }
            // An inactive row is evidence, not a current assignment. As in the manual editor,
            // a deliberately new line may reactivate that stable row instead of inserting a
            // duplicate (the database has a unique bin/batch constraint).
            item.TargetLocationId = historical?.Id;
            if (!data.ProductById.TryGetValue(productId, out var product))
            {
                MarkError(item, "Product Id is not in the current shop.");
                return;
            }
            if (product.Active != 1 || batch.Active != 1)
            {
                MarkError(item, "A new allocation needs an active product and batch.");
                return;
            }
            if (!SameCell(Value(row, map, "Product Name"), batch.ProductName, "Product Name")
                || !SameCell(Value(row, map, "Batch No"), batch.BatchNo, "Batch No")
                || !SameCell(Value(row, map, "Cabinet Name"), bin.CabinetName, "Cabinet Name")
                || !SameCell(Value(row, map, "Bin Name"), bin.LocationLabel, "Bin Name")
                || !SameCell(Value(row, map, "Location"), bin.FullLabel, "Location"))
            {
                MarkError(item, "Names/labels do not match the current IDs; use the exact exported names.");
                return;
            }
            if (!SameCell(Value(row, map, "Batch Total Stock (do not edit)"), Cell(batch.TotalStockBase), "Batch Total Stock"))
            {
                MarkError(item, "Batch Total Stock is read-only and does not match the shop.");
                return;
            }
            if (item.RowActive != 1 || item.BatchActive != 1)
            {
                MarkError(item, "A new allocation needs an active row and active batch.");
                return;
            }
            item.Bin = bin;
            item.Batch = batch;
            item.OldQuantity = 0d;
        }

        var quantityText = Value(row, map, "Quantity");
        var validQuantity = TryQuantity(quantityText, out var quantity);
        // A legacy negative batch can have a negative Unassigned snapshot. Preserve that exact
        // evidence on an unchanged exported row; never permit a new/edited negative quantity.
        var unchangedLegacyUnassigned = type == "Unassigned" && !item.IsNew
            && Math.Abs(quantity - item.OldQuantity) <= Tolerance;
        if (!validQuantity || (quantity < 0 && !unchangedLegacyUnassigned))
        {
            MarkError(item, "Quantity must be a real number zero or more; use 0 for none. An unchanged legacy negative Unassigned snapshot is evidence only.");
            return;
        }
        item.Quantity = quantity;
        if (!item.HasError) item.QuantityValid = true;
        if (!item.IsNew)
        {
            if (!data.BatchById.TryGetValue(batchId, out var batch) || batch.ProductId != productId)
                MarkError(item, "Batch Id and Product Id do not belong together.");
            else item.Batch = batch;
            if (type == "Bin")
            {
                if (!data.BinById.TryGetValue(binId, out var bin)) MarkError(item, "Bin Id is not in the current layout.");
                else item.Bin = bin;
            }
        }
        if (item.Batch is not null && !SameCell(Value(row, map, "Batch Total Stock (do not edit)"), Cell(item.Batch.TotalStockBase), "Batch Total Stock"))
            MarkError(item, "Batch Total Stock is read-only and does not match the shop.");
    }

    private static bool HasHeadings(IReadOnlyList<string> actual, IReadOnlyList<string> required,
        IReadOnlyDictionary<string, int> map)
    {
        var normalized = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var heading in actual)
        {
            var key = CsvReader.Normalise(heading);
            if (key.Length > 0 && !normalized.Add(key)) return false;
        }
        return required.All(heading => map.ContainsKey(CsvReader.Normalise(heading)));
    }

    private static string Value(IReadOnlyList<string> row, IReadOnlyDictionary<string, int> map, string heading)
    {
        var key = CsvReader.Normalise(heading);
        if (!map.TryGetValue(key, out var index) || index < 0 || index >= row.Count) return string.Empty;
        return row[index] ?? string.Empty;
    }

    private static bool SameCell(string actual, string expected, string heading)
    {
        if (string.Equals(actual.Trim(), expected.Trim(), StringComparison.Ordinal)) return true;
        if (heading.Contains("Snapshot", StringComparison.OrdinalIgnoreCase))
            return false;
        if (FlagHeadings.Contains(heading))
            return TryFlag(actual, out var actualFlag) && TryFlag(expected, out var expectedFlag)
                && actualFlag == expectedFlag;
        if (!NumericHeadings.Contains(heading))
            return false;
        if (TryNumber(actual, out var left) && TryNumber(expected, out var right))
            return double.IsFinite(left) && double.IsFinite(right) && Math.Abs(left - right) <= Tolerance;
        return false;
    }

    private static bool TryPositiveInt(string text, bool allowZero, out int value)
    {
        value = 0;
        if (int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
        {
            if (parsed < 0 || (!allowZero && parsed == 0)) return false;
            value = parsed;
            return true;
        }
        // Excel may save an integer-looking numeric cell as 1.0. Accept that representation,
        // but never turn a negative, fractional, non-finite or non-numeric ID into zero/new.
        if (!TryNumber(text, out var number) || !double.IsFinite(number)
            || number < 0 || number > int.MaxValue || number != Math.Truncate(number)
            || (!allowZero && number == 0)) return false;
        value = (int)number;
        return true;
    }

    private static bool TryFlag(string text, out int value)
    {
        value = 0;
        var trimmed = text.Trim();
        if (trimmed.Equals("true", StringComparison.OrdinalIgnoreCase))
        {
            value = 1;
            return true;
        }
        if (trimmed.Equals("false", StringComparison.OrdinalIgnoreCase)) return true;
        if (!TryNumber(trimmed, out var number) || !double.IsFinite(number)) return false;
        if (Math.Abs(number) <= Tolerance) return true;
        if (Math.Abs(number - 1d) <= Tolerance)
        {
            value = 1;
            return true;
        }
        return false;
    }

    private static double Number(string text) => TryNumber(text, out var value) ? value : 0d;

    private static bool TryQuantity(string text, out double value) => TryNumber(text, out value)
        && double.IsFinite(value);

    private static bool TryNumber(string text, out double value)
    {
        return double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            || double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out value);
    }

    private static string QtyText(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static void Error(LocationStockImportPreview preview, string sheet, int line, string key, string message)
    {
        preview.Rows.Add(new LocationStockImportRow
        {
            Sheet = sheet, Line = line, Key = key, State = LocationStockRowState.Error, Message = message
        });
    }

    private static void MarkError(ParsedLocationRow item, string message)
    {
        item.HasError = true;
        if (!item.PreviewRow.IsError)
        {
            item.PreviewRow.State = LocationStockRowState.Error;
            item.PreviewRow.Message = message;
        }
        else if (!item.PreviewRow.Message.Contains(message, StringComparison.Ordinal))
        {
            item.PreviewRow.Message += " " + message;
        }
        item.QuantityValid = false;
        item.Allocation = null;
    }

    private static string MakePlanToken(LocationStockImportPreview preview)
    {
        var rows = preview.Rows.OrderBy(row => row.Sheet).ThenBy(row => row.Line).ThenBy(row => row.Key)
            .Select(row => string.Join("|", row.Sheet, row.Line, row.Key, row.State, row.Before, row.After, row.Message));
        var allocations = preview.Allocations.OrderBy(item => item.Line).Select(item => string.Join("|",
            item.Line, item.BatchId, item.LocationId, item.TargetLocationId, item.BinId, item.OldQuantity, item.NewQuantity, item.IsNew));
        return Fingerprint(rows.Concat(allocations).Select(value => (object?)value));
    }

    // ============================== transactional write ==============================

    private LocationStockImportOutcome WritePlan(SqliteConnection connection, User actor,
        IReadOnlyList<LocationStockAllocation> allocations)
    {
        var data = LoadData(connection);
        var changes = allocations.Where(item => item.IsNew
                ? item.NewQuantity > Tolerance
                : Math.Abs(item.NewQuantity - item.OldQuantity) > Tolerance)
            .ToList();
        if (changes.Count == 0) throw new ValidationException("There are no location changes to apply.");

        var affectedBatches = changes.Select(item => item.BatchId).Distinct().ToList();
        var beforeTotals = new Dictionary<int, double>();
        var expectedAssigned = new Dictionary<int, double>();
        foreach (var batchId in affectedBatches)
        {
            if (!data.BatchById.TryGetValue(batchId, out var batch) || batch.Active != 1
                || !data.ProductById.TryGetValue(batch.ProductId, out var product) || product.Active != 1)
                throw new ValidationException("A batch or product is no longer active; preview a fresh export.");
            beforeTotals[batchId] = batch.TotalStockBase;
            expectedAssigned[batchId] = batch.AssignedStockBase;
        }

        // Preflight every row before the first write. Existing rows must still have the exact old
        // quantity; new rows may not collide with either current or historical evidence.
        foreach (var change in changes)
        {
            if (!data.BatchById.TryGetValue(change.BatchId, out var batch) || batch.Active != 1
                || !data.BinById.TryGetValue(change.BinId, out var bin) || !bin.Usable)
                throw new ValidationException("A batch or location is no longer active; preview a fresh export.");
            if (change.IsNew)
            {
                var pair = data.Locations.FirstOrDefault(row => row.BatchId == change.BatchId && row.BinId == change.BinId);
                if (pair is { Active: 1 })
                    throw new ValidationException("That batch/bin is already active; refresh and use the existing row.");
                if (pair is null)
                {
                    if (change.TargetLocationId.HasValue)
                        throw new ValidationException("The historical location row no longer exists; preview a fresh export.");
                }
                else if (pair.Active != 0 || change.TargetLocationId != pair.Id)
                {
                    throw new ValidationException("The historical location row changed; preview a fresh export.");
                }
                expectedAssigned[change.BatchId] += change.NewQuantity;
            }
            else
            {
                var location = data.Locations.FirstOrDefault(row => row.Id == change.LocationId);
                if (location is null || location.Active != 1 || location.BatchId != change.BatchId
                    || location.BinId != change.BinId || Math.Abs(location.Quantity - change.OldQuantity) > Tolerance)
                    throw new ValidationException("A location quantity changed after preview; nothing was changed. Preview again.");
                expectedAssigned[change.BatchId] += change.NewQuantity - change.OldQuantity;
            }
        }

        var stamp = Clock.Now();
        // Deactivate changed old rows first. This lets a move between two bins pass the database's
        // aggregate assignment trigger even when the destination is increased before the source.
        foreach (var change in changes.Where(item => !item.IsNew))
        {
            var changed = _db.Execute(connection, @"
UPDATE physical_audit_locations SET active=0,updated_at=@at
WHERE id=@id AND active=1 AND assigned_qty_base=@old;",
                new { at = stamp, id = change.LocationId, old = change.OldQuantity });
            if (changed != 1) throw new ValidationException("A location changed during import; the transaction was rolled back.");
        }

        foreach (var change in changes)
        {
            if (change.IsNew)
            {
                if (change.TargetLocationId is int reusedLocationId)
                {
                    var changed = _db.Execute(connection, @"
UPDATE physical_audit_locations
SET active=1,assigned_qty_base=@quantity,updated_at=@at
WHERE id=@id AND active=0 AND batch_id=@batchId AND bin_id=@binId;",
                        new { quantity = change.NewQuantity, at = stamp, id = reusedLocationId,
                            batchId = change.BatchId, binId = change.BinId });
                    if (changed != 1) throw new ValidationException("The historical location could not be reactivated; the transaction was rolled back.");
                    change.LocationId = reusedLocationId;
                }
                else
                {
                    _db.Execute(connection, @"
INSERT INTO physical_audit_locations
    (bin_id,batch_id,book_qty_base,assigned_qty_base,note,active,created_at,updated_at)
VALUES(@binId,@batchId,@quantity,@quantity,NULL,1,@at,@at);",
                        new { binId = change.BinId, batchId = change.BatchId, quantity = change.NewQuantity, at = stamp });
                    change.LocationId = (int)_db.NextId(connection);
                }
            }
            else if (change.NewQuantity > Tolerance)
            {
                var changed = _db.Execute(connection, @"
UPDATE physical_audit_locations
SET active=1,assigned_qty_base=@quantity,updated_at=@at
WHERE id=@id AND active=0 AND batch_id=@batchId AND bin_id=@binId;",
                    new { quantity = change.NewQuantity, at = stamp, id = change.LocationId,
                        batchId = change.BatchId, binId = change.BinId });
                if (changed != 1) throw new ValidationException("A location could not be restored; the transaction was rolled back.");
            }
            // A zero existing row remains inactive evidence; no batch stock field is written.
        }

        // Verify both sides of the invariant before any history/audit row can commit.
        foreach (var batchId in affectedBatches)
        {
            var total = _db.QuerySingle<double>(connection, "SELECT qty_base FROM batches WHERE id=@id;", new { id = batchId });
            var assigned = _db.QuerySingle<double>(connection, @"
SELECT CAST(COALESCE(SUM(assigned_qty_base),0) AS REAL) FROM physical_audit_locations
WHERE batch_id=@batchId AND active=1;", new { batchId });
            if (Math.Abs(total - beforeTotals[batchId]) > Tolerance
                || Math.Abs(assigned - expectedAssigned[batchId]) > Tolerance
                || assigned < -Tolerance || assigned > total + Tolerance)
                throw new ValidationException("Total Stock or Assigned quantity changed unexpectedly; the transaction was rolled back.");
        }

        var oldSummary = string.Join(" · ", changes.Select(item => $"{item.BatchId}/{item.BinId}: {QtyText(item.OldQuantity)}"));
        var newSummary = string.Join(" · ", changes.Select(item => $"{item.BatchId}/{item.BinId}: {QtyText(item.NewQuantity)}"));
        foreach (var change in changes)
        {
            var batch = data.BatchById[change.BatchId];
            var bin = data.BinById[change.BinId];
            RecordHistory(connection, actor, change, batch, bin);
        }
        _audit.Record(connection, actor, "PhysicalAudit", "excel_location_import", "physical_audit_locations",
            details: "Owner-approved Excel location allocation; total stock unchanged.",
            oldValue: oldSummary, newValue: newSummary);

        return new LocationStockImportOutcome { ChangedLines = changes.Count, Batches = affectedBatches.Count };
    }

    private void RecordHistory(SqliteConnection connection, User actor, LocationStockAllocation change,
        BatchState batch, BinState bin)
    {
        var delta = change.NewQuantity - change.OldQuantity;
        _db.Execute(connection, @"
INSERT INTO physical_audit_location_history(
    bin_id,cabinet_id,operation,entity_type,entity_id,row_number,column_number,
    old_row_number,old_column_number,old_custom_name,new_custom_name,
    old_label,new_label,old_full_label,new_full_label,product_id,batch_id,quantity_base,
    source_bin_id,destination_bin_id,source_label,destination_label,
    actor_id,actor_name,reason,document_reference,changed_at)
VALUES(@binId,@cabinetId,'excel_import','excel_location',@entityId,@row,@column,
       @row,@column,@custom,@custom,@label,@label,@oldFull,@newFull,@productId,@batchId,@delta,
       @sourceBin,@destinationBin,@sourceLabel,@destinationLabel,
       @actorId,@actorName,'Excel location import; Total Stock unchanged','Location Stock Workbook',@at);",
            new
            {
                binId = bin.Id, cabinetId = bin.CabinetId, entityId = change.LocationId ?? 0,
                row = bin.RowNumber, column = bin.ColumnNumber, custom = bin.CustomName,
                label = bin.LocationLabel, oldFull = change.IsNew ? string.Empty : bin.FullLabel,
                newFull = bin.FullLabel, productId = batch.ProductId, batchId = batch.Id, delta,
                sourceBin = delta < 0 ? (int?)bin.Id : null,
                destinationBin = delta > 0 ? (int?)bin.Id : null,
                sourceLabel = delta < 0 ? bin.FullLabel : null,
                destinationLabel = delta > 0 ? bin.FullLabel : null,
                actorId = actor.Id, actorName = actor.Name, at = Clock.Now()
            });
    }

    // ============================== row/state types ==============================

    private sealed class WorkbookData
    {
        public List<CabinetState> Cabinets { get; set; } = new();
        public List<BinState> Bins { get; set; } = new();
        public List<ProductState> Products { get; set; } = new();
        public List<BatchState> Batches { get; set; } = new();
        public List<LocationState> Locations { get; set; } = new();
        public Dictionary<int, CabinetState> CabinetById { get; set; } = new();
        public Dictionary<int, BinState> BinById { get; set; } = new();
        public Dictionary<int, ProductState> ProductById { get; set; } = new();
        public Dictionary<int, BatchState> BatchById { get; set; } = new();
    }

    private sealed class CabinetState
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int SortOrder { get; set; }
        public int Active { get; set; }
    }

    private sealed class BinState
    {
        public int Id { get; set; }
        public int CabinetId { get; set; }
        public string CabinetName { get; set; } = string.Empty;
        public int RowNumber { get; set; }
        public string? RowName { get; set; }
        public int ColumnNumber { get; set; }
        public string? ColumnName { get; set; }
        public string? CustomName { get; set; }
        public int Active { get; set; }
        public int CabinetActive { get; set; }
        public int RowActive { get; set; }
        public int ColumnActive { get; set; }
        public bool Usable => Active == 1 && CabinetActive == 1 && RowActive == 1 && ColumnActive == 1;
        public string LocationLabel => PhysicalAuditLocationLabels.Build(RowNumber, ColumnNumber, RowName, ColumnName, CustomName);
        public string FullLabel => PhysicalAuditLocationLabels.FullLabel(CabinetName, LocationLabel);
    }

    private sealed class ProductState
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Generic { get; set; }
        public string? Brand { get; set; }
        public string? Barcode { get; set; }
        public int? CategoryId { get; set; }
        public int? CompanyId { get; set; }
        public string? Rack { get; set; }
        public string? Room { get; set; }
        public string? Pack { get; set; }
        public string BaseUnit { get; set; } = string.Empty;
        public int BoxStrips { get; set; }
        public int StripTablets { get; set; }
        public long CostPaisa { get; set; }
        public long RetailPaisa { get; set; }
        public long VIPPaisa { get; set; }
        public long DoctorPaisa { get; set; }
        public double ReorderLevel { get; set; }
        public int TrackExpiry { get; set; }
        public int Active { get; set; }
    }

    private sealed class BatchState
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string BatchNo { get; set; } = string.Empty;
        public string? ExpiryDate { get; set; }
        public double TotalStockBase { get; set; }
        public long CostPaisa { get; set; }
        public long RetailPaisa { get; set; }
        public long VIPPaisa { get; set; }
        public long DoctorPaisa { get; set; }
        public int IsSample { get; set; }
        public int? SupplierId { get; set; }
        public int? PurchaseId { get; set; }
        public int Active { get; set; }
        public double AssignedStockBase { get; set; }
    }

    private sealed class LocationState
    {
        public int Id { get; set; }
        public int BinId { get; set; }
        public int BatchId { get; set; }
        public double Quantity { get; set; }
        public int Active { get; set; }
    }

    private sealed class ParsedLocationRow
    {
        public int Line { get; set; }
        public List<string> Cells { get; set; } = new();
        public Dictionary<string, int> Map { get; set; } = new();
        public LocationStockImportRow PreviewRow { get; set; } = new();
        public LocationStockAllocation? Allocation { get; set; }
        public int? TargetLocationId { get; set; }
        public List<string>? Expected { get; set; }
        public BatchState? Batch { get; set; }
        public BinState? Bin { get; set; }
        public int LocationId { get; set; }
        public int BatchId { get; set; }
        public int BinId { get; set; }
        public int ProductId { get; set; }
        public int CabinetId { get; set; }
        public int RowActive { get; set; }
        public int BatchActive { get; set; }
        public string Type { get; set; } = string.Empty;
        public string Key { get; set; } = string.Empty;
        public double Quantity { get; set; }
        public double OldQuantity { get; set; }
        public bool QuantityValid { get; set; }
        public bool IsCurrent { get; set; }
        public bool IsNew { get; set; }
        public bool HasError { get; set; }
    }
}
