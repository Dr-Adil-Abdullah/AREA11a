using Area11.Core.Models;
using Area11.Core.Utils;
using Dapper;
using Microsoft.Data.Sqlite;

namespace Area11.Core.Services;

public sealed partial class PhysicalAuditService
{
    private const string RunSelect = @"
SELECT r.id AS Id, r.code AS Code, r.run_date AS RunDate, r.status AS Status, r.note AS Note,
       r.created_by AS CreatedBy, u.name AS CreatedByName, r.created_at AS CreatedAt,
       (SELECT COUNT(1) FROM physical_audit_run_items i WHERE i.run_id=r.id) AS ItemCount,
       (SELECT COUNT(1) FROM physical_audit_run_bins b WHERE b.run_id=r.id AND b.checked=1) AS CheckedBinCount
FROM physical_audit_runs r
LEFT JOIN users u ON u.id=r.created_by";

    private const string RunItemSelect = @"
SELECT i.run_id AS RunId, i.location_id AS LocationId, i.bin_id AS BinId,
       i.cabinet_id AS CabinetId, i.cabinet_name AS CabinetName,
       i.row_number AS RowNumber, i.column_number AS ColumnNumber,
       i.location_label AS LocationLabel, i.full_label AS FullLabel,
       i.batch_id AS BatchId, i.product_id AS ProductId, i.product_name AS ProductName,
       i.batch_no AS BatchNo, i.expiry_date AS ExpiryDate,
       i.book_qty_base AS BookQtyBase, i.book_qty_base AS AssignedQtyBase, i.book_qty_base AS AuditBookQtyBase,
       i.expected_qty_base AS ExpectedQtyBase,p.base_unit AS Unit,
       i.counted_qty_base AS CountedQtyBase,
       i.variance_qty_base AS VarianceQtyBase, i.counted_at AS CountedAt,
       i.counted_by AS CountedById, u.name AS CountedBy, i.note AS Note
FROM physical_audit_run_items i
LEFT JOIN users u ON u.id=i.counted_by
LEFT JOIN products p ON p.id=i.product_id";

    /// <summary>Load the current board, or the exact immutable board of one run.</summary>
    public ServiceResult<PhysicalAuditBoard> LoadBoard(User? user, int? runId = null, string? asOfDate = null)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                ReadUser(connection, user);
                var run = runId.HasValue ? LoadRun(connection, runId.Value) : null;
                if (runId.HasValue && run is null)
                    throw new ValidationException("That audit run no longer exists.");
                var date = run?.RunDate ?? DateText(asOfDate);
                var board = run is null ? ReadCurrentBoard(connection, date) : ReadHistoricalBoard(connection, run);
                board.Run = run;
                board.AsOfDate = date;
                return ServiceResult<PhysicalAuditBoard>.Success(board);
            });
        }
        catch (Exception exception)
        {
            return ReadFailure<PhysicalAuditBoard>(_log, "The physical audit board could not be read.", exception);
        }
    }

    public ServiceResult<PhysicalAuditRun?> CurrentRun(User? user)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                ReadUser(connection, user);
                var id = _db.QuerySingle<int?>(connection,
                    "SELECT id FROM physical_audit_runs WHERE status='open' ORDER BY id DESC LIMIT 1;");
                var run = id.HasValue ? LoadRun(connection, id.Value) : null;
                if (run is not null) EnrichRuns(connection, new List<PhysicalAuditRun> { run });
                return ServiceResult<PhysicalAuditRun?>.Success(run);
            });
        }
        catch (Exception exception)
        {
            return ReadFailure<PhysicalAuditRun?>(_log, "The current audit run could not be read.", exception);
        }
    }

    /// <summary>Long history lists are paginated here, never the cabinet grid.</summary>
    public ServiceResult<PhysicalAuditPage<PhysicalAuditRun>> History(
        User? user, string? from = null, string? to = null, int page = 1, int pageSize = 100, string? search = null)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                ReadUser(connection, user);
                return ServiceResult<PhysicalAuditPage<PhysicalAuditRun>>.Success(
                    ReadRunsPage(connection, from, to, page, pageSize, search));
            });
        }
        catch (Exception exception)
        {
            return ReadFailure<PhysicalAuditPage<PhysicalAuditRun>>(_log, "Audit history could not be read.", exception);
        }
    }

    /// <summary>Run, cabinet and bin report records; every row opens its corresponding historical detail.</summary>
    public ServiceResult<PhysicalAuditPage<PhysicalAuditReportRow>> Reports(
        User? user, string? from = null, string? to = null, int page = 1, int pageSize = 100, string? search = null)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                ReadUser(connection, user);
                var number = PageNumber(page);
                var size = PageSize(pageSize);
                var allRuns = ReadRunsPage(connection, from, to, 1, 1000, search, all: true, enrich: false);
                var items = ReadRunItems(connection, allRuns.Items.Select(run => run.Id));
                var groups = items.GroupBy(item => item.RunId).ToDictionary(group => group.Key, group => group.ToList());
                var rows = new List<PhysicalAuditReportRow>();
                foreach (var run in allRuns.Items)
                {
                    var runItems = groups.TryGetValue(run.Id, out var value) ? value : new List<PhysicalAuditItem>();
                    foreach (var item in runItems) Classify(item, run.RunDate);
                    rows.AddRange(ToReportRows(run, runItems));
                }
                // A filter or a deleted final row can make the requested page out of range. Return
                // the last real page, and page one for a genuinely empty result; PageCount == 0 must
                // not leave the desktop showing "Page 9 of 1".
                var pageCount = rows.Count == 0 ? 0 : (int)Math.Ceiling(rows.Count / (double)size);
                if (pageCount == 0) number = 1;
                else if (number > pageCount) number = pageCount;
                return ServiceResult<PhysicalAuditPage<PhysicalAuditReportRow>>.Success(
                    new PhysicalAuditPage<PhysicalAuditReportRow>
                    {
                        Items = rows.Skip((number - 1) * size).Take(size).ToList(),
                        Total = rows.Count, Page = number, PageSize = size
                    });
            });
        }
        catch (Exception exception)
        {
            return ReadFailure<PhysicalAuditPage<PhysicalAuditReportRow>>(_log, "Audit reports could not be read.", exception);
        }
    }

    /// <summary>All current locations for a clicked batch, plus earlier run discrepancy/expiry events.</summary>
    public ServiceResult<PhysicalAuditMedicineDetail> MedicineDetail(
        User? user, int productId, int batchId, int? runId = null, string? asOfDate = null)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                ReadUser(connection, user);
                if (productId <= 0 || batchId <= 0) throw new ValidationException("Choose a medicine batch first.");
                var selectedRun = runId.HasValue ? LoadRun(connection, runId.Value) : null;
                if (runId.HasValue && selectedRun is null) throw new ValidationException("That audit run no longer exists.");
                var date = selectedRun?.RunDate ?? DateText(asOfDate);
                var locations = selectedRun is null
                    ? ReadCurrentMedicineLocations(connection, productId, batchId, date)
                    : ReadRunMedicineLocations(connection, selectedRun.Id, productId, batchId, date);
                var events = ReadMedicineEvents(connection, productId, batchId, date, selectedRun?.Id);
                return ServiceResult<PhysicalAuditMedicineDetail>.Success(new PhysicalAuditMedicineDetail
                {
                    ProductId = productId,
                    BatchId = batchId,
                    ProductName = locations.FirstOrDefault()?.ProductName
                        ?? _db.QuerySingle<string>(connection, "SELECT name FROM products WHERE id=@id;", new { id = productId })
                        ?? string.Empty,
                    BatchNo = locations.FirstOrDefault()?.BatchNo
                        ?? _db.QuerySingle<string>(connection, "SELECT batch_no FROM batches WHERE id=@id;", new { id = batchId })
                        ?? string.Empty,
                    ExpiryDate = locations.FirstOrDefault()?.ExpiryDate
                        ?? _db.QuerySingle<string>(connection, "SELECT expiry_date FROM batches WHERE id=@id;", new { id = batchId }),
                    Locations = locations,
                    Events = events
                });
            });
        }
        catch (Exception exception)
        {
            return ReadFailure<PhysicalAuditMedicineDetail>(_log, "Medicine audit detail could not be read.", exception);
        }
    }

    /// <summary>Cabinet dimensions for the owner layout editor, including soft-removed cabinets.</summary>
    public ServiceResult<List<PhysicalAuditCabinet>> Layout(User? user, bool includeInactive = true)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                ReadUser(connection, user);
                var cabinets = _db.Query<PhysicalAuditCabinet>(connection,
                    "SELECT id,name,sort_order AS SortOrder,active FROM physical_audit_cabinets "
                    + (includeInactive ? string.Empty : "WHERE active=1 ") + "ORDER BY sort_order,id;");
                foreach (var cabinet in cabinets)
                {
                    cabinet.Rows = _db.Query<PhysicalAuditDimension>(connection,
                        "SELECT id,row_number AS Number,custom_name AS CustomName,active,sort_order AS SortOrder FROM physical_audit_rows WHERE cabinet_id=@id ORDER BY sort_order,id;",
                        new { id = cabinet.Id });
                    cabinet.Columns = _db.Query<PhysicalAuditDimension>(connection,
                        "SELECT id,column_number AS Number,custom_name AS CustomName,active,sort_order AS SortOrder FROM physical_audit_columns WHERE cabinet_id=@id ORDER BY sort_order,id;",
                        new { id = cabinet.Id });
                }
                return ServiceResult<List<PhysicalAuditCabinet>>.Success(cabinets);
            });
        }
        catch (Exception exception)
        {
            return ReadFailure<List<PhysicalAuditCabinet>>(_log, "The audit layout could not be read.", exception);
        }
    }

    /// <summary>Active batches for the optional stock-assignment picker.</summary>
    public ServiceResult<List<PhysicalAuditItem>> BatchChoices(User? user, string? term = null)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                ReadUser(connection, user);
                var text = CleanText(term, 100);
                var rows = _db.Query<PhysicalAuditItem>(connection, @"
SELECT b.id AS BatchId, p.id AS ProductId, p.name AS ProductName, b.batch_no AS BatchNo,
       b.expiry_date AS ExpiryDate, b.qty_base AS BookQtyBase, b.qty_base AS TotalStockBase,
       CAST(COALESCE((SELECT SUM(l.assigned_qty_base) FROM physical_audit_locations l WHERE l.batch_id=b.id AND l.active=1),0) AS REAL) AS AssignedStockBase,
       CAST(b.qty_base-COALESCE((SELECT SUM(l.assigned_qty_base) FROM physical_audit_locations l WHERE l.batch_id=b.id AND l.active=1),0) AS REAL) AS UnassignedQtyBase
FROM batches b JOIN products p ON p.id=b.product_id
WHERE b.active=1 AND p.active=1
  AND (@term='' OR p.name LIKE @pattern OR b.batch_no LIKE @pattern)
ORDER BY p.name COLLATE NOCASE, b.expiry_date, b.id
LIMIT 200;", new { term = text, pattern = "%" + text + "%" });
                return ServiceResult<List<PhysicalAuditItem>>.Success(rows);
            });
        }
        catch (Exception exception)
        {
            return ReadFailure<List<PhysicalAuditItem>>(_log, "The audit batch picker could not be read.", exception);
        }
    }

    private PhysicalAuditRun? LoadRun(SqliteConnection connection, int id) =>
        _db.QuerySingle<PhysicalAuditRun>(connection, RunSelect + " WHERE r.id=@id;", new { id });

    private PhysicalAuditPage<PhysicalAuditRun> ReadRunsPage(
        SqliteConnection connection, string? from, string? to, int page, int pageSize, string? search,
        bool all = false, bool enrich = true)
    {
        var first = OptionalDate(from);
        var last = OptionalDate(to);
        if (first.Length > 0 && last.Length > 0 && string.CompareOrdinal(first, last) > 0)
            throw new ValidationException("The first report date is after the last date.");
        var number = PageNumber(page);
        var size = PageSize(pageSize);
        var text = CleanText(search, 100);
        var clauses = new List<string>();
        if (first.Length > 0) clauses.Add("r.run_date >= @from");
        if (last.Length > 0) clauses.Add("r.run_date <= @to");
        if (text.Length > 0) clauses.Add("(r.code LIKE @pattern OR IFNULL(r.note,'') LIKE @pattern)");
        var where = clauses.Count == 0 ? string.Empty : " WHERE " + string.Join(" AND ", clauses);
        var parameters = new DynamicParameters();
        parameters.Add("from", first);
        parameters.Add("to", last);
        parameters.Add("pattern", "%" + text + "%");
        var total = _db.QuerySingle<int>(connection,
            "SELECT COUNT(1) FROM physical_audit_runs r" + where + ";", parameters);
        var pageCount = total == 0 ? 0 : (int)Math.Ceiling(total / (double)size);
        if (pageCount == 0) number = 1;
        else if (number > pageCount) number = pageCount;
        var sql = RunSelect + where + " ORDER BY r.run_date DESC, r.id DESC";
        if (!all)
        {
            parameters.Add("limit", size);
            parameters.Add("offset", (number - 1) * size);
            sql += " LIMIT @limit OFFSET @offset";
        }
        var runs = _db.Query<PhysicalAuditRun>(connection, sql + ";", parameters);
        if (enrich) EnrichRuns(connection, runs);
        return new PhysicalAuditPage<PhysicalAuditRun>
        {
            Items = runs, Total = total, Page = all ? 1 : number,
            PageSize = all ? Math.Max(1, total) : size
        };
    }

    private void EnrichRuns(SqliteConnection connection, List<PhysicalAuditRun> runs)
    {
        if (runs.Count == 0) return;
        var items = ReadRunItems(connection, runs.Select(run => run.Id));
        var groups = items.GroupBy(item => item.RunId).ToDictionary(group => group.Key, group => group.ToList());
        foreach (var run in runs)
        {
            var runItems = groups.TryGetValue(run.Id, out var value) ? value : new List<PhysicalAuditItem>();
            foreach (var item in runItems) Classify(item, run.RunDate);
            run.ItemCount = runItems.Count;
            run.ProblemCount = runItems.Count(item => item.HasProblems);
        }
    }

    private List<PhysicalAuditItem> ReadRunItems(SqliteConnection connection, IEnumerable<int> runIds)
    {
        var ids = runIds.Distinct().ToList();
        if (ids.Count == 0) return new List<PhysicalAuditItem>();
        var result = new List<PhysicalAuditItem>();
        // SQLite builds commonly allow 999 parameters. Chunk large report/history reads instead of
        // failing just because an owner has more than 999 run groups.
        const int batchSize = 500;
        for (var offset = 0; offset < ids.Count; offset += batchSize)
        {
            var batch = ids.Skip(offset).Take(batchSize).ToList();
            var parameters = new DynamicParameters();
            var names = new List<string>();
            for (var index = 0; index < batch.Count; index++)
            {
                var name = "runId" + index.ToString(System.Globalization.CultureInfo.InvariantCulture);
                names.Add("@" + name);
                parameters.Add(name, batch[index]);
            }
            result.AddRange(_db.Query<PhysicalAuditItem>(connection, RunItemSelect
                + " WHERE i.run_id IN (" + string.Join(",", names) + ");", parameters));
        }
        AttachPart5Movements(connection, result);
        return result.OrderBy(item => item.RunId).ThenBy(item => item.BinId)
            .ThenBy(item => item.LocationId).ToList();
    }

    private PhysicalAuditBoard ReadCurrentBoard(SqliteConnection connection, string date)
    {
        var cabinets = _db.Query<PhysicalAuditCabinet>(connection, @"
SELECT id, name, sort_order AS SortOrder, active
FROM physical_audit_cabinets WHERE active=1 ORDER BY sort_order,id;");
        var binsById = new Dictionary<int, PhysicalAuditBin>();
        foreach (var cabinet in cabinets)
        {
            cabinet.Rows = _db.Query<PhysicalAuditDimension>(connection,
                "SELECT id,row_number AS Number,custom_name AS CustomName,active,sort_order AS SortOrder FROM physical_audit_rows WHERE cabinet_id=@id AND active=1 ORDER BY sort_order,id;",
                new { id = cabinet.Id });
            cabinet.Columns = _db.Query<PhysicalAuditDimension>(connection,
                "SELECT id,column_number AS Number,custom_name AS CustomName,active,sort_order AS SortOrder FROM physical_audit_columns WHERE cabinet_id=@id AND active=1 ORDER BY sort_order,id;",
                new { id = cabinet.Id });
            var stored = _db.Query<PhysicalAuditBin>(connection, @"
SELECT id,cabinet_id AS CabinetId,row_id AS RowId,column_id AS ColumnId,
       custom_name AS CustomName,active AS Active,checked,checked_at AS CheckedAt,checked_by AS CheckedById,note
FROM physical_audit_bins WHERE cabinet_id=@id;", new { id = cabinet.Id });
            var coordinates = new Dictionary<(int Row, int Column), PhysicalAuditBin>();
            var closedCoordinates = new HashSet<(int Row, int Column)>();
            foreach (var bin in stored)
            {
                var row = cabinet.Rows.FirstOrDefault(item => item.Id == bin.RowId);
                var column = cabinet.Columns.FirstOrDefault(item => item.Id == bin.ColumnId);
                if (row is null || column is null) continue; // deactivated dimensions stay in history, not the current grid
                bin.CabinetId = cabinet.Id;
                bin.CabinetName = cabinet.DisplayName;
                bin.RowNumber = row.Number;
                bin.ColumnNumber = column.Number;
                bin.RowName = row.CustomName;
                bin.ColumnName = column.CustomName;
                DecorateBin(bin);
                if (!bin.Active)
                {
                    // Do not turn a closed persisted cell into a transient blank cell. The bin is
                    // omitted from the current board, but remains available through BinByIdAny for
                    // the owner's explicit recovery view.
                    closedCoordinates.Add((row.Number, column.Number));
                    continue;
                }
                coordinates[(row.Number, column.Number)] = bin;
                binsById[bin.Id] = bin;
            }
            // Blank cells are transient until the first tick/count/assignment. No bin pagination or
            // fixed grid dimensions are imposed on the owner.
            foreach (var row in cabinet.Rows)
            foreach (var column in cabinet.Columns)
            {
                if (coordinates.TryGetValue((row.Number, column.Number), out var bin)
                    || closedCoordinates.Contains((row.Number, column.Number))) continue;
                bin = new PhysicalAuditBin
                {
                    CabinetId = cabinet.Id, CabinetName = cabinet.DisplayName,
                    RowId = row.Id, ColumnId = column.Id, RowNumber = row.Number, ColumnNumber = column.Number,
                    RowName = row.CustomName, ColumnName = column.CustomName
                };
                DecorateBin(bin);
                coordinates[(row.Number, column.Number)] = bin;
            }
            // Preserve the owner's display order, not the stable numeric coordinates. The
            // row/column lists are already ordered by sort_order; every active cell is present.
            cabinet.Bins = cabinet.Rows.SelectMany(row => cabinet.Columns
                .Where(column => coordinates.ContainsKey((row.Number, column.Number)))
                .Select(column => coordinates[(row.Number, column.Number)])).ToList();
        }

        var items = _db.Query<PhysicalAuditItem>(connection, @"
SELECT l.id AS LocationId,l.bin_id AS BinId,b.id AS BatchId,p.id AS ProductId,p.name AS ProductName,
       b.batch_no AS BatchNo,b.expiry_date AS ExpiryDate,
       l.assigned_qty_base AS BookQtyBase,l.assigned_qty_base AS AssignedQtyBase,l.book_qty_base AS AuditBookQtyBase,
       l.counted_qty_base AS CountedQtyBase,
       CASE WHEN l.counted_qty_base IS NULL THEN NULL ELSE l.counted_qty_base-l.assigned_qty_base END AS VarianceQtyBase,
       l.counted_at AS CountedAt,l.counted_by AS CountedById,u.name AS CountedBy,l.note AS Note
FROM physical_audit_locations l
JOIN physical_audit_bins bin ON bin.id=l.bin_id
JOIN physical_audit_cabinets c ON c.id=bin.cabinet_id AND c.active=1
JOIN physical_audit_rows br ON br.id=bin.row_id AND br.active=1
JOIN physical_audit_columns bc ON bc.id=bin.column_id AND bc.active=1
JOIN batches b ON b.id=l.batch_id
JOIN products p ON p.id=b.product_id
LEFT JOIN users u ON u.id=l.counted_by
WHERE l.active=1 AND b.active=1 AND p.active=1 AND bin.active=1
ORDER BY p.name COLLATE NOCASE,b.expiry_date,l.id;");
        DecoratePart5CurrentItems(connection, items);
        foreach (var item in items)
        {
            Classify(item, date);
            if (binsById.TryGetValue(item.BinId, out var bin))
            {
                DecorateItem(item, bin);
                bin.Items.Add(item);
            }
        }
        return new PhysicalAuditBoard { Cabinets = cabinets, AsOfDate = date };
    }

    private PhysicalAuditBoard ReadHistoricalBoard(SqliteConnection connection, PhysicalAuditRun run)
    {
        var bins = _db.Query<PhysicalAuditBin>(connection, @"
SELECT bin_id AS Id,cabinet_id AS CabinetId,cabinet_name AS CabinetName,
       row_number AS RowNumber,column_number AS ColumnNumber,
       location_label AS SnapshotLocationLabel,full_label AS SnapshotFullLabel,
       checked,checked_at AS CheckedAt,checked_by AS CheckedById,note
FROM physical_audit_run_bins WHERE run_id=@id ORDER BY cabinet_id,row_number,column_number;", new { id = run.Id });
        var items = ReadRunItems(connection, new[] { run.Id });
        var cabinets = new Dictionary<int, PhysicalAuditCabinet>();
        var binsById = new Dictionary<int, PhysicalAuditBin>();

        PhysicalAuditBin EnsureBin(PhysicalAuditBin source)
        {
            if (binsById.TryGetValue(source.Id, out var existing)) return existing;
            if (!cabinets.TryGetValue(source.CabinetId, out var cabinet))
            {
                cabinet = new PhysicalAuditCabinet { Id = source.CabinetId, Name = source.CabinetName, Active = true };
                cabinets.Add(cabinet.Id, cabinet);
            }
            source.CabinetName = cabinet.DisplayName;
            cabinet.Bins.Add(source);
            binsById.Add(source.Id, source);
            return source;
        }

        foreach (var bin in bins) EnsureBin(bin);
        foreach (var item in items)
        {
            Classify(item, run.RunDate);
            if (!binsById.TryGetValue(item.BinId, out var bin))
            {
                bin = EnsureBin(new PhysicalAuditBin
                {
                    Id = item.BinId, CabinetId = item.CabinetId, CabinetName = item.CabinetName,
                    RowNumber = item.RowNumber, ColumnNumber = item.ColumnNumber,
                    SnapshotLocationLabel = item.LocationLabel, SnapshotFullLabel = item.FullLabel
                });
            }
            bin.Items.Add(item);
        }
        run.ItemCount = items.Count;
        run.ProblemCount = items.Count(item => item.HasProblems);
        run.CheckedBinCount = bins.Count(bin => bin.Checked);
        return new PhysicalAuditBoard
        {
            Cabinets = cabinets.Values.OrderBy(cabinet => cabinet.Id).ToList(),
            Run = run, AsOfDate = run.RunDate
        };
    }

    private static PhysicalAuditReportRow ToReportRow(PhysicalAuditRun run, List<PhysicalAuditItem> items,
        string scope = "Run", int? cabinetId = null, string cabinetName = "", int? binId = null, string binLabel = "")
    {
        int Count(string issue) => items.Count(item => item.HasIssue(issue));
        double Quantity(string issue) => items.Where(item => item.HasIssue(issue)).Sum(item => item.IssueQuantity(issue));
        var expired = PhysicalAuditSeverityRules.For(Count("Expired"), Quantity("Expired"));
        var near = PhysicalAuditSeverityRules.For(Count("Near Expiry"), Quantity("Near Expiry"));
        var shortage = PhysicalAuditSeverityRules.For(Count("Shortage"), Quantity("Shortage"));
        var excess = PhysicalAuditSeverityRules.For(Count("Excess"), Quantity("Excess"));
        return new PhysicalAuditReportRow
        {
            RunId = run.Id, RunCode = run.Code, RunDate = run.DateLabel, Scope = scope,
            CabinetId = cabinetId, CabinetName = cabinetName, BinId = binId, BinLabel = binLabel,
            ItemCount = items.Count, ExpiredCount = Count("Expired"), NearExpiryCount = Count("Near Expiry"),
            ShortageCount = Count("Shortage"), ExcessCount = Count("Excess"), PendingCount = Count("Pending"),
            ExpiredQuantity = Quantity("Expired"), ShortageQuantity = Quantity("Shortage"),
            Severity = PhysicalAuditSeverityRules.Max(expired, near, shortage, excess)
        };
    }

    private static List<PhysicalAuditReportRow> ToReportRows(PhysicalAuditRun run, List<PhysicalAuditItem> items)
    {
        // Include the run summary plus cabinet and bin records that can be opened directly.
        // The Reports reader paginates this flattened list; the cabinet grid itself is never paginated.
        var rows = new List<PhysicalAuditReportRow> { ToReportRow(run, items) };
        foreach (var cabinet in items.GroupBy(item => item.CabinetId).OrderBy(group => group.Key))
        {
            var groupItems = cabinet.ToList();
            rows.Add(ToReportRow(run, groupItems, "Cabinet", cabinet.Key, groupItems[0].CabinetName));
        }
        foreach (var bin in items.GroupBy(item => item.BinId).OrderBy(group => group.Key))
        {
            var groupItems = bin.ToList();
            var first = groupItems[0];
            var label = string.IsNullOrEmpty(first.LocationLabel)
                ? PhysicalAuditLocationLabels.Legacy(first.RowNumber, first.ColumnNumber) : first.LocationLabel;
            rows.Add(ToReportRow(run, groupItems, "Bin", first.CabinetId, first.CabinetName,
                bin.Key, label));
        }
        return rows;
    }

    private List<PhysicalAuditItem> ReadCurrentMedicineLocations(
        SqliteConnection connection, int productId, int batchId, string date)
    {
        var rows = _db.Query<PhysicalAuditItem>(connection, @"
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
WHERE p.id=@productId AND b.id=@batchId AND l.active=1
  AND b.active=1 AND p.active=1 AND c.active=1 AND br.active=1 AND bc.active=1 AND bin.active=1
ORDER BY c.sort_order,c.name COLLATE NOCASE,br.sort_order,bc.sort_order,l.id;", new { productId, batchId });
        foreach (var row in rows)
        {
            row.NameOrder = LocationNameOrder;
            row.UseSharedLabel = true;
            Classify(row, date);
            DecorateItem(row);
        }
        return rows;
    }

    private List<PhysicalAuditItem> ReadRunMedicineLocations(
        SqliteConnection connection, int runId, int productId, int batchId, string date)
    {
        var rows = _db.Query<PhysicalAuditItem>(connection, RunItemSelect
            + " WHERE i.run_id=@runId AND i.product_id=@productId AND i.batch_id=@batchId ORDER BY i.cabinet_name,i.row_number,i.column_number;",
            new { runId, productId, batchId });
        foreach (var row in rows) Classify(row, date);
        return rows;
    }

    private List<PhysicalAuditEvent> ReadMedicineEvents(
        SqliteConnection connection, int productId, int batchId, string asOfDate, int? selectedRunId)
    {
        var rows = _db.Query<PhysicalAuditEvent>(connection, @"
SELECT i.run_id AS RunId,r.code AS RunCode,r.run_date AS RunDate,
       i.bin_id AS BinId,i.cabinet_name AS CabinetName,i.row_number AS RowNumber,i.column_number AS ColumnNumber,
       i.full_label AS BinLabel,
       i.batch_no AS BatchNo,i.expiry_date AS ExpiryDate,i.book_qty_base AS BookQtyBase,
       i.counted_qty_base AS CountedQtyBase,i.variance_qty_base AS VarianceQtyBase
FROM physical_audit_run_items i JOIN physical_audit_runs r ON r.id=i.run_id
WHERE i.product_id=@productId AND i.batch_id=@batchId
  AND r.run_date <= @asOfDate
  AND (@selectedRunId IS NULL
       OR r.run_date < @selectedRunDate
       OR (r.run_date = @selectedRunDate AND r.id < @selectedRunId))
ORDER BY r.run_date DESC,r.id DESC,i.id DESC;",
            new { productId, batchId, asOfDate, selectedRunId, selectedRunDate = asOfDate });
        var events = new List<PhysicalAuditEvent>();
        foreach (var row in rows)
        {
            var item = new PhysicalAuditItem
            {
                BatchId = batchId, ProductId = productId, BatchNo = row.BatchNo, ExpiryDate = row.ExpiryDate,
                BookQtyBase = row.BookQtyBase, CountedQtyBase = row.CountedQtyBase, VarianceQtyBase = row.VarianceQtyBase
            };
            Classify(item, row.RunDate);
            if (!item.HasProblems && !item.IsPending) continue;
            if (string.IsNullOrEmpty(row.BinLabel))
                row.BinLabel = PhysicalAuditLocationLabels.FullLabel(row.CabinetName,
                    PhysicalAuditLocationLabels.Legacy(row.RowNumber, row.ColumnNumber));
            row.EventType = string.Join(" + ", item.Issues);
            events.Add(row);
        }
        return events;
    }
}
