using System.Globalization;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;

namespace Area11.Core.Services;

/// <summary>
/// Sale voids, reversals and disputes. This service never deletes or rewrites a source document:
/// requests, approvals, notes, resolutions and reversal links are append-only; only the approved
/// sales.status projection may move to 'void' or 'reversed'. Supervisor authority is an explicit
/// per-person permission, independent of role; it is not an Owner role and grants no Owner powers.
/// </summary>
public sealed class SaleExceptionService
{
    public const string ResolutionVoided = "voided";
    public const string ResolutionValid = "valid";
    public const string ResolutionWriteoff = "writeoff";
    public const string ResolutionEscalated = "escalated";

    public const string NoteKind = "note";
    public const string EvidenceKind = "evidence";

    public const long LargeVoidThresholdPaisa = 1_000_000; // Rs 10,000 exactly is in the dual-approval band.

    public static readonly string[] VoidReasonCodes =
    {
        "mistake", "wrong_item", "duplicate_bill", "customer_request", "other"
    };

    public static readonly string[] DisputeReasonCodes =
    {
        "wrong_total", "wrong_item", "not_received", "payment_concern", "duplicate_bill", "other"
    };

    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly PermissionService _permissions;
    private readonly LogService _log;
    private readonly Func<DateTime> _now;

    public SaleExceptionService(Database db, AuditService audit, PermissionService permissions,
        LogService log, Func<DateTime>? now = null)
    {
        _db = db;
        _audit = audit;
        _permissions = permissions;
        _log = log;
        _now = now ?? (() => TimeSource.Now);
    }

    /// <summary>Supervisor is a per-person permission, never implied by the account's role.</summary>
    private bool HasSupervisorAuthority(User actor) =>
        !actor.IsOwner && _permissions.Can(actor, Modules.SalesSupervisor);

    /// <summary>Approval authority is checked against the persisted seller, not a role/title.</summary>
    private static void RequireDifferentFromSaleMaker(SaleRow sale, User actor)
    {
        if (sale.UserId is not int sellerId)
            throw new ValidationException("This bill has no recorded seller, so an approver cannot be verified. No approval was recorded.");
        if (sellerId == actor.Id)
            throw new ValidationException("The person recorded as the seller cannot approve their own sale, even with Supervisor or Owner authority.");
    }

    /// <summary>
    /// A disputed sale is visible and readable, but these sale-specific posting routes must stop.
    /// Keep this check inside their transaction, not only on the screen.
    /// </summary>
    internal static bool HasOpenDispute(Database db, SqliteConnection connection, int saleId) =>
        (db.QuerySingle<int?>(connection, @"
SELECT 1 FROM sale_disputes d
WHERE d.sale_id = @saleId
  AND NOT EXISTS (SELECT 1 FROM sale_dispute_resolutions r
                  WHERE r.dispute_id = d.id AND r.outcome <> 'escalated')
ORDER BY d.id DESC LIMIT 1;", new { saleId }) ?? 0) == 1;

    internal static void RequireSaleNotDisputed(Database db, SqliteConnection connection, int saleId)
    {
        if (HasOpenDispute(db, connection, saleId))
            throw new ValidationException("This bill is DISPUTED. Its new returns, refunds, voids and sale-linked changes are frozen until the Owner resolves it.");
    }

    /// <summary>Open disputes with age-based Owner reminders and escalation markers.</summary>
    public ServiceResult<List<SaleDisputeRow>> OpenDisputes(User? user, int limit = 500)
    {
        if (limit is < 1 or > 2000)
            return ServiceResult<List<SaleDisputeRow>>.Fail("Choose between 1 and 2000 disputes.");
        try
        {
            return _db.Read(connection =>
            {
                RequireReader(connection, user);
                var rows = _db.Query<SaleDisputeRow>(connection, DisputeSelect + @"
WHERE NOT EXISTS (SELECT 1 FROM sale_dispute_resolutions r
                  WHERE r.dispute_id = d.id AND r.outcome <> 'escalated')
ORDER BY d.created_at, d.id LIMIT @limit;", new { now = NowStamp(), limit });
                return ServiceResult<List<SaleDisputeRow>>.Success(rows);
            });
        }
        catch (ValidationException exception) { return ServiceResult<List<SaleDisputeRow>>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("Open sale disputes could not be read.", exception);
            return ServiceResult<List<SaleDisputeRow>>.Fail("Open sale disputes could not be read. Refresh and try again.");
        }
    }

    /// <summary>The newest dispute for a sale, including its immutable notes and resolutions.</summary>
    public ServiceResult<SaleDisputeDetail> Dispute(User? user, int saleId)
    {
        try
        {
            return _db.Read(connection =>
            {
                RequireReader(connection, user);
                var dispute = _db.QuerySingle<SaleDisputeRow>(connection, DisputeSelect + @"
WHERE d.sale_id = @saleId ORDER BY d.id DESC LIMIT 1;", new { now = NowStamp(), saleId });
                if (dispute is null)
                    throw new ValidationException("This bill has no dispute record.");

                var detail = new SaleDisputeDetail { Dispute = dispute };
                detail.Notes.AddRange(_db.Query<SaleDisputeNote>(connection, @"
SELECT id, dispute_id AS disputeId, note_kind AS kind, body,
       user_name AS userName, created_at AS createdAt
FROM sale_dispute_notes WHERE dispute_id = @id ORDER BY id;", new { id = dispute.Id }));
                detail.Approvals.AddRange(_db.Query<SaleDisputeApprovalRow>(connection, @"
SELECT id, dispute_id AS disputeId, approval_role AS approvalRole,
       approved_by_name AS approvedByName, approved_at AS approvedAt
FROM sale_dispute_approvals WHERE dispute_id = @id ORDER BY id;", new { id = dispute.Id }));
                detail.Resolutions.AddRange(_db.Query<SaleDisputeResolutionRow>(connection, @"
SELECT id, dispute_id AS disputeId, outcome, amount_paisa AS amountPaisa,
       reason_text AS reasonText, resolved_by_name AS resolvedByName, created_at AS createdAt
FROM sale_dispute_resolutions WHERE dispute_id = @id ORDER BY id;", new { id = dispute.Id }));
                return ServiceResult<SaleDisputeDetail>.Success(detail);
            });
        }
        catch (ValidationException exception) { return ServiceResult<SaleDisputeDetail>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error($"Dispute history for sale {saleId} could not be read.", exception);
            return ServiceResult<SaleDisputeDetail>.Fail("Dispute history could not be read. Refresh and try again.");
        }
    }

    /// <summary>Cashier/Manager with both required grants may raise a dispute; repeat returns the open record.</summary>
    public ServiceResult<SaleDisputeRow> RaiseDispute(User? user, int saleId, string? reasonCode, string? reasonText)
    {
        if (!TryReason(reasonCode, reasonText, DisputeReasonCodes, out var code, out var text, out var error))
            return ServiceResult<SaleDisputeRow>.Fail(error!);
        var outcome = new TransactionOutcome();
        try
        {
            return _db.Tx(connection =>
            {
                var actor = RequireControl(connection, user, Modules.SalesDisputeRaise);
                if (!actor.IsOwner && actor.Kind is not (UserRole.Cashier or UserRole.Manager))
                    throw new ValidationException("Only a Cashier, Manager, or Owner may raise this dispute.");
                var sale = LoadSale(connection, saleId);
                if (!IsLiveSale(sale.Status))
                    throw new ValidationException("Only a saved, active bill can be disputed.");

                var current = _db.QuerySingle<int?>(connection, @"
SELECT d.id FROM sale_disputes d
WHERE d.sale_id = @saleId
  AND NOT EXISTS (SELECT 1 FROM sale_dispute_resolutions r
                  WHERE r.dispute_id = d.id AND r.outcome <> 'escalated')
ORDER BY d.id DESC LIMIT 1;", new { saleId });
                if (current is int existingId)
                    return ServiceResult<SaleDisputeRow>.Success(ReadDispute(connection, existingId),
                        "This sale already has an open dispute; the saved record was returned.");

                if (HasPendingVoidRequest(connection, saleId))
                    throw new ValidationException("A void request is already waiting for approval. Resolve that request before raising a dispute.");

                var stamp = NowStamp();
                _db.Execute(connection, @"
INSERT INTO sale_disputes(sale_id, reason_code, reason_text, raised_by_id, raised_by_name, created_at)
VALUES(@saleId, @code, @text, @userId, @name, @at);",
                    new { saleId, code, text, userId = actor.Id, name = actor.Name, at = stamp });
                var id = (int)_db.NextId(connection);
                _audit.Record(connection, actor, Modules.Sales, "sale_dispute_raised", "sale_disputes",
                    id.ToString(CultureInfo.InvariantCulture), newValue: code,
                    details: sale.Code + ": dispute raised; reason recorded in linked dispute " + id + ".");
                return ServiceResult<SaleDisputeRow>.Success(ReadDispute(connection, id));
            }, outcome);
        }
        catch (ValidationException exception) { return Failed<SaleDisputeRow>(outcome, exception.Message); }
        catch (Exception exception)
        {
            _log.Error($"A dispute for sale {saleId} could not be raised.", exception);
            return Failed<SaleDisputeRow>(outcome, "The dispute outcome is unconfirmed. Refresh the dispute history before trying again.");
        }
    }

    /// <summary>Append one note or evidence description. Neither can resolve or edit a dispute.</summary>
    public ServiceResult<SaleDisputeNote> AddDisputeNote(User? user, int disputeId, string? kind, string? body)
    {
        var noteKind = (kind ?? string.Empty).Trim().ToLowerInvariant();
        if (noteKind is not (NoteKind or EvidenceKind))
            return ServiceResult<SaleDisputeNote>.Fail("Choose Note or Evidence.");
        var clean = (body ?? string.Empty).Trim();
        if (clean.Length < 3)
            return ServiceResult<SaleDisputeNote>.Fail("Write at least three characters for the note or evidence description.");
        var outcome = new TransactionOutcome();
        try
        {
            return _db.Tx(connection =>
            {
                var actor = RequireControl(connection, user, Modules.SalesDisputeRaise);
                if (!actor.IsOwner && actor.Kind is not (UserRole.Cashier or UserRole.Manager))
                    throw new ValidationException("Only a Cashier, Manager, or Owner may add dispute notes/evidence.");
                var dispute = _db.QuerySingle<DisputeHead>(connection,
                    "SELECT id, sale_id AS saleId FROM sale_disputes WHERE id = @id;", new { id = disputeId })
                    ?? throw new ValidationException("That dispute is no longer in this shop's database.");
                if (!IsDisputeOpen(connection, disputeId))
                    throw new ValidationException("This dispute is resolved; its notes and evidence are locked.");

                var stamp = NowStamp();
                _db.Execute(connection, @"
INSERT INTO sale_dispute_notes(dispute_id, note_kind, body, user_id, user_name, created_at)
VALUES(@disputeId, @kind, @body, @userId, @userName, @at);",
                    new { disputeId, kind = noteKind, body = clean, userId = actor.Id, userName = actor.Name, at = stamp });
                var id = (int)_db.NextId(connection);
                _audit.Record(connection, actor, Modules.Sales, "sale_dispute_note", "sale_dispute_notes",
                    id.ToString(CultureInfo.InvariantCulture), newValue: noteKind,
                    details: "Dispute " + disputeId + " for sale " + dispute.SaleId + ": " + noteKind
                        + " appended (" + clean.Length.ToString(CultureInfo.InvariantCulture) + " characters).");
                return ServiceResult<SaleDisputeNote>.Success(new SaleDisputeNote
                {
                    Id = id, DisputeId = disputeId, Kind = noteKind, Body = clean,
                    UserName = actor.Name, CreatedAt = stamp
                });
            }, outcome);
        }
        catch (ValidationException exception) { return Failed<SaleDisputeNote>(outcome, exception.Message); }
        catch (Exception exception)
        {
            _log.Error($"A note for dispute {disputeId} could not be added.", exception);
            return Failed<SaleDisputeNote>(outcome, "The note outcome is unconfirmed. Refresh the dispute history before trying again.");
        }
    }

    /// <summary>
    /// Create one durable void/reversal request. Same-shift under Rs 10,000 needs a designated
    /// Supervisor approval; Rs 10,000+ needs distinct Owner and Supervisor approvals. Old-shift,
    /// legacy and resolved-dispute-source requests require a designated Supervisor plus Owner approval.
    /// Active disputes cannot be voided.
    /// </summary>
    public ServiceResult<SaleVoidActionResult> RequestVoid(User? user, int saleId, string? reasonCode,
        string? reasonText, string? operationId = null)
    {
        if (!TryReason(reasonCode, reasonText, VoidReasonCodes, out var code, out var text, out var error))
            return ServiceResult<SaleVoidActionResult>.Fail(error!);
        var outcome = new TransactionOutcome();
        try
        {
            return _db.Tx(connection =>
            {
                var actor = RequireControl(connection, user, Modules.SalesVoidRequest);
                var sale = LoadSale(connection, saleId);

                var saved = _db.QuerySingle<VoidRecordRow>(connection, @"
SELECT id, result_kind AS resultKind, return_codes AS resultCode
FROM sale_void_records WHERE sale_id = @saleId ORDER BY id DESC LIMIT 1;", new { saleId });
                if (saved is not null)
                    return new ServiceResult<SaleVoidActionResult>
                    {
                        Ok = true,
                        Value = new SaleVoidActionResult
                        {
                            SaleId = saleId, IsFinalized = true, IsReplay = true,
                            ResultKind = saved.ResultKind, ResultCode = saved.ResultCode,
                            Message = "This bill already has a saved " + saved.ResultKind + " result; it was not voided again."
                        }
                    };

                if (HasOpenDispute(_db, connection, saleId))
                    throw new ValidationException("This sale is DISPUTED. The Owner must resolve the dispute before any void request.");
                if (!IsLiveSale(sale.Status))
                    throw new ValidationException("This bill is not an active sale and has no saved void result to replay.");

                var pending = _db.QuerySingle<int?>(connection, @"
SELECT id FROM sale_void_requests q
WHERE q.sale_id = @saleId
  AND NOT EXISTS (SELECT 1 FROM sale_void_records v WHERE v.request_id = q.id)
ORDER BY q.id DESC LIMIT 1;", new { saleId });
                if (pending is int pendingId)
                    return new ServiceResult<SaleVoidActionResult>
                    {
                        Ok = true,
                        Value = new SaleVoidActionResult
                        {
                            RequestId = pendingId, SaleId = saleId, IsReplay = true,
                            Message = "This bill already has a pending void request. The saved request was returned; no second request was created."
                        }
                    };

                var currentShiftId = CashShiftGuard.CurrentOpenShiftId(_db, connection);
                var hasPriorDispute = HasAnyDispute(connection, saleId);
                var (mode, sourceClass) = ClassifyVoid(sale, currentShiftId, hasPriorDispute);
                RequireRequesterRole(actor, mode);

                var cleanOperation = (operationId ?? string.Empty).Trim();
                if (cleanOperation.Length == 0) cleanOperation = "void:" + saleId.ToString(CultureInfo.InvariantCulture)
                    + ":" + Guid.NewGuid().ToString("N");
                if (cleanOperation.Length > 160)
                    throw new ValidationException("The void request identity is too long. Nothing was written.");

                var requestShiftId = currentShiftId;
                var stamp = NowStamp();
                _db.Execute(connection, @"
INSERT INTO sale_void_requests(sale_id, operation_id, approval_mode, source_class,
  source_shift_id, request_shift_id, amount_paisa, reason_code, reason_text,
  requested_by_id, requested_by_name, requested_at)
VALUES(@saleId, @operationId, @mode, @sourceClass, @sourceShiftId, @requestShiftId,
  @amount, @code, @text, @userId, @userName, @at);",
                    new
                    {
                        saleId, operationId = cleanOperation, mode, sourceClass,
                        sourceShiftId = sale.ShiftId, requestShiftId,
                        amount = sale.TotalPaisa, code, text,
                        userId = actor.Id, userName = actor.Name, at = stamp
                    });
                var requestId = (int)_db.NextId(connection);
                _audit.Record(connection, actor, Modules.Sales, "sale_void_requested", "sale_void_requests",
                    requestId.ToString(CultureInfo.InvariantCulture), newValue: mode,
                    details: sale.Code + ": " + sourceClass + " request; " + code + "; " + text
                        + "; amount " + Money.Format(sale.TotalPaisa) + ".");
                return ServiceResult<SaleVoidActionResult>.Success(new SaleVoidActionResult
                {
                    RequestId = requestId, SaleId = saleId,
                    Message = "Void request saved. Required approval: " + ModeLabel(mode) + "."
                });
            }, outcome);
        }
        catch (ValidationException exception) { return Failed<SaleVoidActionResult>(outcome, exception.Message); }
        catch (Exception exception)
        {
            _log.Error($"A void request for sale {saleId} could not be saved.", exception);
            return Failed<SaleVoidActionResult>(outcome, "The request outcome is unconfirmed. Refresh the bill and exception history before trying again.");
        }
    }

    /// <summary>Append one stage of approval. Finalization rechecks the sale, returns, stock and dispute state.</summary>
    public ServiceResult<SaleVoidActionResult> ApproveVoid(User? user, int requestId)
    {
        var outcome = new TransactionOutcome();
        try
        {
            return _db.Tx(connection =>
            {
                var request = LoadRequest(connection, requestId);
                var actor = RequireControl(connection, user, ApprovalKey(request.ApprovalMode));
                var sale = LoadSale(connection, request.SaleId);

                var completed = _db.QuerySingle<VoidRecordRow>(connection, @"
SELECT id, result_kind AS resultKind, return_codes AS resultCode
FROM sale_void_records WHERE request_id = @id;", new { id = requestId });
                if (completed is not null)
                    return ServiceResult<SaleVoidActionResult>.Success(new SaleVoidActionResult
                    {
                        RequestId = requestId, SaleId = request.SaleId, IsFinalized = true, IsReplay = true,
                        ResultKind = completed.ResultKind, ResultCode = completed.ResultCode,
                        Message = "This request already has a saved " + completed.ResultKind + " result; no action was repeated."
                    });

                if (HasOpenDispute(_db, connection, request.SaleId))
                    throw new ValidationException("This sale became DISPUTED while approval was pending. The Owner must resolve it first; no approval was recorded.");
                RequireApproverRole(actor, request);
                RequireDifferentFromSaleMaker(sale, actor);
                if (actor.Id == request.RequestedById)
                    throw new ValidationException("The requester cannot approve their own void request.");

                var approvalRole = actor.IsOwner ? "owner" : "supervisor";
                var already = _db.QuerySingle<int?>(connection, @"
SELECT id FROM sale_void_approvals WHERE request_id = @requestId AND approval_role = @role;",
                    new { requestId, role = approvalRole });
                if (already is not null)
                    return ServiceResult<SaleVoidActionResult>.Success(new SaleVoidActionResult
                    {
                        RequestId = requestId, SaleId = request.SaleId, IsReplay = true,
                        Message = "Your " + approvalRole + " approval is already saved; no duplicate approval was added."
                    });

                var ownerDone = request.OwnerApproved || approvalRole == "owner";
                var supervisorDone = request.SupervisorApproved || approvalRole == "supervisor";
                var final = request.ApprovalMode == "same"
                    ? supervisorDone
                    : request.ApprovalMode == "large" ? ownerDone && supervisorDone
                    : ownerDone;

                if (final)
                    EnsureCanFinalizeSale(connection, sale);

                var stamp = NowStamp();
                _db.Execute(connection, @"
INSERT INTO sale_void_approvals(request_id, approval_role, approved_by_id, approved_by_name, approved_at)
VALUES(@requestId, @role, @userId, @userName, @at);",
                    new { requestId, role = approvalRole, userId = actor.Id, userName = actor.Name, at = stamp });
                _audit.Record(connection, actor, Modules.Sales, "sale_void_approved", "sale_void_approvals",
                    _db.NextId(connection).ToString(CultureInfo.InvariantCulture), newValue: approvalRole,
                    details: request.SaleCode + ": request " + requestId + "; " + approvalRole + " approval.");

                if (final)
                {
                    var recordId = ApplyVoidRecord(connection, sale, requestId, null,
                        request.ReasonText, actor, request.ApprovalMode);
                    var result = _db.QuerySingle<VoidRecordRow>(connection, @"
SELECT id, result_kind AS resultKind, return_codes AS resultCode
FROM sale_void_records WHERE id = @id;", new { id = recordId })!;
                    return ServiceResult<SaleVoidActionResult>.Success(new SaleVoidActionResult
                    {
                        RequestId = requestId, SaleId = sale.Id, IsFinalized = true,
                        ResultKind = result.ResultKind, ResultCode = result.ResultCode,
                        Message = "Saved " + result.ResultKind + " for " + sale.Code + ". The original bill remains in history."
                    });
                }

                return ServiceResult<SaleVoidActionResult>.Success(new SaleVoidActionResult
                {
                    RequestId = requestId, SaleId = sale.Id,
                    Message = request.ApprovalMode == "large"
                        ? "One approval saved. A distinct Owner and designated Supervisor approval are both required."
                        : "Approval saved; the request is waiting for its required approval."
                });
            }, outcome);
        }
        catch (ValidationException exception) { return Failed<SaleVoidActionResult>(outcome, exception.Message); }
        catch (Exception exception)
        {
            _log.Error($"Void request {requestId} could not be approved.", exception);
            return Failed<SaleVoidActionResult>(outcome, "The approval outcome is unconfirmed. Refresh the exception history before trying again.");
        }
    }

    /// <summary>Only a separately designated Supervisor can provide the overdue half of a 30-day dispute approval.</summary>
    public ServiceResult ApproveOverdueDisputeResolution(User? user, int disputeId)
    {
        var outcome = new TransactionOutcome();
        try
        {
            return _db.Tx(connection =>
            {
                var actor = RequireControl(connection, user, Modules.SalesDisputeResolve);
                if (!HasSupervisorAuthority(actor))
                    throw new ValidationException("The overdue approval requires the separate Sale Supervisor permission; the Owner resolves it independently.");
                var dispute = ReadDispute(connection, disputeId);
                if (!dispute.IsOpen) throw new ValidationException("This dispute is already resolved.");
                if (dispute.AgeDays < 30) throw new ValidationException("Dual approval is required only after this dispute reaches 30 days.");
                RequireDifferentFromSaleMaker(LoadSale(connection, dispute.SaleId), actor);
                var exists = _db.QuerySingle<int?>(connection, @"
SELECT id FROM sale_dispute_approvals WHERE dispute_id = @id AND approval_role = 'supervisor';",
                    new { id = disputeId });
                if (exists is int savedId)
                    return ServiceResult.Success("The Supervisor approval is already saved (record " + savedId + ").");
                var stamp = NowStamp();
                _db.Execute(connection, @"
INSERT INTO sale_dispute_approvals(dispute_id, approval_role, approved_by_id, approved_by_name, approved_at)
VALUES(@id, 'supervisor', @userId, @name, @at);",
                    new { id = disputeId, userId = actor.Id, name = actor.Name, at = stamp });
                var approvalId = (int)_db.NextId(connection);
                _audit.Record(connection, actor, Modules.Sales, "sale_dispute_overdue_approved", "sale_dispute_approvals",
                    approvalId.ToString(CultureInfo.InvariantCulture), newValue: "supervisor",
                    details: "Dispute " + disputeId + " for " + dispute.SaleCode + ": Supervisor approval recorded; Owner resolution still required.");
                return ServiceResult.Success();
            }, outcome);
        }
        catch (ValidationException exception) { return Failed(outcome, exception.Message); }
        catch (Exception exception)
        {
            _log.Error($"The overdue approval for dispute {disputeId} could not be recorded.", exception);
            return Failed(outcome, "The approval outcome is unconfirmed. Refresh the dispute history before trying again.");
        }
    }

    /// <summary>
    /// Owner resolution choices: voided (unpaid void or fully returned/settled reversal), valid,
    /// non-cash write-off, or escalate. Escalation is recorded but leaves the dispute open.
    /// </summary>
    public ServiceResult<SaleDisputeResolutionRow> ResolveDispute(User? user, int disputeId, string? resolution,
        string? reasonText, long writeoffAmountPaisa = 0)
    {
        var outcome = new TransactionOutcome();
        var cleanOutcome = (resolution ?? string.Empty).Trim().ToLowerInvariant();
        var cleanReason = (reasonText ?? string.Empty).Trim();
        if (cleanOutcome is not (ResolutionVoided or ResolutionValid or ResolutionWriteoff or ResolutionEscalated))
            return ServiceResult<SaleDisputeResolutionRow>.Fail("Choose voided, valid, write-off, or escalate.");
        if (cleanReason.Length < 3)
            return ServiceResult<SaleDisputeResolutionRow>.Fail("Write at least three characters explaining the resolution.");
        if (cleanOutcome != ResolutionWriteoff && writeoffAmountPaisa != 0)
            return ServiceResult<SaleDisputeResolutionRow>.Fail("Only a non-cash write-off may have an amount.");
        try
        {
            return _db.Tx(connection =>
            {
                var actor = RequireOwner(connection, user, Modules.SalesDisputeResolve);
                var dispute = ReadDispute(connection, disputeId);
                if (!dispute.IsOpen) throw new ValidationException("This dispute is already resolved.");
                var sale = LoadSale(connection, dispute.SaleId);
                if (!IsLiveSale(sale.Status))
                    throw new ValidationException("The sale is no longer active; refresh its linked exception history before resolving.");
                if (dispute.RequiresDualApproval)
                {
                    var supervisorApproval = _db.QuerySingle<ApprovalActor>(connection, @"
SELECT approved_by_id AS userId, approved_by_name AS userName
FROM sale_dispute_approvals WHERE dispute_id = @id AND approval_role = 'supervisor';", new { id = disputeId });
                    if (supervisorApproval is null || sale.UserId is not int sellerId
                        || supervisorApproval.UserId == actor.Id || supervisorApproval.UserId == sellerId)
                        throw new ValidationException("This dispute is 30 days old. A distinct designated Supervisor who did not make the sale, and the Owner's resolution, are both required.");
                }

                var stamp = NowStamp();
                int? voidRecordId = null;
                if (cleanOutcome == ResolutionVoided)
                {
                    EnsureCanFinalizeSale(connection, sale);
                    voidRecordId = ApplyVoidRecord(connection, sale, null, disputeId, cleanReason, actor, "dispute_resolution");
                }
                if (cleanOutcome == ResolutionWriteoff)
                {
                    if (writeoffAmountPaisa <= 0)
                        throw new ValidationException("Enter a positive write-off amount. No cash or wallet movement will be created.");
                    if (sale.CustomerId is not int customerId)
                        throw new ValidationException("A non-cash write-off needs a customer Khata on the disputed bill.");
                    var ledger = CustomerSettlementLedger.Read(_db, connection, customerId);
                    var bill = ledger.Bill(sale.Id);
                    if (bill is null || writeoffAmountPaisa > bill.CreditRemainingPaisa)
                        throw new ValidationException("The write-off cannot exceed this bill's currently outstanding Khata.");
                    var balance = _db.QuerySingle<long?>(connection,
                        "SELECT balance_paisa FROM customers WHERE id = @id AND active = 1;", new { id = customerId });
                    if (balance is null || writeoffAmountPaisa > balance.Value)
                        throw new ValidationException("The write-off cannot exceed the customer's current positive Khata.");
                }

                _db.Execute(connection, @"
INSERT INTO sale_dispute_resolutions(dispute_id, sale_id, outcome, amount_paisa, reason_text,
  void_record_id, resolved_by_id, resolved_by_name, created_at)
VALUES(@disputeId, @saleId, @outcome, @amount, @reason, @voidRecordId, @userId, @userName, @at);",
                    new
                    {
                        disputeId, saleId = sale.Id, outcome = cleanOutcome,
                        amount = cleanOutcome == ResolutionWriteoff ? writeoffAmountPaisa : 0L,
                        reason = cleanReason, voidRecordId,
                        userId = actor.Id, userName = actor.Name, at = stamp
                    });
                var resolutionId = (int)_db.NextId(connection);

                if (cleanOutcome == ResolutionWriteoff)
                {
                    var customerId = sale.CustomerId!.Value;
                    _db.Execute(connection, @"
INSERT INTO customer_dispute_adjustments(resolution_id, dispute_id, sale_id, customer_id,
  amount_paisa, reason_text, user_id, user_name, created_at)
VALUES(@resolutionId, @disputeId, @saleId, @customerId, @amount, @reason, @userId, @userName, @at);",
                        new
                        {
                            resolutionId, disputeId, saleId = sale.Id, customerId,
                            amount = writeoffAmountPaisa, reason = cleanReason,
                            userId = actor.Id, userName = actor.Name, at = stamp
                        });
                    var changed = _db.Execute(connection, @"
UPDATE customers SET balance_paisa = balance_paisa - @amount
WHERE id = @customerId AND active = 1 AND balance_paisa >= @amount;",
                        new { amount = writeoffAmountPaisa, customerId });
                    if (changed != 1) throw new ValidationException("The customer's Khata changed; no write-off was posted. Refresh and review it again.");
                }

                _audit.Record(connection, actor, Modules.Sales, "sale_dispute_resolved", "sale_dispute_resolutions",
                    resolutionId.ToString(CultureInfo.InvariantCulture), newValue: cleanOutcome,
                    details: dispute.SaleCode + ": dispute " + disputeId + "; " + cleanOutcome
                        + (cleanOutcome == ResolutionWriteoff ? " " + Money.Format(writeoffAmountPaisa) + " non-cash" : string.Empty)
                        + "; " + cleanReason + (dispute.RequiresDualApproval ? "; overdue Supervisor approval + Owner resolution." : string.Empty));
                return ServiceResult<SaleDisputeResolutionRow>.Success(new SaleDisputeResolutionRow
                {
                    Id = resolutionId, DisputeId = disputeId, Outcome = cleanOutcome,
                    AmountPaisa = cleanOutcome == ResolutionWriteoff ? writeoffAmountPaisa : 0,
                    ReasonText = cleanReason, ResolvedByName = actor.Name, CreatedAt = stamp
                }, cleanOutcome == ResolutionEscalated
                    ? "Escalation recorded. The dispute remains open and the sale stays frozen."
                    : "Resolution saved as a linked record; the original sale and its entries remain intact.");
            }, outcome);
        }
        catch (ValidationException exception) { return Failed<SaleDisputeResolutionRow>(outcome, exception.Message); }
        catch (Exception exception)
        {
            _log.Error($"Dispute {disputeId} could not be resolved.", exception);
            return Failed<SaleDisputeResolutionRow>(outcome, "The resolution outcome is unconfirmed. Refresh the dispute and customer history before trying again.");
        }
    }

    /// <summary>All workflow events, including voids, dispute raises/notes, approvals and resolutions.</summary>
    public ServiceResult<List<SaleExceptionReportRow>> ExceptionReport(User? user, int limit = 500)
    {
        if (limit is < 1 or > 2000)
            return ServiceResult<List<SaleExceptionReportRow>>.Fail("Choose between 1 and 2000 exception rows.");
        try
        {
            return _db.Read(connection =>
            {
                var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Sales, Modules.Reports);
                var rows = _db.Query<SaleExceptionReportRow>(connection, @"
SELECT eventId AS id, saleId AS saleId, saleCode AS saleCode, eventType AS eventType,
       eventLabel AS eventLabel, actorName AS actorName, createdAt AS createdAt,
       details AS details, ageDays AS ageDays, prominent AS isProminent
FROM (
  SELECT q.id AS eventId, q.sale_id AS saleId, s.code AS saleCode, 'void_request' AS eventType,
         'Void requested · ' || q.approval_mode AS eventLabel, q.requested_by_name AS actorName,
         q.requested_at AS createdAt, q.reason_code || ': ' || q.reason_text AS details,
         0 AS ageDays, 0 AS prominent
  FROM sale_void_requests q JOIN sales s ON s.id = q.sale_id
  UNION ALL
  SELECT a.id, q.sale_id, s.code, 'void_approval', 'Void approved · ' || a.approval_role,
         a.approved_by_name, a.approved_at, q.reason_code || ': ' || q.reason_text, 0, 0
  FROM sale_void_approvals a JOIN sale_void_requests q ON q.id = a.request_id JOIN sales s ON s.id = q.sale_id
  UNION ALL
  SELECT a.id, d.sale_id, s.code, 'dispute_approval', 'Overdue dispute approval · Supervisor',
         a.approved_by_name, a.approved_at, 'Dispute ' || d.id || ': separate 30-day approval',
         CAST(MAX(0, julianday(@now) - julianday(d.created_at)) AS INTEGER),
         CASE WHEN NOT EXISTS (SELECT 1 FROM sale_dispute_resolutions x WHERE x.dispute_id = d.id AND x.outcome <> 'escalated')
                   AND julianday(@now) - julianday(d.created_at) >= 15 THEN 1 ELSE 0 END
  FROM sale_dispute_approvals a JOIN sale_disputes d ON d.id = a.dispute_id JOIN sales s ON s.id = d.sale_id
  UNION ALL
  SELECT v.id, v.sale_id, s.code, v.result_kind, upper(v.result_kind), v.completed_by_name,
         v.created_at, v.reason_text || CASE WHEN v.return_codes = '' THEN '' ELSE ' · Returns ' || v.return_codes END,
         0, 0
  FROM sale_void_records v JOIN sales s ON s.id = v.sale_id
  UNION ALL
  SELECT d.id, d.sale_id, s.code, 'dispute_raised', 'Dispute raised', d.raised_by_name,
         d.created_at, d.reason_code || ': ' || d.reason_text,
         CAST(MAX(0, julianday(@now) - julianday(d.created_at)) AS INTEGER),
         CASE WHEN NOT EXISTS (SELECT 1 FROM sale_dispute_resolutions x WHERE x.dispute_id = d.id AND x.outcome <> 'escalated')
                   AND julianday(@now) - julianday(d.created_at) >= 15 THEN 1 ELSE 0 END
  FROM sale_disputes d JOIN sales s ON s.id = d.sale_id
  UNION ALL
  SELECT n.id, d.sale_id, s.code, 'dispute_' || n.note_kind, 'Dispute ' || n.note_kind,
         n.user_name, n.created_at, n.body,
         CAST(MAX(0, julianday(@now) - julianday(d.created_at)) AS INTEGER),
         CASE WHEN NOT EXISTS (SELECT 1 FROM sale_dispute_resolutions x WHERE x.dispute_id = d.id AND x.outcome <> 'escalated')
                   AND julianday(@now) - julianday(d.created_at) >= 15 THEN 1 ELSE 0 END
  FROM sale_dispute_notes n JOIN sale_disputes d ON d.id = n.dispute_id JOIN sales s ON s.id = d.sale_id
  UNION ALL
  SELECT r.id, r.sale_id, s.code, 'dispute_resolution', 'Dispute ' || r.outcome,
         r.resolved_by_name, r.created_at,
         r.reason_text || CASE WHEN r.amount_paisa > 0 THEN ' · ' || r.amount_paisa || ' paisa non-cash' ELSE '' END,
         CAST(MAX(0, julianday(@now) - julianday(d.created_at)) AS INTEGER),
         CASE WHEN r.outcome = 'escalated' AND NOT EXISTS
                   (SELECT 1 FROM sale_dispute_resolutions x WHERE x.dispute_id = d.id AND x.outcome <> 'escalated')
                   AND julianday(@now) - julianday(d.created_at) >= 15 THEN 1 ELSE 0 END
  FROM sale_dispute_resolutions r JOIN sale_disputes d ON d.id = r.dispute_id JOIN sales s ON s.id = r.sale_id
) ORDER BY createdAt DESC, id DESC LIMIT @limit;", new { now = NowStamp(), limit });
                return ServiceResult<List<SaleExceptionReportRow>>.Success(rows);
            });
        }
        catch (ValidationException exception) { return ServiceResult<List<SaleExceptionReportRow>>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The sale exception report could not be read.", exception);
            return ServiceResult<List<SaleExceptionReportRow>>.Fail("The sale exception report could not be read. Refresh and try again.");
        }
    }

    /// <summary>One sale's latest pending request, used to show its required approvers.</summary>
    public ServiceResult<SaleVoidRequestRow> PendingVoidRequest(User? user, int saleId)
    {
        try
        {
            return _db.Read(connection =>
            {
                RequireReader(connection, user);
                var request = _db.QuerySingle<SaleVoidRequestRow>(connection, RequestSelect + @"
WHERE q.sale_id = @saleId AND NOT EXISTS (SELECT 1 FROM sale_void_records v WHERE v.request_id = q.id)
ORDER BY q.id DESC LIMIT 1;", new { saleId });
                if (request is null) throw new ValidationException("This bill has no pending void request.");
                return ServiceResult<SaleVoidRequestRow>.Success(request);
            });
        }
        catch (ValidationException exception) { return ServiceResult<SaleVoidRequestRow>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error($"The pending void request for sale {saleId} could not be read.", exception);
            return ServiceResult<SaleVoidRequestRow>.Fail("The pending void request could not be read.");
        }
    }

    private const string DisputeSelect = @"
SELECT d.id AS id, d.sale_id AS saleId, s.code AS saleCode,
       IFNULL(c.name, '') AS customer, s.total_paisa AS saleAmountPaisa,
       s.user_id AS saleUserId, d.reason_code AS reasonCode, d.reason_text AS reasonText,
       d.raised_by_name AS raisedByName, d.created_at AS createdAt,
       CAST(MAX(0, julianday(@now) - julianday(d.created_at)) AS INTEGER) AS ageDays,
       CASE WHEN NOT EXISTS (SELECT 1 FROM sale_dispute_resolutions x
                             WHERE x.dispute_id = d.id AND x.outcome <> 'escalated') THEN 1 ELSE 0 END AS isOpen,
       CASE WHEN EXISTS (SELECT 1 FROM sale_dispute_resolutions x
                         WHERE x.dispute_id = d.id AND x.outcome = 'escalated') THEN 1 ELSE 0 END AS hasEscalation,
       IFNULL((SELECT x.outcome FROM sale_dispute_resolutions x WHERE x.dispute_id = d.id ORDER BY x.id DESC LIMIT 1), '') AS latestOutcome
FROM sale_disputes d JOIN sales s ON s.id = d.sale_id
LEFT JOIN customers c ON c.id = s.customer_id ";

    private const string RequestSelect = @"
SELECT q.id AS id, q.sale_id AS saleId, s.code AS saleCode,
       q.approval_mode AS approvalMode, q.source_class AS sourceClass,
       q.amount_paisa AS amountPaisa, s.user_id AS saleUserId, q.requested_by_id AS requestedById,
       q.reason_code AS reasonCode, q.reason_text AS reasonText, q.requested_by_name AS requestedByName,
       q.requested_at AS requestedAt,
       CASE WHEN EXISTS (SELECT 1 FROM sale_void_approvals a WHERE a.request_id = q.id AND a.approval_role = 'owner') THEN 1 ELSE 0 END AS ownerApproved,
       CASE WHEN EXISTS (SELECT 1 FROM sale_void_approvals a WHERE a.request_id = q.id AND a.approval_role = 'supervisor') THEN 1 ELSE 0 END AS supervisorApproved,
       CASE WHEN EXISTS (SELECT 1 FROM sale_void_records v WHERE v.request_id = q.id) THEN 1 ELSE 0 END AS isComplete,
       IFNULL((SELECT v.result_kind FROM sale_void_records v WHERE v.request_id = q.id), '') AS resultKind,
       IFNULL((SELECT v.return_codes FROM sale_void_records v WHERE v.request_id = q.id), '') AS resultCode
FROM sale_void_requests q JOIN sales s ON s.id = q.sale_id ";

    private SaleDisputeRow ReadDispute(SqliteConnection connection, int id) =>
        _db.QuerySingle<SaleDisputeRow>(connection, DisputeSelect + "WHERE d.id = @id;",
            new { now = NowStamp(), id }) ?? throw new ValidationException("That dispute was not found.");

    private SaleVoidRequestRow LoadRequest(SqliteConnection connection, int id) =>
        _db.QuerySingle<SaleVoidRequestRow>(connection, RequestSelect + "WHERE q.id = @id;", new { id })
            ?? throw new ValidationException("That void request was not found.");

    private SaleRow LoadSale(SqliteConnection connection, int id) =>
        _db.QuerySingle<SaleRow>(connection, @"
SELECT id, code, status, date, total_paisa AS totalPaisa, paid_paisa AS paidPaisa,
       due_paisa AS duePaisa, customer_id AS customerId, shift_id AS shiftId,
       user_id AS userId
FROM sales WHERE id = @id;", new { id })
        ?? throw new ValidationException("That sale was not found.");

    private bool IsDisputeOpen(SqliteConnection connection, int disputeId) =>
        (_db.QuerySingle<int?>(connection, @"
SELECT 1 FROM sale_disputes d WHERE d.id = @id
  AND NOT EXISTS (SELECT 1 FROM sale_dispute_resolutions r
                  WHERE r.dispute_id = d.id AND r.outcome <> 'escalated');", new { id = disputeId }) ?? 0) == 1;

    private bool HasAnyDispute(SqliteConnection connection, int saleId) =>
        _db.Query<int>(connection, "SELECT 1 FROM sale_disputes WHERE sale_id = @saleId LIMIT 1;", new { saleId }).Count > 0;

    private bool HasPendingVoidRequest(SqliteConnection connection, int saleId) =>
        _db.Query<int>(connection, @"
SELECT 1 FROM sale_void_requests q WHERE q.sale_id = @saleId
  AND NOT EXISTS (SELECT 1 FROM sale_void_records v WHERE v.request_id = q.id) LIMIT 1;", new { saleId }).Count > 0;

    private User RequireReader(SqliteConnection connection, User? user) =>
        SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Sales);

    private User RequireControl(SqliteConnection connection, User? user, string key)
    {
        var actor = RequireReader(connection, user);
        if (!_permissions.Can(actor, key))
            throw new ValidationException("The Owner has not granted this specific sale-control permission. No action was written.");
        return actor;
    }

    private User RequireOwner(SqliteConnection connection, User? user, string key)
    {
        var actor = RequireControl(connection, user, key);
        if (!actor.IsOwner)
            throw new ValidationException("Only the Owner may resolve a sale dispute.");
        return actor;
    }

    private void RequireRequesterRole(User actor, string mode)
    {
        if (mode is "cross" or "legacy" or "disputed")
        {
            if (!HasSupervisorAuthority(actor))
                throw new ValidationException("An old-shift, legacy or resolved-dispute-source request requires the separate Sale Supervisor permission.");
            return;
        }
        if (actor.Kind != UserRole.Cashier)
            throw new ValidationException("Same-shift requests in this approval matrix are made by a Cashier; a separately designated Supervisor approves.");
    }

    private void RequireApproverRole(User actor, SaleVoidRequestRow request)
    {
        if (request.ApprovalMode == "same")
        {
            if (!HasSupervisorAuthority(actor))
                throw new ValidationException("A same-shift void under Rs 10,000 needs the separate Sale Supervisor permission.");
            return;
        }
        if (request.ApprovalMode == "large")
        {
            if (!actor.IsOwner && !HasSupervisorAuthority(actor))
                throw new ValidationException("A Rs 10,000+ same-shift void needs separate Owner and designated Supervisor approvals.");
            return;
        }
        if (!actor.IsOwner)
            throw new ValidationException("An old-shift, legacy or resolved-dispute-source void needs Owner approval.");
    }

    private static string ApprovalKey(string mode) => mode switch
    {
        "same" => Modules.SalesVoidApproveSame,
        "large" => Modules.SalesVoidApproveLarge,
        _ => Modules.SalesVoidApproveCross
    };

    private static (string Mode, string SourceClass) ClassifyVoid(SaleRow sale, int? currentShiftId, bool hasPriorDispute)
    {
        if (hasPriorDispute) return ("disputed", "disputed");
        if (sale.ShiftId is null) return ("legacy", "legacy");
        if (currentShiftId is int open && open == sale.ShiftId.Value)
            return sale.TotalPaisa >= LargeVoidThresholdPaisa ? ("large", "same_shift") : ("same", "same_shift");
        return ("cross", "old_shift");
    }

    private static string ModeLabel(string mode) => mode switch
    {
        "same" => "designated Supervisor",
        "large" => "both Owner and designated Supervisor",
        _ => "Owner after designated Supervisor request"
    };

    private static bool IsLiveSale(string? status) =>
        status is "paid" or "partial" or "credit";

    private void EnsureCanFinalizeSale(SqliteConnection connection, SaleRow sale)
    {
        if (!IsLiveSale(sale.Status))
            throw new ValidationException("The bill is no longer active. No second void or reversal was made.");
        if (sale.PaidPaisa == 0)
        {
            if (sale.DuePaisa != sale.TotalPaisa)
                throw new ValidationException("This bill has a payment/credit mismatch; it is not an uncollected bill and cannot use the unpaid void path.");
            var received = _db.QuerySingle<int?>(connection, @"
SELECT 1 FROM payments WHERE sale_id = @saleId AND amount_paisa > 0 LIMIT 1;", new { saleId = sale.Id });
            if (received is not null)
                throw new ValidationException("A payment row exists for this bill. Use Returns/reversal; it cannot be treated as uncollected.");
            var anyReturn = _db.QuerySingle<int?>(connection, @"
SELECT 1 FROM sale_returns WHERE sale_id = @saleId
UNION ALL SELECT 1 FROM provisional_returns WHERE linked_sale_id = @saleId AND status = 'linked'
LIMIT 1;", new { saleId = sale.Id });
            if (anyReturn is not null)
                throw new ValidationException("This bill already has return history. Finish an exact Returns/reversal instead of using the unpaid void path.");
            if (sale.CustomerId is int customerId)
            {
                var bill = CustomerSettlementLedger.Read(_db, connection, customerId).Bill(sale.Id);
                if (bill is null || bill.CreditRemainingPaisa != sale.DuePaisa)
                    throw new ValidationException("A collection has already reduced this bill's Khata. Use Returns/reversal; this is not an uncollected bill.");
            }
            return;
        }

        EnsureFullReturn(connection, sale);
    }

    private void EnsureFullReturn(SqliteConnection connection, SaleRow sale)
    {
        var returnedPaisa = _db.QuerySingle<long>(connection, @"
SELECT IFNULL((SELECT SUM(refund_paisa) FROM sale_returns WHERE sale_id = @saleId), 0)
     + IFNULL((SELECT SUM(refund_paisa) FROM provisional_returns WHERE linked_sale_id = @saleId AND status = 'linked'), 0);",
            new { saleId = sale.Id });
        if (returnedPaisa != sale.TotalPaisa)
            throw new ValidationException("A paid/partial bill cannot be voided directly. First complete Returns/reversal for exactly "
                + Money.Format(sale.TotalPaisa) + " (currently recorded " + Money.Format(returnedPaisa) + ").");

        var unreturned = _db.QuerySingle<int?>(connection, @"
SELECT si.id FROM sale_items si
WHERE si.sale_id = @saleId
  AND si.qty_base > IFNULL((SELECT SUM(r.qty_base) FROM sale_returns r WHERE r.sale_item_id = si.id), 0)
      + IFNULL((SELECT SUM(a.qty_base) FROM provisional_return_allocations a
                JOIN provisional_items pi ON pi.id = a.provisional_item_id
                JOIN provisional_returns pr ON pr.id = pi.provisional_id
                WHERE a.sale_item_id = si.id AND pr.status = 'linked'), 0) + 0.0005
LIMIT 1;", new { saleId = sale.Id });
        if (unreturned is not null)
            throw new ValidationException("Every sale line must be reversed through Returns before the bill can be marked Reversed.");

        var unsettled = _db.QuerySingle<int?>(connection, @"
SELECT 1 FROM sale_returns r
WHERE r.sale_id = @saleId AND IFNULL(r.unsettled_paisa, 0) > 0
LIMIT 1;", new { saleId = sale.Id });
        if (unsettled is not null)
            throw new ValidationException("An online refund is still pending. Confirm that the money actually left the wallet before marking this bill Reversed.");

        var unpaidOnline = _db.QuerySingle<int?>(connection, @"
SELECT 1 FROM sale_returns r
WHERE r.sale_id = @saleId AND IFNULL(r.online_refund_paisa, 0) > 0
  AND NOT EXISTS (
      SELECT 1 FROM online_entries o JOIN sale_returns anchor ON anchor.id = o.return_id
      WHERE anchor.code = r.code AND o.direction = 'out')
LIMIT 1;", new { saleId = sale.Id });
        if (unpaidOnline is not null)
            throw new ValidationException("A recorded online refund has no confirmed wallet outflow. The bill cannot be marked Reversed yet.");
    }

    private int ApplyVoidRecord(SqliteConnection connection, SaleRow sale, int? requestId, int? disputeId,
        string reason, User actor, string approvalMode)
    {
        EnsureCanFinalizeSale(connection, sale);
        var isUnpaid = sale.PaidPaisa == 0;
        var returnIds = isUnpaid ? new List<ReturnLink>() : _db.Query<ReturnLink>(connection, @"
SELECT id, code FROM sale_returns WHERE sale_id = @saleId ORDER BY id;", new { saleId = sale.Id });
        var provisionalIds = isUnpaid ? new List<ProvisionalLink>() : _db.Query<ProvisionalLink>(connection, @"
SELECT id, code FROM provisional_returns
WHERE linked_sale_id = @saleId AND status = 'linked' ORDER BY id;", new { saleId = sale.Id });
        var codes = returnIds.Select(item => item.Code).Concat(provisionalIds.Select(item => item.Code))
            .Where(item => !string.IsNullOrWhiteSpace(item)).Distinct(StringComparer.Ordinal).ToList();
        var allCount = returnIds.Count + provisionalIds.Count;
        var stamp = NowStamp();
        _db.Execute(connection, @"
INSERT INTO sale_void_records(sale_id, request_id, dispute_id, result_kind, amount_paisa,
  linked_return_count, return_codes, reason_text, completed_by_id, completed_by_name, created_at)
VALUES(@saleId, @requestId, @disputeId, @kind, @amount, @count, @codes, @reason, @userId, @userName, @at);",
            new
            {
                saleId = sale.Id, requestId, disputeId,
                kind = isUnpaid ? "void" : "reversed", amount = sale.TotalPaisa,
                count = allCount, codes = string.Join(", ", codes), reason,
                userId = actor.Id, userName = actor.Name, at = stamp
            });
        var recordId = (int)_db.NextId(connection);

        if (isUnpaid)
        {
            RestoreSaleStock(connection, sale.Id, sale.Code, recordId, actor, stamp);
            if (sale.CustomerId is int customerId && sale.DuePaisa > 0)
                WriteUncollectedKhataOffset(connection, sale, recordId, customerId, reason, actor, stamp);
        }
        else
        {
            foreach (var item in returnIds)
                _db.Execute(connection, "INSERT INTO sale_void_return_links(void_record_id, return_id) VALUES(@recordId, @returnId);",
                    new { recordId, returnId = item.Id });
            foreach (var item in provisionalIds)
                _db.Execute(connection, "INSERT INTO sale_void_provisional_links(void_record_id, provisional_return_id) VALUES(@recordId, @returnId);",
                    new { recordId, returnId = item.Id });
        }

        // Unpaid voids reverse their full Rx points; paid reversals have already been reversed by
        // each linked RET/PR allocation, so this writes only any genuinely unreturned remainder.
        DoctorPointsService.ReverseVoid(_db, _audit, connection, sale.Id, recordId, actor, stamp);

        // A new uncollected bill earned zero loyalty points (D-57 awards only money received).
        // Paid/partial reversals arrive here only after full RET/linked-PR events, which already
        // adjusted the buyer's points. This final status row must not adjust them a second time.
        var nextStatus = isUnpaid ? "void" : "reversed";
        var changed = _db.Execute(connection, @"
UPDATE sales SET status = @nextStatus WHERE id = @saleId AND status = @oldStatus;",
            new { nextStatus, saleId = sale.Id, oldStatus = sale.Status });
        if (changed != 1)
            throw new ValidationException("The sale status changed before the final write. No result was recorded; refresh and review.");

        var approvers = requestId is int savedRequest
            ? string.Join(" + ", _db.Query<string>(connection, @"
SELECT approved_by_name FROM sale_void_approvals WHERE request_id = @id ORDER BY approval_role;", new { id = savedRequest }))
            : actor.Name;
        _audit.Record(connection, actor, Modules.Sales, "sale_void_completed", "sale_void_records",
            recordId.ToString(CultureInfo.InvariantCulture), oldValue: sale.Status, newValue: nextStatus,
            details: sale.Code + ": " + nextStatus + "; " + Money.Format(sale.TotalPaisa)
                + "; reason " + reason + "; approvals/resolution " + approvers
                + (codes.Count == 0 ? string.Empty : "; linked Returns " + string.Join(", ", codes))
                + "; mode " + approvalMode + ".");
        return recordId;
    }

    private void RestoreSaleStock(SqliteConnection connection, int saleId, string saleCode, int voidRecordId,
        User actor, string stamp)
    {
        var items = _db.Query<SaleStockRow>(connection, @"
SELECT id AS saleItemId, product_id AS productId, batch_id AS batchId,
       qty_base AS qtyBase, IFNULL(name_snapshot, '') AS name
FROM sale_items WHERE sale_id = @saleId ORDER BY id;", new { saleId });
        foreach (var item in items)
        {
            if (item.QtyBase <= 0 || !double.IsFinite(item.QtyBase))
                throw new ValidationException("A sale line has invalid stock quantity; no stock was restored.");
            var batchId = item.BatchId ?? _db.QuerySingle<int?>(connection, @"
SELECT id FROM batches WHERE product_id = @productId AND active = 1
ORDER BY (expiry_date IS NULL OR expiry_date = '') ASC, expiry_date DESC, id DESC LIMIT 1;",
                new { productId = item.ProductId });
            if (batchId is null)
                throw new ValidationException(item.Name + " has no batch to receive the voided stock. Nothing was voided.");
            StockPolicy.RequireBatchActive(_db, connection, item.ProductId, batchId.Value);
            var changed = _db.Execute(connection,
                "UPDATE batches SET qty_base = qty_base + @qty WHERE id = @batchId AND product_id = @productId AND active = 1;",
                new { qty = item.QtyBase, batchId, productId = item.ProductId });
            if (changed != 1)
                throw new ValidationException(item.Name + "'s original batch is missing, closed, or no longer matches. No void was committed.");
            _db.Execute(connection, @"
INSERT INTO stock_movements(product_id, batch_id, type, qty_base, ref_type, ref_id, ref_code, note, user_id, created_at)
VALUES(@productId, @batchId, 'void_in', @qty, 'sale_void', @voidId, @saleCode, @note, @userId, @at);",
                new
                {
                    productId = item.ProductId, batchId, qty = item.QtyBase, voidId = voidRecordId,
                    saleCode, note = "Void " + saleCode + " / item " + item.SaleItemId,
                    userId = actor.Id, at = stamp
                });
        }
    }

    private void WriteUncollectedKhataOffset(SqliteConnection connection, SaleRow sale, int voidRecordId,
        int customerId, string reason, User actor, string stamp)
    {
        var bill = CustomerSettlementLedger.Read(_db, connection, customerId).Bill(sale.Id);
        if (bill is null || bill.CreditRemainingPaisa != sale.DuePaisa)
            throw new ValidationException("The bill's current Khata is not fully uncollected. No balance was changed.");
        var balance = _db.QuerySingle<long?>(connection,
            "SELECT balance_paisa FROM customers WHERE id = @id AND active = 1;", new { id = customerId });
        if (balance is null || balance.Value < sale.DuePaisa)
            throw new ValidationException("The customer's stored Khata is below this bill's due amount. Ask the Owner to check the books; no adjustment was made.");
        _db.Execute(connection, @"
INSERT INTO sale_void_customer_adjustments(void_record_id, sale_id, customer_id, amount_paisa,
  reason_text, user_id, user_name, created_at)
VALUES(@voidRecordId, @saleId, @customerId, @amount, @reason, @userId, @userName, @at);",
            new
            {
                voidRecordId, saleId = sale.Id, customerId, amount = sale.DuePaisa,
                reason, userId = actor.Id, userName = actor.Name, at = stamp
            });
        var changed = _db.Execute(connection, @"
UPDATE customers SET balance_paisa = balance_paisa - @amount
WHERE id = @customerId AND active = 1 AND balance_paisa >= @amount;",
            new { amount = sale.DuePaisa, customerId });
        if (changed != 1)
            throw new ValidationException("The customer's Khata changed before the void was posted. No adjustment was made.");
    }

    private bool TryReason(string? reasonCode, string? reasonText, IReadOnlyCollection<string> allowed,
        out string code, out string text, out string? error)
    {
        code = (reasonCode ?? string.Empty).Trim().ToLowerInvariant();
        text = (reasonText ?? string.Empty).Trim();
        error = null;
        if (!allowed.Contains(code, StringComparer.Ordinal))
        {
            error = "Choose a reason from the list.";
            return false;
        }
        if (text.Length < 3)
        {
            error = "Write at least three characters explaining the reason.";
            return false;
        }
        return true;
    }

    private string NowStamp() => _now().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    private static ServiceResult<T> Failed<T>(TransactionOutcome outcome, string message) =>
        new() { Error = outcome.NoCommitConfirmed ? message : "The outcome is unconfirmed. Refresh the linked history before trying again. " + message,
            NoCommitConfirmed = outcome.NoCommitConfirmed };

    private static ServiceResult Failed(TransactionOutcome outcome, string message) =>
        new() { Error = outcome.NoCommitConfirmed ? message : "The outcome is unconfirmed. Refresh the linked history before trying again. " + message,
            NoCommitConfirmed = outcome.NoCommitConfirmed };

    private sealed class SaleRow
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string Date { get; set; } = string.Empty;
        public long TotalPaisa { get; set; }
        public long PaidPaisa { get; set; }
        public long DuePaisa { get; set; }
        public int? CustomerId { get; set; }
        public int? ShiftId { get; set; }
        public int? UserId { get; set; }
    }

    private sealed class DisputeHead
    {
        public int Id { get; set; }
        public int SaleId { get; set; }
    }

    private sealed class ApprovalActor
    {
        public int UserId { get; set; }
        public string UserName { get; set; } = string.Empty;
    }

    private sealed class VoidRecordRow
    {
        public int Id { get; set; }
        public string ResultKind { get; set; } = string.Empty;
        public string ResultCode { get; set; } = string.Empty;
    }

    private sealed class ReturnLink
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
    }

    private sealed class ProvisionalLink
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
    }

    private sealed class SaleStockRow
    {
        public int SaleItemId { get; set; }
        public int ProductId { get; set; }
        public int? BatchId { get; set; }
        public double QtyBase { get; set; }
        public string Name { get; set; } = string.Empty;
    }
}
