using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;
using System.Globalization;

namespace Area11.Core.Services;

/// <summary>
/// Read-only cash and wallet movement report. Every query and its permission check run inside one
/// query-only SQLite snapshot, so the totals, timeline and reconciliation notes describe one book.
/// The existing Reports grant is the page gate; visibility is checked again here in Core.
/// </summary>
public sealed class MoneyFlowService
{
    private readonly Database _db;
    private readonly PermissionService _permissions;
    private readonly LogService _log;
    private readonly ShiftService? _shifts;
    private readonly AuditService? _audit;

    public MoneyFlowService(Database db, PermissionService permissions, LogService log,
        ShiftService? shifts = null, AuditService? audit = null)
    {
        _db = db;
        _permissions = permissions;
        _log = log;
        _shifts = shifts;
        _audit = audit;
    }

    /// <summary>The same four business-date ranges offered by Reports.</summary>
    public ReportPeriod Period(ReportRange range)
    {
        var today = DateTime.ParseExact(Clock.Today(), "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var from = range switch
        {
            ReportRange.Today => today,
            ReportRange.Last7 => today.AddDays(-6),
            ReportRange.Last30 => today.AddDays(-29),
            _ => new DateTime(today.Year, today.Month, 1)
        };
        var title = range switch
        {
            ReportRange.Today => "Today",
            ReportRange.Last7 => "The last 7 days",
            ReportRange.Last30 => "The last 30 days",
            _ => "This month"
        };
        return new ReportPeriod
        {
            Range = range,
            Title = title,
            FromDate = from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ToDate = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            UntilStamp = today.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " 00:00:00"
        };
    }

    /// <summary>
    /// Builds one coherent read. Card tender and opening balances are not treated as cash/wallet
    /// movement; transfer legs remain visible but do not inflate external totals; fees are separate
    /// canonical wallet outflows and are counted once.
    /// </summary>
    public ServiceResult<MoneyFlowReport> Build(ReportRange range, User? actor)
    {
        try
        {
            var period = Period(range);
            return _db.Snapshot(connection =>
            {
                SnapshotReadAccess.Require(_db, connection, _permissions, actor, Modules.Reports);

                var movements = new List<MoneyFlowMovement>();
                movements.AddRange(ReadCashShiftOpenings(connection, period));
                movements.AddRange(ReadCashPayments(connection, period));
                movements.AddRange(ReadCashRefunds(connection, period));
                movements.AddRange(ReadSupplierCashReturns(connection, period));
                movements.AddRange(ReadCashExpenses(connection, period));
                movements.AddRange(ReadCashDrawings(connection, period));
                movements.AddRange(ReadCashMovements(connection, period));
                movements.AddRange(ReadCashSettlements(connection, period));
                movements.AddRange(ReadSafeMovements(connection, period));

                var pending = new List<MoneyFlowMovement>();
                foreach (var entry in ReadOnlineEntries(connection, period))
                {
                    var movement = OnlineMovement(entry);
                    if (entry.Confirmed == 0)
                    {
                        pending.Add(movement with
                        {
                            IsPending = true,
                            CountsInTotals = false
                        });
                        continue;
                    }

                    // A wallet opening is visible as a baseline row for the reverse walk, but never
                    // contributes to period money-in/out totals.
                    movements.Add(movement);
                }

                var report = new MoneyFlowReport
                {
                    Period = period,
                    Buckets = ReadBuckets(connection),
                    Movements = movements
                        .OrderByDescending(row => row.Date, StringComparer.Ordinal)
                        .ThenByDescending(row => row.Id)
                        .ToList(),
                    PendingOnline = pending
                        .OrderByDescending(row => row.Date, StringComparer.Ordinal)
                        .ThenByDescending(row => row.Id)
                        .ToList(),
                    ReconciliationRecords = ReadReconciliationRecords(connection, period)
                        .OrderByDescending(row => row.Date, StringComparer.Ordinal)
                        .ThenByDescending(row => row.Id)
                        .ToList()
                };
                ApplyBalanceWalk(connection, report);
                AddTotals(report);
                return ServiceResult<MoneyFlowReport>.Success(report);
            });
        }
        catch (ValidationException exception)
        {
            return ServiceResult<MoneyFlowReport>.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("Money Flow could not be read.", exception);
            return ServiceResult<MoneyFlowReport>.Fail(
                "Money Flow could not be confirmed. Refresh before relying on these figures.");
        }
    }

    /// <summary>Owner-only CSV preparation; the period is freshly read and the event is audited before returning bytes.</summary>
    public ServiceResult<string> BuildCsv(ReportRange range, User? actor)
    {
        var result = Build(range, actor);
        if (!result.Ok || result.Value is null)
            return ServiceResult<string>.Fail(result.Error ?? "Money Flow could not be read for export.");
        if (_audit is null)
            return ServiceResult<string>.Fail("Money Flow export logging is not configured; no CSV was returned.");

        try
        {
            var csv = result.Value.ToCsv();
            _db.Tx(connection =>
            {
                SnapshotReadAccess.Require(_db, connection, _permissions, actor, Modules.Reports);
                var owner = OwnerAccess.Require(_db, connection, actor);
                _audit.Record(connection, owner, Modules.Reports, "money_flow_csv_prepared", "money_flow",
                    result.Value.Period.FromDate + ".." + result.Value.Period.ToDate,
                    newValue: "CSV prepared",
                    details: "Range " + result.Value.Period.Title + "; confirmed movement rows "
                        + result.Value.Movements.Count.ToString(CultureInfo.InvariantCulture)
                        + "; pending wallet rows " + result.Value.PendingOnline.Count.ToString(CultureInfo.InvariantCulture)
                        + "; reconciliation/handover records "
                        + result.Value.ReconciliationRecords.Count.ToString(CultureInfo.InvariantCulture)
                        + ". Wallet transaction references are not exported.");
            });
            return ServiceResult<string>.Success(csv);
        }
        catch (ValidationException exception)
        {
            return ServiceResult<string>.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("Money Flow export could not be audited.", exception);
            return ServiceResult<string>.Fail("Money Flow export could not be confirmed. No CSV was returned.");
        }
    }

    private MoneyFlowBuckets ReadBuckets(SqliteConnection connection)
    {
        var drawer = 0L;
        if (_shifts?.OpenDrawerFor(connection) is { } openShift)
            drawer = _shifts.ExpectedFor(connection, openShift);

        var safe = Convert.ToInt64(_db.Scalar(connection, @"
SELECT COALESCE((SELECT balance_after_paisa FROM safe_ledger_entries ORDER BY id DESC LIMIT 1),
                (SELECT opening_paisa FROM safe_openings WHERE id = 1), 0);" ) ?? 0L, CultureInfo.InvariantCulture);

        var wallets = new List<MoneyFlowWalletBalance>();
        foreach (var tag in _db.Query<string>(connection,
                     "SELECT DISTINCT tag FROM online_entries WHERE trim(tag) <> '' ORDER BY tag COLLATE NOCASE;"))
        {
            var balance = Convert.ToInt64(_db.Scalar(connection, @"
SELECT IFNULL(SUM(CASE
         WHEN direction IN ('in', 'opening', 'transfer_in') THEN amount_paisa
         WHEN direction IN ('out', 'transfer_out', 'fee') THEN -amount_paisa
         ELSE 0 END), 0)
FROM online_entries WHERE tag = @tag AND confirmed = 1;", new { tag }) ?? 0L, CultureInfo.InvariantCulture);
            wallets.Add(new MoneyFlowWalletBalance { Tag = tag, BalancePaisa = balance });
        }

        return new MoneyFlowBuckets
        {
            DrawerCashPaisa = drawer,
            SafeBalancePaisa = safe,
            OnlineWalletsPaisa = checked(wallets.Sum(wallet => wallet.BalancePaisa)),
            Wallets = wallets
        };
    }

    private void ApplyBalanceWalk(SqliteConnection connection, MoneyFlowReport report)
    {
        var replacements = new Dictionary<(MoneyFlowChannel Channel, int Id, string SourceKind), MoneyFlowMovement>();
        void Replace(MoneyFlowMovement updated) =>
            replacements[(updated.Channel, updated.Id, updated.SourceKind)] = updated;

        var cashRows = report.Movements.Where(row => row.Channel == MoneyFlowChannel.Cash && row.BucketKey == "drawer").ToList();
        foreach (var group in cashRows.GroupBy(row => row.ShiftId ?? 0))
        {
            var running = group.Key > 0 ? DrawerBalanceAt(connection, group.Key, report.Period.FromStamp) : 0L;
            foreach (var row in group.OrderBy(item => item.Date, StringComparer.Ordinal)
                         .ThenBy(item => item.Direction == MoneyFlowDirection.Opening ? 0 : 1)
                         .ThenBy(item => item.Id))
            {
                var before = row.Direction == MoneyFlowDirection.Opening ? 0 : running;
                var after = row.Direction == MoneyFlowDirection.Opening
                    ? row.AmountPaisa
                    : checked(before + SignedDelta(row));
                Replace(row with { BalanceBeforePaisa = before, BalanceAfterPaisa = after });
                running = after;
            }
        }

        // Safe ledger rows carry the exact stored before/after pair, so same-second Safe transfers
        // remain independently inspectable even though the drawer and Safe are two sides of one move.
        foreach (var row in report.Movements.Where(item => item.BucketKey == "safe"))
        {
            var ledger = _db.QuerySingle<SafeWalkRow>(connection, @"
SELECT amount_paisa AS amountPaisa, balance_after_paisa AS balanceAfterPaisa
FROM safe_ledger_entries WHERE id = @id;", new { id = row.SourceId });
            if (ledger is null) continue;
            var after = ledger.BalanceAfterPaisa;
            var before = checked(after - ledger.AmountPaisa);
            Replace(row with { BalanceBeforePaisa = before, BalanceAfterPaisa = after });
        }

        foreach (var group in report.Movements.Where(row => row.Channel == MoneyFlowChannel.Online)
                     .GroupBy(row => row.WalletTag, StringComparer.OrdinalIgnoreCase))
        {
            var running = OnlineBalanceBefore(connection, group.Key, report.Period.FromStamp);
            foreach (var row in group.OrderBy(item => item.Date, StringComparer.Ordinal)
                         .ThenBy(item => item.Id))
            {
                var before = running;
                var after = checked(before + SignedDelta(row));
                Replace(row with { BalanceBeforePaisa = before, BalanceAfterPaisa = after });
                running = after;
            }
        }

        // The view models receive immutable records from the snapshot, updated only with their
        // calculated walk values; preserve the source ordering used by the tables.
        for (var index = 0; index < report.Movements.Count; index++)
        {
            var row = report.Movements[index];
            if (replacements.TryGetValue((row.Channel, row.Id, row.SourceKind), out var updated))
                report.Movements[index] = updated;
        }
    }

    private long DrawerBalanceAt(SqliteConnection connection, int shiftId, string fromStamp)
    {
        var opening = _db.QuerySingle<ShiftOpeningRow>(connection, @"
SELECT id AS id, opened_at AS openedAt, opening_float_paisa AS openingFloatPaisa
FROM shifts WHERE id = @id;", new { id = shiftId });
        if (opening is null || string.CompareOrdinal(opening.OpenedAt, fromStamp) >= 0)
            return 0;

        var boundary = DateTime.TryParseExact(fromStamp, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var parsed)
            ? parsed.AddSeconds(-1).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
            : fromStamp;
        return _shifts?.ExpectedForAt(connection, shiftId, boundary) ?? opening.OpeningFloatPaisa;
    }

    private long OnlineBalanceBefore(SqliteConnection connection, string tag, string fromStamp) =>
        Convert.ToInt64(_db.Scalar(connection, @"
SELECT IFNULL(SUM(CASE
         WHEN direction IN ('in', 'opening', 'transfer_in') THEN amount_paisa
         WHEN direction IN ('out', 'transfer_out', 'fee') THEN -amount_paisa
         ELSE 0 END), 0)
FROM online_entries WHERE tag = @tag AND confirmed = 1 AND date < @from;", new { tag, from = fromStamp }) ?? 0L,
            CultureInfo.InvariantCulture);

    private static long SignedDelta(MoneyFlowMovement row) => row.Direction switch
    {
        MoneyFlowDirection.In or MoneyFlowDirection.TransferIn or MoneyFlowDirection.Opening => row.AmountPaisa,
        MoneyFlowDirection.Out or MoneyFlowDirection.TransferOut => -row.AmountPaisa,
        _ => 0L
    };

    private List<MoneyFlowMovement> ReadCashShiftOpenings(SqliteConnection connection, ReportPeriod period)
    {
        // Cash starts afresh at a counted float for every shift. It is visible as a baseline, never
        // as external income and never included in the period flow totals.
        return _db.Query<ShiftOpeningRow>(connection, @"
SELECT id AS id, opened_at AS openedAt, opening_float_paisa AS openingFloatPaisa
FROM shifts
WHERE opened_at >= @from AND opened_at < @until
ORDER BY opened_at, id;", new { from = period.FromStamp, until = period.UntilStamp })
            .Select(row => new MoneyFlowMovement
            {
                Id = row.Id,
                SourceKind = "shifts",
                SourceId = row.Id,
                SourceLabel = "Shift #" + row.Id + " · opening float",
                Date = row.OpenedAt,
                Description = "Drawer opening float",
                BucketKey = "drawer",
                FilterKey = MoneyFlowFilters.All,
                Channel = MoneyFlowChannel.Cash,
                ShiftId = row.Id,
                Direction = MoneyFlowDirection.Opening,
                AmountPaisa = row.OpeningFloatPaisa,
                CountsInTotals = false
            }).ToList();
    }

    private List<MoneyFlowMovement> ReadSafeMovements(SqliteConnection connection, ReportPeriod period)
    {
        return _db.Query<SafeWalkRow>(connection, @"
SELECT e.id AS id, e.created_at AS date, e.kind AS kind, e.amount_paisa AS amountPaisa,
       e.balance_after_paisa AS balanceAfterPaisa,
       COALESCE(e.cash_movement_id, e.opening_id, e.variance_id, e.id) AS sourceId,
       m.shift_id AS shiftId, IFNULL(e.note, '') AS note
FROM safe_ledger_entries e
LEFT JOIN cash_movements m ON m.id = e.cash_movement_id
WHERE e.created_at >= @from AND e.created_at < @until
  AND e.kind IN ('opening', 'cash_drop', 'drawer_withdrawal')
ORDER BY e.created_at, e.id;", new { from = period.FromStamp, until = period.UntilStamp })
            .Select(row =>
            {
                var opening = row.Kind == "opening";
                var isIn = row.AmountPaisa > 0;
                return new MoneyFlowMovement
                {
                    Id = row.Id,
                    SourceKind = "safe_ledger_entries",
                    SourceId = row.Id,
                    SourceLabel = (row.Note.Length > 0 ? row.Note : "Safe entry #" + row.Id)
                        + (row.SourceId == row.Id ? string.Empty : " · linked source #" + row.SourceId),
                    Date = row.Date,
                    Description = row.Kind switch
                    {
                        "opening" => "Safe opening balance",
                        "cash_drop" => "Cash drawer to Safe",
                        _ => "Safe to cash drawer"
                    },
                    BucketKey = "safe",
                    FilterKey = opening ? MoneyFlowFilters.All : MoneyFlowFilters.SafeTransfers,
                    Channel = MoneyFlowChannel.Cash,
                    ShiftId = row.ShiftId,
                    Direction = opening ? MoneyFlowDirection.Opening
                        : isIn ? MoneyFlowDirection.TransferIn : MoneyFlowDirection.TransferOut,
                    AmountPaisa = Magnitude(row.AmountPaisa),
                    IsInternal = !opening,
                    CountsInTotals = false
                };
            }).ToList();
    }

    private List<MoneyFlowMovement> ReadCashPayments(SqliteConnection connection, ReportPeriod period)
    {
        var rows = _db.Query<CashPaymentRow>(connection, @"
SELECT p.id AS id, p.date AS date, p.amount_paisa AS signedPaisa, p.shift_id AS shiftId,
       p.sale_id AS saleId, p.purchase_id AS purchaseId, p.customer_id AS customerId,
       p.supplier_id AS supplierId, p.provisional_return_id AS provisionalReturnId,
       IFNULL(s.code, '') AS saleCode, IFNULL(pu.code, '') AS purchaseCode,
       IFNULL(pr.code, '') AS provisionalCode, IFNULL(c.name, '') AS customerName,
       IFNULL(sp.name, '') AS supplierName
FROM payments p
LEFT JOIN sales s ON s.id = p.sale_id
LEFT JOIN purchases pu ON pu.id = p.purchase_id
LEFT JOIN provisional_returns pr ON pr.id = p.provisional_return_id
LEFT JOIN customers c ON c.id = p.customer_id
LEFT JOIN suppliers sp ON sp.id = p.supplier_id
WHERE lower(p.method) = 'cash'
  AND p.online_entry_id IS NULL
  AND p.amount_paisa <> 0
  AND p.date >= @from AND p.date < @until
ORDER BY p.date, p.id;", new { from = period.FromStamp, until = period.UntilStamp });

        return rows.Select(row =>
        {
            var isOut = row.ProvisionalReturnId is not null
                        || row.PurchaseId is not null
                        || row.SupplierId is not null
                        || row.SignedPaisa < 0;
            var direction = isOut ? MoneyFlowDirection.Out : MoneyFlowDirection.In;
            var description = row.ProvisionalReturnId is int provisionalId
                ? "No-bill cash refund " + DocumentOrId(row.ProvisionalCode, provisionalId)
                : row.PurchaseId is int purchaseId
                    ? "Purchase payment " + DocumentOrId(row.PurchaseCode, purchaseId)
                    : row.SupplierId is int supplierId
                        ? "Supplier payment · " + (row.SupplierName.Length == 0 ? "#" + supplierId : row.SupplierName)
                        : row.SaleId is int saleId
                            ? (isOut ? "Cash sale adjustment " : "Sale receipt ") + DocumentOrId(row.SaleCode, saleId)
                            : row.CustomerId is int customerId
                                ? (isOut ? "Customer cash adjustment · " : "Customer receipt / advance · ")
                                  + (row.CustomerName.Length == 0 ? "#" + customerId : row.CustomerName)
                                : isOut ? "Unlinked cash outflow" : "Unlinked cash inflow";
            var filter = row.ProvisionalReturnId is not null ? MoneyFlowFilters.Returns
                : row.CustomerId is not null || row.SupplierId is not null ? MoneyFlowFilters.KhataAdvance
                : MoneyFlowFilters.All;
            var sourceKind = row.ProvisionalReturnId is not null ? "provisional_return"
                : row.SaleId is not null ? "sale"
                : row.PurchaseId is not null ? "purchase"
                : row.CustomerId is not null ? "customer"
                : row.SupplierId is not null ? "supplier"
                : "payment";
            var sourceId = row.ProvisionalReturnId ?? row.SaleId ?? row.PurchaseId
                ?? row.CustomerId ?? row.SupplierId ?? row.Id;
            var sourceLabel = sourceKind switch
            {
                "provisional_return" => "PR " + DocumentOrId(row.ProvisionalCode, sourceId),
                "sale" => "Bill " + DocumentOrId(row.SaleCode, sourceId),
                "purchase" => "Purchase " + DocumentOrId(row.PurchaseCode, sourceId),
                "customer" => row.CustomerName + " · payment #" + row.Id,
                "supplier" => row.SupplierName + " · payment #" + row.Id,
                _ => "Payment #" + row.Id
            };

            return CashMovement(row.Id, row.Date, description, direction, Magnitude(row.SignedPaisa),
                sourceKind, sourceId, sourceLabel, row.ShiftId, filter);
        }).ToList();
    }

    private List<MoneyFlowMovement> ReadCashRefunds(SqliteConnection connection, ReportPeriod period) =>
        _db.Query<CashRefundRow>(connection, @"
SELECT r.id AS id, r.date AS date, r.shift_id AS shiftId,
       IFNULL(r.cash_refund_paisa, 0) AS amountPaisa,
       IFNULL(r.code, '') AS returnCode, IFNULL(s.code, '') AS saleCode
FROM sale_returns r
JOIN sales s ON s.id = r.sale_id
WHERE IFNULL(r.cash_refund_paisa, 0) > 0
  AND r.date >= @from AND r.date < @until
ORDER BY r.date, r.id;", new { from = period.FromStamp, until = period.UntilStamp })
            .Select(row => CashMovement(row.Id, row.Date,
                "Cash refund " + (string.IsNullOrWhiteSpace(row.ReturnCode)
                    ? "on " + row.SaleCode
                    : row.ReturnCode), MoneyFlowDirection.Out, row.AmountPaisa,
                "sale_return", row.Id,
                "Return " + (string.IsNullOrWhiteSpace(row.ReturnCode) ? "on " + row.SaleCode : row.ReturnCode),
                row.ShiftId, MoneyFlowFilters.Returns))
            .ToList();

    private List<MoneyFlowMovement> ReadSupplierCashReturns(SqliteConnection connection, ReportPeriod period) =>
        _db.Query<SupplierCashReturnRow>(connection, @"
SELECT r.id AS id, r.date AS date, r.total_paisa AS amountPaisa, r.code AS code,
       r.shift_id AS shiftId, r.supplier_id AS supplierId, IFNULL(s.name, '') AS supplierName
FROM supplier_returns r
LEFT JOIN suppliers s ON s.id = r.supplier_id
WHERE r.settled = 1 AND r.total_paisa > 0
  AND r.date >= @from AND r.date < @until
ORDER BY r.date, r.id;", new { from = period.FromStamp, until = period.UntilStamp })
            .Select(row => CashMovement(row.Id, row.Date,
                "Settled supplier return " + row.Code, MoneyFlowDirection.In, row.AmountPaisa,
                "supplier_return", row.Id, "Supplier return " + row.Code + " · " + row.SupplierName,
                row.ShiftId, MoneyFlowFilters.Returns))
            .ToList();

    private List<MoneyFlowMovement> ReadCashExpenses(SqliteConnection connection, ReportPeriod period) =>
        _db.Query<CashAmountRow>(connection, @"
SELECT e.id AS id, e.date AS date, e.shift_id AS shiftId, e.amount_paisa AS amountPaisa,
       IFNULL(e.title, '') AS title, IFNULL(bp.bonus_id, 0) AS doctorBonusId,
       IFNULL(c.name, '') AS doctorName
FROM expenses e
LEFT JOIN doctor_bonus_payments bp ON bp.expense_id = e.id
LEFT JOIN customers c ON c.id = bp.doctor_id
WHERE lower(IFNULL(e.paid_method, 'cash')) = 'cash' AND e.amount_paisa > 0
  AND e.date >= @from AND e.date < @until
ORDER BY e.date, e.id;", new { from = period.FromStamp, until = period.UntilStamp })
            .Select(row =>
            {
                var isBonus = row.DoctorBonusId > 0;
                var description = isBonus ? "Doctor bonus · " + row.DoctorName : "Cash expense · " + row.Title;
                return CashMovement(row.Id, row.Date, description, MoneyFlowDirection.Out, row.AmountPaisa,
                    isBonus ? "doctor_bonus" : "expense", isBonus ? row.DoctorBonusId : row.Id,
                    isBonus ? "Doctor bonus #" + row.DoctorBonusId + " · " + row.DoctorName
                        : "Expense #" + row.Id + (row.Title.Length == 0 ? string.Empty : " · " + row.Title),
                    row.ShiftId, isBonus ? MoneyFlowFilters.DoctorBonus : MoneyFlowFilters.Expenses);
            })
            .ToList();

    private List<MoneyFlowMovement> ReadCashDrawings(SqliteConnection connection, ReportPeriod period) =>
        _db.Query<CashAmountRow>(connection, @"
SELECT id AS id, date AS date, shift_id AS shiftId, amount_paisa AS amountPaisa, type AS title
FROM owner_drawings
WHERE type = 'cash' AND lower(IFNULL(paid_method, 'cash')) = 'cash' AND amount_paisa > 0
  AND date >= @from AND date < @until
ORDER BY date, id;", new { from = period.FromStamp, until = period.UntilStamp })
            .Select(row => CashMovement(row.Id, row.Date, "Owner cash drawing", MoneyFlowDirection.Out,
                row.AmountPaisa, "owner_drawing", row.Id, "Owner drawing #" + row.Id,
                row.ShiftId, MoneyFlowFilters.All))
            .ToList();

    private List<MoneyFlowMovement> ReadCashMovements(SqliteConnection connection, ReportPeriod period) =>
        _db.Query<CashMovementRow>(connection, @"
SELECT id AS id, created_at AS date, shift_id AS shiftId, kind AS kind,
       drawer_effect_paisa AS drawerEffectPaisa, IFNULL(reason, '') AS reason, IFNULL(note, '') AS note
FROM cash_movements
WHERE created_at >= @from AND created_at < @until
ORDER BY created_at, id;", new { from = period.FromStamp, until = period.UntilStamp })
            .Select(row =>
            {
                var internalMove = row.Kind is "safe_withdrawal" or "cash_drop";
                var direction = row.DrawerEffectPaisa < 0 ? MoneyFlowDirection.Out : MoneyFlowDirection.In;
                var description = row.Kind switch
                {
                    "capital_injection" => "Owner capital injection",
                    "drawing_reversal" => "Cash drawing reversal",
                    "safe_withdrawal" => "Safe to drawer",
                    "cash_drop" => "Drawer cash drop to Safe",
                    _ => "Cash movement"
                };
                return new MoneyFlowMovement
                {
                    Id = row.Id,
                    SourceKind = "cash_movements",
                    SourceId = row.Id,
                    SourceLabel = string.Join(" · ", new[] { row.Reason, row.Note }.Where(value => value.Length > 0)),
                    Date = row.Date,
                    Description = description,
                    BucketKey = "drawer",
                    FilterKey = internalMove ? MoneyFlowFilters.SafeTransfers : MoneyFlowFilters.All,
                    ShiftId = row.ShiftId,
                    Channel = MoneyFlowChannel.Cash,
                    Direction = internalMove
                        ? direction == MoneyFlowDirection.In ? MoneyFlowDirection.TransferIn : MoneyFlowDirection.TransferOut
                        : direction,
                    AmountPaisa = Magnitude(row.DrawerEffectPaisa),
                    IsInternal = internalMove,
                    CountsInTotals = !internalMove && row.DrawerEffectPaisa != 0
                };
            }).ToList();

    private List<MoneyFlowMovement> ReadCashSettlements(SqliteConnection connection, ReportPeriod period) =>
        _db.Query<CashSettlementRow>(connection, @"
SELECT id AS id, shift_id AS shiftId, created_at AS date, difference_paisa AS differencePaisa
FROM shift_difference_settlements
WHERE side = 'cash' AND kind = 'real' AND difference_paisa <> 0
  AND created_at >= @from AND created_at < @until
ORDER BY created_at, id;", new { from = period.FromStamp, until = period.UntilStamp })
            .Select(row => CashMovement(row.Id, row.Date, "Cash reconciliation settlement",
                row.DifferencePaisa < 0 ? MoneyFlowDirection.Out : MoneyFlowDirection.In,
                Magnitude(row.DifferencePaisa), "shift_difference_settlements", row.Id,
                "Cash variance settlement · Shift #" + row.ShiftId, row.ShiftId,
                MoneyFlowFilters.ShiftAdjustments) with { IsShiftVariance = true })
            .ToList();

    private List<OnlineEntryRow> ReadOnlineEntries(SqliteConnection connection, ReportPeriod period) =>
        _db.Query<OnlineEntryRow>(connection, @"
SELECT o.id AS id, o.date AS date, o.tag AS tag, o.direction AS direction,
       o.amount_paisa AS amountPaisa, o.cause AS cause, IFNULL(o.transfer_id, '') AS transferId,
       o.confirmed AS confirmed, o.shift_id AS shiftId,
       o.sale_id AS saleId, o.purchase_id AS purchaseId, o.return_id AS returnId,
       o.customer_id AS customerId, o.supplier_id AS supplierId, o.expense_id AS expenseId,
       o.doctor_bonus_id AS doctorBonusId, IFNULL(o.note, '') AS note,
       IFNULL(s.code, '') AS saleCode, IFNULL(p.code, '') AS purchaseCode,
       IFNULL(r.code, '') AS returnCode, IFNULL(c.name, '') AS customerName,
       IFNULL(sp.name, '') AS supplierName, IFNULL(e.title, '') AS expenseTitle,
       IFNULL(d.name, '') AS doctorName
FROM online_entries o
LEFT JOIN sales s ON s.id = o.sale_id
LEFT JOIN purchases p ON p.id = o.purchase_id
LEFT JOIN sale_returns r ON r.id = o.return_id
LEFT JOIN customers c ON c.id = o.customer_id
LEFT JOIN suppliers sp ON sp.id = o.supplier_id
LEFT JOIN expenses e ON e.id = o.expense_id
LEFT JOIN doctor_bonuses b ON b.id = o.doctor_bonus_id
LEFT JOIN customers d ON d.id = b.doctor_id
WHERE o.direction IN ('in', 'out', 'opening', 'transfer_in', 'transfer_out', 'fee')
  AND o.amount_paisa >= 0
  AND o.date >= @from AND o.date < @until
ORDER BY o.date, o.id;", new { from = period.FromStamp, until = period.UntilStamp });

    private List<MoneyFlowRecord> ReadReconciliationRecords(SqliteConnection connection, ReportPeriod period)
    {
        var records = new List<MoneyFlowRecord>();
        records.AddRange(_db.Query<ShiftDiscrepancyRow>(connection, @"
SELECT id AS id, shift_id AS shiftId, created_at AS date, stage AS stage,
       expected_paisa AS expectedPaisa, counted_paisa AS countedPaisa, difference_paisa AS differencePaisa
FROM shift_discrepancies
WHERE created_at >= @from AND created_at < @until
ORDER BY created_at, id;", new { from = period.FromStamp, until = period.UntilStamp })
            .Select(row => new MoneyFlowRecord
            {
                Id = row.Id,
                SourceKind = "shift_discrepancies",
                Date = row.Date,
                EventLabel = "Shift " + row.Stage + " difference",
                ChannelLabel = "Cash drawer",
                ShiftId = row.ShiftId,
                FilterKey = MoneyFlowFilters.ShiftAdjustments,
                ExpectedPaisa = row.ExpectedPaisa,
                CountedPaisa = row.CountedPaisa,
                DifferencePaisa = row.DifferencePaisa,
                EffectLabel = "Variance record only · any settlement movement appears separately"
            }));

        records.AddRange(_db.Query<CountSettlementRow>(connection, @"
SELECT id AS id, shift_id AS shiftId, created_at AS date, stage AS stage, side AS side, IFNULL(tag, '') AS tag,
       expected_paisa AS expectedPaisa, counted_paisa AS countedPaisa,
       difference_paisa AS differencePaisa
FROM shift_difference_settlements
WHERE kind = 'count' AND created_at >= @from AND created_at < @until
ORDER BY created_at, id;", new { from = period.FromStamp, until = period.UntilStamp })
            .Select(row => new MoneyFlowRecord
            {
                Id = row.Id,
                SourceKind = "shift_difference_settlements",
                Date = row.Date,
                EventLabel = "Count-only reconciliation · " + row.Stage,
                ChannelLabel = row.Side == "online" && !string.IsNullOrWhiteSpace(row.Tag)
                    ? "Wallet · " + row.Tag
                    : "Cash drawer",
                ShiftId = row.ShiftId,
                FilterKey = MoneyFlowFilters.ShiftAdjustments,
                ExpectedPaisa = row.ExpectedPaisa,
                CountedPaisa = row.CountedPaisa,
                DifferencePaisa = row.DifferencePaisa,
                EffectLabel = "No money moved"
            }));

        records.AddRange(_db.Query<SafeVarianceRow>(connection, @"
SELECT id AS id, created_at AS date, expected_paisa AS expectedPaisa,
       counted_paisa AS countedPaisa, difference_paisa AS differencePaisa
FROM safe_variances
WHERE created_at >= @from AND created_at < @until
ORDER BY created_at, id;", new { from = period.FromStamp, until = period.UntilStamp })
            .Select(row => new MoneyFlowRecord
            {
                Id = row.Id,
                SourceKind = "safe_variances",
                Date = row.Date,
                EventLabel = "Safe count variance",
                ChannelLabel = "Safe book",
                ExpectedPaisa = row.ExpectedPaisa,
                CountedPaisa = row.CountedPaisa,
                DifferencePaisa = row.DifferencePaisa,
                EffectLabel = "Count record only · no drawer or wallet movement"
            }));

        records.AddRange(_db.Query<SafeVarianceResolutionRow>(connection, @"
SELECT r.id AS id, r.created_at AS date, r.action AS action,
       v.expected_paisa AS expectedPaisa, v.counted_paisa AS countedPaisa,
       v.difference_paisa AS differencePaisa, e.amount_paisa AS safeBookAdjustmentPaisa
FROM safe_variance_resolutions r
JOIN safe_variances v ON v.id = r.variance_id
LEFT JOIN safe_ledger_entries e ON e.id = r.adjustment_entry_id
WHERE r.created_at >= @from AND r.created_at < @until
ORDER BY r.created_at, r.id;", new { from = period.FromStamp, until = period.UntilStamp })
            .Select(row => new MoneyFlowRecord
            {
                Id = row.Id,
                SourceKind = "safe_variance_resolutions",
                Date = row.Date,
                EventLabel = "Safe variance decision · " + SafeActionLabel(row.Action),
                ChannelLabel = "Safe book",
                ExpectedPaisa = row.ExpectedPaisa,
                CountedPaisa = row.CountedPaisa,
                DifferencePaisa = row.DifferencePaisa,
                SafeBookAdjustmentPaisa = row.SafeBookAdjustmentPaisa,
                EffectLabel = row.Action == "adjust"
                    ? "Safe ledger adjustment only · no drawer or wallet movement"
                    : "Decision record only · no drawer or wallet movement"
            }));

        records.AddRange(_db.Query<HandoverRow>(connection, @"
SELECT id AS id, taken_at AS date, from_name AS fromName, to_name AS toName,
       accepted AS accepted, opened_shift_id AS openedShiftId, next_shift_id AS nextShiftId,
       opening_float_paisa AS openingFloatPaisa, cash_sales_paisa AS cashSalesPaisa,
       cash_collections_paisa AS cashCollectionsPaisa, supplier_cash_in_paisa AS supplierCashInPaisa,
       supplier_cash_out_paisa AS supplierCashOutPaisa, cash_refunds_paisa AS cashRefundsPaisa,
       expenses_paisa AS expensesPaisa, drawings_paisa AS drawingsPaisa,
       expected_paisa AS expectedPaisa, counted_paisa AS countedPaisa, difference_paisa AS differencePaisa,
       IFNULL(reason, '') AS reason
FROM shift_handover_acceptances
WHERE taken_at >= @from AND taken_at < @until
ORDER BY taken_at, id;", new { from = period.FromStamp, until = period.UntilStamp })
            .Select(row => new MoneyFlowRecord
            {
                Id = row.Id,
                SourceKind = "shift_handover_acceptances",
                Date = row.Date,
                EventLabel = "Shift handover " + (row.Accepted != 0 ? "accepted" : "declined")
                    + " · " + row.FromName + " → " + row.ToName,
                ChannelLabel = "Cash drawer",
                ShiftId = row.OpenedShiftId,
                FilterKey = MoneyFlowFilters.ShiftAdjustments,
                BreakdownLabel = HandoverBreakdown(row)
                    + (row.Reason.Length == 0 ? string.Empty : " · Reason: " + row.Reason),
                ExpectedPaisa = row.ExpectedPaisa,
                CountedPaisa = row.CountedPaisa,
                DifferencePaisa = row.DifferencePaisa,
                EffectLabel = row.Accepted != 0
                    ? "Handover witness only · next drawer " + (row.NextShiftId is int next ? "#" + next : "not recorded")
                    : "Handover declined · no next drawer opened; witness only"
            }));

        records.AddRange(_db.Query<CustomerReturnOffsetRow>(connection, @"
SELECT o.id AS id, o.created_at AS date, o.return_code AS returnCode,
       o.sale_id AS saleId, o.customer_id AS customerId, o.amount_paisa AS amountPaisa,
       IFNULL(c.name, '') AS customerName, IFNULL(s.code, '') AS saleCode,
       r.shift_id AS shiftId
FROM customer_return_offsets o
JOIN sale_returns r ON r.id = o.return_id
LEFT JOIN sales s ON s.id = o.sale_id
LEFT JOIN customers c ON c.id = o.customer_id
WHERE o.created_at >= @from AND o.created_at < @until
ORDER BY o.created_at, o.id;", new { from = period.FromStamp, until = period.UntilStamp })
            .Select(row => new MoneyFlowRecord
            {
                Id = row.Id,
                SourceKind = "customer_return_offsets",
                Date = row.Date,
                EventLabel = "Customer Khata return offset · " + row.ReturnCode,
                ChannelLabel = "Customer Khata",
                ShiftId = row.ShiftId,
                FilterKey = MoneyFlowFilters.Returns,
                BreakdownLabel = row.CustomerName + " · bill " + DocumentOrId(row.SaleCode, row.SaleId),
                RelatedAmountPaisa = row.AmountPaisa,
                EffectLabel = "Khata reduced · no cash or wallet movement"
            }));

        records.AddRange(_db.Query<SaleReturnWitnessRow>(connection, @"
SELECT r.id AS id, r.date AS date, r.shift_id AS shiftId, IFNULL(r.code, '') AS returnCode,
       r.sale_id AS saleId, IFNULL(s.code, '') AS saleCode, IFNULL(r.refund_tag, '') AS walletTag,
       r.online_refund_paisa AS amountPaisa,
       CASE WHEN EXISTS (
           SELECT 1 FROM online_entries o WHERE o.return_id = r.id AND o.direction = 'out'
       ) THEN 1 ELSE 0 END AS paid
FROM sale_returns r
LEFT JOIN sales s ON s.id = r.sale_id
WHERE r.online_refund_paisa > 0 AND r.date >= @from AND r.date < @until
ORDER BY r.date, r.id;", new { from = period.FromStamp, until = period.UntilStamp })
            .Select(row => new MoneyFlowRecord
            {
                Id = row.Id,
                SourceKind = "sale_returns",
                Date = row.Date,
                EventLabel = (row.Paid != 0 ? "Online refund payout recorded · " : "Online refund pending · ")
                    + DocumentOrId(row.ReturnCode, row.Id),
                ChannelLabel = row.WalletTag.Length == 0 ? "Online wallet" : "Wallet · " + row.WalletTag,
                ShiftId = row.ShiftId,
                FilterKey = MoneyFlowFilters.Returns,
                BreakdownLabel = "Bill " + DocumentOrId(row.SaleCode, row.SaleId)
                    + (row.Paid != 0 ? " · wallet outflow is listed separately" : " · payout has not been recorded"),
                RelatedAmountPaisa = row.AmountPaisa,
                EffectLabel = row.Paid != 0
                    ? "Return witness only · wallet outflow appears separately"
                    : "Owed through wallet · no money moved yet"
            }));

        return records;
    }

    private static MoneyFlowMovement OnlineMovement(OnlineEntryRow row)
    {
        var isInternal = row.Direction is "transfer_in" or "transfer_out";
        var direction = row.Direction switch
        {
            "in" => MoneyFlowDirection.In,
            "out" or "fee" => MoneyFlowDirection.Out,
            "transfer_in" => MoneyFlowDirection.TransferIn,
            "transfer_out" => MoneyFlowDirection.TransferOut,
            _ => MoneyFlowDirection.Opening
        };
        var isOpening = direction == MoneyFlowDirection.Opening;
        var counts = row.Confirmed != 0 && !isInternal && !isOpening && row.AmountPaisa > 0;
        var filter = row.DoctorBonusId is not null ? MoneyFlowFilters.DoctorBonus
            : row.Cause == "settlement" ? MoneyFlowFilters.ShiftAdjustments
            : row.Cause == "refund" ? MoneyFlowFilters.Returns
            : row.Cause == "expense" ? MoneyFlowFilters.Expenses
            : row.Cause is "collection" or "purchase" ? MoneyFlowFilters.KhataAdvance
            : row.Cause == "transfer" ? MoneyFlowFilters.SafeTransfers
            : MoneyFlowFilters.All;
        var sourceKind = row.DoctorBonusId is not null ? "doctor_bonus"
            : row.SaleId is not null ? "sale"
            : row.PurchaseId is not null ? "purchase"
            : row.ReturnId is not null ? "sale_return"
            : row.CustomerId is not null ? "customer"
            : row.SupplierId is not null ? "supplier"
            : row.ExpenseId is not null ? "expense"
            : row.Cause == "transfer" ? "online_transfer"
            : "online_entry";
        var sourceId = row.DoctorBonusId ?? row.SaleId ?? row.PurchaseId ?? row.ReturnId
            ?? row.CustomerId ?? row.SupplierId ?? row.ExpenseId ?? row.Id;
        var sourceLabel = sourceKind switch
        {
            "doctor_bonus" => "Doctor bonus #" + sourceId + " · " + row.DoctorName,
            "sale" => "Bill " + DocumentOrId(row.SaleCode, sourceId),
            "purchase" => "Purchase " + DocumentOrId(row.PurchaseCode, sourceId),
            "sale_return" => "Return " + DocumentOrId(row.ReturnCode, sourceId),
            "customer" => row.CustomerName + " · customer ledger",
            "supplier" => row.SupplierName + " · supplier ledger",
            "expense" => "Expense #" + sourceId + (row.ExpenseTitle.Length == 0 ? string.Empty : " · " + row.ExpenseTitle),
            "online_transfer" => row.TransferId.Length == 0 ? "Wallet transfer" : "Wallet transfer " + row.TransferId,
            _ => row.Note.Length == 0 ? "Online entry #" + row.Id : row.Note
        };
        return new MoneyFlowMovement
        {
            Id = row.Id,
            SourceKind = sourceKind,
            SourceId = sourceId,
            SourceLabel = sourceLabel,
            Date = row.Date,
            Description = OnlineDescription(row),
            BucketKey = "wallet:" + row.Tag,
            FilterKey = filter,
            Channel = MoneyFlowChannel.Online,
            WalletTag = row.Tag,
            ShiftId = row.ShiftId,
            IsShiftVariance = row.Cause == "settlement",
            TransferId = row.TransferId,
            Direction = direction,
            AmountPaisa = row.AmountPaisa,
            IsInternal = isInternal,
            CountsInTotals = counts
        };
    }

    private static string OnlineDescription(OnlineEntryRow row)
    {
        if (row.Direction == "transfer_in") return "Internal wallet transfer in";
        if (row.Direction == "transfer_out") return "Internal wallet transfer out";
        if (row.Direction == "fee") return "Wallet transfer fee";
        if (row.Direction == "opening") return "Wallet opening balance";

        if (row.Cause == "settlement") return "Wallet reconciliation settlement";
        if (row.Direction == "in")
        {
            return row.Cause switch
            {
                "sale" => "Online sale receipt",
                "collection" => "Online customer receipt / advance",
                _ => "Wallet money in"
            };
        }

        return row.Cause switch
        {
            "purchase" => "Online supplier / purchase payment",
            "refund" => "Online refund payout",
            "expense" => "Online expense",
            "drawing" => "Online owner drawing",
            _ => "Wallet money out"
        };
    }

    private static MoneyFlowMovement CashMovement(
        int id, string date, string description, MoneyFlowDirection direction, long amountPaisa,
        string sourceKind = "payment", int sourceId = 0, string sourceLabel = "", int? shiftId = null,
        string filterKey = MoneyFlowFilters.All) => new()
    {
        Id = id,
        SourceKind = sourceKind,
        SourceId = sourceId > 0 ? sourceId : id,
        SourceLabel = sourceLabel,
        Date = date,
        Description = description,
        BucketKey = "drawer",
        FilterKey = filterKey,
        Channel = MoneyFlowChannel.Cash,
        ShiftId = shiftId,
        Direction = direction,
        AmountPaisa = amountPaisa,
        CountsInTotals = amountPaisa > 0 && direction is MoneyFlowDirection.In or MoneyFlowDirection.Out
    };

    private static void AddTotals(MoneyFlowReport report)
    {
        foreach (var row in report.Movements.Where(item => item.CountsInTotals))
        {
            if (row.Channel == MoneyFlowChannel.Cash)
            {
                if (row.Direction == MoneyFlowDirection.In)
                    report.Totals.CashInPaisa = checked(report.Totals.CashInPaisa + row.AmountPaisa);
                else if (row.Direction == MoneyFlowDirection.Out)
                    report.Totals.CashOutPaisa = checked(report.Totals.CashOutPaisa + row.AmountPaisa);
            }
            else
            {
                if (row.Direction == MoneyFlowDirection.In)
                    report.Totals.OnlineInPaisa = checked(report.Totals.OnlineInPaisa + row.AmountPaisa);
                else if (row.Direction == MoneyFlowDirection.Out)
                    report.Totals.OnlineOutPaisa = checked(report.Totals.OnlineOutPaisa + row.AmountPaisa);
            }
        }
    }

    private static long Magnitude(long amount) => amount < 0 ? checked(-amount) : amount;

    private static string DocumentOrId(string? code, int id) =>
        string.IsNullOrWhiteSpace(code) ? "#" + id.ToString(CultureInfo.InvariantCulture) : code;

    private static string SafeActionLabel(string action) => action switch
    {
        "adjust" => "adjustment recorded",
        "investigate" => "investigation",
        "recount" => "recount",
        _ => "decision recorded"
    };

    private static string HandoverBreakdown(HandoverRow row) =>
        "Opening " + Money.Format(row.OpeningFloatPaisa)
        + " · sales " + Money.Format(row.CashSalesPaisa)
        + " · collections " + Money.Format(row.CashCollectionsPaisa)
        + " · supplier in " + Money.Format(row.SupplierCashInPaisa)
        + " · supplier out " + Money.Format(row.SupplierCashOutPaisa)
        + " · refunds " + Money.Format(row.CashRefundsPaisa)
        + " · expenses " + Money.Format(row.ExpensesPaisa)
        + " · drawings " + Money.Format(row.DrawingsPaisa);

    private sealed class ShiftOpeningRow
    {
        public int Id { get; set; }
        public string OpenedAt { get; set; } = string.Empty;
        public long OpeningFloatPaisa { get; set; }
    }

    private sealed class SafeWalkRow
    {
        public int Id { get; set; }
        public string Date { get; set; } = string.Empty;
        public string Kind { get; set; } = string.Empty;
        public long AmountPaisa { get; set; }
        public long BalanceAfterPaisa { get; set; }
        public int SourceId { get; set; }
        public int? ShiftId { get; set; }
        public string Note { get; set; } = string.Empty;
    }

    private sealed class CashPaymentRow
    {
        public int Id { get; set; }
        public string Date { get; set; } = string.Empty;
        public int? ShiftId { get; set; }
        public long SignedPaisa { get; set; }
        public int? SaleId { get; set; }
        public int? PurchaseId { get; set; }
        public int? CustomerId { get; set; }
        public int? SupplierId { get; set; }
        public int? ProvisionalReturnId { get; set; }
        public string SaleCode { get; set; } = string.Empty;
        public string PurchaseCode { get; set; } = string.Empty;
        public string ProvisionalCode { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public string SupplierName { get; set; } = string.Empty;
    }

    private sealed class CashRefundRow
    {
        public int Id { get; set; }
        public string Date { get; set; } = string.Empty;
        public int? ShiftId { get; set; }
        public long AmountPaisa { get; set; }
        public string ReturnCode { get; set; } = string.Empty;
        public string SaleCode { get; set; } = string.Empty;
    }

    private sealed class SupplierCashReturnRow
    {
        public int Id { get; set; }
        public string Date { get; set; } = string.Empty;
        public int? ShiftId { get; set; }
        public int SupplierId { get; set; }
        public string SupplierName { get; set; } = string.Empty;
        public long AmountPaisa { get; set; }
        public string Code { get; set; } = string.Empty;
    }

    private sealed class CashAmountRow
    {
        public int Id { get; set; }
        public string Date { get; set; } = string.Empty;
        public int? ShiftId { get; set; }
        public long AmountPaisa { get; set; }
        public string Title { get; set; } = string.Empty;
        public int DoctorBonusId { get; set; }
        public string DoctorName { get; set; } = string.Empty;
    }

    private sealed class CashMovementRow
    {
        public int Id { get; set; }
        public string Date { get; set; } = string.Empty;
        public int? ShiftId { get; set; }
        public string Kind { get; set; } = string.Empty;
        public long DrawerEffectPaisa { get; set; }
        public string Reason { get; set; } = string.Empty;
        public string Note { get; set; } = string.Empty;
    }

    private sealed class CashSettlementRow
    {
        public int Id { get; set; }
        public int ShiftId { get; set; }
        public string Date { get; set; } = string.Empty;
        public long DifferencePaisa { get; set; }
    }

    private sealed class OnlineEntryRow
    {
        public int Id { get; set; }
        public string Date { get; set; } = string.Empty;
        public string Tag { get; set; } = string.Empty;
        public string Direction { get; set; } = string.Empty;
        public long AmountPaisa { get; set; }
        public string Cause { get; set; } = string.Empty;
        public string TransferId { get; set; } = string.Empty;
        public int Confirmed { get; set; }
        public int? ShiftId { get; set; }
        public int? SaleId { get; set; }
        public int? PurchaseId { get; set; }
        public int? ReturnId { get; set; }
        public int? CustomerId { get; set; }
        public int? SupplierId { get; set; }
        public int? ExpenseId { get; set; }
        public int? DoctorBonusId { get; set; }
        public string Note { get; set; } = string.Empty;
        public string SaleCode { get; set; } = string.Empty;
        public string PurchaseCode { get; set; } = string.Empty;
        public string ReturnCode { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public string SupplierName { get; set; } = string.Empty;
        public string ExpenseTitle { get; set; } = string.Empty;
        public string DoctorName { get; set; } = string.Empty;
    }

    private sealed class ShiftDiscrepancyRow
    {
        public int Id { get; set; }
        public int? ShiftId { get; set; }
        public string Date { get; set; } = string.Empty;
        public string Stage { get; set; } = string.Empty;
        public long ExpectedPaisa { get; set; }
        public long CountedPaisa { get; set; }
        public long DifferencePaisa { get; set; }
    }

    private sealed class CustomerReturnOffsetRow
    {
        public int Id { get; set; }
        public string Date { get; set; } = string.Empty;
        public string ReturnCode { get; set; } = string.Empty;
        public int SaleId { get; set; }
        public int CustomerId { get; set; }
        public long AmountPaisa { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string SaleCode { get; set; } = string.Empty;
        public int? ShiftId { get; set; }
    }

    private sealed class SaleReturnWitnessRow
    {
        public int Id { get; set; }
        public string Date { get; set; } = string.Empty;
        public int? ShiftId { get; set; }
        public string ReturnCode { get; set; } = string.Empty;
        public int SaleId { get; set; }
        public string SaleCode { get; set; } = string.Empty;
        public string WalletTag { get; set; } = string.Empty;
        public long AmountPaisa { get; set; }
        public int Paid { get; set; }
    }

    private sealed class HandoverRow
    {
        public int Id { get; set; }
        public string Date { get; set; } = string.Empty;
        public string FromName { get; set; } = string.Empty;
        public string ToName { get; set; } = string.Empty;
        public int Accepted { get; set; }
        public int? OpenedShiftId { get; set; }
        public int? NextShiftId { get; set; }
        public long OpeningFloatPaisa { get; set; }
        public long CashSalesPaisa { get; set; }
        public long CashCollectionsPaisa { get; set; }
        public long SupplierCashInPaisa { get; set; }
        public long SupplierCashOutPaisa { get; set; }
        public long CashRefundsPaisa { get; set; }
        public long ExpensesPaisa { get; set; }
        public long DrawingsPaisa { get; set; }
        public long ExpectedPaisa { get; set; }
        public long CountedPaisa { get; set; }
        public long DifferencePaisa { get; set; }
        public string Reason { get; set; } = string.Empty;
    }

    private sealed class CountSettlementRow
    {
        public int Id { get; set; }
        public int? ShiftId { get; set; }
        public string Date { get; set; } = string.Empty;
        public string Stage { get; set; } = string.Empty;
        public string Side { get; set; } = string.Empty;
        public string Tag { get; set; } = string.Empty;
        public long ExpectedPaisa { get; set; }
        public long CountedPaisa { get; set; }
        public long DifferencePaisa { get; set; }
    }

    private sealed class SafeVarianceRow
    {
        public int Id { get; set; }
        public string Date { get; set; } = string.Empty;
        public long ExpectedPaisa { get; set; }
        public long CountedPaisa { get; set; }
        public long DifferencePaisa { get; set; }
    }

    private sealed class SafeVarianceResolutionRow
    {
        public int Id { get; set; }
        public string Date { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public long ExpectedPaisa { get; set; }
        public long CountedPaisa { get; set; }
        public long DifferencePaisa { get; set; }
        public long? SafeBookAdjustmentPaisa { get; set; }
    }
}
