using System.Globalization;
using System.Text;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;

namespace Area11.Core.Services;

/// <summary>
/// External documents are queried into separate allowlisted models, NEVER an internal Page,
/// SalesReport or ProductHistory with columns hidden. No posting, migration or history changes.
/// Current module/session authorization and all data belong to one SQLite read snapshot.
/// Single bill/receipt output remains on its original exact-ID path and needs no period.
/// </summary>
public sealed class ExternalDocumentService
{
    private readonly Database _db;
    private readonly SettingsService _settings;
    private readonly PermissionService _permissions;
    private readonly LogService _log;
    public ExternalDocumentService(Database db, SettingsService settings, PermissionService permissions, LogService log)
    { _db = db; _settings = settings; _permissions = permissions; _log = log; }

    public ServiceResult<ExternalAccountStatement> Customer(User? user, int id, ExternalDocumentPeriod period) =>
        ReadAccount(user, id, period, supplier: false);
    public ServiceResult<ExternalAccountStatement> Supplier(User? user, int id, ExternalDocumentPeriod period) =>
        ReadAccount(user, id, period, supplier: true);

    private ServiceResult<ExternalAccountStatement> ReadAccount(User? user, int id, ExternalDocumentPeriod period, bool supplier)
    {
        try
        {
            RequireCurrentPeriod(period);
            return _db.Snapshot(connection =>
            {
                LedgerReadAccess.Require(_db, connection, _permissions, user, supplier ? Modules.Suppliers : Modules.Customers);
                var partner = _db.QuerySingle<ExternalPartnerRow>(connection, supplier
                    ? "SELECT name, phone, opening_balance_paisa AS openingPaisa, balance_paisa AS storedPaisa FROM suppliers WHERE id=@id;"
                    : "SELECT name, phone, IFNULL(opening_balance_paisa,0) AS openingPaisa, balance_paisa AS storedPaisa FROM customers WHERE id=@id;", new { id });
                if (partner is null) throw new ValidationException("That account was not found.");
                var events = ReadAccountEvents(connection, id, supplier);
                var running = partner.OpeningPaisa;
                var previous = running;
                long selected = 0, after = 0, bills = 0, returns = 0, payments = 0;
                var entries = new List<ExternalAccountEntry>();
                foreach (var item in events.OrderBy(row => row.Date, StringComparer.Ordinal).ThenBy(row => row.Kind == "bill" ? 0 : row.Source is "sale_pay" or "purchase_pay" ? 1 : row.Kind == "payment" ? 2 : 3).ThenBy(row => row.Id))
                {
                    if (item.Date.Length < 10 || !DateOnly.TryParseExact(item.Date[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
                        throw new ValidationException("An account entry has an invalid date. Verify its history before sharing.");
                    var before = running;
                    running = checked(running + item.DebitPaisa - item.CreditPaisa);
                    // Preserve the original customer return replay clamp, not a new debt policy.
                    if (!supplier && item.Kind == "return" && item.CreditPaisa > 0 && running < 0) running = 0;
                    // Replay future rows ONLY to retain the old stored-vs-history warning. None
                    // of their details/amounts enters the selected or subsequent external section.
                    if (day > period.AsOf) continue;
                    var change = checked(running - before);
                    if (day < period.Start) { previous = running; continue; }
                    if (day > period.End) { after = checked(after + change); continue; }
                    selected = checked(selected + change);
                    if (item.Kind == "bill") bills = checked(bills + item.AmountPaisa);
                    if (item.Kind == "return") returns = checked(returns + item.AmountPaisa);
                    if (item.Kind == "payment") payments = checked(payments + item.AmountPaisa);
                    entries.Add(new ExternalAccountEntry
                    {
                        Date = item.Date, Kind = item.Kind, Code = item.Code,
                        AmountPaisa = item.AmountPaisa, AccountChangePaisa = change,
                        Goods = ReadSelectedGoods(connection, item, supplier)
                    });
                }
                return ServiceResult<ExternalAccountStatement>.Success(new ExternalAccountStatement
                {
                    Period = period, Name = partner.Name, Phone = partner.Phone, IsSupplier = supplier,
                    PreviousBalancePaisa = previous, SubsequentChangePaisa = after,
                    BillsPaisa = bills, ReturnsPaisa = returns, PaymentsPaisa = payments,
                    SelectedChangePaisa = selected, HistoryNeedsReview = running != partner.StoredPaisa, Entries = entries.AsReadOnly()
                });
            });
        }
        catch (ValidationException exception) { return ServiceResult<ExternalAccountStatement>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("An external account document could not be prepared.", exception);
            return ServiceResult<ExternalAccountStatement>.Fail("The external account could not be prepared. Nothing was printed or shared; refresh and try again.");
        }
    }

    private List<ExternalAccountEventRow> ReadAccountEvents(SqliteConnection connection, int id, bool supplier)
    {
        if (supplier)
            return _db.Query<ExternalAccountEventRow>(connection, @"
SELECT id, date, 'bill' AS kind, 'purchase' AS source, code,
       total_paisa AS amountPaisa, total_paisa AS debitPaisa, 0 AS creditPaisa
FROM purchases WHERE supplier_id=@id
UNION ALL
SELECT id, date, 'payment' AS kind, 'purchase_pay' AS source, code, paid_paisa AS amountPaisa, 0 AS debitPaisa, paid_paisa AS creditPaisa
FROM purchases WHERE supplier_id=@id AND paid_paisa>0
UNION ALL
SELECT id, date, 'payment' AS kind, 'supplier_payment' AS source, 'PAY-' || printf('%04d',id) AS code, amount_paisa AS amountPaisa, 0 AS debitPaisa, amount_paisa AS creditPaisa
FROM payments WHERE supplier_id=@id AND purchase_id IS NULL AND provisional_return_id IS NULL
UNION ALL
SELECT id, date, 'return' AS kind, 'supplier_return' AS source, code, total_paisa AS amountPaisa, 0 AS debitPaisa,
       CASE WHEN refund_method='split' THEN credit_reduced_paisa
            WHEN settled=1 OR refund_method IN ('cash','online') THEN 0
            ELSE total_paisa END AS creditPaisa
FROM supplier_returns WHERE supplier_id=@id;", new { id });
        return _db.Query<ExternalAccountEventRow>(connection, @"
SELECT id, date, 'bill' AS kind, 'sale' AS source, code,
       total_paisa AS amountPaisa, due_paisa AS debitPaisa, 0 AS creditPaisa
FROM sales WHERE customer_id=@id AND status IN ('paid','partial','credit')
UNION ALL
SELECT id, date, 'payment' AS kind, 'sale_pay' AS source, code, paid_paisa AS amountPaisa, 0 AS debitPaisa, 0 AS creditPaisa
FROM sales WHERE customer_id=@id AND status IN ('paid','partial','credit') AND paid_paisa>0
UNION ALL
SELECT id, date, 'payment' AS kind, 'collection' AS source, 'PAY-' || printf('%04d',id) AS code, amount_paisa AS amountPaisa, 0 AS debitPaisa, amount_paisa AS creditPaisa
FROM payments WHERE customer_id=@id AND sale_id IS NULL AND purchase_id IS NULL AND provisional_return_id IS NULL
UNION ALL
SELECT r.id, r.date, 'return' AS kind, 'sale_return' AS source, r.code, r.refund_paisa AS amountPaisa, 0 AS debitPaisa, r.credit_reduced_paisa AS creditPaisa
FROM sale_returns r JOIN sales s ON s.id=r.sale_id WHERE s.customer_id=@id;", new { id });
    }

    private List<ExternalGoodsLine> ReadSelectedGoods(SqliteConnection connection, ExternalAccountEventRow item, bool supplier)
    {
        if (item.Kind == "payment") return new List<ExternalGoodsLine>();
        var sql = supplier
            ? item.Kind == "bill" ? @"
SELECT p.name, CASE WHEN i.qty_entered>0 THEN i.qty_entered ELSE i.qty_base END AS quantity,
       CASE WHEN i.qty_entered>0 THEN i.unit ELSE 'base' END AS unit,
       i.cost_paisa AS ratePaisa, i.line_total_paisa AS amountPaisa
FROM purchase_items i JOIN products p ON p.id=i.product_id WHERE i.purchase_id=@id ORDER BY i.id;" : @"
SELECT p.name, i.qty_base AS quantity, p.base_unit AS unit, i.cost_paisa AS ratePaisa, i.line_total_paisa AS amountPaisa
FROM supplier_return_items i JOIN products p ON p.id=i.product_id WHERE i.return_id=@id ORDER BY i.id;"
            : item.Kind == "bill" ? @"
SELECT IFNULL(i.name_snapshot,p.name) AS name,
       CASE WHEN i.qty_entered>0 THEN i.qty_entered ELSE i.qty_base END AS quantity,
       CASE WHEN i.qty_entered>0 THEN i.unit_sold ELSE 'base' END AS unit,
       i.unit_price_paisa AS ratePaisa, i.line_total_paisa AS amountPaisa
FROM sale_items i JOIN products p ON p.id=i.product_id WHERE i.sale_id=@id ORDER BY i.id;" : @"
SELECT IFNULL(i.name_snapshot,p.name) AS name,
       CASE WHEN r.qty_entered>0 THEN r.qty_entered ELSE r.qty_base END AS quantity,
       CASE WHEN r.qty_entered>0 THEN IFNULL(r.unit_sold,'base') ELSE 'base' END AS unit,
       NULL AS ratePaisa, r.refund_paisa AS amountPaisa
FROM sale_returns r JOIN sale_items i ON i.id=r.sale_item_id JOIN products p ON p.id=r.product_id WHERE r.id=@id;";
        // Supplier transaction prices are the existing accounting exception, not direct product cost.
        return _db.Query<ExternalGoodsLine>(connection, sql, new { id = item.Id });
    }

    public ServiceResult<ExternalSalesSummary> Sales(User? user, ExternalDocumentPeriod period)
    {
        try
        {
            RequireCurrentPeriod(period);
            return _db.Snapshot(connection =>
            {
                SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Reports);
                var amounts = _db.QuerySingle<ExternalSalesSummary>(connection, @"
SELECT COUNT(*) AS bills, IFNULL(SUM(total_paisa),0) AS salesPaisa,
       IFNULL(SUM(discount_paisa+extra_discount_paisa),0) AS discountPaisa,
       IFNULL(SUM(due_paisa),0) AS creditPaisa
FROM sales WHERE status IN ('paid','partial','credit') AND date>=@from AND date<@until;",
                    new { from = period.FromDate, until = period.UntilDate }) ?? new ExternalSalesSummary();
                var refunds = Convert.ToInt64(_db.Scalar(connection, @"
SELECT IFNULL(SUM(amount),0) FROM (
 SELECT refund_paisa AS amount FROM sale_returns WHERE date>=@from AND date<@until
 UNION ALL SELECT refund_paisa FROM provisional_report_lines WHERE event_date>=@from AND event_date<@until
);", new { from = period.FromDate, until = period.UntilDate }) ?? 0L);
                return ServiceResult<ExternalSalesSummary>.Success(new ExternalSalesSummary
                {
                    Period = period, Bills = amounts.Bills, SalesPaisa = amounts.SalesPaisa,
                    RefundsPaisa = refunds, DiscountPaisa = amounts.DiscountPaisa, CreditPaisa = amounts.CreditPaisa
                });
            });
        }
        catch (ValidationException exception) { return ServiceResult<ExternalSalesSummary>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("An external sales summary could not be prepared.", exception);
            return ServiceResult<ExternalSalesSummary>.Fail("The external sales summary could not be prepared. Nothing was printed or shared.");
        }
    }

    public ServiceResult<ExternalProductHistory> Product(User? user, int id, ExternalDocumentPeriod period, bool csv = false)
    {
        try
        {
            RequireCurrentPeriod(period);
            return _db.Snapshot(connection =>
            {
                var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Products);
                if (csv) BulkDataAccess.Require(_db, connection, _permissions, _settings, reader);
                var name = _db.QuerySingle<string>(connection, "SELECT name FROM products WHERE id=@id;", new { id });
                if (name is null) throw new ValidationException("That medicine was not found.");
                var showPrices = CostPolicy.CanSee(_permissions, _settings, reader);
                var rows = _db.Query<ExternalProductEntry>(connection, @"
SELECT h.date, 'bought' AS kind, h.code, s.name AS partner, i.qty_base AS quantity,
       CASE WHEN @prices=1 THEN i.cost_paisa ELSE NULL END AS ratePaisa,
       CASE WHEN @prices=1 THEN i.line_total_paisa ELSE NULL END AS amountPaisa
FROM purchase_items i JOIN purchases h ON h.id=i.purchase_id JOIN suppliers s ON s.id=h.supplier_id
WHERE i.product_id=@id AND h.date>=@from AND h.date<@until
UNION ALL
SELECT h.date, 'sold' AS kind, h.code, IFNULL(c.name,'Walk-in') AS partner, i.qty_base AS quantity, i.unit_price_paisa AS ratePaisa, i.line_total_paisa AS amountPaisa
FROM sale_items i JOIN sales h ON h.id=i.sale_id LEFT JOIN customers c ON c.id=h.customer_id
WHERE i.product_id=@id AND h.status IN ('paid','partial','credit') AND h.date>=@from AND h.date<@until
ORDER BY date, code;", new { id, from = period.FromDate, until = period.UntilDate, prices = showPrices ? 1 : 0 });
                return ServiceResult<ExternalProductHistory>.Success(new ExternalProductHistory { Period = period, Name = name, Entries = rows.AsReadOnly() });
            });
        }
        catch (ValidationException exception) { return ServiceResult<ExternalProductHistory>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("An external medicine history could not be prepared.", exception);
            return ServiceResult<ExternalProductHistory>.Fail("The external medicine history could not be prepared. Nothing was printed or shared.");
        }
    }

    public ReceiptDocument AccountPaper(ExternalAccountStatement data)
    {
        var writer = new ExternalPaperWriter(_settings, "Statement " + data.Name);
        writer.Add(data.IsSupplier ? "SUPPLIER STATEMENT" : "CUSTOMER STATEMENT");
        writer.Add(data.Name); writer.Add(data.Period.Label);
        writer.Separate(); writer.Add("1. PREVIOUS BALANCE");
        writer.Add("Before " + data.Period.FromDate + "; no entries shown.");
        writer.Pair("Brought forward", Money.Fixed(data.PreviousBalancePaisa));
        writer.Separate(); writer.Add("2. SELECTED PERIOD");
        writer.Add("Bill totals are final. Item amounts are before bill adjustments.");
        // Part H: an empty period is NOT a date error. The words follow the book being read - the
        // owner's own sentence: "no purchase in this period" / "no sale in this period".
        if (data.Entries.Count == 0) writer.Add(ExternalPeriodWords.NothingInPeriod(data.IsSupplier));
        foreach (var entry in data.Entries)
        {
            writer.Add(entry.Date + " " + entry.Code + " " + entry.Kind);
            writer.Pair("Amount", Money.Fixed(entry.AmountPaisa));
            foreach (var goods in entry.Goods)
            {
                writer.Add(goods.Name);
                writer.Add(Qty.Format(goods.Quantity) + " " + goods.Unit);
                // Stored transaction rates are per base unit; entered quantity can be boxes/strips.
                if (goods.RatePaisa.HasValue) writer.Pair("Rate per base unit", Money.Fixed(goods.RatePaisa.Value));
                if (goods.AmountPaisa.HasValue) writer.Pair("  Line amount", Money.Fixed(goods.AmountPaisa.Value));
            }
            writer.Pair("Account change", Signed(entry.AccountChangePaisa));
        }
        writer.Separate(); writer.Pair("Bills", Money.Fixed(data.BillsPaisa));
        writer.Pair("Returns", Money.Fixed(data.ReturnsPaisa)); writer.Pair("Payments", Money.Fixed(data.PaymentsPaisa));
        writer.Pair("Selected net change", Signed(data.SelectedChangePaisa));
        writer.Add("Net change is not total due. Cash bill payments are not deducted twice.");
        writer.Separate(); writer.Add("3. SUBSEQUENT CHANGE ONLY");
        writer.Add("After " + data.Period.ToDate + " through " + data.Period.AsOfDate + "; no entries shown.");
        writer.Pair("Later net change", Signed(data.SubsequentChangePaisa));
        writer.Add("+ increases debt; - reduces debt. Before/after entries are NOT in this document.");
        if (data.HistoryNeedsReview) writer.Add("NOTE: stored khata differs from history. Verify the account before relying on these amounts.");
        return writer.Document;
    }

    public BulkPrintJob AccountBatchPaper(IReadOnlyList<ExternalAccountStatement> accounts)
    {
        if (accounts.Count == 0) throw new ValidationException("Pick at least one account.");
        var writer = new ExternalPaperWriter(_settings, "Selected account statements");
        writer.Add("SELECTED ACCOUNT STATEMENTS"); writer.Add(accounts[0].Period.Label);
        foreach (var account in accounts)
        {
            writer.Separate(); writer.Add(account.Name);
            writer.Pair("Previous balance", Money.Fixed(account.PreviousBalancePaisa));
            writer.Pair("Selected net change", Signed(account.SelectedChangePaisa));
            writer.Pair("Later net change", Signed(account.SubsequentChangePaisa));
            if (account.HistoryNeedsReview) writer.Add("NOTE: verify stored khata against history.");
        }
        writer.Add("Summary only; details are in individual statements. Later amount is change, not total due.");
        return new BulkPrintJob { Title = writer.Document.Title, Summary = writer.Document,
            Documents = accounts.Select(AccountPaper).ToList() };
    }

    public ReceiptDocument SalesPaper(ExternalSalesSummary data)
    {
        var writer = new ExternalPaperWriter(_settings, "Sales summary " + data.Period.Label);
        writer.Add("SALES SUMMARY"); writer.Add(data.Period.Label);
        writer.Pair("Bills", data.Bills.ToString(CultureInfo.InvariantCulture));
        writer.Pair("Sales", Money.Fixed(data.SalesPaisa)); writer.Pair("Discount", Money.Fixed(data.DiscountPaisa));
        writer.Pair("Returns", Money.Fixed(data.RefundsPaisa)); writer.Pair("Net sales", Money.Fixed(data.NetSalesPaisa));
        writer.Pair("On credit", Money.Fixed(data.CreditPaisa)); return writer.Document;
    }

    public ReceiptDocument ProductPaper(ExternalProductHistory data)
    {
        var writer = new ExternalPaperWriter(_settings, "History " + data.Name);
        writer.Add("MEDICINE HISTORY"); writer.Add(data.Name); writer.Add(data.Period.Label);
        writer.Add("Sales amounts are before bill Extra Discount.");
        foreach (var row in data.Entries)
        {
            writer.Add(row.Date + " " + row.Kind + " " + row.Code); writer.Add(row.Partner);
            writer.Add(Qty.Format(row.Quantity) + " base units" + (row.RatePaisa.HasValue ? " @ " + Money.Fixed(row.RatePaisa.Value) : string.Empty));
            if (row.AmountPaisa.HasValue) writer.Pair("Line amount", Money.Fixed(row.AmountPaisa.Value));
        }
        if (data.Entries.Count == 0) writer.Add("No entries in this period.");
        return writer.Document;
    }

    public static string ProductCsv(ExternalProductHistory data)
    {
        static string Cell(string text) => "\"" + text.Replace("\"", "\"\"") + "\"";
        var output = new StringBuilder("from,to,type,date,document,partner,qty,rate_paisa,total_paisa,sale_amount_basis\r\n");
        foreach (var row in data.Entries)
            output.Append(Cell(data.Period.FromDate)).Append(',').Append(Cell(data.Period.ToDate)).Append(',')
                .Append(Cell(row.Kind)).Append(',').Append(Cell(row.Date)).Append(',').Append(Cell(row.Code)).Append(',').Append(Cell(row.Partner)).Append(',')
                .Append(row.Quantity.ToString("0.###", CultureInfo.InvariantCulture)).Append(',')
                .Append(row.RatePaisa?.ToString(CultureInfo.InvariantCulture)).Append(',').Append(row.AmountPaisa?.ToString(CultureInfo.InvariantCulture)).Append(',')
                .AppendLine(row.Kind == "sold" ? "before_bill_extra_discount" : "not_applicable");
        return output.ToString();
    }

    private static string Signed(long value) => (value > 0 ? "+" : string.Empty) + Money.Fixed(value);
    private static void RequireCurrentPeriod(ExternalDocumentPeriod? period)
    {
        if (period is null || period.AsOfDate != Clock.Today())
            throw new ValidationException("Choose and confirm the document period again for today.");
    }

    private sealed class ExternalPartnerRow
    {
        public string Name { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public long OpeningPaisa { get; set; }
        public long StoredPaisa { get; set; }
    }
    private sealed class ExternalAccountEventRow
    {
        public int Id { get; set; }
        public string Date { get; set; } = string.Empty;
        public string Kind { get; set; } = string.Empty;
        public string Source { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public long AmountPaisa { get; set; }
        public long DebitPaisa { get; set; }
        public long CreditPaisa { get; set; }
    }

    /// <summary>Wrap rather than silently truncate selected item names/details on narrow rolls.</summary>
    private sealed class ExternalPaperWriter
    {
        public ExternalPaperWriter(SettingsService settings, string title)
        {
            Document = new ReceiptDocument { Title = title, Width = ReceiptService.ColumnsForMillimetres(settings.GetInt("printer.width", 58)), AutoCut = settings.GetBool("printer.autoCut", true), Copies = 1 };
            var shop = settings.GetString("store.name"); Add(string.IsNullOrWhiteSpace(shop) ? "Area11" : shop);
        }
        public ReceiptDocument Document { get; }
        public void Add(string text)
        {
            if (text.Length == 0) { Document.Lines.Add(new ReceiptLine(string.Empty)); return; }
            for (var offset = 0; offset < text.Length; offset += Document.Width)
                Document.Lines.Add(new ReceiptLine(text.Substring(offset, Math.Min(Document.Width, text.Length - offset))));
        }
        public void Pair(string label, string amount)
        {
            if (label.Length + amount.Length + 1 > Document.Width) { Add(label); Add(amount); }
            else Document.Lines.Add(new ReceiptLine(ReceiptService.TwoColumns(label, amount, Document.Width)));
        }
        public void Separate() => Document.Lines.Add(ReceiptLine.Sep(Document.Width));
    }
}
