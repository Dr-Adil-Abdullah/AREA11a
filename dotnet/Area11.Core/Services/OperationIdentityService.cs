using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;

namespace Area11.Core.Services;

/// <summary>
/// Durable operation identity (حصہ ۳). One logical request — one durable identity, bound to the
/// shop and to the exact content of the request — so a write can never succeed twice just because
/// the answer was lost, the app was closed, or the operator pressed again.
///
/// Two separate transactions are deliberate:
///   Tx A commits the pending identity FIRST, in the shop's own database.
///   Tx B performs the business write AND flips the same row to committed, atomically.
/// A crash between them leaves a pending row; the next app start marks it unknown. Unknown rows
/// are never retried silently — the owner verifies first, then the row is closed (resolved or
/// failed) through <see cref="ResolveVerified"/>.
///
/// Statuses: pending (this run, in flight) · committed (written, result stored) · unknown
/// (interrupted by an app stop, not verified) · failed (a rollback was observed; safe to retry)
/// · resolved (the owner verified the interrupted request; never retried automatically).
/// Nothing in this table is ever deleted.
/// </summary>
public sealed class OperationIdentityService
{
    /// <summary>Settings key holding this shop's own durable identity. Generated once, never changed.</summary>
    public const string ShopKeyName = "shop.instance_id";

    /// <summary>Operation kind for the wired exemplar page of Portion 3.</summary>
    public const string OperationProductCreate = "product.create";

    /// <summary>Operation kinds for the direct money routes wired in Portion 4 (حصہ ۴).</summary>
    public const string OperationReturnCreate = "return.create";
    public const string OperationProvisionalReturnCreate = "provisional.return.create";
    public const string OperationCollectionCreate = "collection.create";
    public const string OperationSupplierPaymentCreate = "payment.create";
    public const string OperationExpenseCreate = "expense.create";
    public const string OperationDrawingCreate = "drawing.create";

    /// <summary>
    /// Portion 3, third routed write: the counter bill. A bill is the one write where a lost answer
    /// costs the shop twice - once in stock, once in money - so it carries the same durable identity
    /// as the money routes above.
    /// </summary>
    public const string OperationSaleCreate = "sale.create";

    public const string OperationPurchaseCreate = "purchase.create";
    public const string OperationStockTakeApply = "stocktake.apply";

    /// <summary>
    /// Part 6 (حصہ ۶): moving money from one wallet to another. Two halves and a fee are written
    /// under one id, so a lost answer would otherwise be the worst kind - money gone from one wallet
    /// with nothing arriving in the other. The same durable identity as the money routes above.
    /// </summary>
    public const string OperationOnlineTransferCreate = "online.transfer";

    /// <summary>Operation kinds for verified Safe cash and drawer-movement records.</summary>
    public const string OperationSafeOpeningCreate = "safe.opening.create";
    public const string OperationSafeVarianceCount = "safe.variance.count";
    public const string OperationSafeVarianceResolve = "safe.variance.resolve";
    public const string OperationCashMovementCreate = "cash.movement.create";

    /// <summary>
    /// The one question the startup verification shows for an interrupted operation, in the
    /// shop's own words. The owner answers yes/no per interrupted request; an unknown kind
    /// keeps the generic wording so a new route can never masquerade as an old one.
    /// </summary>
    public static string VerificationQuestion(string? operation) => (operation ?? string.Empty).Trim() switch
    {
        OperationProductCreate => "کیا یہ آئٹم پروڈکٹ لسٹ میں موجود ہے؟",
        OperationReturnCreate => "کیا یہ واپسی واپسیوں کی لسٹ میں درج ہے؟",
        OperationProvisionalReturnCreate => "کیا یہ بغیر بل کی واپسی کی لسٹ میں درج ہے؟",
        OperationCollectionCreate => "کیا یہ وصولی گاہک کے کھاتے میں درج ہے؟",
        OperationSupplierPaymentCreate => "کیا یہ ادائیگی سپلائر کے کھاتے میں درج ہے؟",
        OperationExpenseCreate => "کیا یہ خرچ خرچوں کی لسٹ میں درج ہے؟",
        OperationDrawingCreate => "کیا یہ مال نکلنا ریکارڈ میں درج ہے؟",
        OperationPurchaseCreate => "کیا یہ خرید اپنے انوائس نمبر کے ساتھ خریداری میں درج ہے؟",
        OperationStockTakeApply => "کیا یہ گنتی والی شیٹ پہلے ہی اپلائی ہو چکی ہے؟",
        OperationSaleCreate => "کیا یہ بل بلوں کی تاریخ میں درج ہے؟",
        OperationOnlineTransferCreate => "کیا یہ ٹرانسفر دونوں والٹس کے حساب میں درج ہے (ایک سے نکلا، دوسرے میں پہنچا)؟",
        OperationSafeOpeningCreate => "کیا Safe کی تصدیق شدہ ابتدائی گنتی ریکارڈ میں درج ہے؟",
        OperationSafeVarianceCount => "کیا Safe کی یہ گنتی ریکارڈ میں درج ہے؟",
        OperationSafeVarianceResolve => "کیا Owner کا Safe variance پر فیصلہ ریکارڈ میں درج ہے؟",
        OperationCashMovementCreate => "کیا یہ cash movement drawer اور Safe ledger میں درج ہے؟",
        _ => "کیا یہ عمل ریکارڈ میں مکمل درج ہے؟"
    };

    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly LogService _log;

    public OperationIdentityService(Database db, AuditService audit, LogService log)
    {
        _db = db;
        _audit = audit;
        _log = log;
    }

    /// <summary>What the caller should do with the write it was about to perform.</summary>
    public sealed class BeginOutcome
    {
        private BeginOutcome(OperationIdentityBeginKind kind, string? resultJson, string? error)
        {
            Kind = kind;
            ResultJson = resultJson;
            Error = error;
        }

        public OperationIdentityBeginKind Kind { get; }

        /// <summary>Only for <see cref="OperationIdentityBeginKind.AlreadyCommitted"/>.</summary>
        public string? ResultJson { get; }

        public string? Error { get; }

        public static BeginOutcome Proceed() => new(OperationIdentityBeginKind.Proceed, null, null);
        public static BeginOutcome AlreadyCommitted(string? resultJson) =>
            new(OperationIdentityBeginKind.AlreadyCommitted, resultJson, null);
        public static BeginOutcome Conflict(string error) =>
            new(OperationIdentityBeginKind.Conflict, null, error);
        public static BeginOutcome VerificationRequired() =>
            new(OperationIdentityBeginKind.VerificationRequired, null, null);
        public static BeginOutcome ResolvedAlready() =>
            new(OperationIdentityBeginKind.ResolvedAlready, null, null);
    }


    /// <summary>SHA-256 of the caller's canonical payload. Stable across retries on any machine.</summary>
    public static string ComputeHash(string canonicalPayload)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(canonicalPayload ?? string.Empty);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
    }

    /// <summary>The shop's durable identity. Created once inside a write Tx when missing.</summary>
    public string EnsureShopKey(SqliteConnection connection)
    {
        var existing = Convert.ToString(_db.Scalar(connection,
            "SELECT value FROM settings WHERE key = @key;", new { key = ShopKeyName }))?.Trim();
        if (!string.IsNullOrWhiteSpace(existing)) return existing;

        var identity = Guid.NewGuid().ToString("N");
        _db.Execute(connection,
            "INSERT OR IGNORE INTO settings(key, value, updated_at) VALUES(@key, @value, @at);",
            new { key = ShopKeyName, value = identity, at = Clock.Now() });
        // Another connection may have won the insert; read back what is actually stored.
        return Convert.ToString(_db.Scalar(connection,
            "SELECT value FROM settings WHERE key = @key;", new { key = ShopKeyName }))!.Trim();
    }

    /// <summary>
    /// Tx A: make the intent durable, or decide the write must not happen. Call this FIRST, in its
    /// own transaction, before any business transaction. Never call inside <see cref="Database.Tx"/>.
    /// </summary>
    public BeginOutcome BeginComposed(string operationId, string operation, string canonicalPayload, string? note) =>
        _db.Tx(connection => Begin(connection, operationId, operation, canonicalPayload, note));

    // A saved draft / count sheet already names the logical request. Reserve and complete its
    // receipt under the business write lock: rollback leaves neither stock nor receipt. No
    // second connection, startup sweep or gap between a committed write and its result.
    internal BeginOutcome BeginInPostingTransaction(SqliteConnection connection, string operationId,
        string operation, string canonicalPayload, string note)
    {
        _db.RequireWriteTransaction(connection);
        return Begin(connection, operationId, operation, canonicalPayload, note, takeOverPending: false);
    }

    private BeginOutcome Begin(SqliteConnection connection, string operationId, string operation,
        string canonicalPayload, string? note, bool takeOverPending = true)
    {
        if (string.IsNullOrWhiteSpace(operationId) ||
            string.IsNullOrWhiteSpace(operation) ||
            string.IsNullOrWhiteSpace(canonicalPayload))
        {
            return BeginOutcome.Conflict("The operation identity was not initialized. Do not save now.");
        }

        var shopKey = EnsureShopKey(connection);
        var hash = ComputeHash(canonicalPayload);
        var now = Clock.Now();

        var existing = _db.QuerySingle<OperationIdentity>(connection, @"
SELECT operation_id AS OperationId, shop_key AS ShopKey, operation AS Operation,
       content_hash AS ContentHash, status AS Status, result_json AS ResultJson,
       note AS Note, created_at AS CreatedAt, finished_at AS FinishedAt
FROM operation_identity WHERE operation_id = @id;", new { id = operationId });

        if (existing is null)
        {
            _db.Execute(connection, @"
INSERT INTO operation_identity (operation_id, shop_key, operation, content_hash, status, note, created_at)
VALUES (@operationId, @shopKey, @operation, @hash, 'pending', @note, @at);",
                new { operationId, shopKey, operation, hash, note = TrimNote(note), at = now });
            return BeginOutcome.Proceed();
        }

        if (!string.Equals(existing.ShopKey, shopKey, StringComparison.Ordinal))
        {
            return BeginOutcome.Conflict("That operation identity belongs to a different shop. This request stays refused.");
        }

        if (!string.Equals(existing.Operation, operation, StringComparison.Ordinal))
        {
            return BeginOutcome.Conflict("That operation identity was issued for a different action. This request stays refused.");
        }

        if (!string.Equals(existing.ContentHash, hash, StringComparison.Ordinal))
        {
            if (existing.Status == "failed")
            {
                // The only safe content change: retry of a request whose write was confirmed rolled back.
                _db.Execute(connection,
                    "UPDATE operation_identity SET content_hash = @hash, note = @note, status = 'pending', finished_at = NULL WHERE operation_id = @id AND status = 'failed';",
                    new { hash, note = TrimNote(note), id = operationId });
                return BeginOutcome.Proceed();
            }

            return BeginOutcome.Conflict("The same operation identity was used with different details. This request stays refused.");
        }

        return existing.Status switch
        {
            "committed" => BeginOutcome.AlreadyCommitted(existing.ResultJson),
            "unknown" => BeginOutcome.VerificationRequired(),
            "resolved" => BeginOutcome.ResolvedAlready(),
            "failed" => ReopenFailed(connection, operationId, hash, note),

            // "pending" here is left over from an earlier run: a live request creates its row and
            // commits in the same call, so once a new call arrives that row has no owner. The crash
            // that left it also rolled its transaction back - only the row survived. Treating it as
            // live would refuse this identity for ever (and on the counter, every future bill).
            // Taking it over is safe precisely because nothing was ever written for it.
            "pending" when !takeOverPending => BeginOutcome.VerificationRequired(),
            "pending" => BeginOutcome.Proceed(),
            _ => BeginOutcome.Proceed()
        };
    }

    /// <summary>
    /// Retry of a failed request. The content hash is rewritten too: the failed row may have been
    /// closed by the owner (verification of an interrupt) and must then accept the new attempt's
    /// details - the only safe content change, because nothing of the old attempt was ever written.
    /// </summary>
    private BeginOutcome ReopenFailed(SqliteConnection connection, string operationId, string hash, string? note)
    {
        _db.Execute(connection,
            "UPDATE operation_identity SET content_hash = @hash, note = @note, status = 'pending', finished_at = NULL WHERE operation_id = @id AND status = 'failed';",
            new { hash, note = TrimNote(note), id = operationId });
        return BeginOutcome.Proceed();
    }

    /// <summary>
    /// Tx B, same transaction as the business write: flip this row to committed and store the
    /// result. Throws if the row was not the expected pending/failed one — the business write is
    /// rolled back with it, never half-applied.
    /// </summary>
    public void Complete(SqliteConnection connection, string operationId, string resultJson)
    {
        var shopKey = EnsureShopKey(connection);
        var changed = _db.Execute(connection, @"
UPDATE operation_identity
SET status = 'committed', result_json = @resultJson, finished_at = @at
WHERE operation_id = @id AND shop_key = @shopKey AND status IN ('pending', 'failed');",
            new { resultJson, at = Clock.Now(), id = operationId, shopKey });
        if (changed != 1)
        {
            throw new ValidationException("The saved result could not be attached to its identity; the write was rolled back.");
        }
    }

    /// <summary>After Tx B rollback was observed: close the row as failed so the retry is safe.</summary>
    public void ObserveRolledBack(string operationId)
    {
        try
        {
            _db.Tx(connection =>
            {
                var shopKey = EnsureShopKey(connection);
                _db.Execute(connection, @"
UPDATE operation_identity SET status = 'failed', finished_at = @at
WHERE operation_id = @id AND shop_key = @shopKey AND status = 'pending';",
                    new { at = Clock.Now(), id = operationId, shopKey });
            });
        }
        catch (Exception exception)
        {
            // A failure to close a row must not replace the real error; it becomes unknown at the sweep.
            _log.Error("The operation identity could not be closed after a rolled back write.", exception);
        }
    }

    /// <summary>
    /// App start: every pending row from before this run is an interrupted request. Mark it unknown
    /// (never delete, never retry) and log/audit once. Returns how many rows were found.
    /// </summary>
    public int MarkInterrupted()
    {
        try
        {
            var count = _db.Tx(connection =>
            {
                var shopKey = EnsureShopKey(connection);
                return _db.Execute(connection, @"
UPDATE operation_identity SET status = 'unknown', finished_at = @at
WHERE shop_key = @shopKey AND status = 'pending';",
                    new { at = Clock.Now(), shopKey });
            });

            if (count > 0)
            {
                _log.Warn($"Operation identity: {count} interrupted write(s) were marked unknown at startup. They must be verified before retrying.");
                _audit.RecordStandalone(null, "System", "operation_identity_interrupted",
                    $"{count} interrupted operation(s) marked unknown at startup");
            }

            return count;
        }
        catch (Exception exception)
        {
            // Fail closed here means: leave the rows pending. They still block a blind retry,
            // because the sweep is only an optimisation of what the user is told.
            _log.Error("Operation identity sweep at startup failed; pending rows were kept.", exception);
            return -1;
        }
    }

    /// <summary>Unverified interrupted requests, oldest first. Note carries only the operation and a short label.</summary>
    public List<OperationIdentity> Unresolved()
    {
        using var connection = _db.Open();
        return _db.Query<OperationIdentity>(connection, @"
SELECT operation_id AS OperationId, shop_key AS ShopKey, operation AS Operation,
       content_hash AS ContentHash, status AS Status, result_json AS ResultJson,
       note AS Note, created_at AS CreatedAt, finished_at AS FinishedAt
FROM operation_identity
WHERE status = 'unknown'
ORDER BY created_at;");
    }

    /// <summary>
    /// Owner's verification after an interrupt. present = true closes the request as resolved
    /// (it is never retried); present = false closes it as failed (retrying the same request is safe again).
    /// </summary>
    public ServiceResult ResolveVerified(User actor, string operationId, bool present, string? note = null)
    {
        if (!actor.CanManage)
        {
            return ServiceResult.Fail("Only the owner or a manager can verify an interrupted operation.");
        }

        if (string.IsNullOrWhiteSpace(operationId))
        {
            return ServiceResult.Fail("The operation identity was not selected.");
        }

        try
        {
            _db.Tx(connection =>
            {
                var shopKey = EnsureShopKey(connection);
                var changed = _db.Execute(connection, @"
UPDATE operation_identity
SET status = @status, note = @note, finished_at = @at
WHERE operation_id = @id AND shop_key = @shopKey AND status IN ('unknown', 'pending');",
                    new
                    {
                        status = present ? "resolved" : "failed",
                        note = TrimNote(note + (present ? " (verified present)" : " (verified absent)")),
                        at = Clock.Now(),
                        id = operationId,
                        shopKey
                    });
                if (changed != 1)
                {
                    throw new ValidationException("That interrupted operation was not found; it may already be closed.");
                }

                _audit.Record(connection, actor, "System", "operation_identity_verify", "operation_identity",
                    operationId, details: $"verified {(present ? "present" : "absent")}");
            });

            return ServiceResult.Success();
        }
        catch (ValidationException exception)
        {
            return ServiceResult.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("The interrupted operation could not be verified.", exception);
            return ServiceResult.Fail("The verification could not be saved. Try again.");
        }
    }

    private static string? TrimNote(string? note) =>
        string.IsNullOrWhiteSpace(note) ? null
            : note.Trim().Length <= 120 ? note.Trim() : note.Trim()[..120];
}
