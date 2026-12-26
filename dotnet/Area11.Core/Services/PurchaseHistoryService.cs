using System.Globalization;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;

namespace Area11.Core.Services;

/// <summary>
/// Read-only Stock → Purchase Bills history. Posting and supplier settlement stay in their existing
/// services; this class only projects the saved delivery, its lines and its posting payment rows.
/// </summary>
public sealed class PurchaseHistoryService
{
    public const int MaxRows = 500;
    public const int DefaultDays = 30;

    private readonly Database _db;
    private readonly SettingsService _settings;
    private readonly PermissionService _permissions;
    private readonly LogService _log;

    public PurchaseHistoryService(
        Database db,
        SettingsService settings,
        PermissionService permissions,
        LogService log)
    {
        _db = db;
        _settings = settings;
        _permissions = permissions;
        _log = log;
    }

    public bool CanLook(User? user) => CheckReadAccess(user).Ok;

    public ServiceResult<PurchaseHistoryAccess> CheckReadAccess(User? user)
    {
        try
        {
            using var connection = _db.Open();
            var reader = RequireReader(connection, user);
            return ServiceResult<PurchaseHistoryAccess>.Success(new PurchaseHistoryAccess
            {
                CostKnown = CostPolicy.CanSee(_permissions, _settings, reader)
            });
        }
        catch (ValidationException exception)
        {
            return ServiceResult<PurchaseHistoryAccess>.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("Purchase history access could not be checked.", exception);
            return ServiceResult<PurchaseHistoryAccess>.Fail(
                "Current purchase history access could not be checked. Refresh or sign in again.");
        }
    }

    private User RequireReader(SqliteConnection connection, User? user) =>
        SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Purchases);

    /// <summary>
    /// Newest entered deliveries first. The entry stamp, rather than a backdated supplier invoice
    /// date, determines sequence and the default range; the supplier date remains visible in detail.
    /// </summary>
    public ServiceResult<PurchaseHistoryPage> Search(User? user, PurchaseHistoryFilter? filter)
    {
        var access = CheckReadAccess(user);
        if (!access.Ok || access.Value is null)
        {
            return ServiceResult<PurchaseHistoryPage>.Fail(
                "Only a person who may look at purchases can open Purchase Bills.");
        }

        var want = filter ?? new PurchaseHistoryFilter();
        var page = new PurchaseHistoryPage { CostKnown = access.Value.CostKnown };
        var to = ParseDate(want.To) ?? DateTime.Today;
        var from = ParseDate(want.From) ?? to.AddDays(-DefaultDays);

        if (ParseDate(want.To) is null && (want.To ?? string.Empty).Trim().Length > 0)
        {
            page.FilterProblem = "The second date is not a date (write it as 2026-12-18).";
            return ServiceResult<PurchaseHistoryPage>.Success(page);
        }
        if (ParseDate(want.From) is null && (want.From ?? string.Empty).Trim().Length > 0)
        {
            page.FilterProblem = "The first date is not a date (write it as 2026-12-18).";
            return ServiceResult<PurchaseHistoryPage>.Success(page);
        }
        if (from > to)
        {
            page.FilterProblem = "The first date is after the second - swap them.";
            return ServiceResult<PurchaseHistoryPage>.Success(page);
        }

        try
        {
            var search = (want.Search ?? string.Empty).Trim();
            var query = search.Length == 0 ? string.Empty : "%" + search + "%";
            var method = (want.Method ?? string.Empty).Trim().ToLowerInvariant();
            var status = (want.Status ?? string.Empty).Trim().ToLowerInvariant();

            using var connection = _db.Open();
            var reader = RequireReader(connection, user);
            var canSeeCost = CostPolicy.CanSee(_permissions, _settings, reader);
            var rows = _db.Query<PurchaseHistoryRow>(connection, @"
SELECT h.id AS id, h.code AS code, h.date AS date, h.createdAt AS createdAt,
       h.supplierInvoiceNo AS supplierInvoiceNo, h.supplier AS supplier,
       h.supplierPhone AS supplierPhone, h.itemDetails AS itemDetails, h.items AS items,
       h.method AS method, h.status AS status, h.notes AS notes,
       h.subtotalPaisa AS subtotalPaisa, h.discountPaisa AS discountPaisa,
       h.totalPaisa AS totalPaisa, h.paidPaisa AS paidPaisa,
       h.duePaisa AS duePaisa, h.advancePaisa AS advancePaisa
FROM (
    SELECT p.id AS id, p.code AS code, p.date AS date, p.created_at AS createdAt,
           IFNULL(p.supplier_invoice_no, '') AS supplierInvoiceNo,
           IFNULL(s.name, '') AS supplier, IFNULL(s.phone, '') AS supplierPhone,
           IFNULL(p.notes, '') AS notes,
           COALESCE(NULLIF(TRIM(p.payment_method), ''), 'legacy') AS method,
           CASE
               WHEN lower(trim(COALESCE(p.status, ''))) IN ('void', 'voided') THEN 'void'
               WHEN p.due_paisa > 0 AND p.paid_paisa > 0 THEN 'partial'
               WHEN p.due_paisa > 0 THEN 'unpaid'
               WHEN p.advance_paisa > 0 THEN 'advance'
               ELSE 'paid'
           END AS status,
           p.subtotal_paisa AS subtotalPaisa, p.discount_paisa AS discountPaisa,
           p.total_paisa AS totalPaisa, p.paid_paisa AS paidPaisa,
           p.due_paisa AS duePaisa, p.advance_paisa AS advancePaisa,
           (SELECT COUNT(1) FROM purchase_items i WHERE i.purchase_id = p.id) AS items,
           (SELECT GROUP_CONCAT(
                pr.name || ' (' || printf('%g', i.qty_entered) || ' ' || i.unit ||
                CASE WHEN i.batch_no IS NOT NULL AND trim(i.batch_no) <> ''
                     THEN ', batch ' || i.batch_no ELSE '' END ||
                CASE WHEN b.is_sample = 1 THEN ', free sample' ELSE '' END || ')',
                '; ')
            FROM purchase_items i
            JOIN products pr ON pr.id = i.product_id
            LEFT JOIN batches b ON b.id = i.batch_id
            WHERE i.purchase_id = p.id) AS itemDetails
    FROM purchases p
    LEFT JOIN suppliers s ON s.id = p.supplier_id
) h
WHERE date(h.createdAt) >= date(@from) AND date(h.createdAt) <= date(@to)
  AND (@method = '' OR h.method = @method)
  AND (@status = '' OR h.status = @status)
  AND (@query = '' OR upper(h.code) LIKE upper(@query)
       OR upper(h.supplier) LIKE upper(@query)
       OR IFNULL(h.supplierPhone, '') LIKE @query
       OR upper(h.supplierInvoiceNo) LIKE upper(@query)
       OR EXISTS (
           SELECT 1 FROM purchase_items si
           JOIN products sp ON sp.id = si.product_id
           WHERE si.purchase_id = h.id
             AND (upper(sp.name) LIKE upper(@query)
                  OR upper(IFNULL(si.batch_no, '')) LIKE upper(@query))))
ORDER BY h.createdAt DESC, h.id DESC
LIMIT 501;",
                new
                {
                    from = from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    to = to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    method,
                    status,
                    query
                });

            page.IsTruncated = rows.Count > MaxRows;
            page.CostKnown = canSeeCost;
            foreach (var row in rows.Take(MaxRows))
            {
                if (!canSeeCost) Mask(row);
                page.Rows.Add(row);
            }
            page.TotalPaisa = page.Rows.Sum(row => row.TotalPaisa);
            page.DuePaisa = page.Rows.Sum(row => row.DuePaisa);
            return ServiceResult<PurchaseHistoryPage>.Success(page);
        }
        catch (ValidationException exception)
        {
            return ServiceResult<PurchaseHistoryPage>.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("The purchase bill history could not be read.", exception);
            return ServiceResult<PurchaseHistoryPage>.Fail("The purchase bill history could not be read.");
        }
    }

    /// <summary>Loads one complete bill without changing its amounts, status or payment rows.</summary>
    public ServiceResult<PurchaseHistoryDetail> Open(User? user, int purchaseId)
    {
        if (!CanLook(user))
        {
            return ServiceResult<PurchaseHistoryDetail>.Fail(
                "Only a person who may look at purchases can open a purchase bill.");
        }

        try
        {
            using var connection = _db.Open();
            var reader = RequireReader(connection, user);
            var canSeeCost = CostPolicy.CanSee(_permissions, _settings, reader);
            var header = _db.QuerySingle<PurchaseHistoryRow>(connection, @"
SELECT p.id AS id, p.code AS code, p.date AS date, p.created_at AS createdAt,
       IFNULL(p.supplier_invoice_no, '') AS supplierInvoiceNo,
       IFNULL(s.name, '') AS supplier, IFNULL(s.phone, '') AS supplierPhone,
       IFNULL(p.notes, '') AS notes,
       COALESCE(NULLIF(TRIM(p.payment_method), ''), 'legacy') AS method,
       CASE
           WHEN lower(trim(COALESCE(p.status, ''))) IN ('void', 'voided') THEN 'void'
           WHEN p.due_paisa > 0 AND p.paid_paisa > 0 THEN 'partial'
           WHEN p.due_paisa > 0 THEN 'unpaid'
           WHEN p.advance_paisa > 0 THEN 'advance'
           ELSE 'paid'
       END AS status,
       p.subtotal_paisa AS subtotalPaisa, p.discount_paisa AS discountPaisa,
       p.total_paisa AS totalPaisa, p.paid_paisa AS paidPaisa,
       p.due_paisa AS duePaisa, p.advance_paisa AS advancePaisa,
       (SELECT COUNT(1) FROM purchase_items i WHERE i.purchase_id = p.id) AS items
FROM purchases p
LEFT JOIN suppliers s ON s.id = p.supplier_id
WHERE p.id = @id;", new { id = purchaseId });

            if (header is null)
            {
                return ServiceResult<PurchaseHistoryDetail>.Fail("That purchase bill is not in this shop's database.");
            }
            if (!canSeeCost) Mask(header);

            var detail = new PurchaseHistoryDetail { Purchase = header };
            detail.Lines.AddRange(_db.Query<PurchaseHistoryLine>(connection, @"
SELECT i.id AS id, pr.name AS productName, i.qty_entered AS qtyEntered,
       i.unit AS unit, i.qty_base AS qtyBase, i.cost_paisa AS costPaisa,
       i.retail_paisa AS retailPaisa, i.line_total_paisa AS lineTotalPaisa,
       i.discount_paisa AS discountPaisa, i.batch_no AS batchNo,
       i.expiry_date AS expiryDate, CASE WHEN b.is_sample = 1 THEN 1 ELSE 0 END AS isSample
FROM purchase_items i
JOIN products pr ON pr.id = i.product_id
LEFT JOIN batches b ON b.id = i.batch_id
WHERE i.purchase_id = @id
ORDER BY i.id;", new { id = purchaseId }));

            detail.Payments.AddRange(_db.Query<PurchaseHistoryPayment>(connection, @"
SELECT p.date AS date, p.method AS method, p.amount_paisa AS amountPaisa,
       IFNULL(p.note, '') AS note
FROM payments p
WHERE p.purchase_id = @id
ORDER BY p.id;", new { id = purchaseId }));

            foreach (var line in detail.Lines)
            {
                line.CostKnown = canSeeCost;
                if (!canSeeCost)
                {
                    line.CostPaisa = line.RetailPaisa = line.LineTotalPaisa = line.DiscountPaisa = 0;
                }
            }
            foreach (var payment in detail.Payments)
            {
                if (!canSeeCost)
                {
                    payment.Date = string.Empty;
                    payment.AmountPaisa = 0;
                    payment.AmountKnown = false;
                    payment.Method = "hidden";
                    payment.Note = string.Empty;
                }
            }
            return ServiceResult<PurchaseHistoryDetail>.Success(detail);
        }
        catch (ValidationException exception)
        {
            return ServiceResult<PurchaseHistoryDetail>.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error($"The purchase bill {purchaseId} could not be opened.", exception);
            return ServiceResult<PurchaseHistoryDetail>.Fail("That purchase bill could not be opened.");
        }
    }

    private static void Mask(PurchaseHistoryRow row)
    {
        row.CostKnown = false;
        row.SubtotalPaisa = row.DiscountPaisa = row.TotalPaisa = 0;
        row.PaidPaisa = row.DuePaisa = row.AdvancePaisa = 0;
        row.Method = "hidden";
        row.Status = "hidden";
    }

    private static DateTime? ParseDate(string? text)
    {
        var clean = (text ?? string.Empty).Trim();
        if (clean.Length == 0) return null;
        return DateTime.TryParseExact(clean, "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var date) ? date : null;
    }
}
