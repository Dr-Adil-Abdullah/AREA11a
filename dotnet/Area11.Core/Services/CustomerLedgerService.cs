using System.Globalization;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;

namespace Area11.Core.Services;

/// <summary>
/// The customer's khata book (Spec 17.3, 13.5, 5.1.11, F-27).
///
/// The owner's rule for the whole account is one sentence: **the balance changes only through bills,
/// payments and returns - never by hand.** This service therefore does two jobs:
///
///   1. it writes the one movement a person makes by hand - money received at the counter - and
///   2. it re-derives the balance from the history every time the page opens, so a balance that no
///      longer matches its own history is shown in red instead of being quietly trusted.
///
/// The running balance is rebuilt with the *same* rules the app used when it wrote each row: a
/// credit bill adds, a collection subtracts, and an excess may take the khata below zero only as an
/// enabled, per-transaction-capped advance. A collection against an already-negative customer
/// balance is refused. A return subtracts but never below zero (`MAX(0, ...)` in ReturnService);
/// without that last clamp, a return against a small balance would make the audit say "mismatch"
/// about a correct database.
///
/// Loyalty: points are earned on the amount actually paid (never the unpaid credit part) when
/// `loyalty.enabled` is on, stars are 1-5, and the fifth star makes a Normal customer VIP
/// (`loyalty.vipThreshold`). Stars are only ever raised -
/// nobody's status is taken away by a return.
/// </summary>
public sealed class CustomerLedgerService
{
    public const int MaxStars = 5;

    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly SettingsService _settings;
    private readonly PermissionService _permissions;
    private readonly LogService _log;
    private readonly OperationIdentityService? _identity;

    public CustomerLedgerService(
        Database db,
        AuditService audit,
        SettingsService settings,
        PermissionService permissions,
        LogService log,
        OperationIdentityService? identity = null)
    {
        _db = db;
        _audit = audit;
        _settings = settings;
        _permissions = permissions;
        _log = log;
        _identity = identity;
    }

    /// <summary>Collection methods the counter may use. "credit" and the retired Card tender are excluded.</summary>
    public static readonly string[] CollectionMethods = { "cash", "online" };

    /// <summary>Current Customers access and independent profit visibility; not a session token.</summary>
    public ServiceResult<bool> CheckAccess(User? user)
    {
        try
        {
            using var connection = _db.Open();
            var reader = LedgerReadAccess.Require(_db, connection, _permissions, user, Modules.Customers);
            return ServiceResult<bool>.Success(ProfitPolicy.CanSee(_permissions, _settings, reader));
        }
        catch (Exception) { return ServiceResult<bool>.Fail("Current Customer access could not be confirmed."); }
    }

    /// <summary>The customer list: search by name or phone, optional "only with udhaar".</summary>
    public ServiceResult<List<CustomerSummary>> List(User? user, string? search = null, bool onlyCredit = false)
    {
        try
        {
            var term = (search ?? string.Empty).Trim();

            using var connection = _db.Open();
            var reader = LedgerReadAccess.Require(_db, connection, _permissions, user, Modules.Customers);

            // Every sum is CAST to INTEGER: `qty_base` is REAL (a strip can be half a box), so SUM
            // returns a floating point number, and a floating paisa must never reach a rupee field.
            // The search pattern is a parameter named `pattern`, not one named `like` - a keyword is
            // a poor name for a value, and one reader once mistook it for the operator.
            var rows = _db.Query<CustomerSummary>(connection, @"
SELECT c.id AS id, c.name AS name, c.phone AS phone, c.phone2 AS phone2, c.address AS address,
       c.category AS category, IFNULL(c.is_owner, 0) AS isOwner,
       c.credit_limit_paisa AS creditLimitPaisa, c.balance_paisa AS balancePaisa,
       IFNULL(c.opening_balance_paisa, 0) AS openingPaisa,
       c.loyalty_points AS loyaltyPoints, IFNULL(c.stars, 1) AS stars,
       (SELECT COUNT(1) FROM sales s WHERE s.customer_id = c.id AND s.status IN ('paid','partial','credit')) AS billsCount,
       CAST(IFNULL((SELECT SUM(s.total_paisa) FROM sales s
               WHERE s.customer_id = c.id AND s.status IN ('paid','partial','credit')), 0) AS INTEGER) AS lifetimePaisa,
       CAST(IFNULL((SELECT SUM(si.line_total_paisa - si.qty_base * si.cost_paisa_at_sale)
               FROM sale_items si JOIN sales s ON s.id = si.sale_id
               WHERE s.customer_id = c.id AND s.status IN ('paid','partial','credit')), 0)
            - IFNULL((SELECT SUM(es.extra_discount_paisa) FROM sales es
               WHERE es.customer_id = c.id AND es.status IN ('paid','partial','credit')), 0) AS INTEGER) AS profitPaisa,
       CAST(IFNULL((SELECT SUM(r.refund_paisa) FROM sale_returns r
               JOIN sales rs ON rs.id = r.sale_id WHERE rs.customer_id = c.id), 0) AS INTEGER) AS returnsPaisa,
       (SELECT MAX(s.date) FROM sales s WHERE s.customer_id = c.id) AS lastBillDate,
       IFNULL(c.place_id, 0) AS placeId, p.name AS placeName, IFNULL(p.active, 1) AS placeActive
FROM customers c
LEFT JOIN places p ON p.id = c.place_id
WHERE c.active = 1
  AND IFNULL(c.is_owner, 0) = 0
  AND (@term = '' OR c.name LIKE @pattern OR IFNULL(c.phone, '') LIKE @pattern
       OR IFNULL(c.phone2, '') LIKE @pattern OR IFNULL(c.address, '') LIKE @pattern
       OR IFNULL(p.name, '') LIKE @pattern)
  AND (@onlyCredit = 0 OR c.balance_paisa > 0)
ORDER BY c.balance_paisa DESC, c.name COLLATE NOCASE;",
                new { term, pattern = "%" + term + "%", onlyCredit = onlyCredit ? 1 : 0 });

            var canSeeProfit = ProfitPolicy.CanSee(_permissions, _settings, reader);
            foreach (var row in rows)
            {
                row.PlaceText = PlaceWords.Text(row.PlaceName, row.PlaceActive != 0);
                row.Stars = StarsFor(row.LoyaltyPoints, _settings.GetInt("loyalty.vipThreshold", 500));
                row.ProfitKnown = canSeeProfit;
                if (!canSeeProfit) row.ProfitPaisa = 0;
            }

            return ServiceResult<List<CustomerSummary>>.Success(rows);
        }
        catch (ValidationException exception)
        {
            return ServiceResult<List<CustomerSummary>>.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("The customer list could not be loaded.", exception);

            return ServiceResult<List<CustomerSummary>>.Fail("The customers could not be loaded. Refresh and try again.");
        }
    }

    /// <summary>The whole page: the numbers, every movement, and the balance check.</summary>
    public ServiceResult<CustomerPage> Page(User? user, int customerId)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
            var reader = LedgerReadAccess.Require(_db, connection, _permissions, user, Modules.Customers);

            var summary = _db.QuerySingle<CustomerSummary>(connection, @"
SELECT c.id AS id, c.name AS name, c.phone AS phone, c.phone2 AS phone2, c.address AS address,
       c.category AS category, IFNULL(c.is_owner, 0) AS isOwner,
       c.credit_limit_paisa AS creditLimitPaisa, c.balance_paisa AS balancePaisa,
       IFNULL(c.opening_balance_paisa, 0) AS openingPaisa,
       c.loyalty_points AS loyaltyPoints, IFNULL(c.stars, 1) AS stars,
       (SELECT COUNT(1) FROM sales s WHERE s.customer_id = c.id AND s.status IN ('paid','partial','credit')) AS billsCount,
       CAST(IFNULL((SELECT SUM(s.total_paisa) FROM sales s
               WHERE s.customer_id = c.id AND s.status IN ('paid','partial','credit')), 0) AS INTEGER) AS lifetimePaisa,
       CAST(IFNULL((SELECT SUM(si.line_total_paisa - si.qty_base * si.cost_paisa_at_sale)
               FROM sale_items si JOIN sales s ON s.id = si.sale_id
               WHERE s.customer_id = c.id AND s.status IN ('paid','partial','credit')), 0)
            - IFNULL((SELECT SUM(es.extra_discount_paisa) FROM sales es
               WHERE es.customer_id = c.id AND es.status IN ('paid','partial','credit')), 0) AS INTEGER) AS profitPaisa,
       CAST(IFNULL((SELECT SUM(r.refund_paisa) FROM sale_returns r
               JOIN sales rs ON rs.id = r.sale_id WHERE rs.customer_id = c.id), 0) AS INTEGER) AS returnsPaisa,
       (SELECT MAX(s.date) FROM sales s WHERE s.customer_id = c.id) AS lastBillDate
FROM customers c WHERE c.id = @id;", new { id = customerId });

            if (summary is null)
            {
                return ServiceResult<CustomerPage>.Fail("That customer was not found.");
            }

            if (summary.IsOwner) OwnerAccess.Require(_db, connection, reader);

            // The owner's mark is not a category. Keep the ordinary customer-ledger display away
            // from VIP/Doctor wording even if an old or hand-edited row carries a stale category.
            if (summary.IsOwner) summary.Category = "normal";
            summary.Stars = StarsFor(summary.LoyaltyPoints, _settings.GetInt("loyalty.vipThreshold", 500));
            summary.ProfitKnown = ProfitPolicy.CanSee(_permissions, _settings, reader);
            if (!summary.ProfitKnown) summary.ProfitPaisa = 0;

            var movements = ReadMovements(connection, customerId);

            var page = new CustomerPage
            {
                Summary = summary,
                StoredPaisa = summary.BalancePaisa
            };

            // The khata does not begin at the first bill: a shop that moved to Area11 brought its
            // udhaar with it (F-37, migration 020). This line is that carried balance, and it is
            // counted - the same way the supplier page counts its opening - so the running total
            // and "Books match" stay true from the first day.
            var running = summary.OpeningPaisa;

            if (summary.OpeningPaisa != 0)
            {
                page.Lines.Add(new LedgerLine
                {
                    Date = string.Empty,
                    Kind = "opening",
                    Code = "OPEN",
                    Description = "Udhaar carried into Area11",
                    DebitPaisa = summary.OpeningPaisa > 0 ? summary.OpeningPaisa : 0,
                    CreditPaisa = summary.OpeningPaisa < 0 ? -summary.OpeningPaisa : 0,
                    RunningPaisa = running
                });
            }

            foreach (var movement in movements)
            {
                running += movement.DebitPaisa;
                running -= movement.CreditPaisa;

                // The same clamp ReturnService applies, and the same refusal Collect applies.
                if (running < 0 && movement.Kind == "return")
                {
                    running = 0;
                }

                movement.RunningPaisa = running;
                page.Lines.Add(movement);
            }

            page.ExpectedPaisa = running;

            return ServiceResult<CustomerPage>.Success(page);
            });
        }
        catch (ValidationException exception)
        {
            return ServiceResult<CustomerPage>.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("The page of customer " + customerId + " could not be loaded.", exception);
            return ServiceResult<CustomerPage>.Fail(
                "The customer's account could not be loaded. Refresh and try again.");
        }
    }

    /// <summary>
    /// Money received from a customer. Lowers the khata, puts cash in the drawer (13.5.1) and is
    /// written into `payments` with the customer and **no sale** - that is what makes it a collection
    /// rather than a sale payment.
    ///
    /// Paying more than is owed may create a customer advance only when the independent customer-
    /// advance switch is enabled and the excess fits its per-transaction cap. The khata then goes
    /// negative by exactly the extra, the result carries <see cref="CollectionResult.AdvanceNote"/>
    /// so the screen states it in words, and the balance remains the history. A collection against
    /// an ALREADY negative khata is refused: nothing new was received to justify increasing it.
    /// </summary>
    public ServiceResult<CollectionResult> Collect(User? user, int customerId, long amountPaisa, string? method, string? note,
        string? operationId = null, string? tag = null)
    {
        var outcome = new TransactionOutcome();
        if (amountPaisa <= 0)
        {
            return new ServiceResult<CollectionResult> { Error = "The amount must be more than zero.", NoCommitConfirmed = true };
        }

        var cleanMethod = (method ?? "cash").Trim().ToLowerInvariant();
        if (Array.IndexOf(CollectionMethods, cleanMethod) < 0)
        {
            var error = TenderPolicy.IsCard(cleanMethod)
                ? TenderPolicy.CardRemovedMessage
                : "Choose cash or online. Credit is not a way of receiving money.";
            return new ServiceResult<CollectionResult> { Error = error, NoCommitConfirmed = true };
        }

        // Part 5, "one door": money received ONLINE into a wallet is a wallet arrival, so it must be
        // written in the online book too - otherwise an Easypaisa collection exists in `payments`
        // and nowhere in the wallet, and the wallet's own balance is short by money it did receive.
        // Legacy Card collections remain readable but are rejected by this write path above.
        //
        // The wallet is not demanded HERE: the gate's P42 contract allows exactly two definite
        // pre-flight refusals (no amount, no valid method), and a third would be a new refusal shape
        // outside the contract. It is refused inside the transaction instead, which rolls back
        // cleanly and is the same refusal the owner sees.
        var wallet = (tag ?? string.Empty).Trim().ToLowerInvariant();

        var canonicalNote = (note ?? string.Empty).Trim();
        var useIdentity = !string.IsNullOrWhiteSpace(operationId) && _identity is not null;
        if (useIdentity)
        {
            var identity = _identity!.BeginComposed(operationId!, OperationIdentityService.OperationCollectionCreate,
                System.Text.Json.JsonSerializer.Serialize(new
                {
                    customerId,
                    amountPaisa,
                    method = cleanMethod,
                    wallet = cleanMethod == "online" ? wallet : string.Empty,
                    note = canonicalNote
                }, Json.WriterOptions),
                TrimIdentityNote("Collection from customer " + customerId));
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
                var reader = LedgerReadAccess.Require(_db, connection, _permissions, user, Modules.Customers);

                if (cleanMethod == "online" && wallet.Length == 0)
                {
                    throw new ValidationException(
                        "Choose which wallet the money arrived in (Easypaisa, JazzCash, a bank) - an online "
                        + "collection without a wallet is money the book cannot follow. Nothing was received.");
                }

                var customer = _db.QuerySingle<BalanceRow>(connection,
                    "SELECT id, name, balance_paisa AS balancePaisa, IFNULL(is_owner, 0) AS isOwner FROM customers WHERE id = @id AND active = 1;",
                    new { id = customerId })
                    ?? throw new ValidationException("That customer was not found.");
                if (customer.IsOwner) reader = OwnerAccess.Require(_db, connection, reader);

                // The owner's decision for Part 5, and it reverses an old refusal on purpose:
                // a customer MAY pay more than is owed. The extra is not an error - it is his own
                // money kept with us (a negative khata, an advance), and the statement already reads
                // it that way ("advance with us").
                //
                // What is still refused is a payment against a balance that is ALREADY negative:
                // that is not an advance, it is paying a credit with a credit, and the number would
                // grow without anything having changed hands.
                if (customer.BalancePaisa < 0)
                {
                    throw new ValidationException(
                        customer.Name + " already has " + Money.Format(-customer.BalancePaisa)
                        + " with the shop (an advance), so there is nothing to pay. Use a bill to set it off.");
                }

                // The advance cap applies to the excess, not the part that settles an existing debt.
                var advancePaisa = amountPaisa > customer.BalancePaisa
                    ? amountPaisa - customer.BalancePaisa
                    : 0;
                AdvancePolicy.RequireCustomerAdvance(_settings, advancePaisa);

                string? advanceNote = null;
                if (advancePaisa > 0)
                {
                    advanceNote = customer.Name + " paid " + Money.Format(advancePaisa)
                                  + " more than was owed - it is kept as an advance.";
                }

                // Collections have no sale id of their own. Keep the established oldest-first
                // allocation rule, but refuse the part that would reach an open disputed bill; a
                // customer may still settle earlier, undisputed bills on the same account.
                RequireCollectionDoesNotTouchDisputedSale(connection, customerId, amountPaisa);

                var cashShiftId = cleanMethod == "cash"
                    ? CashShiftGuard.RequireOpenShift(_db, connection, "cash customer collection", amountPaisa)
                    : (int?)null;
                var stamp = Clock.Now();
                var cleanNote = string.IsNullOrWhiteSpace(note) ? "Khata collection" : note!.Trim();

                // ONE receipt, written once. Cash writes the `payments` row here; an ONLINE
                // collection does not, because the online book writes that same row itself as its
                // mirror (online_entry_id points back at it). Writing both was my first version, and it
                // counted every online collection twice - CI caught it as a "books match" failure on
                // the customer page, which is exactly what a doubled receipt looks like.
                var paymentId = 0;
                if (cleanMethod != "online")
                {
                    _db.Execute(connection, @"
INSERT INTO payments(date, method, amount_paisa, customer_id, user_id, note, shift_id)
VALUES(@at, @method, @amount, @customerId, @userId, @note, @shiftId);",
                        new
                        {
                            at = stamp,
                            method = cleanMethod,
                            amount = amountPaisa,
                            customerId,
                            userId = reader.Id,
                            note = cleanNote,
                            shiftId = cashShiftId
                        });

                    paymentId = (int)_db.NextId(connection);
                }

                if (cleanMethod == "online")
                {
                    var arrived = new OnlineLedgerService(_db, _audit, _log).Write(connection, reader,
                        new OnlineLedgerService.Line
                        {
                            Tag = wallet,
                            Direction = "in",
                            AmountPaisa = amountPaisa,
                            Cause = "collection",
                            CustomerId = customerId,
                            ShiftId = CashShiftGuard.CurrentOpenShiftId(_db, connection),
                            Date = stamp,
                            Note = cleanNote
                        });

                    if (!arrived.Ok)
                    {
                        throw new ValidationException(
                            "The collection could not be written to the online book. " + arrived.Error
                            + " Nothing was received.");
                    }

                    // The mirror row the online book just wrote IS this collection's receipt.
                    paymentId = arrived.Value!.PaymentId
                        ?? throw new ValidationException(
                            "The collection was written to the online book but its receipt row was not created. Nothing was received.");
                }

                var newBalance = customer.BalancePaisa - amountPaisa;

                _db.Execute(connection, "UPDATE customers SET balance_paisa = @balance WHERE id = @id;",
                    new { balance = newBalance, id = customerId });

                _audit.Record(connection, reader, "Customers", "customer_collect", "customers", customerId.ToString(),
                    oldValue: customer.BalancePaisa.ToString(CultureInfo.InvariantCulture),
                    newValue: newBalance.ToString(CultureInfo.InvariantCulture),
                    details: cleanMethod + " " + Money.Format(amountPaisa) + " - " + cleanNote);

                var saved = new CollectionResult
                {
                    PaymentId = paymentId,
                    AmountPaisa = amountPaisa,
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
                return ServiceResult<CollectionResult>.Success(saved);
            }, outcome);
        }
        catch (ValidationException exception)
        {
            if (useIdentity && outcome.NoCommitConfirmed) _identity!.ObserveRolledBack(operationId!);
            return new ServiceResult<CollectionResult> { Error = outcome.NoCommitConfirmed ? exception.Message
                : "The collection outcome is unconfirmed. Verify payment history, account and drawer before retrying.",
                NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
        catch (Exception exception)
        {
            _log.Error("A customer collection for " + customerId + " could not be saved.", exception);
            if (useIdentity && outcome.NoCommitConfirmed) _identity!.ObserveRolledBack(operationId!);
            return new ServiceResult<CollectionResult> { Error = outcome.NoCommitConfirmed
                ? "The collection was not recorded. Refresh before retrying."
                : "The collection outcome is unconfirmed. Verify payment history, account and drawer before retrying.",
                NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
    }

    /// <summary>Refuse a collection whose oldest-first allocation would reach a disputed bill.</summary>
    private void RequireCollectionDoesNotTouchDisputedSale(SqliteConnection connection, int customerId, long amountPaisa)
    {
        if (amountPaisa <= 0) return;

        var settlement = CustomerSettlementLedger.Read(_db, connection, customerId);
        var remaining = amountPaisa;
        foreach (var bill in settlement.Bills
                     .Where(row => row.Started && row.CreditRemainingPaisa > 0)
                     .OrderBy(row => row.Date, StringComparer.Ordinal)
                     .ThenBy(row => row.Id))
        {
            if (remaining <= 0) break;
            var applied = Math.Min(remaining, bill.CreditRemainingPaisa);
            if (applied <= 0) continue;
            if (SaleExceptionService.HasOpenDispute(_db, connection, bill.Id))
                throw new ValidationException("This collection would reach disputed bill " + bill.Code
                    + ". Collect only the earlier undisputed khata; nothing was received.");
            remaining -= applied;
        }
    }

    private static string TrimIdentityNote(string? note) =>
        string.IsNullOrWhiteSpace(note) ? OperationIdentityService.OperationCollectionCreate
            : note.Trim().Length <= 120 ? note.Trim() : note.Trim()[..120];

    /// <summary>The stored result of an earlier committed request, if this identity already won.</summary>
    private static ServiceResult<CollectionResult>? ReplayCommitted(OperationIdentityService.BeginOutcome identity)
    {
        if (identity.Kind != OperationIdentityBeginKind.AlreadyCommitted) return null;
        CollectionResult? value = null;
        if (!string.IsNullOrWhiteSpace(identity.ResultJson))
        {
            try { value = System.Text.Json.JsonSerializer.Deserialize<CollectionResult>(identity.ResultJson); }
            catch (System.Text.Json.JsonException) { value = null; }
        }
        var message = "This collection was already saved earlier; it was not received again.";
        return ServiceResult<CollectionResult>.Success(value ?? new CollectionResult(), new[] { message });
    }

    private static ServiceResult<CollectionResult> Refused(OperationIdentityService.BeginOutcome identity) =>
        identity.Kind switch
        {
            OperationIdentityBeginKind.VerificationRequired =>
                new ServiceResult<CollectionResult> { Error = "An interrupted save of this collection was never verified. Ask the owner or manager to verify it before trying again.",
                    NoCommitConfirmed = true },
            OperationIdentityBeginKind.ResolvedAlready =>
                new ServiceResult<CollectionResult> { Error = "An interrupted save of this collection was already verified and closed. Enter it fresh if it is needed again.",
                    NoCommitConfirmed = true },
            _ => new ServiceResult<CollectionResult> { Error = identity.Error ?? "That save is refused.",
                NoCommitConfirmed = true }
        };

    /// <summary>
    /// The paper the customer takes home: every movement and the closing balance. Printed by the same
    /// 58 / 80 mm pipeline as every other slip, so the shop needs no second printer.
    /// </summary>
    public ServiceResult<ReceiptDocument> Statement(User? user, int customerId) => Statement(user, customerId, null);

    /// <summary>
    /// The month's paper (F-49): the movements of **one month** between an opening and a closing
    /// balance. `month` is written `2026-10`; empty or null keeps the old behaviour - every movement.
    ///
    /// The opening balance is the running balance of the last line **before** the month (or the
    /// carried balance when there is none), so the paper needs no stored snapshot and can never drift
    /// from the khata. Profit is deliberately absent: the customer's copy is not the owner's report
    /// (F-44 puts lifetime profit behind the owner's permission).
    /// </summary>
    public ServiceResult<ReceiptDocument> Statement(User? user, int customerId, string? month)
    {
        var cleanMonth = NormalizeMonth(month);

        if (!string.IsNullOrWhiteSpace(month) && cleanMonth is null)
        {
            return ServiceResult<ReceiptDocument>.Fail(
                "Write the month as 2026-10 (four-digit year, a dash, two-digit month). Nothing was printed.");
        }

        var page = Page(user, customerId);

        if (!page.Ok || page.Value is null)
        {
            return ServiceResult<ReceiptDocument>.Fail(page.Error ?? "The statement could not be prepared.");
        }

        var data = page.Value;
        var width = _settings.GetInt("printer.width", 58) >= 80 ? 48 : 32;

        var openingBalance = data.Summary.OpeningPaisa;
        var shown = data.Lines;

        if (cleanMonth is not null)
        {
            var earlier = data.Lines
                .Where(line => line.Date.Length >= 7 && string.CompareOrdinal(line.Date, cleanMonth) < 0)
                .ToList();

            openingBalance = earlier.Count == 0 ? data.Summary.OpeningPaisa : earlier[^1].RunningPaisa;

            shown = data.Lines
                .Where(line => line.Date.StartsWith(cleanMonth, StringComparison.Ordinal))
                .ToList();
        }

        var closingBalance = shown.Count == 0 ? openingBalance : shown[^1].RunningPaisa;
        var monthTitle = cleanMonth is null
            ? string.Empty
            : new DateTime(int.Parse(cleanMonth[..4], CultureInfo.InvariantCulture),
                int.Parse(cleanMonth[5..], CultureInfo.InvariantCulture), 1)
                .ToString("MMMM yyyy", CultureInfo.InvariantCulture);

        var document = new ReceiptDocument
        {
            Title = cleanMonth is null ? "Statement " + data.Summary.Name : "Statement " + monthTitle,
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
        Add(cleanMonth is null ? "CUSTOMER STATEMENT" : "MONTHLY STATEMENT", ReceiptAlign.Center, bold: true, big: true);

        Add(data.Summary.Name, bold: true);
        Pair(data.Summary.PhoneLabel, data.Summary.CategoryLabel);
        Pair("Bills: " + data.Summary.BillsCount, "Stars: " + data.Summary.StarsLabel);

        if (cleanMonth is not null)
        {
            Pair("MONTH", monthTitle);
        }

        document.Lines.Add(ReceiptLine.Sep(width));

        if (cleanMonth is not null)
        {
            Pair("OPENING BALANCE", Money.Fixed(openingBalance), bold: true);
        }

        foreach (var line in shown)
        {
            var amount = line.DebitPaisa > 0
                ? "+" + Money.Fixed(line.DebitPaisa)
                : line.CreditPaisa > 0 ? "-" + Money.Fixed(line.CreditPaisa) : "-";

            Pair(line.SlipDate, amount + "  = " + Money.Fixed(line.RunningPaisa));
            Add("  " + ReceiptService.Fit(line.Code + " " + line.Description, width - 2));
        }

        document.Lines.Add(ReceiptLine.Sep(width));

        if (cleanMonth is null)
        {
            Pair("TOTAL UDHAAR", Money.Fixed(data.StoredPaisa), bold: true);
            Pair("Lifetime purchases", Money.Fixed(data.Summary.LifetimePaisa));
        }
        else
        {
            Pair("CLOSING BALANCE", Money.Fixed(closingBalance), bold: true);

            if (closingBalance != data.StoredPaisa)
            {
                Pair("Khata today", Money.Fixed(data.StoredPaisa));
            }
        }

        if (!data.BooksMatch)
        {
            Add("NOTE: the khata does not match its history.", ReceiptAlign.Center, bold: true);
        }

        document.Lines.Add(ReceiptLine.Sep(width));
        Add("Received by: ______________");
        Add("Signature");
        document.Lines.Add(ReceiptLine.Sep(width));

        var footer = _settings.GetString("store.footerNote");
        if (!string.IsNullOrWhiteSpace(footer))
        {
            Add(footer, ReceiptAlign.Center);
        }

        return ServiceResult<ReceiptDocument>.Success(document);
    }

    /// <summary>
    /// The slip for money received (F-49, Spec 13.5 / 14.2): `PAY-nnnn`, who paid, how, and - the two
    /// numbers the customer checks - the udhaar before and after **this** receipt.
    ///
    /// The "after" figure is replayed from the ledger at this payment's place in history, never taken
    /// from today's stored balance: a receipt reprinted next month must still show what it showed on
    /// the day. The "before" figure is that plus the amount received, because a collection moves the
    /// khata by exactly its own amount.
    /// </summary>
    /// <summary>
    /// Portion 11: one bulk job for several picked customers. Full statements only (the month
    /// statement stays a single print); every customer must build or none does. The summary
    /// lists name, phone and balance for the a4_list format.
    /// </summary>
    public ServiceResult<BulkPrintJob> BuildBulkStatements(User? user, IReadOnlyList<int> ids)
    {
        var clean = ids.Where(id => id > 0).Distinct().OrderBy(id => id).ToList();
        if (clean.Count == 0)
        {
            return ServiceResult<BulkPrintJob>.Fail("Pick at least one customer first.");
        }

        try
        {
            var documents = new List<ReceiptDocument>();
            var summaries = new List<CustomerSummary>();
            foreach (var id in clean)
            {
                var page = Page(user, id);
                if (!page.Ok || page.Value is null)
                {
                    return ServiceResult<BulkPrintJob>.Fail(
                        "Customer " + id + " could not be prepared; nothing was printed.");
                }

                var built = Statement(user, id);
                if (!built.Ok || built.Value is null)
                {
                    return ServiceResult<BulkPrintJob>.Fail(
                        "Customer " + id + " could not be prepared; nothing was printed.");
                }

                documents.Add(built.Value);
                summaries.Add(page.Value.Summary);
            }

            var width = ReceiptService.ColumnsForMillimetres(_settings.GetInt("printer.width", 58));
            var summary = new ReceiptDocument
            {
                Title = "Customers (" + summaries.Count + ")",
                Width = width,
                AutoCut = _settings.GetBool("printer.autoCut", true),
                Copies = 1
            };
            summary.Lines.Add(new ReceiptLine(ReceiptService.Fit("CUSTOMERS (" + summaries.Count + ")", width), ReceiptAlign.Center, bold: true));
            summary.Lines.Add(ReceiptLine.Sep(width));
            foreach (var row in summaries)
            {
                summary.Lines.Add(new ReceiptLine(ReceiptService.Fit(row.Name, width), ReceiptAlign.Left, bold: true));
                summary.Lines.Add(new ReceiptLine(ReceiptService.TwoColumns(
                    (row.Phone ?? string.Empty).Trim(), Money.Format(row.BalancePaisa), width)));
            }

            summary.Lines.Add(ReceiptLine.Sep(width));
            summary.Lines.Add(new ReceiptLine(
                ReceiptService.TwoColumns("TOTAL OWED", Money.Format(summaries.Sum(row => row.BalancePaisa)), width),
                ReceiptAlign.Left, bold: true));

            return ServiceResult<BulkPrintJob>.Success(new BulkPrintJob
            {
                Title = "Customers (" + summaries.Count + ")",
                Documents = documents,
                Summary = summary
            });
        }
        catch (Exception exception)
        {
            _log.Error("The bulk statements could not be prepared.", exception);
            return ServiceResult<BulkPrintJob>.Fail("The bulk statements could not be prepared. Check current Customer access and try again.");
        }
    }

    public ServiceResult<ReceiptDocument> PaymentReceipt(User? user, int paymentId)
    {
        try
        {
            using var connection = _db.Open();
            var reader = LedgerReadAccess.Require(_db, connection, _permissions, user, Modules.Customers);

            var payment = _db.QuerySingle<PaymentRow>(connection, @"
SELECT p.id AS id, p.date AS date, p.method AS method, p.amount_paisa AS amountPaisa,
       p.customer_id AS customerId, p.note AS note, c.name AS customerName, c.phone AS customerPhone,
       IFNULL(c.opening_balance_paisa, 0) AS openingPaisa, c.balance_paisa AS balancePaisa,
       IFNULL(c.is_owner, 0) AS isOwner
FROM payments p
JOIN customers c ON c.id = p.customer_id
WHERE p.id = @id AND p.sale_id IS NULL AND p.purchase_id IS NULL
  AND p.provisional_return_id IS NULL;", new { id = paymentId });

            if (payment is null || payment.CustomerId <= 0)
            {
                return ServiceResult<ReceiptDocument>.Fail(
                    "That receipt was not found. Only money received on the khata has a PAY- receipt.");
            }
            if (payment.IsOwner) OwnerAccess.Require(_db, connection, reader);

            var code = "PAY-" + payment.Id.ToString("D4", CultureInfo.InvariantCulture);
            var balanceAfter = BalanceAt(connection, payment.CustomerId, payment.OpeningPaisa, code)
                               ?? payment.BalancePaisa;
            var balanceBefore = balanceAfter + payment.AmountPaisa;

            var width = _settings.GetInt("printer.width", 58) >= 80 ? 48 : 32;
            var document = new ReceiptDocument
            {
                Title = "Receipt " + code,
                Width = width,
                AutoCut = _settings.GetBool("printer.autoCut", true),
                Copies = Math.Clamp(_settings.GetInt("printer.copies", 1), 1, 3)
            };

            void Add(string text, ReceiptAlign align = ReceiptAlign.Left, bool bold = false, bool big = false) =>
                document.Lines.Add(new ReceiptLine(ReceiptService.Fit(text, width), align, bold, big));

            void Pair(string left, string right, bool bold = false) =>
                document.Lines.Add(new ReceiptLine(ReceiptService.TwoColumns(left, right, width), ReceiptAlign.Left, bold));

            var shop = _settings.GetString("store.name");
            Add(string.IsNullOrWhiteSpace(shop) ? "Area11" : shop, ReceiptAlign.Center, bold: true);
            Add("MONEY RECEIVED", ReceiptAlign.Center, bold: true, big: true);
            document.Lines.Add(ReceiptLine.Sep(width));

            Pair("Receipt", code, bold: true);
            Pair("Date", (payment.Date ?? string.Empty).Length >= 16
                ? payment.Date![..16]
                : payment.Date ?? string.Empty);

            Add(payment.CustomerName, bold: true);

            if (!string.IsNullOrWhiteSpace(payment.CustomerPhone))
            {
                Add(payment.CustomerPhone!);
            }

            document.Lines.Add(ReceiptLine.Sep(width));
            Pair("Udhaar before", Money.Fixed(balanceBefore));
            Pair("Received now (" + (payment.Method ?? "cash") + ")", Money.Fixed(payment.AmountPaisa), bold: true);
            Pair("Udhaar after", Money.Fixed(balanceAfter), bold: true);

            if (!string.IsNullOrWhiteSpace(payment.Note))
            {
                document.Lines.Add(ReceiptLine.Sep(width));
                Add("Note: " + payment.Note!.Trim());
            }

            document.Lines.Add(ReceiptLine.Sep(width));
            Add("Received by: " + reader.Name);
            Add("Signature: ______________");
            document.Lines.Add(ReceiptLine.Sep(width));

            var footer = _settings.GetString("store.footerNote");
            if (!string.IsNullOrWhiteSpace(footer))
            {
                Add(footer, ReceiptAlign.Center);
            }

            return ServiceResult<ReceiptDocument>.Success(document);
        }
        catch (ValidationException exception)
        {
            return ServiceResult<ReceiptDocument>.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("The receipt for payment " + paymentId + " could not be prepared.", exception);
            return ServiceResult<ReceiptDocument>.Fail("The receipt could not be prepared. Refresh and try again.");
        }
    }

    /// <summary>The balance right after a movement with this code, replayed from the ledger.</summary>
    private long? BalanceAt(SqliteConnection connection, int customerId, long openingPaisa, string code)
    {
        var running = openingPaisa;

        foreach (var movement in ReadMovements(connection, customerId))
        {
            running += movement.DebitPaisa;
            running -= movement.CreditPaisa;

            if (running < 0 && movement.Kind == "return")
            {
                running = 0;
            }

            if (string.Equals(movement.Code, code, StringComparison.Ordinal))
            {
                return running;
            }
        }

        return null;
    }

    /// <summary>`2026-10` or null; anything else is refused rather than guessed.</summary>
    private static string? NormalizeMonth(string? month)
    {
        var clean = (month ?? string.Empty).Trim();

        if (clean.Length == 0)
        {
            return null;
        }

        if (clean.Length != 7 || clean[4] != '-')
        {
            return null;
        }

        if (!int.TryParse(clean[..4], NumberStyles.None, CultureInfo.InvariantCulture, out var year)
            || !int.TryParse(clean[5..], NumberStyles.None, CultureInfo.InvariantCulture, out var monthNumber))
        {
            return null;
        }

        return year is < 2000 or > 2100 || monthNumber is < 1 or > 12 ? null : clean;
    }

    // ------------------------------------------------------------------ loyalty

    /// <summary>
    /// Stars 1-5 from points: the fifth step is reached exactly at `loyalty.vipThreshold`, so the
    /// number in Settings is the only place the owner has to change.
    /// </summary>
    public static int StarsFor(int points, int vipThreshold = 500) =>
        Loyalty.StarsFor(points, vipThreshold);

    /// <summary>
    /// Points earned by a bill. Integer paisa divided by the rupee value of one point, so no money
    /// rounding is involved and nothing can drift.
    /// </summary>
    public static int PointsFor(long totalPaisa, int rupeesPerPoint = 100)
    {
        var perPoint = Math.Max(1, rupeesPerPoint) * 100L;

        return (int)Math.Min(int.MaxValue, Math.Max(0, totalPaisa) / perPoint);
    }

    /// <summary>
    /// Hands the earned points to the customer and raises the stars; the fifth star makes a Normal
    /// customer VIP. Called inside the sale's own transaction, so a rolled-back bill grants nothing.
    /// </summary>
    internal static void AwardPoints(
        Database db, SqliteConnection connection, SettingsService settings, User? user,
        int customerId, int points, AuditService? audit)
    {
        if (points <= 0)
        {
            return;
        }

        db.Execute(connection,
            "UPDATE customers SET loyalty_points = MAX(0, loyalty_points + @points) WHERE id = @id;",
            new { points, id = customerId });

        PromoteStars(db, connection, settings, user, customerId, audit);
    }

    /// <summary>Takes points back when money is returned, so a refund cannot buy free points.</summary>
    internal static void ReversePoints(
        Database db, SqliteConnection connection, SettingsService settings,
        int customerId, long refundPaisa, int rupeesPerPoint)
    {
        var points = PointsFor(refundPaisa, rupeesPerPoint);

        if (points <= 0)
        {
            return;
        }

        db.Execute(connection,
            "UPDATE customers SET loyalty_points = MAX(0, loyalty_points - @points) WHERE id = @id;",
            new { points, id = customerId });

        PromoteStars(db, connection, settings, null, customerId, null);
    }

    /// <summary>
    /// Reverses the buyer's earned points after a return against a newly tracked sale. The sale-time
    /// rate and award are authoritative; cumulative cash/wallet refunds prevent several small returns
    /// from each rounding down to zero. Credit reductions and product exchanges are not money paid
    /// back. Returns false only for legacy sales that predate this per-sale snapshot.
    /// </summary>
    internal static bool TryReverseSaleAwardedPoints(
        Database db, SqliteConnection connection, SettingsService? settings, int saleId)
    {
        var sale = db.QuerySingle<SaleLoyaltyRow>(connection, @"
SELECT customer_id AS customerId,
       paid_paisa AS paidPaisa,
       IFNULL(loyalty_tracking_version, 0) AS trackingVersion,
       IFNULL(loyalty_points_earned, 0) AS pointsEarned,
       IFNULL(loyalty_points_reversed, 0) AS pointsReversed,
       IFNULL(loyalty_rupees_per_point, 100) AS rupeesPerPoint
FROM sales WHERE id = @saleId;", new { saleId });

        if (sale is null || sale.TrackingVersion != 1)
        {
            return false;
        }

        if (sale.CustomerId is not int customerId)
        {
            return true;
        }

        var refundedPaisa = Convert.ToInt64(db.Scalar(connection, @"
SELECT COALESCE((
           SELECT SUM(IFNULL(r.cash_refund_paisa, 0) + IFNULL(r.online_refund_paisa, 0))
           FROM sale_returns r WHERE r.sale_id = @saleId), 0)
     + COALESCE((
           SELECT SUM(IFNULL(a.refund_paisa, 0))
           FROM provisional_return_allocations a
           JOIN provisional_items i ON i.id = a.provisional_item_id
           JOIN provisional_returns pr ON pr.id = i.provisional_id
           JOIN sale_items si ON si.id = a.sale_item_id
           WHERE si.sale_id = @saleId AND pr.status = 'linked'), 0);",
            new { saleId }) ?? 0L);

        // A PR may refund goods that were still on credit. Only money this bill actually received
        // can reverse points earned from payment, and no return can reverse more than that payment.
        var refundablePaisa = Math.Min(Math.Max(0, sale.PaidPaisa), Math.Max(0, refundedPaisa));
        var targetReversed = Math.Min(Math.Max(0, sale.PointsEarned),
            PointsFor(refundablePaisa, Math.Max(1, sale.RupeesPerPoint)));
        targetReversed = Math.Max(sale.PointsReversed, targetReversed);
        var pointsToReverse = targetReversed - sale.PointsReversed;
        if (pointsToReverse <= 0)
        {
            return true;
        }

        db.Execute(connection,
            "UPDATE customers SET loyalty_points = MAX(0, loyalty_points - @points) WHERE id = @customerId;",
            new { points = pointsToReverse, customerId });

        var updated = db.Execute(connection, @"
UPDATE sales SET loyalty_points_reversed = @target
WHERE id = @saleId AND loyalty_tracking_version = 1 AND loyalty_points_reversed = @old;",
            new { target = targetReversed, saleId, old = sale.PointsReversed });
        if (updated != 1)
        {
            throw new InvalidOperationException("The sale's loyalty reversal changed during the return; the transaction must be retried.");
        }

        if (settings is not null)
        {
            PromoteStars(db, connection, settings, null, customerId, null);
        }

        return true;
    }

    private static void PromoteStars(
        Database db, SqliteConnection connection, SettingsService settings, User? user,
        int customerId, AuditService? audit)
    {
        var row = db.QuerySingle<PointsRow>(connection, @"
SELECT loyalty_points AS points, category AS category, IFNULL(stars, 1) AS stars
FROM customers WHERE id = @id;", new { id = customerId });

        if (row is null)
        {
            return;
        }

        var stars = StarsFor(row.Points, settings.GetInt("loyalty.vipThreshold", 500));

        if (stars > row.Stars)
        {
            db.Execute(connection, "UPDATE customers SET stars = @stars WHERE id = @id;",
                new { stars, id = customerId });
        }

        var loyaltyOn = settings.GetBool("loyalty.enabled", false);

        // Only an upgrade, and only from Normal: a VIP the owner set by hand is never demoted.
        if (loyaltyOn && stars >= MaxStars && !string.Equals(row.Category, "vip", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(row.Category, "doctor", StringComparison.OrdinalIgnoreCase))
        {
            db.Execute(connection, "UPDATE customers SET category = 'vip' WHERE id = @id;", new { id = customerId });

            audit?.Record(connection, user, "Customers", "vip_promoted", "customers", customerId.ToString(),
                oldValue: row.Category, newValue: "vip");
        }
    }

    // -------------------------------------------------------------------- reads

    private List<LedgerLine> ReadMovements(SqliteConnection connection, int customerId)
    {
        // Three sources, one order. A credit bill adds to the khata; a collection and a return's
        // credit part take money off it. Cash bills are listed for the history but move nothing.
        var output = new List<LedgerLine>();

        // The aliases are the property names: Dapper matches a column to a property by name (case
        // and underscores ignored), so "debit" would never reach DebitPaisa and the page would
        // quietly show a balance of zero.
        var bills = _db.Query<MovementRow>(connection, @"
SELECT s.date AS date,
       CASE WHEN s.status = 'void' THEN 'void_bill'
            WHEN s.status = 'reversed' THEN 'reversed_bill'
            WHEN s.due_paisa > 0 THEN 'bill' ELSE 'cash_bill' END AS kind,
       s.code AS code, s.due_paisa AS debitPaisa, 0 AS creditPaisa,
       s.total_paisa AS totalPaisa,
       CASE WHEN EXISTS (
          SELECT 1 FROM sale_disputes d WHERE d.sale_id = s.id
            AND NOT EXISTS (SELECT 1 FROM sale_dispute_resolutions x
                            WHERE x.dispute_id = d.id AND x.outcome <> 'escalated')) THEN 1 ELSE 0 END AS isDisputed
FROM sales s
WHERE s.customer_id = @id AND s.status IN ('paid', 'partial', 'credit', 'void', 'reversed')
ORDER BY s.date, s.id;", new { id = customerId });

        foreach (var bill in bills)
        {
            output.Add(new LedgerLine
            {
                Date = bill.Date ?? string.Empty,
                Kind = bill.Kind,
                Code = bill.Code,
                Description = (bill.IsDisputed ? "DISPUTED · " : string.Empty)
                    + (bill.Kind == "void_bill" ? "Voided bill " : bill.Kind == "reversed_bill" ? "Reversed bill " : "Bill ")
                    + Money.Format(bill.TotalPaisa)
                    + (bill.DebitPaisa > 0 ? ", udhaar " + Money.Format(bill.DebitPaisa) : " paid"),
                IsDisputed = bill.IsDisputed,
                DebitPaisa = bill.DebitPaisa
            });
        }

        var collections = _db.Query<MovementRow>(connection, @"
SELECT p.date AS date, 'collection' AS kind,
       'PAY-' || printf('%04d', p.id) AS code,
       0 AS debitPaisa, p.amount_paisa AS creditPaisa,
       'Money received' AS note, p.method AS method
FROM payments p
WHERE p.customer_id = @id AND p.sale_id IS NULL AND p.purchase_id IS NULL
  AND p.provisional_return_id IS NULL
ORDER BY p.date, p.id;", new { id = customerId });

        foreach (var collection in collections)
        {
            output.Add(new LedgerLine
            {
                Date = collection.Date ?? string.Empty,
                Kind = "collection",
                Code = collection.Code,
                Description = "Money received (" + (collection.Method ?? "cash") + ")",
                CreditPaisa = collection.CreditPaisa
            });
        }

        var returns = _db.Query<MovementRow>(connection, @"
SELECT r.date AS date, 'return' AS kind, r.code AS code, 0 AS debitPaisa, r.credit_reduced_paisa AS creditPaisa,
       r.refund_paisa AS totalPaisa, r.qcode AS qcode
FROM sale_returns r
JOIN sales s ON s.id = r.sale_id
WHERE s.customer_id = @id AND r.credit_reduced_paisa > 0
ORDER BY r.date, r.id;", new { id = customerId });

        foreach (var ret in returns)
        {
            output.Add(new LedgerLine
            {
                Date = ret.Date ?? string.Empty,
                Kind = "return",
                Code = ret.Code,
                Description = "Return " + Money.Format(ret.TotalPaisa) + ", khata reduced",
                CreditPaisa = ret.CreditPaisa
            });
        }

        var adjustments = _db.Query<MovementRow>(connection, @"
SELECT a.created_at AS date, 'void_offset' AS kind, 'VOID-' || printf('%04d', a.id) AS code,
       0 AS debitPaisa, a.amount_paisa AS creditPaisa, s.code AS note
FROM sale_void_customer_adjustments a JOIN sales s ON s.id = a.sale_id
WHERE a.customer_id = @id
UNION ALL
SELECT a.created_at AS date, 'dispute_writeoff' AS kind, 'DSP-' || printf('%04d', a.id) AS code,
       0 AS debitPaisa, a.amount_paisa AS creditPaisa, s.code AS note
FROM customer_dispute_adjustments a JOIN sales s ON s.id = a.sale_id
WHERE a.customer_id = @id
ORDER BY date, code;", new { id = customerId });
        foreach (var adjustment in adjustments)
        {
            output.Add(new LedgerLine
            {
                Date = adjustment.Date ?? string.Empty,
                Kind = adjustment.Kind,
                Code = adjustment.Code,
                Description = adjustment.Kind == "void_offset"
                    ? "Bill " + (adjustment.Note ?? string.Empty) + " voided; unpaid Khata cleared"
                    : "Bill " + (adjustment.Note ?? string.Empty) + " dispute write-off (non-cash)",
                CreditPaisa = adjustment.CreditPaisa
            });
        }

        // Oldest first; a stable order matters because the running balance is rebuilt line by line.
        return output
            .OrderBy(line => line.Date, StringComparer.Ordinal)
            .ThenBy(line => line.Kind is "bill" or "cash_bill" or "void_bill" or "reversed_bill" ? 0 : 1)
            .ToList();
    }

    // -------------------------------------------------------------------- types

    private sealed class BalanceRow
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public long BalancePaisa { get; set; }

        public bool IsOwner { get; set; }
    }

    private sealed class PaymentRow
    {
        public int Id { get; set; }

        public string? Date { get; set; }

        public string? Method { get; set; }

        public long AmountPaisa { get; set; }

        public int CustomerId { get; set; }

        public string? Note { get; set; }

        public string CustomerName { get; set; } = string.Empty;

        public string? CustomerPhone { get; set; }

        public long OpeningPaisa { get; set; }

        public long BalancePaisa { get; set; }

        public bool IsOwner { get; set; }
    }

    private sealed class PointsRow
    {
        public int Points { get; set; }

        public string? Category { get; set; }

        public int Stars { get; set; } = 1;
    }

    private sealed class SaleLoyaltyRow
    {
        public int? CustomerId { get; set; }
        public long PaidPaisa { get; set; }
        public int TrackingVersion { get; set; }
        public int PointsEarned { get; set; }
        public int PointsReversed { get; set; }
        public int RupeesPerPoint { get; set; }
    }

    private sealed class MovementRow
    {
        public string? Date { get; set; }

        public string Kind { get; set; } = "bill";

        public string Code { get; set; } = string.Empty;

        public long DebitPaisa { get; set; }

        public long CreditPaisa { get; set; }

        public long TotalPaisa { get; set; }

        public bool IsDisputed { get; set; }

        public string? Note { get; set; }

        public string? Method { get; set; }

        public string? QCode { get; set; }
    }
}
