using System.Globalization;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;

namespace Area11.Core.Services;

/// <summary>
/// The supplier's account and the goods that go back (`SR-nnnn`), Spec 9.3, 17.4, F-28.
///
/// Two jobs, one promise: **what the shop owes a supplier is exactly opening balance + purchases -
/// payments - credit notes.** Every screen that shows a payable re-derives it from the history and
/// says "Books match" - or shows the difference in red. A number the app cannot explain is worse
/// than no number.
///
/// Three money movements exist, and only three:
///   • a purchase (`purchases.total_paisa`) raises the payable;
///   • money paid to the supplier (`payments` with a supplier and no purchase) lowers it; paying
///     more than is owed is kept as a visible **advance** when the independent advance policy allows it;
///   • a supplier return lowers it by a **credit note**, or leaves it alone when the supplier handed
///     the cash back instead (`supplier_returns.settled = 1`).
///
/// One warning for the owner, in plain words: a cash refund from a supplier is **not** a `payments`
/// row - it is `supplier_returns.settled = 1`. The shift/galla report (Phase 3) must count those rows
/// as money IN, or the drawer will look long by exactly that amount.
///
/// Stock follows D-93: a supplier return cannot take the chosen batch or the product total below
/// zero. A refusal rolls back the SR header, credit note, stock rows and number together.
/// </summary>
public sealed class SupplierLedgerService
{
    public const string ReasonExpired = "expired";
    public const string ReasonDamaged = "damaged";
    public const string ReasonWrongItem = "wrong_item";
    public const string ReasonOverstock = "overstock";
    public const string ReasonOther = "other";

    public static readonly string[] ReturnReasons =
    {
        ReasonExpired, ReasonDamaged, ReasonWrongItem, ReasonOverstock, ReasonOther
    };

    /// <summary>Ways the shop can pay a supplier; the retired Card tender is write-blocked.</summary>
    public static readonly string[] PaymentMethods = { "cash", "online" };

    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly NumberingService _numbering;
    private readonly SettingsService _settings;
    private readonly PermissionService _permissions;
    private readonly LogService _log;
    private readonly OperationIdentityService? _identity;
    private readonly LocationStockService _locations;

    public SupplierLedgerService(
        Database db,
        AuditService audit,
        NumberingService numbering,
        SettingsService settings,
        PermissionService permissions,
        LogService log,
        OperationIdentityService? identity = null)
    {
        _db = db;
        _audit = audit;
        _numbering = numbering;
        _settings = settings;
        _permissions = permissions;
        _log = log;
        _identity = identity;
        _locations = new LocationStockService(db);
    }

    // --------------------------------------------------------------------- reads

    /// <summary>The supplier list with the payable, searchable by name, agency or phone.</summary>
    public ServiceResult<List<SupplierSummary>> List(User? user, string? search = null, bool onlyOwing = false)
    {
        try
        {
            var term = (search ?? string.Empty).Trim();

            using var connection = _db.Open();
            LedgerReadAccess.Require(_db, connection, _permissions, user, Modules.Suppliers);

            var rows = _db.Query<SupplierSummary>(connection, SummarySql + @"
WHERE s.active = 1
  AND (@term = '' OR s.name LIKE @like OR IFNULL(s.agency, '') LIKE @like
       OR IFNULL(s.phone, '') LIKE @like OR IFNULL(s.address, '') LIKE @like
       OR IFNULL(pl.name, '') LIKE @like)
  AND (@onlyOwing = 0 OR s.balance_paisa > 0)
ORDER BY s.balance_paisa DESC, s.name COLLATE NOCASE;",
                new { term, like = "%" + term + "%", onlyOwing = onlyOwing ? 1 : 0 });

            foreach (var row in rows)
                row.PlaceText = PlaceWords.Text(row.PlaceName, row.PlaceActive != 0);

            return ServiceResult<List<SupplierSummary>>.Success(rows);
        }
        catch (ValidationException exception)
        {
            return ServiceResult<List<SupplierSummary>>.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("The supplier list could not be loaded.", exception);
            return ServiceResult<List<SupplierSummary>>.Fail("The suppliers could not be loaded.");
        }
    }

    /// <summary>One supplier: the numbers, every movement, and the payable rebuilt from history.</summary>
    public ServiceResult<SupplierPage> Page(User? user, int supplierId)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
            LedgerReadAccess.Require(_db, connection, _permissions, user, Modules.Suppliers);

            var summary = _db.QuerySingle<SupplierSummary>(connection, SummarySql + @"
WHERE s.id = @id;", new { id = supplierId });
            if (summary is not null)
                summary.PlaceText = PlaceWords.Text(summary.PlaceName, summary.PlaceActive != 0);

            if (summary is null)
            {
                return ServiceResult<SupplierPage>.Fail("That supplier was not found.");
            }

            var page = new SupplierPage
            {
                Summary = summary,
                StoredPaisa = summary.PayablePaisa
            };

            var running = summary.OpeningPaisa;

            if (summary.OpeningPaisa != 0)
            {
                page.Lines.Add(new SupplierMovement
                {
                    Date = string.Empty,
                    Kind = "opening",
                    Code = "OPEN",
                    Description = "Balance carried into Area11",
                    DebitPaisa = summary.OpeningPaisa > 0 ? summary.OpeningPaisa : 0,
                    CreditPaisa = summary.OpeningPaisa < 0 ? -summary.OpeningPaisa : 0,
                    RunningPaisa = running
                });
            }

            foreach (var movement in ReadMovements(connection, supplierId))
            {
                running += movement.DebitPaisa;
                running -= movement.CreditPaisa;
                movement.RunningPaisa = running;
                page.Lines.Add(movement);
            }

            page.ExpectedPaisa = running;

            return ServiceResult<SupplierPage>.Success(page);
            });
        }
        catch (ValidationException exception)
        {
            return ServiceResult<SupplierPage>.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("The page of supplier " + supplierId + " could not be loaded.", exception);
            return ServiceResult<SupplierPage>.Fail("The supplier's account could not be loaded.");
        }
    }

    /// <summary>Expired stock still on the shelf - the goods the owner sends back first (9.3.3).</summary>
    public ServiceResult<List<ExpiredBatchRow>> ExpiredBatches(User? user, int limit = 50)
    {
        try
        {
            using var connection = _db.Open();
            var reader = LedgerReadAccess.Require(_db, connection, _permissions, user, Modules.Suppliers);
            var canSeeCost = CostPolicy.CanSee(_permissions, _settings, reader);

            var rows = _db.Query<ExpiredBatchRow>(connection, @"
SELECT b.id AS batchId, b.product_id AS productId, p.name AS productName, b.batch_no AS batchNo,
       b.expiry_date AS expiryDate, b.qty_base AS qtyBase, b.cost_paisa AS costPaisa,
       p.base_unit AS baseUnit, p.box_strips AS boxStrips, p.strip_tablets AS stripTablets
FROM batches b
JOIN products p ON p.id = b.product_id
WHERE b.active = 1 AND b.qty_base > 0
  AND b.expiry_date IS NOT NULL AND b.expiry_date <> ''
  AND date(b.expiry_date) <= date('now', 'localtime')
ORDER BY b.expiry_date ASC, p.name COLLATE NOCASE
LIMIT @limit;", new { limit = Math.Clamp(limit, 1, 500) });

            foreach (var row in rows)
            {
                row.CostKnown = canSeeCost;
                if (!canSeeCost) row.CostPaisa = 0;
            }
            return ServiceResult<List<ExpiredBatchRow>>.Success(rows);
        }
        catch (ValidationException exception)
        {
            return ServiceResult<List<ExpiredBatchRow>>.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("The expired batches could not be read.", exception);
            return ServiceResult<List<ExpiredBatchRow>>.Fail("The expired stock could not be loaded.");
        }
    }

    /// <summary>D-114: accounting stays module-authorized; only direct cost previews need Cost/main.</summary>
    public ServiceResult<SupplierAccess> CheckReadAccess(User? user)
    {
        try
        {
            using var connection = _db.Open();
            var reader = LedgerReadAccess.Require(_db, connection, _permissions, user, Modules.Suppliers);
            return ServiceResult<SupplierAccess>.Success(new SupplierAccess
                { CostKnown = CostPolicy.CanSee(_permissions, _settings, reader) });
        }
        catch (Exception) { return ServiceResult<SupplierAccess>.Fail("Current Supplier access could not be confirmed."); }
    }

    /// <summary>Quantity-only SR preparation is allowed by D-114. Never accepts a caller price.</summary>
    public ServiceResult<SupplierReturnPreparation> PrepareReturnLine(User? user, int productId, int batchId)
    {
        try
        {
            using var connection = _db.Open();
            var reader = LedgerReadAccess.Require(_db, connection, _permissions, user, Modules.Suppliers);
            var product = _db.QuerySingle<ProductDbRow>(connection, @"
SELECT id, name, base_unit AS baseUnit, box_strips AS boxStrips, strip_tablets AS stripTablets,
       cost_paisa AS costPaisa
FROM products WHERE id = @id AND active = 1;", new { id = productId })
                ?? throw new ValidationException("Choose a current active medicine.");
            var batch = _db.QuerySingle<BatchDbRow>(connection, @"
SELECT id, product_id AS productId, batch_no AS batchNo, qty_base AS qtyBase,
       cost_paisa AS costPaisa, expiry_date AS expiryDate, supplier_id AS supplierId
FROM batches WHERE id = @id AND product_id = @productId AND active = 1;",
                new { id = batchId, productId })
                ?? throw new ValidationException("Choose a current batch belonging to this medicine.");
            if (!double.IsFinite(batch.QtyBase) || batch.QtyBase <= 0)
                throw new ValidationException("There is no positive stock in that batch to send back.");
            var costKnown = CostPolicy.CanSee(_permissions, _settings, reader);
            return ServiceResult<SupplierReturnPreparation>.Success(new SupplierReturnPreparation
            {
                ProductId = product.Id, ProductName = product.Name, BatchId = batch.Id,
                BatchNo = batch.BatchNo, QtyBase = batch.QtyBase, BaseUnit = product.BaseUnit,
                BoxStrips = product.BoxStrips, StripTablets = product.StripTablets,
                CostKnown = costKnown,
                CostPaisa = costKnown ? (batch.CostPaisa > 0 ? batch.CostPaisa : product.CostPaisa) : 0
            });
        }
        catch (ValidationException exception) { return ServiceResult<SupplierReturnPreparation>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("Supplier return preparation failed.", exception);
            return ServiceResult<SupplierReturnPreparation>.Fail("The return line could not be prepared. Refresh and try again.");
        }
    }

    // -------------------------------------------------------------------- paying

    /// <summary>
    /// Money paid to a supplier.
    ///
    /// Paying beyond the current payable may create a supplier advance only when the independent
    /// supplier-advance switch is enabled and the excess fits its per-transaction cap (spec 9.1.3 / U-30).
    /// The result carries <see cref="SupplierPayment.AdvanceNote"/> so the slip says it in words.
    ///
    /// An ONLINE payment leaves a wallet, so it is written in the online book through the same door
    /// as every other wallet movement (the Part 2 rule). Until Part 5 it existed only in `payments`,
    /// so a wallet the shop pays from was short by money it really sent.
    ///
    /// For the standalone split route, <paramref name="amountPaisa"/> is the amount being reconciled
    /// and <paramref name="paymentParts"/> contains Cash, Online and/or Credit. Cash and Online move
    /// the signed payable; Credit is only the calculated unpaid remainder and is never posted as money.
    /// Direct cash/online calls retain their original single-row behavior.
    /// </summary>
    public ServiceResult<SupplierPayment> Pay(
        User? user, int supplierId, long amountPaisa, string? method, string? note,
        string? operationId = null, string? tag = null,
        IReadOnlyList<PaymentPart>? paymentParts = null)
    {
        var outcome = new TransactionOutcome();
        if (amountPaisa <= 0)
        {
            return new ServiceResult<SupplierPayment> { Error = "The amount must be more than zero.", NoCommitConfirmed = true };
        }

        var cleanMethod = (method ?? "cash").Trim().ToLowerInvariant();
        var isSplit = cleanMethod == PaymentRoutes.Split;
        if (!isSplit && Array.IndexOf(PaymentMethods, cleanMethod) < 0)
        {
            var error = TenderPolicy.IsCard(cleanMethod)
                ? TenderPolicy.CardRemovedMessage
                : "Choose cash or online.";
            return new ServiceResult<SupplierPayment> { Error = error, NoCommitConfirmed = true };
        }

        var canonicalNote = (note ?? string.Empty).Trim();

        // Part 5, one door: an ONLINE supplier payment leaves a wallet, so it is written in the online
        // book too. The name is read here because the identity needs it; the refusal itself stays
        // INSIDE the transaction (so the attempt is marked failed) rather than in the pre-flight,
        // where the gate's P42 contract allows exactly two definite refusals.
        var wallet = (tag ?? string.Empty).Trim().ToLowerInvariant();

        var useIdentity = !string.IsNullOrWhiteSpace(operationId) && _identity is not null;
        if (useIdentity)
        {
            // Keep the legacy JSON shape for existing idempotency keys. Only a new split/parts
            // request adds canonical parts to the composed identity.
            string identityContent;
            if (!isSplit && (paymentParts?.Count ?? 0) == 0)
            {
                identityContent = System.Text.Json.JsonSerializer.Serialize(new
                {
                    supplierId,
                    amountPaisa,
                    method = cleanMethod,
                    wallet = cleanMethod == "online" ? wallet : string.Empty,
                    note = canonicalNote
                }, Json.WriterOptions);
            }
            else
            {
                var canonicalParts = (paymentParts ?? new List<PaymentPart>())
                    .Select(part => part is null
                        ? "<null>"
                        : string.Join("|",
                            part.Route?.Trim().ToLowerInvariant() ?? string.Empty,
                            part.AmountPaisa.ToString(CultureInfo.InvariantCulture),
                            (part.WalletId ?? string.Empty).Trim().ToLowerInvariant(),
                            part.TransactionRef ?? string.Empty))
                    .OrderBy(part => part, StringComparer.Ordinal)
                    .ToArray();
                identityContent = System.Text.Json.JsonSerializer.Serialize(new
                {
                    supplierId,
                    amountPaisa,
                    method = cleanMethod,
                    wallet,
                    paymentParts = canonicalParts,
                    note = canonicalNote
                }, Json.WriterOptions);
            }
            var identity = _identity!.BeginComposed(operationId!, OperationIdentityService.OperationSupplierPaymentCreate,
                identityContent,
                TrimIdentityNote("Payment to supplier " + supplierId));
            var replay = ReplayCommitted(identity);
            if (replay is not null)
            {
                return replay;
            }
            if (identity.Kind != OperationIdentityBeginKind.Proceed)
            {
                return Refused(identity);
            }
        }

        try
        {
            return _db.Tx(connection =>
            {
                var reader = LedgerReadAccess.Require(_db, connection, _permissions, user, Modules.Suppliers);

                if (!isSplit && (paymentParts?.Count ?? 0) > 0)
                    throw new ValidationException("A direct supplier payment must not contain split parts; choose Split instead.");

                if (!isSplit && cleanMethod == "online" && wallet.Length == 0)
                {
                    throw new ValidationException(
                        "Choose which wallet the supplier was paid from (Easypaisa, JazzCash, a bank) - "
                        + "an online payment without a wallet is money nobody can find again. Nothing was paid.");
                }

                var supplier = _db.QuerySingle<SupplierBalanceRow>(connection, @"
SELECT id, name, balance_paisa AS payablePaisa FROM suppliers WHERE id = @id AND active = 1;",
                    new { id = supplierId })
                    ?? throw new ValidationException("That supplier was not found.");

                AccountPaymentPlanResult? splitPlan = null;
                if (isSplit)
                {
                    splitPlan = AccountPaymentPlanValidator.Validate(
                        new PaymentPlan
                        {
                            Route = PaymentRoutes.Split,
                            TotalPaisa = amountPaisa,
                            WalletId = wallet,
                            Parts = paymentParts?.ToList() ?? new List<PaymentPart>()
                        },
                        supplier.PayablePaisa);
                    if (!splitPlan.IsValid || !splitPlan.CanPost)
                        throw new ValidationException(string.Join(Environment.NewLine, splitPlan.Errors));
                }

                // Credit is only the unpaid remainder on a split. The balance moves by actual
                // Cash/Online money, never by the Credit display part.
                var paidPaisa = isSplit ? splitPlan!.PaidPaisa : amountPaisa;
                var cashPaisa = isSplit
                    ? splitPlan!.CashPaisa
                    : cleanMethod == PaymentRoutes.Cash ? amountPaisa : 0;
                var onlinePaisa = isSplit
                    ? splitPlan!.OnlinePaisa
                    : cleanMethod == PaymentRoutes.Online ? amountPaisa : 0;
                var creditPaisa = isSplit ? splitPlan!.CreditPaisa : 0;

                // Advance limits apply only to the amount that goes beyond the payable; when the
                // account is already negative, this entire payment adds to the supplier advance.
                var advancePaisa = supplier.PayablePaisa < 0
                    ? paidPaisa
                    : paidPaisa > supplier.PayablePaisa ? paidPaisa - supplier.PayablePaisa : 0;
                AdvancePolicy.RequireSupplierAdvance(_settings, advancePaisa);

                // A supplier payment may lower the payable or create a capped advance. Negative
                // payable means the supplier owes the shop, and the account readers keep that sign.
                var paidAhead = advancePaisa > 0 && supplier.PayablePaisa >= 0;
                var payingACredit = supplier.PayablePaisa < 0;
                var advanceNote = paidAhead
                    ? supplier.Name + " is being paid " + Money.Format(paidPaisa - supplier.PayablePaisa)
                      + " ahead of any goods - this is an advance, not a mistake."
                    : payingACredit
                        ? supplier.Name + " already owes the shop " + Money.Format(-supplier.PayablePaisa)
                          + "; this payment adds " + Money.Format(paidPaisa) + " to that advance."
                        : null;

                var cashShiftId = cashPaisa > 0
                    ? CashShiftGuard.RequireOpenShift(_db, connection, "cash supplier payment", cashPaisa)
                    : (int?)null;
                var stamp = Clock.Now();
                var cleanNote = string.IsNullOrWhiteSpace(note) ? "Supplier payment" : note!.Trim();

                var paymentId = 0;
                if (!isSplit)
                {
                    _db.Execute(connection, @"
INSERT INTO payments(date, method, amount_paisa, supplier_id, user_id, note, shift_id)
VALUES(@at, @method, @amount, @supplierId, @userId, @note, @shiftId);",
                        new
                        {
                            at = stamp,
                            method = cleanMethod,
                            amount = amountPaisa,
                            supplierId,
                            userId = reader.Id,
                            note = cleanNote,
                            shiftId = cashShiftId
                        });

                    paymentId = (int)_db.NextId(connection);

                    if (cleanMethod == "online")
                    {
                        var sent = new OnlineLedgerService(_db, _audit, _log).Write(connection, reader,
                            new OnlineLedgerService.Line
                            {
                                Tag = wallet,
                                Direction = "out",
                                AmountPaisa = amountPaisa,
                                Cause = "purchase",
                                SupplierId = supplierId,
                                ShiftId = CashShiftGuard.CurrentOpenShiftId(_db, connection),
                                Date = stamp,
                                Note = cleanNote
                            });

                        if (!sent.Ok)
                        {
                            throw new ValidationException(
                                "The supplier payment could not be written to the online book. "
                                + (_permissions.Can(reader, Modules.Cash) ? sent.Error : "Check the selected wallet with the owner.")
                                + " Nothing was paid.");
                        }
                    }
                }
                else
                {
                    // Write one row for each actual money part. Credit is only the calculated
                    // remainder and deliberately has no payments or wallet row.
                    foreach (var part in splitPlan!.Parts.Where(part =>
                                 part.Route == PaymentRoutes.Cash || part.Route == PaymentRoutes.Online))
                    {
                        var partShiftId = part.Route == PaymentRoutes.Cash ? cashShiftId : (int?)null;
                        _db.Execute(connection, @"
INSERT INTO payments(date, method, amount_paisa, supplier_id, user_id, note, shift_id)
VALUES(@at, @method, @amount, @supplierId, @userId, @note, @shiftId);",
                            new
                            {
                                at = stamp,
                                method = part.Route,
                                amount = part.AmountPaisa,
                                supplierId,
                                userId = reader.Id,
                                note = cleanNote,
                                shiftId = partShiftId
                            });
                        var insertedPaymentId = (int)_db.NextId(connection);
                        if (paymentId == 0) paymentId = insertedPaymentId;

                        if (part.Route != PaymentRoutes.Online) continue;
                        var sent = new OnlineLedgerService(_db, _audit, _log).Write(connection, reader,
                            new OnlineLedgerService.Line
                            {
                                Tag = part.WalletId!,
                                Direction = "out",
                                AmountPaisa = part.AmountPaisa,
                                Cause = "purchase",
                                SupplierId = supplierId,
                                ShiftId = CashShiftGuard.CurrentOpenShiftId(_db, connection),
                                Date = stamp,
                                TransactionRef = part.TransactionRef,
                                Note = cleanNote
                            });
                        if (!sent.Ok)
                        {
                            throw new ValidationException(
                                "The supplier split payment could not be written to the online book. "
                                + (_permissions.Can(reader, Modules.Cash) ? sent.Error : "Check the selected wallet with the owner.")
                                + " Nothing was paid.");
                        }
                    }
                    if (paymentId == 0)
                        throw new ValidationException("The split has no Cash or Online payment row. Nothing was paid.");
                }

                var newBalance = supplier.PayablePaisa - paidPaisa;

                _db.Execute(connection, "UPDATE suppliers SET balance_paisa = @balance WHERE id = @id;",
                    new { balance = newBalance, id = supplierId });

                _audit.Record(connection, reader, "Suppliers", "supplier_pay", "suppliers", supplierId.ToString(),
                    oldValue: supplier.PayablePaisa.ToString(CultureInfo.InvariantCulture),
                    newValue: newBalance.ToString(CultureInfo.InvariantCulture),
                    details: cleanMethod + " " + Money.Format(paidPaisa) + " - " + cleanNote
                             + (isSplit
                                 ? $", total {Money.Format(amountPaisa)}, cash {Money.Format(cashPaisa)}, online {Money.Format(onlinePaisa)}, credit remainder {Money.Format(creditPaisa)}"
                                 : string.Empty)
                             + (advanceNote is null ? string.Empty : " [" + advanceNote + "]"));

                var saved = new SupplierPayment
                {
                    PaymentId = paymentId,
                    AmountPaisa = paidPaisa,
                    TotalPaisa = isSplit ? amountPaisa : paidPaisa,
                    CashPaisa = cashPaisa,
                    OnlinePaisa = onlinePaisa,
                    CreditPaisa = creditPaisa,
                    Method = cleanMethod,
                    PaymentParts = splitPlan?.Parts.ToList() ?? new List<PaymentPart>(),
                    NewBalancePaisa = newBalance,
                    Code = "PAY-" + paymentId.ToString("D4", CultureInfo.InvariantCulture),
                    AdvanceNote = advanceNote
                };
                if (useIdentity)
                {
                    // Atomic with the business write: the committed result and its identity agree.
                    _identity!.Complete(connection, operationId!,
                        System.Text.Json.JsonSerializer.Serialize(saved, Json.WriterOptions));
                }
                return ServiceResult<SupplierPayment>.Success(saved);
            }, outcome);
        }
        catch (ValidationException exception)
        {
            if (useIdentity && outcome.NoCommitConfirmed) _identity!.ObserveRolledBack(operationId!);
            return new ServiceResult<SupplierPayment> { Error = outcome.NoCommitConfirmed ? exception.Message
                : "The supplier payment outcome is unconfirmed. Verify payment history, account and drawer before retrying.",
                NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
        catch (Exception exception)
        {
            _log.Error("A supplier payment for " + supplierId + " could not be saved.", exception);
            if (useIdentity && outcome.NoCommitConfirmed) _identity!.ObserveRolledBack(operationId!);
            return new ServiceResult<SupplierPayment> { Error = outcome.NoCommitConfirmed
                ? "The supplier payment was not recorded. Refresh before retrying."
                : "The supplier payment outcome is unconfirmed. Verify payment history, account and drawer before retrying.",
                NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
    }

    private static string TrimIdentityNote(string? note) =>
        string.IsNullOrWhiteSpace(note) ? OperationIdentityService.OperationSupplierPaymentCreate
            : note.Trim().Length <= 120 ? note.Trim() : note.Trim()[..120];

    /// <summary>The stored result of an earlier committed request, if this identity already won.</summary>
    private static ServiceResult<SupplierPayment>? ReplayCommitted(OperationIdentityService.BeginOutcome identity)
    {
        if (identity.Kind != OperationIdentityBeginKind.AlreadyCommitted) return null;
        SupplierPayment? value = null;
        if (!string.IsNullOrWhiteSpace(identity.ResultJson))
        {
            try { value = System.Text.Json.JsonSerializer.Deserialize<SupplierPayment>(identity.ResultJson); }
            catch (System.Text.Json.JsonException) { value = null; }
        }
        var message = "This supplier payment was already saved earlier; it was not paid again.";
        return ServiceResult<SupplierPayment>.Success(value ?? new SupplierPayment(), new[] { message });
    }

    private static ServiceResult<SupplierPayment> Refused(OperationIdentityService.BeginOutcome identity) =>
        identity.Kind switch
        {
            OperationIdentityBeginKind.VerificationRequired =>
                new ServiceResult<SupplierPayment> { Error = "An interrupted save of this payment was never verified. Ask the owner or manager to verify it before trying again.",
                    NoCommitConfirmed = true },
            OperationIdentityBeginKind.ResolvedAlready =>
                new ServiceResult<SupplierPayment> { Error = "An interrupted save of this payment was already verified and closed. Enter it fresh if it is needed again.",
                    NoCommitConfirmed = true },
            _ => new ServiceResult<SupplierPayment> { Error = identity.Error ?? "That save is refused.",
                NoCommitConfirmed = true }
        };

    // ------------------------------------------------------------------ returning

    /// <summary>
    /// Goods back to the supplier under `SR-nnnn`: the stock leaves the chosen batches and the
    /// supplier's payable drops by a credit note (or stays put when the cash is handed back).
    /// </summary>
    public ServiceResult<SupplierReturnResult> Return(User user, SupplierReturnInput input)
    {
        try
        {
            return _db.Tx(connection =>
            {
                var reader = LedgerReadAccess.Require(_db, connection, _permissions, user, Modules.Suppliers);
                return SaveReturn(connection, input, reader);
            });
        }
        catch (ValidationException exception)
        {
            return ServiceResult<SupplierReturnResult>.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("A supplier return for " + input.SupplierId + " could not be saved.", exception);
            return ServiceResult<SupplierReturnResult>.Fail("The return could not be saved. Nothing was changed.");
        }
    }

    // ------------------------------------------------------------------ statement

    /// <summary>The supplier's statement on the same 58 / 80 mm pipeline as every other slip.</summary>
    /// <summary>
    /// Portion 11: one bulk job for several picked suppliers. Every supplier must build or none
    /// does. The summary lists name, phone and what the shop owes for the a4_list format.
    /// </summary>
    public ServiceResult<BulkPrintJob> BuildBulkStatements(User? user, IReadOnlyList<int> ids)
    {
        var clean = ids.Where(id => id > 0).Distinct().OrderBy(id => id).ToList();
        if (clean.Count == 0)
        {
            return ServiceResult<BulkPrintJob>.Fail("Pick at least one supplier first.");
        }

        try
        {
            var documents = new List<ReceiptDocument>();
            var summaries = new List<SupplierSummary>();
            foreach (var id in clean)
            {
                var page = Page(user, id);
                if (!page.Ok || page.Value is null)
                {
                    return ServiceResult<BulkPrintJob>.Fail(
                        "Supplier " + id + " could not be prepared; nothing was printed.");
                }

                var built = Statement(user, id);
                if (!built.Ok || built.Value is null)
                {
                    return ServiceResult<BulkPrintJob>.Fail(
                        "Supplier " + id + " could not be prepared; nothing was printed.");
                }

                documents.Add(built.Value);
                summaries.Add(page.Value.Summary);
            }

            var width = ReceiptService.ColumnsForMillimetres(_settings.GetInt("printer.width", 58));
            var summary = new ReceiptDocument
            {
                Title = "Suppliers (" + summaries.Count + ")",
                Width = width,
                AutoCut = _settings.GetBool("printer.autoCut", true),
                Copies = 1
            };
            summary.Lines.Add(new ReceiptLine(ReceiptService.Fit("SUPPLIERS (" + summaries.Count + ")", width), ReceiptAlign.Center, bold: true));
            summary.Lines.Add(ReceiptLine.Sep(width));
            foreach (var row in summaries)
            {
                summary.Lines.Add(new ReceiptLine(ReceiptService.Fit(row.Name, width), ReceiptAlign.Left, bold: true));
                summary.Lines.Add(new ReceiptLine(ReceiptService.TwoColumns(
                    (row.Phone ?? string.Empty).Trim(), row.PayableLabel, width)));
            }

            summary.Lines.Add(ReceiptLine.Sep(width));
            var payable = summaries.Where(row => row.PayablePaisa > 0).Sum(row => row.PayablePaisa);
            var advances = summaries.Where(row => row.PayablePaisa < 0).Sum(row => -row.PayablePaisa);
            summary.Lines.Add(new ReceiptLine(
                ReceiptService.TwoColumns("TOTAL OWED", Money.Format(payable), width),
                ReceiptAlign.Left, bold: true));
            if (advances > 0)
            {
                summary.Lines.Add(new ReceiptLine(
                    ReceiptService.TwoColumns("SUPPLIER ADVANCES", Money.Format(advances), width),
                    ReceiptAlign.Left, bold: true));
            }

            return ServiceResult<BulkPrintJob>.Success(new BulkPrintJob
            {
                Title = "Suppliers (" + summaries.Count + ")",
                Documents = documents,
                Summary = summary
            });
        }
        catch (Exception exception)
        {
            _log.Error("The bulk statements could not be prepared.", exception);
            return ServiceResult<BulkPrintJob>.Fail("The bulk statements could not be prepared. Check current Supplier access and try again.");
        }
    }

    public ServiceResult<ReceiptDocument> Statement(User? user, int supplierId)
    {
        var page = Page(user, supplierId);

        if (!page.Ok || page.Value is null)
        {
            return ServiceResult<ReceiptDocument>.Fail(page.Error ?? "The statement could not be prepared.");
        }

        var data = page.Value;
        var width = _settings.GetInt("printer.width", 58) >= 80 ? 48 : 32;

        var document = new ReceiptDocument
        {
            Title = "Supplier statement " + data.Summary.Name,
            Width = width,
            AutoCut = _settings.GetBool("printer.autoCut", true),
            Copies = 1
        };

        void Add(string text, ReceiptAlign align = ReceiptAlign.Left, bool bold = false, bool big = false) =>
            document.Lines.Add(new ReceiptLine(ReceiptService.Fit(text, width), align, bold, big));

        void Pair(string left, string right, bool bold = false) =>
            document.Lines.Add(new ReceiptLine(ReceiptService.TwoColumns(left, right, width), ReceiptAlign.Left, bold));

        var shop = _settings.GetString("store.name");
        Add(string.IsNullOrWhiteSpace(shop) ? "Area11" : shop, ReceiptAlign.Center, bold: true);
        document.Lines.Add(ReceiptLine.Sep(width));
        Add("SUPPLIER STATEMENT", ReceiptAlign.Center, bold: true, big: true);

        Add(data.Summary.Name, bold: true);
        Pair(data.Summary.AgencyLabel, data.Summary.PhoneLabel);
        Pair(data.Summary.ActivityText, "Last: " + data.Summary.LastPurchaseLabel);
        document.Lines.Add(ReceiptLine.Sep(width));

        foreach (var line in data.Lines)
        {
            var amount = line.DebitPaisa > 0
                ? "+" + Money.Fixed(line.DebitPaisa)
                : line.CreditPaisa > 0 ? "-" + Money.Fixed(line.CreditPaisa) : "-";

            Pair(line.SlipDate, amount + "  = " + Money.Fixed(line.RunningPaisa));
            Add("  " + ReceiptService.Fit(line.Code + " " + line.Description, width - 2));
        }

        document.Lines.Add(ReceiptLine.Sep(width));
        if (data.StoredPaisa < 0)
        {
            Pair("SUPPLIER ADVANCE", Money.Fixed(-data.StoredPaisa), bold: true);
            Add("The supplier owes the shop this advance; it is not an amount to pay.");
        }
        else
        {
            Pair("TOTAL PAYABLE", Money.Fixed(data.StoredPaisa), bold: true);
        }
        Pair("Purchases", Money.Fixed(data.Summary.PurchasesPaisa));
        Pair("Paid", Money.Fixed(data.Summary.PaidPaisa));
        Pair("Credit notes", Money.Fixed(data.Summary.CreditedPaisa));

        if (!data.BooksMatch)
        {
            Add("NOTE: the payable does not match its history.", ReceiptAlign.Center, bold: true);
        }

        document.Lines.Add(ReceiptLine.Sep(width));
        Add("Checked by: ______________");
        Add("Signature");
        document.Lines.Add(ReceiptLine.Sep(width));

        var footer = _settings.GetString("store.footerNote");
        if (!string.IsNullOrWhiteSpace(footer))
        {
            Add(footer, ReceiptAlign.Center);
        }

        return ServiceResult<ReceiptDocument>.Success(document);
    }

    // ------------------------------------------------------------------- saving

    private ServiceResult<SupplierReturnResult> SaveReturn(
        SqliteConnection connection, SupplierReturnInput input, User user)
    {
        if (input.Lines is null || input.Lines.Count == 0)
        {
            throw new ValidationException("Add at least one batch to send back.");
        }

        var reason = (input.Reason ?? string.Empty).Trim().ToLowerInvariant();
        if (Array.IndexOf(ReturnReasons, reason) < 0)
        {
            throw new ValidationException("Choose a reason for the return.");
        }

        var supplier = _db.QuerySingle<SupplierBalanceRow>(connection, @"
SELECT id, name, balance_paisa AS payablePaisa FROM suppliers WHERE id = @id AND active = 1;",
            new { id = input.SupplierId })
            ?? throw new ValidationException("That supplier was not found.");

        var warnings = new List<string>();
        var stamp = Clock.Now();

        // Repeated batch lines are allowed. StockPolicy sees each earlier line's in-transaction
        // decrement, so their combined quantity is guarded rather than validated independently.
        var planned = new List<PlannedReturnLine>();
        var locationPlanner = new LocationStockService(_db);

        foreach (var wanted in input.Lines)
        {
            if (wanted.QtyEntered <= 0)
            {
                throw new ValidationException("Every line needs a quantity bigger than zero.");
            }

            var product = _db.QuerySingle<ProductDbRow>(connection, @"
SELECT id, name, base_unit AS baseUnit, box_strips AS boxStrips, strip_tablets AS stripTablets,
       cost_paisa AS costPaisa
FROM products WHERE id = @id AND active = 1;", new { id = wanted.ProductId })
                ?? throw new ValidationException("A medicine in this return is not in the list any more.");

            var batch = _db.QuerySingle<BatchDbRow>(connection, @"
SELECT id, product_id AS productId, batch_no AS batchNo, qty_base AS qtyBase,
       cost_paisa AS costPaisa, expiry_date AS expiryDate, supplier_id AS supplierId
FROM batches WHERE id = @id AND product_id = @productId AND active = 1;",
                new { id = wanted.BatchId, productId = product.Id })
                ?? throw new ValidationException(
                    product.Name + ": that batch is not on the shelf any more. Refresh the list.");

            // A batch normally goes back to the company that sold it. When it did not come from this
            // supplier, the credit note would land on the wrong account - say so, but do not stop
            // the shop (the owner may be settling an old arrangement).
            if (batch.SupplierId is int batchSupplier && batchSupplier != input.SupplierId)
            {
                warnings.Add(product.Name + " (" + batch.BatchNo + ") was received from another supplier. "
                    + "The credit note will still be put on " + supplier.Name + " - check that this is right.");
            }

            var qtyBase = Calc.ToBase(wanted.QtyEntered,
                Packs.PerUnit(product.BoxStrips, product.StripTablets, wanted.Unit));

            if (!double.IsFinite(qtyBase) || qtyBase <= 0)
            {
                throw new ValidationException(product.Name + ": the quantity must be a real number more than zero.");
            }

            var costPaisa = batch.CostPaisa > 0 ? batch.CostPaisa : product.CostPaisa;

            planned.Add(new PlannedReturnLine
            {
                Product = product,
                Batch = batch,
                QtyBase = qtyBase,
                CostPaisa = costPaisa,
                LineTotalPaisa = Calc.Round(qtyBase * costPaisa),
                Allocation = locationPlanner.PlanOutgoing(connection, product.Id, batch.Id, qtyBase,
                    wanted.BinId, "supplier_return")
            });
        }

        var totalPaisa = planned.Sum(line => line.LineTotalPaisa);
        var settlement = PlanSupplierReturn(input, totalPaisa, user);
        var cashShiftId = settlement.CashPaisa > 0
            ? CashShiftGuard.RequireOpenShift(_db, connection, "cash supplier refund", settlement.CashPaisa)
            : (int?)null;
        var shiftId = cashShiftId ?? (settlement.OnlinePaisa > 0
            ? CashShiftGuard.CurrentOpenShiftId(_db, connection)
            : (int?)null);

        // The number is taken only once every line has passed its checks, so a refused form does not
        // burn an SR number.
        var code = _numbering.Take(connection, "supplierReturn");

        _db.Execute(connection, @"
INSERT INTO supplier_returns(code, date, supplier_id, purchase_id, reason, note, total_paisa, settled,
                             user_id, created_at, shift_id, refund_method, cash_refund_paisa,
                             online_refund_paisa, credit_reduced_paisa, product_refund_paisa, refund_tag)
VALUES(@code, @at, @supplierId, NULL, @reason, @note, @total, @settled, @userId, @at, @shiftId,
       @method, @cash, @online, @credit, @goods, @tag);",
            new
            {
                code,
                at = stamp,
                supplierId = supplier.Id,
                reason,
                note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note!.Trim(),
                total = totalPaisa,
                settled = settlement.RefundMethod == PaymentRoutes.Cash ? 1 : 0,
                userId = user.Id,
                shiftId,
                method = settlement.RefundMethod,
                cash = settlement.CashPaisa,
                online = settlement.OnlinePaisa,
                credit = settlement.CreditPaisa,
                goods = settlement.GoodsPaisa,
                tag = settlement.WalletTag
            });

        var returnId = (int)_db.NextId(connection);

        foreach (var line in planned)
        {
            _db.Execute(connection, @"
INSERT INTO supplier_return_items(return_id, product_id, batch_id, bin_id, qty_base, cost_paisa, line_total_paisa)
VALUES(@returnId, @productId, @batchId, @binId, @qty, @cost, @total);",
                new
                {
                    returnId,
                    productId = line.Product.Id,
                    batchId = line.Batch.Id,
                    binId = line.Allocation.BinId,
                    qty = line.QtyBase,
                    cost = line.CostPaisa,
                    total = line.LineTotalPaisa
                });
            var supplierReturnItemId = (int)_db.NextId(connection);
            _locations.CaptureOutgoing(connection, line.Allocation);
            _locations.WriteOutgoingLocation(connection, line.Allocation);

            StockPolicy.Decrease(_db, connection, line.Product.Id, line.Batch.Id, line.QtyBase,
                line.Product.Name, line.Product.BaseUnit, "return to the supplier");

            _db.Execute(connection, @"
INSERT INTO stock_movements(product_id, batch_id, type, qty_base, ref_type, ref_id, ref_code, note,
                            user_id, created_at)
VALUES(@productId, @batchId, 'supplier_return', @qty, 'supplier_return', @returnId, @code, @note,
       @userId, @at);",
                new
                {
                    productId = line.Product.Id,
                    batchId = line.Batch.Id,
                    qty = -line.QtyBase,
                    returnId,
                    code,
                    note = "Supplier return " + code + " (" + ReasonLabel(reason) + ")",
                    userId = user.Id,
                    at = stamp
                });
            _locations.Record(connection, line.Allocation, user, returnId, supplierReturnItemId, code, stamp);
        }

        // Only Credit changes the payable. Cash and online are money received from the supplier;
        // Goods is an exchange part and never becomes a hidden cash or Advance remainder.
        var newPayable = supplier.PayablePaisa - settlement.CreditPaisa;
        if (settlement.CreditPaisa > 0)
        {
            _db.Execute(connection, "UPDATE suppliers SET balance_paisa = @balance WHERE id = @id;",
                new { balance = newPayable, id = supplier.Id });
        }

        if (settlement.CashPaisa > 0)
        {
            warnings.Add("The " + Money.Format(settlement.CashPaisa) + " was taken in cash. The supplier's account "
                + "is unchanged for that part; the cash belongs in the drawer, not in `payments`.");
        }

        if (newPayable < 0)
        {
            warnings.Add("The credit note is bigger than what was owed: "
                + Money.Format(-newPayable) + " now stands in the shop's favour with "
                + supplier.Name + ". The next purchase will set it off.");
        }

        foreach (var onlinePart in settlement.OnlineParts)
        {
            var arrived = new OnlineLedgerService(_db, _audit, _log).Write(connection, user,
                new OnlineLedgerService.Line
                {
                    Tag = onlinePart.WalletId!,
                    Direction = "in",
                    AmountPaisa = onlinePart.AmountPaisa,
                    Cause = "refund",
                    SupplierId = supplier.Id,
                    SupplierReturnId = returnId,
                    ShiftId = shiftId,
                    Date = stamp,
                    TransactionRef = onlinePart.TransactionRef,
                    Note = "Supplier return " + code + " · online money received"
                });
            if (!arrived.Ok || arrived.Value is null)
                throw new ValidationException("The online supplier refund could not be written to the wallet. "
                    + arrived.Error + " Nothing was saved.");
        }

        _audit.Record(connection, user, "Suppliers", "supplier_return", "supplier_returns", returnId.ToString(),
            oldValue: supplier.PayablePaisa.ToString(CultureInfo.InvariantCulture),
            newValue: newPayable.ToString(CultureInfo.InvariantCulture),
            details: code + " " + Money.Format(totalPaisa) + ", " + ReasonLabel(reason)
                + $", {settlement.RefundMethod}: cash {Money.Format(settlement.CashPaisa)}, "
                + $"online {Money.Format(settlement.OnlinePaisa)}, credit {Money.Format(settlement.CreditPaisa)}, "
                + $"goods {Money.Format(settlement.GoodsPaisa)}, lines: " + planned.Count);

        var result = new SupplierReturnResult
        {
            ReturnId = returnId,
            Code = code,
            TotalPaisa = totalPaisa,
            NewPayablePaisa = newPayable,
            CashReceived = settlement.RefundMethod == PaymentRoutes.Cash,
            CashPaisa = settlement.CashPaisa,
            OnlinePaisa = settlement.OnlinePaisa,
            CreditPaisa = settlement.CreditPaisa,
            GoodsPaisa = settlement.GoodsPaisa,
            RefundMethod = settlement.RefundMethod,
            WalletTag = settlement.WalletTag
        };

        foreach (var warning in warnings)
        {
            result.Warnings.Add(warning);
        }

        return ServiceResult<SupplierReturnResult>.Success(result, warnings.ToArray());
    }

    // -------------------------------------------------------------------- reads

    private List<SupplierMovement> ReadMovements(SqliteConnection connection, int supplierId)
    {
        // Aliases carry the property names: Dapper matches by name, so a "debit" column would never
        // reach DebitPaisa and the running balance would silently read zero.
        var purchases = _db.Query<SupplierMovement>(connection, @"
SELECT p.date AS date, 'purchase' AS kind, p.code AS code,
       p.total_paisa AS debitPaisa, 0 AS creditPaisa,
       'Bought ' || printf('%d', (SELECT COUNT(1) FROM purchase_items i WHERE i.purchase_id = p.id))
           || ' item(s)' AS description
FROM purchases p
WHERE p.supplier_id = @id
ORDER BY p.date, p.id;", new { id = supplierId });

        // The part of a purchase that was paid on the spot. It is NOT in the standalone list above
        // (that list excludes anything tied to a purchase), so without this line the rebuilt payable
        // would be bigger than the stored one by exactly the money already handed over.
        var paidWithPurchase = _db.Query<SupplierMovement>(connection, @"
SELECT p.date AS date, 'payment' AS kind, p.code AS code,
       0 AS debitPaisa, p.paid_paisa AS creditPaisa,
       'Paid with the purchase' AS description
FROM purchases p
WHERE p.supplier_id = @id AND p.paid_paisa > 0
ORDER BY p.date, p.id;", new { id = supplierId });

        var payments = _db.Query<SupplierMovement>(connection, @"
SELECT pm.date AS date, 'payment' AS kind,
       'PAY-' || printf('%04d', pm.id) AS code,
       0 AS debitPaisa, pm.amount_paisa AS creditPaisa,
       'Paid (' || pm.method || ')' AS description
FROM payments pm
WHERE pm.supplier_id = @id AND pm.purchase_id IS NULL
  AND pm.provisional_return_id IS NULL
ORDER BY pm.date, pm.id;", new { id = supplierId });

        var returns = _db.Query<SupplierMovement>(connection, @"
SELECT r.date AS date,
       CASE WHEN r.refund_method = 'split' THEN 'split_return'
            WHEN r.refund_method = 'online' THEN 'online_return'
            WHEN r.settled = 1 OR r.refund_method = 'cash' THEN 'cash_return'
            ELSE 'credit_note' END AS kind,
       r.code AS code,
       0 AS debitPaisa,
       CASE WHEN r.refund_method = 'split' THEN r.credit_reduced_paisa
            WHEN r.settled = 1 OR r.refund_method IN ('cash', 'online') THEN 0
            ELSE r.total_paisa END AS creditPaisa,
       CASE WHEN r.refund_method = 'split'
            THEN 'Returned split: cash ' || r.cash_refund_paisa || ', online ' || r.online_refund_paisa
                 || ', credit ' || r.credit_reduced_paisa || ', goods ' || r.product_refund_paisa
            WHEN r.settled = 1 OR r.refund_method = 'cash'
            THEN 'Returned, cash received: ' || replace(IFNULL(r.reason, 'other'), '_', ' ')
            WHEN r.refund_method = 'online'
            THEN 'Returned, online received: ' || replace(IFNULL(r.reason, 'other'), '_', ' ')
            ELSE 'Returned (' || replace(IFNULL(r.reason, 'other'), '_', ' ') || ')' END AS description
FROM supplier_returns r
WHERE r.supplier_id = @id
ORDER BY r.date, r.id;", new { id = supplierId });

        var output = new List<SupplierMovement>();
        output.AddRange(purchases);
        output.AddRange(paidWithPurchase);
        output.AddRange(payments);
        output.AddRange(returns);

        // Oldest first: money in (a purchase) before money out on the same day, then a stable order.
        return output
            .OrderBy(line => line.Date, StringComparer.Ordinal)
            .ThenBy(line => line.Kind == "purchase" ? 0 : 1)
            .ToList();
    }

    private const string SummarySql = @"
SELECT s.id AS id, s.name AS name, s.agency AS agency, s.phone AS phone, s.address AS address,
       s.balance_paisa AS payablePaisa, s.opening_balance_paisa AS openingPaisa,
       IFNULL((SELECT SUM(p.total_paisa) FROM purchases p WHERE p.supplier_id = s.id), 0) AS purchasesPaisa,
       IFNULL((SELECT SUM(pm.amount_paisa) FROM payments pm
               WHERE pm.supplier_id = s.id AND pm.purchase_id IS NULL
                 AND pm.provisional_return_id IS NULL), 0)
         + IFNULL((SELECT SUM(p.paid_paisa) FROM purchases p WHERE p.supplier_id = s.id), 0) AS paidPaisa,
       IFNULL((SELECT SUM(CASE WHEN r.refund_method = 'split' THEN r.credit_reduced_paisa
                               WHEN r.settled = 0 AND r.refund_method NOT IN ('cash', 'online') THEN r.total_paisa
                               ELSE 0 END) FROM supplier_returns r
               WHERE r.supplier_id = s.id), 0) AS creditedPaisa,
       IFNULL((SELECT SUM(CASE WHEN r.refund_method = 'split' THEN r.cash_refund_paisa + r.online_refund_paisa
                               WHEN r.settled = 1 OR r.refund_method IN ('cash', 'online') THEN r.total_paisa
                               ELSE 0 END) FROM supplier_returns r
               WHERE r.supplier_id = s.id), 0) AS refundedPaisa,
       (SELECT COUNT(1) FROM purchases p WHERE p.supplier_id = s.id) AS purchasesCount,
       (SELECT COUNT(1) FROM supplier_returns r WHERE r.supplier_id = s.id) AS returnsCount,
       (SELECT MAX(p.date) FROM purchases p WHERE p.supplier_id = s.id) AS lastPurchaseDate,
       IFNULL(s.place_id, 0) AS placeId, pl.name AS placeName, IFNULL(pl.active, 1) AS placeActive,
       IFNULL(s.credit_limit_paisa, 0) AS creditLimitPaisa
FROM suppliers s
LEFT JOIN places pl ON pl.id = s.place_id
";

    /// <summary>Pure settlement planning for the legacy switch and the explicit C3 split.</summary>
    private static SupplierReturnPlan PlanSupplierReturn(SupplierReturnInput input, long totalPaisa, User user)
    {
        var split = input.PaymentPlanIsExplicit
            || string.Equals(input.RefundMethod?.Trim(), PaymentRoutes.Split, StringComparison.OrdinalIgnoreCase);
        if (split)
        {
            if (input.CashReceived)
                throw new ValidationException("An explicit supplier-return split cannot also use the legacy Cash received switch.");
            if (!string.Equals(input.RefundMethod?.Trim(), PaymentRoutes.Split, StringComparison.OrdinalIgnoreCase))
                throw new ValidationException("An explicit supplier-return payment plan must use the split method.");
            if (!string.IsNullOrWhiteSpace(input.RefundTag))
                throw new ValidationException("A split supplier return must put the wallet on its online part, not on RefundTag.");
            if (totalPaisa <= 0)
                throw new ValidationException("An explicit supplier-return split needs a positive return value.");

            var validation = ReturnPaymentPlanValidator.Validate(
                new PaymentPlan
                {
                    Route = PaymentRoutes.Split,
                    TotalPaisa = totalPaisa,
                    Parts = input.PaymentParts ?? new List<PaymentPart>()
                });
            if (!validation.IsValid || !validation.CanPost)
                throw new ValidationException(string.Join(Environment.NewLine, validation.Errors));
            if (!user.IsOwner && validation.Parts.Any(part => part.Route == PaymentRoutes.Credit && part.AmountPaisa > 0))
                throw new ValidationException("Only the Owner can authorize Credit/Advance supplier-return settlement.");

            var plan = new SupplierReturnPlan { RefundMethod = PaymentRoutes.Split };
            foreach (var part in validation.Parts)
            {
                switch (part.Route)
                {
                    case PaymentRoutes.Cash:
                        plan.CashPaisa = checked(plan.CashPaisa + part.AmountPaisa);
                        break;
                    case PaymentRoutes.Online:
                        plan.OnlinePaisa = checked(plan.OnlinePaisa + part.AmountPaisa);
                        plan.OnlineParts.Add(new PaymentPart
                        {
                            Route = PaymentRoutes.Online,
                            AmountPaisa = part.AmountPaisa,
                            WalletId = part.WalletId,
                            TransactionRef = part.TransactionRef
                        });
                        break;
                    case PaymentRoutes.Credit:
                        plan.CreditPaisa = checked(plan.CreditPaisa + part.AmountPaisa);
                        break;
                    case ReturnPaymentRoutes.Goods:
                        plan.GoodsPaisa = checked(plan.GoodsPaisa + part.AmountPaisa);
                        break;
                }
            }
            plan.WalletTag = plan.OnlineParts.Select(part => part.WalletId?.Trim().ToLowerInvariant())
                .Where(tag => !string.IsNullOrWhiteSpace(tag)).Distinct(StringComparer.Ordinal).SingleOrDefault();
            return plan;
        }

        if ((input.PaymentParts?.Count ?? 0) > 0)
            throw new ValidationException("A direct supplier return must not contain split parts; choose split instead.");

        var method = (input.RefundMethod ?? string.Empty).Trim().ToLowerInvariant();
        if (method.Length == 0) method = input.CashReceived ? PaymentRoutes.Cash : PaymentRoutes.Credit;
        if (input.CashReceived && method != PaymentRoutes.Cash)
            throw new ValidationException("CashReceived=true is only compatible with a direct cash supplier return.");

        if (!string.IsNullOrWhiteSpace(input.RefundTag) && method != PaymentRoutes.Online)
            throw new ValidationException("A wallet is allowed only on an online supplier return, not on " + method + ".");

        var direct = new SupplierReturnPlan { RefundMethod = method };
        switch (method)
        {
            case PaymentRoutes.Cash:
                direct.CashPaisa = totalPaisa;
                break;
            case PaymentRoutes.Online:
                var wallet = (input.RefundTag ?? string.Empty).Trim().ToLowerInvariant();
                if (wallet.Length == 0)
                    throw new ValidationException("Choose which wallet the supplier paid into; an online return needs a wallet.");
                direct.OnlinePaisa = totalPaisa;
                direct.WalletTag = wallet;
                direct.OnlineParts.Add(new PaymentPart
                {
                    Route = PaymentRoutes.Online,
                    AmountPaisa = totalPaisa,
                    WalletId = wallet
                });
                break;
            case PaymentRoutes.Credit:
                direct.CreditPaisa = totalPaisa;
                break;
            default:
                throw new ValidationException("Choose cash, online, credit, or split for this supplier return; Goods belongs inside Split.");
        }
        if (direct.CreditPaisa > 0 && !user.IsOwner)
            throw new ValidationException("Only the Owner can authorize Credit/Advance supplier-return settlement.");
        return direct;
    }

    private static string ReasonLabel(string reason) => reason switch
    {
        ReasonExpired => "Expired",
        ReasonDamaged => "Broken / damaged",
        ReasonWrongItem => "Wrong goods",
        ReasonOverstock => "Overstock",
        _ => "Other"
    };

    // -------------------------------------------------------------------- types

    private sealed class SupplierBalanceRow
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public long PayablePaisa { get; set; }
    }

    private sealed class ProductDbRow
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string BaseUnit { get; set; } = "tablet";

        public int BoxStrips { get; set; }

        public int StripTablets { get; set; }

        public long CostPaisa { get; set; }
    }

    private sealed class BatchDbRow
    {
        public int Id { get; set; }

        public int ProductId { get; set; }

        public string BatchNo { get; set; } = string.Empty;

        public double QtyBase { get; set; }

        public long CostPaisa { get; set; }

        public string? ExpiryDate { get; set; }

        public int? SupplierId { get; set; }
    }

    private sealed class SupplierReturnPlan
    {
        public string RefundMethod { get; set; } = string.Empty;
        public long CashPaisa { get; set; }
        public long OnlinePaisa { get; set; }
        public long CreditPaisa { get; set; }
        public long GoodsPaisa { get; set; }
        public string? WalletTag { get; set; }
        public List<PaymentPart> OnlineParts { get; } = new();
    }

    private sealed class PlannedReturnLine
    {
        public ProductDbRow Product { get; set; } = new();

        public BatchDbRow Batch { get; set; } = new();

        public double QtyBase { get; set; }

        public long CostPaisa { get; set; }

        public long LineTotalPaisa { get; set; }

        public LocationAllocation Allocation { get; set; } = new();
    }
}
