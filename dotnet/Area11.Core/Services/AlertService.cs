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
///     cutoff (three months before expiry by default), so the shop must act now or keep it (§9.3.6);
///   • a shelf at or below its reorder level - folded into ONE line, not one line per medicine;
///   • a batch already **expired** and still on the shelf - also one folded line;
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

    /// <summary>A shelf at or below its reorder level, folded into ONE alert (serious).</summary>
    public const string TypeLowStock = "lowstock";

    /// <summary>Batches already past their expiry date that are still on the shelf (serious).</summary>
    public const string TypeExpired = "expired";

    /// <summary>Coming expiry inside the owner's nearest band: an ordinary green reminder.</summary>
    public const string TypeExpirySoon = "expiry_soon";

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

    private readonly Func<DateTime> _now;
    private static string Stamp(DateTime time) => time.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);

    public AlertService(Database db, SettingsService settings, AuditService audit,
        PermissionService permissions, LogService log, Func<DateTime>? now = null)
    {
        _now = now ?? (() => TimeSource.Now);
        _db = db;
        _settings = settings;
        _audit = audit;
        _permissions = permissions;
        _log = log;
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
SELECT r.id AS entityId, IFNULL(s.product_id, 0) AS productId,
       s.name_snapshot AS name, r.qty_base AS qty, r.created_at AS lastChange,
       r.qcode AS qcode, r.date AS date
FROM sale_returns r
LEFT JOIN sale_items s ON s.id = r.sale_item_id
WHERE r.disposition = 'quarantine'
ORDER BY r.created_at DESC;"));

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
SELECT b.id AS entityId, p.id AS productId, p.name || ' - ' || b.batch_no AS name, b.qty_base AS qty,
       b.expiry_date AS date, 'supplier_cutoff' AS type,
       CAST(julianday(b.expiry_date) - julianday(date('now','localtime')) AS INTEGER) AS daysLeft
FROM batches b
JOIN products p ON p.id = b.product_id
WHERE p.active = 1 AND b.active = 1 AND b.qty_base > 0
  AND IFNULL(b.expiry_date, '') <> ''
  AND julianday(b.expiry_date) - julianday(date('now','localtime')) BETWEEN @cutoff AND @alert
ORDER BY b.expiry_date ASC, p.name COLLATE NOCASE;",
                    new { cutoff = cutoffDays, alert = alertDays }));
            }

            // ---- a shelf running out: one line per medicine (serious) ----
            // Roman III (owner, Dec 2026). This used to be ONE folded line whose key carried the
            // count of low shelves. Buying a single medicine changed that count, the key changed
            // with it, and the old dismissal stopped matching - so putting one alert away looked
            // as if it had put every low shelf away, and clearing one shelf silently retired the
            // record of the others. One line per medicine fixes the cause rather than the symptom:
            // the key is now the product's own id, exactly like expiry_soon uses the batch id.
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

            var asOf = Stamp(_now());
            var dismissals = _db.Query<DismissalRow>(connection, @"
SELECT alert_key AS alertKey, alert_type AS alertType, entity_id AS entityId,
       snooze_until AS snoozeUntil, reason, user_name AS userName, created_at AS createdAt
FROM alert_dismissals
WHERE id IN (SELECT MAX(id) FROM alert_dismissals GROUP BY alert_key) AND restored_at IS NULL
  AND (snooze_until IS NULL OR snooze_until > @now);", new { now = asOf })
                .ToDictionary(row => row.AlertKey, StringComparer.Ordinal);

            var report = new AlertReport
            {
                NextSnoozeUntil = dismissals.Values.Where(r => r.SnoozeUntil != null)
                    .Select(r => r.SnoozeUntil).OrderBy(stamp => stamp, StringComparer.Ordinal).FirstOrDefault()
            };

            // ---- goods already past their date and still on the shelf (serious) ----
            var expired = _db.Query<ProblemRow>(connection, @"
SELECT b.id AS entityId, p.id AS productId, p.name || ' - ' || b.batch_no AS name, b.qty_base AS qty,
       b.expiry_date AS date, CAST(b.qty_base * b.cost_paisa AS INTEGER) AS refundPaisa
FROM batches b
JOIN products p ON p.id = b.product_id
WHERE p.active = 1 AND b.active = 1 AND b.qty_base > 0
  AND IFNULL(b.expiry_date, '') <> ''
  AND b.expiry_date < date(@today)
ORDER BY b.expiry_date ASC, p.name COLLATE NOCASE, b.id;", new { today = asOf });

            expired.RemoveAll(b => dismissals.ContainsKey(BatchKey(TypeExpired, b.EntityId)));
            if (expired.Count > 0)
            {
                var money = expired.Sum(row => row.RefundPaisa);
                var names = string.Join(", ", expired.Take(3).Select(row => row.Name).Where(name => !string.IsNullOrWhiteSpace(name)));

                problems.Add(new ProblemRow
                {
                    ExpiryBatches = BatchChoices(TypeExpired, expired),
                    EntityId = expired.Count,
                    ProductId = expired[0].ProductId,          // the nearest expired batch
                    ProductIds = Distinct(expired),
                    Count = expired.Count,
                    Type = TypeExpired,
                    Title = expired.Count + (expired.Count == 1 ? " batch has" : " batches have")
                            + " expired - " + Money.Format(money) + " at cost",
                    Detail = (names.Length > 0 ? names : string.Empty)
                             + (expired.Count > 3 ? " and " + (expired.Count - 3) + " more" : string.Empty)
                             + " - write them off or send them back"
                });
            }

            // ---- batches nearing expiry: an ordinary green reminder, not a financial adjustment ----
            var expiryDays = _settings.ExpiryBands.Level3Days;
            var nearingExpiry = _db.Query<ProblemRow>(connection, @"
SELECT b.id AS entityId, p.id AS productId, p.name || ' - ' || b.batch_no AS name, b.qty_base AS qty,
       b.expiry_date AS date, 'expiry_soon' AS type,
       CAST(julianday(b.expiry_date) - julianday(date(@today)) AS INTEGER) AS daysLeft
FROM batches b
JOIN products p ON p.id = b.product_id
WHERE p.active = 1 AND b.active = 1 AND b.qty_base > 0
  AND IFNULL(b.expiry_date, '') <> ''
  AND julianday(b.expiry_date) - julianday(date(@today)) BETWEEN 0 AND @days
ORDER BY b.expiry_date ASC, p.name COLLATE NOCASE;", new { days = expiryDays, today = asOf });

            nearingExpiry.RemoveAll(b => dismissals.ContainsKey(BatchKey(TypeExpirySoon, b.EntityId)));
            if (nearingExpiry.Count > 0)
            {
                var names = string.Join(", ", nearingExpiry.Take(3).Select(row => row.Name)
                    .Where(name => !string.IsNullOrWhiteSpace(name)));
                problems.Add(new ProblemRow
                {
                    ExpiryBatches = BatchChoices(TypeExpirySoon, nearingExpiry),
                    EntityId = nearingExpiry.Count,
                    ProductId = nearingExpiry[0].ProductId,    // the nearest date, FEFO order
                    ProductIds = Distinct(nearingExpiry),
                    Count = nearingExpiry.Count,
                    Type = TypeExpirySoon,
                    Title = nearingExpiry.Count + (nearingExpiry.Count == 1 ? " batch is" : " batches are") +
                            " nearing expiry",
                    Detail = names + (nearingExpiry.Count > 3 ? " and more" : string.Empty) +
                             " - check the nearest dates and sell in FEFO order"
                });
            }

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

            foreach (var problem in problems)
            {
                var kind = KindOf(problem);
                var key = problem.ExpiryBatches.Count switch
                {
                    0 => kind + ":" + problem.EntityId.ToString(),
                    1 => problem.ExpiryBatches[0].Key,
                    _ => kind + ":group" // selection only; not accepted by either write door
                };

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
                    ExpiryBatches = problem.ExpiryBatches,
                    StockLevel = AlertItem.ShelfLevel(kind, problem.Qty),
                    EntityId = problem.EntityId,
                    ProductId = problem.ProductId,
                    Title = !string.IsNullOrWhiteSpace(problem.Title)
                        ? problem.Title!
                        : string.IsNullOrWhiteSpace(problem.Name) ? "(unknown medicine)" : problem.Name!,
                    Detail = !string.IsNullOrWhiteSpace(problem.Detail)
                        ? problem.Detail!
                        : DetailOf(problem, kind, cutoffDays),

                    // A folded line must keep its own number: the title says "2 medicines", and a row
                    // that says Count = 1 while the title says 2 is the kind of small lie that makes
                    // the operator stop trusting the screen.
                    Count = problem.Count,

                    // Every medicine behind a folded line, worst first; one id for a single line and
                    // none for a cash/no-bill line.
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
            return SnoozeBatch(user, type, entityId, cleanReason, snoozeDays, "alert_dismiss");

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
    /// Puts a **reminder** away - the light door (D-50). Any signed-in person may do it, with no
    /// reason typed, because a reminder blocks nobody: the drawer is still open on the Shift page and
    /// the bill is still attached; only the sentence in the bell disappears.
    ///
    /// It refuses any key that is **not** a reminder. That guard is the whole safety of this method:
    /// without it, the light door would became a way for a cashier to silence "stock is minus".
    /// The row goes into the same `alert_dismissals` table, so the history shows who put it away.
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
            return SnoozeBatch(user, type, entityId, "seen by " + user.Name, snoozeDays, "alert_seen");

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

                        // The reason column is NOT NULL, and it should say plainly that nobody wrote
                        // one: this is a "seen it" tick, not a decision about money.
                        reason = "seen by " + user.Name,
                        userId = user.Id,
                        userName = user.Name,
                        at = Clock.Now()
                    });

                _audit.Record(connection, user, "Alerts", "alert_seen", "alert_dismissals", cleanKey,
                    oldValue: "active", newValue: "reminder closed");
            });

            return ServiceResult.Success();
        }
        catch (Exception exception)
        {
            _log.Error($"Reminder {cleanKey} could not be closed.", exception);
            return ServiceResult.Fail("The reminder could not be closed.");
        }
    }

    public const int DefaultSnoozeDays = 5;
    private static string BatchKey(string type, int id) => $"{type}:batch:{id}";

    private static List<ExpiryAlertBatch> BatchChoices(string type, List<ProblemRow> rows) =>
        rows.Select(b => new ExpiryAlertBatch(BatchKey(type, b.EntityId), $"{b.Name} · {b.Date} (#{b.EntityId})")).ToList();

    private ServiceResult SnoozeBatch(User user, string type, int id, string reason, int days, string action)
    {
        if (days is not (1 or 5 or 7)) return ServiceResult.Fail("Choose daily, 5 days or 7 days.");
        var key = BatchKey(type, id);
        try
        {
            var band = _settings.ExpiryBands.Level3Days;
            _db.Tx(connection =>
            {
                _db.Sessions.Require(user);
                var now = _now();
                var at = Stamp(now);
                var until = Stamp(now.AddDays(days));
                // Recheck the shelf, band and latest occurrence under the write lock. A stale
                // selection cannot extend another counter's snooze or quiet a now-expired batch.
                var written = _db.Execute(connection, @"
INSERT INTO alert_dismissals(alert_key, alert_type, entity_id, reason, user_id, user_name, created_at, snooze_until)
SELECT @key, @type, b.id, @reason, @userId, @name, @at, @until
FROM batches b JOIN products p ON p.id = b.product_id
WHERE b.id = @id AND b.active = 1 AND p.active = 1 AND b.qty_base > 0 AND
 ((@type = 'expired' AND julianday(b.expiry_date) < julianday(date(@at))) OR
  (@type = 'expiry_soon' AND julianday(b.expiry_date) - julianday(date(@at)) BETWEEN 0 AND @band))
 AND NOT EXISTS (SELECT 1 FROM alert_dismissals WHERE id =
   (SELECT MAX(id) FROM alert_dismissals WHERE alert_key = @key) AND restored_at IS NULL AND snooze_until > @at);",
                    new { key, type, reason, userId = user.Id, name = user.Name, at, until, id, band });
                if (written != 1) throw new ValidationException("This batch alert has changed. Refresh and choose it again.");
                _audit.Record(connection, user, "Alerts", action, "alert_dismissals", key,
                    oldValue: "active", newValue: $"snoozed until {until}: {reason}");
            });
            return ServiceResult.Success();
        }
        catch (ValidationException ex) { return ServiceResult.Fail(ex.Message); }
        catch (Exception ex)
        {
            _log.Error("Could not snooze " + key, ex);
            return ServiceResult.Fail("The batch could not be snoozed.");
        }
    }

    /// <summary>Brings an ended alert back to the board (16.4.4). Owner only.</summary>
    public ServiceResult Restore(User? user, string? key)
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
                var reason = _db.QuerySingle<string>(connection,
                    "SELECT reason FROM alert_dismissals WHERE id = (SELECT MAX(id) FROM alert_dismissals WHERE alert_key = @key) AND restored_at IS NULL AND (snooze_until IS NULL OR snooze_until > @now);", new { key = cleanKey, now = Stamp(_now()) });

                if (reason is null)
                {
                    throw new ValidationException("That alert is not ended, so there is nothing to bring back.");
                }

                _db.Execute(connection, "UPDATE alert_dismissals SET restored_at = @at WHERE id = (SELECT MAX(id) FROM alert_dismissals WHERE alert_key = @key) AND restored_at IS NULL;", new { key = cleanKey, at = Clock.Now() });

                _audit.Record(connection, user, "Alerts", "alert_restore", "alert_dismissals", cleanKey,
                    oldValue: $"dismissed: {reason}", newValue: "active");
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
    public List<AlertItem> Ended()
    {
        try
        {
            using var connection = _db.Open();

            var rows = _db.Query<DismissalRow>(connection, @"
SELECT alert_key AS alertKey, alert_type AS alertType, entity_id AS entityId,
       snooze_until AS snoozeUntil, reason, user_name AS userName, created_at AS createdAt
FROM alert_dismissals
WHERE id IN (SELECT MAX(id) FROM alert_dismissals GROUP BY alert_key) AND restored_at IS NULL
AND (snooze_until IS NULL OR snooze_until > @now)
ORDER BY created_at DESC, id DESC;", new { now = Stamp(_now()) });

            var items = new List<AlertItem>(rows.Count);

            foreach (var row in rows)
            {
                items.Add(new AlertItem
                {
                    Key = row.AlertKey,
                    Type = row.AlertType,
                    EntityId = row.EntityId ?? 0,
                    Title = row.SnoozeUntil != null
                        ? NameOf(connection, TypeSupplierCutoff, row.EntityId) + " · until " + row.SnoozeUntil
                        : NameOf(connection, row.AlertType, row.EntityId),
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

    private string NameOf(Microsoft.Data.Sqlite.SqliteConnection connection, string? type, int? entityId)
    {
        if (entityId is not int id)
        {
            return string.Empty;
        }

        return type switch
        {
            TypeNegativeStock => _db.QuerySingle<string>(connection,
                "SELECT name FROM products WHERE id = @id;", new { id }) ?? string.Empty,
            TypeQuarantine => _db.QuerySingle<string>(connection, @"
SELECT s.name_snapshot FROM sale_returns r
LEFT JOIN sale_items s ON s.id = r.sale_item_id
WHERE r.id = @id;", new { id }) ?? string.Empty,
            TypeSupplierCutoff => _db.QuerySingle<string>(connection, @"
SELECT p.name || ' - ' || b.batch_no FROM batches b
JOIN products p ON p.id = b.product_id WHERE b.id = @id;", new { id }) ?? string.Empty,
            TypeProvisional or TypeProvisionalLinked => _db.QuerySingle<string>(connection,
                "SELECT 'No-bill return ' || code FROM provisional_returns WHERE id = @id;", new { id }) ?? string.Empty,
            TypeShiftOpeningDifference or TypeShiftClosingDifference => "Shift #" + id,
            _ => string.Empty
        };
    }

    private static (string? Type, int EntityId) SplitKey(string key)
    {
        var batch = key.Split(':');
        if (batch.Length == 3 && batch[0] is (TypeExpired or TypeExpirySoon) && batch[1] == "batch"
            && int.TryParse(batch[2], out var id) && id > 0 && key == BatchKey(batch[0], id)) return (batch[0], id);
        var parts = key.Split(':', 2, StringSplitOptions.TrimEntries);
        if (parts.Length != 2 || !int.TryParse(parts[1], out var entityId))
        {
            return (null, 0);
        }

        return parts[0] switch
        {
            TypeNegativeStock => (TypeNegativeStock, entityId),
            TypeQuarantine => (TypeQuarantine, entityId),
            TypeProvisional => (TypeProvisional, entityId),
            TypeProvisionalLinked => (TypeProvisionalLinked, entityId),
            TypeSupplierCutoff => (TypeSupplierCutoff, entityId),
            TypeShiftOpen => (TypeShiftOpen, entityId),
            TypeLowStock => (TypeLowStock, entityId),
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

    /// <summary>
    /// The medicines of a folded line, in the order the query already put them (worst shelf first,
    /// nearest date first), with duplicates removed. A batch list can name one medicine twice
    /// (two batches), and the Products page must not be told to highlight the same row twice.
    /// </summary>
    private static List<int> Distinct(IEnumerable<ProblemRow> rows) =>
        rows.Select(row => row.ProductId)
            .Where(id => id > 0)
            .Distinct()
            .ToList();

    private sealed class ProblemRow
    {
        public List<ExpiryAlertBatch> ExpiryBatches { get; set; } = new();
        public int EntityId { get; set; }

        /// <summary>The medicine behind the row; 0 when the query has no single product.</summary>
        public int ProductId { get; set; }

        /// <summary>
        /// Every medicine a folded line stands for, worst first. Filled only where several rows are
        /// folded into one alert (running out, expired, nearing expiry); the other lists leave it
        /// empty because one row is one medicine. Never read from SQL - it is filled in code after
        /// the query (the mapper ignores any column it does not know).
        /// </summary>
        public List<int> ProductIds { get; set; } = new();

        public string? Name { get; set; }

        public double Qty { get; set; }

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

        /// <summary>Set only by a query that already knows its kind (the supplier cutoff).</summary>
        public string? Type { get; set; }

        /// <summary>Days until expiry - only the supplier-cutoff query fills it.</summary>
        public int DaysLeft { get; set; }

        /// <summary>Set by a folded alert (a shelf running out, batches expired): its own headline.</summary>
        public string? Title { get; set; }

        /// <summary>Set by a folded alert: the sentence under the headline.</summary>
        public string? Detail { get; set; }

        /// <summary>How many rows were folded into this one line (1 for a single row).</summary>
        public int Count { get; set; } = 1;
    }

    private sealed class DismissalRow
    {
        public string? SnoozeUntil { get; set; }
        public string AlertKey { get; set; } = string.Empty;

        public string AlertType { get; set; } = string.Empty;

        public int? EntityId { get; set; }

        public string Reason { get; set; } = string.Empty;

        public string? UserName { get; set; }

        public string? CreatedAt { get; set; }
    }
}
