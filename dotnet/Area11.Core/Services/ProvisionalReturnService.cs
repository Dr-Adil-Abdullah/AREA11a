using System.Globalization;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;

namespace Area11.Core.Services;

/// <summary>
/// Rush-time (no-bill) returns, `PR-nnnn` (9.2.2, 15.5, U-33).
///
/// What happens at the counter:
///   • the customer has no paper bill and the shop is busy;
///   • the cashier takes the medicine back, puts it on the shelf at once and pays the money back;
///   • the entry gets a permanent `PR-0001` number and stays **pending** - a red badge blinks until
///     the real bill is attached;
///   • the owner/manager can attach the bill later. Attaching does **not** add the stock a second
///     time (15.5.3) and does **not** silence the alert: the alert turns amber and asks the owner
///     for a reason (15.5.4);
///   • an entry that was typed by mistake is **cancelled with a written reason** (15.5.5), and
///     cancelling takes the same stock back out of the same batch.
///
/// The honest limit of this feature, said plainly: a refund with no bill can never be checked
/// against what was paid. That is why the number is permanent, the badge does not stop blinking,
/// and only the owner can end the alert.
/// </summary>
public sealed class ProvisionalReturnService
{
    public const string StatusPending = "pending";
    public const string StatusLinked = "linked";
    public const string StatusCancelled = "cancelled";

    private const int MinimumReasonLength = 3;
    private const double QuantityEpsilon = 0.0005;

    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly NumberingService _numbering;
    private readonly PermissionService _permissions;
    private readonly LogService _log;
    private readonly SettingsService? _settings;
    private readonly OperationIdentityService? _identity;

    public ProvisionalReturnService(
        Database db,
        AuditService audit,
        NumberingService numbering,
        PermissionService permissions,
        LogService log,
        SettingsService? settings = null,
        OperationIdentityService? identity = null)
    {
        _db = db;
        _audit = audit;
        _numbering = numbering;
        _permissions = permissions;
        _log = log;
        _settings = settings;
        _identity = identity;
    }

    /// <summary>Takes the medicine back, adds it to the shelf and pays the customer out.</summary>
    public ServiceResult<ProvisionalResult> Create(ProvisionalInput input, User user, string? operationId = null)
    {
        var outcome = new TransactionOutcome();
        if (input is null)
            return new ServiceResult<ProvisionalResult> { Error = "Nothing to save.", NoCommitConfirmed = true };
        if (!_permissions.Can(user, Modules.Returns))
            return new ServiceResult<ProvisionalResult> { Error = "You do not have permission to take a return.", NoCommitConfirmed = true };

        var useIdentity = !string.IsNullOrWhiteSpace(operationId) && _identity is not null;
        if (useIdentity)
        {
            OperationIdentityService.BeginOutcome begin;
            try
            {
                begin = _identity!.BeginComposed(operationId!, OperationIdentityService.OperationProvisionalReturnCreate,
                    CanonicalContent(input), "No-bill cash return");
            }
            catch (Exception exception)
            {
                _log.Error("The no-bill return identity could not be opened.", exception);
                return new ServiceResult<ProvisionalResult> { Error = "The PR action could not be started safely. Nothing was saved.", NoCommitConfirmed = true };
            }
            if (begin.Kind == OperationIdentityBeginKind.AlreadyCommitted)
            {
                try
                {
                    var prior = System.Text.Json.JsonSerializer.Deserialize<ProvisionalResult>(begin.ResultJson ?? "null", Json.ReadOptions);
                    if (prior is not null)
                    {
                        prior.Warnings.Add("This PR was already saved earlier; it was not refunded or stocked a second time.");
                        return ServiceResult<ProvisionalResult>.Success(prior, prior.Warnings.ToArray());
                    }
                }
                catch (System.Text.Json.JsonException) { }
                return ServiceResult<ProvisionalResult>.Fail("This PR was already saved; verify its history before continuing.");
            }
            if (begin.Kind != OperationIdentityBeginKind.Proceed)
                return new ServiceResult<ProvisionalResult> { Error = begin.Error
                    ?? "An earlier PR attempt is unconfirmed. Verify PR, stock and payment history before retrying.",
                    NoCommitConfirmed = false };
        }

        try
        {
            var result = _db.Tx(connection =>
            {
                user = RequireReader(connection, user);
                return Save(connection, input, user, operationId, useIdentity);
            }, outcome);
            return result;
        }
        catch (ValidationException exception)
        {
            if (useIdentity && outcome.NoCommitConfirmed) _identity!.ObserveRolledBack(operationId!);
            return new ServiceResult<ProvisionalResult> { Error = outcome.NoCommitConfirmed ? exception.Message
                : "The PR outcome could not be confirmed. Verify its history before retrying.", NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
        catch (Exception exception)
        {
            _log.Error("The no-bill return could not be saved.", exception);
            if (useIdentity && outcome.NoCommitConfirmed) _identity!.ObserveRolledBack(operationId!);
            return new ServiceResult<ProvisionalResult> { Error = outcome.NoCommitConfirmed
                ? "The PR action was not saved; no commit was made."
                : "The PR outcome could not be confirmed. Verify its history, stock and payment before retrying.",
                NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
    }

    /// <summary>
    /// Suggests a per-selected-unit no-bill refund rate from the last ten dated, posted bills that
    /// contain this medicine. The stored bill discount is included, while the separate sale-level
    /// Extra Discount is deliberately not spread over item lines.
    /// </summary>
    public ServiceResult<ProvisionalRateQuote> QuoteRate(int productId, string? unit, User? user)
    {
        try
        {
            return _db.Read(connection =>
            {
                RequireReader(connection, user);
                var product = _db.QuerySingle<ProductRow>(connection, @"
SELECT id, name, base_unit AS baseUnit, box_strips AS boxStrips,
       strip_tablets AS stripTablets, cost_paisa AS costPaisa, retail_paisa AS retailPaisa
FROM products WHERE id = @id AND active = 1;", new { id = productId });
                if (product is null)
                    throw new ValidationException("That medicine is no longer active. Search again before setting its rate.");

                var normalizedUnit = NormalizeUnit(product, unit);
                var unitsPerSelected = PerUnit(product, normalizedUnit);
                return ServiceResult<ProvisionalRateQuote>.Success(
                    BuildRateQuote(connection, product, unitsPerSelected));
            });
        }
        catch (ValidationException exception)
        {
            return ServiceResult<ProvisionalRateQuote>.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("The no-bill return rate could not be checked.", exception);
            return ServiceResult<ProvisionalRateQuote>.Fail("The current no-bill rate and price ceiling could not be checked.");
        }
    }

    private static string CanonicalContent(ProvisionalInput input) =>
        System.Text.Json.JsonSerializer.Serialize(new
        {
            name = (input.CustomerName ?? string.Empty).Trim(),
            phone = NormalizePhone(input.Phone),
            reason = (input.Reason ?? string.Empty).Trim(),
            notes = (input.Notes ?? string.Empty).Trim(),
            lines = (input.Lines ?? new List<ProvisionalLineInput>())
                .Select(line => new { line.ProductId, qty = line.QtyEntered.ToString("R", CultureInfo.InvariantCulture),
                    line.RatePaisa, unit = (line.Unit ?? string.Empty).Trim().ToLowerInvariant() })
                .OrderBy(line => line.ProductId).ThenBy(line => line.unit, StringComparer.Ordinal)
        }, Json.WriterOptions);

    private static string NormalizePhone(string? phone) =>
        new((phone ?? string.Empty).Where(char.IsDigit).ToArray());

    /// <summary>The blinking list and related actions require current Returns access.</summary>
    public ServiceResult CheckAccess(User? user, bool decision = false)
    {
        try
        {
            _db.Read(connection => decision ? RequireDecider(connection, user) : RequireReader(connection, user));
            return ServiceResult.Success();
        }
        catch (ValidationException exception) { return ServiceResult.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("PR access could not be checked.", exception);
            return ServiceResult.Fail("Current PR access could not be checked.");
        }
    }

    public ServiceResult<List<ProvisionalRow>> Page(User? user)
    {
        try
        {
            return _db.Read(connection =>
            {
                RequireReader(connection, user);
                return ServiceResult<List<ProvisionalRow>>.Success(ReadRows(connection, string.Empty));
            });
        }
        catch (ValidationException exception) { return ServiceResult<List<ProvisionalRow>>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The PR page could not be loaded.", exception);
            return ServiceResult<List<ProvisionalRow>>.Fail("PR entries could not be loaded; this is not a confirmed empty list.");
        }
    }

    // Legacy list-shaped accessors are fail-closed; UI must use the explicit Page verdict.
    public List<ProvisionalRow> Pending(User? user = null) =>
        Page(user).Value?.Where(row => row.IsPending).ToList() ?? new List<ProvisionalRow>();

    public List<ProvisionalRow> History(User? user = null) =>
        Page(user).Value ?? new List<ProvisionalRow>();

    /// <summary>One entry by its permanent code (PR-0001), for the receipt.</summary>
    public ProvisionalRow? Get(string? code, User? user = null)
    {
        var clean = (code ?? string.Empty).Trim();
        if (clean.Length == 0)
        {
            return null;
        }

        try
        {
            return _db.Read(connection =>
            {
                RequireReader(connection, user);
                return ReadRows(connection, "WHERE upper(p.code) = upper(@code)", new { code = clean }).FirstOrDefault();
            });
        }
        catch (Exception exception)
        {
            _log.Error("The no-bill return " + clean + " could not be read.", exception);
            return null;
        }
    }

    public List<string> Lines(int provisionalId, User? user = null)
    {
        try
        {
            return _db.Read(connection =>
            {
                RequireReader(connection, user);
                if (LoadOne(connection, provisionalId) is null) throw new ValidationException("That PR was not found.");
                return ReadLines(connection, provisionalId);
            });
        }
        catch (Exception exception)
        {
            _log.Error("PR lines could not be read.", exception);
            return new List<string>();
        }
    }

    /// <summary>Authorized header AND lines, explicit failure; never compose a partial slip.</summary>
    public ServiceResult<ProvisionalReceiptData> ReadReceipt(string? code, User? user)
    {
        try
        {
            return _db.Read(connection =>
            {
                RequireReader(connection, user);
                var clean = (code ?? string.Empty).Trim();
                if (clean.Length == 0) throw new ValidationException("There is no PR number to print.");
                var row = ReadRows(connection, "WHERE upper(p.code) = upper(@code)", new { code = clean }).FirstOrDefault()
                    ?? throw new ValidationException("That no-bill return was not found.");
                var lines = ReadLines(connection, row.Id);
                if (lines.Count == 0 || lines.Count != row.ItemCount)
                    throw new ValidationException("The PR slip is incomplete. Refresh and verify the entry before printing.");
                return ServiceResult<ProvisionalReceiptData>.Success(new ProvisionalReceiptData { Row = row, Lines = lines });
            });
        }
        catch (ValidationException exception) { return ServiceResult<ProvisionalReceiptData>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The PR slip data could not be read.", exception);
            return ServiceResult<ProvisionalReceiptData>.Fail("The complete PR slip could not be read.");
        }
    }

    private List<string> ReadLines(SqliteConnection connection, int provisionalId)
    {
        var rows = _db.Query<LineRow>(connection, @"
SELECT i.qty_entered AS qtyEntered, i.unit_entered AS unitEntered, i.qty_base AS qtyBase,
       i.unit_rate_paisa AS unitRatePaisa, i.refund_paisa AS refundPaisa, pr.name AS productName
FROM provisional_items i
JOIN products pr ON pr.id = i.product_id
WHERE i.provisional_id = @id
ORDER BY i.id;", new { id = provisionalId });
        return rows.Select(row => row.UnitRatePaisa > 0
            ? $"{Qty.Format(row.QtyEntered)} {Packs.Display(row.UnitEntered)} @ {Money.Format(row.UnitRatePaisa)} = {Money.Format(row.RefundPaisa)} - {row.ProductName}"
            : $"{Qty.Format(row.QtyEntered)} {Packs.Display(row.UnitEntered)} - {row.ProductName}").ToList();
    }

    /// <summary>
    /// Attaches the real bill (15.5.3). Owner or manager only. **No stock or payment change** - both
    /// happened when the customer came back. The new rows allocate that original quantity and money
    /// to real sale lines, so a later RET cannot return the same goods or bill value again.
    ///
    /// A v0.35.7 link had only a header. It can be attached to the SAME bill once more to create the
    /// missing allocations; another normal return is blocked until that repair is complete. The
    /// alert deliberately stays, in amber, until the owner writes a reason (15.5.4).
    /// </summary>
    public ServiceResult Link(int provisionalId, string? saleCode, User user)
    {
        var outcome = new TransactionOutcome();
        if (!CanClose(user))
        {
            return new ServiceResult { Error = "Only the owner or a manager can attach the bill.", NoCommitConfirmed = true };
        }

        var clean = (saleCode ?? string.Empty).Trim();
        if (clean.Length == 0)
        {
            return new ServiceResult { Error = "Type the bill number, for example INV-0001.", NoCommitConfirmed = true };
        }

        try
        {
            return _db.Tx(connection =>
            {
                user = RequireDecider(connection, user);
                var row = LoadOne(connection, provisionalId);

                if (row is null)
                {
                    throw new ValidationException("That no-bill return was not found.");
                }

                var pending = string.Equals(row.Status, StatusPending, StringComparison.OrdinalIgnoreCase);
                var oldLink = string.Equals(row.Status, StatusLinked, StringComparison.OrdinalIgnoreCase)
                    && row.LinkedExpectedPaisa is null;

                if (!pending && !oldLink)
                {
                    throw new ValidationException(
                        "This entry is already " + row.Status + "; only a pending entry or an old unreconciled link can be attached.");
                }

                var sale = _db.QuerySingle<SaleIdentityRow>(connection,
                    "SELECT id, code, customer_id AS customerId FROM sales WHERE upper(code) = upper(@code);", new { code = clean });

                if (sale is null)
                {
                    throw new ValidationException("No bill found with the number " + clean + ".");
                }
                SaleExceptionService.RequireSaleNotDisputed(_db, connection, sale.Id);

                if (oldLink && row.LinkedSaleId is int previousSaleId && previousSaleId != sale.Id)
                {
                    throw new ValidationException(
                        row.Code + " is already attached to " + (row.LinkedCode ?? "another bill") +
                        ". Reconcile it against that same bill; do not move its history.");
                }

                var existingAllocations = Convert.ToInt64(_db.Scalar(connection, @"
SELECT COUNT(1)
FROM provisional_return_allocations a
JOIN provisional_items i ON i.id = a.provisional_item_id
WHERE i.provisional_id = @id;", new { id = provisionalId }) ?? 0L);

                if (existingAllocations > 0)
                {
                    throw new ValidationException(
                        row.Code + " already has sale-line allocations. Its reconciliation was not changed.");
                }

                var provisionalItems = _db.Query<ReconcileItem>(connection, @"
SELECT i.id, i.product_id AS productId, CAST(i.qty_base AS REAL) AS qtyBase, i.refund_paisa AS refundPaisa,
       p.name AS name
FROM provisional_items i
JOIN products p ON p.id = i.product_id
WHERE i.provisional_id = @id
ORDER BY i.id;", new { id = provisionalId });

                if (provisionalItems.Count == 0)
                {
                    throw new ValidationException(row.Code + " has no medicine lines to reconcile.");
                }

                if (provisionalItems.Sum(item => item.RefundPaisa) != row.RefundPaisa)
                {
                    throw new ValidationException(
                        row.Code + ": its line refunds do not add up to its payment. Nothing was linked; the entry needs an audited correction.");
                }

                var saleLines = ReadReconciliationSaleLines(connection, sale.Id);
                var plan = Reconcile(provisionalItems, saleLines);
                var stamp = Clock.Now();

                foreach (var line in plan.Lines)
                {
                    _db.Execute(connection, @"
INSERT INTO provisional_return_allocations(
    provisional_item_id, sale_item_id, qty_base, expected_refund_paisa, refund_paisa, created_at)
VALUES(@provisionalItemId, @saleItemId, @qtyBase, @expected, @refund, @at);",
                        new
                        {
                            // Dapper/Microsoft.Data.Sqlite binds these names exactly. Anonymous-member
                            // shorthand would expose ProvisionalItemId/SaleItemId instead and SQLite
                            // would reject the command before writing any allocation.
                            provisionalItemId = line.ProvisionalItemId,
                            saleItemId = line.SaleItemId,
                            qtyBase = line.QtyBase,
                            expected = line.ExpectedPaisa,
                            refund = line.RefundPaisa,
                            at = stamp
                        });
                    var allocationId = (int)_db.NextId(connection);
                    DoctorPointsService.ReverseProvisionalReturn(_db, _audit, connection, sale.Id,
                        line.SaleItemId, allocationId, line.QtyBase, user, stamp);
                }

                var updated = _db.Execute(connection, @"
UPDATE provisional_returns
SET status = 'linked', linked_sale_id = @saleId, linked_code = @code, linked_at = @at,
    linked_by = @userId, linked_expected_paisa = @expected, linked_unallocated_paisa = @unallocated,
    customer_id = COALESCE(customer_id, @customerId)
WHERE id = @id
  AND (status = 'pending' OR (status = 'linked' AND linked_expected_paisa IS NULL));",
                    new
                    {
                        saleId = sale.Id,
                        customerId = sale.CustomerId,
                        code = sale.Code,
                        at = stamp,
                        userId = user.Id,
                        expected = plan.ExpectedPaisa,
                        unallocated = plan.UnallocatedPaisa,
                        id = provisionalId
                    });

                if (updated != 1)
                {
                    throw new ValidationException(row.Code + " changed while it was being linked. Nothing was saved; try again.");
                }

                // A no-bill refund has no reliable sale/points owner until reconciliation. Apply the
                // buyer's earned-point reversal now, once, against the allocated amount. Never use
                // the prescription Doctor or a phone-book match as the owner of the sale's points.
                if (!CustomerLedgerService.TryReverseSaleAwardedPoints(_db, connection, _settings, sale.Id)
                    && sale.CustomerId is int legacyBuyer && _settings is not null
                    && _settings.GetBool("loyalty.enabled", false))
                {
                    var allocatedRefund = plan.Lines.Sum(line => line.RefundPaisa);
                    CustomerLedgerService.ReversePoints(_db, connection, _settings, legacyBuyer,
                        allocatedRefund, _settings.GetInt("loyalty.rupeesPerPoint", 100));
                }

                var warnings = ReconciliationWarnings(row.RefundPaisa, plan);
                var extra = Convert.ToInt64(_db.Scalar(connection,
                    "SELECT extra_discount_paisa FROM sales WHERE id = @id;", new { id = sale.Id }) ?? 0L);
                if (extra > 0)
                    warnings.Add("This bill had separate Extra Discount " + Money.Format(extra) +
                        ". Item values are before it. This links an already-paid no-bill refund, never changes or pays it again; later bill returns are capped by the remaining final bill value.");
                _audit.Record(connection, user, "Returns", oldLink ? "provisional_reconcile" : "provisional_link",
                    "provisional_returns", row.Code,
                    oldValue: oldLink ? "linked without sale-line allocations" : "pending",
                    newValue: $"linked to {sale.Code}: {plan.Lines.Count} allocation(s), " +
                              $"expected {plan.ExpectedPaisa} paisa, actual {row.RefundPaisa} paisa, " +
                              $"unallocated {plan.UnallocatedPaisa} paisa",
                    details: string.Join(" | ", plan.Lines.Select(line =>
                        $"PR line {line.ProvisionalItemId} -> sale line {line.SaleItemId}: " +
                        $"qty {Qty.Format(line.QtyBase)}, expected {line.ExpectedPaisa} paisa, " +
                        $"allocated {line.RefundPaisa} paisa")));

                return ServiceResult.Success(warnings.ToArray());
            }, outcome);
        }
        catch (ValidationException exception)
        {
            return new ServiceResult { Error = outcome.NoCommitConfirmed ? exception.Message
                : "The PR outcome could not be confirmed. Verify its history before retrying.", NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
        catch (Exception exception)
        {
            _log.Error("The bill could not be attached to no-bill return " + provisionalId + ".", exception);
            return new ServiceResult { Error = outcome.NoCommitConfirmed
                ? "The PR action was not saved; no commit was made."
                : "The PR outcome could not be confirmed. Verify its history, stock and payment before retrying.",
                NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
    }

    /// <summary>
    /// Cancels an entry that was typed by mistake (15.5.5). The reason is compulsory, and the stock
    /// that was added at the counter is taken back out of the **same batch**, so the shelf agrees
    /// with what physically came back.
    /// </summary>
    public ServiceResult Cancel(int provisionalId, string? reason, User user)
    {
        var outcome = new TransactionOutcome();
        if (!CanClose(user))
        {
            return new ServiceResult { Error = "Only the owner or a manager can cancel a no-bill return.", NoCommitConfirmed = true };
        }

        var clean = (reason ?? string.Empty).Trim();
        if (clean.Length < MinimumReasonLength)
        {
            return new ServiceResult { Error =
                "Write a reason of at least " + MinimumReasonLength + " characters for cancelling this entry.", NoCommitConfirmed = true };
        }

        try
        {
            return _db.Tx(connection =>
            {
                user = RequireDecider(connection, user);
                var row = LoadOne(connection, provisionalId);

                if (row is null)
                {
                    throw new ValidationException("That no-bill return was not found.");
                }

                if (!string.Equals(row.Status, StatusPending, StringComparison.OrdinalIgnoreCase))
                {
                    throw new ValidationException(
                        "This entry is already " + row.Status + "; only a pending entry can be cancelled.");
                }

                var stamp = Clock.Now();
                var items = _db.Query<StockRow>(connection, @"
SELECT i.product_id AS productId, i.batch_id AS batchId, i.qty_base AS qtyBase,
       i.qty_entered AS qtyEntered, i.unit_entered AS unitEntered,
       p.name AS productName, p.base_unit AS baseUnit
FROM provisional_items i
JOIN products p ON p.id = i.product_id
WHERE i.provisional_id = @id ORDER BY i.id;", new { id = provisionalId });

                foreach (var item in items)
                {
                    if (item.BatchId is not int batchId)
                    {
                        throw new ValidationException(row.Code
                            + ": the original batch is missing, so cancellation cannot remove stock safely. "
                            + "Reconcile the old row through an audited correction first; nothing was changed.");
                    }

                    StockPolicy.Decrease(_db, connection, item.ProductId, batchId, item.QtyBase,
                        item.ProductName, item.BaseUnit, "remove for the PR cancellation");

                    _db.Execute(connection, @"
INSERT INTO stock_movements(product_id, batch_id, type, qty_base, ref_type, ref_id, ref_code, note, user_id, created_at)
VALUES(@productId, @batchId, 'return_out', @qty, 'provisional_return', @refId, @code, @note, @userId, @at);",
                        new
                        {
                            productId = item.ProductId,
                            batchId = item.BatchId,
                            qty = -item.QtyBase,
                            refId = provisionalId,
                            code = row.Code,
                            note = "No-bill return cancelled: " + clean,
                            userId = user.Id,
                            at = stamp
                        });
                }

                _db.Execute(connection, @"
UPDATE provisional_returns
SET status = 'cancelled', cancel_reason = @reason, cancelled_at = @at, cancelled_by = @userId
WHERE id = @id;",
                    new { reason = clean, at = stamp, userId = user.Id, id = provisionalId });

                _audit.Record(connection, user, "Returns", "provisional_cancel", "provisional_returns", row.Code,
                    oldValue: "pending", newValue: "cancelled: " + clean);

                return ServiceResult.Success();
            }, outcome);
        }
        catch (ValidationException exception)
        {
            return new ServiceResult { Error = outcome.NoCommitConfirmed ? exception.Message
                : "The PR outcome could not be confirmed. Verify its history before retrying.", NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
        catch (Exception exception)
        {
            _log.Error("No-bill return " + provisionalId + " could not be cancelled.", exception);
            return new ServiceResult { Error = outcome.NoCommitConfirmed
                ? "The PR action was not saved; no commit was made."
                : "The PR outcome could not be confirmed. Verify its history, stock and payment before retrying.",
                NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
    }

    /// <summary>
    /// Smart bill lookup (9.2.1): a medicine name, a customer phone or a rough date finds earlier
    /// bills. Only bills that can carry a return are listed (paid, partial or credit).
    /// </summary>
    public ServiceResult<List<BillSearchRow>> SearchBills(string? term, int limit = 40, User? user = null)
    {
        var text = (term ?? string.Empty).Trim();

        if (text.Length < 2)
        {
            return ServiceResult<List<BillSearchRow>>.Fail("Type at least two letters, a phone number or a date.");
        }

        try
        {
            return _db.Read(connection =>
            {
                RequireReader(connection, user);

                var rows = _db.Query<BillSearchRow>(connection, @"
SELECT s.id AS id, s.code AS code, s.date AS date, c.name AS customerName, c.phone AS phone,
       s.total_paisa AS totalPaisa,
       (SELECT COUNT(1) FROM sale_items si WHERE si.sale_id = s.id) AS itemCount,
       COALESCE((SELECT group_concat(si2.name_snapshot, ', ')
                 FROM (SELECT name_snapshot FROM sale_items WHERE sale_id = s.id ORDER BY id) si2), '') AS itemsLabel
FROM sales s
LEFT JOIN customers c ON c.id = s.customer_id
WHERE s.status IN ('paid', 'partial', 'credit')
  AND (upper(s.code) LIKE upper(@like) OR upper(s.date) LIKE upper(@like)
       OR IFNULL(c.phone, '') LIKE @like OR IFNULL(c.name, '') LIKE @like
       OR EXISTS (SELECT 1 FROM sale_items si WHERE si.sale_id = s.id AND si.name_snapshot LIKE @like))
ORDER BY s.id DESC
LIMIT @limit;",
                    new { like = "%" + text + "%", limit = Math.Clamp(limit, 1, 200) });

                return ServiceResult<List<BillSearchRow>>.Success(rows);
            });
        }
        catch (Exception exception)
        {
            _log.Error("The bill lookup for '" + text + "' failed.", exception);
            return ServiceResult<List<BillSearchRow>>.Fail("The bills could not be searched.");
        }
    }

    // ------------------------------------------------------------------ saving

    private ServiceResult<ProvisionalResult> Save(SqliteConnection connection, ProvisionalInput input, User user,
        string? operationId, bool useIdentity)
    {
        var lines = input.Lines ?? new List<ProvisionalLineInput>();
        if (lines.Count == 0) throw new ValidationException("Add at least one medicine and its quantity.");

        // The header is derived from the saved per-line rates, never trusted from a caller's total.
        // Validate all amounts and current hard caps before touching stock, numbering or cash.
        var prepared = new List<PreparedReturnLine>(lines.Count);
        long refundPaisa = 0;
        foreach (var line in lines)
        {
            if (line is null || line.ProductId <= 0)
                throw new ValidationException("Every no-bill line needs a medicine.");
            if (!double.IsFinite(line.QtyEntered) || line.QtyEntered <= 0)
                throw new ValidationException("Every no-bill line needs a finite quantity greater than zero.");
            if (line.RatePaisa <= 0)
                throw new ValidationException("Every no-bill line needs a positive rate. A zero or minus rate is not allowed.");

            var product = _db.QuerySingle<ProductRow>(connection, @"
SELECT id, name, base_unit AS baseUnit, box_strips AS boxStrips,
       strip_tablets AS stripTablets, cost_paisa AS costPaisa, retail_paisa AS retailPaisa
FROM products WHERE id = @id AND active = 1;", new { id = line.ProductId });
            if (product is null)
                throw new ValidationException("One of the medicines is not in the list any more.");

            var unit = NormalizeUnit(product, line.Unit);
            var perUnit = PerUnit(product, unit);
            var qtyBase = Calc.ToBase(line.QtyEntered, perUnit);
            if (!double.IsFinite(qtyBase) || qtyBase <= 0)
                throw new ValidationException(product.Name + ": the quantity must be a finite number more than zero.");
            if (UnitPolicy.RequiresWhole(_db, connection, product.BaseUnit) && !Qty.IsWhole(qtyBase))
                throw new ValidationException(product.Name + ": a return uses whole " + product.BaseUnit
                    + " units; strength is not a stock division.");

            var maximumRate = MaximumRatePaisa(connection, product, perUnit);
            if (maximumRate is long ceiling && line.RatePaisa > ceiling)
                throw new ValidationException(product.Name + ": the rate " + Money.Format(line.RatePaisa)
                    + " per " + Packs.Display(unit) + " is above the current hard cap " + Money.Format(ceiling)
                    + ". Use the lower positive Product Master retail / active-batch MRP rate.");

            var lineRefund = RefundForLine(line.QtyEntered, line.RatePaisa, product.Name);
            try
            {
                refundPaisa = checked(refundPaisa + lineRefund);
            }
            catch (OverflowException)
            {
                throw new ValidationException("The calculated refund is too large to save safely.");
            }

            prepared.Add(new PreparedReturnLine
            {
                Input = line,
                Product = product,
                Unit = unit,
                QtyBase = qtyBase,
                RefundPaisa = lineRefund
            });
        }

        var maxPerReturn = LimitPaisa("returns.prMaxPerReturnRupees", 5000);
        if (refundPaisa > maxPerReturn)
            throw new ValidationException("A no-bill refund is limited to " + Money.Format(maxPerReturn)
                + " per PR. Use the original bill return when the amount is larger.");
        var dailyLimit = LimitPaisa("returns.prDailyPerCashierRupees", 20000);
        var dayStart = Clock.Today() + " 00:00:00";
        var tomorrow = DateTime.ParseExact(Clock.Today(), "yyyy-MM-dd", CultureInfo.InvariantCulture)
            .AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " 00:00:00";
        var dailyUsed = Convert.ToInt64(_db.Scalar(connection, @"
SELECT IFNULL(SUM(refund_paisa), 0) FROM provisional_returns
WHERE user_id = @userId AND date >= @from AND date < @to;",
            new { userId = user.Id, from = dayStart, to = tomorrow }) ?? 0L);
        if (refundPaisa > 0 && (dailyLimit <= 0 || (decimal)dailyUsed + refundPaisa > dailyLimit))
            throw new ValidationException("This cashier's daily no-bill refund limit is " + Money.Format(dailyLimit)
                + "; already paid today: " + Money.Format(dailyUsed) + ". The PR was not saved.");

        var cashShiftId = refundPaisa > 0
            ? CashShiftGuard.RequireOpenShift(_db, connection, "no-bill cash refund", refundPaisa)
            : (int?)null;
        var warnings = new List<string>();
        var stamp = Clock.Now();
        var name = string.IsNullOrWhiteSpace(input.CustomerName) ? null : input.CustomerName!.Trim();
        var phone = string.IsNullOrWhiteSpace(input.Phone) ? null : input.Phone!.Trim();
        var phoneKey = NormalizePhone(phone);
        var customerId = phoneKey.Length == 0 ? (int?)null : _db.QuerySingle<int?>(connection, @"
SELECT id FROM customers
WHERE active = 1 AND replace(replace(replace(replace(replace(IFNULL(phone, ''), '-', ''), ' ', ''), '+', ''), '(', ''), ')', '') = @phoneKey
ORDER BY id LIMIT 1;", new { phoneKey });
        var sameCustomerDays = Math.Clamp(_settings?.GetInt("returns.prSameCustomerDays", 7) ?? 7, 0, 365);
        if (phoneKey.Length > 0 && sameCustomerDays > 0)
        {
            var from = Clock.DateDaysAgo(sameCustomerDays) + " 00:00:00";
            var priorCount = Convert.ToInt32(_db.Scalar(connection, @"
SELECT COUNT(1) FROM provisional_returns
WHERE phone_key = @phoneKey AND status <> 'cancelled' AND date >= @from AND date <= @at;",
                new { phoneKey, from, at = stamp }) ?? 0);
            if (priorCount > 0)
                warnings.Add("This phone has another no-bill return within " + sameCustomerDays
                    + " days. Check the original bill and previous PR before handing over cash.");
        }
        if (name is null && phone is null)
            warnings.Add("No name and no phone: this entry can never be matched to a bill later.");
        if (refundPaisa == 0)
            warnings.Add("The calculated refund rounds to zero paisa; no money will be handed over.");

        var code = _numbering.Take(connection, "provisional");
        _db.Execute(connection, @"
INSERT INTO provisional_returns(code, date, phone, customer_name, reason, notes, refund_paisa, status,
  user_id, created_at, shift_id, customer_id, phone_key)
VALUES(@code, @date, @phone, @name, @reason, @notes, @refund, 'pending',
  @userId, @at, @shiftId, @customerId, @phoneKey);",
            new
            {
                code,
                date = stamp,
                phone,
                name,
                reason = string.IsNullOrWhiteSpace(input.Reason) ? "no bill" : input.Reason!.Trim(),
                notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim(),
                refund = refundPaisa,
                userId = user.Id,
                at = stamp,
                shiftId = cashShiftId,
                customerId,
                phoneKey = phoneKey.Length == 0 ? null : phoneKey
            });

        var headerId = (int)_db.NextId(connection);

        foreach (var line in prepared)
        {
            StockPolicy.RequireProductActive(_db, connection, line.Product.Id);
            var batch = FindOrOpenBatch(connection, line.Product, stamp);
            var batchId = batch.Id;

            var changed = _db.Execute(connection,
                "UPDATE batches SET qty_base = qty_base + @qty WHERE id = @id AND active = 1;",
                new { qty = line.QtyBase, id = batchId });
            if (changed != 1)
                throw new ValidationException("The return batch changed before restocking; nothing was committed.");

            _db.Execute(connection, @"
INSERT INTO stock_movements(product_id, batch_id, type, qty_base, ref_type, ref_id, ref_code, note, user_id, created_at)
VALUES(@productId, @batchId, 'return_in', @qty, 'provisional_return', @refId, @code, @note, @userId, @at);",
                new
                {
                    productId = line.Product.Id,
                    batchId,
                    qty = line.QtyBase,
                    refId = headerId,
                    code,
                    note = "No-bill return " + code,
                    userId = user.Id,
                    at = stamp
                });

            _db.Execute(connection, @"
INSERT INTO provisional_items(provisional_id, product_id, qty_base, batch_id, qty_entered, unit_entered,
                              refund_paisa, cost_paisa_at_return, unit_rate_paisa, created_at)
VALUES(@provisionalId, @productId, @qtyBase, @batchId, @qtyEntered, @unit, @refund, @cost, @unitRate, @at);",
                new
                {
                    provisionalId = headerId,
                    productId = line.Product.Id,
                    qtyBase = line.QtyBase,
                    batchId,
                    qtyEntered = line.Input.QtyEntered,
                    unit = line.Unit,
                    refund = line.RefundPaisa,
                    cost = batch.CostPaisa,
                    unitRate = line.Input.RatePaisa,
                    at = stamp
                });
        }

        if (refundPaisa > 0)
        {
            _db.Execute(connection, @"
INSERT INTO payments(date, method, amount_paisa, provisional_return_id, user_id, note, shift_id)
VALUES(@date, 'cash', @amount, @provisionalId, @userId, @note, @shiftId);",
                new
                {
                    date = stamp,
                    amount = -refundPaisa,
                    provisionalId = headerId,
                    userId = user.Id,
                    note = "No-bill cash refund " + code,
                    shiftId = cashShiftId
                });
        }

        _audit.Record(connection, user, "Returns", "provisional_create", "provisional_returns", code,
            oldValue: null,
            newValue: "no-bill return of " + Money.Format(refundPaisa) + " for " + prepared.Count.ToString() + " item(s)");

        var saved = new ProvisionalResult
        {
            Id = headerId,
            Code = code,
            RefundPaisa = refundPaisa,
            ItemCount = prepared.Count,
            Warnings = warnings
        };
        if (useIdentity && operationId is not null && _identity is not null)
            _identity.Complete(connection, operationId, System.Text.Json.JsonSerializer.Serialize(saved, Json.WriterOptions));
        return ServiceResult<ProvisionalResult>.Success(saved, warnings.ToArray());
    }

    // -------------------------------------------------------------------- reads

    private ProvisionalRow? LoadOne(SqliteConnection connection, int id) =>
        ReadRows(connection, "WHERE p.id = @id", new { id }).FirstOrDefault();

    private List<ProvisionalRow> ReadRows(SqliteConnection connection, string where, object? parameters = null) =>
        _db.Query<ProvisionalRow>(connection, @"
SELECT p.id AS id, p.code AS code, p.date AS date, p.customer_name AS customerName, p.phone AS phone,
       p.reason AS reason, p.notes AS notes, p.refund_paisa AS refundPaisa, p.status AS status,
       p.linked_sale_id AS linkedSaleId, p.linked_code AS linkedCode, p.linked_at AS linkedAt,
       p.linked_expected_paisa AS linkedExpectedPaisa,
       p.linked_unallocated_paisa AS linkedUnallocatedPaisa,
       p.cancel_reason AS cancelReason, p.cancelled_at AS cancelledAt, u.name AS cashierName,
       (SELECT COUNT(1) FROM provisional_items i WHERE i.provisional_id = p.id) AS itemCount,
       COALESCE((SELECT group_concat(i3.name, ', ')
                 FROM (SELECT pr.name AS name
                       FROM provisional_items i2 JOIN products pr ON pr.id = i2.product_id
                       WHERE i2.provisional_id = p.id ORDER BY i2.id) i3), '') AS itemsLabel
FROM provisional_returns p
LEFT JOIN users u ON u.id = p.user_id
" + where + @"
ORDER BY p.id DESC;", parameters);

    // ------------------------------------------------------------------- helpers

    private long LimitPaisa(string key, double fallbackRupees)
    {
        var rupees = _settings?.GetDouble(key, fallbackRupees) ?? fallbackRupees;
        if (!double.IsFinite(rupees) || rupees <= 0) return 0;
        if (rupees >= long.MaxValue / 100d) return long.MaxValue;
        return Calc.Round(rupees * 100d);
    }

    private ProvisionalRateQuote BuildRateQuote(SqliteConnection connection, ProductRow product, double unitsPerSelected)
    {
        var (historicalRate, billCount) = ReadHistoricalRate(connection, product.Id, unitsPerSelected);
        var maximumRate = MaximumRatePaisa(connection, product, unitsPerSelected);
        var suggestedRate = historicalRate ?? (product.RetailPaisa > 0
            ? ConvertRateToSelectedUnit(product.RetailPaisa, unitsPerSelected)
            : 0L);
        var usedHistory = historicalRate is not null;
        var source = usedHistory
            ? "Quantity-weighted average from " + billCount + " dated posted bill(s)"
            : product.RetailPaisa > 0
                ? "Product Master retail price; no dated bill history"
                : "No dated bill history or Product Master retail price; enter a rate";

        if (maximumRate is long ceiling && suggestedRate > ceiling)
        {
            suggestedRate = ceiling;
            source += "; suggested rate limited to current retail / active-batch MRP";
        }

        return new ProvisionalRateQuote
        {
            RatePaisa = suggestedRate,
            MaximumRatePaisa = maximumRate,
            UsedBillHistory = usedHistory,
            HistoricalBillCount = billCount,
            Source = source
        };
    }

    private (long? RatePaisa, int BillCount) ReadHistoricalRate(
        SqliteConnection connection, int productId, double unitsPerSelected)
    {
        var rows = _db.Query<HistoricalRateRow>(connection, @"
WITH latest_bills AS (
    SELECT s.id, s.date
    FROM sales s
    WHERE lower(trim(IFNULL(s.status, ''))) IN ('paid', 'partial', 'credit')
      AND s.date IS NOT NULL AND trim(s.date) <> '' AND datetime(s.date) IS NOT NULL
      AND EXISTS (
          SELECT 1 FROM sale_items candidate
          WHERE candidate.sale_id = s.id AND candidate.product_id = @productId
            AND candidate.qty_base > 0)
    ORDER BY datetime(s.date) DESC, s.id DESC
    LIMIT 10
)
SELECT s.id AS saleId, CAST(si.qty_base AS REAL) AS qtyBase,
       si.unit_price_paisa AS unitPricePaisa, si.discount_paisa AS discountPaisa
FROM latest_bills recent
JOIN sales s ON s.id = recent.id
JOIN sale_items si ON si.sale_id = s.id
WHERE si.product_id = @productId AND si.qty_base > 0
  AND si.unit_price_paisa > 0 AND si.discount_paisa >= 0
ORDER BY datetime(recent.date) DESC, recent.id DESC, si.id;",
            new { productId });

        var totalBaseQuantity = 0d;
        var totalNetPaisa = 0d;
        var usedBills = new HashSet<int>();
        foreach (var row in rows)
        {
            if (!double.IsFinite(row.QtyBase) || row.QtyBase <= 0) continue;
            var gross = row.UnitPricePaisa * row.QtyBase;
            if (!double.IsFinite(gross) || gross <= 0 || row.DiscountPaisa > gross) continue;
            var net = gross - row.DiscountPaisa;
            if (!double.IsFinite(net) || net <= 0) continue;
            totalBaseQuantity += row.QtyBase;
            totalNetPaisa += net;
            usedBills.Add(row.SaleId);
        }

        if (totalBaseQuantity <= 0 || !double.IsFinite(totalNetPaisa)) return (null, 0);
        var selectedRate = totalNetPaisa / totalBaseQuantity * unitsPerSelected;
        if (!double.IsFinite(selectedRate) || selectedRate <= 0) return (null, 0);
        return (ConvertRateToSelectedUnit(selectedRate), usedBills.Count);
    }

    private long? MaximumRatePaisa(SqliteConnection connection, ProductRow product, double unitsPerSelected)
    {
        var positiveCaps = new List<long>();
        if (product.RetailPaisa > 0) positiveCaps.Add(product.RetailPaisa);
        var batchMrp = _db.QuerySingle<long?>(connection, @"
SELECT MIN(retail_paisa)
FROM batches
WHERE product_id = @productId AND active = 1 AND retail_paisa > 0;",
            new { productId = product.Id });
        if (batchMrp is > 0) positiveCaps.Add(batchMrp.Value);
        return positiveCaps.Count == 0
            ? null
            : ConvertRateToSelectedUnit(positiveCaps.Min(), unitsPerSelected);
    }

    private static long ConvertRateToSelectedUnit(long baseRatePaisa, double unitsPerSelected) =>
        ConvertRateToSelectedUnit((double)baseRatePaisa * unitsPerSelected);

    private static long ConvertRateToSelectedUnit(double ratePaisa)
    {
        if (!double.IsFinite(ratePaisa) || ratePaisa >= long.MaxValue)
            return long.MaxValue;
        return Math.Max(1L, Calc.Round(ratePaisa));
    }

    private static long RefundForLine(double quantity, long ratePaisa, string productName)
    {
        var amount = quantity * ratePaisa;
        if (!double.IsFinite(amount) || amount >= long.MaxValue)
            throw new ValidationException(productName + ": the calculated refund is too large to save safely.");
        return Calc.Round(amount);
    }

    private static string NormalizeUnit(ProductRow product, string? unit)
    {
        var requested = string.IsNullOrWhiteSpace(unit) ? "unit" : unit.Trim().ToLowerInvariant();
        if (requested is "box" or "strip") return requested;
        if (requested is "unit" or "base"
            || requested.Equals(product.BaseUnit, StringComparison.OrdinalIgnoreCase))
            return "unit";
        throw new ValidationException(product.Name + ": choose box, strip or unit for the returned quantity.");
    }

    /// <summary>
    /// Reads the original lines with BOTH kinds of earlier returns removed. A linked PR allocation
    /// consumes quantity/value here; its original stock movement and payment are not read again.
    /// </summary>
    private List<SaleLineState> ReadReconciliationSaleLines(SqliteConnection connection, int saleId)
    {
        // Read stored columns and each kind of earlier return separately, as ReturnService does.
        // Apart from being easier to audit, this keeps Dapper away from a compound SQLite numeric
        // expression whose runtime type can differ from the model even though the SQL prepares.
        var lines = _db.Query<SaleLineState>(connection, @"
SELECT si.id AS saleItemId, si.product_id AS productId,
       COALESCE(NULLIF(si.name_snapshot, ''), p.name) AS name,
       CAST(si.qty_base AS REAL) AS remainingBase, si.line_total_paisa AS remainingPaisa
FROM sale_items si
JOIN products p ON p.id = si.product_id
WHERE si.sale_id = @saleId
ORDER BY si.id;", new { saleId });

        var returned = _db.Query<ReturnedRow>(connection, @"
SELECT sale_item_id AS saleItemId, CAST(SUM(qty_base) AS REAL) AS qty, SUM(refund_paisa) AS refund
FROM sale_returns WHERE sale_id = @saleId GROUP BY sale_item_id;", new { saleId })
            .ToDictionary(row => row.SaleItemId);

        var provisionallyReturned = _db.Query<ReturnedRow>(connection, @"
SELECT a.sale_item_id AS saleItemId, CAST(SUM(a.qty_base) AS REAL) AS qty, SUM(a.refund_paisa) AS refund
FROM provisional_return_allocations a
JOIN provisional_items i ON i.id = a.provisional_item_id
JOIN provisional_returns pr ON pr.id = i.provisional_id
JOIN sale_items si ON si.id = a.sale_item_id
WHERE si.sale_id = @saleId AND pr.status = 'linked'
GROUP BY a.sale_item_id;", new { saleId })
            .ToDictionary(row => row.SaleItemId);

        foreach (var line in lines)
        {
            returned.TryGetValue(line.SaleItemId, out var normal);
            provisionallyReturned.TryGetValue(line.SaleItemId, out var provisional);

            // An old defect may already have consumed too much. Never turn that into negative stock
            // or a negative refund while reconciling; the quantity check below will refuse it.
            line.RemainingBase = Math.Max(0,
                line.RemainingBase - (normal?.Qty ?? 0) - (provisional?.Qty ?? 0));
            line.RemainingPaisa = Math.Max(0,
                line.RemainingPaisa - (normal?.Refund ?? 0) - (provisional?.Refund ?? 0));
        }

        return lines;
    }

    /// <summary>
    /// Matches every PR medicine in sale-line order. Repeated products and split lines are handled
    /// by consuming each line's remaining quantity once. Expected money follows the same final-
    /// remainder/rounding rule as ReturnService; actual PR money is then allocated proportionally
    /// to those expected shares and capped by each original line's remaining value.
    /// </summary>
    private static ReconciliationPlan Reconcile(
        List<ReconcileItem> provisionalItems,
        List<SaleLineState> saleLines)
    {
        var plan = new ReconciliationPlan();

        foreach (var item in provisionalItems)
        {
            if (!double.IsFinite(item.QtyBase) || item.QtyBase <= 0 || item.RefundPaisa < 0)
            {
                throw new ValidationException(item.Name + ": its saved quantity or refund is invalid. Nothing was linked.");
            }

            var matching = saleLines.Where(line => line.ProductId == item.ProductId).ToList();
            if (matching.Count == 0)
            {
                throw new ValidationException(
                    item.Name + " is not on this bill. Nothing was linked; choose the bill that really contained it.");
            }

            var available = matching.Sum(line => line.RemainingBase);
            if (item.QtyBase > available + QuantityEpsilon)
            {
                throw new ValidationException(
                    $"{item.Name}: this PR has {Qty.Format(item.QtyBase)} base unit(s), but only " +
                    $"{Qty.Format(Math.Max(0, available))} unreconciled unit(s) remain on the bill. " +
                    "Nothing was linked; check for a different bill or an earlier return.");
            }

            var quantityLeft = item.QtyBase;
            var targets = new List<AllocationLine>();

            foreach (var saleLine in matching)
            {
                if (quantityLeft <= QuantityEpsilon)
                {
                    break;
                }

                if (saleLine.RemainingBase <= QuantityEpsilon)
                {
                    continue;
                }

                var take = Math.Min(quantityLeft, saleLine.RemainingBase);
                var wholeRemainder = saleLine.RemainingBase - take < QuantityEpsilon;
                if (wholeRemainder)
                {
                    take = saleLine.RemainingBase;
                }

                var expected = wholeRemainder
                    ? saleLine.RemainingPaisa
                    : Calc.Round((double)saleLine.RemainingPaisa * take /
                                 Math.Max(saleLine.RemainingBase, 0.000001));
                expected = Math.Clamp(expected, 0L, saleLine.RemainingPaisa);

                targets.Add(new AllocationLine
                {
                    ProvisionalItemId = item.Id,
                    SaleItemId = saleLine.SaleItemId,
                    SaleLine = saleLine,
                    QtyBase = take,
                    ExpectedPaisa = expected,
                    CapacityPaisa = saleLine.RemainingPaisa
                });

                saleLine.RemainingBase = Math.Max(0, saleLine.RemainingBase - take);
                quantityLeft -= take;
            }

            if (quantityLeft > QuantityEpsilon)
            {
                // The aggregate check above normally catches this. Keep the second guard next to the
                // write plan so a floating-point edge can never persist a partial PR allocation.
                throw new ValidationException(item.Name + ": the full quantity could not be allocated. Nothing was linked.");
            }

            plan.ExpectedPaisa += targets.Sum(target => target.ExpectedPaisa);
            plan.UnallocatedPaisa += AllocateActualRefund(targets, item.RefundPaisa);
            plan.Lines.AddRange(targets);

            foreach (var target in targets)
            {
                target.SaleLine.RemainingPaisa = Math.Max(0,
                    target.SaleLine.RemainingPaisa - target.RefundPaisa);
            }
        }

        return plan;
    }

    /// <summary>Allocates actual paisa without inventing money or exceeding an original line.</summary>
    private static long AllocateActualRefund(List<AllocationLine> targets, long refundPaisa)
    {
        var left = refundPaisa;
        var expectedTotal = targets.Sum(target => target.ExpectedPaisa);

        for (var index = 0; index < targets.Count; index++)
        {
            var target = targets[index];
            var share = index == targets.Count - 1
                ? left
                : expectedTotal > 0
                    ? Calc.Round((double)refundPaisa * target.ExpectedPaisa / expectedTotal)
                    : 0L;

            share = Math.Clamp(share, 0L, Math.Min(left, target.CapacityPaisa));
            target.RefundPaisa = share;
            left -= share;
        }

        // Rounding or a capped line can leave paisa over. Fill any remaining original-line capacity
        // in the same stable order; anything still left is recorded on the PR header as a variance.
        if (left > 0)
        {
            foreach (var target in targets)
            {
                var extra = Math.Min(left, Math.Max(0, target.CapacityPaisa - target.RefundPaisa));
                target.RefundPaisa += extra;
                left -= extra;

                if (left == 0)
                {
                    break;
                }
            }
        }

        return left;
    }

    private static List<string> ReconciliationWarnings(long actualPaisa, ReconciliationPlan plan)
    {
        var warnings = new List<string>();
        var variance = actualPaisa - plan.ExpectedPaisa;

        if (variance != 0)
        {
            warnings.Add(
                $"PR paid {Money.Format(actualPaisa)}, but the returned quantities had " +
                $"{Money.Format(plan.ExpectedPaisa)} of remaining bill value: " +
                $"{Money.Format(Math.Abs(variance))} {(variance > 0 ? "over" : "under")}. " +
                "The original payment was not changed.");
        }

        if (plan.UnallocatedPaisa > 0)
        {
            warnings.Add(
                $"{Money.Format(plan.UnallocatedPaisa)} of the PR refund is above the matched " +
                "original lines' remaining value. It is recorded as a difference; later returns " +
                "against this bill are capped so no further bill value is refunded twice.");
        }

        return warnings;
    }

    /// <summary>How many base units one of the cashier's words holds (5.1.3).</summary>
    private static double PerUnit(ProductRow product, string? unit) =>
        Packs.PerUnit(product.BoxStrips, product.StripTablets, unit);

    /// <summary>
    /// Where the returned goods go. Nobody knows which batch they came from, so they join the newest
    /// open batch; if the shop never bought that medicine, one honest "open" batch is created.
    /// </summary>
    private BatchRow FindOrOpenBatch(SqliteConnection connection, ProductRow product, string stamp)
    {
        var batch = _db.QuerySingle<BatchRow>(connection, @"
SELECT id, cost_paisa AS costPaisa
FROM batches
WHERE product_id = @productId AND active = 1
ORDER BY (expiry_date IS NULL OR expiry_date = '') ASC, expiry_date DESC, id DESC
LIMIT 1;",
            new { productId = product.Id });

        if (batch is not null)
        {
            return batch;
        }

        _db.Execute(connection, @"
INSERT INTO batches(product_id, batch_no, expiry_date, expiry_ym, qty_base, cost_paisa, retail_paisa, is_sample, active, created_at)
VALUES(@productId, 'OPEN', NULL, NULL, 0, @cost, @retail, 0, 1, @at);",
            new { productId = product.Id, cost = product.CostPaisa, retail = product.RetailPaisa, at = stamp });

        return new BatchRow
        {
            Id = (int)_db.NextId(connection),
            CostPaisa = product.CostPaisa
        };
    }

    private User RequireReader(SqliteConnection connection, User? user) =>
        SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Returns);

    private User RequireDecider(SqliteConnection connection, User? user)
    {
        var current = RequireReader(connection, user);
        if (!current.CanManage) throw new ValidationException("Only the owner or a manager can attach or cancel a PR.");
        return current;
    }

    private static bool CanClose(User? user) =>
        user is not null
        && (string.Equals(user.Role, "owner", StringComparison.OrdinalIgnoreCase)
            || string.Equals(user.Role, "manager", StringComparison.OrdinalIgnoreCase));

    // -------------------------------------------------------------------- types

    private sealed class SaleIdentityRow
    {
        public int Id { get; set; }

        public string Code { get; set; } = string.Empty;

        public int? CustomerId { get; set; }
    }

    private sealed class ReconcileItem
    {
        public int Id { get; set; }

        public int ProductId { get; set; }

        public string Name { get; set; } = string.Empty;

        public double QtyBase { get; set; }

        public long RefundPaisa { get; set; }
    }

    private sealed class SaleLineState
    {
        public int SaleItemId { get; set; }

        public int ProductId { get; set; }

        public string Name { get; set; } = string.Empty;

        public double RemainingBase { get; set; }

        public long RemainingPaisa { get; set; }
    }

    private sealed class ReturnedRow
    {
        public int SaleItemId { get; set; }

        public double Qty { get; set; }

        public long Refund { get; set; }
    }

    private sealed class AllocationLine
    {
        public int ProvisionalItemId { get; set; }

        public int SaleItemId { get; set; }

        public SaleLineState SaleLine { get; init; } = new();

        public double QtyBase { get; init; }

        public long ExpectedPaisa { get; init; }

        public long CapacityPaisa { get; init; }

        public long RefundPaisa { get; set; }
    }

    private sealed class ReconciliationPlan
    {
        public List<AllocationLine> Lines { get; } = new();

        public long ExpectedPaisa { get; set; }

        public long UnallocatedPaisa { get; set; }
    }

    private sealed class PreparedReturnLine
    {
        public ProvisionalLineInput Input { get; init; } = new();

        public ProductRow Product { get; init; } = new();

        public string Unit { get; init; } = "unit";

        public double QtyBase { get; init; }

        public long RefundPaisa { get; init; }
    }

    private sealed class HistoricalRateRow
    {
        public int SaleId { get; set; }

        public double QtyBase { get; set; }

        public long UnitPricePaisa { get; set; }

        public long DiscountPaisa { get; set; }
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

    private sealed class BatchRow
    {
        public int Id { get; set; }

        public long CostPaisa { get; set; }
    }

    private sealed class StockRow
    {
        public int ProductId { get; set; }

        public string ProductName { get; set; } = string.Empty;

        public string BaseUnit { get; set; } = "unit";

        public int? BatchId { get; set; }

        public double QtyBase { get; set; }

        public double QtyEntered { get; set; }

        public string? UnitEntered { get; set; }
    }

    private sealed class LineRow
    {
        public double QtyEntered { get; set; }

        public string? UnitEntered { get; set; }

        public double QtyBase { get; set; }

        public long UnitRatePaisa { get; set; }

        public long RefundPaisa { get; set; }

        public string? ProductName { get; set; }
    }
}
