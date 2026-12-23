using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;
using System.Globalization;

namespace Area11.Core.Services;

/// <summary>
/// The prescription Doctor's separate, append-only points ledger. Buyer loyalty stays in
/// CustomerLedgerService and is never addressed here. Only Product Master Rx snapshots on a sale
/// line can create points; returns, matched provisional allocations and eligible voids link back to
/// that exact sale line.
/// </summary>
public sealed class DoctorPointsService
{
    public const long PointsPerBonusCenti = 50_000; // 500 points, stored to two decimal places
    public const long BonusAmountPaisa = 50_000;    // Rs 500
    private const double QuantityEpsilon = 0.0005;

    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly PermissionService _permissions;
    private readonly LogService _log;

    public DoctorPointsService(Database db, AuditService audit, PermissionService permissions, LogService log)
    {
        _db = db;
        _audit = audit;
        _permissions = permissions;
        _log = log;
    }

    /// <summary>Rs 100 of eligible net value earns 1.00 point; hundredths are integer ledger units.</summary>
    public static long PointsCentiForNetValue(long netRxValuePaisa)
    {
        if (netRxValuePaisa <= 0) return 0;
        return Calc.RoundMoney(netRxValuePaisa / 100m);
    }

    /// <summary>
    /// One row per Doctor for the chosen calendar month. Month activity is separate; the balance is
    /// the ledger's carried balance at that month's end and never resets or expires.
    /// </summary>
    public ServiceResult<List<DoctorMonthlyPointsRow>> MonthlyActivity(User? user, int year, int month)
    {
        if (year is < 2000 or > 9999 || month is < 1 or > 12)
            return ServiceResult<List<DoctorMonthlyPointsRow>>.Fail("Choose a valid calendar month.");

        try
        {
            using var connection = _db.Open();
            RequireDoctorReader(connection, user);
            var from = new DateTime(year, month, 1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var until = new DateTime(year, month, 1).AddMonths(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var rows = _db.Query<DoctorMonthlyPointsRow>(connection, @"
WITH month_activity AS (
    SELECT doctor_id,
           SUM(CASE WHEN event_type = 'sale' THEN net_rx_value_paisa ELSE 0 END) AS eligible_net_value_paisa,
           SUM(CASE WHEN event_type IN ('return','provisional_return','void') THEN -net_rx_value_paisa ELSE 0 END) AS reversed_net_rx_value_paisa,
           SUM(CASE WHEN event_type = 'sale' THEN points_centi ELSE 0 END) AS accrued_points_centi,
           SUM(CASE WHEN event_type IN ('return','provisional_return','void') THEN -points_centi ELSE 0 END) AS reversed_points_centi,
           SUM(CASE WHEN event_type = 'bonus_payout' THEN -points_centi ELSE 0 END) AS paid_points_centi
    FROM doctor_points_ledger
    WHERE created_at >= @from AND created_at < @until
    GROUP BY doctor_id
),
month_end AS (
    SELECT doctor_id, SUM(points_centi) AS balance_points_centi
    FROM doctor_points_ledger
    WHERE created_at < @until
    GROUP BY doctor_id
)
SELECT c.id AS doctorId, c.name AS doctorName,
       COALESCE(a.eligible_net_value_paisa, 0) AS eligibleNetValuePaisa,
       COALESCE(a.reversed_net_rx_value_paisa, 0) AS reversedNetRxValuePaisa,
       COALESCE(a.accrued_points_centi, 0) AS accruedPointsCenti,
       COALESCE(a.reversed_points_centi, 0) AS reversedPointsCenti,
       COALESCE(a.paid_points_centi, 0) AS paidPointsCenti,
       COALESCE(b.balance_points_centi, 0) AS balancePointsCenti
FROM customers c
LEFT JOIN month_activity a ON a.doctor_id = c.id
LEFT JOIN month_end b ON b.doctor_id = c.id
WHERE IFNULL(c.is_owner, 0) = 0
  AND (LOWER(TRIM(IFNULL(c.category, ''))) = 'doctor'
       OR EXISTS (SELECT 1 FROM doctor_points_ledger l WHERE l.doctor_id = c.id))
ORDER BY c.name COLLATE NOCASE, c.id;", new { from, until });
            return ServiceResult<List<DoctorMonthlyPointsRow>>.Success(rows);
        }
        catch (ValidationException exception) { return ServiceResult<List<DoctorMonthlyPointsRow>>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("Doctor points activity could not be loaded.", exception);
            return ServiceResult<List<DoctorMonthlyPointsRow>>.Fail("Doctor points activity could not be loaded. Refresh and check Customers and Products access.");
        }
    }

    /// <summary>Owner-only bonus review and immutable payout history.</summary>
    public ServiceResult<List<DoctorBonusRow>> ListBonuses(User? user)
    {
        try
        {
            using var connection = _db.Open();
            RequireOwner(connection, user);
            var rows = _db.Query<DoctorBonusRow>(connection, @"
WITH balances AS (
    SELECT doctor_id, SUM(points_centi) AS balance_points_centi
    FROM doctor_points_ledger GROUP BY doctor_id
)
SELECT b.id, b.doctor_id AS doctorId, c.name AS doctorName,
       b.points_centi AS pointsCenti, b.amount_paisa AS amountPaisa, b.status,
       b.created_at AS createdAt, b.created_by_name AS createdByName,
       b.approved_at AS approvedAt, b.approved_by_name AS approvedByName,
       b.paid_at AS paidAt, b.paid_by_name AS paidByName,
       p.method AS method, p.tag AS tag, COALESCE(x.balance_points_centi, 0) AS balancePointsCenti
FROM doctor_bonuses b
JOIN customers c ON c.id = b.doctor_id
LEFT JOIN doctor_bonus_payments p ON p.bonus_id = b.id
LEFT JOIN balances x ON x.doctor_id = b.doctor_id
ORDER BY CASE b.status WHEN 'pending' THEN 0 WHEN 'approved' THEN 1 ELSE 2 END,
         b.created_at DESC, b.id DESC
LIMIT 500;");
            return ServiceResult<List<DoctorBonusRow>>.Success(rows);
        }
        catch (ValidationException exception) { return ServiceResult<List<DoctorBonusRow>>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("Doctor bonuses could not be loaded.", exception);
            return ServiceResult<List<DoctorBonusRow>>.Fail("Doctor bonuses could not be loaded. Refresh as the Owner.");
        }
    }

    /// <summary>Owner approves one pending Rs 500 milestone; approval moves no money or points.</summary>
    public ServiceResult ApproveBonus(User? user, int bonusId, string? note = null)
    {
        if (bonusId <= 0) return ServiceResult.Fail("Choose a pending Doctor bonus first.");
        var cleanNote = (note ?? string.Empty).Trim();
        if (cleanNote.Length > 300) return ServiceResult.Fail("Keep the approval note under 300 characters.");

        try
        {
            return _db.Tx(connection =>
            {
                var actor = RequireOwner(connection, user);
                var bonus = _db.QuerySingle<BonusState>(connection,
                    "SELECT id, doctor_id AS doctorId, status FROM doctor_bonuses WHERE id = @bonusId;",
                    new { bonusId });
                if (bonus is null) throw new ValidationException("That Doctor bonus no longer exists.");
                if (!string.Equals(bonus.Status, "pending", StringComparison.Ordinal))
                    throw new ValidationException("Only a pending Doctor bonus can be approved. Refresh the list.");

                var stamp = Clock.Now();
                var changed = _db.Execute(connection, @"
UPDATE doctor_bonuses
SET status = 'approved', approved_at = @at, approved_by_id = @userId, approved_by_name = @userName
WHERE id = @bonusId AND status = 'pending';",
                    new { at = stamp, userId = actor.Id, userName = actor.Name, bonusId });
                if (changed != 1) throw new ValidationException("That bonus changed before approval. Refresh and review it again.");

                WriteBonusEvent(connection, bonusId, "approved", "pending", "approved", actor, stamp, cleanNote);
                _audit.Record(connection, actor, "Customers", "doctor_bonus_approved", "doctor_bonuses", bonusId.ToString(CultureInfo.InvariantCulture),
                    oldValue: "pending", newValue: "approved · Rs 500 · 500 points",
                    details: cleanNote.Length == 0 ? "Owner approval; no points or money were moved." : cleanNote);
                return ServiceResult.Success();
            });
        }
        catch (ValidationException exception) { return ServiceResult.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error($"Doctor bonus {bonusId} could not be approved.", exception);
            return ServiceResult.Fail("The Doctor bonus approval could not be confirmed. Refresh the review list before retrying.");
        }
    }

    /// <summary>
    /// Pays one approved milestone. The Rs 500 expense, optional wallet outflow, paid event and
    /// 500-point ledger debit commit together. A later return never changes this paid bonus.
    /// </summary>
    public ServiceResult<DoctorBonusPaymentResult> PayBonus(User? user, int bonusId, string? method, string? walletTag = null)
    {
        var paidMethod = (method ?? string.Empty).Trim().ToLowerInvariant();
        if (TenderPolicy.IsCard(paidMethod))
            return ServiceResult<DoctorBonusPaymentResult>.Fail(TenderPolicy.CardRemovedMessage);
        if (paidMethod is not ("cash" or "online"))
            return ServiceResult<DoctorBonusPaymentResult>.Fail("Choose cash or an online wallet for this payout.");
        var tag = (walletTag ?? string.Empty).Trim().ToLowerInvariant();
        if (paidMethod == "online" && tag.Length == 0)
            return ServiceResult<DoctorBonusPaymentResult>.Fail("Choose which online wallet pays this bonus.");
        if (paidMethod == "cash") tag = string.Empty;
        if (bonusId <= 0)
            return ServiceResult<DoctorBonusPaymentResult>.Fail("Choose an approved Doctor bonus first.");

        try
        {
            return _db.Tx(connection =>
            {
                var actor = RequireOwner(connection, user);
                var bonus = _db.QuerySingle<BonusState>(connection, @"
SELECT b.id, b.doctor_id AS doctorId, b.status, c.name AS doctorName
FROM doctor_bonuses b JOIN customers c ON c.id = b.doctor_id
WHERE b.id = @bonusId;", new { bonusId });
                if (bonus is null) throw new ValidationException("That Doctor bonus no longer exists.");
                if (!string.Equals(bonus.Status, "approved", StringComparison.Ordinal))
                    throw new ValidationException("Approve this pending Doctor bonus before paying it, or refresh its current status.");

                var balance = Convert.ToInt64(_db.Scalar(connection,
                    "SELECT COALESCE(SUM(points_centi), 0) FROM doctor_points_ledger WHERE doctor_id = @doctorId;",
                    new { doctorId = bonus.DoctorId }) ?? 0L);
                if (balance < PointsPerBonusCenti)
                    throw new ValidationException("Only " + Points(balance) + " Doctor points are currently available; 500.00 are needed for payout. The approved bonus is unchanged and can be paid when returns are offset by future points.");

                var stamp = Clock.Now();
                var warnings = new List<string>();
                int? shiftId = null;
                var shiftExcluded = 0;
                if (paidMethod == "cash")
                {
                    shiftId = CashShiftGuard.CurrentOpenShiftId(_db, connection);
                    if (shiftId is null)
                    {
                        shiftExcluded = 1;
                        warnings.Add("No cash shift is open. The paid cash bonus was recorded outside the drawer and is excluded from shift counts.");
                    }
                }

                var title = "Doctor bonus — " + bonus.DoctorName;
                var note = "Doctor bonus #" + bonusId.ToString(CultureInfo.InvariantCulture)
                    + " · 500.00 points · paid by " + paidMethod
                    + (tag.Length == 0 ? string.Empty : " through " + tag);
                _db.Execute(connection, @"
INSERT INTO expenses(date, category, title, amount_paisa, paid_method, note, user_id, shift_id, shift_excluded, created_at)
VALUES(@at, 'salary', @title, @amount, @method, @note, @userId, @shiftId, @shiftExcluded, @at);",
                    new
                    {
                        at = stamp, title, amount = BonusAmountPaisa, method = paidMethod, note,
                        userId = actor.Id, shiftId, shiftExcluded
                    });
                var expenseId = (int)_db.NextId(connection);

                int? onlineEntryId = null;
                if (paidMethod == "online")
                {
                    var written = new OnlineLedgerService(_db, _audit, _log).Write(connection, actor,
                        new OnlineLedgerService.Line
                        {
                            Tag = tag,
                            Direction = "out",
                            AmountPaisa = BonusAmountPaisa,
                            Cause = "expense",
                            ExpenseId = expenseId,
                            DoctorBonusId = bonusId,
                            ShiftId = CashShiftGuard.CurrentOpenShiftId(_db, connection),
                            Date = stamp,
                            Note = title + " · bonus #" + bonusId.ToString(CultureInfo.InvariantCulture)
                        });
                    if (!written.Ok || written.Value is null)
                        throw new ValidationException("The online-wallet payout could not be recorded. " + written.Error + " Nothing was paid.");
                    onlineEntryId = written.Value.EntryId;
                }

                _db.Execute(connection, @"
INSERT INTO doctor_bonus_payments(bonus_id, doctor_id, method, amount_paisa, points_centi, tag,
                                  shift_id, expense_id, online_entry_id, paid_by_id, paid_by_name, created_at)
VALUES(@bonusId, @doctorId, @method, @amount, @points, @tag,
       @shiftId, @expenseId, @onlineEntryId, @userId, @userName, @at);",
                    new
                    {
                        bonusId, doctorId = bonus.DoctorId, method = paidMethod,
                        amount = BonusAmountPaisa, points = PointsPerBonusCenti,
                        tag = paidMethod == "online" ? tag : null,
                        shiftId = paidMethod == "cash" ? shiftId : null,
                        expenseId, onlineEntryId, userId = actor.Id, userName = actor.Name, at = stamp
                    });
                var paymentId = (int)_db.NextId(connection);

                var changed = _db.Execute(connection, @"
UPDATE doctor_bonuses
SET status = 'paid', paid_at = @at, paid_by_id = @userId, paid_by_name = @userName
WHERE id = @bonusId AND status = 'approved';",
                    new { at = stamp, userId = actor.Id, userName = actor.Name, bonusId });
                if (changed != 1) throw new ValidationException("That bonus changed before payment. Refresh its status; do not pay it again.");

                _db.Execute(connection, @"
INSERT INTO doctor_points_ledger(doctor_id, event_type, doctor_bonus_payment_id, qty_base,
  net_rx_value_paisa, points_centi, created_at, user_id, user_name, note)
VALUES(@doctorId, 'bonus_payout', @paymentId, 0, 0, @points, @at, @userId, @userName, @note);",
                    new
                    {
                        doctorId = bonus.DoctorId, paymentId, points = -PointsPerBonusCenti,
                        at = stamp, userId = actor.Id, userName = actor.Name,
                        note = "Paid Doctor bonus #" + bonusId.ToString(CultureInfo.InvariantCulture)
                    });

                WriteBonusEvent(connection, bonusId, "paid", "approved", "paid", actor, stamp,
                    paidMethod + (tag.Length == 0 ? string.Empty : " · " + tag));
                _audit.Record(connection, actor, "Cash", "doctor_bonus_paid", "doctor_bonuses", bonusId.ToString(CultureInfo.InvariantCulture),
                    oldValue: "approved", newValue: "paid · Rs 500 · 500 points",
                    details: bonus.DoctorName + " · " + paidMethod
                        + (tag.Length == 0 ? string.Empty : " · " + tag)
                        + " · expense #" + expenseId.ToString(CultureInfo.InvariantCulture)
                        + (onlineEntryId is int entry ? " · online entry #" + entry.ToString(CultureInfo.InvariantCulture) : string.Empty));

                return ServiceResult<DoctorBonusPaymentResult>.Success(new DoctorBonusPaymentResult
                {
                    BonusId = bonusId,
                    PaymentId = paymentId,
                    DoctorId = bonus.DoctorId,
                    DoctorName = bonus.DoctorName,
                    Method = paidMethod,
                    Tag = paidMethod == "online" ? tag : null,
                    AmountPaisa = BonusAmountPaisa,
                    ShiftId = shiftId,
                    Warnings = warnings
                }, warnings.ToArray());
            });
        }
        catch (ValidationException exception) { return ServiceResult<DoctorBonusPaymentResult>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error($"Doctor bonus {bonusId} payout could not be confirmed.", exception);
            return ServiceResult<DoctorBonusPaymentResult>.Fail("The payout outcome could not be confirmed. Refresh the Doctor bonus history before attempting another payment.");
        }
    }

    // -------------------------------------------------------------------- atomic sale / reversal hooks

    internal static void AccrueSale(Database db, AuditService audit, SqliteConnection connection,
        int saleId, int doctorId, User actor, string stamp)
    {
        var lines = db.Query<SalePointLine>(connection, @"
SELECT si.id AS saleItemId, si.qty_base AS qtyBase,
       si.net_rx_value_paisa AS netRxValuePaisa, si.doctor_points_centi AS pointsCenti
FROM sale_items si JOIN sales s ON s.id = si.sale_id
WHERE si.sale_id = @saleId AND s.doctor_id = @doctorId
  AND si.is_prescription_at_sale = 1 AND si.net_rx_value_paisa > 0
ORDER BY si.id;", new { saleId, doctorId });

        foreach (var line in lines)
        {
            db.Execute(connection, @"
INSERT INTO doctor_points_ledger(doctor_id, event_type, sale_id, sale_item_id, qty_base,
  net_rx_value_paisa, points_centi, created_at, user_id, user_name, note)
VALUES(@doctorId, 'sale', @saleId, @saleItemId, @qtyBase,
       @netRxValuePaisa, @pointsCenti, @at, @userId, @userName, @note);",
                new
                {
                    doctorId, saleId, saleItemId = line.SaleItemId, qtyBase = line.QtyBase,
                    netRxValuePaisa = line.NetRxValuePaisa, pointsCenti = line.PointsCenti,
                    at = stamp, userId = actor.Id, userName = actor.Name,
                    note = "Prescription product sale line; product and value snapshots are immutable."
                });
        }

        if (lines.Count > 0) EnsurePendingBonuses(db, audit, connection, doctorId, actor, stamp);
    }

    internal static void ReverseStandardReturn(Database db, AuditService audit, SqliteConnection connection,
        int saleId, int saleItemId, int returnId, double qtyBase, User actor, string stamp) =>
        AppendProportionalReversal(db, audit, connection, "return", saleId, saleItemId, returnId,
            null, null, qtyBase, actor, stamp, "Standard sale return");

    internal static void ReverseProvisionalReturn(Database db, AuditService audit, SqliteConnection connection,
        int saleId, int saleItemId, int allocationId, double qtyBase, User actor, string stamp) =>
        AppendProportionalReversal(db, audit, connection, "provisional_return", saleId, saleItemId,
            null, allocationId, null, qtyBase, actor, stamp, "Matched provisional return");

    internal static void ReverseVoid(Database db, AuditService audit, SqliteConnection connection, int saleId,
        int voidRecordId, User actor, string stamp)
    {
        var lines = db.Query<SalePointLine>(connection, @"
SELECT si.id AS saleItemId, si.qty_base AS qtyBase,
       si.net_rx_value_paisa AS netRxValuePaisa, si.doctor_points_centi AS pointsCenti
FROM sale_items si JOIN sales s ON s.id = si.sale_id
WHERE si.sale_id = @saleId AND s.doctor_id IS NOT NULL
  AND si.is_prescription_at_sale = 1 AND si.net_rx_value_paisa > 0
ORDER BY si.id;", new { saleId });

        foreach (var line in lines)
        {
            var alreadyReturned = db.QuerySingle<double>(connection, @"
SELECT COALESCE(SUM(qty_base), 0) FROM doctor_points_ledger
WHERE sale_item_id = @saleItemId AND event_type IN ('return','provisional_return','void');",
                new { line.SaleItemId });
            var remaining = line.QtyBase - alreadyReturned;
            if (remaining > QuantityEpsilon)
                AppendProportionalReversal(db, audit, connection, "void", saleId, line.SaleItemId,
                    null, null, voidRecordId, remaining, actor, stamp, "Sale void/reversal remaining quantity");
        }
    }

    private static void AppendProportionalReversal(Database db, AuditService audit, SqliteConnection connection, string eventType,
        int saleId, int saleItemId, int? returnId, int? allocationId, int? voidRecordId, double qtyBase,
        User actor, string stamp, string note)
    {
        if (!double.IsFinite(qtyBase) || qtyBase <= 0) return;
        var source = db.QuerySingle<SalePointLine>(connection, @"
SELECT s.doctor_id AS doctorId, si.id AS saleItemId, si.qty_base AS qtyBase,
       si.is_prescription_at_sale AS isPrescription, si.net_rx_value_paisa AS netRxValuePaisa,
       si.doctor_points_centi AS pointsCenti
FROM sale_items si JOIN sales s ON s.id = si.sale_id
WHERE si.id = @saleItemId AND si.sale_id = @saleId;", new { saleItemId, saleId });
        if (source is null || source.DoctorId is not > 0 || !source.IsPrescription
            || source.QtyBase <= 0 || source.NetRxValuePaisa <= 0)
            return;

        var previous = db.QuerySingle<ReversalTotal>(connection, @"
SELECT CAST(COALESCE(SUM(qty_base), 0) AS REAL) AS qtyBase,
       COALESCE(SUM(-points_centi), 0) AS pointsCenti,
       COALESCE(SUM(-net_rx_value_paisa), 0) AS netRxValuePaisa
FROM doctor_points_ledger
WHERE sale_item_id = @saleItemId AND event_type IN ('return','provisional_return','void');",
            new { saleItemId });
        var priorQty = Math.Clamp(previous?.QtyBase ?? 0, 0, source.QtyBase);
        var cumulativeQty = Math.Min(source.QtyBase, priorQty + qtyBase);
        if (cumulativeQty - priorQty <= QuantityEpsilon) return;

        var targetPoints = Proportional(source.PointsCenti, cumulativeQty, source.QtyBase);
        var targetNet = Proportional(source.NetRxValuePaisa, cumulativeQty, source.QtyBase);
        var deltaPoints = Math.Max(0, targetPoints - (previous?.PointsCenti ?? 0));
        var deltaNet = Math.Max(0, targetNet - (previous?.NetRxValuePaisa ?? 0));

        db.Execute(connection, @"
INSERT INTO doctor_points_ledger(doctor_id, event_type, sale_id, sale_item_id, sale_return_id,
  provisional_allocation_id, sale_void_record_id, qty_base, net_rx_value_paisa, points_centi,
  created_at, user_id, user_name, note)
VALUES(@doctorId, @eventType, @saleId, @saleItemId, @returnId,
  @allocationId, @voidRecordId, @qtyBase, @netRxValuePaisa, @pointsCenti,
  @at, @userId, @userName, @note);",
            new
            {
                doctorId = source.DoctorId.Value, eventType, saleId, saleItemId, returnId,
                allocationId, voidRecordId, qtyBase = Math.Min(qtyBase, source.QtyBase - priorQty),
                netRxValuePaisa = -deltaNet, pointsCenti = -deltaPoints,
                at = stamp, userId = actor.Id, userName = actor.Name, note
            });

        EnsurePendingBonuses(db, audit, connection, source.DoctorId.Value, actor, stamp);
    }

    private static long Proportional(long total, double part, double whole)
    {
        if (total <= 0 || part <= 0 || whole <= 0) return 0;
        var ratio = Math.Clamp((decimal)part / (decimal)whole, 0m, 1m);
        return Calc.RoundMoney(total * ratio);
    }

    /// <summary>
    /// Materializes one pending row per crossed 500-point lifetime threshold. Pending and approved
    /// rows do not deduct points; the -500-point ledger event is written only with actual payout.
    /// Issued rows are never removed if later returns lower the available balance.
    /// </summary>
    private static void EnsurePendingBonuses(Database db, AuditService audit, SqliteConnection connection,
        int doctorId, User actor, string stamp)
    {
        var earned = Convert.ToInt64(db.Scalar(connection, @"
SELECT COALESCE(SUM(points_centi), 0) FROM doctor_points_ledger
WHERE doctor_id = @doctorId AND event_type <> 'bonus_payout';", new { doctorId }) ?? 0L);
        var issued = Convert.ToInt32(db.Scalar(connection,
            "SELECT COUNT(1) FROM doctor_bonuses WHERE doctor_id = @doctorId;", new { doctorId }) ?? 0);

        while ((decimal)earned >= (decimal)(issued + 1) * PointsPerBonusCenti)
        {
            db.Execute(connection, @"
INSERT INTO doctor_bonuses(doctor_id, points_centi, amount_paisa, status, created_at,
                           created_by_id, created_by_name)
VALUES(@doctorId, @points, @amount, 'pending', @at, @userId, @userName);",
                new
                {
                    doctorId, points = PointsPerBonusCenti, amount = BonusAmountPaisa,
                    at = stamp, userId = actor.Id, userName = actor.Name
                });
            var bonusId = (int)db.NextId(connection);
            WriteBonusEvent(db, connection, bonusId, "created", null, "pending", actor, stamp,
                "500-point milestone; no points are deducted until payout.");
            audit.Record(connection, actor, "Customers", "doctor_bonus_created", "doctor_bonuses",
                bonusId.ToString(CultureInfo.InvariantCulture), newValue: "pending · Rs 500 · 500 points",
                details: "A 500-point threshold was reached. Points remain in the ledger until actual payout.");
            issued++;
        }
    }

    // -------------------------------------------------------------------- helpers

    private User RequireDoctorReader(SqliteConnection connection, User? user)
    {
        var actor = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Customers, Modules.Products);
        if (!_permissions.Can(actor, Modules.Customers) || !_permissions.Can(actor, Modules.Products))
            throw new ValidationException("Doctor points require current Customers and Products access.");
        return actor;
    }

    private User RequireOwner(SqliteConnection connection, User? user)
    {
        var actor = RequireDoctorReader(connection, user);
        if (!actor.IsOwner) throw new ValidationException("Only the Owner can review, approve or pay Doctor bonuses.");
        return actor;
    }

    private void WriteBonusEvent(SqliteConnection connection, int bonusId, string eventType,
        string? oldStatus, string newStatus, User actor, string stamp, string? note)
    {
        WriteBonusEvent(_db, connection, bonusId, eventType, oldStatus, newStatus, actor, stamp, note);
    }

    private static void WriteBonusEvent(Database db, SqliteConnection connection, int bonusId,
        string eventType, string? oldStatus, string newStatus, User actor, string stamp, string? note)
    {
        db.Execute(connection, @"
INSERT INTO doctor_bonus_events(bonus_id, event_type, old_status, new_status, user_id, user_name, created_at, note)
VALUES(@bonusId, @eventType, @oldStatus, @newStatus, @userId, @userName, @at, @note);",
            new { bonusId, eventType, oldStatus, newStatus, userId = actor.Id, userName = actor.Name, at = stamp, note });
    }

    private static string Points(long centi) =>
        (centi / 100m).ToString("0.00", CultureInfo.InvariantCulture);

    private sealed class SalePointLine
    {
        public int SaleItemId { get; set; }
        public int? DoctorId { get; set; }
        public bool IsPrescription { get; set; }
        public double QtyBase { get; set; }
        public long NetRxValuePaisa { get; set; }
        public long PointsCenti { get; set; }
    }

    private sealed class ReversalTotal
    {
        public double QtyBase { get; set; }
        public long PointsCenti { get; set; }
        public long NetRxValuePaisa { get; set; }
    }

    private sealed class BonusState
    {
        public int Id { get; set; }
        public int DoctorId { get; set; }
        public string Status { get; set; } = string.Empty;
        public string DoctorName { get; set; } = string.Empty;
    }
}
