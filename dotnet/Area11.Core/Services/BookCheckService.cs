using System.Globalization;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;

namespace Area11.Core.Services;

/// <summary>
/// "Do the books add up?" (F-54) - the check that reads the shop's own rows and compares every
/// number a document *claims* with the rows that were written underneath it.
///
/// Why this exists: the owner's standing order is that **no error may remain, because it is money**.
/// A pharmacy's books can go wrong in exactly one way that a screen cannot show - a total that no
/// longer matches its lines - and every one of those faults is silent: WPF draws the number, the
/// report sums the number, and the receipt was printed from the number. Nobody notices until the
/// drawer and the report disagree at the end of the month.
///
/// **What this service is not:** it is not a repair. It never writes a row, never recalculates, and
/// never "fixes" a total - a program that silently corrects money is worse than one that says
/// nothing. It reads, it compares, and it names the document. The rules are the ones this program
/// itself guarantees by construction (`SaleService.Compute` spreads the tax, the round-off and the
/// points over the lines so their sum IS the total; `PurchaseService` writes the header from the
/// sum of its lines), so a finding here means one of two things: a row was written by something
/// other than this program (an old import, a hand-edited file), or a genuine bug reached the
/// database - which is exactly what the owner wants to hear about the same day, not at month end.
///
/// **Why each rule is exact and not an estimate:** a check that cries wolf is worse than no check,
/// so no rule compares two definitions that merely usually agree. Each one is an identity the
/// program guarantees: lines + line discounts → subtotal, header → total,
/// paid + due − advance → total, money rows → paid, khata ≥ 0. Anything the program deliberately leaves open (a supplier's credit note may stand in
/// the shop's favour, a shelf may go minus and warn) is **not** a rule here.
/// </summary>
public sealed class BookCheckService
{
    /// <summary>How many findings one rule shows before it says "and more".</summary>
    private const int MaxFindings = 200;

    private readonly Database _db;
    private readonly PermissionService _permissions;
    private readonly LogService _log;
    private readonly SettingsService _settings;

    public BookCheckService(Database db, PermissionService permissions, LogService log, SettingsService settings)
    {
        _db = db;
        _permissions = permissions;
        _log = log;
        _settings = settings;
    }

    /// <summary>
    /// May this person open the page? The menu asks this, and <see cref="Run"/> asks the same
    /// question - one rule, so a menu row can never point at a page that refuses to open.
    ///
    /// It is the reports/black-box permission, not the till: a cashier has no business reading the
    /// arithmetic of the whole shop.
    /// </summary>
    public bool CanRun(User? user) =>
        _permissions.Can(user, Modules.Reports) || _permissions.Can(user, Modules.Audit);

    /// <summary>Fresh CSV, not the old screen report. Raw reconciliation amounts need both grants.</summary>
    public ServiceResult<string> BuildCsv(User? user)
    {
        try
        {
            using var connection = _db.Open();
            BulkDataAccess.Require(_db, connection, _permissions, _settings, user, mixed: true);
            SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Reports, Modules.Audit);
            var report = Run(user);
            return report.Ok && report.Value is not null ? ServiceResult<string>.Success(report.Value.ToCsv())
                : ServiceResult<string>.Fail(report.Error ?? "The books CSV could not be prepared.");
        }
        catch (Exception) { return ServiceResult<string>.Fail("Current bulk, books and both financial permissions with main ON are required."); }
    }

    /// <summary>
    /// Runs every rule once, in the order a shopkeeper would ask them: bills first (that is where
    /// the money comes in), then purchases (where it goes out), then the khata (who owes), then the
    /// money rows themselves.
    /// </summary>
    public ServiceResult<BookCheckReport> Run(User? user)
    {
        if (!CanRun(user))
        {
            return ServiceResult<BookCheckReport>.Fail(
                "You do not have permission to check the books (Reports or Black box).");
        }

        try
        {
            using var connection = _db.Open();

            var rules = new List<BookCheckRule>
            {
                BillLines(connection),
                BillHeader(connection),
                BillPaidAndDue(connection),
                BillMoneyRows(connection),
                BillImpossibleMoney(connection),
                PurchaseLines(connection),
                PurchaseHeader(connection),
                PurchasePaidAndDue(connection),
                PurchaseMoneyRows(connection),
                KhataNotNegative(connection),
                MoneyRowsBelong(connection),
                OnlineMirrorMatches(connection),
                OnlineRefundsAreHonest(connection),
                OnlineIdsAreUsedOnce(connection)
            };

            var report = new BookCheckReport
            {
                RanAt = TimeSource.Now,
                DatabaseFile = AppPaths.DatabaseFile,
                Rules = rules
            };

            _log.Info("Books check: " + rules.Count + " rule(s), " + report.Problems + " fault(s).");

            return ServiceResult<BookCheckReport>.Success(report);
        }
        catch (Exception exception)
        {
            _log.Error("Books check failed: " + exception.Message);

            return ServiceResult<BookCheckReport>.Fail(
                "The check could not read the database: " + exception.Message);
        }
    }

    // -----------------------------------------------------------------------
    // The rules. One method per rule, each with the sentence that explains it.
    // -----------------------------------------------------------------------

    /// <summary>Rule 1: the lines of a bill add up to the bill's total.</summary>
    private BookCheckRule BillLines(SqliteConnection connection)
    {
        var checkedRows = Convert.ToInt32(_db.Scalar(connection,
            "SELECT COUNT(1) FROM sales WHERE status IN ('paid','partial','credit');") ?? 0);

        var findings = ToFindings(_db.Query<CheckRow>(connection, @"
SELECT s.code AS Code, s.total_paisa AS ExpectedPaisa,
       IFNULL(SUM(si.line_total_paisa), 0) - s.extra_discount_paisa AS FoundPaisa
FROM sales s
LEFT JOIN sale_items si ON si.sale_id = s.id
WHERE s.status IN ('paid','partial','credit')
GROUP BY s.id, s.code, s.total_paisa
HAVING IFNULL(SUM(si.line_total_paisa), 0) - s.extra_discount_paisa <> s.total_paisa
ORDER BY s.id
LIMIT 201;"));

        return Rule("A bill's lines add up to the bill",
            "Every bill is the sum of its unchanged lines less sale-level Extra Discount; receipt, report and drawer read this final total.",
            checkedRows, findings);
    }

    /// <summary>Rule 2: the bill's own header adds up (subtotal, discount, tax, round-off, points).</summary>
    private BookCheckRule BillHeader(SqliteConnection connection)
    {
        var checkedRows = Convert.ToInt32(_db.Scalar(connection,
            "SELECT COUNT(1) FROM sales WHERE status IN ('paid','partial','credit');") ?? 0);

        // Loyalty points spent at the counter are a NEGATIVE payment row (`loyalty`), and the total
        // was reduced by them before the lines were spread. So they belong on the left of the sum.
        var findings = ToFindings(_db.Query<CheckRow>(connection, @"
SELECT s.code AS Code, s.total_paisa AS ExpectedPaisa,
       (s.subtotal_paisa - s.discount_paisa + s.tax_paisa + s.round_off_paisa - s.extra_discount_paisa
        + IFNULL((SELECT SUM(p.amount_paisa) FROM payments p
                  WHERE p.sale_id = s.id AND p.method = 'loyalty'), 0)) AS FoundPaisa
FROM sales s
WHERE s.status IN ('paid','partial','credit')
  AND s.total_paisa <> (s.subtotal_paisa - s.discount_paisa + s.tax_paisa + s.round_off_paisa - s.extra_discount_paisa
        + IFNULL((SELECT SUM(p.amount_paisa) FROM payments p
                  WHERE p.sale_id = s.id AND p.method = 'loyalty'), 0))
ORDER BY s.id
LIMIT 201;"));

        return Rule("A bill's header adds up",
            "Subtotal minus discount plus tax plus round-off, less points and separate Extra Discount, is the printed total.",
            checkedRows, findings);
    }

    /// <summary>Rule 3: what was paid plus what is owed equals the bill.</summary>
    private BookCheckRule BillPaidAndDue(SqliteConnection connection)
    {
        var checkedRows = Convert.ToInt32(_db.Scalar(connection,
            "SELECT COUNT(1) FROM sales WHERE status IN ('paid','partial','credit');") ?? 0);

        var findings = ToFindings(_db.Query<CheckRow>(connection, @"
SELECT s.code AS Code, s.total_paisa AS ExpectedPaisa,
       (s.paid_paisa + s.due_paisa) AS FoundPaisa
FROM sales s
WHERE s.status IN ('paid','partial','credit')
  AND s.paid_paisa + s.due_paisa <> s.total_paisa
ORDER BY s.id
LIMIT 201;"));

        return Rule("Every bill is either paid or owed",
            "Paid plus khata is the total; a rupee that is neither was paid nor added to a customer's debt is lost.",
            checkedRows, findings);
    }

    /// <summary>Rule 4: the money rows of a bill add up to the bill's "paid" figure.</summary>
    private BookCheckRule BillMoneyRows(SqliteConnection connection)
    {
        var checkedRows = Convert.ToInt32(_db.Scalar(connection,
            "SELECT COUNT(1) FROM sales WHERE status IN ('paid','partial','credit');") ?? 0);

        // The loyalty row is the only money row that is not cash in the drawer - points are a
        // discount, not a payment - so it is excluded here and counted by rule 2 instead.
        var findings = ToFindings(_db.Query<CheckRow>(connection, @"
SELECT s.code AS Code, s.paid_paisa AS ExpectedPaisa,
       IFNULL((SELECT SUM(p.amount_paisa) FROM payments p
               WHERE p.sale_id = s.id AND p.method <> 'loyalty'), 0) AS FoundPaisa
FROM sales s
WHERE s.status IN ('paid','partial','credit')
  AND s.paid_paisa <> IFNULL((SELECT SUM(p.amount_paisa) FROM payments p
                              WHERE p.sale_id = s.id AND p.method <> 'loyalty'), 0)
ORDER BY s.id
LIMIT 201;"));

        return Rule("A bill's money rows match what it says was paid",
            "Cash, online and card rows are the drawer's evidence; if they differ from the bill, one of the two is wrong.",
            checkedRows, findings);
    }

    /// <summary>Rule 5: no bill carries impossible money.</summary>
    private BookCheckRule BillImpossibleMoney(SqliteConnection connection)
    {
        var checkedRows = Convert.ToInt32(_db.Scalar(connection,
            "SELECT COUNT(1) FROM sales WHERE status IN ('paid','partial','credit');") ?? 0);

        var findings = ToFindings(_db.Query<CheckRow>(connection, @"
SELECT s.code AS Code,
       CASE WHEN s.pre_extra_total_paisa IS NOT NULL
                  AND s.pre_extra_total_paisa - s.extra_discount_paisa <> s.total_paisa
            THEN s.total_paisa ELSE 0 END AS ExpectedPaisa,
       CASE WHEN s.pre_extra_total_paisa IS NOT NULL
                  AND s.pre_extra_total_paisa - s.extra_discount_paisa <> s.total_paisa
            THEN s.pre_extra_total_paisa - s.extra_discount_paisa
            ELSE s.total_paisa END AS FoundPaisa
FROM sales s
WHERE s.status IN ('paid','partial','credit')
  AND (s.total_paisa < 0 OR s.paid_paisa < 0 OR s.due_paisa < 0
       OR s.subtotal_paisa < 0 OR s.discount_paisa < 0
       OR s.discount_paisa > s.subtotal_paisa
       OR s.extra_discount_paisa < 0
       OR (s.pre_extra_total_paisa IS NOT NULL AND s.pre_extra_total_paisa - s.extra_discount_paisa <> s.total_paisa))
ORDER BY s.id
LIMIT 201;"));

        return Rule("No bill carries impossible money",
            "A negative amount, an invalid discount, or an inconsistent original/Extra/final snapshot needs review.",
            checkedRows, findings);
    }

    /// <summary>Rule 6: net purchase lines plus their allocated discounts add up to the subtotal.</summary>
    private BookCheckRule PurchaseLines(SqliteConnection connection)
    {
        var checkedRows = Convert.ToInt32(_db.Scalar(connection,
            "SELECT COUNT(1) FROM purchases;") ?? 0);

        // Compared with the SUBTOTAL, not the total: an old database may carry a supplier discount
        // between the two, and a rule that calls a legitimate discount a fault would cry wolf on the
        // first shop that opens a file written by the original program.
        var findings = ToFindings(_db.Query<CheckRow>(connection, @"
SELECT p.code AS Code, p.subtotal_paisa AS ExpectedPaisa,
       IFNULL(SUM(pi.line_total_paisa + IFNULL(pi.discount_paisa, 0)), 0) AS FoundPaisa
FROM purchases p
LEFT JOIN purchase_items pi ON pi.purchase_id = p.id
GROUP BY p.id, p.code, p.subtotal_paisa
HAVING IFNULL(SUM(pi.line_total_paisa + IFNULL(pi.discount_paisa, 0)), 0) <> p.subtotal_paisa
ORDER BY p.id
LIMIT 201;"));

        return Rule("A purchase's lines add up to its subtotal",
            "A supplier bill is the cost of the stock that entered; the payable and every cost report come from it.",
            checkedRows, findings);
    }

    /// <summary>Rule 7: a purchase's total is its subtotal less the supplier's discount.</summary>
    private BookCheckRule PurchaseHeader(SqliteConnection connection)
    {
        var checkedRows = Convert.ToInt32(_db.Scalar(connection,
            "SELECT COUNT(1) FROM purchases;") ?? 0);

        var findings = ToFindings(_db.Query<CheckRow>(connection, @"
SELECT p.code AS Code, (p.subtotal_paisa - p.discount_paisa) AS ExpectedPaisa,
       p.total_paisa AS FoundPaisa
FROM purchases p
WHERE p.total_paisa <> p.subtotal_paisa - p.discount_paisa
   OR p.subtotal_paisa < 0 OR p.discount_paisa < 0 OR p.discount_paisa > p.subtotal_paisa
ORDER BY p.id
LIMIT 201;"));

        return Rule("A purchase's header adds up",
            "Subtotal minus the supplier's discount is what the shop owes for that delivery.",
            checkedRows, findings);
    }

    /// <summary>Rule 8: paid, due and advance reconcile to the purchase total.</summary>
    private BookCheckRule PurchasePaidAndDue(SqliteConnection connection)
    {
        var checkedRows = Convert.ToInt32(_db.Scalar(connection,
            "SELECT COUNT(1) FROM purchases;") ?? 0);

        var findings = ToFindings(_db.Query<CheckRow>(connection, @"
SELECT p.code AS Code, p.total_paisa AS ExpectedPaisa,
       (p.paid_paisa + p.due_paisa - p.advance_paisa) AS FoundPaisa
FROM purchases p
WHERE p.paid_paisa + p.due_paisa - p.advance_paisa <> p.total_paisa
   OR p.paid_paisa < 0 OR p.due_paisa < 0 OR p.advance_paisa < 0
   OR p.advance_paisa <> CASE WHEN p.paid_paisa > p.total_paisa
                              THEN p.paid_paisa - p.total_paisa ELSE 0 END
ORDER BY p.id
LIMIT 201;"));

        return Rule("A purchase is either paid or owed to the supplier",
            "Paid plus due minus advance is the supplier bill; any excess payment remains a visible supplier advance.",
            checkedRows, findings);
    }

    /// <summary>Rule 9: the money rows of a purchase add up to what the purchase says was paid.</summary>
    private BookCheckRule PurchaseMoneyRows(SqliteConnection connection)
    {
        var checkedRows = Convert.ToInt32(_db.Scalar(connection,
            "SELECT COUNT(1) FROM purchases;") ?? 0);

        var findings = ToFindings(_db.Query<CheckRow>(connection, @"
SELECT p.code AS Code, p.paid_paisa AS ExpectedPaisa,
       IFNULL((SELECT SUM(pm.amount_paisa) FROM payments pm
               WHERE pm.purchase_id = p.id), 0) AS FoundPaisa
FROM purchases p
WHERE p.paid_paisa <> IFNULL((SELECT SUM(pm.amount_paisa) FROM payments pm
                              WHERE pm.purchase_id = p.id), 0)
ORDER BY p.id
LIMIT 201;"));

        return Rule("A purchase's money rows match what it says was paid",
            "The cash paid to a supplier at delivery is one row; the supplier's ledger and the drawer both read it.",
            checkedRows, findings);
    }

    /// <summary>Rule 10: no customer's khata is below zero.</summary>
    private BookCheckRule KhataNotNegative(SqliteConnection connection)
    {
        var checkedRows = Convert.ToInt32(_db.Scalar(connection,
            "SELECT COUNT(1) FROM customers WHERE active = 1;") ?? 0);

        // A negative balance is only impossible from a standing start at zero: an imported customer
        // whose opening khata was already a credit (a negative opening) legitimately stays in the
        // shop's favour, and calling that a fault would blame the shop for its own import.
        var findings = ToFindings(_db.Query<CheckRow>(connection, @"
SELECT c.name AS Code, 0 AS ExpectedPaisa, c.balance_paisa AS FoundPaisa
FROM customers c
WHERE c.active = 1 AND c.balance_paisa < 0 AND IFNULL(c.opening_balance_paisa, 0) >= 0
ORDER BY c.id
LIMIT 201;"));

        return Rule("No customer is owed money by themselves",
            "A khata that started at zero can never go below it: every collection refuses to take more than is owed, so a minus is a row written from outside.",
            checkedRows, findings);
    }

    /// <summary>Rule 11: every money row belongs to a bill, purchase, customer, supplier or no-bill return.</summary>
    private BookCheckRule MoneyRowsBelong(SqliteConnection connection)
    {
        var checkedRows = Convert.ToInt32(_db.Scalar(connection,
            "SELECT COUNT(1) FROM payments;") ?? 0);

        var findings = ToFindings(_db.Query<CheckRow>(connection, @"
SELECT ('PAY-' || p.id) AS Code, 0 AS ExpectedPaisa, p.amount_paisa AS FoundPaisa
FROM payments p
WHERE IFNULL(p.sale_id, 0) = 0
  AND IFNULL(p.purchase_id, 0) = 0
  AND IFNULL(p.customer_id, 0) = 0
  AND IFNULL(p.supplier_id, 0) = 0
  AND IFNULL(p.provisional_return_id, 0) = 0
ORDER BY p.id
LIMIT 201;"));

        return Rule("Every rupee received belongs to someone",
            "A money row with no bill, purchase, customer, supplier or no-bill return is money that no page can explain.",
            checkedRows, findings);
    }

    /// <summary>
    /// Rule 12 (Part 2): every online rupee on a bill has its line in the online book, and every
    /// online line that mirrors a bill has its rupee in `payments`.
    ///
    /// Why this is exact rather than an estimate: the program writes both rows in one transaction
    /// through one method, so this pair is an identity, not a habit. A finding here means a row
    /// came from outside the till - which is precisely what the owner wants named. Older rows
    /// (before the online book existed) have no tag and are deliberately not compared: their
    /// `payments` rows are the only record there is, and calling them faults would be a lie.
    /// </summary>
    private BookCheckRule OnlineMirrorMatches(SqliteConnection connection)
    {
        var checkedRows = Convert.ToInt32(_db.Scalar(connection, @"
SELECT COUNT(1) FROM payments p
WHERE p.online_entry_id IS NOT NULL
   OR p.method = 'online';") ?? 0);

        // One side of the identity: a bill's online payment row must point at a line of the book,
        // and that line must carry the same amount in the same direction.
        var findings = ToFindings(_db.Query<CheckRow>(connection, @"
SELECT ('PAY-' || p.id) AS Code, p.amount_paisa AS ExpectedPaisa, IFNULL(e.amount_paisa, 0) AS FoundPaisa
FROM payments p
LEFT JOIN online_entries e ON e.id = p.online_entry_id
WHERE p.method = 'online'
  AND p.online_entry_id IS NOT NULL
  AND (e.id IS NULL OR e.amount_paisa <> p.amount_paisa OR e.direction <> 'in')
ORDER BY p.id
LIMIT 201;"));

        // The other side: a book line that names a bill must have the mirror that bill counts.
        // `opening` and wallet-only moves name no bill, so they are outside this comparison by
        // construction, not by exception.
        findings.AddRange(ToFindings(_db.Query<CheckRow>(connection, @"
SELECT ('ONL-' || e.id) AS Code, e.amount_paisa AS ExpectedPaisa, IFNULL(SUM(p.amount_paisa), 0) AS FoundPaisa
FROM online_entries e
LEFT JOIN payments p ON p.online_entry_id = e.id
WHERE e.direction = 'in' AND e.sale_id IS NOT NULL
GROUP BY e.id
HAVING IFNULL(SUM(p.amount_paisa), 0) <> e.amount_paisa
ORDER BY e.id
LIMIT 201;")));

        return Rule("An online payment is in the book and on the bill",
            "Both rows are written in one transaction by one method, so they are the same rupee seen twice. "
            + "A pair that disagrees was written from outside the till - the bill says one thing and the online balance another.",
            checkedRows, findings);
    }

    /// <summary>
    /// Rule 13 (Part 4): an online refund says what it says, and the money leaves exactly once.
    ///
    /// Three identities, all guaranteed by construction, so a finding here means a row written from
    /// outside the till:
    ///   * a return's parts (cash + khata + online + split goods) never disagree with its value;
    ///   * a return marked online holds a real wallet amount, and one marked cash/goods holds none;
    ///   * the money has left the wallet AT MOST once - never twice for one return code.
    ///
    /// What it deliberately does NOT say: that every online refund has already been paid out. An
    /// unpaid refund is not a fault - it is the owner's own rule ("the money is not refunded until it
    /// has really left"), and calling it a fault would push a cashier to pretend he had paid.
    /// </summary>
    private BookCheckRule OnlineRefundsAreHonest(SqliteConnection connection)
    {
        var checkedRows = Convert.ToInt32(_db.Scalar(connection, @"
SELECT COUNT(1) FROM sale_returns
WHERE IFNULL(online_refund_paisa, 0) <> 0 OR IFNULL(refund_method, '') <> '';") ?? 0);

        // Cash + khata + online + goods (the last one only for an explicit split) are different
        // descriptions of the same return value. A split must account for the whole value, while
        // legacy direct rows retain their original over-claim check.
        var findings = ToFindings(_db.Query<CheckRow>(connection, @"
WITH parts AS (
    SELECT r.id, r.refund_paisa, LOWER(IFNULL(r.refund_method, '')) AS method,
           (IFNULL(r.cash_refund_paisa, 0) + IFNULL(r.credit_reduced_paisa, 0)
            + IFNULL(r.online_refund_paisa, 0)
            + CASE WHEN LOWER(IFNULL(r.refund_method, '')) = 'split'
                   THEN IFNULL(r.product_refund_paisa, 0) ELSE 0 END) AS found_paisa
    FROM sale_returns r
)
SELECT ('RET-' || id) AS Code, refund_paisa AS ExpectedPaisa, found_paisa AS FoundPaisa
FROM parts
WHERE (method = 'split' AND found_paisa <> refund_paisa)
   OR (method <> 'split' AND found_paisa > refund_paisa)
ORDER BY id
LIMIT 201;"));

        findings.AddRange(ToFindings(_db.Query<CheckRow>(connection, @"
SELECT ('RET-' || r.id) AS Code, r.refund_paisa AS ExpectedPaisa, IFNULL(r.online_refund_paisa, 0) AS FoundPaisa
FROM sale_returns r
WHERE (LOWER(IFNULL(r.refund_method, '')) = 'online' AND IFNULL(r.online_refund_paisa, 0) <= 0)
   OR (LOWER(IFNULL(r.refund_method, '')) IN ('cash', 'product') AND IFNULL(r.online_refund_paisa, 0) <> 0)
ORDER BY r.id
LIMIT 201;")));

        // Count payouts across every item row carrying the same permanent return code. A payout
        // linked to a different line is still a second claim on the same wallet refund.
        findings.AddRange(ToFindings(_db.Query<CheckRow>(connection, @"
SELECT ('RET-' || MIN(r.id)) AS Code, 1 AS ExpectedPaisa, COUNT(o.id) AS FoundPaisa
FROM sale_returns r
JOIN online_entries o ON o.return_id = r.id AND o.direction = 'out'
GROUP BY CASE WHEN TRIM(IFNULL(r.code, '')) = '' THEN 'id:' || r.id
              ELSE 'code:' || UPPER(r.code) END
HAVING COUNT(o.id) > 1
ORDER BY MIN(r.id)
LIMIT 201;")));

        return Rule("An online refund is paid once and says so",
            "The parts of a refund (cash + khata + online + split goods) are the same rupees and can never exceed it; "
            + "an explicit split must account for the whole return. An online refund needs a wallet amount and a cash or goods one must not have any; "
            + "one return's money can leave the wallet only once. An unpaid online refund is not a fault - it is money not yet sent.",
            checkedRows, findings);
    }

    /// <summary>
    /// Rule 14 (Part 4): **one wallet receipt, one bill** - a transaction id may name one arrival only.
    ///
    /// Why this is a rule and not a preference: the owner tightened it himself ("if possible always
    /// once, because one receipt must not run in two bills"). The program now refuses a spent id
    /// inside the same transaction as the write, so a duplicate that reaches the table came from a
    /// hand edit or an old book.
    ///
    /// The past is not rewritten. Rows written before the rule existed carry
    /// `duplicate_at_write = 1` (migration 054) - the program's own note that it could not have
    /// prevented them - and they are reported separately, by count, so the owner can see them
    /// without the red list calling yesterday's honest bill a fault for ever.
    /// </summary>
    private BookCheckRule OnlineIdsAreUsedOnce(SqliteConnection connection)
    {
        var checkedRows = Convert.ToInt32(_db.Scalar(connection, @"
SELECT COUNT(1) FROM online_entries
WHERE IFNULL(txn_ref, '') <> '' AND direction IN ('in', 'opening', 'transfer_in');") ?? 0);

        // By WORD, not by whole text: a row holds what the cashier typed ("600+400" is one receipt
        // for two transfers), so a SQL equality could never see that '400' was already spent. The
        // rows are read here and each id's words are compared in code, exactly as Write() compares
        // them - one rule, one reading, so a bill the till accepted can never be called a fault.
        var used = new Dictionary<string, int>(StringComparer.Ordinal);
        var duplicates = new Dictionary<int, int>();

        foreach (var row in _db.Query<UsedRow>(connection, @"
SELECT o.id AS Id, IFNULL(o.txn_ref, '') AS TxnRef, IFNULL(o.duplicate_at_write, 0) AS Marked
FROM online_entries o
WHERE IFNULL(o.txn_ref, '') <> '' AND o.direction IN ('in', 'opening', 'transfer_in')
ORDER BY o.id;"))
        {
            foreach (var word in OnlineReference.Read(row.TxnRef).DistinctParts)
            {
                if (!used.TryGetValue(word, out var first))
                {
                    used[word] = row.Id;
                    continue;
                }

                // A marked line is history: the id was already held before this rule existed, and
                // migration 054 says so. Only an unmarked later claim is a finding.
                // The id is spent no matter WHO holds it first - including a marked old row.
                if (first != row.Id && row.Marked == 0)
                {
                    duplicates[row.Id] = duplicates.TryGetValue(row.Id, out var count) ? count + 1 : 1;
                }
            }
        }

        var findings = duplicates
            .OrderBy(pair => pair.Key)
            .Select(pair => new BookCheckFinding
            {
                Code = "ONL-" + pair.Key.ToString(CultureInfo.InvariantCulture),
                ExpectedPaisa = 1,
                FoundPaisa = pair.Value
            })
            .ToList();

        // The old, marked repeats: named on the owner's page, never as a fault. A separate sentence
        // keeps "fix this" and "this is history" from looking the same.
        var marked = Convert.ToInt32(_db.Scalar(connection, @"
SELECT COUNT(1) FROM online_entries
WHERE IFNULL(duplicate_at_write, 0) = 1;") ?? 0);

        return new BookCheckRule
        {
            Title = "A wallet receipt is used in one bill",
            Why = "One transfer has one transaction id, so the same id on two arrivals is the same money claimed twice. "
                  + "The program refuses a spent id as it writes; a duplicate here was written from outside the till."
                  + (marked > 0
                      ? " " + marked + " old line(s) already held a repeated id before this rule existed; they are marked, not corrected."
                      : string.Empty),
            Checked = checkedRows,
            Findings = findings.Count > MaxFindings ? findings.Take(MaxFindings).ToList() : findings,
            Truncated = findings.Count > MaxFindings
        };
    }

    // -----------------------------------------------------------------------
    // Plumbing
    // -----------------------------------------------------------------------

    private static BookCheckRule Rule(string title, string why, int checkedRows, List<BookCheckFinding> findings)
    {
        var trimmed = findings.Count > MaxFindings ? findings.Take(MaxFindings).ToList() : findings;

        return new BookCheckRule
        {
            Title = title,
            Why = why,
            Checked = checkedRows,
            Findings = trimmed,
            Truncated = findings.Count > MaxFindings
        };
    }

    /// <summary>
    /// Turns the raw numbers into what the page prints. The mapping is written here, once, so a
    /// column that Dapper could not match shows up as an empty name rather than a silent zero.
    /// </summary>
    private static List<BookCheckFinding> ToFindings(List<CheckRow> rows) =>
        rows.Select(row => new BookCheckFinding
        {
            Code = row.Code ?? string.Empty,
            ExpectedPaisa = row.ExpectedPaisa,
            FoundPaisa = row.FoundPaisa
        }).ToList();

    /// <summary>One finding's raw numbers. Named to match the SELECT aliases exactly, or Dapper writes 0.</summary>
    private sealed class CheckRow
    {
        public string? Code { get; set; }

        public long ExpectedPaisa { get; set; }

        public long FoundPaisa { get; set; }
    }

    /// <summary>One stored reference, its id and whether the old-book mark says it is history.</summary>
    private sealed class UsedRow
    {
        public int Id { get; set; }
        public string TxnRef { get; set; } = string.Empty;
        public int Marked { get; set; }
    }
}
