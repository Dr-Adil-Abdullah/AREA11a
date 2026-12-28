using System.Globalization;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;

namespace Area11.Core.Services;

/// <summary>
/// Stock-in (Spec 9.2). One transaction writes the PINV bill, the batch of every line
/// (with expiry), the stock movement, the supplier payable and the optional payment.
/// A sample / bonus line enters stock at cost 0 and never reaches the bill or the payable.
/// </summary>
public sealed class PurchaseService
{
    private readonly OperationIdentityService _identity;
    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly NumberingService _numbering;
    private readonly SettingsService _settings;
    private readonly PermissionService _permissions;
    private readonly LogService _log;
    private readonly LocationStockService _locations;

    public PurchaseService(
        Database db,
        AuditService audit,
        NumberingService numbering,
        SettingsService settings,
        PermissionService permissions,
        LogService log, OperationIdentityService? identity = null)
    {
        _identity = identity ?? new OperationIdentityService(db, audit, log);
        _db = db;
        _audit = audit;
        _numbering = numbering;
        _settings = settings;
        _permissions = permissions;
        _log = log;
        _locations = new LocationStockService(db);
    }

    public ServiceResult<PurchaseResult> Create(PurchaseInput input, User? user) =>
        input.RequestId == Guid.Empty ? ServiceResult<PurchaseResult>.Fail("A purchase request id is required.")
        : Create(input, user, "purchase.request." + input.RequestId.ToString("N"));

    internal ServiceResult<PurchaseResult> CreateFromDraft(PurchaseInput input, User? user, int draftId) =>
        Create(input, user, "purchase.post." + draftId.ToString(System.Globalization.CultureInfo.InvariantCulture));

    private ServiceResult<PurchaseResult> Create(PurchaseInput input, User? user, string operationId)
    {
        var outcome = new TransactionOutcome();
        if (TenderPolicy.IsCard(input.PaidMethod))
            return new ServiceResult<PurchaseResult> { Error = TenderPolicy.CardRemovedMessage, NoCommitConfirmed = true };
        if (!_permissions.Can(user, Modules.Purchases))
        {
            return new ServiceResult<PurchaseResult> { Error = "You do not have permission to enter purchases.", NoCommitConfirmed = true };
        }

        if (input.Lines.Count == 0)
        {
            return new ServiceResult<PurchaseResult> { Error = "Add at least one line to the purchase.", NoCommitConfirmed = true };
        }

        try
        {
            var result = _db.Tx(connection =>
            {
                RequireEntryReader(connection, user);
                var method = NormalizePaidMethod(input.PaidMethod);
                var wallet = input.WalletTag?.Trim().ToLowerInvariant();
                // Keep historic fingerprints (including old tagless receipts) replayable. A new
                // online request binds the selected source; a retry may not swap it for another.
                var identityMethod = method == "online" && input.PaidPaisa > 0 && !string.IsNullOrEmpty(wallet)
                    ? "online:" + wallet : method;
                var identityParts = (input.PaymentParts ?? new List<PaymentPart>())
                    .Where(part => part is not null).Select(part => new
                {
                    Route = part.Route,
                    part.AmountPaisa,
                    Wallet = part.WalletId?.Trim().ToLowerInvariant(),
                    part.TransactionRef
                }).ToList();
                // Keep the old fingerprint shape for old requests. New date/discount values are
                // bound only when present, so an upgrade cannot make an old retry look different.
                var content = input.SupplierInvoiceDate is null && input.DiscountPaisa == 0
                    ? System.Text.Json.JsonSerializer.Serialize(new
                    {
                        input.SupplierId, input.SupplierInvoiceNo, input.Notes, input.PaidPaisa,
                        Method = identityMethod, input.Lines, Parts = identityParts,
                        Answers = input.CustomAnswers.OrderBy(pair => pair.Key)
                    }, Json.WriterOptions)
                    : System.Text.Json.JsonSerializer.Serialize(new
                    {
                        input.SupplierId, input.SupplierInvoiceNo, input.Notes, input.PaidPaisa,
                        Method = identityMethod, input.Lines, Parts = identityParts,
                        Answers = input.CustomAnswers.OrderBy(pair => pair.Key),
                        input.SupplierInvoiceDate, input.DiscountPaisa
                    }, Json.WriterOptions);
                var begin = _identity.BeginInPostingTransaction(connection, operationId,
                    OperationIdentityService.OperationPurchaseCreate, content, "Purchase posting");
                if (begin.Kind == OperationIdentityBeginKind.AlreadyCommitted)
                {
                    // Authorization above also gates the stored cost-bearing receipt. Never return a
                    // placeholder success (or restore a terminal draft) for a damaged receipt.
                    PurchaseResult? prior = null;
                    try { prior = System.Text.Json.JsonSerializer.Deserialize<PurchaseResult>(begin.ResultJson ?? "null", Json.ReadOptions); }
                    catch (System.Text.Json.JsonException) { }
                    if (prior is not { PurchaseId: > 0, Warnings: not null, CostKnown: true } || string.IsNullOrWhiteSpace(prior.Code))
                        return ServiceResult<PurchaseResult>.Fail("Already posted; verify purchase history. The saved receipt is unavailable.");
                    prior.Warnings.Add("Already posted; the original invoice was returned without receiving again.");
                    return ServiceResult<PurchaseResult>.Success(prior, prior.Warnings.ToArray());
                }
                if (begin.Kind != OperationIdentityBeginKind.Proceed)
                    return ServiceResult<PurchaseResult>.Fail(begin.Error ?? "Verify the earlier purchase before posting again.");
                var saved = Save(connection, input, user!);
                if (saved.Value is { } value) value.CostKnown = true;
                if (!saved.Ok || saved.Value is null) throw new ValidationException("Purchase posting returned no invoice.");
                _identity.Complete(connection, operationId, System.Text.Json.JsonSerializer.Serialize(saved.Value, Json.WriterOptions));
                return saved;
            }, outcome);
            return result;
        }
        catch (ValidationException exception)
        {
            return new ServiceResult<PurchaseResult> { Error = exception.Message, NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
        catch (Exception exception)
        {
            _log.Error("The purchase could not be saved.", exception);
            return new ServiceResult<PurchaseResult> { Error = outcome.NoCommitConfirmed
                ? "The purchase was not saved; its transaction did not commit."
                : "The posting outcome could not be confirmed. Check history before retrying.", NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
    }

    /// <summary>Fresh preparation gate only; no payload, money or authorization token is returned.</summary>
    public ServiceResult CheckEntryAccess(User? user)
    {
        try
        {
            using var connection = _db.Open();
            RequireEntryReader(connection, user);
            return ServiceResult.Success();
        }
        catch (ValidationException exception) { return ServiceResult.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("Purchase preparation access could not be checked.", exception);
            return ServiceResult.Fail("Purchase preparation access could not be checked. Refresh and try again.");
        }
    }

    /// <summary>
    /// Read-only Purchase B autofill: the newest genuine purchase line for a product. Samples,
    /// inactive batches, and void/voided purchase headers are not genuine rate evidence. The
    /// additive purchase-status migration preserves every existing delivery as paid.
    /// </summary>
    public ServiceResult<PurchaseRateSuggestion?> GetLatestRates(User? user, int productId)
    {
        try
        {
            PurchaseRateSuggestion? answer = _db.Snapshot<PurchaseRateSuggestion?>(connection =>
            {
                RequireEntryReader(connection, user);
                var latest = _db.QuerySingle<PurchaseRateLine>(connection, @"
SELECT i.purchase_id AS purchaseId, p.code AS code,
       i.cost_paisa AS costPaisa, i.retail_paisa AS retailPaisa
FROM purchase_items i
JOIN purchases p ON p.id = i.purchase_id
JOIN batches b ON b.id = i.batch_id
WHERE i.product_id = @productId
  AND i.qty_base > 0
  AND b.is_sample = 0
  AND b.active = 1
  AND COALESCE(LOWER(TRIM(p.status)), '') NOT IN ('void', 'voided')
ORDER BY p.date DESC, p.id DESC, i.id DESC
LIMIT 1;", new { productId });
                return latest is null
                    ? null
                    : new PurchaseRateSuggestion
                    {
                        ProductId = productId,
                        PurchaseId = latest.PurchaseId,
                        Code = latest.Code,
                        CostPaisa = latest.CostPaisa,
                        RetailPaisa = latest.RetailPaisa
                    };
            });
            return ServiceResult<PurchaseRateSuggestion?>.Success(answer);
        }
        catch (ValidationException exception) { return ServiceResult<PurchaseRateSuggestion?>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The latest purchase rates could not be read.", exception);
            return ServiceResult<PurchaseRateSuggestion?>.Fail("The latest purchase rates could not be read. Refresh and try again.");
        }
    }

    private SupplierCreditRow ReadSupplier(SqliteConnection connection, int supplierId) =>
        _db.QuerySingle<SupplierCreditRow>(connection, @"
SELECT id, name, IFNULL(balance_paisa, 0) AS balancePaisa,
       IFNULL(credit_limit_paisa, 0) AS creditLimitPaisa
FROM suppliers WHERE id = @id AND active = 1;", new { id = supplierId })
        ?? throw new ValidationException("That supplier is no longer active.");

    /// <summary>
    /// Supplier limits cap newly unpaid purchase value; prior over-limit balances are never rewritten.
    /// Zero is a hard zero ceiling (owner rule 22), never an unlimited supplier option.
    /// </summary>
    private static (string? Error, string? Warning) ReviewSupplierCredit(
        SupplierCreditRow supplier, long totalPaisa, long paid)
    {
        var limit = Math.Max(0, supplier.CreditLimitPaisa);
        if (totalPaisa <= 0) return (null, null);

        // Keep the signed difference: a negative value is an overpayment/advance, not a reason to
        // clamp the payment. The credit limit only guards a positive new unpaid part. In particular,
        // limit=0 must not return early: a wholly unpaid purchase is new credit and is refused.
        var newCredit = totalPaisa - paid;
        var payableAfter = (decimal)supplier.BalancePaisa + newCredit;
        if (newCredit > 0 && payableAfter > limit)
        {
            var minimumPaid = (long)Math.Clamp((decimal)totalPaisa + supplier.BalancePaisa - limit,
                0m, totalPaisa);
            return (supplier.Name + "'s supplier credit limit is " + Money.Format(limit)
                + (limit == 0 ? " (no new credit)" : string.Empty)
                + ". Pay at least " + Money.Format(minimumPaid)
                + " now by cash or online, or reduce the purchase; nothing was saved.", null);
        }

        if (newCredit <= 0 && payableAfter > limit)
            return (null, "The existing payable remains above the supplier credit limit. This purchase adds no unpaid amount.");
        if (newCredit <= 0 && payableAfter == limit)
            return (null, "The existing payable already fills the supplier credit limit. This purchase adds no unpaid amount.");
        if (payableAfter == limit)
            return (null, "The supplier credit limit is now full.");
        return (null, null);
    }

    private ProductRow ReadProduct(SqliteConnection connection, int productId) =>
        _db.QuerySingle<ProductRow>(connection,
            "SELECT id, name, base_unit, box_strips, strip_tablets, cost_paisa, retail_paisa FROM products WHERE id = @id AND active = 1;",
            new { id = productId }) ?? throw new ValidationException("A selected product no longer exists.");

    private static double BaseQuantity(ProductRow product, string unit, double quantity) =>
        Calc.ToBase(quantity, unit switch
        {
            "box" when product.BoxStrips > 0 => (double)Math.Max(1, product.BoxStrips) * Math.Max(1, product.StripTablets),
            "strip" => Math.Max(1, product.StripTablets),
            _ => 1d
        });

    private static long LineAmount(PurchaseLineInput line, double qtyBase) =>
        line.IsSample ? 0 : Calc.Round(Math.Max(0, line.CostPaisa) * qtyBase);

    private static string? CleanInvoiceNumber(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private void RequireUniqueInvoice(SqliteConnection connection, int supplierId, string? invoiceNo)
    {
        var clean = CleanInvoiceNumber(invoiceNo);
        if (clean is null) return;
        var duplicate = _db.QuerySingle<int?>(connection, @"
SELECT id FROM purchases
WHERE supplier_id = @supplierId
  AND supplier_invoice_no IS NOT NULL
  AND TRIM(supplier_invoice_no, ' ' || char(9) || char(10) || char(13)) <> ''
  AND TRIM(supplier_invoice_no, ' ' || char(9) || char(10) || char(13)) = @invoiceNo
LIMIT 1;", new { supplierId, invoiceNo = clean });
        if (duplicate is not null)
        {
            throw new ValidationException("That supplier bill number is already used for this supplier. Use a different number or leave it blank.");
        }
    }

    // Read-only, immediately before either desktop posting door. This is an advisory, not
    // a reservation of till cash. Posting remains responsible for its own fresh authorization.
    public ServiceResult CheckCashBeforePosting(User user, PurchaseInput input, ShiftService shifts)
    {
        if (TenderPolicy.IsCard(input.PaidMethod))
            return ServiceResult.Fail(TenderPolicy.CardRemovedMessage);

        try
        {
            using var connection = _db.Open();
            var reader = RequireEntryReader(connection, user);
            var supplier = ReadSupplier(connection, input.SupplierId);
            var planned = PlanLines(connection, input, null);
            var (subtotal, total) = ApplyDiscount(planned, input.DiscountPaisa);
            PurchasePaymentSelection selection;
            try { selection = SelectPayment(input, total); }
            catch (ValidationException ex) { return ServiceResult.Fail(ex.Message); }
            RequireOnlineFunds(connection, selection);
            // Funds are checked before the supplier credit ceiling. The same guard runs in Save,
            // inside the posting transaction, so a stale OK review cannot authorize an overdraw.
            var cashWarning = RequireCashFunds(connection, selection, reader, shifts);
            var paid = selection.PaidPaisa;
            var credit = ReviewSupplierCredit(supplier, total, paid);
            if (credit.Error is not null) return ServiceResult.Fail(credit.Error);
            var payment = PaymentAmounts(supplier, total, paid);
            AdvancePolicy.RequireSupplierPurchaseAdvance(_settings, payment.AdvanceIncrease,
                Math.Max(0, -supplier.BalancePaisa));

            var warnings = new List<string>();
            if (credit.Warning is not null) warnings.Add(credit.Warning);
            AddAdvanceWarning(warnings, supplier, payment);
            if (cashWarning is not null) warnings.Add(cashWarning);
            return ServiceResult.Success(warnings.ToArray());
        }
        catch (ValidationException ex) { return ServiceResult.Fail(ex.Message); }
        catch (Exception ex)
        {
            _log.Error("The purchase cash check failed.", ex);
            return ServiceResult.Fail("The cash payment could not be checked. Refresh before posting.");
        }
    }

    internal User RequireEntryReader(Microsoft.Data.Sqlite.SqliteConnection connection, User? user)
    {
        var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Purchases);
        ProductReadAccess.RequirePreparationCost(reader, ProductReadPurpose.Purchase, _permissions, _settings);
        return reader;
    }

    /// <summary>
    /// Portion 11: the saved purchase as an invoice for the file. Read from the database, so a
    /// reprint never depends on the lines still sitting on the screen; read-only, changes nothing.
    /// </summary>
    public ServiceResult<ReceiptDocument> BuildInvoiceDocument(int purchaseId, User? user)
    {
        try
        {
            using var connection = _db.Open();
            var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Purchases);
            var canSeeCost = CostPolicy.CanSee(_permissions, _settings, reader);
            var header = _db.QuerySingle<PurchaseInvoiceHeader>(connection, @"
SELECT p.code AS code, p.supplier_invoice_no AS supplierInvoiceNo, p.date AS date,
       p.subtotal_paisa AS subtotalPaisa, p.discount_paisa AS discountPaisa,
       p.total_paisa AS totalPaisa, p.paid_paisa AS paidPaisa, p.due_paisa AS duePaisa,
       p.advance_paisa AS advancePaisa, s.name AS supplierName
FROM purchases p
JOIN suppliers s ON s.id = p.supplier_id
WHERE p.id = @id;", new { id = purchaseId });
            if (header is null)
            {
                return ServiceResult<ReceiptDocument>.Fail("That purchase no longer exists.");
            }

            var lines = _db.Query<PurchaseInvoiceLine>(connection, @"
SELECT p.name AS productName, i.qty_entered AS qtyEntered, i.unit AS unit,
       i.batch_no AS batchNo, i.expiry_date AS expiryDate,
       i.line_total_paisa AS lineTotalPaisa, i.discount_paisa AS discountPaisa,
       CASE WHEN b.is_sample = 1 THEN 1 ELSE 0 END AS isSample
FROM purchase_items i
JOIN products p ON p.id = i.product_id
LEFT JOIN batches b ON b.id = i.batch_id
WHERE i.purchase_id = @id
ORDER BY i.id;", new { id = purchaseId });

            var width = ReceiptService.ColumnsForMillimetres(_settings.GetInt("printer.width", 58));
            var document = new ReceiptDocument
            {
                Title = "Purchase " + header.Code,
                Width = width,
                AutoCut = _settings.GetBool("printer.autoCut", true),
                Copies = 1
            };

            void Add(string text, ReceiptAlign align = ReceiptAlign.Left, bool bold = false, bool big = false) =>
                document.Lines.Add(new ReceiptLine(ReceiptService.Fit(text, width), align, bold, big));

            void Pair(string left, string right, bool bold = false) =>
                document.Lines.Add(new ReceiptLine(ReceiptService.TwoColumns(left, right, width), ReceiptAlign.Left, bold));

            var shop = _settings.GetString("store.name");
            if (!string.IsNullOrWhiteSpace(shop))
            {
                Add(shop!.Trim(), ReceiptAlign.Center, bold: true);
            }

            Add("PURCHASE INVOICE", ReceiptAlign.Center, bold: true, big: true);
            Add(header.Code, ReceiptAlign.Center, bold: true);
            Add("Supplier: " + header.SupplierName);
            if (!string.IsNullOrWhiteSpace(header.SupplierInvoiceNo))
            {
                Add("Their bill: " + header.SupplierInvoiceNo!.Trim());
            }

            if (!string.IsNullOrWhiteSpace(header.Date))
            {
                Add("Date: " + header.Date!.Trim());
            }

            document.Lines.Add(ReceiptLine.Sep(width));

            foreach (var line in lines)
            {
                var head = line.ProductName + (line.IsSample ? " (free)" : string.Empty);
                Add(head, ReceiptAlign.Left, bold: true);
                Pair("    " + line.QtyLabel, canSeeCost ? Money.Format(line.LineTotalPaisa) : "hidden");
                if (canSeeCost && line.DiscountPaisa > 0)
                {
                    Add("    Supplier discount: -" + Money.Format(line.DiscountPaisa));
                }
                var where = (line.BatchNo ?? string.Empty).Trim();
                if (!string.IsNullOrWhiteSpace(line.ExpiryDate))
                {
                    where += (where.Length == 0 ? string.Empty : "  ") + "exp " + line.ExpiryDate!.Trim();
                }

                if (where.Length > 0)
                {
                    Add("    " + where);
                }
            }

            document.Lines.Add(ReceiptLine.Sep(width));
            if (canSeeCost && header.DiscountPaisa > 0)
            {
                Pair("Subtotal", Money.Format(header.SubtotalPaisa));
                Pair("Supplier discount", "-" + Money.Format(header.DiscountPaisa));
            }
            Pair("Total", canSeeCost ? Money.Format(header.TotalPaisa) : "hidden", bold: true);
            if (!canSeeCost)
            {
                // Paid + Due would reconstruct Total, even when every line amount is hidden.
                // Do not show synthetic zeroes or disclose which amounts happened to be positive.
                Pair("Paid", "hidden");
                Pair("Due", "hidden");
            }
            else if (header.PaidPaisa > 0)
            {
                // The method comes from the payment row itself, so a reprint shows the same pocket
                // the money left from. Historical Card rows remain readable here.
                var paidMethod = Convert.ToString(_db.Scalar(connection,
                    "SELECT method FROM payments WHERE purchase_id = @id ORDER BY id LIMIT 1;",
                    new { id = purchaseId })) ?? "cash";
                Pair("Paid (" + paidMethod + ")", Money.Format(header.PaidPaisa));
                Pair("Due", Money.Format(header.DuePaisa), header.DuePaisa > 0);
                if (header.AdvancePaisa > 0)
                {
                    Pair("Supplier advance", Money.Format(header.AdvancePaisa), bold: true);
                }
            }

            return ServiceResult<ReceiptDocument>.Success(document);
        }
        catch (ValidationException exception)
        {
            return ServiceResult<ReceiptDocument>.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("The purchase invoice could not be prepared.", exception);
            return ServiceResult<ReceiptDocument>.Fail("The purchase invoice could not be prepared. Refresh and try again.");
        }
    }

    private List<PreparedPurchaseLine> PlanLines(SqliteConnection connection, PurchaseInput input, List<string>? warnings)
    {
        var planned = new List<PreparedPurchaseLine>();
        foreach (var line in input.Lines)
        {
            if (line.Quantity <= 0)
            {
                throw new ValidationException("Every purchase line needs a quantity greater than zero.");
            }

            var product = ReadProduct(connection, line.ProductId);
            var unit = (line.Unit ?? "box").Trim().ToLowerInvariant();
            var qtyBase = BaseQuantity(product, unit, line.Quantity);
            if (!double.IsFinite(qtyBase) || qtyBase <= 0)
            {
                throw new ValidationException("Every purchase line needs a real quantity greater than zero.");
            }
            if (UnitPolicy.RequiresWhole(_db, connection, product.BaseUnit) && !Qty.IsWhole(qtyBase))
            {
                throw new ValidationException(
                    $"{product.Name}: receive whole {product.BaseUnit} units; ml is strength, not a stock division.");
            }

            var batchNo = (line.BatchNo ?? string.Empty).Trim();
            if (batchNo.Length == 0)
            {
                batchNo = "NO-BATCH";
                warnings?.Add($"{product.Name}: no batch number was entered.");
            }
            if (line.BinId is null or 0)
            {
                // Null and zero both mean that no physical bin was chosen. Keep the existing
                // allocation semantics, but never make a missing location look like a deliberate bin.
                warnings?.Add($"{product.Name}: no cabinet/bin was selected; the purchased quantity remains Unassigned.");
            }

            if (!Expiry.TryNormalize(line.Expiry, out var expiryDate, out var expiryYm))
            {
                var reason = string.IsNullOrWhiteSpace(line.Expiry)
                    ? "is required for every purchase line"
                    : $"'{(line.Expiry ?? string.Empty).Trim()}' is not valid";
                throw new ValidationException($"{product.Name}: expiry {reason}. Use 2027-06, 06/27 or 2027-06-30; blank is not allowed.");
            }

            var costPaisa = line.IsSample ? 0 : Math.Max(0, line.CostPaisa);
            var retailPaisa = line.RetailPaisa > 0 ? line.RetailPaisa : product.RetailPaisa;
            planned.Add(new PreparedPurchaseLine
            {
                Input = line,
                Product = product,
                Unit = unit,
                QtyBase = qtyBase,
                BatchNo = batchNo,
                ExpiryDate = expiryDate,
                ExpiryYm = expiryYm,
                CostPaisa = costPaisa,
                RetailPaisa = retailPaisa,
                GrossPaisa = LineAmount(line, qtyBase)
            });
        }
        return planned;
    }

    /// <summary>
    /// Allocates the header discount by gross line value with deterministic largest-remainder
    /// rounding. The shares add up exactly to the entered discount; sample lines have zero weight.
    /// </summary>
    private static (long SubtotalPaisa, long TotalPaisa) ApplyDiscount(
        List<PreparedPurchaseLine> lines, long discountPaisa)
    {
        if (discountPaisa < 0)
            throw new ValidationException("Supplier discount cannot be negative.");

        long subtotal = 0;
        foreach (var line in lines) subtotal = checked(subtotal + line.GrossPaisa);
        if (discountPaisa > subtotal)
            throw new ValidationException("Supplier discount cannot be greater than the purchase subtotal.");

        var shares = new long[lines.Count];
        if (discountPaisa > 0)
        {
            var fractions = new decimal[lines.Count];
            long assigned = 0;
            var weightTotal = (decimal)subtotal;
            for (var index = 0; index < lines.Count; index++)
            {
                if (lines[index].GrossPaisa <= 0) continue;
                var exact = (decimal)discountPaisa * lines[index].GrossPaisa / weightTotal;
                shares[index] = decimal.ToInt64(decimal.Floor(exact));
                fractions[index] = exact - shares[index];
                assigned += shares[index];
            }

            long left = discountPaisa - assigned;
            foreach (var index in Enumerable.Range(0, lines.Count)
                         .OrderByDescending(index => fractions[index]).ThenBy(index => index))
            {
                if (left <= 0) break;
                if (shares[index] >= lines[index].GrossPaisa) continue;
                shares[index]++;
                left--;
            }
            if (left != 0) throw new ValidationException("The supplier discount could not be allocated exactly.");
        }

        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            line.DiscountPaisa = shares[index];
            line.NetPaisa = line.GrossPaisa - shares[index];
            // With no discount retain the entered rate exactly. After allocation, the batch uses
            // the discounted average cost per base unit; line totals retain the exact paisa share.
            line.EffectiveCostPaisa = line.Input.IsSample || shares[index] == 0
                ? line.CostPaisa
                : Calc.Round((double)line.NetPaisa / line.QtyBase);
        }
        return (subtotal, subtotal - discountPaisa);
    }

    private static PurchasePaymentPlan PaymentAmounts(SupplierCreditRow supplier, long totalPaisa, long paidPaisa)
    {
        var due = Math.Max(0, totalPaisa - paidPaisa);
        var advance = Math.Max(0, paidPaisa - totalPaisa);
        var newBalance = supplier.BalancePaisa + totalPaisa - paidPaisa;
        var supplierAdvance = Math.Max(0, -newBalance);
        var oldAdvance = Math.Max(0, -supplier.BalancePaisa);
        return new PurchasePaymentPlan
        {
            DuePaisa = due,
            AdvancePaisa = advance,
            NewBalancePaisa = newBalance,
            SupplierAdvancePaisa = supplierAdvance,
            AdvanceIncrease = Math.Max(0, supplierAdvance - oldAdvance)
        };
    }

    private static void AddAdvanceWarning(List<string> warnings, SupplierCreditRow supplier, PurchasePaymentPlan payment)
    {
        if (payment.SupplierAdvancePaisa > 0)
        {
            warnings.Add(supplier.Name + " has a supplier advance of "
                + Money.Format(payment.SupplierAdvancePaisa) + " after this purchase. The full payment was kept; nothing was clamped.");
        }
        else if (payment.AdvancePaisa > 0)
        {
            warnings.Add(Money.Format(payment.AdvancePaisa) + " was paid above this bill and applied to the supplier's existing balance; nothing was clamped.");
        }
    }

    private ServiceResult<PurchaseResult> Save(SqliteConnection connection, PurchaseInput input, User user)
    {
        var supplier = ReadSupplier(connection, input.SupplierId);
        var warnings = new List<string>();
        var planned = PlanLines(connection, input, warnings);
        var (subtotalPaisa, totalPaisa) = ApplyDiscount(planned, input.DiscountPaisa);
        var selection = SelectPayment(input, totalPaisa);
        RequireOnlineFunds(connection, selection);
        var shifts = new ShiftService(_db, _audit, _permissions, _log, settings: _settings);
        var cashWarning = RequireCashFunds(connection, selection, user, shifts);

        // The full amount actually paid is retained. Due and advance are separate, non-negative
        // parts of the header identity: paid + due - advance = total.
        var paid = selection.PaidPaisa;
        var payment = PaymentAmounts(supplier, totalPaisa, paid);
        var creditReview = ReviewSupplierCredit(supplier, totalPaisa, paid);
        if (creditReview.Error is not null) throw new ValidationException(creditReview.Error);
        AdvancePolicy.RequireSupplierPurchaseAdvance(_settings, payment.AdvanceIncrease,
            Math.Max(0, -supplier.BalancePaisa));
        if (creditReview.Warning is not null) warnings.Add(creditReview.Warning);
        AddAdvanceWarning(warnings, supplier, payment);
        if (cashWarning is not null) warnings.Add(cashWarning);

        // Re-read the drawer immediately before the first purchase/payment write. The write
        // transaction is immediate, but this keeps the final cash-write door guarded as well.
        RequireCashFunds(connection, selection, user, shifts);

        var method = selection.Method;
        var cashShiftId = selection.CashPaisa > 0
            ? CashShiftGuard.RequireOpenShift(_db, connection, "cash-paid purchase", selection.CashPaisa)
            : (int?)null;

        var invoiceNo = CleanInvoiceNumber(input.SupplierInvoiceNo);
        RequireUniqueInvoice(connection, input.SupplierId, invoiceNo);
        var stamp = Clock.Now();
        var code = _numbering.Take(connection, "purchase");
        var billDate = input.SupplierInvoiceDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? stamp;

        _db.Execute(connection, @"
INSERT INTO purchases(code, supplier_id, supplier_invoice_no, date, subtotal_paisa, discount_paisa,
                      total_paisa, paid_paisa, due_paisa, advance_paisa, payment_method, notes, user_id, created_at)
VALUES(@code, @supplierId, @invoiceNo, @date, @subtotal, @discount, @total, @paid, @due, @advance,
       @paymentMethod, @notes, @userId, @createdAt);",
            new
            {
                code,
                supplierId = input.SupplierId,
                invoiceNo,
                date = billDate,
                subtotal = subtotalPaisa,
                discount = input.DiscountPaisa,
                total = totalPaisa,
                paid,
                due = payment.DuePaisa,
                advance = payment.AdvancePaisa,
                paymentMethod = method,
                notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim(),
                userId = user.Id,
                createdAt = stamp
            });

        var purchaseId = (int)_db.NextId(connection);

        // The owner's own purchase questions (Portion 18): validated and stored in the same
        // transaction as the purchase, so a missing required answer refuses the whole post.
        var purchaseFields = new CustomFieldService(_db, _audit, _permissions, _log);
        var purchaseAnswers = purchaseFields.SaveNewRecordValuesInTransaction(
            connection, user, CustomFieldEntity.Purchase, purchaseId, input.CustomAnswers);
        if (!purchaseAnswers.Ok) throw new ValidationException(purchaseAnswers.Error ?? "The purchase's extra answers could not be saved.");

        double totalUnits = 0;
        foreach (var line in planned)
        {
            var inputLine = line.Input;
            var product = line.Product;
            StockPolicy.RequireProductActive(_db, connection, product.Id);
            var costPaisa = line.EffectiveCostPaisa;
            var retailPaisa = line.RetailPaisa;

            _db.Execute(connection, @"
INSERT INTO batches(product_id, batch_no, expiry_date, expiry_ym, qty_base, cost_paisa, retail_paisa,
                    is_sample, supplier_id, purchase_id, active, created_at)
VALUES(@productId, @batchNo, @expiryDate, @expiryYm, @qty, @cost, @retail,
       @isSample, @supplierId, @purchaseId, 1, @at);",
                new
                {
                    productId = product.Id,
                    batchNo = line.BatchNo,
                    expiryDate = line.ExpiryDate.Length == 0 ? null : line.ExpiryDate,
                    expiryYm = line.ExpiryYm.Length == 0 ? null : line.ExpiryYm,
                    qty = line.QtyBase,
                    cost = costPaisa,
                    retail = retailPaisa,
                    isSample = inputLine.IsSample ? 1 : 0,
                    supplierId = input.SupplierId,
                    purchaseId,
                    at = stamp
                });

            var batchId = (int)_db.NextId(connection);
            var allocation = _locations.PlanIncoming(connection, product.Id, batchId, line.QtyBase,
                inputLine.BinId, "purchase");

            _db.Execute(connection, @"
INSERT INTO purchase_items(purchase_id, product_id, batch_id, bin_id, qty_entered, unit, qty_base,
                           cost_paisa, retail_paisa, line_total_paisa, discount_paisa, batch_no, expiry_date)
VALUES(@purchaseId, @productId, @batchId, @binId, @qtyEntered, @unit, @qtyBase,
       @cost, @retail, @lineTotal, @discount, @batchNo, @expiryDate);",
                new
                {
                    purchaseId,
                    productId = product.Id,
                    batchId,
                    binId = allocation.BinId,
                    qtyEntered = inputLine.Quantity,
                    unit = line.Unit,
                    qtyBase = line.QtyBase,
                    cost = costPaisa,
                    retail = retailPaisa,
                    lineTotal = line.NetPaisa,
                    discount = line.DiscountPaisa,
                    batchNo = line.BatchNo,
                    expiryDate = line.ExpiryDate.Length == 0 ? null : line.ExpiryDate
                });
            var purchaseItemId = (int)_db.NextId(connection);
            _locations.CaptureIncoming(connection, allocation, batchAlreadyIncludesQuantity: true);
            _locations.WriteIncomingLocation(connection, allocation);

            _db.Execute(connection, @"
INSERT INTO stock_movements(product_id, batch_id, type, qty_base, note, user_id, created_at)
VALUES(@productId, @batchId, @type, @qty, @note, @userId, @at);",
                new
                {
                    productId = product.Id,
                    batchId,
                    type = inputLine.IsSample ? "sample" : "purchase",
                    qty = line.QtyBase,
                    note = inputLine.IsSample ? $"Sample {code}" : $"Purchase {code}",
                    userId = user.Id,
                    at = stamp
                });
            _locations.Record(connection, allocation, user, purchaseId, purchaseItemId, code, stamp);

            totalUnits += line.QtyBase;
            // Purchase B: the line and its batch keep this delivery's own per-piece retail.
            // Product master is a default for a new entry, never a side effect of posting a bill.
        }

        // One balance update is exactly opening + net bill - full payment. A negative result is a
        // supplier advance, not a clamped payment or a lost rupee.
        _db.Execute(connection,
            "UPDATE suppliers SET balance_paisa = balance_paisa + @total - @paid WHERE id = @id;",
            new { total = totalPaisa, paid, id = input.SupplierId });

        foreach (var part in selection.Parts.Where(part =>
                     part.AmountPaisa > 0 &&
                     (part.Route == PaymentRoutes.Cash || part.Route == PaymentRoutes.Online)))
        {
            var partMethod = part.Route;
            if (partMethod == PaymentRoutes.Online)
            {
                var sent = new OnlineLedgerService(_db, _audit, _log).Write(connection, user,
                    new OnlineLedgerService.Line
                    {
                        Tag = part.WalletId ?? string.Empty, Direction = "out", Cause = "purchase",
                        AmountPaisa = part.AmountPaisa, TransactionRef = part.TransactionRef,
                        PurchaseId = purchaseId, SupplierId = supplier.Id, Date = stamp, Note = $"Purchase {code}",
                        ShiftId = CashShiftGuard.CurrentOpenShiftId(_db, connection)
                    });
                if (!sent.Ok) throw new ValidationException(_permissions.Can(user, Modules.Cash)
                    ? sent.Error ?? "The wallet payment could not be recorded."
                    : "The wallet payment could not be recorded. Check the selected wallet with the owner.");
            }

            // Each actual part has its own payment row. Credit parts are deliberately absent:
            // they increase the supplier payable, not the drawer or a wallet.
            _db.Execute(connection, @"
INSERT INTO payments(date, method, amount_paisa, purchase_id, supplier_id, user_id, note, shift_id)
VALUES(@at, @method, @amount, @purchaseId, @supplierId, @userId, @note, @shiftId);",
                new
                {
                    at = stamp,
                    method = partMethod,
                    amount = part.AmountPaisa,
                    purchaseId,
                    supplierId = input.SupplierId,
                    userId = user.Id,
                    note = $"Purchase {code}",
                    shiftId = partMethod == PaymentRoutes.Cash ? cashShiftId : null
                });
        }

        // The method is logged only when money actually moved; with nothing paid there is no
        // payment row, so writing "cash" would invent a drawer movement that never happened.
        var auditValue = paid > 0
            ? "(" + code + " from " + supplier.Name + ": total " + totalPaisa + ", paid " + paid
                + " by " + method + ", lines " + input.Lines.Count + ")"
            : "(" + code + " from " + supplier.Name + ": total " + totalPaisa + ", paid " + paid
                + ", lines " + input.Lines.Count + ")";

        _audit.Record(connection, user, "Purchases", "purchase_create", "purchases", purchaseId.ToString(),
            newValue: auditValue,
            details: "subtotal " + subtotalPaisa + ", discount " + input.DiscountPaisa
                + ", due " + payment.DuePaisa + ", advance " + payment.AdvancePaisa
                + ", supplier advance " + payment.SupplierAdvancePaisa
                + ", overpaid: " + (payment.AdvancePaisa > 0 ? "true" : "false"));

        return ServiceResult<PurchaseResult>.Success(new PurchaseResult
        {
            PurchaseId = purchaseId,
            Code = code,
            SupplierName = supplier.Name,
            PaymentMethod = method,
            Lines = planned.Select(line => new PurchaseResultLine
            {
                ProductId = line.Product.Id,
                ProductName = line.Product.Name,
                Quantity = line.Input.Quantity,
                Unit = line.Unit,
                BatchNo = line.BatchNo,
                ExpiryDate = line.ExpiryDate,
                IsSample = line.Input.IsSample
            }).ToList(),
            PaymentParts = selection.Parts.Select(part => new PaymentPart
            {
                Route = part.Route,
                AmountPaisa = part.AmountPaisa,
                WalletId = part.WalletId,
                TransactionRef = part.TransactionRef
            }).ToList(),
            SubtotalPaisa = subtotalPaisa,
            DiscountPaisa = input.DiscountPaisa,
            TotalPaisa = totalPaisa,
            PaidPaisa = paid,
            DuePaisa = payment.DuePaisa,
            AdvancePaisa = payment.AdvancePaisa,
            SupplierAdvancePaisa = payment.SupplierAdvancePaisa,
            Units = totalUnits,
            Warnings = warnings
        }, warnings.ToArray());
    }

    /// <summary>Strict route normalization: unknown or blank routes never become cash.</summary>
    private static string NormalizePaidMethod(string? method)
    {
        var route = PaymentRoutes.Normalize(method);
        if (route is not null) return route;
        var shown = string.IsNullOrWhiteSpace(method) ? "<blank>" : method.Trim();
        throw new ValidationException("Unknown purchase payment route '" + shown +
            "'. Choose cash, online, credit, or split; no cash fallback is allowed.");
    }

    /// <summary>
    /// Selects the actual purchase payment parts. Direct cash/online must cover this bill; an
    /// excess keeps the existing advance behavior. A split uses the owner's rule: Cash and Online
    /// stay manual, one wallet is required per split, and only a missing Credit remainder is filled
    /// automatically. An entered Credit part is never rewritten.
    /// </summary>
    private static PurchasePaymentSelection SelectPayment(PurchaseInput input, long totalPaisa)
    {
        if (input.PaidPaisa < 0)
            throw new ValidationException("Paid amount cannot be negative.");
        var route = NormalizePaidMethod(input.PaidMethod);
        var supplied = input.PaymentParts ?? new List<PaymentPart>();
        if (route != PaymentRoutes.Split && supplied.Count > 0)
            throw new ValidationException("A direct " + route +
                " purchase must not contain split parts; choose split instead.");

        if (route == PaymentRoutes.Split)
        {
            var canonical = new PaymentPlan
            {
                Route = PaymentRoutes.Split,
                TotalPaisa = totalPaisa,
                WalletId = input.WalletTag,
                Parts = supplied
            };
            var validation = PaymentPlanValidator.Validate(canonical, options: new PaymentPlanOptions
            {
                AutoFillCredit = true,
                SingleWallet = true
            });
            if (!validation.IsValid || !validation.CanPost)
            {
                var errors = new List<string>(validation.Errors);
                var hasEnteredCredit = supplied.Any(part => part is not null &&
                    string.Equals(part.Route, PaymentRoutes.Credit, StringComparison.OrdinalIgnoreCase));
                if (validation.RemainingPaisa > 0 && totalPaisa > 0)
                {
                    errors.Insert(0, "Split parts are short by " + Money.Format(validation.RemainingPaisa)
                        + (hasEnteredCredit
                            ? ". Increase the entered Credit part; it is never silently rewritten."
                            : ". Leave Credit blank to fill the remainder automatically, or enter it explicitly."));
                }
                else if (validation.RemainingPaisa < 0)
                {
                    errors.Insert(0, "Split parts are over by " + Money.Format(-validation.RemainingPaisa)
                        + ". Reduce the entered parts before saving.");
                }
                if (errors.Count == 0)
                    errors.Add("Split parts must equal the bill total.");
                throw new ValidationException(string.Join(Environment.NewLine, errors));
            }

            var paid = validation.Parts
                .Where(part => part.Route == PaymentRoutes.Cash || part.Route == PaymentRoutes.Online)
                .Sum(part => part.AmountPaisa);
            if (input.PaidPaisa != paid)
                throw new ValidationException("Paid amount must equal the cash and online parts of this split purchase.");
            return new PurchasePaymentSelection
            {
                Method = PaymentRoutes.Split,
                PaidPaisa = paid,
                CashPaisa = validation.Parts.Where(part => part.Route == PaymentRoutes.Cash).Sum(part => part.AmountPaisa),
                OnlinePaisa = validation.Parts.Where(part => part.Route == PaymentRoutes.Online).Sum(part => part.AmountPaisa),
                CreditPaisa = validation.Parts.Where(part => part.Route == PaymentRoutes.Credit).Sum(part => part.AmountPaisa),
                Parts = validation.Parts.ToList()
            };
        }

        if (route == PaymentRoutes.Credit)
        {
            if (input.PaidPaisa != 0)
                throw new ValidationException("A credit purchase has no cash or online payment; set Paid amount to zero.");
            if (!string.IsNullOrWhiteSpace(input.WalletTag))
                throw new ValidationException("Wallet id is allowed only on an online payment.");
            return new PurchasePaymentSelection
            {
                Method = PaymentRoutes.Credit,
                PaidPaisa = 0,
                CreditPaisa = totalPaisa,
                Parts = new List<PaymentPart>
                {
                    new() { Route = PaymentRoutes.Credit, AmountPaisa = totalPaisa }
                }
            };
        }

        // A direct cash/online payment may cover or exceed this bill, but may not silently
        // leave part of it on the supplier account. Use Split for partial credit or Credit
        // for a full-credit purchase. The excess/advance behavior remains unchanged.
        if ((route == PaymentRoutes.Cash || route == PaymentRoutes.Online) && input.PaidPaisa < totalPaisa)
        {
            throw new ValidationException(route + " payment is short by " + Money.Format(totalPaisa - input.PaidPaisa)
                + ". For part credit use Split. For full credit use Credit. Nothing was saved.");
        }

        // A zero-paid direct purchase has no money movement and therefore needs no wallet row.
        // Positive cash/online payments go through the same direct validator as a sale.
        if (input.PaidPaisa == 0)
        {
            if (route == PaymentRoutes.Cash && !string.IsNullOrWhiteSpace(input.WalletTag))
                throw new ValidationException("Wallet id is allowed only on an online payment.");
            return new PurchasePaymentSelection { Method = route, PaidPaisa = 0 };
        }

        var direct = new PaymentPlan
        {
            Route = route,
            TotalPaisa = input.PaidPaisa,
            // Do not discard an explicitly supplied wallet on a non-online route; the shared
            // validator rejects that ambiguous input rather than silently changing its meaning.
            WalletId = input.WalletTag
        };
        var directValidation = PaymentPlanValidator.Validate(direct);
        if (!directValidation.IsValid)
            throw new ValidationException(string.Join(Environment.NewLine, directValidation.Errors));
        var directPart = directValidation.Parts.Single();
        return new PurchasePaymentSelection
        {
            Method = route,
            PaidPaisa = input.PaidPaisa,
            CashPaisa = route == PaymentRoutes.Cash ? input.PaidPaisa : 0,
            OnlinePaisa = route == PaymentRoutes.Online ? input.PaidPaisa : 0,
            Parts = new List<PaymentPart> { directPart }
        };
    }

    /// <summary>
    /// Refuse a cash purchase that would take the drawer below zero. The check uses the same
    /// ShiftService arithmetic as the drawer page and is repeated in the posting transaction.
    /// A purchase-only operator is never given the drawer amount; if access is insufficient, the
    /// refusal asks an authorized Cash user to check it instead of disclosing the balance.
    /// </summary>
    private string? RequireCashFunds(
        SqliteConnection connection,
        PurchasePaymentSelection selection,
        User user,
        ShiftService shifts)
    {
        if (selection.CashPaisa <= 0) return null;

        const string confirmationError = "The cash payment could not be confirmed with the current Cash / shifts access. "
            + "Ask an authorized user to check the drawer; nothing was saved.";
        var canReadCash = _permissions.Can(user, Modules.Cash);
        long available;
        try
        {
            CashShiftGuard.RequireOpenShift(_db, connection, "cash-paid purchase", selection.CashPaisa);
            var shift = shifts.OpenDrawerFor(connection)
                ?? throw new ValidationException("The open cash drawer could not be read. Nothing was saved.");
            available = shifts.ExpectedFor(connection, shift);
        }
        catch (ValidationException) when (!canReadCash)
        {
            // Do not disclose the drawer state, its owner, or its balance to a purchase-only user.
            throw new ValidationException(confirmationError);
        }

        if (selection.CashPaisa > available)
        {
            if (!canReadCash) throw new ValidationException(confirmationError);
            throw new ValidationException(
                "Cash wallet has " + Money.Format(available) + " available, but "
                + Money.Format(selection.CashPaisa) + " is required for this purchase. "
                + "The shortfall is " + Money.Format(selection.CashPaisa - available)
                + ". Cash can never become negative; nothing was saved.");
        }

        return canReadCash
            ? null
            : "Drawer balance is not visible. Confirm the cash payment before continuing.";
    }

    /// <summary>
    /// Check every online part before the purchase writes anything. Multiple parts using one
    /// wallet are checked together, so the second part cannot silently overdraw the wallet after
    /// the first part has already been recorded. The final ledger write remains a second guard
    /// against a concurrent balance change.
    /// </summary>
    private void RequireOnlineFunds(SqliteConnection connection, PurchasePaymentSelection selection)
    {
        var onlineParts = selection.Parts
            .Where(part => part.Route == PaymentRoutes.Online && part.AmountPaisa > 0)
            .GroupBy(part => (part.WalletId ?? string.Empty).Trim().ToLowerInvariant());
        var book = new OnlineLedgerService(_db, _audit, _log);
        foreach (var group in onlineParts)
        {
            if (group.Key.Length == 0) continue; // The payment validator names the missing wallet.
            var required = group.Aggregate(0L, (sum, part) => checked(sum + part.AmountPaisa));
            var available = book.BalancePaisa(connection, group.Key);
            if (available >= required) continue;
            var wallet = group.First().WalletId?.Trim() ?? group.Key;
            throw new ValidationException("Wallet '" + wallet + "' has " + Money.Format(available)
                + " available, but " + Money.Format(required) + " is required for this purchase. "
                + "The shortfall is " + Money.Format(required - available)
                + ". Move money into the wallet first; nothing was saved.");
        }
    }

    private sealed class PurchasePaymentSelection
    {
        public string Method { get; set; } = PaymentRoutes.Cash;
        public long PaidPaisa { get; set; }
        public long CashPaisa { get; set; }
        public long OnlinePaisa { get; set; }
        public long CreditPaisa { get; set; }
        public List<PaymentPart> Parts { get; set; } = new();
    }

    private sealed class PreparedPurchaseLine
    {
        public PurchaseLineInput Input { get; set; } = new();
        public ProductRow Product { get; set; } = new();
        public string Unit { get; set; } = "box";
        public double QtyBase { get; set; }
        public string BatchNo { get; set; } = string.Empty;
        public string ExpiryDate { get; set; } = string.Empty;
        public string ExpiryYm { get; set; } = string.Empty;
        public long CostPaisa { get; set; }
        public long EffectiveCostPaisa { get; set; }
        public long RetailPaisa { get; set; }
        public long GrossPaisa { get; set; }
        public long DiscountPaisa { get; set; }
        public long NetPaisa { get; set; }
    }

    private sealed class PurchasePaymentPlan
    {
        public long DuePaisa { get; set; }
        public long AdvancePaisa { get; set; }
        public long NewBalancePaisa { get; set; }
        public long SupplierAdvancePaisa { get; set; }
        public long AdvanceIncrease { get; set; }
    }

    private sealed class SupplierCreditRow
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public long BalancePaisa { get; set; }
        public long CreditLimitPaisa { get; set; }
    }

    private sealed class PurchaseRateLine
    {
        public int PurchaseId { get; set; }
        public string Code { get; set; } = string.Empty;
        public long CostPaisa { get; set; }
        public long RetailPaisa { get; set; }
    }

    private sealed class PurchaseInvoiceHeader
    {
        public string Code { get; set; } = string.Empty;

        public string? SupplierInvoiceNo { get; set; }

        public string? Date { get; set; }

        public long SubtotalPaisa { get; set; }

        public long DiscountPaisa { get; set; }

        public long TotalPaisa { get; set; }

        public long PaidPaisa { get; set; }

        public long DuePaisa { get; set; }

        public long AdvancePaisa { get; set; }

        public string SupplierName { get; set; } = string.Empty;
    }

    private sealed class ProductRow
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string BaseUnit { get; set; } = "tablet";

        public int BoxStrips { get; set; }

        public int StripTablets { get; set; }

        public long CostPaisa { get; set; }

        public long RetailPaisa { get; set; }
    }
}
