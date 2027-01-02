using Area11.Core.Data;
using Area11.Core.Models;
using CanonicalPaymentPlan = Area11.Core.Models.PaymentPlan;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;

namespace Area11.Core.Services;

/// <summary>
/// The counter (Spec 12.2). One transaction:
///   validate → FEFO batches → tier price → discount guard → tax → round down with cost guard →
///   reconcile the lines → separate sale-level Extra/cap/final-cost guard → deduct stock through the D-93 non-negative policy → sale + payments →
///   customer khata → black box.
/// The same calculation produces both the live quote and the saved bill, so the cashier can
/// never see a total different from the one stored.
/// </summary>
public sealed class SaleService
{
    // Planning tolerance is for binary residue only (for example 0.1 + 0.2 versus 0.3). It is
    // relative to the requested quantity: a fixed absolute epsilon could silently under-allocate a
    // very small line while charging for the whole request. StockPolicy's SQL remains strict.
    private static double PlanningTolerance(double quantity) => Math.Abs(quantity) * 0.000000000001d;

    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly NumberingService _numbering;
    private readonly SettingsService _settings;
    private readonly PermissionService _permissions;
    private readonly LogService _log;
    private readonly OperationIdentityService? _identity;
    private readonly LocationStockService _locations;

    /// <summary>
    /// Point 5 of the owner's online-money decisions: the online book is the home and `payments` is
    /// its mirror, both written inside the bill's own transaction by that one service. A sale never
    /// writes an online row on its own, so the two can never disagree.
    /// </summary>
    private readonly OnlineLedgerService _online;

    /// <summary>
    /// The identity of the bill THIS call is writing. It is a field rather than a parameter so the
    /// pinned transaction shape of <see cref="Create"/> stays exactly as the older gates demand.
    /// One bill at a time is enforced below, never assumed.
    /// </summary>
    private string? _pendingSaleOperationId;

    /// <summary>1 = a bill is being written; 0 = free. Guards the hand-off above from a second bill.</summary>
    private int _billInFlight;

    public SaleService(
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
        _online = new OnlineLedgerService(db, audit, log);
        _locations = new LocationStockService(db);
    }

    /// <summary>
    /// The wallets this shop has actually used online, newest name last (Part 2, owner point 5).
    /// The counter offers these beside the three names the owner's examples use, so a wallet he
    /// starts using appears on the till without a code change. Read-only: the till asking a
    /// question must never write a row.
    /// </summary>
    public List<string> KnownOnlineTags()
    {
        try
        {
            using var connection = _db.Open();
            return _db.Query<string>(connection,
                "SELECT tag FROM online_entries WHERE tag <> '' GROUP BY tag ORDER BY MIN(id);").ToList();
        }
        catch (Exception exception)
        {
            // A till that cannot read the wallet names still takes cash; refusing the whole counter
            // window over a hint list would stop the shop for a word.
            _log.Warn("The online wallet names could not be read: " + exception.Message);
            return new List<string>();
        }
    }

    /// <summary>
    /// Cashier-screen guidance only (batch 2, portion 2). Read current stock, including cumulative
    /// pack quantities and expired batches, without saving warnings on a sale or receipt. Quote
    /// and Create still enforce D-93 independently; even the owner cannot oversell.
    /// </summary>
    public ServiceResult<List<string>> CounterWarnings(SaleInput input, User? user)
    {
        try
        {
            using var connection = _db.Open();
            RequirePostingReader(connection, user);
            var warnings = new List<string>();
            foreach (var group in input.Lines.GroupBy(line => line.ProductId))
            {
                var product = _db.QuerySingle<Product>(connection, @"
SELECT id, name, base_unit, box_strips, strip_tablets, retail_paisa
FROM products WHERE id = @id AND active = 1;", new { id = group.Key });
                if (product is null)
                {
                    continue;
                }

                var requested = group.Sum(line => line.Quantity * product.QuantityPerSelectedUnit(line.Unit));
                var book = _db.QuerySingle<double>(connection, @"
SELECT COALESCE(SUM(qty_base), 0) FROM batches
WHERE product_id = @id AND active = 1;", new { id = group.Key });
                var sellable = _db.QuerySingle<double>(connection, @"
SELECT COALESCE(SUM(qty_base), 0) FROM batches
WHERE product_id = @id AND active = 1 AND qty_base > 0
  AND (expiry_date IS NULL OR expiry_date = '' OR date(expiry_date) >= date('now','localtime'));",
                    new { id = group.Key });
                if (double.IsFinite(requested) && requested > 0
                    && requested - Math.Min(book, sellable) > PlanningTolerance(requested))
                {
                    warnings.Add(product.Name + ": not in stock for this quantity. No one can make this bill; receive stock or reduce the quantity.");
                }
                if (product.RetailPaisa <= 0)
                {
                    warnings.Add(product.Name + ": no retail price is set. A person granted rate-edit permission may enter a rate; stock and purchase-cost checks still apply.");
                }
            }
            return ServiceResult<List<string>>.Success(warnings);
        }
        catch (ValidationException exception) { return ServiceResult<List<string>>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("Counter availability could not be checked.", exception);
            return ServiceResult<List<string>>.Fail("Availability could not be checked. Refresh and try again.");
        }
    }

    public ServiceResult<SaleQuote> Quote(SaleInput input, User user)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
            user = RequirePostingReader(connection, user);
            var computed = Compute(connection, input, user);

            var split = Plan(input, computed.TotalPaisa, allowIncomplete: true);

            var warnings = new List<string>(computed.Warnings);

            // The save refuses a tender that does not cover the cash part (see Save). Saying the same
            // thing HERE means the cashier reads it while typing, not after pressing "Make bill" -
            // a refusal after the button is a queue at the counter, and the screen had already shown
            // a total. It is a warning, not a failure, because the total must stay on the screen
            // while the cashier corrects the amount.
            if (split.CashPartPaisa > 0 && input.TenderedPaisa > 0
                && input.TenderedPaisa < split.CashPartPaisa)
            {
                warnings.Add(
                    $"Cash received ({Money.Format(input.TenderedPaisa)}) is less than the cash part "
                    + $"of the bill ({Money.Format(split.CashPartPaisa)}) - put the rest on khata, "
                    + "or collect it in full.");
            }

            var change = split.ChangePaisa(input.TenderedPaisa, input.PaymentPlanIsExplicit || string.Equals(input.PaymentMethod, PaymentRoutes.Split, StringComparison.OrdinalIgnoreCase));

            var canSeeCost = CostPolicy.CanSee(_permissions, _settings, user);
            var canSeeProfit = ProfitPolicy.CanSee(_permissions, _settings, user);

            return ServiceResult<SaleQuote>.Success(new SaleQuote
            {
                DiscountBasis = input.DiscountBasis ?? _settings.GetString("discount.billBasis"),
                Lines = computed.Lines.GroupBy(line => line.InputIndex).OrderBy(group => group.Key)
                    .Select(group => new SaleLinePricing
                    {
                        CostKnown = canSeeCost,
                        ProfitKnown = canSeeProfit,
                        CostPaisa = canSeeCost
                            ? group.Sum(line => line.LineCostPaisa) : 0,
                        ProfitPaisa = canSeeProfit
                            ? group.Sum(line => line.GrossPaisa - line.DiscountPaisa - line.LineCostPaisa) : 0,
                        GrossPaisa = group.Sum(line => line.GrossPaisa),
                        NetPaisa = group.Sum(line => line.GrossPaisa - line.DiscountPaisa)
                    }).ToList(),
                SubtotalPaisa = computed.SubtotalPaisa,
                DiscountPaisa = computed.DiscountPaisa,
                TaxPaisa = computed.TaxPaisa,
                RoundPaisa = computed.RoundPaisa,
                PreExtraTotalPaisa = computed.PreExtraTotalPaisa,
                ExtraDiscountPaisa = computed.ExtraDiscountPaisa,
                TotalPaisa = computed.TotalPaisa,
                ChangePaisa = change,
                CashPartPaisa = split.CashPartPaisa,
                OnlinePartPaisa = split.OnlinePartPaisa,
                CreditPartPaisa = split.CreditPartPaisa,
                PaymentRemainingPaisa = split.UnallocatedPaisa,
                RedeemPoints = computed.RedeemPoints,
                RedeemPaisa = computed.RedeemPaisa,
                Units = computed.Lines.Sum(line => line.QtyBase),
                Warnings = warnings
            }, warnings.ToArray());
            });
        }
        catch (ValidationException exception)
        {
            return ServiceResult<SaleQuote>.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("The bill could not be calculated.", exception);
            return ServiceResult<SaleQuote>.Fail("The bill could not be calculated.");
        }
    }

    /// <summary>Current account/module preflight with Desktop-enabled proof;not a transferable token.</summary>
    public ServiceResult CheckPostingAccess(User? user)
    {
        try
        {
            _db.Read(connection => { RequirePostingReader(connection, user); return true; });
            return ServiceResult.Success();
        }
        catch (ValidationException exception) { return ServiceResult.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("Counter access could not be checked.", exception);
            return ServiceResult.Fail("Counter access could not be checked. Sign in or refresh before billing.");
        }
    }

    internal User RequirePostingReader(SqliteConnection connection, User? user) =>
        SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Pos);

    /// <summary>
    /// The counter bill (portion 3). An optional <paramref name="operationId"/> gives this one bill a
    /// durable identity, so a lost answer, a closed app or a second press can never charge the
    /// customer twice: the same id replays the saved bill instead of writing a second one.
    ///
    /// What is bound to the identity is the CONTENT of the bill (customer, lines, quantities, rates,
    /// discounts, payments) - never the tender handed over, because the change owed is a
    /// consequence of the bill, not part of who it is.
    /// </summary>
    public ServiceResult<SaleResult> Create(SaleInput input, User user, string? operationId = null)
    {
        var outcome = new TransactionOutcome();
        if (ContainsCardTender(input))
        {
            return new ServiceResult<SaleResult>
            {
                Error = TenderPolicy.CardRemovedMessage,
                NoCommitConfirmed = true
            };
        }
        var useIdentity = !string.IsNullOrWhiteSpace(operationId) && _identity is not null;

        // Two bills at once would share the hand-off field below. The counter has one page and one
        // button, but "nobody will do that" is not a safety rule: the second bill is refused here,
        // before anything is read or written, and nothing is lost.
        if (useIdentity && Interlocked.CompareExchange(ref _billInFlight, 1, 0) != 0)
        {
            return new ServiceResult<SaleResult> { Error =
                "Another bill is being saved right now. Wait for its answer, then make this one.",
                NoCommitConfirmed = true };
        }

        try
        {
            if (useIdentity)
            {
                OperationIdentityService.BeginOutcome identity;
                try
                {
                    identity = _identity!.BeginComposed(operationId!, OperationIdentityService.OperationSaleCreate,
                        BillIdentity(input), TrimSaleIdentityNote("Bill for customer " + input.CustomerId));
                }
                catch (Exception exception)
                {
                    // Tx A failed: nothing was written, and the identity stays untouched for a retry.
                    _log.Error("The bill's identity could not be opened.", exception);
                    return new ServiceResult<SaleResult> { Error =
                        "The bill could not be started; nothing was saved. Try again.", NoCommitConfirmed = true };
                }

                var replay = ReplayCommittedSale(identity);
                if (replay is not null)
                {
                    return replay;
                }
                if (identity.Kind != OperationIdentityBeginKind.Proceed)
                {
                    return RefusedSale(identity);
                }
            }
            // A drawer is required only when this bill actually takes physical cash. Card, online
            // and credit postings do not touch the till. Save repeats the cash guard in its write
            // transaction so a stale preflight can never authorize a closed or left-open drawer.
            if (MayMoveCash(input))
            {
                if (LeftOpenDrawerWords() is { } leftOpen)
                {
                    if (useIdentity) _identity!.ObserveRolledBack(operationId!);
                    return new ServiceResult<SaleResult> { Error = leftOpen, NoCommitConfirmed = true };
                }
                try
                {
                    using var check = _db.Open();
                    CashShiftGuard.RequireOpenShift(_db, check, "cash bill");
                }
                catch (ValidationException exception)
                {
                    if (useIdentity) _identity!.ObserveRolledBack(operationId!);
                    return new ServiceResult<SaleResult> { Error = exception.Message, NoCommitConfirmed = true };
                }
                catch (Exception exception)
                {
                    _log.Error("The drawer could not be checked before a cash bill.", exception);
                    if (useIdentity) _identity!.ObserveRolledBack(operationId!);
                    return new ServiceResult<SaleResult>
                    {
                        Error = "The drawer could not be checked. Open or refresh the shift, then make the bill.",
                        NoCommitConfirmed = true
                    };
                }
            }

            try
            {
                _pendingSaleOperationId = useIdentity ? operationId : null;
                ServiceResult<SaleResult> result;
                try
                {
                    result = _db.Tx(connection =>
                    {
                        var reader = RequirePostingReader(connection, user);
                        // A live leave record needs the explicit handover sentence. Save then repeats
                        // the physical-cash guard in this transaction before numbering or business writes.
                        if (MayMoveCash(input))
                        {
                            if (LeftOpenDrawerWords(connection) is { } leftOpenInside)
                                throw new ValidationException(leftOpenInside);
                        }
                        return Save(connection, input, reader);
                    }, outcome);
                }
                finally
                {
                    _pendingSaleOperationId = null;
                }
                return result;
            }
            catch (ValidationException exception)
            {
                if (useIdentity && outcome.NoCommitConfirmed) _identity!.ObserveRolledBack(operationId!);
                return new ServiceResult<SaleResult> { Error = exception.Message, NoCommitConfirmed = outcome.NoCommitConfirmed };
            }
            catch (Exception exception)
            {
                _log.Error("The bill could not be saved.", exception);
                if (useIdentity) _identity!.ObserveRolledBack(operationId!);
                return new ServiceResult<SaleResult> { Error = outcome.NoCommitConfirmed
                    ? "The bill was not saved; its transaction did not commit."
                    : "The posting outcome could not be confirmed. Check history before retrying.", NoCommitConfirmed = outcome.NoCommitConfirmed };
            }
        }
        finally
        {
            // Released on every path: a thrown or refused bill must never lock the next one.
            if (useIdentity) Interlocked.Exchange(ref _billInFlight, 0);
        }
    }

    /// <summary>
    /// The exact content the identity stands for: customer, doctor, lines, rates, discounts, points
    /// and payments. The tender is deliberately absent - the change owed is a consequence of the
    /// bill, not part of who it is.
    /// </summary>
    private static string BillIdentity(SaleInput input) =>
        System.Text.Json.JsonSerializer.Serialize(new
        {
            customerId = input.CustomerId,
            doctorId = input.DoctorId,
            paymentMethod = input.PaymentMethod,
            paymentPlanIsExplicit = input.PaymentPlanIsExplicit,
            onlineWalletTag = input.OnlineWalletTag,
            onlineTransactionRef = input.OnlineTransactionRef,
            discountBasis = input.DiscountBasis,
            discountPercent = input.DiscountPercent,
            extraDiscountPaisa = input.ExtraDiscountPaisa,
            redeemPoints = input.RedeemPoints,
            useSpecialRate = input.UseSpecialRate,
            lines = (input.Lines ?? new List<SaleLineInput>()).Select(line => new
            {
                line.ProductId,
                line.BinId,
                line.Unit,
                line.Quantity,
                line.UnitPricePaisa,
                line.PricingMode,
                line.DiscountBasis,
                line.LineDiscountPercent
            }),
            payments = (input.Payments ?? new List<SalePaymentInput>()).Select(part => new
            {
                part.Method,
                part.AmountPaisa,
                // Part 3: the wallet and its transaction id are part of who this bill is. Without
                // them, fixing a duplicated id (or picking another wallet) would replay the earlier
                // attempt as "the same bill" instead of posting the corrected one - the cashier
                // would correct the number and be told the bill was already saved.
                part.Tag,
                part.TransactionRef
            })
        }, Json.WriterOptions);

    // ---------------------------- portion 3: the durable identity of one bill ----------------------------

    private static string TrimSaleIdentityNote(string? note) =>
        string.IsNullOrWhiteSpace(note) ? OperationIdentityService.OperationSaleCreate
            : note.Trim().Length <= 120 ? note.Trim() : note.Trim()[..120];

    /// <summary>
    /// The saved bill of an earlier committed request, if this identity already won. The cashier
    /// reads "already saved earlier" - never a second bill, and never a silent nothing.
    /// </summary>
    private static ServiceResult<SaleResult>? ReplayCommittedSale(OperationIdentityService.BeginOutcome identity)
    {
        if (identity.Kind != OperationIdentityBeginKind.AlreadyCommitted) return null;
        SaleResult? value = null;
        if (!string.IsNullOrWhiteSpace(identity.ResultJson))
        {
            try { value = System.Text.Json.JsonSerializer.Deserialize<SaleResult>(identity.ResultJson); }
            catch (System.Text.Json.JsonException) { value = null; }
        }
        var message = "This bill was already saved earlier; it was not charged again.";
        return ServiceResult<SaleResult>.Success(value ?? new SaleResult(), new[] { message });
    }

    /// <summary>
    /// The three states where nothing may be written: another save of the same identity is still
    /// running, the identity was interrupted and its answer is unconfirmed, or it was already
    /// resolved by the owner. Each names the next step instead of pretending success.
    /// </summary>
    private static ServiceResult<SaleResult> RefusedSale(OperationIdentityService.BeginOutcome identity) =>
        identity.Kind switch
        {
            OperationIdentityBeginKind.VerificationRequired =>
                new ServiceResult<SaleResult>
                {
                    Error = "An earlier attempt of this bill was interrupted, so it cannot be retried blindly. "
                          + "Verify the bill list first; the owner answers the startup question.",
                    NoCommitConfirmed = false
                },
            OperationIdentityBeginKind.ResolvedAlready =>
                new ServiceResult<SaleResult>
                {
                    Error = "The owner already verified this bill attempt. Make a new bill instead of repeating it.",
                    NoCommitConfirmed = false
                },
            OperationIdentityBeginKind.Conflict =>
                new ServiceResult<SaleResult>
                {
                    // Never "being saved right now": a conflict means the identity belongs to
                    // different details (or another shop/action) and will never be retried as this bill.
                    Error = identity.Error ??
                            "That identity was used for a different bill. Nothing was written; make the bill again.",
                    NoCommitConfirmed = false
                },
            _ => new ServiceResult<SaleResult>
            {
                Error = "This bill is being saved right now. Wait for the first answer before trying again.",
                NoCommitConfirmed = false
            }
        };

    /// <summary>Whether the proposed tender includes physical cash; new Card is refused before posting.</summary>
    private static bool MayMoveCash(SaleInput input)
    {
        var rows = (input.Payments ?? new List<SalePaymentInput>())
            .Where(part => part is not null && part.AmountPaisa != 0)
            .ToList();
        var route = PaymentRoutes.Normalize(input.PaymentMethod);
        if (route == PaymentRoutes.Split)
            return input.TenderedPaisa > 0
                || rows.Any(part => part.AmountPaisa > 0
                    && PaymentRoutes.Normalize(part.Method) == PaymentRoutes.Cash);
        if (input.PaymentPlanIsExplicit)
            return input.TenderedPaisa > 0
                || rows.Any(part => part.AmountPaisa > 0
                    && PaymentRoutes.Normalize(part.Method) == PaymentRoutes.Cash);

        return rows.Count == 0
            ? route == PaymentRoutes.Cash
            : rows.Any(part => part.AmountPaisa > 0
                && PaymentRoutes.Normalize(part.Method) == PaymentRoutes.Cash);
    }

    /// <summary>The owner-facing refusal when the open drawer has a live leave record.</summary>
    private string? LeftOpenDrawerWords()
    {
        try
        {
            using var connection = _db.Open();
            return LeftOpenDrawerWords(connection);
        }
        catch (Exception exception)
        {
            _log.Error("The leave record on the open drawer could not be read.", exception);
            return null; // CashShiftGuard still fails closed if the drawer cannot be confirmed.
        }
    }

    private string? LeftOpenDrawerWords(SqliteConnection connection)
    {
        var left = _db.QuerySingle<LeftOpenRow>(connection, @"
SELECT l.user_name AS userName, l.expected_paisa AS expectedPaisa
FROM shift_leave_records l
JOIN shifts s ON s.id = l.shift_id AND s.status = 'open'
WHERE l.taken_over_at IS NULL
ORDER BY l.id DESC LIMIT 1;");

        return left is null
            ? null
            : "This drawer was left open by " + left.UserName.Trim() + " (" +
              Money.Format(left.ExpectedPaisa) + " expected). Count it and take it over on the Shift " +
              "(galla) page first - then the bill can be made.";
    }

    private sealed class LeftOpenRow
    {
        public string UserName { get; set; } = string.Empty;
        public long ExpectedPaisa { get; set; }
    }

    private ServiceResult<SaleResult> Save(SqliteConnection connection, SaleInput input, User user)
    {
        var computed = Compute(connection, input, user);
        var basis = PricingAllowanceService.Basis(input.DiscountBasis ?? _settings.GetString("discount.billBasis"));
        if (basis == "retail" && input.DiscountPercent > 5 && !input.RetailDiscountConfirmed)
            throw new ValidationException("Confirm the selling-total discount above 5% before saving this bill.");
        input.RetailDiscountConfirmed = false; // Acknowledgement is consumed, never reusable for another post.

        var stamp = Clock.Now();

        // The drift in force when this bill is stamped (v0.68.0): if a time server later shows the
        // clock was wrong, TimeCorrectionService moves exactly the bills stamped under that drift.
        var timeOffsetSeconds = Calc.Round(TimeSource.Offset.TotalSeconds);

        var customer = ResolveCustomer(connection, input.CustomerId, user);
        var doctor = ResolveDoctor(connection, input.DoctorId);
        foreach (var line in computed.Lines)
        {
            line.DoctorPointsCenti = doctor is not null && line.IsPrescription
                ? DoctorPointsService.PointsCentiForNetValue(line.NetRxValuePaisa)
                : 0;
        }
        var plan = Plan(input, computed.TotalPaisa, allowIncomplete: false);

        if (plan.IsCredit && customer is null)
        {
            throw new ValidationException("Credit needs a selected customer.");
        }

        var method = plan.Method;
        var paid = plan.PaidPaisa;
        var due = plan.CreditPartPaisa;
        var loyaltyEnabled = _settings.GetBool("loyalty.enabled", false);
        var loyaltyRupeesPerPoint = Math.Max(1, _settings.GetInt("loyalty.rupeesPerPoint", 100));
        // D-57: points belong to the selected buyer and are earned only on money actually received.
        // Prescription Doctor is a separate attribution and never becomes the points account.
        var loyaltyPointsEarned = customer is not null && loyaltyEnabled
            ? CustomerLedgerService.PointsFor(paid, loyaltyRupeesPerPoint)
            : 0;
        var cashShiftId = plan.CashPartPaisa > 0
            ? CashShiftGuard.RequireOpenShift(_db, connection, "cash bill", plan.CashPartPaisa)
            : (int?)null;
        // A non-cash bill remains usable with the drawer closed, but when a shift is open its
        // provenance belongs to that shift too. This is what lets the approved void matrix distinguish
        // same-shift from old-shift without pretending an online payment was physical cash; legacy Card rows are likewise non-cash.
        var saleShiftId = cashShiftId ?? CashShiftGuard.CurrentOpenShiftId(_db, connection);
        if (plan.CashPartPaisa > 0 && input.TenderedPaisa > 0 && input.TenderedPaisa < plan.CashPartPaisa)
        {
            throw new ValidationException(
                $"Cash received ({Money.Format(input.TenderedPaisa)}) is less than the cash part " +
                $"of the bill ({Money.Format(plan.CashPartPaisa)}).");
        }

        var change = plan.ChangePaisa(input.TenderedPaisa, input.PaymentPlanIsExplicit || string.Equals(input.PaymentMethod, PaymentRoutes.Split, StringComparison.OrdinalIgnoreCase));
        var status = plan.Status;

        if (due > 0 && customer is not null)
        {
            EnforceCreditLimit(customer, due);
        }

        var code = _numbering.Take(connection, "sale");

        _db.Execute(connection, @"
INSERT INTO sales(code, date, customer_id, doctor_id, user_id, subtotal_paisa, discount_paisa,
                  tax_paisa, round_off_paisa, total_paisa, paid_paisa, due_paisa, status,
                  payment_method, notes, created_at, change_paisa, time_offset_seconds, discount_basis,
                  pre_extra_total_paisa, extra_discount_paisa, shift_id,
                  loyalty_tracking_version, loyalty_points_earned, loyalty_points_reversed, loyalty_rupees_per_point)
VALUES(@code, @date, @customerId, @doctorId, @userId, @subtotal, @discount,
       @tax, @roundOff, @total, @paid, @due, @status,
       @method, @notes, @createdAt, @change, @timeOffset, @basis, @preExtra, @extra, @cashShiftId,
       1, @loyaltyPointsEarned, 0, @loyaltyRupeesPerPoint);",
            new
            {
                code,
                date = stamp,
                customerId = input.CustomerId is > 0 ? input.CustomerId.Value : (int?)null,
                doctorId = doctor?.Id,
                userId = user.Id,
                subtotal = computed.SubtotalPaisa,
                discount = computed.DiscountPaisa,
                tax = computed.TaxPaisa,
                roundOff = computed.RoundPaisa,
                preExtra = computed.PreExtraTotalPaisa,
                extra = computed.ExtraDiscountPaisa,
                total = computed.TotalPaisa,
                paid,
                due,
                status,
                method,
                notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim(),
                createdAt = stamp,
                change,
                timeOffset = timeOffsetSeconds,
                basis,
                cashShiftId = saleShiftId,
                loyaltyPointsEarned,
                loyaltyRupeesPerPoint
            });

        var saleId = (int)_db.NextId(connection);

        // The owner's own bill questions (Portion 18): validated and stored in the same
        // transaction as the bill, so a missing required answer refuses the whole post.
        var billFields = new CustomFieldService(_db, _audit, _permissions, _log);
        var billAnswers = billFields.SaveNewRecordValuesInTransaction(
            connection, user, CustomFieldEntity.Sale, saleId, input.CustomAnswers);
        if (!billAnswers.Ok) throw new ValidationException(billAnswers.Error ?? "The bill's extra answers could not be saved.");

        var saleItemIds = new List<int>();

        // Points spent are written as a NEGATIVE `loyalty` row (Spec 13.6.1: 5 points = -500 paisa),
        // not as money received: the drawer never held that rupee, and the receipt prints it as
        // "Points used". It is inserted before the paid rows so the paper reads in the order the
        // customer paid: points first, then cash.
        if (computed.RedeemPoints > 0 && customer is not null)
        {
            _db.Execute(connection, @"
INSERT INTO payments(date, method, amount_paisa, sale_id, customer_id, user_id, note)
VALUES(@at, 'loyalty', @amount, @saleId, @customerId, @userId, @note);",
                new
                {
                    at = stamp,
                    amount = -computed.RedeemPaisa,
                    saleId,
                    customerId = customer.Id,
                    userId = user.Id,
                    note = $"{computed.RedeemPoints} point(s) used on {code}"
                });

            _db.Execute(connection,
                "UPDATE customers SET loyalty_points = MAX(0, loyalty_points - @points) WHERE id = @id;",
                new { points = computed.RedeemPoints, id = customer.Id });

            _audit.Record(connection, user, "POS", "points_redeemed", "sales", saleId.ToString(),
                oldValue: customer.LoyaltyPoints.ToString(),
                newValue: (customer.LoyaltyPoints - computed.RedeemPoints).ToString(),
                details: computed.RedeemPoints + " point(s) = " + Money.Format(computed.RedeemPaisa));
        }

        foreach (var line in computed.Lines)
        {
            _db.Execute(connection, @"
INSERT INTO sale_items(sale_id, product_id, batch_id, bin_id, name_snapshot, qty_base, unit_sold, qty_entered,
                       unit_price_paisa, discount_paisa, line_total_paisa, cost_paisa_at_sale,
                       pricing_mode, discount_basis, discount_percent, is_prescription_at_sale,
                       tax_paisa_at_sale, net_rx_value_paisa, doctor_points_centi)
VALUES(@saleId, @productId, @batchId, @binId, @name, @qtyBase, @unitSold, @qtyEntered,
       @unitPrice, @discount, @lineTotal, @costUnit, @pricingMode, @discountBasis, @discountPercent,
       @isPrescription, @taxAtSale, @netRxValue, @doctorPointsCenti);",
                new
                {
                    saleId,
                    productId = line.ProductId,
                    batchId = line.BatchId,
                    binId = line.BinId,
                    name = line.Name,
                    qtyBase = line.QtyBase,
                    unitSold = line.UnitSold,
                    qtyEntered = line.QtyEntered,
                    unitPrice = line.UnitPricePaisa,
                    discount = line.DiscountPaisa,
                    lineTotal = line.LineTotalPaisa,
                    costUnit = line.CostUnitPaisa,
                    pricingMode = line.PricingMode,
                    discountBasis = line.DiscountBasis,
                    discountPercent = (double)line.AppliedDiscountPercent,
                    isPrescription = line.IsPrescription ? 1 : 0,
                    taxAtSale = line.TaxPaisaAtSale,
                    netRxValue = line.IsPrescription ? line.NetRxValuePaisa : 0,
                    doctorPointsCenti = line.DoctorPointsCenti
                });

            saleItemIds.Add((int)_db.NextId(connection));

            if (line.BatchId is not int batchId)
            {
                // New D-93 sales are fully allocated to real, unexpired batches. A null batch was
                // the old negative-stock fallback; accepting it now would bypass the stock policy.
                throw new ValidationException(
                    line.Name + " has no sellable batch allocation. The bill was not saved; receive or count stock first.");
            }

            var allocation = new LocationAllocation
            {
                ProductId = line.ProductId, BatchId = batchId, QtyBase = line.QtyBase,
                BinId = line.BinId, Direction = "out", AllocationSource = line.AllocationSource,
                DocumentType = "sale", BaseUnit = line.BaseUnit
            };
            _locations.CaptureOutgoing(connection, allocation);
            _locations.WriteOutgoingLocation(connection, allocation);
            StockPolicy.Decrease(_db, connection, line.ProductId, batchId, line.QtyBase,
                line.Name, line.BaseUnit, "sell");

            _db.Execute(connection, @"
INSERT INTO stock_movements(product_id, batch_id, type, qty_base, note, user_id, created_at)
VALUES(@productId, @batchId, 'sale', @qty, @note, @userId, @at);",
                new
                {
                    productId = line.ProductId,
                    batchId = line.BatchId,
                    qty = -line.QtyBase,
                    note = $"Sale {code}",
                    userId = user.Id,
                    at = stamp
                });
            _locations.Record(connection, allocation, user, saleId, saleItemIds[^1], code, stamp);
        }

        // A prescription Doctor receives points only from Product Master-marked lines. This separate
        // ledger never changes the buyer's customer-loyalty account (which was handled above).
        if (doctor is not null)
            DoctorPointsService.AccrueSale(_db, _audit, connection, saleId, doctor.Id, user, stamp);

        foreach (var part in plan.Received)
        {
            // An online part is written through the ONE door (owner, point 5): the book gets the
            // line and `payments` gets its mirror inside this same transaction, so a bill can never
            // exist with an online payment that the online balance does not know about.
            if (part.Method == "online")
            {
                var written = _online.Write(connection, user, new OnlineLedgerService.Line
                {
                    Tag = part.Tag ?? string.Empty,
                    Direction = "in",
                    AmountPaisa = part.AmountPaisa,
                    Cause = "sale",
                    SaleId = saleId,
                    CustomerId = input.CustomerId is > 0 ? input.CustomerId.Value : (int?)null,
                    ShiftId = saleShiftId,
                    Date = stamp,
                    Note = $"Sale {code}",
                    TransactionRef = part.TransactionRef
                });

                if (!written.Ok)
                {
                    // Refusing here rolls the whole bill back inside the caller's transaction - the
                    // alternative is a saved bill whose online half was never recorded.
                    throw new ValidationException("The online part of the bill could not be recorded. " + written.Error);
                }

                continue;
            }

            _db.Execute(connection, @"
INSERT INTO payments(date, method, amount_paisa, sale_id, customer_id, user_id, note, shift_id)
VALUES(@at, @method, @amount, @saleId, @customerId, @userId, @note, @shiftId);",
                new
                {
                    at = stamp,
                    method = part.Method,
                    amount = part.AmountPaisa,
                    saleId,
                    customerId = input.CustomerId is > 0 ? input.CustomerId.Value : (int?)null,
                    userId = user.Id,
                    note = $"Sale {code}",
                    shiftId = part.Method == "cash" ? cashShiftId : null
                });
        }

        if (due > 0 && customer is not null)
        {
            _db.Execute(connection,
                "UPDATE customers SET balance_paisa = balance_paisa + @amount WHERE id = @id;",
                new { amount = due, id = customer.Id });
        }

        // Loyalty is OFF by default (Q-06). The buyer earns from the received payment, never the
        // unpaid credit portion. The prescription Doctor is not the buyer's loyalty account.
        if (customer is not null && loyaltyEnabled)
        {
            CustomerLedgerService.AwardPoints(_db, connection, _settings, user, customer.Id,
                loyaltyPointsEarned, _audit);
        }

        _audit.Record(connection, user, "POS", "sale_create", "sales", saleId.ToString(),
            newValue: $"{{\"code\":\"{code}\",\"total\":{computed.TotalPaisa},\"discount\":{computed.DiscountPaisa},\"round\":{computed.RoundPaisa},\"method\":\"{method}\"}}");

        if (computed.ExtraDiscountPaisa > 0)
            _audit.Record(connection, user, "POS", "sale_extra_discount", "sales", saleId.ToString(),
                newValue: System.Text.Json.JsonSerializer.Serialize(new
                {
                    preExtraTotalPaisa = computed.PreExtraTotalPaisa,
                    extraDiscountPaisa = computed.ExtraDiscountPaisa,
                    finalTotalPaisa = computed.TotalPaisa,
                    returnPolicy = "original-item-value-then-remaining-bill-cap"
                }));

        var savedBill = new SaleResult
        {
            SaleId = saleId,
            Code = code,
            SubtotalPaisa = computed.SubtotalPaisa,
            DiscountPaisa = computed.DiscountPaisa,
            TaxPaisa = computed.TaxPaisa,
            RoundPaisa = computed.RoundPaisa,
            PreExtraTotalPaisa = computed.PreExtraTotalPaisa,
            ExtraDiscountPaisa = computed.ExtraDiscountPaisa,
            TotalPaisa = computed.TotalPaisa,
            PaidPaisa = paid,
            // Report the committed payment plan, never a later quote of an already-cleared cart.
            // An explicit staged split treats TenderedPaisa as physical cash even when Online or
            // Credit covers the bill and the whole tender is returned as change. Legacy direct
            // Online/Credit input does not use that field as cash.
            CashReceivedPaisa = plan.CashPartPaisa > 0 || input.PaymentPlanIsExplicit
                || string.Equals(input.PaymentMethod, PaymentRoutes.Split, StringComparison.OrdinalIgnoreCase) && input.TenderedPaisa > 0
                ? Math.Max(input.TenderedPaisa, plan.CashPartPaisa) : 0,
            CashReceivedAssumed = plan.CashPartPaisa > 0 && input.TenderedPaisa <= 0,
            DuePaisa = due,
            ChangePaisa = change,
            SaleItemIds = saleItemIds,
            Warnings = computed.Warnings
        };

        var saved = ServiceResult<SaleResult>.Success(savedBill, computed.Warnings.ToArray());

        if (_pendingSaleOperationId is not null && _identity is not null)
        {
            // Same transaction as the bill rows: either the bill and its identity both commit, or
            // neither does. A replay can then hand THIS bill number back to the cashier.
            _identity.Complete(connection, _pendingSaleOperationId,
                System.Text.Json.JsonSerializer.Serialize(savedBill, Json.WriterOptions));
        }

        return saved;
    }

    /// <summary>The single calculation used by quote and save (Spec 11.4, 12.2).</summary>
    private ComputedSale Compute(SqliteConnection connection, SaleInput input, User user)
    {
        if (input.Lines.Count == 0)
        {
            throw new ValidationException("The cart is empty.");
        }

        var pricing = new PricingAllowanceService(_db, _audit, _log).Read(connection, user);
        var defaultBasis = PricingAllowanceService.Basis(_settings.GetString("discount.billBasis"));
        var billBasis = PricingAllowanceService.Basis(input.DiscountBasis ?? defaultBasis);
        if (billBasis != defaultBasis && !pricing.OverrideBasis)
            throw new ValidationException("You are not allowed to change the discount basis for a bill.");
        if (!_settings.GetBool("discount.enabled")
            && (input.DiscountPercent > 0 || input.Lines.Any(item => item.LineDiscountPercent > 0)))
            throw new ValidationException("Discounts are switched off in Settings.");
        PricingAllowanceService.CheckDiscount(pricing, billBasis, input.DiscountPercent);

        if (input.ExtraDiscountPaisa < 0)
            throw new ValidationException("Extra Discount can only reduce a bill; enter zero or a positive amount.");
        if (input.ExtraDiscountPaisa > 0 && (!pricing.ExtraDiscount || input.ExtraDiscountPaisa > pricing.ExtraLimitPaisa))
            throw new ValidationException($"Your Extra Discount limit is {Money.Format(pricing.ExtraDiscount ? pricing.ExtraLimitPaisa : 0)} per bill. Ask the owner to configure your allowance.");

        var customer = ResolveCustomer(connection, input.CustomerId, user);
        var warnings = new List<string>();
        var lines = new List<SaleDraftLine>();

        // A cart can name the same medicine on several lines. Reserve each FEFO allocation for the
        // next line; otherwise two individually-valid lines can collectively oversell one batch.
        var reservedByBatch = new Dictionary<int, double>();
        var requestedByProduct = new Dictionary<int, double>();
        var locationPlanner = new LocationStockService(_db);

        for (var inputIndex = 0; inputIndex < input.Lines.Count; inputIndex++)
        {
            var lineInput = input.Lines[inputIndex];
            var mode = lineInput.PricingMode;
            if (mode == "normal" && lineInput.UnitPricePaisa > 0) mode = "manual"; // old drafts
            if (mode is not ("normal" or "manual" or "discount"))
                throw new ValidationException("Choose normal, manual rate or line discount.");
            if (lineInput.UnitPricePaisa < 0 || (mode == "manual" && lineInput.UnitPricePaisa <= 0))
                throw new ValidationException("A manual rate must be greater than zero.");
            if (mode != "discount" && lineInput.LineDiscountPercent != 0)
                throw new ValidationException("Reset the line discount before changing the pricing mode.");
            if (mode == "discount" && lineInput.UnitPricePaisa != 0)
                throw new ValidationException("A manual rate and a line discount cannot be combined.");
            if (mode == "discount" && (lineInput.DiscountBasis == "profit" ? !pricing.ProfitDiscount : !pricing.RetailDiscount))
                throw new ValidationException("You are not allowed to give this type of item discount.");
            var lineBasis = mode == "discount" ? PricingAllowanceService.Basis(lineInput.DiscountBasis) : billBasis;
            var linePercent = mode == "discount" ? lineInput.LineDiscountPercent : mode == "manual" ? 0 : input.DiscountPercent;
            PricingAllowanceService.CheckDiscount(pricing, lineBasis, linePercent);
            if (!double.IsFinite(lineInput.Quantity) || lineInput.Quantity <= 0)
            {
                throw new ValidationException("Every line needs a real quantity greater than zero.");
            }

            var product = _db.QuerySingle<ProductRow>(connection, @"
SELECT id, name, base_unit, box_strips, strip_tablets, retail_paisa, vip_paisa, doctor_paisa, is_prescription
FROM products WHERE id = @id AND active = 1;",
                new { id = lineInput.ProductId })
                ?? throw new ValidationException("A product in the cart no longer exists.");

            var requestedUnit = (lineInput.Unit ?? "base").Trim().ToLowerInvariant();
            // Older callers sometimes sent the actual base-unit label instead of the "base" token.
            // The screens now say "unit" for one loose single; both spellings mean the base token,
            // but never treat a different strength unit (ml) as stock.
            var unit = requestedUnit.Equals(product.BaseUnit, StringComparison.OrdinalIgnoreCase)
                || requestedUnit == "unit"
                ? "base"
                : requestedUnit;
            if (unit is not ("base" or "strip" or "box"))
            {
                throw new ValidationException(
                    $"{product.Name}: choose box, strip or {product.BaseUnit}. Strength such as ml describes the variant and is not a selling unit.");
            }
            // double, never int: the schema stores quantities as REAL and an int here made
            // Math.Round(long) ambiguous (CS0121) on the first Windows build.
            var unitsPerSelected = Product.QuantityPerSelectedUnit(unit, product.BoxStrips, product.StripTablets);

            var qtyBase = Calc.ToBase(lineInput.Quantity, unitsPerSelected);
            if (!double.IsFinite(qtyBase) || qtyBase <= 0)
            {
                throw new ValidationException("Every line needs a real quantity greater than zero.");
            }
            if (UnitPolicy.RequiresWhole(_db, connection, product.BaseUnit) && !Qty.IsWhole(qtyBase))
            {
                throw new ValidationException(
                    $"{product.Name}: {product.BaseUnit} is stocked and sold as whole {product.BaseUnit} units; ml is strength, not a stock division.");
            }

            // Special rates are opt-in guidance, never a silent customer-category default. An
            // explicit discount uses the retail-plus-discount path instead of stacking both rules.
            var tierPrice = mode == "normal" && input.UseSpecialRate && input.DiscountPercent == 0
                ? customer?.Category?.ToLowerInvariant() switch
                {
                    "vip" => product.VipPaisa > 0 ? product.VipPaisa : product.RetailPaisa,
                    "doctor" => product.DoctorPaisa > 0 ? product.DoctorPaisa : product.RetailPaisa,
                    _ => product.RetailPaisa
                }
                : product.RetailPaisa;

            if (tierPrice <= 0 && lineInput.UnitPricePaisa <= 0)
            {
                throw new ValidationException($"{product.Name}: no retail rate is set. Ask a person granted rate-edit permission to enter a selling rate.");
            }

            var referencePrice = Calc.Round(product.RetailPaisa * unitsPerSelected);
            if (mode == "manual")
            {
                if (!pricing.EditRate) throw new ValidationException("You are not allowed to edit selling rates.");
                // With no catalog reference, there is no percentage reduction to measure;
                // the owner's explicit rate-edit grant and the actual batch cost floor still apply.
                var maximumReduction = (long)decimal.Floor(referencePrice * pricing.ManualReductionPercent / 100m);
                var minimumRate = Math.Max(1, referencePrice - maximumReduction);
                if (lineInput.UnitPricePaisa < minimumRate)
                    throw new ValidationException($"{product.Name}: maximum reduction {Money.Format(maximumReduction)}; minimum permitted rate {Money.Format(minimumRate)} (purchase-cost check also applies).");
            }

            var pricePerSelected = lineInput.UnitPricePaisa > 0
                ? lineInput.UnitPricePaisa
                : Calc.Round(tierPrice * unitsPerSelected);

            var gross = Calc.Round(pricePerSelected * lineInput.Quantity);

            var previousForProduct = requestedByProduct.TryGetValue(product.Id, out var previous)
                ? previous
                : 0d;
            var totalForProduct = previousForProduct + qtyBase;
            requestedByProduct[product.Id] = totalForProduct;

            var productStock = _db.QuerySingle<double>(connection, @"
SELECT COALESCE(SUM(qty_base), 0) FROM batches
WHERE product_id = @productId AND active = 1;", new { productId = product.Id });

            if (totalForProduct - productStock > PlanningTolerance(totalForProduct))
            {
                var leftForLine = Math.Max(0, productStock - previousForProduct);
                // A positive book total can still sit beside a historical minus batch (5 - 3 = 2).
                // Diagnose the actual rows, not just the sign of their sum, so the owner is shown
                // the physical-count reconciliation path that applies to this fixture.
                var hasLegacyMinus = Convert.ToInt64(_db.Scalar(connection, @"
SELECT EXISTS(SELECT 1 FROM batches
WHERE product_id = @productId AND active = 1 AND qty_base < 0);",
                    new { productId = product.Id }) ?? 0L) > 0;
                var repair = hasLegacyMinus
                    ? " Reconcile the historical minus with a physical stock-take before selling."
                    : " Reduce the cart quantity or receive stock first.";
                throw new ValidationException(
                    $"{product.Name}: only {Qty.Format(leftForLine)} {product.BaseUnit} remains for this line; " +
                    $"{Qty.Format(qtyBase)} was requested ({Qty.Format(totalForProduct)} across the cart, " +
                    $"book total {Qty.Format(productStock)}). New sales cannot take stock below zero." + repair);
            }

            var batches = _db.Query<BatchRow>(connection, @"
SELECT id, batch_no, qty_base, cost_paisa
FROM batches
WHERE product_id = @productId AND active = 1 AND qty_base > 0
  AND (expiry_date IS NULL OR expiry_date = '' OR date(expiry_date) >= date('now','localtime'))
ORDER BY CASE WHEN expiry_date IS NULL OR expiry_date = '' THEN 1 ELSE 0 END, expiry_date, id;",
                new { productId = product.Id });

            if (lineInput.BinId is int requestedBin)
            {
                batches = batches.Where(batch => BatchHasLocationChoice(connection, batch.Id, requestedBin)).ToList();
                if (batches.Count == 0)
                    throw new ValidationException(product.Name + ": the selected " +
                        (requestedBin == 0 ? "Unassigned place" : "bin") +
                        " does not hold any sellable batch for this product. Choose another place; nothing was allocated.");
            }

            var available = batches.Sum(batch => Math.Max(0,
                batch.QtyBase - (reservedByBatch.TryGetValue(batch.Id, out var reservedForTotal) ? reservedForTotal : 0d)));
            var remaining = qtyBase;
            var allocated = 0.0;
            var lineDrafts = new List<SaleDraftLine>();

            foreach (var batch in batches)
            {
                if (remaining <= 0)
                {
                    break;
                }

                var alreadyReserved = reservedByBatch.TryGetValue(batch.Id, out var reservedForLine)
                    ? reservedForLine
                    : 0d;
                var batchAvailable = Math.Max(0, batch.QtyBase - alreadyReserved);
                if (batchAvailable <= 0)
                {
                    continue;
                }

                var take = Math.Min(batchAvailable, remaining);

                var draft = new SaleDraftLine
                {
                    ProductId = product.Id,
                    InputIndex = inputIndex,
                    PricingMode = mode,
                    DiscountBasis = lineBasis,
                    AppliedDiscountPercent = linePercent,
                    IsPrescription = product.IsPrescription,
                    Name = product.Name,
                    BatchId = batch.Id,
                    BatchNo = batch.BatchNo,
                    UnitSold = unit,
                    BaseUnit = product.BaseUnit,
                    QtyEntered = lineInput.Quantity * (take / qtyBase),
                    QtyBase = take,
                    UnitPricePaisa = Calc.Round((double)pricePerSelected / unitsPerSelected),
                    CostUnitPaisa = batch.CostPaisa,
                    GrossPaisa = 0
                };
                var allocation = locationPlanner.PlanOutgoing(connection, product.Id, batch.Id, take,
                    lineInput.BinId, "sale");
                draft.BinId = allocation.BinId;
                draft.AllocationSource = allocation.AllocationSource;
                lineDrafts.Add(draft);

                reservedByBatch[batch.Id] = alreadyReserved + take;
                remaining -= take;
                allocated += take;
            }

            if (remaining > PlanningTolerance(qtyBase) || lineDrafts.Count == 0)
            {
                throw new ValidationException(
                    $"{product.Name}: only {Qty.Format(available)} {product.BaseUnit} of unexpired stock " +
                    $"remains after earlier cart lines; {Qty.Format(qtyBase)} was requested on this line " +
                    $"({Qty.Format(totalForProduct)} across the cart). New sales cannot take stock below zero. " +
                    "Reduce the cart quantity or receive sellable stock first.");
            }

            // Split the line's money over its batch allocations; the last one absorbs rounding.
            var given = 0L;
            for (var index = 0; index < lineDrafts.Count; index++)
            {
                var draft = lineDrafts[index];
                var share = index == lineDrafts.Count - 1
                    ? gross - given
                    : Calc.Round(gross * (draft.QtyBase / allocated));

                draft.GrossPaisa = share;
                given += share;
            }

            lines.AddRange(lineDrafts);
        }

        // Phase 2 supersedes PRICE-01: per-line basis and explicit exclusion, real FEFO cost.
        const bool blockBelowCost = true; // Owner included; legacy switch can no longer bypass it.
        foreach (var line in lines)
        {
            if (line.GrossPaisa < line.LineCostPaisa)
                throw new ValidationException($"{line.Name}: the selling rate is below purchase cost. No role may sell below cost.");
            var discountBase = line.DiscountBasis == "profit"
                ? Math.Max(0, line.GrossPaisa - line.LineCostPaisa) : line.GrossPaisa;
            var discount = Calc.RoundMoney(discountBase * line.AppliedDiscountPercent / 100m);
            if (line.GrossPaisa - discount < line.LineCostPaisa)
                throw new ValidationException($"{line.Name}: this discount would sell below purchase cost. Reduce the discount.");
            line.DiscountPaisa = discount;
            line.LineTotalPaisa = line.GrossPaisa - discount;
        }

        var subtotal = lines.Sum(line => line.GrossPaisa);
        var discountTotal = lines.Sum(line => line.DiscountPaisa);
        var costTotal = lines.Sum(line => line.LineCostPaisa);
        var netBeforeExtras = subtotal - discountTotal;

        var taxPaisa = _settings.GetBool("tax.enabled")
            ? Calc.RoundMoney(netBeforeExtras * _settings.GetInt("tax.percent", 0) / 100m)
            : 0L;
        var taxShares = AllocateLineAdjustment(lines, taxPaisa,
            line => Math.Max(0, line.GrossPaisa - line.DiscountPaisa));
        for (var index = 0; index < lines.Count; index++)
            lines[index].TaxPaisaAtSale = taxShares[index];

        var roundTo = Math.Max(0, _settings.GetInt("bill.roundTo", 10));
        var roundMode = _settings.GetString("bill.roundMode");
        var preRound = netBeforeExtras + taxPaisa;

        var totalPaisa = string.Equals(roundMode, "none", StringComparison.OrdinalIgnoreCase) || roundTo == 0
            ? preRound
            : Money.RoundDownWithCostGuard(preRound, costTotal, roundTo);

        var roundPaisa = totalPaisa - preRound;

        // Loyalty points spent at the counter (F-40, Spec 13.6.1): 1 point = Rs 1 off the bill. It is
        // applied BEFORE the lines are spread, so the printed lines still add up to the printed total
        // (Spec 11.4) and no report can show a rupee that the customer never paid.
        (int Points, long Paisa) redeem = customer is not null && _settings.GetBool("loyalty.enabled", false)
            ? Loyalty.Redeem(input.RedeemPoints, customer.LoyaltyPoints, totalPaisa, costTotal, blockBelowCost)
            : (0, 0L);

        if (redeem.Points > 0 && input.RedeemPoints > redeem.Points)
        {
            warnings.Add(
                $"Only {redeem.Points} point(s) could be used ({Money.Format(redeem.Paisa)}); " +
                $"the customer asked for {input.RedeemPoints}.");
        }

        totalPaisa -= redeem.Paisa;

        // Spread tax, round-off and the points rebate over the lines so their sum is the total.
        Spread(lines, taxPaisa + roundPaisa - redeem.Paisa, totalPaisa);
        // Redistribution can put a near-cost allocation below cost despite a safe overall total.
        foreach (var line in lines.Where(item => item.LineTotalPaisa < item.LineCostPaisa))
        {
            var needed = line.LineCostPaisa - line.LineTotalPaisa;
            foreach (var donor in lines.Where(item => item.LineTotalPaisa > item.LineCostPaisa))
            {
                var transfer = Math.Min(needed, donor.LineTotalPaisa - donor.LineCostPaisa);
                donor.LineTotalPaisa -= transfer;
                line.LineTotalPaisa += transfer;
                needed -= transfer;
                if (needed == 0) break;
            }
            if (needed > 0) throw new ValidationException("This bill would fall below purchase cost.");
        }

        // Strictly AFTER rounding/points and line cost checks. Never Spread Extra Discount:
        // product rates, quantities and all previous line/bill discounts stay byte-for-byte equal.
        var preExtraTotal = totalPaisa;
        if (input.ExtraDiscountPaisa > Math.Max(0, preExtraTotal - costTotal))
            throw new ValidationException("Extra Discount would take this bill below actual purchase cost. Reduce it; no role can bypass this safeguard.");
        totalPaisa = preExtraTotal - input.ExtraDiscountPaisa;

        // The line total is stored AFTER its ordinary discount. Add that discount back to recover
        // the line price, then apply the owner's NetRxValue formula literally: price - discount -
        // allocated tax. The separate bill Extra Discount is allocated proportionally for points
        // only; it never rewrites the historical sale-item amount (D-108).
        var extraShares = AllocateLineAdjustment(lines, input.ExtraDiscountPaisa,
            line => Math.Max(0, line.LineTotalPaisa));
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            if (!line.IsPrescription)
            {
                line.NetRxValuePaisa = 0;
                continue;
            }

            var lineTotalPrice = checked(line.LineTotalPaisa + line.DiscountPaisa);
            var netRxValue = lineTotalPrice - line.DiscountPaisa
                - line.TaxPaisaAtSale - extraShares[index];
            line.NetRxValuePaisa = Math.Max(0, netRxValue);
        }

        return new ComputedSale
        {
            Lines = lines,
            SubtotalPaisa = subtotal,
            DiscountPaisa = discountTotal,
            TaxPaisa = taxPaisa,
            RoundPaisa = roundPaisa,
            PreExtraTotalPaisa = preExtraTotal,
            ExtraDiscountPaisa = input.ExtraDiscountPaisa,
            TotalPaisa = totalPaisa,
            RedeemPoints = redeem.Points,
            RedeemPaisa = redeem.Paisa,
            Warnings = warnings
        };
    }

    private static void Spread(List<SaleDraftLine> lines, long adjustment, long expectedTotal)
    {
        if (lines.Count == 0)
        {
            return;
        }

        if (adjustment != 0)
        {
            var baseSum = lines.Sum(line => line.LineTotalPaisa);
            var given = 0L;

            for (var index = 0; index < lines.Count; index++)
            {
                var line = lines[index];
                var share = index == lines.Count - 1
                    ? adjustment - given
                    : Calc.Round(adjustment * (baseSum == 0 ? 1.0 / lines.Count : (double)line.LineTotalPaisa / baseSum));

                line.LineTotalPaisa += share;
                given += share;
            }
        }

        // Before the separate sale-level Extra Discount, this total must equal the sum of lines.
        var difference = expectedTotal - lines.Sum(line => line.LineTotalPaisa);
        if (difference != 0)
        {
            lines[^1].LineTotalPaisa += difference;
        }
    }

    /// <summary>Deterministic non-negative paisa shares whose sum is exactly the bill adjustment.</summary>
    private static long[] AllocateLineAdjustment(List<SaleDraftLine> lines, long amount,
        Func<SaleDraftLine, long> weightSelector)
    {
        var shares = new long[lines.Count];
        if (amount == 0 || lines.Count == 0) return shares;
        if (amount < 0) throw new ValidationException("A line adjustment cannot be negative.");

        var weights = lines.Select(line => Math.Max(0, weightSelector(line))).ToArray();
        var weightTotal = weights.Sum(weight => (decimal)weight);
        if (weightTotal <= 0)
        {
            var equal = amount / lines.Count;
            var remainder = amount % lines.Count;
            for (var index = 0; index < lines.Count; index++)
                shares[index] = equal + (index < remainder ? 1 : 0);
            return shares;
        }

        var fractions = new decimal[lines.Count];
        long assigned = 0;
        for (var index = 0; index < lines.Count; index++)
        {
            var exact = (decimal)amount * ((decimal)weights[index] / weightTotal);
            shares[index] = decimal.ToInt64(decimal.Floor(exact));
            fractions[index] = exact - shares[index];
            assigned += shares[index];
        }

        var left = amount - assigned;
        foreach (var index in Enumerable.Range(0, lines.Count)
                     .OrderByDescending(index => fractions[index]).ThenBy(index => index).Take((int)left))
            shares[index]++;
        return shares;
    }

    private Customer? ResolveCustomer(SqliteConnection connection, int? customerId, User user)
    {
        if (customerId is not > 0)
        {
            return null;
        }

        var customer = _db.QuerySingle<Customer>(connection, @"
SELECT id, name, phone, category, credit_limit_paisa, balance_paisa, loyalty_points, active,
       IFNULL(is_owner, 0) AS isOwner
FROM customers WHERE id = @id AND active = 1;",
            new { id = customerId.Value })
            ?? throw new ValidationException("The selected customer no longer exists.");

        // The marked account is only selectable through the owner's explicit route. The actor here
        // is the current reader resolved inside the quote/post transaction, not a UI-supplied role.
        if (customer.IsOwner && !user.IsOwner)
            throw new ValidationException("Only the owner can place a sale on the owner's khata.");

        // The owner is a customer for the ordinary khata arithmetic, but the separate owner mark
        // must never become a VIP/Doctor selling tier. Treat even a stale category value as normal.
        if (customer.IsOwner) customer.Category = "normal";
        return customer;
    }

    /// <summary>
    /// The doctor on this bill (F-44). A bill may name one, but only a real doctor: a typo that
    /// pointed a prescription at a normal customer would quietly change what the doctor report says.
    /// </summary>
    private Customer? ResolveDoctor(SqliteConnection connection, int? doctorId)
    {
        if (doctorId is not > 0)
        {
            return null;
        }

        return _db.QuerySingle<Customer>(connection, @"
SELECT id, name, phone, category, credit_limit_paisa, balance_paisa, loyalty_points, active
FROM customers
WHERE id = @id AND active = 1 AND IFNULL(is_owner, 0) = 0
  AND LOWER(IFNULL(category, '')) = 'doctor';",
            new { id = doctorId.Value })
            ?? throw new ValidationException(
                "The selected doctor is not on the doctor list any more. Pick him again, or clear the doctor.");
    }

    /// <summary>
    /// Customer limits are a hard ceiling on unpaid credit for every role. Cash and online
    /// amounts are already excluded from <paramref name="newCredit"/> by Plan; zero is a hard zero,
    /// and no setting or role can turn an over-limit credit part into a saved bill.
    /// </summary>
    private static void EnforceCreditLimit(Customer customer, long newCredit)
    {
        var limit = Math.Max(0, customer.CreditLimitPaisa);
        var after = (decimal)customer.BalancePaisa + newCredit;
        if (after > limit)
        {
            var afterLabel = after is >= long.MinValue and <= long.MaxValue
                ? Money.Format(decimal.ToInt64(after))
                : "above the supported amount";
            throw new ValidationException(
                $"{customer.Name}: credit limit {Money.Format(limit)} would be crossed " +
                $"(old {Money.Format(customer.BalancePaisa)} + this credit {Money.Format(newCredit)} = {afterLabel}). " +
                "Reduce the credit part or collect more now; no role can bypass this limit.");
        }
    }

    /// <summary>
    /// Works out who paid what through the shared C1 contract. A split never invents a cash
    /// remainder: cash comes only from an explicit cash part or an explicitly tendered amount.
    /// Quote may show an uncovered balance; Save requires the exact final bill total.
    /// </summary>
    private static bool ContainsCardTender(SaleInput input) =>
        TenderPolicy.IsCard(input.PaymentMethod)
        || (input.Payments?.Any(part => part is not null && TenderPolicy.IsCard(part.Method)) ?? false);

    private static PaymentPlan Plan(SaleInput input, long totalPaisa, bool allowIncomplete)
    {
        TenderPolicy.RequireNoCard(input.PaymentMethod);
        if (input.Payments?.Any(part => part is not null && TenderPolicy.IsCard(part.Method)) == true)
            throw new ValidationException(TenderPolicy.CardRemovedMessage);
        if (input.TenderedPaisa < 0)
            throw new ValidationException("Cash received cannot be negative.");

        var route = PaymentRoutes.Normalize(input.PaymentMethod);
        if (route is null)
        {
            var shown = string.IsNullOrWhiteSpace(input.PaymentMethod) ? "<blank>" : input.PaymentMethod.Trim();
            throw new ValidationException("Unknown payment route '" + shown +
                "'. Choose cash, online, credit, or split; no cash fallback is allowed.");
        }
        if (input.PaymentPlanIsExplicit && route != PaymentRoutes.Split)
            throw new ValidationException("An explicit staged payment plan must use the split method.");

        if (input.Payments?.Any(part => part is null) == true)
            throw new ValidationException("A split payment part is missing; enter cash, online, or credit explicitly.");
        var rows = (input.Payments ?? new List<SalePaymentInput>())
            .Where(part => part is not null)
            .ToList();
        if (route != PaymentRoutes.Split && rows.Count > 0)
            throw new ValidationException("A direct " + route +
                " route must not contain split parts; choose split instead.");

        var canonical = route == PaymentRoutes.Split
            ? SplitCanonicalPlan(input, rows, totalPaisa)
            : new CanonicalPaymentPlan
            {
                Route = route,
                TotalPaisa = totalPaisa,
                // Pass the selection through for every direct route so the shared validator can
                // reject a wallet attached to cash/credit instead of silently ignoring it.
                WalletId = input.OnlineWalletTag
            };

        var validation = PaymentPlanValidator.Validate(canonical, allowIncomplete: allowIncomplete);
        if (!validation.IsValid)
            throw new ValidationException(string.Join(Environment.NewLine, validation.Errors));

        var cash = validation.Parts
            .Where(part => part.Route == PaymentRoutes.Cash)
            .Sum(part => part.AmountPaisa);
        var credit = validation.Parts
            .Where(part => part.Route == PaymentRoutes.Credit)
            .Sum(part => part.AmountPaisa);
        var received = new List<SalePaymentInput>();
        if (cash > 0)
            received.Add(new SalePaymentInput { Method = PaymentRoutes.Cash, AmountPaisa = cash });
        received.AddRange(validation.Parts
            .Where(part => part.Route == PaymentRoutes.Online && part.AmountPaisa > 0)
            .Select(part => new SalePaymentInput
            {
                Method = PaymentRoutes.Online,
                AmountPaisa = part.AmountPaisa,
                Tag = part.WalletId,
                TransactionRef = part.TransactionRef
            }));
        if (route == PaymentRoutes.Online && received.Count == 1)
            received[0].TransactionRef = input.OnlineTransactionRef;

        var remaining = validation.RemainingPaisa;
        var status = remaining > 0
            ? "unpaid"
            : credit > 0 && received.Count == 0
                ? "credit"
                : credit > 0 ? "partial" : "paid";

        return new PaymentPlan
        {
            Method = route,
            CashPartPaisa = cash,
            CreditPartPaisa = credit,
            Received = received,
            UnallocatedPaisa = remaining,
            Status = status
        };
    }

    /// <summary>
    /// Converts the existing SaleInput representation to the shared plan without mutating it.
    /// TenderedPaisa is physical cash only when the caller actually supplied it. It is capped at
    /// the uncovered bill amount; any excess is change, never another payment part.
    /// </summary>
    private static CanonicalPaymentPlan SplitCanonicalPlan(
        SaleInput input, List<SalePaymentInput> rows, long totalPaisa)
    {
        var parts = rows.Select(row => new PaymentPart
        {
            Route = row.Method,
            AmountPaisa = row.AmountPaisa,
            WalletId = row.Tag,
            TransactionRef = row.TransactionRef
        }).ToList();

        var hasCashPart = parts.Any(part =>
            PaymentRoutes.Normalize(part.Route) == PaymentRoutes.Cash && part.AmountPaisa > 0);
        if (!hasCashPart && input.TenderedPaisa > 0)
        {
            decimal nonCashTotal = parts
                .Where(part =>
                {
                    var partRoute = PaymentRoutes.Normalize(part.Route);
                    return (partRoute == PaymentRoutes.Online || partRoute == PaymentRoutes.Credit)
                        && part.AmountPaisa > 0;
                })
                .Sum(part => (decimal)part.AmountPaisa);
            var cashAvailable = (decimal)totalPaisa - nonCashTotal;
            if (cashAvailable > 0)
            {
                var cash = (long)Math.Min((decimal)input.TenderedPaisa, cashAvailable);
                if (cash > 0)
                    parts.Insert(0, new PaymentPart { Route = PaymentRoutes.Cash, AmountPaisa = cash });
            }
        }

        return new CanonicalPaymentPlan
        {
            Route = PaymentRoutes.Split,
            TotalPaisa = totalPaisa,
            Parts = parts
        };
    }

    /// <summary>The result of <see cref="Plan"/>: what the receipt shows and what the drawer gets.</summary>
    private sealed class PaymentPlan
    {
        public string Method { get; init; } = "cash";

        /// <summary>Rows that record money received (cash / online); credit is never a payment row.</summary>
        public List<SalePaymentInput> Received { get; init; } = new();

        public long CashPartPaisa { get; set; }

        public long CreditPartPaisa { get; set; }

        public long UnallocatedPaisa { get; init; }

        public long OnlinePartPaisa => Received
            .Where(part => string.Equals(part.Method, PaymentRoutes.Online, StringComparison.OrdinalIgnoreCase))
            .Sum(part => part.AmountPaisa);

        public string Status { get; init; } = "paid";

        /// <summary>What the shop actually received today (never includes credit).</summary>
        public long PaidPaisa => Received.Sum(part => part.AmountPaisa);

        public bool IsCredit => CreditPartPaisa > 0;

        public long ChangePaisa(long tendered, bool includeZeroCashTender) =>
            (CashPartPaisa > 0 || includeZeroCashTender) && tendered > CashPartPaisa
                ? tendered - CashPartPaisa : 0;
    }

    private sealed class ProductRow
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string BaseUnit { get; set; } = "tablet";

        public int BoxStrips { get; set; }

        public int StripTablets { get; set; }

        public long RetailPaisa { get; set; }

        public long VipPaisa { get; set; }

        public long DoctorPaisa { get; set; }

        public bool IsPrescription { get; set; }
    }

    private sealed class BatchRow
    {
        public int Id { get; set; }

        public string BatchNo { get; set; } = string.Empty;

        public double QtyBase { get; set; }

        public long CostPaisa { get; set; }
    }

    private bool BatchHasLocationChoice(SqliteConnection connection, int batchId, int requestedBinId)
    {
        if (requestedBinId < 0) return true; // PlanOutgoing gives the precise invalid-id error.
        if (requestedBinId > 0)
        {
            return _db.QuerySingle<int?>(connection, @"
SELECT EXISTS(SELECT 1 FROM physical_audit_locations l
JOIN physical_audit_bins bin ON bin.id=l.bin_id
JOIN physical_audit_cabinets c ON c.id=bin.cabinet_id
JOIN physical_audit_rows br ON br.id=bin.row_id
JOIN physical_audit_columns bc ON bc.id=bin.column_id
WHERE l.batch_id=@batchId AND l.bin_id=@binId AND l.active=1
  AND l.assigned_qty_base > 0.0005
  AND bin.active=1 AND c.active=1 AND br.active=1 AND bc.active=1);",
                new { batchId, binId = requestedBinId }) == 1;
        }

        var unassigned = _db.QuerySingle<double>(connection, @"
SELECT b.qty_base-COALESCE((SELECT SUM(l.assigned_qty_base)
                            FROM physical_audit_locations l
                            WHERE l.batch_id=b.id AND l.active=1),0)
FROM batches b WHERE b.id=@batchId;", new { batchId });
        return unassigned > 0.0005d;
    }

    private sealed class ComputedSale
    {
        public List<SaleDraftLine> Lines { get; init; } = new();

        public long SubtotalPaisa { get; init; }

        public long DiscountPaisa { get; init; }

        public long TaxPaisa { get; init; }

        public long RoundPaisa { get; init; }

        public long PreExtraTotalPaisa { get; init; }
        public long ExtraDiscountPaisa { get; init; }
        public long TotalPaisa { get; init; }

        public int RedeemPoints { get; init; }

        public long RedeemPaisa { get; init; }

        public List<string> Warnings { get; init; } = new();
    }
}
