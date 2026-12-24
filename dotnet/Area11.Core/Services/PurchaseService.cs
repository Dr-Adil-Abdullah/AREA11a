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
                var content = System.Text.Json.JsonSerializer.Serialize(new
                {
                    input.SupplierId, input.SupplierInvoiceNo, input.Notes, input.PaidPaisa,
                    Method = identityMethod, input.Lines,
                    Answers = input.CustomAnswers.OrderBy(pair => pair.Key)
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

    /// <summary>Supplier limits cap newly unpaid purchase value; prior over-limit balances are never rewritten.</summary>
    private static (string? Error, string? Warning) ReviewSupplierCredit(
        SupplierCreditRow supplier, long totalPaisa, long paidPaisa)
    {
        var limit = supplier.CreditLimitPaisa;
        if (limit <= 0 || totalPaisa <= 0) return (null, null);

        var paid = Math.Clamp(paidPaisa, 0, totalPaisa);
        var newCredit = totalPaisa - paid;
        var payableAfter = (decimal)supplier.BalancePaisa + newCredit;
        if (newCredit > 0 && payableAfter > limit)
        {
            var minimumPaid = (long)Math.Clamp((decimal)totalPaisa + supplier.BalancePaisa - limit,
                0m, totalPaisa);
            return (supplier.Name + "'s supplier credit limit is " + Money.Format(limit)
                + ". Pay at least " + Money.Format(minimumPaid)
                + " now by cash or online, or reduce the purchase; nothing was saved.", null);
        }

        if (newCredit == 0 && supplier.BalancePaisa > limit)
            return (null, "The existing payable remains above the supplier credit limit. This purchase adds no unpaid amount.");
        if (newCredit == 0 && supplier.BalancePaisa == limit)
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
            var total = input.Lines.Sum(line => LineAmount(line, BaseQuantity(ReadProduct(connection, line.ProductId),
                (line.Unit ?? "box").Trim().ToLowerInvariant(), line.Quantity)));
            var paid = Math.Clamp(input.PaidPaisa, 0, total);
            var credit = ReviewSupplierCredit(supplier, total, paid);
            if (credit.Error is not null) return ServiceResult.Fail(credit.Error);

            var warnings = new List<string>();
            if (credit.Warning is not null) warnings.Add(credit.Warning);

            if (paid <= 0 || NormalizePaidMethod(input.PaidMethod) != "cash")
                return ServiceResult.Success(warnings.ToArray());

            // Do not disclose a shortage (or even that the till is open) to a purchase-only operator.
            if (!_permissions.Can(reader, Modules.Cash))
            {
                warnings.Add("Drawer balance is not visible. Confirm the cash payment before continuing.");
                return ServiceResult.Success(warnings.ToArray());
            }

            var shift = shifts.OpenDrawerFor(connection);
            if (shift is null)
            {
                warnings.Add("There is no open drawer. Continue with this cash purchase?");
            }
            else
            {
                var available = shifts.ExpectedFor(connection, shift);
                if (paid > available)
                    warnings.Add("Cash paid now is " + Money.Format(paid)
                        + ", but the drawer has " + Money.Format(available) + ". Continue with this purchase?");
            }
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
       p.total_paisa AS totalPaisa, p.paid_paisa AS paidPaisa, p.due_paisa AS duePaisa,
       s.name AS supplierName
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
       i.line_total_paisa AS lineTotalPaisa,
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
                    "SELECT method FROM payments WHERE purchase_id = @id LIMIT 1;",
                    new { id = purchaseId })) ?? "cash";
                Pair("Paid (" + paidMethod + ")", Money.Format(header.PaidPaisa));
                Pair("Due", Money.Format(header.DuePaisa), header.DuePaisa > 0);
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

    private ServiceResult<PurchaseResult> Save(SqliteConnection connection, PurchaseInput input, User user)
    {
        var supplier = ReadSupplier(connection, input.SupplierId);

        var stamp = Clock.Now();
        var code = _numbering.Take(connection, "purchase");
        var warnings = new List<string>();

        _db.Execute(connection, @"
INSERT INTO purchases(code, supplier_id, supplier_invoice_no, date, subtotal_paisa, discount_paisa,
                      total_paisa, paid_paisa, due_paisa, notes, user_id, created_at)
VALUES(@code, @supplierId, @invoiceNo, @date, 0, 0, 0, 0, 0, @notes, @userId, @createdAt);",
            new
            {
                code,
                supplierId = input.SupplierId,
                invoiceNo = string.IsNullOrWhiteSpace(input.SupplierInvoiceNo) ? null : input.SupplierInvoiceNo.Trim(),
                date = stamp,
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

        long totalPaisa = 0;
        double totalUnits = 0;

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
                warnings.Add($"{product.Name}: no batch number was entered.");
            }

            if (!Expiry.TryNormalize(line.Expiry, out var expiryDate, out var expiryYm))
            {
                expiryDate = string.Empty;
                expiryYm = string.Empty;
                warnings.Add($"{product.Name}: expiry '{line.Expiry}' is not valid — the batch has no expiry.");
            }

            var costPaisa = line.IsSample ? 0 : Math.Max(0, line.CostPaisa);
            var retailPaisa = line.RetailPaisa > 0 ? line.RetailPaisa : product.RetailPaisa;
            var lineTotal = LineAmount(line, qtyBase);

            _db.Execute(connection, @"
INSERT INTO batches(product_id, batch_no, expiry_date, expiry_ym, qty_base, cost_paisa, retail_paisa,
                    is_sample, supplier_id, purchase_id, active, created_at)
VALUES(@productId, @batchNo, @expiryDate, @expiryYm, @qty, @cost, @retail,
       @isSample, @supplierId, @purchaseId, 1, @at);",
                new
                {
                    productId = product.Id,
                    batchNo,
                    expiryDate = expiryDate.Length == 0 ? null : expiryDate,
                    expiryYm = expiryYm.Length == 0 ? null : expiryYm,
                    qty = qtyBase,
                    cost = costPaisa,
                    retail = retailPaisa,
                    isSample = line.IsSample ? 1 : 0,
                    supplierId = input.SupplierId,
                    purchaseId,
                    at = stamp
                });

            var batchId = (int)_db.NextId(connection);

            _db.Execute(connection, @"
INSERT INTO purchase_items(purchase_id, product_id, batch_id, qty_entered, unit, qty_base,
                           cost_paisa, retail_paisa, line_total_paisa, batch_no, expiry_date)
VALUES(@purchaseId, @productId, @batchId, @qtyEntered, @unit, @qtyBase,
       @cost, @retail, @lineTotal, @batchNo, @expiryDate);",
                new
                {
                    purchaseId,
                    productId = product.Id,
                    batchId,
                    qtyEntered = line.Quantity,
                    unit,
                    qtyBase,
                    cost = costPaisa,
                    retail = retailPaisa,
                    lineTotal,
                    batchNo,
                    expiryDate = expiryDate.Length == 0 ? null : expiryDate
                });

            _db.Execute(connection, @"
INSERT INTO stock_movements(product_id, batch_id, type, qty_base, note, user_id, created_at)
VALUES(@productId, @batchId, @type, @qty, @note, @userId, @at);",
                new
                {
                    productId = product.Id,
                    batchId,
                    type = line.IsSample ? "sample" : "purchase",
                    qty = qtyBase,
                    note = line.IsSample ? $"Sample {code}" : $"Purchase {code}",
                    userId = user.Id,
                    at = stamp
                });

            totalPaisa += lineTotal;
            totalUnits += qtyBase;

            // Purchase B: the line and its batch keep this delivery's own per-piece retail.
            // Product master is a default for a new entry, never a side effect of posting a bill.
        }

        var paid = Math.Clamp(input.PaidPaisa, 0, totalPaisa);
        var method = NormalizePaidMethod(input.PaidMethod);
        var cashShiftId = paid > 0 && method == "cash"
            ? CashShiftGuard.RequireOpenShift(_db, connection, "cash-paid purchase", paid)
            : (int?)null;
        var creditReview = ReviewSupplierCredit(supplier, totalPaisa, paid);
        if (creditReview.Error is not null) throw new ValidationException(creditReview.Error);
        if (creditReview.Warning is not null) warnings.Add(creditReview.Warning);

        _db.Execute(connection, @"
UPDATE purchases SET subtotal_paisa = @total, total_paisa = @total, paid_paisa = @paid,
                     due_paisa = @due WHERE id = @id;",
            new { total = totalPaisa, paid, due = totalPaisa - paid, id = purchaseId });

        // A supplier bill is money we owe; paying part of it now reduces the payable.
        _db.Execute(connection,
            "UPDATE suppliers SET balance_paisa = balance_paisa + @total WHERE id = @id;",
            new { total = totalPaisa, id = input.SupplierId });

        if (paid > 0)
        {
            // Phase 3 (owner, Nov 2026): the supplier is sometimes paid from the bank, and bank
            // money must not move the drawer. The drawer counts only `cash` rows, so the method
            // written here decides which till the money came from. `method` was normalized once
            // above and is reused for the payment row and wallet posting.
            if (method == "online")
            {
                if (string.IsNullOrWhiteSpace(input.WalletTag))
                    throw new ValidationException("Open the purchase, select the wallet under Paid how, then post again.");
                var sent = new OnlineLedgerService(_db, _audit, _log).Write(connection, user,
                    new OnlineLedgerService.Line
                    {
                        Tag = input.WalletTag, Direction = "out", Cause = "purchase", AmountPaisa = paid,
                        PurchaseId = purchaseId, SupplierId = supplier.Id, Date = stamp, Note = $"Purchase {code}",
                        ShiftId = CashShiftGuard.CurrentOpenShiftId(_db, connection)
                    });
                if (!sent.Ok) throw new ValidationException(_permissions.Can(user, Modules.Cash)
                    ? sent.Error ?? "The wallet payment could not be recorded."
                    : "The wallet payment could not be recorded. Check the selected wallet with the owner.");
            }
            // This is the purchase payment read by the supplier book; the wallet outflow
            // above has the same purchase_id and is not an incoming payments mirror.
            _db.Execute(connection, @"
INSERT INTO payments(date, method, amount_paisa, purchase_id, supplier_id, user_id, note, shift_id)
VALUES(@at, @method, @amount, @purchaseId, @supplierId, @userId, @note, @shiftId);",
                new
                {
                    at = stamp,
                    method,
                    amount = paid,
                    purchaseId,
                    supplierId = input.SupplierId,
                    userId = user.Id,
                    note = $"Purchase {code}",
                    shiftId = method == "cash" ? cashShiftId : null
                });

            _db.Execute(connection,
                "UPDATE suppliers SET balance_paisa = balance_paisa - @paid WHERE id = @id;",
                new { paid, id = input.SupplierId });
        }

        // The method is logged only when money actually moved; with nothing paid there is no
        // payment row, so writing "cash" would invent a drawer movement that never happened.
        var auditValue = paid > 0
            ? "(" + code + " from " + supplier.Name + ": total " + totalPaisa + ", paid " + paid
                + " by " + NormalizePaidMethod(input.PaidMethod) + ", lines " + input.Lines.Count + ")"
            : "(" + code + " from " + supplier.Name + ": total " + totalPaisa + ", paid " + paid
                + ", lines " + input.Lines.Count + ")";

        _audit.Record(connection, user, "Purchases", "purchase_create", "purchases", purchaseId.ToString(),
            newValue: auditValue);

        return ServiceResult<PurchaseResult>.Success(new PurchaseResult
        {
            PurchaseId = purchaseId,
            Code = code,
            TotalPaisa = totalPaisa,
            Units = totalUnits,
            Warnings = warnings
        }, warnings.ToArray());
    }

    /// <summary>
    /// Cash or online are the selectable purchase tenders. Anything else (including the null of
    /// an old draft) means cash, the way every earlier purchase was written; Card is rejected before this helper.
    /// </summary>
    private static string NormalizePaidMethod(string? method)
    {
        var clean = (method ?? "cash").Trim().ToLowerInvariant();
        return clean is "cash" or "online" ? clean : "cash";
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

        public long TotalPaisa { get; set; }

        public long PaidPaisa { get; set; }

        public long DuePaisa { get; set; }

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
