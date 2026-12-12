using System.Globalization;
using System.Text.Json;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;

namespace Area11.Core.Services;

/// <summary>
/// Verified Safe opening, immutable Safe balance ledger, Safe variance decisions, and the
/// separately-reported cash-in / Safe-transfer events. Cash movement rows always belong to the
/// currently open drawer; the Safe balance is derived from its append-only ledger.
/// </summary>
public sealed class SafeCashService
{
    public const int MaximumPhotoBytes = 12 * 1024 * 1024;
    private const string OperationOpening = OperationIdentityService.OperationSafeOpeningCreate;
    private const string OperationCount = OperationIdentityService.OperationSafeVarianceCount;
    private const string OperationResolve = OperationIdentityService.OperationSafeVarianceResolve;
    private const string OperationMovement = OperationIdentityService.OperationCashMovementCreate;

    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly PermissionService _permissions;
    private readonly LogService _log;
    private readonly OperationIdentityService? _identity;

    public SafeCashService(Database db, AuditService audit, PermissionService permissions, LogService log,
        OperationIdentityService? identity = null)
    {
        _db = db;
        _audit = audit;
        _permissions = permissions;
        _log = log;
        _identity = identity;
    }

    /// <summary>Active non-owner roster, including whether the Owner nominated each verifier.</summary>
    public ServiceResult<List<SafeVerifierCandidate>> Verifiers(User? actor)
    {
        try
        {
            return _db.Read(connection =>
            {
                RequireCashReader(connection, actor);
                var rows = _db.Query<SafeVerifierCandidate>(connection, @"
SELECT u.id AS userId, u.name AS name, u.role AS role,
       CASE WHEN IFNULL(v.active, 0) = 1 THEN 1 ELSE 0 END AS isDesignated
FROM users u
LEFT JOIN safe_opening_verifiers v ON v.user_id = u.id
WHERE u.active = 1 AND lower(u.role) <> 'owner'
ORDER BY CASE WHEN lower(u.role) = 'manager' THEN 0 ELSE 1 END, u.name COLLATE NOCASE;");
                return ServiceResult<List<SafeVerifierCandidate>>.Success(rows);
            });
        }
        catch (ValidationException ex) { return ServiceResult<List<SafeVerifierCandidate>>.Fail(ex.Message); }
        catch (Exception ex)
        {
            _log.Error("The Safe-opening verifier roster could not be read.", ex);
            return ServiceResult<List<SafeVerifierCandidate>>.Fail("Verifier names could not be confirmed. Refresh before opening the Safe.");
        }
    }

    /// <summary>Cash drawings that still have a possible, auditable reversal balance.</summary>
    public ServiceResult<List<CashDrawingBalance>> UnreversedCashDrawings(User? actor)
    {
        try
        {
            return _db.Read(connection =>
            {
                RequireCashReader(connection, actor);
                var rows = _db.Query<CashDrawingBalance>(connection, @"
SELECT d.id AS id, d.date AS date, d.amount_paisa AS originalPaisa,
       COALESCE((SELECT SUM(m.amount_paisa) FROM cash_movements m
                 WHERE m.kind = 'drawing_reversal' AND m.related_drawing_id = d.id), 0) AS reversedPaisa,
       d.amount_paisa - COALESCE((SELECT SUM(m.amount_paisa) FROM cash_movements m
                                  WHERE m.kind = 'drawing_reversal' AND m.related_drawing_id = d.id), 0) AS remainingPaisa,
       IFNULL(d.note, '') AS note
FROM owner_drawings d
WHERE d.type = 'cash' AND IFNULL(d.paid_method, 'cash') = 'cash'
  AND d.amount_paisa > COALESCE((SELECT SUM(m.amount_paisa) FROM cash_movements m
                                 WHERE m.kind = 'drawing_reversal' AND m.related_drawing_id = d.id), 0)
ORDER BY d.id DESC LIMIT 100;");
                return ServiceResult<List<CashDrawingBalance>>.Success(rows);
            });
        }
        catch (ValidationException ex) { return ServiceResult<List<CashDrawingBalance>>.Fail(ex.Message); }
        catch (Exception ex)
        {
            _log.Error("Unreversed cash drawings could not be read.", ex);
            return ServiceResult<List<CashDrawingBalance>>.Fail("Drawing history could not be confirmed. Refresh before reversal.");
        }
    }

    /// <summary>Owner nomination. The nominated person must be active and cannot be the counting owner.</summary>
    public ServiceResult NominateOpeningVerifier(User? actor, int verifierUserId, bool active = true)
    {
        if (verifierUserId <= 0) return ServiceResult.Fail("Choose an active person to verify the Safe opening.");
        try
        {
            _db.Tx(connection =>
            {
                var owner = OwnerAccess.Require(_db, connection, actor);
                var nominee = _db.QuerySingle<User>(connection,
                    "SELECT id, name, role, active FROM users WHERE id = @id;", new { id = verifierUserId });
                if (nominee is not { Active: true } || nominee.IsOwner)
                    throw new ValidationException("Choose an active non-owner account as the separately recorded verifier.");
                if (Convert.ToInt32(_db.Scalar(connection, "SELECT COUNT(1) FROM safe_openings;") ?? 0) > 0)
                    throw new ValidationException("The verified opening is already locked; its verifier cannot be changed.");

                _db.Execute(connection, @"
INSERT INTO safe_opening_verifiers(user_id, designated_by_id, designated_by_name, designated_at, active)
VALUES(@userId, @ownerId, @ownerName, @at, @active)
ON CONFLICT(user_id) DO UPDATE SET designated_by_id = excluded.designated_by_id,
  designated_by_name = excluded.designated_by_name, designated_at = excluded.designated_at,
  active = excluded.active;",
                    new { userId = nominee.Id, ownerId = owner.Id, ownerName = owner.Name, at = Clock.Now(), active = active ? 1 : 0 });
                _audit.Record(connection, owner, Modules.Cash, active ? "safe_verifier_designate" : "safe_verifier_remove",
                    "safe_opening_verifiers", nominee.Id.ToString(CultureInfo.InvariantCulture),
                    newValue: active ? nominee.Name : null,
                    details: active ? "Designated to verify the locked Safe opening." : "Safe-opening verification nomination removed.");
            });
            return ServiceResult.Success();
        }
        catch (ValidationException ex) { return ServiceResult.Fail(ex.Message); }
        catch (Exception ex)
        {
            _log.Error("The Safe verifier could not be recorded.", ex);
            return ServiceResult.Fail("The Safe verifier could not be recorded. Refresh and verify before retrying.");
        }
    }

    /// <summary>
    /// The Owner counts the cash and names a second verifier. The count is computed from the entered
    /// denomination breakdown, rather than accepting a second free-typed total.
    /// </summary>
    public ServiceResult<SafeOpening> InitializeOpening(User? actor, SafeOpeningInput? input, string? operationId = null)
    {
        if (input is null) return new ServiceResult<SafeOpening> { Error = "Enter the verified Safe opening count.", NoCommitConfirmed = true };
        if (!TryOpeningAmount(input, out var openingPaisa, out var breakdownJson, out var validation))
            return new ServiceResult<SafeOpening> { Error = validation, NoCommitConfirmed = true };
        if (input.PhotoBytes is { Length: > MaximumPhotoBytes })
            return new ServiceResult<SafeOpening> { Error = "The optional Safe photo must be 12 MB or smaller.", NoCommitConfirmed = true };
        if (input.PhotoBytes is { Length: > 0 } && !LooksLikeImage(input.PhotoBytes))
            return new ServiceResult<SafeOpening> { Error = "The optional file does not look like a supported image. Nothing was saved.", NoCommitConfirmed = true };

        var id = string.IsNullOrWhiteSpace(operationId) ? Guid.NewGuid().ToString("N") : operationId.Trim();
        var payload = JsonSerializer.Serialize(new
        {
            verifier = input.VerifiedByUserId,
            openingPaisa,
            breakdownJson,
            reason = (input.Reason ?? string.Empty).Trim(),
            note = (input.Note ?? string.Empty).Trim(),
            photoHash = input.PhotoBytes is { Length: > 0 } ? OperationIdentityService.ComputeHash(Convert.ToBase64String(input.PhotoBytes)) : string.Empty
        }, Json.WriterOptions);
        var begin = BeginIdentity(id, OperationOpening, payload, "Verified Safe opening");
        var replay = Replay<SafeOpening>(begin);
        if (replay is not null) return replay;
        if (begin is not null && begin.Kind != OperationIdentityBeginKind.Proceed) return IdentityRefused<SafeOpening>(begin);

        var outcome = new TransactionOutcome();
        try
        {
            var result = _db.Tx(connection =>
            {
                var owner = OwnerAccess.Require(_db, connection, actor);
                var reason = CleanRequired(input.Reason, "Write the opening-count reason.");
                var note = CleanRequired(input.Note, "Write a note for the verified opening.");
                var verifier = _db.QuerySingle<User>(connection,
                    "SELECT id, name, role, active FROM users WHERE id = @id;", new { id = input.VerifiedByUserId });
                if (verifier is not { Active: true } || verifier.Id == owner.Id)
                    throw new ValidationException("Choose an active second person to verify the opening; the Owner is the counter.");
                var designated = Convert.ToInt32(_db.Scalar(connection, @"
SELECT COUNT(1) FROM safe_opening_verifiers WHERE user_id = @id AND active = 1;", new { id = verifier.Id }) ?? 0) > 0;
                if (verifier.Kind != UserRole.Manager && !designated)
                    throw new ValidationException("The verifier must be a Supervisor/Manager or a person nominated by the Owner.");
                if (Convert.ToInt32(_db.Scalar(connection, "SELECT COUNT(1) FROM safe_openings;") ?? 0) > 0)
                    throw new ValidationException("The Safe already has a verified opening. It is locked; record any correction as a linked ledger entry.");

                var stamp = Clock.Now();
                _db.Execute(connection, @"
INSERT INTO safe_openings(id, opening_paisa, denomination_counts_json, reason, note,
  counted_by_id, counted_by_name, verified_by_id, verified_by_name, created_at, photo_bytes)
VALUES(1, @amount, @breakdown, @reason, @note, @counterId, @counterName, @verifierId, @verifierName, @at, @photo);",
                    new
                    {
                        amount = openingPaisa,
                        breakdown = breakdownJson,
                        reason,
                        note,
                        counterId = owner.Id,
                        counterName = owner.Name,
                        verifierId = verifier.Id,
                        verifierName = verifier.Name,
                        at = stamp,
                        photo = input.PhotoBytes is { Length: > 0 } ? input.PhotoBytes : null
                    });
                var openingId = (int)_db.NextId(connection);
                _db.Execute(connection, @"
INSERT INTO safe_ledger_entries(operation_id, kind, amount_paisa, balance_after_paisa, opening_id,
  user_id, user_name, created_at, note)
VALUES(@operationId, 'opening', @amount, @amount, @openingId, @userId, @userName, @at, @note);",
                    new
                    {
                        operationId = id + ":safe-ledger",
                        amount = openingPaisa,
                        openingId,
                        userId = owner.Id,
                        userName = owner.Name,
                        at = stamp,
                        note = "Verified opening: " + reason + ". " + note
                    });
                var saved = new SafeOpening
                {
                    Id = openingId,
                    OpeningPaisa = openingPaisa,
                    DenominationCountsJson = breakdownJson,
                    Reason = reason,
                    Note = note,
                    CountedById = owner.Id,
                    CountedByName = owner.Name,
                    VerifiedById = verifier.Id,
                    VerifiedByName = verifier.Name,
                    CreatedAt = stamp,
                    HasPhoto = input.PhotoBytes is { Length: > 0 }
                };
                _audit.Record(connection, owner, Modules.Cash, "safe_opening_verified", "safe_openings", "1",
                    newValue: Money.Format(openingPaisa),
                    details: $"Counted by {owner.Name}; verified by {verifier.Name}; denominations {SafeCashLabels.DenominationSummary(input.DenominationCounts)}; reason {reason}; note {note}; photo {(saved.HasPhoto ? "attached" : "not attached")}. Opening locked.");
                CompleteIdentity(connection, id, saved);
                return ServiceResult<SafeOpening>.Success(saved);
            }, outcome);
            return result;
        }
        catch (ValidationException ex)
        {
            if (outcome.NoCommitConfirmed) ObserveRollback(id);
            return new ServiceResult<SafeOpening> { Error = outcome.NoCommitConfirmed ? ex.Message : "The opening outcome is unconfirmed. Verify the Safe ledger before retrying.", NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
        catch (Exception ex)
        {
            _log.Error("The verified Safe opening could not be saved.", ex);
            if (outcome.NoCommitConfirmed) ObserveRollback(id);
            return new ServiceResult<SafeOpening> { Error = outcome.NoCommitConfirmed ? "The Safe opening was not saved." : "The Safe opening outcome is unconfirmed. Check the Safe history before retrying.", NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
    }

    /// <summary>Read the exact Safe balance and its linked, append-only history.</summary>
    public ServiceResult<SafeCashOverview> Overview(User? actor)
    {
        try
        {
            return _db.Read(connection =>
            {
                RequireCountAccess(connection, actor);
                return ServiceResult<SafeCashOverview>.Success(ReadOverview(connection));
            });
        }
        catch (ValidationException ex) { return ServiceResult<SafeCashOverview>.Fail(ex.Message); }
        catch (Exception ex)
        {
            _log.Error("The Safe history could not be read.", ex);
            return ServiceResult<SafeCashOverview>.Fail("The Safe history could not be confirmed. Refresh before recording money.");
        }
    }

    /// <summary>A cashier may record a count; it writes a SafeVariance only and never changes Safe balance.</summary>
    public ServiceResult<SafeVariance> RecordCount(User? actor, SafeVarianceInput? input, string? operationId = null)
    {
        if (input is null) return new ServiceResult<SafeVariance> { Error = "Enter the Safe count.", NoCommitConfirmed = true };
        if (input.CountedPaisa < 0) return new ServiceResult<SafeVariance> { Error = "The counted Safe balance cannot be negative.", NoCommitConfirmed = true };
        if (!SafeVarianceReasons.IsKnown(input.ReasonCode)) return new ServiceResult<SafeVariance> { Error = "Choose one of the Safe variance reasons.", NoCommitConfirmed = true };
        var id = string.IsNullOrWhiteSpace(operationId) ? Guid.NewGuid().ToString("N") : operationId.Trim();
        var payload = JsonSerializer.Serialize(new { input.CountedPaisa, reason = input.ReasonCode.Trim(), note = (input.Note ?? string.Empty).Trim() }, Json.WriterOptions);
        var begin = BeginIdentity(id, OperationCount, payload, "Safe variance count");
        var replay = Replay<SafeVariance>(begin);
        if (replay is not null) return replay;
        if (begin is not null && begin.Kind != OperationIdentityBeginKind.Proceed) return IdentityRefused<SafeVariance>(begin);

        var outcome = new TransactionOutcome();
        try
        {
            var result = _db.Tx(connection =>
            {
                var counter = RequireCountAccess(connection, actor);
                if (!HasOpening(_db, connection)) throw new ValidationException("The Safe has no verified opening yet. The count cannot initialize it; ask the Owner to record the verified opening.");
                var expected = Balance(connection);
                var stamp = Clock.Now();
                var note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim();
                _db.Execute(connection, @"
INSERT INTO safe_variances(operation_id, expected_paisa, counted_paisa, difference_paisa,
  reason_code, note, counted_by_id, counted_by_name, created_at)
VALUES(@operationId, @expected, @counted, @difference, @reason, @note, @userId, @userName, @at);",
                    new
                    {
                        operationId = id,
                        expected,
                        counted = input.CountedPaisa,
                        difference = input.CountedPaisa - expected,
                        reason = input.ReasonCode.Trim(),
                        note,
                        userId = counter.Id,
                        userName = counter.Name,
                        at = stamp
                    });
                var varianceId = (int)_db.NextId(connection);
                var saved = new SafeVariance
                {
                    Id = varianceId,
                    ExpectedPaisa = expected,
                    CountedPaisa = input.CountedPaisa,
                    DifferencePaisa = input.CountedPaisa - expected,
                    ReasonCode = input.ReasonCode.Trim(),
                    Note = note,
                    CountedById = counter.Id,
                    CountedByName = counter.Name,
                    CreatedAt = stamp,
                    IsOpen = input.CountedPaisa != expected
                };
                _audit.Record(connection, counter, Modules.Cash, "safe_variance_count", "safe_variances",
                    varianceId.ToString(CultureInfo.InvariantCulture),
                    newValue: $"expected {Money.Format(expected)}, counted {Money.Format(input.CountedPaisa)}, difference {Money.Format(saved.DifferencePaisa)}",
                    details: SafeVarianceReasons.Label(saved.ReasonCode) + (note is null ? string.Empty : ": " + note));
                CompleteIdentity(connection, id, saved);
                return ServiceResult<SafeVariance>.Success(saved);
            }, outcome);
            return result;
        }
        catch (ValidationException ex)
        {
            if (outcome.NoCommitConfirmed) ObserveRollback(id);
            return new ServiceResult<SafeVariance> { Error = outcome.NoCommitConfirmed ? ex.Message : "The Safe count outcome is unconfirmed. Check history before retrying.", NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
        catch (Exception ex)
        {
            _log.Error("The Safe count could not be saved.", ex);
            if (outcome.NoCommitConfirmed) ObserveRollback(id);
            return new ServiceResult<SafeVariance> { Error = outcome.NoCommitConfirmed ? "The Safe count was not saved." : "The Safe count outcome is unconfirmed. Check history before retrying.", NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
    }

    /// <summary>Only the Owner may adjust, leave open for investigation, or trigger a recount.</summary>
    public ServiceResult<SafeVariance> ResolveCount(User? actor, SafeVarianceResolutionInput? input, string? operationId = null)
    {
        if (input is null || input.VarianceId <= 0) return new ServiceResult<SafeVariance> { Error = "Choose the Safe variance to resolve.", NoCommitConfirmed = true };
        var action = (input.Action ?? string.Empty).Trim().ToLowerInvariant();
        if (action is not ("adjust" or "investigate" or "recount"))
            return new ServiceResult<SafeVariance> { Error = "Choose adjustment, investigation, or recount.", NoCommitConfirmed = true };
        if (action == "recount" && (input.Recount is null || input.Recount.CountedPaisa < 0 || !SafeVarianceReasons.IsKnown(input.Recount.ReasonCode)))
            return new ServiceResult<SafeVariance> { Error = "Enter a valid new count and reason for the recount.", NoCommitConfirmed = true };
        var id = string.IsNullOrWhiteSpace(operationId) ? Guid.NewGuid().ToString("N") : operationId.Trim();
        var payload = JsonSerializer.Serialize(new
        {
            input.VarianceId,
            action,
            reason = (input.Reason ?? string.Empty).Trim(),
            note = (input.Note ?? string.Empty).Trim(),
            recount = input.Recount
        }, Json.WriterOptions);
        var begin = BeginIdentity(id, OperationResolve, payload, "Resolve Safe variance " + input.VarianceId);
        var replay = Replay<SafeVariance>(begin);
        if (replay is not null) return replay;
        if (begin is not null && begin.Kind != OperationIdentityBeginKind.Proceed) return IdentityRefused<SafeVariance>(begin);

        var outcome = new TransactionOutcome();
        try
        {
            var result = _db.Tx(connection =>
            {
                var owner = OwnerAccess.Require(_db, connection, actor);
                var original = ReadVariance(connection, input.VarianceId)
                    ?? throw new ValidationException("That Safe variance was not found.");
                if (original.DifferencePaisa == 0) throw new ValidationException("An exact Safe count has no variance to resolve.");
                if (!IsOpen(connection, input.VarianceId)) throw new ValidationException("That Safe variance is already resolved or recounted.");
                var reason = CleanRequired(input.Reason, "The Owner must write a resolution reason.");
                var note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim();
                int? adjustmentId = null;
                int? recountId = null;
                long adjustment = 0;
                var stamp = Clock.Now();

                if (action == "adjust")
                {
                    if (original.ReasonCode == "unknown")
                        throw new ValidationException("An 'unknown' Safe variance cannot be adjusted. Keep it open for investigation or recount without an adjustment.");
                    var currentBalance = Balance(connection);
                    var newBalance = checked(currentBalance + original.DifferencePaisa);
                    if (newBalance < 0) throw new ValidationException("This linked adjustment would make the Safe balance negative. The variance remains open for investigation.");
                    adjustment = original.DifferencePaisa;
                    _db.Execute(connection, @"
INSERT INTO safe_ledger_entries(operation_id, kind, amount_paisa, balance_after_paisa, variance_id,
  user_id, user_name, created_at, note)
VALUES(@operationId, 'variance_adjustment', @amount, @balance, @varianceId, @userId, @userName, @at, @note);",
                        new
                        {
                            operationId = id + ":safe-ledger",
                            amount = adjustment,
                            balance = newBalance,
                            varianceId = original.Id,
                            userId = owner.Id,
                            userName = owner.Name,
                            at = stamp,
                            note = $"Variance #{original.Id}; count {Money.Format(original.CountedPaisa)}; expected {Money.Format(original.ExpectedPaisa)}; Owner reason: {reason}" + (note is null ? string.Empty : "; " + note)
                        });
                    adjustmentId = (int)_db.NextId(connection);
                }
                else if (action == "recount")
                {
                    var newCount = input.Recount!;
                    var countNote = string.IsNullOrWhiteSpace(newCount.Note) ? null : newCount.Note.Trim();
                    var expected = Balance(connection);
                    var newOperationId = id + ":recount";
                    _db.Execute(connection, @"
INSERT INTO safe_variances(operation_id, expected_paisa, counted_paisa, difference_paisa,
  reason_code, note, counted_by_id, counted_by_name, created_at)
VALUES(@operationId, @expected, @counted, @difference, @reason, @note, @userId, @userName, @at);",
                        new
                        {
                            operationId = newOperationId,
                            expected,
                            counted = newCount.CountedPaisa,
                            difference = newCount.CountedPaisa - expected,
                            reason = newCount.ReasonCode.Trim(),
                            note = countNote,
                            userId = owner.Id,
                            userName = owner.Name,
                            at = stamp
                        });
                    recountId = (int)_db.NextId(connection);
                }

                _db.Execute(connection, @"
INSERT INTO safe_variance_resolutions(operation_id, variance_id, action, reason, note,
  adjustment_entry_id, recount_variance_id, decided_by_id, decided_by_name, created_at)
VALUES(@operationId, @varianceId, @action, @reason, @note, @adjustmentId, @recountId, @userId, @userName, @at);",
                    new
                    {
                        operationId = id,
                        varianceId = original.Id,
                        action,
                        reason,
                        note,
                        adjustmentId,
                        recountId,
                        userId = owner.Id,
                        userName = owner.Name,
                        at = stamp
                    });
                var resolutionId = (int)_db.NextId(connection);
                _audit.Record(connection, owner, Modules.Cash, "safe_variance_" + action,
                    "safe_variance_resolutions", resolutionId.ToString(CultureInfo.InvariantCulture),
                    newValue: action == "adjust" ? Money.Format(adjustment) : action,
                    details: $"SafeVariance #{original.Id}: expected {Money.Format(original.ExpectedPaisa)}, count {Money.Format(original.CountedPaisa)}; {reason}" + (note is null ? string.Empty : "; " + note)
                        + (adjustmentId is null ? string.Empty : $"; linked ledger entry #{adjustmentId}")
                        + (recountId is null ? string.Empty : $"; new count #{recountId}"));

                if (action == "adjust")
                {
                    original.ResolutionAction = "adjust";
                    original.ResolutionReason = reason;
                    original.ResolutionNote = note;
                    original.DecidedByName = owner.Name;
                    original.ResolvedAt = stamp;
                    original.AdjustmentEntryId = adjustmentId;
                    original.IsOpen = false;
                }
                else if (action == "investigate")
                {
                    original.ResolutionAction = "investigate";
                    original.ResolutionReason = reason;
                    original.ResolutionNote = note;
                    original.DecidedByName = owner.Name;
                    original.ResolvedAt = stamp;
                    original.IsOpen = true;
                }
                else
                {
                    original.ResolutionAction = "recount";
                    original.ResolutionReason = reason;
                    original.ResolutionNote = note;
                    original.DecidedByName = owner.Name;
                    original.ResolvedAt = stamp;
                    original.RecountVarianceId = recountId;
                    original.IsOpen = false;
                }
                CompleteIdentity(connection, id, original);
                return ServiceResult<SafeVariance>.Success(original);
            }, outcome);
            return result;
        }
        catch (ValidationException ex)
        {
            if (outcome.NoCommitConfirmed) ObserveRollback(id);
            return new ServiceResult<SafeVariance> { Error = outcome.NoCommitConfirmed ? ex.Message : "The Safe variance decision is unconfirmed. Check the Safe history before retrying.", NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
        catch (Exception ex)
        {
            _log.Error("The Safe variance decision could not be saved.", ex);
            if (outcome.NoCommitConfirmed) ObserveRollback(id);
            return new ServiceResult<SafeVariance> { Error = outcome.NoCommitConfirmed ? "The Safe variance decision was not saved." : "The Safe variance decision is unconfirmed. Check the Safe history before retrying.", NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
    }

    /// <summary>Cash In types are separate from expenses and drawings; cash Drop is a Safe outflow from the drawer.</summary>
    public ServiceResult<CashMovementResult> RecordMovement(User? actor, CashMovementInput? input, string? operationId = null)
    {
        if (input is null) return new ServiceResult<CashMovementResult> { Error = "Choose a cash movement type and enter the amount.", NoCommitConfirmed = true };
        if (input.AmountPaisa <= 0) return new ServiceResult<CashMovementResult> { Error = "The amount must be more than zero.", NoCommitConfirmed = true };
        var kind = (input.Kind ?? string.Empty).Trim().ToLowerInvariant();
        if (kind is not (CashMovementKinds.CapitalInjection or CashMovementKinds.DrawingReversal or CashMovementKinds.SafeWithdrawal or CashMovementKinds.CashDrop))
            return new ServiceResult<CashMovementResult> { Error = "Choose Owner Capital Injection, Drawing Reversal, Safe to drawer, or Cash Drop.", NoCommitConfirmed = true };
        var id = string.IsNullOrWhiteSpace(operationId) ? Guid.NewGuid().ToString("N") : operationId.Trim();
        var payload = JsonSerializer.Serialize(new { kind, input.AmountPaisa, drawingId = input.DrawingId, reason = (input.Reason ?? string.Empty).Trim(), note = (input.Note ?? string.Empty).Trim() }, Json.WriterOptions);
        var begin = BeginIdentity(id, OperationMovement, payload, "Cash movement " + kind);
        var replay = Replay<CashMovementResult>(begin);
        if (replay is not null) return replay;
        if (begin is not null && begin.Kind != OperationIdentityBeginKind.Proceed) return IdentityRefused<CashMovementResult>(begin);

        var outcome = new TransactionOutcome();
        try
        {
            var saved = _db.Tx(connection =>
            {
                var writer = kind is CashMovementKinds.CapitalInjection or CashMovementKinds.DrawingReversal
                    ? OwnerAccess.Require(_db, connection, actor)
                    : RequireCashReader(connection, actor);
                var reason = CleanRequired(input.Reason, "Write a reason for the cash movement.");
                var note = CleanRequired(input.Note, "Write a note for the cash movement.");
                var shiftId = CashShiftGuard.RequireOpenShift(_db, connection,
                    kind == CashMovementKinds.CashDrop ? "Cash Drop" : "cash movement", input.AmountPaisa);
                if (kind is CashMovementKinds.CashDrop or CashMovementKinds.SafeWithdrawal)
                    RequireOpening(connection);
                if (kind == CashMovementKinds.CashDrop)
                {
                    var shiftService = new ShiftService(_db, _audit, _permissions, _log);
                    var openShift = shiftService.OpenDrawerFor(connection)
                        ?? throw new ValidationException("No cash shift is open. Open the shift before dropping cash into the Safe.");
                    var available = shiftService.ExpectedFor(connection, openShift);
                    if (input.AmountPaisa > available)
                        throw new ValidationException("Cash Drop cannot exceed the drawer's expected cash of "
                            + Money.Format(available) + ". Count the drawer and enter the amount actually moved.");
                }

                int? drawingId = null;
                if (kind == CashMovementKinds.DrawingReversal)
                {
                    if (input.DrawingId is not int wanted || wanted <= 0)
                        throw new ValidationException("Choose the original cash drawing this reversal returns.");
                    var drawing = _db.QuerySingle<DrawingReference>(connection, @"
SELECT id AS id, amount_paisa AS amountPaisa, type AS type, IFNULL(paid_method, 'cash') AS paidMethod
FROM owner_drawings WHERE id = @id;", new { id = wanted });
                    if (drawing is null || drawing.Type != "cash" || drawing.PaidMethod != "cash")
                        throw new ValidationException("A Drawing Reversal must link to an original cash drawing; online and goods drawings cannot be reversed into the drawer.");
                    var reversed = Convert.ToInt64(_db.Scalar(connection, @"
SELECT IFNULL(SUM(amount_paisa), 0) FROM cash_movements
WHERE kind = 'drawing_reversal' AND related_drawing_id = @id;", new { id = wanted }) ?? 0L);
                    if (input.AmountPaisa > drawing.AmountPaisa - reversed)
                        throw new ValidationException("The linked Drawing Reversal is greater than the original drawing's unreversed amount.");
                    drawingId = wanted;
                }

                var safeBalance = HasOpening(_db, connection) ? Balance(connection) : 0;
                var ledgerKind = kind switch
                {
                    CashMovementKinds.CashDrop => "cash_drop",
                    CashMovementKinds.SafeWithdrawal => "drawer_withdrawal",
                    _ => string.Empty
                };
                var safeDelta = kind switch
                {
                    CashMovementKinds.CashDrop => input.AmountPaisa,
                    CashMovementKinds.SafeWithdrawal => -input.AmountPaisa,
                    _ => 0L
                };
                var nextSafe = checked(safeBalance + safeDelta);
                if (nextSafe < 0)
                    throw new ValidationException("The Safe does not hold enough to move that amount to the drawer. Nothing moved.");
                var direction = kind == CashMovementKinds.CashDrop ? "out" : "in";
                var drawerEffect = direction == "in" ? input.AmountPaisa : -input.AmountPaisa;
                var stamp = Clock.Now();
                _db.Execute(connection, @"
INSERT INTO cash_movements(operation_id, shift_id, kind, direction, amount_paisa, drawer_effect_paisa,
  related_drawing_id, reason, note, user_id, user_name, created_at)
VALUES(@operationId, @shiftId, @kind, @direction, @amount, @drawerEffect,
  @drawingId, @reason, @note, @userId, @userName, @at);",
                    new
                    {
                        operationId = id,
                        shiftId,
                        kind,
                        direction,
                        amount = input.AmountPaisa,
                        drawerEffect,
                        drawingId,
                        reason,
                        note,
                        userId = writer.Id,
                        userName = writer.Name,
                        at = stamp
                    });
                var movementId = (int)_db.NextId(connection);

                if (safeDelta != 0)
                {
                    _db.Execute(connection, @"
INSERT INTO safe_ledger_entries(operation_id, kind, amount_paisa, balance_after_paisa, cash_movement_id,
  user_id, user_name, created_at, note)
VALUES(@operationId, @kind, @amount, @balance, @movementId, @userId, @userName, @at, @note);",
                        new
                        {
                            operationId = id + ":safe-ledger",
                            kind = ledgerKind,
                            amount = safeDelta,
                            balance = nextSafe,
                            movementId,
                            userId = writer.Id,
                            userName = writer.Name,
                            at = stamp,
                            note = $"{kind}: {reason}. {note}"
                        });
                }
                _audit.Record(connection, writer, Modules.Cash, "cash_movement_" + kind,
                    "cash_movements", movementId.ToString(CultureInfo.InvariantCulture),
                    newValue: Money.Format(input.AmountPaisa),
                    details: $"{direction}; shift {shiftId}; reason: {reason}; note: {note}"
                        + (drawingId is int linked ? $"; linked drawing #{linked}" : string.Empty)
                        + (safeDelta == 0 ? string.Empty : $"; Safe balance {Money.Format(safeBalance)} → {Money.Format(nextSafe)}"));
                var result = new CashMovementResult
                {
                    Id = movementId,
                    Kind = kind,
                    OperationId = id,
                    ShiftId = shiftId,
                    AmountPaisa = input.AmountPaisa,
                    DrawerEffectPaisa = drawerEffect,
                    SafeBalancePaisa = nextSafe
                };
                CompleteIdentity(connection, id, result);
                return ServiceResult<CashMovementResult>.Success(result);
            }, outcome);
            return saved;
        }
        catch (ValidationException ex)
        {
            if (outcome.NoCommitConfirmed) ObserveRollback(id);
            return new ServiceResult<CashMovementResult> { Error = outcome.NoCommitConfirmed ? ex.Message : "The cash movement outcome is unconfirmed. Check the drawer, Safe and cash-movement history before retrying.", NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
        catch (Exception ex)
        {
            _log.Error("The cash movement could not be saved.", ex);
            if (outcome.NoCommitConfirmed) ObserveRollback(id);
            return new ServiceResult<CashMovementResult> { Error = outcome.NoCommitConfirmed ? "The cash movement was not saved." : "The cash movement outcome is unconfirmed. Check the drawer, Safe and movement history before retrying.", NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
    }

    public ServiceResult<List<CashMovementResult>> Movements(User? actor, int limit = 200)
    {
        if (limit is < 1 or > 2000) return ServiceResult<List<CashMovementResult>>.Fail("Choose between 1 and 2000 cash movements.");
        try
        {
            return _db.Read(connection =>
            {
                RequireCashReader(connection, actor);
                var rows = _db.Query<CashMovementResult>(connection, @"
SELECT m.id AS id, m.kind AS kind, m.operation_id AS operationId, m.shift_id AS shiftId,
       m.amount_paisa AS amountPaisa, m.drawer_effect_paisa AS drawerEffectPaisa,
       (SELECT e.balance_after_paisa FROM safe_ledger_entries e WHERE e.cash_movement_id = m.id) AS safeBalanceAfterPaisa,
       m.created_at AS date, m.user_name AS userName, m.reason AS reason, m.note AS note
FROM cash_movements m ORDER BY m.id DESC LIMIT @limit;", new { limit });
                return ServiceResult<List<CashMovementResult>>.Success(rows);
            });
        }
        catch (ValidationException ex) { return ServiceResult<List<CashMovementResult>>.Fail(ex.Message); }
        catch (Exception ex)
        {
            _log.Error("Cash movement history could not be read.", ex);
            return ServiceResult<List<CashMovementResult>>.Fail("Cash movement history is not confirmed. Refresh and try again.");
        }
    }

    private SafeCashOverview ReadOverview(SqliteConnection connection)
    {
        var opening = _db.QuerySingle<SafeOpening>(connection, @"
SELECT id AS id, opening_paisa AS openingPaisa, denomination_counts_json AS denominationCountsJson,
       reason AS reason, note AS note, counted_by_id AS countedById, counted_by_name AS countedByName,
       verified_by_id AS verifiedById, verified_by_name AS verifiedByName, created_at AS createdAt,
       CASE WHEN photo_bytes IS NULL THEN 0 ELSE 1 END AS hasPhoto
FROM safe_openings WHERE id = 1;");
        var ledger = _db.Query<SafeCashLedgerEntry>(connection, @"
SELECT id AS id, kind AS kind, amount_paisa AS amountPaisa, balance_after_paisa AS balanceAfterPaisa,
       user_name AS userName, created_at AS createdAt, note AS note,
       COALESCE(opening_id, cash_movement_id, variance_id) AS relatedId
FROM safe_ledger_entries ORDER BY id DESC LIMIT 100;");
        var variances = _db.Query<SafeVariance>(connection, @"
SELECT v.id AS id, v.expected_paisa AS expectedPaisa, v.counted_paisa AS countedPaisa,
       v.difference_paisa AS differencePaisa, v.reason_code AS reasonCode, v.note AS note,
       v.counted_by_id AS countedById, v.counted_by_name AS countedByName, v.created_at AS createdAt,
       (SELECT r.action FROM safe_variance_resolutions r WHERE r.variance_id = v.id ORDER BY r.id DESC LIMIT 1) AS resolutionAction,
       (SELECT r.reason FROM safe_variance_resolutions r WHERE r.variance_id = v.id ORDER BY r.id DESC LIMIT 1) AS resolutionReason,
       (SELECT r.note FROM safe_variance_resolutions r WHERE r.variance_id = v.id ORDER BY r.id DESC LIMIT 1) AS resolutionNote,
       (SELECT r.decided_by_name FROM safe_variance_resolutions r WHERE r.variance_id = v.id ORDER BY r.id DESC LIMIT 1) AS decidedByName,
       (SELECT r.created_at FROM safe_variance_resolutions r WHERE r.variance_id = v.id ORDER BY r.id DESC LIMIT 1) AS resolvedAt,
       (SELECT r.adjustment_entry_id FROM safe_variance_resolutions r WHERE r.variance_id = v.id ORDER BY r.id DESC LIMIT 1) AS adjustmentEntryId,
       (SELECT r.recount_variance_id FROM safe_variance_resolutions r WHERE r.variance_id = v.id ORDER BY r.id DESC LIMIT 1) AS recountVarianceId,
       CASE WHEN v.difference_paisa <> 0 AND NOT EXISTS (
         SELECT 1 FROM safe_variance_resolutions final
         WHERE final.variance_id = v.id AND final.action IN ('adjust', 'recount')) THEN 1 ELSE 0 END AS isOpen
FROM safe_variances v ORDER BY v.id DESC LIMIT 200;");
        return new SafeCashOverview
        {
            IsInitialized = opening is not null,
            BalancePaisa = Balance(connection),
            Opening = opening,
            Variances = variances,
            Ledger = ledger
        };
    }

    private SafeVariance? ReadVariance(SqliteConnection connection, int id) =>
        _db.QuerySingle<SafeVariance>(connection, @"
SELECT v.id AS id, v.expected_paisa AS expectedPaisa, v.counted_paisa AS countedPaisa,
       v.difference_paisa AS differencePaisa, v.reason_code AS reasonCode, v.note AS note,
       v.counted_by_id AS countedById, v.counted_by_name AS countedByName, v.created_at AS createdAt,
       (SELECT r.action FROM safe_variance_resolutions r WHERE r.variance_id = v.id ORDER BY r.id DESC LIMIT 1) AS resolutionAction,
       (SELECT r.reason FROM safe_variance_resolutions r WHERE r.variance_id = v.id ORDER BY r.id DESC LIMIT 1) AS resolutionReason,
       (SELECT r.note FROM safe_variance_resolutions r WHERE r.variance_id = v.id ORDER BY r.id DESC LIMIT 1) AS resolutionNote,
       (SELECT r.decided_by_name FROM safe_variance_resolutions r WHERE r.variance_id = v.id ORDER BY r.id DESC LIMIT 1) AS decidedByName,
       (SELECT r.adjustment_entry_id FROM safe_variance_resolutions r WHERE r.variance_id = v.id ORDER BY r.id DESC LIMIT 1) AS adjustmentEntryId,
       (SELECT r.recount_variance_id FROM safe_variance_resolutions r WHERE r.variance_id = v.id ORDER BY r.id DESC LIMIT 1) AS recountVarianceId,
       CASE WHEN v.difference_paisa <> 0 AND NOT EXISTS (
         SELECT 1 FROM safe_variance_resolutions final
         WHERE final.variance_id = v.id AND final.action IN ('adjust', 'recount')) THEN 1 ELSE 0 END AS isOpen
FROM safe_variances v WHERE v.id = @id;", new { id });

    private bool IsOpen(SqliteConnection connection, int id) => Convert.ToInt32(_db.Scalar(connection, @"
SELECT CASE WHEN v.difference_paisa <> 0 AND NOT EXISTS (
  SELECT 1 FROM safe_variance_resolutions r WHERE r.variance_id = v.id AND r.action IN ('adjust', 'recount'))
THEN 1 ELSE 0 END FROM safe_variances v WHERE v.id = @id;", new { id }) ?? 0) != 0;

    private static bool TryOpeningAmount(SafeOpeningInput input, out long totalPaisa, out string json, out string? error)
    {
        totalPaisa = 0;
        json = "{}";
        error = null;
        if (input.VerifiedByUserId <= 0) { error = "Choose a Supervisor/Manager or Owner-nominated verifier."; return false; }
        if (string.IsNullOrWhiteSpace(input.Reason) || input.Reason.Trim().Length < 3) { error = "Write the opening-count reason."; return false; }
        if (string.IsNullOrWhiteSpace(input.Note) || input.Note.Trim().Length < 3) { error = "Write a note for the verified opening."; return false; }
        if (input.DenominationCounts is null || input.DenominationCounts.Count == 0) { error = "Enter the note denomination/count breakdown (for example 500 × 4)."; return false; }
        try
        {
            long rupees = 0;
            foreach (var pair in input.DenominationCounts)
            {
                if (pair.Key <= 0 || pair.Value < 0) { error = "Every denomination must be positive and every note count zero or more."; return false; }
                rupees = checked(rupees + checked((long)pair.Key * pair.Value));
            }
            totalPaisa = checked(rupees * 100L);
            json = JsonSerializer.Serialize(input.DenominationCounts.OrderBy(pair => pair.Key).ToDictionary(pair => pair.Key, pair => pair.Value), Json.WriterOptions);
            return true;
        }
        catch (OverflowException) { error = "The denomination total is larger than the supported amount."; return false; }
    }

    private static bool LooksLikeImage(byte[] bytes) =>
        bytes.Length >= 3 && ((bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            || (bytes.Length >= 8 && bytes.Take(8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
            || (bytes.Length >= 6 && (System.Text.Encoding.ASCII.GetString(bytes, 0, 6) is "GIF87a" or "GIF89a"))
            || (bytes[0] == (byte)'B' && bytes[1] == (byte)'M'));

    private static string CleanRequired(string? value, string error)
    {
        var clean = (value ?? string.Empty).Trim();
        return clean.Length >= 3 ? clean : throw new ValidationException(error);
    }

    private User RequireCashReader(SqliteConnection connection, User? actor) =>
        SnapshotReadAccess.Require(_db, connection, _permissions, actor, Modules.Cash);

    private User RequireCountAccess(SqliteConnection connection, User? actor)
    {
        var current = RequireActiveActor(connection, actor);
        if (current.Kind is not (UserRole.Owner or UserRole.Manager or UserRole.Cashier))
            throw new ValidationException("Only a Cashier, Supervisor/Manager, or Owner may read or record Safe counts.");
        return current;
    }

    private User RequireActiveActor(SqliteConnection connection, User? actor)
    {
        _db.Sessions.Require(actor);
        if (actor is not { Active: true } || actor.Id <= 0)
            throw new ValidationException("Sign in with an active account to record a Safe count.");
        var current = _db.QuerySingle<User>(connection,
            "SELECT id, name, role, active FROM users WHERE id = @id;", new { id = actor.Id });
        if (current is not { Active: true } || current.Kind != actor.Kind)
            throw new ValidationException("The account changed. Sign in again before recording a Safe count.");
        _db.Sessions.Carry(actor, current);
        return current;
    }

    private static bool HasOpening(Database db, SqliteConnection connection) =>
        Convert.ToInt32(db.Scalar(connection, "SELECT COUNT(1) FROM safe_openings WHERE id = 1;") ?? 0) > 0;

    private void RequireOpening(SqliteConnection connection)
    {
        if (!HasOpening(_db, connection))
            throw new ValidationException("Cash Drop and Safe withdrawals are disabled until the Owner records the verified Safe opening.");
    }

    private long Balance(SqliteConnection connection) => Balance(_db, connection);

    private static long Balance(Database db, SqliteConnection connection) =>
        db.QuerySingle<long?>(connection, "SELECT balance_after_paisa FROM safe_ledger_entries ORDER BY id DESC LIMIT 1;") ?? 0L;

    private OperationIdentityService.BeginOutcome? BeginIdentity(string id, string operation, string payload, string note)
    {
        if (_identity is null) return null;
        try { return _identity.BeginComposed(id, operation, payload, note); }
        catch (Exception ex)
        {
            _log.Error("A financial operation identity could not be opened.", ex);
            return OperationIdentityService.BeginOutcome.Conflict("This action could not be started safely. Nothing was written.");
        }
    }

    private void CompleteIdentity(SqliteConnection connection, string id, object result)
    {
        if (_identity is not null)
            _identity.Complete(connection, id, JsonSerializer.Serialize(result, Json.WriterOptions));
    }

    private void ObserveRollback(string id) => _identity?.ObserveRolledBack(id);

    private static ServiceResult<T>? Replay<T>(OperationIdentityService.BeginOutcome? outcome)
    {
        if (outcome?.Kind != OperationIdentityBeginKind.AlreadyCommitted) return null;
        T? value = default;
        try { if (!string.IsNullOrWhiteSpace(outcome.ResultJson)) value = JsonSerializer.Deserialize<T>(outcome.ResultJson); }
        catch (JsonException) { }
        return ServiceResult<T>.Success(value!);
    }

    private static ServiceResult<T> IdentityRefused<T>(OperationIdentityService.BeginOutcome outcome) =>
        new()
        {
            Error = outcome.Error ?? (outcome.Kind == OperationIdentityBeginKind.VerificationRequired
                ? "An earlier attempt is unconfirmed. Verify the Safe or cash movement history before retrying."
                : "This operation identity cannot be reused. Start a new action after checking history."),
            NoCommitConfirmed = false
        };

    private sealed class DrawingReference
    {
        public int Id { get; set; }
        public long AmountPaisa { get; set; }
        public string Type { get; set; } = string.Empty;
        public string PaidMethod { get; set; } = string.Empty;
    }
}
