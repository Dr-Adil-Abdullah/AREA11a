using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Core.Services;

/// <summary>
/// The alert board (Spec 16, U-31, U-34, 15.2.1, D-50). Live shop facts include:
///   • a historical medicine whose stock is MINUS - D-93 blocks new decrements, but old rows stay visible;
///   • goods sitting in quarantine, waiting for a decision;
///   • a no-bill return that is still missing its bill;
///   • a batch inside the **supplier return window**: the supplier will take it back only until a
///     cutoff (three months before expiry by default), so the shop must act now (§9.3.6);
///   • a product at or below its reorder level - one alert identity per product;
///   • expired and near-expiry batches - separate type + product items, with same-type batch choices as detail;
///   • open Stock Takes whose counted quantities differ from the frozen book by more than 0.0005;
///   • batches inside the nearest coming-expiry band (green reminders);
///   • opening/closing cash differences with their reason (red financial alerts);
///   • a drawer left open from an earlier day (a reminder, not a problem).
///
/// **Two kinds (D-50).** A *problem* - money or stock that is wrong now - is ended only by the
/// owner, with a written reason (the rule this service was built around). A *reminder* - the open
/// drawer, a bill that only needs a confirming word - may be put away by anybody with one click,
/// because it blocks nobody and hides no money. The classification lives in
/// <see cref="AlertItem.IsReminderType"/> so the model, the service and the screen cannot disagree,
/// and <see cref="DismissLight"/> refuses any key that is not a reminder.
///
/// The owner's rule: **an alert ends only when the owner writes a reason.** So an alert is never
/// deleted - it is *ended*, with the reason, the name and the time kept forever, and the owner can
/// bring it back if the reason was wrong.
///
/// One addition that the rule needs to be honest: **an ended alert re-opens by itself when the
/// situation moves again** (a new sale or stock movement for that medicine). Otherwise one dismissal
/// would silence the same medicine for ever, which is exactly the hole U-31 was written to close.
/// Quarantine has no movement while the goods sit there, so it stays ended until a decision is made.
/// </summary>
public sealed class AlertService
{
    public const string TypeNegativeStock = "negstock";
    public const string TypeQuarantine = "quarantine";
    public const string TypeProvisional = "provisional";
    public const string TypeProvisionalLinked = "provisional_linked";
    public const string TypeSupplierCutoff = "supplier_cutoff";

    /// <summary>A reminder: the drawer of an earlier day was never closed (light).</summary>
    public const string TypeShiftOpen = "shift_open";

    /// <summary>A product at or below its reorder level (serious; one item per product).</summary>
    public const string TypeLowStock = "lowstock";

    /// <summary>Expired stock; one item per product and type (serious).</summary>
    public const string TypeExpired = "expired";

    /// <summary>Near-expiry stock; a separate one-item-per-product reminder (light).</summary>
    public const string TypeExpirySoon = "expiry_soon";

    /// <summary>An open Stock Take count differs from the frozen book by more than the approved threshold.</summary>
    public const string TypeStockMismatch = "stock_mismatch";
    public const double StockMismatchThreshold = 0.0005;

    /// <summary>
    /// Roman point 1, second half (owner's answer 6A): somebody walked away from his own open drawer
    /// and the leave was written down. Serious, **owner and manager only**, and it never expires by
    /// itself - it ends when the drawer is dealt with or when a person ends it by writing a reason.
    /// </summary>
    public const string TypeShiftLeftOpen = "shift_left_open";

    /// <summary>Actual opening/closing cash differs from its counted/expected baseline (red).</summary>
    public const string TypeShiftOpeningDifference = "shift_opening_difference";
    public const string TypeShiftClosingDifference = "shift_closing_difference";

    private const int MinimumReasonLength = 3;

    private readonly Database _db;
    private readonly SettingsService _settings;
    private readonly AuditService _audit;
    private readonly PermissionService _permissions;
    private readonly LogService _log;
    private readonly AlertLocalStateStore? _localState;

    private readonly Func<DateTime> _now;
    private static string Stamp(DateTime time) => time.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);

    public AlertService(Database db, SettingsService settings, AuditService audit,
        PermissionService permissions, LogService log, Func<DateTime>? now = null,
        AlertLocalStateStore? localState = null)
    {
        _now = now ?? (() => TimeSource.Now);
        _db = db;
        _settings = settings;
        _audit = audit;
        _permissions = permissions;
        _log = log;
        _localState = localState;
    }

    /// <summary>Everything on the board, live and ended. No permission check: everybody may look.</summary>
    /// <param name="viewer">
    /// Who is reading the board. Only the "somebody left his drawer open" type is filtered by role
    /// (owner's answer 6A: the alert is for the owner and the manager; the cashier still sees the
    /// warning box on his own exit). Everything else is unchanged. Pass **null** for "no filter" -
    /// the tests and any internal reader that has no person to filter by.
    /// </param>
    public AlertReport Report(User? viewer = null)
    {
        try
        {
            using var connection = _db.Open();
            var localStates = ReadLocalStates();

            var problems = new List<ProblemRow>();

            problems.AddRange(_db.Query<ProblemRow>(connection, @"
SELECT p.id AS entityId, p.id AS productId, p.name AS name,
       SUM(b.qty_base) AS qty,
       COALESCE((SELECT MAX(m.created_at) FROM stock_movements m WHERE m.product_id = p.id), '') AS lastChange
FROM products p
JOIN batches b ON b.product_id = p.id AND b.active = 1
WHERE p.active = 1
GROUP BY p.id, p.name
HAVING SUM(b.qty_base) < 0
ORDER BY SUM(b.qty_base) ASC;" ));

            problems.AddRange(_db.Query<ProblemRow>(connection, @"
SELECT r.id AS entityId, r.product_id AS productId, s.name_snapshot AS name,
       r.qty_base AS qty, r.created_at AS lastChange,
       r.qcode AS qcode, r.date AS date, 'quarantine' AS type
FROM sale_returns r
LEFT JOIN sale_items s ON s.id = r.sale_item_id
WHERE r.disposition = 'quarantine'
ORDER BY r.created_at DESC, r.id DESC;"));

            problems.AddRange(_db.Query<ProblemRow>(connection, @"
SELECT q.id AS entityId, 'No-bill return ' || q.code AS name, 0 AS qty,
       COALESCE(q.linked_at, q.created_at) AS lastChange,
       q.linked_code AS qcode, q.date AS date, q.status AS status, q.refund_paisa AS refundPaisa,
       q.linked_expected_paisa AS linkedExpectedPaisa,
       q.linked_unallocated_paisa AS linkedUnallocatedPaisa
FROM provisional_returns q
WHERE q.status IN ('pending', 'linked')
ORDER BY q.id DESC;"));

            // The supplier-return window (15.2.1, §9.3.6): goods may go back only until the cutoff,
            // so a batch that is inside the window is a reminder with a date on it. The two numbers
            // are settings because every supplier's policy is different.
            var cutoffDays = _settings.GetInt("supplier.returnCutoffDays", 90);
            var alertDays = _settings.GetInt("supplier.returnAlertDays", 180);

            if (cutoffDays > 0 && alertDays > cutoffDays)
            {
                problems.AddRange(_db.Query<ProblemRow>(connection, @"
SELECT b.id AS entityId, p.id AS productId, p.name AS productName, p.name AS name,
       b.batch_no AS batchNo, b.qty_base AS qty, b.expiry_date AS date, b.created_at AS lastChange,
       'supplier_cutoff' AS type,
       CAST(julianday(b.expiry_date) - julianday(date('now','localtime')) AS INTEGER) AS daysLeft
FROM batches b
JOIN products p ON p.id = b.product_id
WHERE p.active = 1 AND b.active = 1 AND b.qty_base > 0
  AND IFNULL(b.expiry_date, '') <> ''
  AND julianday(b.expiry_date) - julianday(date('now','localtime')) BETWEEN @cutoff AND @alert
ORDER BY b.expiry_date ASC, p.name COLLATE NOCASE, b.id;",
                    new { cutoff = cutoffDays, alert = alertDays }));
            }

            // ---- a shelf running out: one line per medicine (serious) ----
            // Roman III (owner, Dec 2026). This used to be ONE folded line whose key carried the
            // count of low shelves. Buying a single medicine changed that count, the key changed
            // with it, and the old dismissal stopped matching - so putting one alert away looked
            // as if it had put every low shelf away, and clearing one shelf silently retired the
            // record of the others. One line per medicine fixes the cause rather than the symptom:
            // the key is now the alert type plus the product id, as it is for every product alert.
            //
            // The shelf rows stay ordered worst-first, so the page still reads the same way. The
            // aggregate quantity is deliberately not mapped: SQLite may expose it as Int64 or
            // Double, and the shelf amount itself is REAL and must never be truncated here.
            var lowStock = _db.Query<ProblemRow>(connection, @"
SELECT p.id AS entityId, p.id AS productId, p.name AS name,
       p.reorder_level AS reorderQty,
       IFNULL((SELECT SUM(b.qty_base) FROM batches b WHERE b.product_id = p.id AND b.active = 1), 0) AS qty
FROM products p
WHERE p.active = 1
  AND IFNULL((SELECT SUM(b.qty_base) FROM batches b WHERE b.product_id = p.id AND b.active = 1), 0) >= 0
  AND IFNULL((SELECT SUM(b.qty_base) FROM batches b WHERE b.product_id = p.id AND b.active = 1), 0) <= p.reorder_level
ORDER BY IFNULL((SELECT SUM(b.qty_base) FROM batches b WHERE b.product_id = p.id AND b.active = 1), 0) ASC,
         p.name COLLATE NOCASE;");

            foreach (var shelf in lowStock)
            {
                // Qty is the shelf's own amount and ReorderQty its level - the two numbers the
                // shop needs to decide whether to buy today. Neither is summed or truncated.
                problems.Add(new ProblemRow
                {
                    EntityId = shelf.ProductId,   // the product IS the key: one line, one medicine
                    ProductId = shelf.ProductId,
                    ProductIds = new List<int> { shelf.ProductId },
                    Count = 1,
                    Qty = shelf.Qty,
                    Type = TypeLowStock,
                    Title = (shelf.Name ?? "This medicine") + " is below its reorder level",
                    Detail = "on the shelf: " + Qty.Format(shelf.Qty)
                             + " - reorder level: " + Qty.Format(shelf.ReorderQty)
                             + (shelf.Qty == 0 ? " - shelf is empty" : " - buy it before the shelf is empty")
                });
            }

            // ---- a counted Stock Take line that differs from its frozen book by over 0.0005 ----
            // Apply the threshold to each batch/Found line BEFORE product grouping. Two opposite
            // line differences may cancel in a product sum, but each still needs review. Multiple
            // open sessions are allowed: one type+product alert combines all their mismatch details,
            // and the newest session containing that product is the deterministic navigation target.
            // Within that session, the first qualifying row by item id is retained as the exact line
            // target; the destination must revalidate this same id instead of guessing by product.
            problems.AddRange(_db.Query<ProblemRow>(connection, @"
SELECT i.id AS sourceId, i.stock_take_id AS stockTakeSessionId, t.code AS stockTakeCode,
       i.product_id AS productId, p.name AS productName, p.name AS name,
       b.batch_no AS batchNo, i.system_qty_base AS systemQty, i.counted_qty_base AS countedQty,
       i.diff_qty_base AS differenceQty, COALESCE(i.counted_at, i.created_at) AS lastChange,
       'stock_mismatch' AS type
FROM stock_take_items i
JOIN stock_takes t ON t.id = i.stock_take_id
JOIN products p ON p.id = i.product_id
LEFT JOIN batches b ON b.id = i.batch_id
WHERE t.status = 'open'
  AND i.counted_qty_base IS NOT NULL
  AND i.diff_qty_base IS NOT NULL
  AND ABS(i.diff_qty_base) > @threshold
ORDER BY t.id DESC, p.name COLLATE NOCASE, i.id;",
                new { threshold = StockMismatchThreshold }));

            var asOf = Stamp(_now());
            var dismissals = _db.Query<DismissalRow>(connection, @"
SELECT d.alert_key AS alertKey, d.alert_type AS alertType, d.entity_id AS entityId,
       d.snooze_until AS snoozeUntil, d.reason, d.user_name AS userName, d.created_at AS createdAt
FROM alert_dismissals d
WHERE d.id IN (
    SELECT MAX(candidate.id) FROM alert_dismissals candidate
    WHERE candidate.snooze_until IS NULL
      AND NOT EXISTS (
          SELECT 1 FROM alert_dismissal_legacy_identity legacy
          WHERE legacy.dismissal_id = candidate.id)
      AND NOT (candidate.alert_type IN ('shift_open', 'provisional_linked', 'expiry_soon')
               AND candidate.reason = 'seen by ' || candidate.user_name)
    GROUP BY candidate.alert_key)
  AND d.restored_at IS NULL
  AND d.snooze_until IS NULL
  AND NOT (d.alert_type IN ('shift_open', 'provisional_linked', 'expiry_soon')
           AND d.reason = 'seen by ' || d.user_name);")
                .ToDictionary(row => row.AlertKey, StringComparer.Ordinal);

            var report = new AlertReport
            {
                NextSnoozeUntil = localStates.Values
                    .Where(state => state.SnoozeUntil is not null &&
                                    string.CompareOrdinal(state.SnoozeUntil, asOf) > 0)
                    .Select(state => state.SnoozeUntil)
                    .OrderBy(stamp => stamp, StringComparer.Ordinal)
                    .FirstOrDefault()
            };

            // ---- goods already past their date and still on the shelf (serious) ----
            var expired = _db.Query<ProblemRow>(connection, @"
SELECT b.id AS entityId, p.id AS productId, p.name AS productName,
       p.name || ' - ' || b.batch_no AS name, b.qty_base AS qty,
       b.expiry_date AS date, b.created_at AS lastChange,
       CAST(b.qty_base * b.cost_paisa AS INTEGER) AS refundPaisa
FROM batches b
JOIN products p ON p.id = b.product_id
WHERE p.active = 1 AND b.active = 1 AND b.qty_base > 0
  AND IFNULL(b.expiry_date, '') <> ''
  AND b.expiry_date < date(@today)
ORDER BY b.expiry_date ASC, p.name COLLATE NOCASE, b.id;", new { today = asOf });


            // ---- batches nearing expiry: an ordinary green reminder, not a financial adjustment ----
            var expiryDays = _settings.ExpiryBands.Level3Days;
            var nearingExpiry = _db.Query<ProblemRow>(connection, @"
SELECT b.id AS entityId, p.id AS productId, p.name AS productName,
       p.name || ' - ' || b.batch_no AS name, b.qty_base AS qty,
       b.expiry_date AS date, b.created_at AS lastChange, 'expiry_soon' AS type,
       CAST(julianday(b.expiry_date) - julianday(date(@today)) AS INTEGER) AS daysLeft
FROM batches b
JOIN products p ON p.id = b.product_id
WHERE p.active = 1 AND b.active = 1 AND b.qty_base > 0
  AND IFNULL(b.expiry_date, '') <> ''
  AND julianday(b.expiry_date) - julianday(date(@today)) BETWEEN 0 AND @days
ORDER BY b.expiry_date ASC, p.name COLLATE NOCASE;", new { days = expiryDays, today = asOf });

            problems.AddRange(ExpiryTypeItems(TypeExpired, expired));
            problems.AddRange(ExpiryTypeItems(TypeExpirySoon, nearingExpiry));

            // ---- opening and closing cash differences: red financial alerts, never money movement ----
            problems.AddRange(_db.Query<ProblemRow>(connection, @"
SELECT s.id AS entityId,
       'Opening shift #' || s.id || ' by ' || IFNULL(u.name, 'someone') AS name,
       s.opening_float_paisa AS amountPaisa, p.actual_paisa AS baselinePaisa,
       s.opened_at AS lastChange, s.opened_at AS date,
       'shift_opening_difference' AS type, s.note AS note
FROM shifts s
JOIN shifts p ON p.id = (
    SELECT previous.id FROM shifts previous
    WHERE previous.id < s.id AND previous.status = 'closed' AND previous.actual_paisa IS NOT NULL
    ORDER BY previous.id DESC LIMIT 1)
LEFT JOIN users u ON u.id = s.user_id
WHERE s.opening_float_paisa <> p.actual_paisa
ORDER BY s.id DESC;"));

            problems.AddRange(_db.Query<ProblemRow>(connection, @"
SELECT s.id AS entityId,
       'Closing shift #' || s.id || ' by ' || IFNULL((
           SELECT a.user_name FROM audit_logs a
           WHERE a.entity = 'shifts' AND a.entity_id = CAST(s.id AS TEXT)
             AND a.action IN ('shift_close', 'shift_handover')
           ORDER BY a.id DESC LIMIT 1), IFNULL(u.name, 'someone')) AS name,
       s.actual_paisa AS amountPaisa, IFNULL(s.expected_paisa, 0) AS baselinePaisa,
       IFNULL(s.closed_at, s.opened_at) AS lastChange, IFNULL(s.closed_at, s.opened_at) AS date,
       'shift_closing_difference' AS type, s.note AS note
FROM shifts s
LEFT JOIN users u ON u.id = s.user_id
WHERE s.status = 'closed' AND s.actual_paisa IS NOT NULL
  AND s.actual_paisa <> IFNULL(s.expected_paisa, 0)
ORDER BY s.id DESC;"));

            // ---- a drawer left open from an earlier day (a reminder) ----
            problems.AddRange(_db.Query<ProblemRow>(connection, @"
SELECT s.id AS entityId, IFNULL(u.name, 'someone') AS name, s.opened_at AS lastChange,
       s.opened_at AS date, 'shift_open' AS type
FROM shifts s
LEFT JOIN users u ON u.id = s.user_id
WHERE s.status = 'open'
  AND substr(s.opened_at, 1, 10) < date('now','localtime')
ORDER BY s.opened_at ASC;"));

            // ---- a drawer somebody walked away from (Roman point 1, answer 6A) ----
            // Not a reminder: this is the owner's question "who left the till" and it stays until the
            // drawer is dealt with or a person ends it with a reason. The row disappears from the
            // board the moment the drawer stops being open (taken over, or closed by the owner) -
            // the leave record itself stays as evidence and is never deleted. `status` carries the
            // door and `note` the way out, so the detail sentence can say which door and how without
            // widening the shared problem row.
            problems.AddRange(_db.Query<ProblemRow>(connection, @"
SELECT l.id AS entityId, IFNULL(l.user_name, 'someone') AS name,
       l.expected_paisa AS amountPaisa, l.left_at AS lastChange, l.left_at AS date,
       l.door AS status, l.how AS note, 'shift_left_open' AS type
FROM shift_leave_records l
JOIN shifts s ON s.id = l.shift_id AND s.status = 'open'
WHERE l.taken_over_at IS NULL
ORDER BY l.left_at DESC, l.id DESC;"));

            // Product-based Stock is one item per (type, product), not one item per source row.
            problems = GroupStockProductItems(problems, cutoffDays);

            foreach (var problem in problems)
            {
                var kind = KindOf(problem);
                var key = StableKey(problem, kind);
                localStates.TryGetValue(key, out var localState);
                var expirySnoozeUntil = localState?.SnoozeUntil;
                if (kind is (TypeExpired or TypeExpirySoon) && problem.ProductId > 0
                    && localStates.TryGetValue(AlertIdentityKeys.LegacyExpiryFamilyProduct(problem.ProductId), out var legacyExpiryState)
                    && legacyExpiryState.SnoozeUntil is { } legacySnoozeUntil
                    && (expirySnoozeUntil is null
                        || string.CompareOrdinal(legacySnoozeUntil, expirySnoozeUntil) > 0))
                {
                    // Existing profile-local expiry-family snoozes keep their original coverage until
                    // they expire, even if a newer type-specific record exists but has already expired.
                    // New actions write only the exact type+product identity.
                    expirySnoozeUntil = legacySnoozeUntil;
                }

                // Read/ack hides only this PC's simple reminders. Each current expiry type has its
                // own local snooze identity; an old family snooze is read-only compatibility state.
                var acknowledgedReminder = localState?.IsRead == true
                                           && kind is (TypeShiftOpen or TypeProvisionalLinked);
                var locallySnoozedExpiry = kind is (TypeExpired or TypeExpirySoon)
                                           && expirySnoozeUntil is { } snoozeUntil
                                           && string.CompareOrdinal(snoozeUntil, asOf) > 0;
                if (acknowledgedReminder || locallySnoozedExpiry)
                {
                    continue;
                }

                // Answer 6A: a walked-away drawer is not the cashier's business on the board. The
                // filter is on this ONE type and on nothing else, and it is applied before the alert
                // is built so it cannot leak through the ended list either.
                if (kind == TypeShiftLeftOpen && viewer is not null && !viewer.CanManage)
                {
                    continue;
                }

                var alert = new AlertItem
                {
                    Key = key,
                    Type = kind,
                    LocalState = localState,
                    ExpiryBatches = problem.ExpiryBatches,
                    StockLevel = AlertItem.ShelfLevel(kind, problem.Qty),
                    EntityId = problem.EntityId,
                    ProductId = problem.ProductId,
                    StockTakeSessionId = problem.StockTakeSessionId,
                    StockTakeLineId = problem.SourceId,
                    Title = !string.IsNullOrWhiteSpace(problem.Title)
                        ? problem.Title!
                        : string.IsNullOrWhiteSpace(problem.Name) ? "(unknown medicine)" : problem.Name!,
                    Detail = !string.IsNullOrWhiteSpace(problem.Detail)
                        ? problem.Detail!
                        : DetailOf(problem, kind, cutoffDays),

                    // Count is the alert-item count for this identity, never the number of source
                    // records or batches that happen to qualify today.
                    Count = problem.Count,

                    // Stock identities in this part represent one product. Cash/no-bill rows name none.
                    ProductIds = problem.ProductIds.Count > 0
                        ? problem.ProductIds
                        : problem.ProductId > 0 ? new List<int> { problem.ProductId } : new List<int>()
                };

                if (dismissals.TryGetValue(key, out var dismissal) && !MovedSince(problem.LastChange, dismissal.CreatedAt))
                {
                    alert.Ended = true;
                    alert.Reason = dismissal.Reason;
                    alert.EndedBy = dismissal.UserName;
                    alert.EndedAt = ShortDate(dismissal.CreatedAt);
                    report.Ended.Add(alert);
                }
                else
                {
                    report.Live.Add(alert);
                }
            }

            return report;
        }
        catch (Exception exception)
        {
            _log.Error("The alert board could not be built.", exception);
            return new AlertReport();
        }
    }

    /// <summary>
    /// Ends one alert for a written reason (16.4.1-16.4.3). Who may do it changed on the owner's word
    /// (2026-12-03, D-150), and the change is the point of this docstring:
    ///
    ///   • **the owner, always** - he owns the shop, and a rule that could lock him out of his own
    ///     alert board would be a trap rather than a control;
    ///   • **anybody else only with the granted permission** <see cref="Modules.AlertsDismiss"/>, ticked
    ///     for that person in Settings → Staff. **Rank gives nothing here** - a manager without the
    ///     tick cannot end an alert, which is exactly what he asked for: "an alert is an important
    ///     thing, price ones especially; a manager must not clear it just because he is a manager."
    ///
    /// The permission deliberately does NOT come from the manager role defaults, so nobody acquires it
    /// by being promoted. Every dismissal is audited in full (`alert_dismiss`: who, which key, why),
    /// which is also what he asked for after the last round: "who ended it, when, which alert".
    /// </summary>
    public ServiceResult Dismiss(User? user, string? key, string? reason, int snoozeDays = DefaultSnoozeDays)
    {
        var cleanKey = (key ?? string.Empty).Trim();
        var cleanReason = (reason ?? string.Empty).Trim();

        if (user is null)
        {
            return ServiceResult.Fail("Sign in first.");
        }

        if (!user.IsOwner && !_permissions.Can(user, Modules.AlertsDismiss))
        {
            // The owner's test on his PC asks for the REFUSAL to leave a line too ("the audit carries
            // all three"). So the attempt is recorded before the refusal goes back - and it can only
            // live in the audit black box, never in `alert_dismissals`: that table is what the Ended
            // list reads (Ended() reports this table as the ended history), so a refusal written there would hide a
            // live alert from the board, which is worse than the refusal itself.
            //
            // Its own transaction, because this request writes nothing else and must not join a money
            // transaction even if a caller ever wraps one around it. A logging failure must never
            // change the answer the person sees.
            try
            {
                _db.Tx(connection => _audit.Record(connection, user, "Alerts", "alert_dismiss_refused",
                    "alert_dismissals", cleanKey,
                    oldValue: "live",
                    newValue: "refused: no AlertsDismiss permission",
                    details: cleanReason.Length == 0 ? "(no reason typed)" : cleanReason));
            }
            catch (Exception exception)
            {
                _log.Error("A refused alert dismissal could not be written to the audit.", exception);
            }

            return ServiceResult.Fail(
                "Only the owner, or a person the owner has given the permission \"End alerts\" in Staff, " +
                "can end an alert by writing a reason.");
        }

        if (cleanKey.Length == 0)
        {
            return ServiceResult.Fail("There is no alert selected.");
        }

        if (cleanReason.Length < MinimumReasonLength)
        {
            return ServiceResult.Fail(
                $"Write a reason of at least {MinimumReasonLength} characters - the alert does not end without one.");
        }

        var (type, entityId) = SplitKey(cleanKey);
        if (type is null)
        {
            return ServiceResult.Fail("That alert key is not recognised.");
        }

        if (type is TypeExpired or TypeExpirySoon)
        {
            return TryExpiryBatchId(cleanKey, type, out var batchId)
                ? SnoozeExpiryBatch(user, type, batchId, snoozeDays, reminderOnly: false)
                : SnoozeExpiryProduct(user, type, entityId, snoozeDays, reminderOnly: false);
        }

        try
        {
            _db.Tx(connection =>
            {
                _db.Execute(connection, @"
INSERT INTO alert_dismissals(alert_key, alert_type, entity_id, reason, user_id, user_name, created_at)
VALUES(@key, @type, @entityId, @reason, @userId, @userName, @at);",
                    new
                    {
                        key = cleanKey,
                        type,
                        entityId,
                        reason = cleanReason,
                        userId = user.Id,
                        userName = user.Name,
                        at = Clock.Now()
                    });

                _audit.Record(connection, user, "Alerts", "alert_dismiss", "alert_dismissals", cleanKey,
                    oldValue: "active", newValue: $"dismissed: {cleanReason}");
            });

            return ServiceResult.Success();
        }
        catch (Exception exception)
        {
            _log.Error($"Alert {cleanKey} could not be ended.", exception);
            return ServiceResult.Fail("The alert could not be ended.");
        }
    }

    /// <summary>
    /// Acknowledges a reminder on this computer (D-50). Any signed-in person may do it, with no
    /// reason typed. The acknowledgement is profile-local and does not resolve the shop condition,
    /// change the live count, or write alert state to the shared shop database.
    ///
    /// It refuses any key that is **not** a reminder. That guard keeps the light door from becoming
    /// a way for a cashier to acknowledge a serious stock alert.
    /// </summary>
    public ServiceResult DismissLight(User? user, string? key, int snoozeDays = DefaultSnoozeDays)
    {
        if (user is null)
        {
            return ServiceResult.Fail("Sign in first.");
        }

        var cleanKey = (key ?? string.Empty).Trim();
        if (cleanKey.Length == 0)
        {
            return ServiceResult.Fail("There is no reminder selected.");
        }

        var (type, entityId) = SplitKey(cleanKey);
        if (type is null)
        {
            return ServiceResult.Fail("That alert key is not recognised.");
        }

        if (!AlertItem.IsReminderType(type))
        {
            return ServiceResult.Fail(
                "That is not a reminder - it is ended on the Alerts page by the owner, or by a person "
                + "the owner has given the permission \"End alerts\" in Staff, and only with a written reason.");
        }

        if (type == TypeExpirySoon)
        {
            return TryExpiryBatchId(cleanKey, type, out var batchId)
                ? SnoozeExpiryBatch(user, type, batchId, snoozeDays, reminderOnly: true)
                : SnoozeExpiryProduct(user, type, entityId, snoozeDays, reminderOnly: true);
        }

        if (_localState is null)
            return ServiceResult.Fail("This computer's local alert state is unavailable.");

        try
        {
            _localState.MarkRead(cleanKey);
            return ServiceResult.Success();
        }
        catch (Exception exception)
        {
            _log.Error($"Reminder {cleanKey} could not be acknowledged on this computer.", exception);
            return ServiceResult.Fail("The reminder could not be acknowledged on this computer.");
        }
    }

    public const int DefaultSnoozeDays = 5;

    private Dictionary<string, AlertLocalState> ReadLocalStates()
    {
        if (_localState is null) return new Dictionary<string, AlertLocalState>(StringComparer.Ordinal);

        try
        {
            return _localState.GetAll().ToDictionary(state => state.AlertKey, StringComparer.Ordinal);
        }
        catch (Exception exception)
        {
            // A damaged/unavailable PC-local file must not make the shared shop alert board vanish.
            _log.Error("Local alert state could not be read; showing alerts without local acknowledgements or snoozes.", exception);
            return new Dictionary<string, AlertLocalState>(StringComparer.Ordinal);
        }
    }

    private static string StableKey(ProblemRow problem, string type)
    {
        if (type is TypeExpired or TypeExpirySoon)
        {
            return AlertIdentityKeys.ExpiryProduct(type, problem.ProductId);
        }

        if (IsProductStockType(type))
        {
            return AlertIdentityKeys.StockProduct(type, problem.ProductId);
        }

        return type + ":" + problem.EntityId.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private static bool IsProductStockType(string type) =>
        type is TypeNegativeStock or TypeQuarantine or TypeLowStock or TypeSupplierCutoff or TypeStockMismatch
            or TypeExpired or TypeExpirySoon;

    /// <summary>
    /// Folds product-based Stock alerts by (type, product). The identity is stable while any
    /// qualifying source record remains; each type keeps its own item and Count stays one.
    /// </summary>
    private static List<ProblemRow> GroupStockProductItems(IEnumerable<ProblemRow> source, int cutoffDays)
    {
        var items = new List<ProblemRow>();
        var byIdentity = new Dictionary<string, ProblemRow>(StringComparer.Ordinal);

        foreach (var row in source)
        {
            var type = KindOf(row);
            if (!IsProductStockType(type) || row.ProductId <= 0)
            {
                items.Add(row);
                continue;
            }

            var identity = type is TypeExpired or TypeExpirySoon
                ? AlertIdentityKeys.ExpiryProduct(type, row.ProductId)
                : AlertIdentityKeys.StockProduct(type, row.ProductId);
            if (!byIdentity.TryGetValue(identity, out var item))
            {
                row.Count = 1;
                row.ProductIds = new List<int> { row.ProductId };
                row.RecordDetails = new List<string>();
                AppendRecordDetail(row, row, type, cutoffDays);
                row.EntityId = row.ProductId;
                byIdentity.Add(identity, row);
                items.Add(row);
                continue;
            }

            item.Qty += row.Qty;
            item.LastChange = LaterStamp(item.LastChange, row.LastChange);
            if (string.IsNullOrWhiteSpace(item.Name)) item.Name = row.Name;
            if (string.IsNullOrWhiteSpace(item.ProductName)) item.ProductName = row.ProductName;
            AppendRecordDetail(item, row, type, cutoffDays);
            item.Count = 1;
            item.ProductIds = new List<int> { item.ProductId };
        }

        foreach (var item in items)
        {
            var type = KindOf(item);
            var productName = !string.IsNullOrWhiteSpace(item.ProductName)
                ? item.ProductName
                : !string.IsNullOrWhiteSpace(item.Name) ? item.Name : "This medicine";

            if (type == TypeSupplierCutoff)
            {
                item.Title = productName + " · supplier return cutoff";
                item.Detail = string.Join("; ", item.RecordDetails);
            }
            else if (type == TypeStockMismatch)
            {
                item.Title = productName + " has a Stock Take count mismatch";
                item.Detail = string.Join("; ", item.RecordDetails);
            }
        }

        return items;
    }

    private static void AppendRecordDetail(ProblemRow item, ProblemRow source, string type, int cutoffDays)
    {
        if (type == TypeSupplierCutoff)
        {
            var batch = string.IsNullOrWhiteSpace(source.BatchNo) ? "Batch #" + source.EntityId : source.BatchNo;
            item.RecordDetails.Add(batch + ": " + Qty.Format(source.Qty) + " expiring " + ShortDate(source.Date)
                + " (" + source.DaysLeft + " days) - send back by " + LastReturnDay(source.Date, cutoffDays));
        }
        else if (type == TypeStockMismatch)
        {
            var location = string.IsNullOrWhiteSpace(source.BatchNo) ? "Found line" : "Batch " + source.BatchNo;
            var difference = source.DifferenceQty > 0
                ? "+" + Qty.Format(source.DifferenceQty)
                : Qty.Format(source.DifferenceQty);
            var session = string.IsNullOrWhiteSpace(source.StockTakeCode)
                ? "Stock Take #" + source.StockTakeSessionId
                : "Stock Take " + source.StockTakeCode;
            item.RecordDetails.Add(session + " · " + location + ": book " + Qty.Format(source.SystemQty)
                + ", counted " + Qty.Format(source.CountedQty) + " (difference " + difference + ")");
        }
    }

    /// <summary>Builds one product item for one expiry type; the other type never enters its details.</summary>
    private static List<ProblemRow> ExpiryTypeItems(string type, IEnumerable<ProblemRow> source)
    {
        return source
            .GroupBy(row => row.ProductId)
            .Select(group =>
            {
                var batches = group.OrderBy(row => row.Date ?? string.Empty, StringComparer.Ordinal)
                    .ThenBy(row => row.EntityId).ToList();
                var first = batches[0];
                var productName = batches.Select(row => row.ProductName)
                    .FirstOrDefault(name => !string.IsNullOrWhiteSpace(name));
                var productLabel = string.IsNullOrWhiteSpace(productName) ? "This medicine" : productName;
                var batchDetails = string.Join(", ", batches.Select(row =>
                    (row.Name ?? "Batch #" + row.EntityId) + " · " + Qty.Format(row.Qty)));
                var refundPaisa = type == TypeExpired ? batches.Sum(row => row.RefundPaisa) : 0;
                var lastChange = batches.Select(row => row.LastChange)
                    .Aggregate((string?)null, (latest, current) => LaterStamp(latest, current));
                var detail = type == TypeExpired
                    ? (batchDetails.Length == 0 ? "Expired stock" : "Expired: " + batchDetails)
                      + " - write them off or send them back"
                    : batchDetails + " - check the nearest dates and sell in FEFO order";

                return new ProblemRow
                {
                    ExpiryBatches = BatchChoices(type, batches),
                    EntityId = first.ProductId,
                    ProductId = first.ProductId,
                    ProductIds = new List<int> { first.ProductId },
                    ProductName = productName,
                    Name = productLabel,
                    Qty = batches.Sum(row => row.Qty),
                    Date = first.Date,
                    LastChange = lastChange,
                    RefundPaisa = refundPaisa,
                    Type = type,
                    Count = 1,
                    Title = type == TypeExpired
                        ? productLabel + " has expired stock - " + Money.Format(refundPaisa) + " at cost"
                        : productLabel + " is nearing expiry",
                    Detail = detail
                };
            })
            .OrderBy(item => item.Date ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(item => item.ProductId)
            .ToList();
    }

    private static string? LaterStamp(string? first, string? second)
    {
        if (string.IsNullOrWhiteSpace(first)) return second;
        if (string.IsNullOrWhiteSpace(second)) return first;
        return string.CompareOrdinal(first, second) >= 0 ? first : second;
    }

    private static string BatchKey(string type, int id) => $"{type}:batch:{id}";

    private static List<ExpiryAlertBatch> BatchChoices(string type, List<ProblemRow> rows) =>
        rows.Select(b => new ExpiryAlertBatch(BatchKey(type, b.EntityId), $"{b.Name} · {b.Date} (#{b.EntityId})")).ToList();

    private ServiceResult SnoozeExpiryBatch(User user, string type, int batchId, int days, bool reminderOnly)
    {
        if (type is not (TypeExpired or TypeExpirySoon) || (reminderOnly && type != TypeExpirySoon))
            return ServiceResult.Fail("That expiry alert is not a reminder of this type.");
        if (days is not (1 or 5 or 7)) return ServiceResult.Fail("Choose daily, 5 days or 7 days.");
        if (_localState is null) return ServiceResult.Fail("This computer's local alert state is unavailable.");

        try
        {
            var now = _now();
            var band = _settings.ExpiryBands.Level3Days;
            var productId = _db.Snapshot(connection =>
            {
                _db.Sessions.Require(user);
                return _db.QuerySingle<int?>(connection, @"
SELECT b.product_id
FROM batches b JOIN products p ON p.id = b.product_id
WHERE b.id = @batchId AND b.active = 1 AND p.active = 1 AND b.qty_base > 0
  AND IFNULL(b.expiry_date, '') <> ''
  AND ((@type = 'expired' AND julianday(b.expiry_date) < julianday(date(@at)))
    OR (@type = 'expiry_soon' AND julianday(b.expiry_date) - julianday(date(@at)) BETWEEN 0 AND @band));",
                    new { batchId, type, at = Stamp(now), band });
            });

            if (!productId.HasValue || productId.Value <= 0)
                return ServiceResult.Fail("This expiry alert has changed. Refresh and choose it again.");

            _localState.SetSnoozeUntil(AlertIdentityKeys.ExpiryProduct(type, productId.Value), now.AddDays(days));
            return ServiceResult.Success();
        }
        catch (ValidationException exception)
        {
            return ServiceResult.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error($"Expiry batch {batchId} could not be snoozed on this computer.", exception);
            return ServiceResult.Fail("The expiry snooze could not be saved on this computer.");
        }
    }

    private ServiceResult SnoozeExpiryProduct(User user, string type, int productId, int days, bool reminderOnly)
    {
        if (type is not (TypeExpired or TypeExpirySoon) || productId <= 0
            || (reminderOnly && type != TypeExpirySoon))
            return ServiceResult.Fail("That expiry alert is not a reminder of this type.");
        if (days is not (1 or 5 or 7)) return ServiceResult.Fail("Choose daily, 5 days or 7 days.");
        if (_localState is null) return ServiceResult.Fail("This computer's local alert state is unavailable.");

        try
        {
            var now = _now();
            var band = _settings.ExpiryBands.Level3Days;
            var current = _db.Snapshot(connection =>
            {
                _db.Sessions.Require(user);
                return _db.QuerySingle<int?>(connection, @"
SELECT p.id
FROM products p
WHERE p.id = @productId AND p.active = 1
  AND EXISTS (SELECT 1 FROM batches b WHERE b.product_id = p.id AND b.active = 1 AND b.qty_base > 0
                AND IFNULL(b.expiry_date, '') <> ''
                AND ((@type = 'expired' AND julianday(b.expiry_date) < julianday(date(@at)))
                  OR (@type = 'expiry_soon' AND julianday(b.expiry_date) - julianday(date(@at)) BETWEEN 0 AND @band)));",
                    new { productId, type, at = Stamp(now), band });
            });

            if (current is null)
                return ServiceResult.Fail("This expiry alert is no longer active. Refresh and choose it again.");

            _localState.SetSnoozeUntil(AlertIdentityKeys.ExpiryProduct(type, productId), now.AddDays(days));
            return ServiceResult.Success();
        }
        catch (ValidationException exception)
        {
            return ServiceResult.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error($"Expiry alert {type}:{productId} could not be snoozed on this computer.", exception);
            return ServiceResult.Fail("The expiry snooze could not be saved on this computer.");
        }
    }

    /// <summary>
    /// Brings an ended alert back to the board (16.4.4). Owner only. History rows pass their exact
    /// dismissal id so a legacy/current key collision restores the selected episode, not a sibling row.
    /// Omitting it retains the key-latest behavior for existing callers.
    /// </summary>
    public ServiceResult Restore(User? user, string? key, long? dismissalId = null)
    {
        if (user is null || !user.IsOwner)
        {
            return ServiceResult.Fail("Only the owner can bring an alert back.");
        }

        var cleanKey = (key ?? string.Empty).Trim();
        if (cleanKey.Length == 0)
        {
            return ServiceResult.Fail("There is no alert selected.");
        }

        try
        {
            _db.Tx(connection =>
            {
                var ended = _db.QuerySingle<DismissalRow>(connection, @"
SELECT id AS dismissalId, reason
FROM alert_dismissals
WHERE alert_key = @key
  AND (@dismissalId IS NULL OR id = @dismissalId)
  AND (@dismissalId IS NOT NULL OR id = (
      SELECT MAX(candidate.id) FROM alert_dismissals candidate WHERE candidate.alert_key = @key))
  AND restored_at IS NULL
  AND (snooze_until IS NULL OR snooze_until > @now);",
                    new { key = cleanKey, dismissalId, now = Stamp(_now()) });

                if (ended is null)
                {
                    throw new ValidationException("That alert is not ended, so there is nothing to bring back.");
                }

                _db.Execute(connection,
                    "UPDATE alert_dismissals SET restored_at = @at WHERE id = @dismissalId AND alert_key = @key AND restored_at IS NULL;",
                    new { key = cleanKey, dismissalId = ended.DismissalId, at = Clock.Now() });

                _audit.Record(connection, user, "Alerts", "alert_restore", "alert_dismissals", cleanKey,
                    oldValue: $"dismissed: {ended.Reason}", newValue: "active");
            });

            return ServiceResult.Success();
        }
        catch (ValidationException exception)
        {
            return ServiceResult.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error($"Alert {cleanKey} could not be brought back.", exception);
            return ServiceResult.Fail("The alert could not be brought back.");
        }
    }

    /// <summary>
    /// Every reason the owner ever gave, newest first - the "alerts the owner ended" card.
    /// This reads the dismissal table itself, not the live problems: a reason must stay on record
    /// even after the stock is corrected or the quarantine item is decided (16.4.3).
    /// </summary>
    public List<AlertItem> Ended(User? viewer = null)
    {
        try
        {
            using var connection = _db.Open();

            // Legacy marker rows keep their original identity even when a current product dismissal
            // later reuses the same text key. Show those rows alongside the latest current row; the
            // row id passed back by Restore keeps the selected history entry unambiguous.
            var rows = _db.Query<DismissalRow>(connection, @"
SELECT d.id AS dismissalId, d.alert_key AS alertKey, d.alert_type AS alertType, d.entity_id AS entityId,
       d.snooze_until AS snoozeUntil, d.reason, d.user_name AS userName, d.created_at AS createdAt,
       legacy.identity_kind AS legacyKind
FROM alert_dismissals d
LEFT JOIN alert_dismissal_legacy_identity legacy ON legacy.dismissal_id = d.id
WHERE (legacy.dismissal_id IS NOT NULL OR d.id = (
    SELECT MAX(candidate.id) FROM alert_dismissals candidate
    WHERE candidate.alert_key = d.alert_key
      AND NOT EXISTS (
          SELECT 1 FROM alert_dismissal_legacy_identity old
          WHERE old.dismissal_id = candidate.id)))
  AND d.restored_at IS NULL
  AND (d.snooze_until IS NULL OR d.snooze_until > @now)
ORDER BY d.created_at DESC, d.id DESC;", new { now = Stamp(_now()) });

            // The walked-away-drawer alert is owner/manager-only in both the live and ended lists.
            // A caller without a session (internal/tests) retains the unfiltered history view.
            if (viewer is not null && !viewer.CanManage)
                rows.RemoveAll(row => row.AlertType == TypeShiftLeftOpen);

            var items = new List<AlertItem>(rows.Count);

            foreach (var row in rows)
            {
                items.Add(new AlertItem
                {
                    Key = row.AlertKey,
                    Type = row.AlertType,
                    EntityId = row.EntityId ?? 0,
                    DismissalId = row.DismissalId,
                    Title = EndedTitle(connection, row),
                    // D-150 ended "owner only", so a flat "ended by the owner" is now a false sentence
                    // for a permitted person's dismissal. The row already carries the real name in
                    // EndedBy; this line must not contradict it.
                    Detail = string.IsNullOrWhiteSpace(row.UserName) ? "ended" : "ended by " + row.UserName,
                    Ended = true,
                    Reason = row.Reason,
                    EndedBy = row.UserName,
                    EndedAt = ShortDate(row.CreatedAt)
                });
            }

            return items;
        }
        catch (Exception exception)
        {
            _log.Error("The ended alerts could not be listed.", exception);
            return new List<AlertItem>();
        }
    }

    private string EndedTitle(Microsoft.Data.Sqlite.SqliteConnection connection, DismissalRow row)
    {
        string? title = row.LegacyKind switch
        {
            "lowstock_group" => row.EntityId is int count && count > 0
                ? $"Legacy low-stock group ({count} product(s))"
                : "Legacy low-stock group",
            "quarantine_return" => LegacyQuarantineName(connection, row.EntityId),
            "expired_group" or "expiry_legacy" => LegacyExpiryName(connection, row),
            "supplier_cutoff_batch" => LegacySupplierCutoffName(connection, row.EntityId),
            _ => null
        };

        if (string.IsNullOrWhiteSpace(title))
        {
            title = row.AlertType == TypeSupplierCutoff && row.SnoozeUntil is not null
                ? NameOf(connection, TypeSupplierCutoff, row.EntityId)
                : TryExpiryBatchId(row.AlertKey, row.AlertType, out var batchId)
                    ? BatchNameOf(connection, batchId)
                    : NameOf(connection, row.AlertType, row.EntityId);
        }

        if (string.IsNullOrWhiteSpace(title))
        {
            title = string.IsNullOrWhiteSpace(row.AlertType) ? "Alert history" : row.AlertType + " alert";
        }

        return row.SnoozeUntil is null ? title : title + " · until " + row.SnoozeUntil;
    }

    private string LegacyQuarantineName(Microsoft.Data.Sqlite.SqliteConnection connection, int? returnId)
    {
        if (returnId is not int id || id <= 0) return "Legacy quarantine return";

        var product = _db.QuerySingle<string>(connection, @"
SELECT COALESCE(NULLIF(TRIM(s.name_snapshot), ''), NULLIF(TRIM(p.name), ''))
FROM sale_returns r
LEFT JOIN sale_items s ON s.id = r.sale_item_id
LEFT JOIN products p ON p.id = r.product_id
WHERE r.id = @id;", new { id });

        return string.IsNullOrWhiteSpace(product)
            ? $"Legacy quarantine return #{id}"
            : product + $" · legacy return #{id}";
    }

    private string LegacySupplierCutoffName(Microsoft.Data.Sqlite.SqliteConnection connection, int? batchId)
    {
        if (batchId is not int id || id <= 0) return "Legacy supplier-cutoff batch";
        var name = BatchNameOf(connection, id);
        return string.IsNullOrWhiteSpace(name) ? $"Legacy supplier-cutoff batch #{id}" : name + " · legacy cutoff";
    }

    private string LegacyExpiryName(Microsoft.Data.Sqlite.SqliteConnection connection, DismissalRow row)
    {
        if (TryExpiryBatchId(row.AlertKey, row.AlertType, out var batchId))
        {
            var batchName = BatchNameOf(connection, batchId);
            if (!string.IsNullOrWhiteSpace(batchName)) return batchName;
            return $"Legacy {row.AlertType} batch #{batchId}";
        }

        var label = row.AlertType == TypeExpired ? "Legacy expired-stock group" : "Legacy near-expiry group";
        return row.EntityId is int count && count > 0 ? $"{label} ({count} batch(es))" : label;
    }

    private bool TryExpiryBatchId(string key, string type, out int batchId)
    {
        batchId = 0;
        if (type is not (TypeExpired or TypeExpirySoon)
            || !key.StartsWith(type + ":batch:", StringComparison.Ordinal))
        {
            return false;
        }

        var (parsedType, parsedId) = SplitKey(key);
        if (parsedType != type || parsedId <= 0 || !string.Equals(key, BatchKey(type, parsedId), StringComparison.Ordinal))
            return false;

        batchId = parsedId;
        return true;
    }

    private string BatchNameOf(Microsoft.Data.Sqlite.SqliteConnection connection, int batchId) =>
        _db.QuerySingle<string>(connection, @"
SELECT p.name || ' - ' || b.batch_no FROM batches b
JOIN products p ON p.id = b.product_id WHERE b.id = @id;", new { id = batchId }) ?? string.Empty;

    private string NameOf(Microsoft.Data.Sqlite.SqliteConnection connection, string? type, int? entityId)
    {
        if (entityId is not int id)
        {
            return string.Empty;
        }

        return type switch
        {
            TypeNegativeStock or TypeLowStock or TypeQuarantine or TypeExpired or TypeExpirySoon
                or TypeSupplierCutoff or TypeStockMismatch => _db.QuerySingle<string>(connection,
                    "SELECT name FROM products WHERE id = @id;", new { id }) ?? string.Empty,
            TypeProvisional or TypeProvisionalLinked => _db.QuerySingle<string>(connection,
                "SELECT 'No-bill return ' || code FROM provisional_returns WHERE id = @id;", new { id }) ?? string.Empty,
            TypeShiftOpeningDifference or TypeShiftClosingDifference => "Shift #" + id,
            TypeShiftLeftOpen => _db.QuerySingle<string>(connection, @"
SELECT 'Shift #' || shift_id || ' - ' || user_name
FROM shift_leave_records WHERE id = @id;", new { id }) ?? "Drawer left unattended",
            _ => string.Empty
        };
    }

    private static (string? Type, int EntityId) SplitKey(string key)
    {
        var parts = key.Split(':');
        if (parts.Length == 3 && parts[0] == TypeSupplierCutoff && parts[1] == "product"
            && int.TryParse(parts[2], out var supplierProductId) && supplierProductId > 0
            && string.Equals(key, AlertIdentityKeys.StockProduct(TypeSupplierCutoff, supplierProductId), StringComparison.Ordinal))
            return (TypeSupplierCutoff, supplierProductId);

        var batch = key.Split(':');
        if (batch.Length == 3 && batch[0] is (TypeExpired or TypeExpirySoon) && batch[1] == "batch"
            && int.TryParse(batch[2], out var id) && id > 0 && key == BatchKey(batch[0], id)) return (batch[0], id);
        var legacyParts = key.Split(':', 2, StringSplitOptions.TrimEntries);
        if (legacyParts.Length != 2 || !int.TryParse(legacyParts[1], out var entityId))
        {
            return (null, 0);
        }

        return legacyParts[0] switch
        {
            TypeNegativeStock => (TypeNegativeStock, entityId),
            TypeQuarantine => (TypeQuarantine, entityId),
            TypeProvisional => (TypeProvisional, entityId),
            TypeProvisionalLinked => (TypeProvisionalLinked, entityId),
            TypeSupplierCutoff => (TypeSupplierCutoff, entityId),
            TypeShiftOpen => (TypeShiftOpen, entityId),
            TypeLowStock => (TypeLowStock, entityId),
            TypeExpired => (TypeExpired, entityId),
            TypeExpirySoon => (TypeExpirySoon, entityId),
            TypeStockMismatch => (TypeStockMismatch, entityId),
            TypeShiftOpeningDifference => (TypeShiftOpeningDifference, entityId),
            TypeShiftClosingDifference => (TypeShiftClosingDifference, entityId),
            TypeShiftLeftOpen => (TypeShiftLeftOpen, entityId),
            _ => (null, 0)
        };
    }

    /// <summary>
    /// Which of the three lists a row belongs to. A medicine with minus stock is red. Goods in
    /// quarantine need a decision. A no-bill return is red until the bill is attached and becomes
    /// a green confirmation reminder afterwards, because the money question is then waiting for review (15.5.4).
    /// </summary>
    private static string KindOf(ProblemRow problem)
    {
        // A query that knows its own kind says so; the older lists are still read from their fields
        // because a no-bill return's colour depends on its status.
        if (!string.IsNullOrWhiteSpace(problem.Type))
        {
            return problem.Type!;
        }

        if (!string.IsNullOrWhiteSpace(problem.Status))
        {
            return string.Equals(problem.Status, "linked", StringComparison.OrdinalIgnoreCase)
                ? TypeProvisionalLinked
                : TypeProvisional;
        }

        return string.IsNullOrWhiteSpace(problem.QCode) ? TypeNegativeStock : TypeQuarantine;
    }

    private static string DetailOf(ProblemRow problem, string kind, int cutoffDays)
    {
        if (kind == TypeProvisionalLinked)
        {
            var bill = string.IsNullOrWhiteSpace(problem.QCode) ? "(unknown)" : problem.QCode;

            if (problem.LinkedExpectedPaisa is null)
            {
                return "bill " + bill + " attached before line reconciliation - attach the same bill " +
                       "again on the No bill (PR) page before another return";
            }

            var variance = problem.RefundPaisa - problem.LinkedExpectedPaisa.Value;
            if (variance != 0 || (problem.LinkedUnallocatedPaisa ?? 0) > 0)
            {
                return "bill " + bill + " attached - PR refund differs from the returned quantities' " +
                       "bill value by " + Money.Format(Math.Abs(variance)) +
                       "; check the reconciliation, then end this alert";
            }

            return "bill " + bill + " attached - confirm it is the right bill, then end this alert";
        }

        if (kind is TypeShiftOpeningDifference or TypeShiftClosingDifference)
        {
            var opening = kind == TypeShiftOpeningDifference;
            var difference = problem.AmountPaisa - problem.BaselinePaisa;
            var baseline = opening ? "previous counted" : "expected";
            var reason = string.IsNullOrWhiteSpace(problem.Note) ? "(not recorded)" : problem.Note;

            return (opening ? "opening " : "counted ") + Money.Format(problem.AmountPaisa) +
                   "; " + baseline + " " + Money.Format(problem.BaselinePaisa) +
                   "; " + ShiftWords.Difference(difference) + "; reason: " + reason +
                   ". Review shift #" + problem.EntityId + " - no automatic payment or drawer adjustment was made";
        }

        return kind switch
        {
            TypeSupplierCutoff =>
                Qty.Format(problem.Qty) + " expiring " + ShortDate(problem.Date) + " (" + problem.DaysLeft +
                " days) - send it back by " + LastReturnDay(problem.Date, cutoffDays) +
                ", after that the supplier may refuse it",
            TypeQuarantine =>
                Qty.Format(problem.Qty) + " in quarantine since " + ShortDate(problem.LastChange) +
                " - decide: back in stock, damaged, or sold",
            TypeProvisional =>
                Money.Format(problem.RefundPaisa) + " refunded on " + ShortDate(problem.Date) +
                " with no bill - attach the bill",
            TypeShiftOpen =>
                "opened " + ShortDate(problem.Date) + " by " + (problem.Name ?? "someone") +
                " - count the drawer and close it on the Shift (galla) page",
            TypeShiftLeftOpen =>
                (problem.Name ?? "someone") + " left the drawer at " + ShortDate(problem.Date) +
                " (" + DoorWords(problem.Status) + ") - " + Money.Format(problem.AmountPaisa) +
                " was expected; take it over on the Shift (galla) page, or end this alert with a reason",
            _ => "stock " + Qty.Format(problem.Qty) + " - fix by a stock count or a purchase"
        };
    }

    /// <summary>The door in the owner's words - the same four the leave record stores.</summary>
    private static string DoorWords(string? door) => door switch
    {
        ShiftLeaveRecord.DoorLogout => "signed out",
        ShiftLeaveRecord.DoorClose => "closed the app",
        ShiftLeaveRecord.DoorLoginWindow => "closed the sign-in window",
        ShiftLeaveRecord.DoorCrash => "no sign-out (crash or power cut)",
        _ => "left open"
    };

    /// <summary>The last day the supplier still takes this batch back: expiry minus the cutoff.</summary>
    private static string LastReturnDay(string? expiryDate, int cutoffDays)
    {
        if (string.IsNullOrWhiteSpace(expiryDate) ||
            !DateTime.TryParse(expiryDate, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var date))
        {
            return "the cutoff";
        }

        return date.AddDays(-cutoffDays).ToString("yyyy-MM-dd",
            System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Did the situation move after the owner ended it? Then the episode is a new one.</summary>
    private static bool MovedSince(string? lastChange, string? dismissedAt) =>
        !string.IsNullOrWhiteSpace(lastChange)
        && !string.IsNullOrWhiteSpace(dismissedAt)
        && string.CompareOrdinal(lastChange, dismissedAt) > 0;

    private static string ShortDate(string? raw) =>
        raw is { Length: >= 16 } ? raw[..16] : raw ?? string.Empty;

    private sealed class ProblemRow
    {
        public List<ExpiryAlertBatch> ExpiryBatches { get; set; } = new();
        public List<string> RecordDetails { get; set; } = new();
        public int EntityId { get; set; }
        public int SourceId { get; set; }

        /// <summary>The medicine behind the row; 0 when the query has no single product.</summary>
        public int ProductId { get; set; }

        /// <summary>One product id for a product-based Stock alert item.</summary>
        public List<int> ProductIds { get; set; } = new();

        public string? Name { get; set; }
        public string? ProductName { get; set; }
        public string? BatchNo { get; set; }
        public double Qty { get; set; }
        public double SystemQty { get; set; }
        public double CountedQty { get; set; }
        public double DifferenceQty { get; set; }
        public int StockTakeSessionId { get; set; }
        public string? StockTakeCode { get; set; }

        /// <summary>The product's own reorder level, for the one-line-per-medicine low-stock row.</summary>
        public double ReorderQty { get; set; }

        public string? LastChange { get; set; }
        public string? QCode { get; set; }
        public string? Date { get; set; }
        public string? Status { get; set; }
        public long RefundPaisa { get; set; }
        public long? LinkedExpectedPaisa { get; set; }
        public long? LinkedUnallocatedPaisa { get; set; }

        /// <summary>Shift actual/opening cash and the previous-counted/expected baseline.</summary>
        public long AmountPaisa { get; set; }
        public long BaselinePaisa { get; set; }
        public string? Note { get; set; }

        /// <summary>Set only by a query that already knows its kind.</summary>
        public string? Type { get; set; }

        /// <summary>Days until expiry - only the supplier-cutoff query fills it.</summary>
        public int DaysLeft { get; set; }

        /// <summary>Set by a product-level Stock alert: its own headline.</summary>
        public string? Title { get; set; }

        /// <summary>Set by a product-level Stock alert: its detail sentence.</summary>
        public string? Detail { get; set; }

        /// <summary>Number of actionable items for this identity, never the number of source rows.</summary>
        public int Count { get; set; } = 1;
    }

    private sealed class DismissalRow
    {
        public long DismissalId { get; set; }
        public string? SnoozeUntil { get; set; }
        public string? LegacyKind { get; set; }
        public string AlertKey { get; set; } = string.Empty;

        public string AlertType { get; set; } = string.Empty;

        public int? EntityId { get; set; }

        public string Reason { get; set; } = string.Empty;

        public string? UserName { get; set; }

        public string? CreatedAt { get; set; }
    }
}
