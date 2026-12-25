using System.Globalization;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Core.Services;

/// <summary>
/// The sales history (F-52, Spec 12.3): find any bill, open it, and print it again.
///
/// Why a shop needs this and the counter does not: the counter only knows the cart in front of it. A
/// customer comes back for a copy, the accountant asks for last month, and a return has to be checked
/// against the bill it came from - and every one of those ends in paper. So the reprint is built by the
/// same <see cref="ReceiptService"/> that printed the original, from the stored rows, which is why a
/// reprint next month still says what the customer took home that day.
///
/// Why a reprint is written into the black box: a second copy of a bill is the easiest paper in the shop
/// to misuse. Recording who printed it, when, and how much it was for turns a quiet copy into a line the
/// owner can find (Spec 12.1.2).
/// </summary>
public sealed class SaleHistoryService
{
    /// <summary>The list stops here and says so; a shop that has more bills in range must narrow the dates.</summary>
    public const int MaxRows = 500;

    /// <summary>No dates typed means "the last 30 days" - the range the owner almost always wants.</summary>
    public const int DefaultDays = 30;

    private readonly Database _db;
    private readonly ReceiptService _receipts;
    private readonly ReturnReceiptService _returnReceipts;
    private readonly AuditService _audit;
    private readonly PermissionService _permissions;
    private readonly LogService _log;

    public SaleHistoryService(
        Database db,
        ReceiptService receipts,
        ReturnReceiptService returnReceipts,
        AuditService audit,
        PermissionService permissions,
        LogService log)
    {
        _db = db;
        _receipts = receipts;
        _returnReceipts = returnReceipts;
        _audit = audit;
        _permissions = permissions;
        _log = log;
    }

    /// <summary>Looking at the shop's bills is a sales-counter right, not an owner-only one (Spec 12.3.3).</summary>
    public bool CanLook(User? user) => CheckReadAccess(user).Ok;

    public ServiceResult CheckReadAccess(User? user)
    {
        try
        {
            _db.Read(connection => { RequireReader(connection, user); return true; });
            return ServiceResult.Success();
        }
        catch (ValidationException exception) { return ServiceResult.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("Sales history access could not be checked.", exception);
            return ServiceResult.Fail("Current sales history access could not be checked. Refresh or sign in again.");
        }
    }

    private User RequireReader(Microsoft.Data.Sqlite.SqliteConnection connection, User? user) =>
        SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Sales);

    /// <summary>
    /// The bills in the range, newest first. A bad date is a refusal with a reason, never a silent "no
    /// bills" - the owner would think the shop had no sales that day.
    /// </summary>
    public ServiceResult<SaleHistoryPage> Search(User? user, SaleHistoryFilter? filter)
    {
        if (!CanLook(user))
        {
            return ServiceResult<SaleHistoryPage>.Fail(
                "Only a person who may look at the sales can open the bill history.");
        }

        var want = filter ?? new SaleHistoryFilter();
        var page = new SaleHistoryPage();

        var to = ParseDate(want.To) ?? DateTime.Today;
        var from = ParseDate(want.From) ?? to.AddDays(-DefaultDays);

        if (ParseDate(want.To) is null && (want.To ?? string.Empty).Trim().Length > 0)
        {
            page.FilterProblem = "The second date is not a date (write it as 2026-10-26).";
            return ServiceResult<SaleHistoryPage>.Success(page);
        }

        if (ParseDate(want.From) is null && (want.From ?? string.Empty).Trim().Length > 0)
        {
            page.FilterProblem = "The first date is not a date (write it as 2026-10-26).";
            return ServiceResult<SaleHistoryPage>.Success(page);
        }

        if (from > to)
        {
            page.FilterProblem = "The first date is after the second - swap them.";
            return ServiceResult<SaleHistoryPage>.Success(page);
        }

        try
        {
            var search = (want.Search ?? string.Empty).Trim();
            var query = search.Length == 0 ? string.Empty : "%" + search + "%";

            using var connection = _db.Open();
            RequireReader(connection, user);

            var rows = _db.Query<SaleHistoryRow>(connection, @"
SELECT s.id AS id, s.code AS code, s.date AS date, s.status AS status,
       s.payment_method AS method, IFNULL(c.name, '') AS customer,
       s.subtotal_paisa AS subtotalPaisa, s.discount_paisa AS discountPaisa,
       s.pre_extra_total_paisa, s.extra_discount_paisa,
       s.tax_paisa AS taxPaisa, s.round_off_paisa AS roundOffPaisa,
       s.total_paisa AS totalPaisa, s.paid_paisa AS paidPaisa, s.due_paisa AS duePaisa,
       (SELECT COUNT(1) FROM sale_items si WHERE si.sale_id = s.id) AS items,
       (SELECT COUNT(1) FROM sale_returns r WHERE r.sale_id = s.id) AS returns,
       CASE WHEN EXISTS (SELECT 1 FROM sale_disputes d WHERE d.sale_id = s.id
                         AND NOT EXISTS (SELECT 1 FROM sale_dispute_resolutions x
                                         WHERE x.dispute_id = d.id AND x.outcome <> 'escalated')) THEN 1 ELSE 0 END AS isDisputed,
       CASE WHEN EXISTS (SELECT 1 FROM sale_disputes d WHERE d.sale_id = s.id) THEN 1 ELSE 0 END AS hasDisputeHistory
FROM sales s
LEFT JOIN customers c ON c.id = s.customer_id
WHERE (@onlyDisputed = 1 OR (date(s.date) >= date(@from) AND date(s.date) <= date(@to)))
  AND (@method = '' OR s.payment_method = @method)
  AND (@status = '' OR s.status = @status)
  AND (@onlyDisputed = 0 OR EXISTS (SELECT 1 FROM sale_disputes d WHERE d.sale_id = s.id
       AND NOT EXISTS (SELECT 1 FROM sale_dispute_resolutions x
                       WHERE x.dispute_id = d.id AND x.outcome <> 'escalated')))
  AND (@query = '' OR upper(s.code) LIKE upper(@query)
       OR upper(IFNULL(c.name, '')) LIKE upper(@query)
       OR IFNULL(c.phone, '') LIKE @query)
ORDER BY s.date DESC, s.id DESC
LIMIT 501;",
                new
                {
                    from = from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    to = to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    method = (want.Method ?? string.Empty).Trim(),
                    status = (want.Status ?? string.Empty).Trim(),
                    onlyDisputed = want.OnlyDisputed ? 1 : 0,
                    query
                });

            page.IsTruncated = rows.Count > MaxRows;

            foreach (var row in rows.Take(MaxRows))
            {
                page.Rows.Add(row);
            }

            return ServiceResult<SaleHistoryPage>.Success(page);
        }
        catch (ValidationException exception) { return ServiceResult<SaleHistoryPage>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The bill history could not be read.", exception);

            return ServiceResult<SaleHistoryPage>.Fail(
                "The bill history could not be read.");
        }
    }

    /// <summary>One bill with its lines, the money that came in, and the returns that hang from it.</summary>
    public ServiceResult<SaleHistoryDetail> Open(User? user, int saleId)
    {
        if (!CanLook(user))
        {
            return ServiceResult<SaleHistoryDetail>.Fail(
                "Only a person who may look at the sales can open a bill.");
        }

        try
        {
            using var connection = _db.Open();
            RequireReader(connection, user);

            var header = _db.QuerySingle<SaleHistoryRow>(connection, @"
SELECT s.id AS id, s.code AS code, s.date AS date, s.status AS status,
       s.payment_method AS method, IFNULL(c.name, '') AS customer,
       s.subtotal_paisa AS subtotalPaisa, s.discount_paisa AS discountPaisa,
       s.pre_extra_total_paisa, s.extra_discount_paisa,
       s.tax_paisa AS taxPaisa, s.round_off_paisa AS roundOffPaisa,
       s.total_paisa AS totalPaisa, s.paid_paisa AS paidPaisa, s.due_paisa AS duePaisa,
       (SELECT COUNT(1) FROM sale_items si WHERE si.sale_id = s.id) AS items,
       (SELECT COUNT(1) FROM sale_returns r WHERE r.sale_id = s.id) AS returns,
       CASE WHEN EXISTS (SELECT 1 FROM sale_disputes d WHERE d.sale_id = s.id
                         AND NOT EXISTS (SELECT 1 FROM sale_dispute_resolutions x
                                         WHERE x.dispute_id = d.id AND x.outcome <> 'escalated')) THEN 1 ELSE 0 END AS isDisputed,
       CASE WHEN EXISTS (SELECT 1 FROM sale_disputes d WHERE d.sale_id = s.id) THEN 1 ELSE 0 END AS hasDisputeHistory
FROM sales s
LEFT JOIN customers c ON c.id = s.customer_id
WHERE s.id = @id;", new { id = saleId });

            if (header is null)
            {
                return ServiceResult<SaleHistoryDetail>.Fail("That bill is not in this shop's database.");
            }

            var detail = new SaleHistoryDetail { Sale = header };

            detail.Lines.AddRange(_db.Query<SaleHistoryLine>(connection, @"
SELECT si.id AS id, IFNULL(si.name_snapshot, '') AS name,
       si.qty_entered AS qtyEntered, IFNULL(si.unit_sold, 'base') AS unitSold,
       si.qty_base AS qtyBase, si.unit_price_paisa AS unitPricePaisa,
       si.discount_paisa AS discountPaisa, si.line_total_paisa AS lineTotalPaisa
FROM sale_items si
WHERE si.sale_id = @id
ORDER BY si.id;", new { id = saleId }));

            detail.Payments.AddRange(_db.Query<SaleHistoryPayment>(connection, @"
SELECT p.date AS date, p.method AS method, p.amount_paisa AS amountPaisa,
       IFNULL(p.note, '') AS note
FROM payments p
WHERE p.sale_id = @id
ORDER BY p.id;", new { id = saleId }));

            detail.Returns.AddRange(_db.Query<SaleHistoryReturn>(connection, @"
SELECT IFNULL(r.code, '') AS code, r.date AS date, r.refund_paisa AS refundPaisa,
       r.cash_refund_paisa AS cashPaisa, r.credit_reduced_paisa AS creditPaisa,
       IFNULL(r.online_refund_paisa, 0) AS onlinePaisa,
       CASE WHEN LOWER(IFNULL(r.refund_method, '')) = 'split'
            THEN IFNULL(r.product_refund_paisa, 0) ELSE 0 END AS goodsPaisa,
       r.qty_entered AS qtyEntered, IFNULL(r.unit_sold, 'base') AS unitSold,
       r.restock AS restock
FROM sale_returns r
WHERE r.sale_id = @id
ORDER BY r.id;", new { id = saleId }));

            return ServiceResult<SaleHistoryDetail>.Success(detail);
        }
        catch (ValidationException exception) { return ServiceResult<SaleHistoryDetail>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error($"The bill {saleId} could not be opened.", exception);

            return ServiceResult<SaleHistoryDetail>.Fail(
                "That bill could not be opened.");
        }
    }

    /// <summary>The paper for a bill that was printed once already: the same builder, the same numbers.</summary>
    public ServiceResult<ReceiptDocument> BuildReceipt(User? user, int saleId)
    {
        if (!CanLook(user))
        {
            return ServiceResult<ReceiptDocument>.Fail(
                "Only a person who may look at the sales can print a bill again.");
        }

        return _receipts.Build(saleId, user, ReceiptReadPurpose.History);
    }

    /// <summary>The paper for a return, found from its number on the bill page (Spec 14.3.2).</summary>
    public ServiceResult<ReceiptDocument> BuildReturnReceipt(User? user, string? code)
    {
        if (!CanLook(user))
        {
            return ServiceResult<ReceiptDocument>.Fail(
                "Only a person who may look at the sales can print a return receipt again.");
        }

        return _returnReceipts.Build(code, user, ReceiptReadPurpose.History);
    }

    /// <summary>
    /// Portion 11: one bulk job for several picked bills. Every bill must build, or none does:
    /// a missing bill names itself and nothing is prepared, so a bulk print can never silently
    /// drop a page. The summary lists code, date and total for the a4_list format.
    /// </summary>
    public ServiceResult<BulkPrintJob> BuildBulkBills(User? user, IReadOnlyList<int> ids)
    {
        if (!CanLook(user))
        {
            return ServiceResult<BulkPrintJob>.Fail(
                "Only a person who may look at the sales can print bills.");
        }

        var clean = ids.Where(id => id > 0).Distinct().OrderBy(id => id).ToList();
        if (clean.Count == 0)
        {
            return ServiceResult<BulkPrintJob>.Fail("Pick at least one bill first.");
        }

        try
        {
            using var receiptConnection = _db.Open();
            RequireReader(receiptConnection, user);
            var documents = new List<ReceiptDocument>();
            foreach (var id in clean)
            {
                RequireReader(receiptConnection, user);
                var built = _receipts.Build(id, user, ReceiptReadPurpose.History);
                if (!built.Ok || built.Value is null)
                {
                    return ServiceResult<BulkPrintJob>.Fail(
                        "Bill " + id + " could not be prepared; nothing was printed.");
                }

                documents.Add(built.Value);
            }

            using var connection = _db.Open();
            RequireReader(connection, user);
            var rows = new List<BulkBillRow>();
            foreach (var id in clean)
            {
                var row = _db.QuerySingle<BulkBillRow>(connection,
                    "SELECT code AS Code, date AS Date, total_paisa AS TotalPaisa FROM sales WHERE id = @id;",
                    new { id });
                if (row is null) throw new ValidationException("A selected bill changed. Refresh; no bulk job was prepared.");
                rows.Add(row);
            }

            var width = _receipts.PaperWidth;
            var summary = new ReceiptDocument
            {
                Title = "Bills (" + rows.Count + ")",
                Width = width,
                AutoCut = _receipts.AutoCut,
                Copies = 1
            };
            summary.Lines.Add(new ReceiptLine(ReceiptService.Fit("BILLS (" + rows.Count + ")", width), ReceiptAlign.Center, bold: true));
            summary.Lines.Add(ReceiptLine.Sep(width));
            foreach (var row in rows)
            {
                var date = (row.Date ?? string.Empty).Length >= 10 ? row.Date![..10] : (row.Date ?? string.Empty);
                summary.Lines.Add(new ReceiptLine(
                    ReceiptService.TwoColumns(row.Code + " " + date, Money.Format(row.TotalPaisa), width)));
            }

            summary.Lines.Add(ReceiptLine.Sep(width));
            summary.Lines.Add(new ReceiptLine(
                ReceiptService.TwoColumns("TOTAL", Money.Format(rows.Sum(row => row.TotalPaisa)), width),
                ReceiptAlign.Left, bold: true));

            RequireReader(connection, user);
            return ServiceResult<BulkPrintJob>.Success(new BulkPrintJob
            {
                Title = "Bills (" + rows.Count + ")",
                Documents = documents,
                Summary = summary
            });
        }
        catch (ValidationException exception) { return ServiceResult<BulkPrintJob>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The bulk bills could not be prepared.", exception);
            return ServiceResult<BulkPrintJob>.Fail("The bulk bills could not be prepared.");
        }
    }

    private sealed class BulkBillRow
    {
        public string Code { get; set; } = string.Empty;

        public string? Date { get; set; }

        public long TotalPaisa { get; set; }
    }

    /// <summary>
    /// Called after the print really happened. The bill is named in the black box with its total, so a
    /// copy that appears in a customer's hand can always be traced to the minute it was printed.
    /// </summary>
    public ServiceResult RecordReprint(User? user, int saleId)
    {
        try
        {
            return _db.Tx(connection =>
            {
                var reader = RequireReader(connection, user);
                var row = _db.QuerySingle<SaleHistoryRow>(connection, @"
SELECT code AS code, date AS date, created_at AS createdAt, total_paisa AS totalPaisa
FROM sales WHERE id = @id;", new { id = saleId })
                    ?? throw new ValidationException("That bill is not in this shop's database.");
                var bothTimes = !string.IsNullOrWhiteSpace(row.CreatedAt)
                    && !string.Equals(row.Date, row.CreatedAt, StringComparison.Ordinal)
                    ? " First stamped " + row.CreatedAt + ", corrected to " + row.Date + "." : string.Empty;
                _audit.Record(connection, reader, Modules.Sales, "sale_reprint",
                    details: "Printed the bill " + row.Code + " again (" + Money.Format(row.TotalPaisa) + ")." + bothTimes);
                return ServiceResult.Success();
            });
        }
        catch (ValidationException exception) { return ServiceResult.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error($"The reprint of the bill {saleId} could not be recorded.", exception);
            return ServiceResult.Fail("The reprint could not be recorded in the black box.");
        }
    }

    /// <summary>Records the actual return copy, after print; a missing return is not a reprint.</summary>
    public ServiceResult RecordReturnReprint(User? user, string? code)
    {
        var clean = (code ?? string.Empty).Trim();
        if (clean.Length == 0) return ServiceResult.Fail("There is no return number to record.");
        try
        {
            return _db.Tx(connection =>
            {
                var reader = RequireReader(connection, user);
                var exists = Convert.ToInt64(_db.Scalar(connection,
                    "SELECT COUNT(1) FROM sale_returns WHERE upper(code) = upper(@code);", new { code = clean }) ?? 0L);
                if (exists == 0) throw new ValidationException("That return is not in this shop's database.");
                _audit.Record(connection, reader, Modules.Sales, "return_reprint",
                    details: "Printed the return receipt " + clean + " again.");
                return ServiceResult.Success();
            });
        }
        catch (ValidationException exception) { return ServiceResult.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error($"The reprint of the return {clean} could not be recorded.", exception);
            return ServiceResult.Fail("The reprint could not be recorded in the black box.");
        }
    }

    /// <summary>yyyy-MM-dd exactly; anything else is null, and the caller turns that into a sentence.</summary>
    private static DateTime? ParseDate(string? text)
    {
        var clean = (text ?? string.Empty).Trim();

        if (clean.Length == 0)
        {
            return null;
        }

        return DateTime.TryParseExact(clean, "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var date)
            ? date
            : null;
    }
}
