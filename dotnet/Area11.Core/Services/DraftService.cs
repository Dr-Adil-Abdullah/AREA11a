using System.Text.Json;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Core.Services;

/// <summary>
/// Safe local sale/purchase drafts (master Portion 5, Q1=A, D-100 shared).
///
/// **Why a draft is not a held cart.** A held cart parks a priced cart for a few minutes on the same
/// counter. A draft parks *incomplete work* - a sale without a customer, a purchase without a
/// supplier, lines whose stock is not there yet - under a key any permitted person can open, finish
/// and post, today or next week. Purchases have no hold at all; drafts cover both.
///
/// **The five promises:**
///   1. a draft changes **nothing**: no sale, purchase, payment, stock, balance, number or report row
///      until a separately validated final post (the `document_drafts` table is not in sync either);
///   2. final post runs the **same** `SaleService.Create` / `PurchaseService.Create` the counter and
///      the purchase page run, so every guard (D-93, discount caps, cost lock) is re-checked at post
///      time against the then-current stock - no guard is weakened or bypassed;
///   3. drafts are **shared** (D-100): whoever holds the page permission may open, update, post or
///      discard any draft of that kind. D-110 additionally requires current Cost/main for purchase
///      open/update/post; purchase list/discard retain current page-only access;
///   4. a post can never happen twice: the draft is pre-marked `posted` with a marker id **before**
///      the document is created, so a second post - or a retry after a crash - is refused;
///   5. only a confirmed no-commit failure restores `draft` with the latest payload. Unknown
///      creator/COMMIT outcomes retain the verification marker; restore/finalize faults are reported.
///
/// **Crash honesty.** `Database.Tx` cannot nest, so the pre-mark, the document and the final mark are
/// three separate transactions. If the process dies between the document commit and the final mark,
/// the draft stays `posted` with marker id -1: the document **may exist** (verify the Bills / Purchases
/// page) and the draft can never post again. Such rows are listed flagged (`NeedsPostCheck`) and can
/// only be discarded, never reopened - reopening could double the money. Discarding one is audited.
/// </summary>
public sealed class DraftService
{
    /// <summary>A draft is lines and a partner, not a novel; past this the payload is refused.</summary>
    public const int MaxPayloadChars = 256 * 1024;

    /// <summary>Pre-mark id: set before the document exists, replaced by the real id after.</summary>
    public const int PostingMarkerId = -1;

    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly SaleService _sales;
    private readonly PurchaseService _purchases;
    private readonly PermissionService _permissions;
    private readonly LogService _log;

    public DraftService(
        Database db,
        AuditService audit,
        SaleService sales,
        PurchaseService purchases,
        PermissionService permissions,
        LogService log)
    {
        _db = db;
        _audit = audit;
        _sales = sales;
        _purchases = purchases;
        _permissions = permissions;
        _log = log;
    }

    // ------------------------------------------------------------------ save

    /// <summary>
    /// Parks the counter's cart. Nothing is priced, nothing is posted: an incomplete sale is exactly
    /// what a draft is for. Pass <paramref name="draftId"/> to overwrite an open draft.
    /// </summary>
    public ServiceResult<DocumentDraft> SaveSaleDraft(User? user, SaleInput input, int draftId = 0, EditVersion? expected = null)
    {
        if (!_permissions.Can(user, Modules.Pos))
        {
            return NoCommitDraftFailure("You do not have permission to save sale drafts.");
        }

        if (input.Lines.Count == 0)
        {
            return NoCommitDraftFailure("There is nothing to save - the cart is empty.");
        }

        return Save(user, DraftType.Sale, input, draftId, expected);
    }

    /// <summary>
    /// Parks the purchase page. The supplier may be missing (0 = not chosen yet): choosing him is
    /// part of finishing the draft, not of saving it.
    /// </summary>
    public ServiceResult<DocumentDraft> SavePurchaseDraft(User? user, PurchaseInput input, int draftId = 0, EditVersion? expected = null)
    {
        if (!_permissions.Can(user, Modules.Purchases))
        {
            return NoCommitDraftFailure("You do not have permission to save purchase drafts.");
        }

        if (input.Lines.Count == 0)
        {
            return NoCommitDraftFailure("There is nothing to save - add at least one line.");
        }

        var access = _purchases.CheckEntryAccess(user);
        if (!access.Ok) return NoCommitDraftFailure(access.Error ?? "Purchase preparation is not allowed.");
        return Save(user, DraftType.Purchase, input, draftId, expected);
    }

    private ServiceResult<DocumentDraft> Save<TInput>(User? user, string type, TInput input, int draftId, EditVersion? expected)
    {
        var outcome = new TransactionOutcome();
        string payload;
        try
        {
            payload = JsonSerializer.Serialize(input, Json.WriterOptions);
        }
        catch (Exception exception)
        {
            _log.Error("A draft could not be packed.", exception);
            return NoCommitDraftFailure("This draft could not be saved.");
        }

        if (payload.Length > MaxPayloadChars)
        {
            return NoCommitDraftFailure("This draft is too large to save.");
        }

        try
        {
            if (draftId > 0)
            {
                var updated = _db.Tx(connection =>
                {
                    var reader = RequireReader(connection, user, type, includePayload: true);
                    var row = ReadRow(connection, draftId);
                    if (row is null)
                    {
                        return NoCommitDraftFailure("That draft is not in the list any more.");
                    }
                    if (row.Status != DraftStatus.Draft || row.DraftType != type)
                    {
                        return NoCommitDraftFailure("Only an open draft can be updated.");
                    }

                    EditConcurrency.Require(_db, connection, "draft", draftId, expected);
                    _db.Execute(connection, @"
UPDATE document_drafts SET payload_json = @payload, updated_at = @at WHERE id = @id;",
                        new { payload, at = Clock.Now(), id = draftId });
                    _audit.Record(connection, reader, DraftType.ModuleFor(type), "draft_updated",
                        "document_drafts", draftId.ToString(), newValue: row.DraftKey);
                    // Return the exact state written here;never recapture a baseline after commit.
                    row = ReadRow(connection, draftId)!;
                    row.EditVersion = EditConcurrency.Capture(_db, connection, "draft", draftId);
                    return ServiceResult<DocumentDraft>.Success(row);
                }, outcome);
                return updated;
            }

            // A readable key: type, minute and randomness. A collision retries with a fresh key.
            for (var attempt = 0; attempt < 5; attempt++)
            {
                var key = type + "-" + TimeSource.Now.ToString("yyyyMMdd-HHmmss")
                    + "-" + Guid.NewGuid().ToString("N")[..4];
                try
                {
                    var created = _db.Tx(connection =>
                    {
                        var reader = RequireReader(connection, user, type, includePayload: true);
                        if (string.IsNullOrWhiteSpace(reader.Name))
                            throw new ValidationException("The current account has no name, so a draft cannot be saved.");
                        _db.Execute(connection, @"
INSERT INTO document_drafts(draft_key, draft_type, payload_json, status, created_by_id,
                            created_by_name, created_at, updated_at)
VALUES(@key, @type, @payload, 'draft', @byId, @by, @at, @at);",
                            new
                            {
                                key,
                                type,
                                payload,
                                byId = reader.Id,
                                by = reader.Name.Trim(),
                                at = Clock.Now()
                            });
                        var id = (int)_db.NextId(connection);
                        _audit.Record(connection, reader, DraftType.ModuleFor(type), "draft_saved",
                            "document_drafts", id.ToString(), newValue: key);
                        var row = ReadRow(connection, id)!;
                        row.EditVersion = EditConcurrency.Capture(_db, connection, "draft", id);
                        return row;
                    }, outcome);
                    return ServiceResult<DocumentDraft>.Success(created);
                }
                catch (Exception exception) when (IsUniqueViolation(exception) && outcome.NoCommitConfirmed && attempt < 4)
                {
                    // Same second, same random suffix: try another key.
                }
            }

            return NoCommitDraftFailure("This draft could not be saved. Please try again.");
        }
        catch (ValidationException exception)
        {
            return new ServiceResult<DocumentDraft> { Error = exception.Message, NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
        catch (Exception exception)
        {
            _log.Error("A draft could not be saved.", exception);
            return new ServiceResult<DocumentDraft>
            {
                Error = outcome.NoCommitConfirmed ? "The draft was not saved; no commit was made."
                    : "Draft saving could not be confirmed. Check shared Drafts before saving another copy; no document posting was started by this save.",
                NoCommitConfirmed = outcome.NoCommitConfirmed
            };
        }
    }

    private static ServiceResult<DocumentDraft> NoCommitDraftFailure(string error) =>
        new() { Error = error, NoCommitConfirmed = true };

    // ------------------------------------------------------------------ list & open

    /// <summary>Open drafts of one kind, newest first, plus any interrupted-post markers.</summary>
    public ServiceResult<List<DraftSummary>> List(User? user, string draftType)
    {
        var type = DraftType.Clean(draftType);
        if (!DraftType.IsKnown(type))
        {
            return ServiceResult<List<DraftSummary>>.Fail("That kind of draft does not exist.");
        }

        if (!_permissions.Can(user, DraftType.ModuleFor(type)))
        {
            return ServiceResult<List<DraftSummary>>.Fail("You do not have permission to see these drafts.");
        }

        try
        {
            return _db.Snapshot(connection =>
            {
            RequireReader(connection, user, type, includePayload: false);
            var rows = _db.Query<DocumentDraft>(connection, @"
SELECT id, draft_key AS draftKey, draft_type AS draftType, payload_json AS payloadJson,
       status, created_by_id AS createdById, created_by_name AS createdByName,
       created_at AS createdAt, updated_at AS updatedAt,
       posted_document_id AS postedDocumentId, posted_at AS postedAt, discard_reason AS discardReason
FROM document_drafts
WHERE draft_type = @type AND (status = 'draft' OR (status = 'posted' AND posted_document_id = @marker))
ORDER BY updated_at DESC, id DESC;",
                new { type, marker = PostingMarkerId });

            var summaries = new List<DraftSummary>();
            foreach (var row in rows)
            {
                var (lines, partnerId) = DescribePayload(row.PayloadJson);
                summaries.Add(new DraftSummary
                {
                    EditVersion = EditConcurrency.Capture(_db, connection, "draft", row.Id),
                    Id = row.Id,
                    DraftKey = row.DraftKey,
                    DraftType = row.DraftType,
                    CreatedByName = row.CreatedByName,
                    UpdatedAt = row.UpdatedAt,
                    Lines = lines,
                    PartnerName = PartnerName(connection, type, partnerId),
                    NeedsPostCheck = row is { Status: DraftStatus.Posted, PostedDocumentId: PostingMarkerId }
                });
            }

            return ServiceResult<List<DraftSummary>>.Success(summaries);
            });
        }
        catch (ValidationException exception) { return ServiceResult<List<DraftSummary>>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("Drafts could not be listed.", exception);
            return ServiceResult<List<DraftSummary>>.Fail("The drafts could not be loaded.");
        }
    }

    public ServiceResult<SaleInput> OpenSale(User? user, int draftId) =>
        Open<SaleInput>(user, draftId, DraftType.Sale);

    public ServiceResult<PurchaseInput> OpenPurchase(User? user, int draftId) =>
        Open<PurchaseInput>(user, draftId, DraftType.Purchase);

    private ServiceResult<TInput> Open<TInput>(User? user, int draftId, string type)
        where TInput : class
    {
        if (!_permissions.Can(user, DraftType.ModuleFor(type)))
        {
            return ServiceResult<TInput>.Fail("You do not have permission to open these drafts.");
        }

        try
        {
            return _db.Snapshot(connection =>
            {
            var reader = RequireReader(connection, user, type, includePayload: true);
            var row = ReadRow(connection, draftId);
            if (row is null || row.DraftType != type)
            {
                return ServiceResult<TInput>.Fail("That draft is not in the list any more.");
            }
            if (row.Status == DraftStatus.Posted && row.PostedDocumentId == PostingMarkerId)
            {
                return ServiceResult<TInput>.Fail(
                    "A previous post of this draft was interrupted. If the document is on its page, the post " +
                    "succeeded - discard this row. It can never post again, so no double document is possible.");
            }
            if (row.Status != DraftStatus.Draft)
            {
                return ServiceResult<TInput>.Fail("Only an open draft can be opened.");
            }

            TInput? input;
            try
            {
                input = JsonSerializer.Deserialize<TInput>(row.PayloadJson, Json.ReadOptions);
            }
            catch (JsonException exception)
            {
                _log.Error($"Draft {draftId} could not be read.", exception);
                return ServiceResult<TInput>.Fail("This draft is damaged and cannot be opened. Discard it and start again.");
            }

            if (input is null)
            {
                return ServiceResult<TInput>.Fail("This draft is damaged and cannot be opened. Discard it and start again.");
            }

            return new ServiceResult<TInput> { Ok = true, Value = input,
                EditVersion = EditConcurrency.Capture(_db, connection, "draft", draftId) };
            });
        }
        catch (ValidationException exception) { return ServiceResult<TInput>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("A draft could not be opened.", exception);
            return ServiceResult<TInput>.Fail("The draft could not be opened.");
        }
    }

    // ------------------------------------------------------------------ discard

    /// <summary>
    /// Puts a draft away (D-00b spirit): the row stays as `discarded`, never deleted. Posted rows -
    /// including interrupted-post markers - can also be cleared this way once verified.
    /// </summary>
    public ServiceResult Discard(User? user, int draftId, string? reason = null, EditVersion? expected = null)
    {
        var cleanReason = (reason ?? string.Empty).Trim();
        if (cleanReason.Length > 200)
            return ServiceResult.Fail("The reason is too long - keep it under 200 letters.");
        try
        {
            return _db.Tx(connection =>
            {
                // Classify only the module before authorization; never pre-read payload_json.
                var type = _db.QuerySingle<string>(connection,
                    "SELECT draft_type FROM document_drafts WHERE id = @id;", new { id = draftId });
                var reader = RequireReader(connection, user, type, includePayload: false);
                var row = ReadRow(connection, draftId);
                if (row is null || row.DraftType != type)
                    throw new ValidationException("That draft is not in the list any more.");
                EditConcurrency.Require(_db, connection, "draft", draftId, expected);
                if (row.Status == DraftStatus.Discarded) return ServiceResult.Success();
                if (row is { Status: DraftStatus.Posted, PostedDocumentId: not PostingMarkerId })
                    return ServiceResult.Fail("A posted draft is history and cannot be discarded.");
                _db.Execute(connection, @"
UPDATE document_drafts
SET status = 'discarded', discard_reason = @reason, updated_at = @at
WHERE id = @id;",
                    new { reason = cleanReason.Length == 0 ? null : cleanReason, at = Clock.Now(), id = draftId });
                _audit.Record(connection, reader, DraftType.ModuleFor(row.DraftType), "draft_discarded",
                    "document_drafts", draftId.ToString(), oldValue: row.DraftKey, details: cleanReason);
                return ServiceResult.Success();
            });
        }
        catch (ValidationException exception) { return ServiceResult.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("A draft could not be discarded.", exception);
            return ServiceResult.Fail("The draft could not be discarded.");
        }
    }

    // ------------------------------------------------------------------ final post

    /// <summary>
    /// Posts an open sale draft through the counter's own `Create`: every guard is re-checked at
    /// post time. Pass the cart's current input when the opener edited it; otherwise the stored
    /// payload posts. Only a confirmed no-commit failure restores the latest payload; unknown outcomes stay marked.
    /// </summary>
    public ServiceResult<SaleResult> PostSale(User? user, int draftId, SaleInput? current = null, EditVersion? expected = null)
    {
        if (!_permissions.Can(user, Modules.Pos))
        {
            return ServiceResult<SaleResult>.Fail("You do not have permission to post sale drafts.");
        }

        var access = _sales.CheckPostingAccess(user);
        if (!access.Ok) return ServiceResult<SaleResult>.Fail(access.Error ?? "Counter posting is not allowed.");

        SaleInput input;
        if (current is not null)
        {
            if (current.Lines.Count == 0)
            {
                return ServiceResult<SaleResult>.Fail("There is nothing to post - the cart is empty.");
            }
            input = current;
        }
        else
        {
            var stored = OpenSale(user, draftId);
            if (!stored.Ok || stored.Value is null)
            {
                return ServiceResult<SaleResult>.Fail(stored.Error ?? "The draft could not be opened.");
            }
            input = stored.Value;
            expected ??= stored.EditVersion;
        }

        // Portion 3: one draft becomes at most one bill (its pre-mark makes it terminal), so the
        // draft's own durable id IS the bill's identity. A lost answer, a closed app or a second
        // press therefore replays the saved bill instead of writing a second one - with no change
        // to this method's signature and nothing the page could forget to pass.
        var operationId = "sale.post." + draftId.ToString(System.Globalization.CultureInfo.InvariantCulture);

        return Post(draftId, DraftType.Sale, input,
            payload => _sales.Create(payload, user!, operationId),
            (connection, id) => Finalize(connection, _sales.RequirePostingReader(connection, user), draftId, DraftType.Sale, id),
            connection =>
            {
                _sales.RequirePostingReader(connection, user);
                EditConcurrency.Require(_db, connection, "draft", draftId, expected);
            });
    }

    /// <summary>
    /// Posts an open purchase draft through the purchase page's own `Create`. Same terminal rules
    /// as <see cref="PostSale"/>.
    /// </summary>
    public ServiceResult<PurchaseResult> PostPurchase(User? user, int draftId, PurchaseInput? current = null, EditVersion? expected = null)
    {
        if (!_permissions.Can(user, Modules.Purchases))
        {
            return ServiceResult<PurchaseResult>.Fail("You do not have permission to post purchase drafts.");
        }

        var access = _purchases.CheckEntryAccess(user);
        if (!access.Ok) return ServiceResult<PurchaseResult>.Fail(access.Error ?? "Purchase preparation is not allowed.");

        PurchaseInput input;
        if (current is not null)
        {
            if (current.Lines.Count == 0)
            {
                return ServiceResult<PurchaseResult>.Fail("There is nothing to post - add at least one line.");
            }
            input = current;
        }
        else
        {
            var stored = OpenPurchase(user, draftId);
            if (!stored.Ok || stored.Value is null)
            {
                return ServiceResult<PurchaseResult>.Fail(stored.Error ?? "The draft could not be opened.");
            }
            input = stored.Value;
            expected ??= stored.EditVersion;
        }

        return Post(draftId, DraftType.Purchase, input,
            payload => _purchases.CreateFromDraft(payload, user!, draftId),
            (connection, id) => Finalize(connection, _purchases.RequireEntryReader(connection, user), draftId, DraftType.Purchase, id),
            connection =>
            {
                _purchases.RequireEntryReader(connection, user);
                EditConcurrency.Require(_db, connection, "draft", draftId, expected);
            });
    }

    /// <summary>
    /// The generic post. `operationId` (portion 3) only documents that the creator carries a durable
    /// identity; the draft's own pre-mark transaction stays exactly as it was, because the draft is
    /// already terminal before the business write - that CAS is the original double-post guard.
    /// </summary>
    private ServiceResult<TResult> Post<TInput, TResult>(
        int draftId, string type, TInput input,
        Func<TInput, ServiceResult<TResult>> create,
        Func<Microsoft.Data.Sqlite.SqliteConnection, int, ServiceResult> finalize,
        Action<Microsoft.Data.Sqlite.SqliteConnection>? authorizeBeforeMark = null)
        where TResult : class
    {
        var markOutcome = new TransactionOutcome();
        string payload;
        try
        {
            payload = JsonSerializer.Serialize(input, Json.WriterOptions);
        }
        catch (Exception exception)
        {
            _log.Error("A draft could not be packed for posting.", exception);
            return ServiceResult<TResult>.Fail("This draft could not be posted.");
        }

        if (payload.Length > MaxPayloadChars)
        {
            return ServiceResult<TResult>.Fail("This draft is too large to post.");
        }

        try
        {
            // Pre-mark first: from this committed moment the draft is terminal, so no second post -
            // by another person or a retry after a crash - can create a second document.
            _db.Tx(connection =>
            {
                authorizeBeforeMark?.Invoke(connection);
                var row = ReadRow(connection, draftId);
                if (row is null || row.DraftType != type)
                {
                    throw new ValidationException("That draft is not in the list any more.");
                }
                if (row.Status != DraftStatus.Draft)
                {
                    throw new ValidationException("Only an open draft can be posted.");
                }

                _db.Execute(connection, @"
UPDATE document_drafts
SET payload_json = @payload, status = 'posted',
    posted_document_id = @marker, posted_at = @at, updated_at = @at
WHERE id = @id;",
                    new { payload, marker = PostingMarkerId, at = Clock.Now(), id = draftId });
                return true;
            }, markOutcome);
        }
        catch (ValidationException exception)
        {
            return new ServiceResult<TResult> { Error = markOutcome.NoCommitConfirmed ? exception.Message
                : "Draft preparation is unconfirmed. Verify its marker before retrying.", NoCommitConfirmed = markOutcome.NoCommitConfirmed };
        }
        catch (Exception exception)
        {
            _log.Error("A draft could not be prepared for posting.", exception);
            return new ServiceResult<TResult> { Error = markOutcome.NoCommitConfirmed
                ? "The draft was not prepared; no document posting was started."
                : "Draft preparation is unconfirmed. Verify its marker before retrying.", NoCommitConfirmed = markOutcome.NoCommitConfirmed };
        }

        ServiceResult<TResult> created;
        try
        {
            created = create(input);
        }
        catch (Exception exception)
        {
            _log.Error("A draft creator returned no confirmed outcome.", exception);
            return ServiceResult<TResult>.Fail("The posting outcome is unknown. Its verification marker is kept; check the document before any retry.");
        }

        if (!created.Ok || created.Value is null)
        {
            if (!created.NoCommitConfirmed)
                return ServiceResult<TResult>.Fail("The posting outcome is unknown. Its verification marker is kept; check the document before any retry.");
            var restored = RestoreAfterFailure(draftId, type);
            return new ServiceResult<TResult>
            {
                Error = (created.Error ?? "The draft could not be posted.") + (restored is not null
                    ? " The draft was restored with the latest work."
                    : " Draft restoration was not confirmed; refresh and check its marker before retrying."),
                // Only the exact confirmed restoration can replace the linked editor's baseline.
                EditVersion = restored,
                NoCommitConfirmed = restored is not null
            };
        }

        try
        {
            var documentId = created.Value switch
            {
                SaleResult sale => sale.SaleId,
                PurchaseResult purchase => purchase.PurchaseId,
                _ => 0
            };
            var marked = _db.Tx(connection => finalize(connection, documentId));
            if (!marked.Ok) throw new ValidationException("The final draft mark was not confirmed.");
        }
        catch (Exception exception)
        {
            // The document EXISTS (its transaction committed); only the final mark failed. The
            // draft stays flagged for a post check and can never post again - see the class note.
            _log.Error("A posted draft could not be marked final.", exception);
            const string warning = "SAVED. Its draft finalization failed. Do not post again; verify the document before clearing its marker.";
            if (created.Value is SaleResult sale) sale.Warnings.Add(warning);
            if (created.Value is PurchaseResult purchase) purchase.Warnings.Add(warning);
            return ServiceResult<TResult>.Success(created.Value, created.Warnings.Concat(new[] { warning }).ToArray());
        }

        return created;
    }

    private EditVersion? RestoreAfterFailure(int draftId, string type)
    {
        try
        {
            return _db.Tx(connection =>
            {
                var changed = _db.Execute(connection, @"
UPDATE document_drafts
SET status = 'draft', posted_document_id = NULL, posted_at = NULL, updated_at = @at
WHERE id = @id AND draft_type = @type AND status = 'posted' AND posted_document_id = @marker;",
                    new { at = Clock.Now(), id = draftId, type, marker = PostingMarkerId });
                var row = ReadRow(connection, draftId);
                return changed == 1 && row is { Status: DraftStatus.Draft, PostedDocumentId: null } && row.DraftType == type
                    ? EditConcurrency.Capture(_db, connection, "draft", draftId) : null;
            });
        }
        catch (Exception exception)
        {
            _log.Error("A failed draft post could not restore the draft row.", exception);
            return null;
        }
    }

    private ServiceResult Finalize(
        Microsoft.Data.Sqlite.SqliteConnection connection, User? user, int draftId, string type, int documentId)
    {
        var changed = _db.Execute(connection, @"
UPDATE document_drafts SET posted_document_id = @document, updated_at = @at WHERE id = @id AND draft_type = @type AND status = 'posted' AND posted_document_id = @marker;",
            new { document = documentId, at = Clock.Now(), id = draftId, type, marker = PostingMarkerId });
        if (changed != 1) throw new ValidationException("The draft marker changed; verify the saved document.");
        _audit.Record(connection, user, DraftType.ModuleFor(type), "draft_posted",
            "document_drafts", draftId.ToString(), newValue: documentId.ToString());
        return ServiceResult.Success();
    }

    /// <summary>Access-only preflight; payload access preserves the separate purchase Cost/main rule.</summary>
    public ServiceResult CheckReadAccess(User? user, string draftType, bool includePayload = false)
    {
        try
        {
            _db.Read(connection => { RequireReader(connection, user, draftType, includePayload); return true; });
            return ServiceResult.Success();
        }
        catch (ValidationException exception) { return ServiceResult.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("Draft access could not be checked.", exception);
            return ServiceResult.Fail("Current draft access could not be checked. Refresh or sign in again.");
        }
    }

    private User RequireReader(Microsoft.Data.Sqlite.SqliteConnection connection, User? user, string? type, bool includePayload)
    {
        type = DraftType.Clean(type);
        if (!DraftType.IsKnown(type))
            throw new ValidationException("That kind of draft does not exist.");
        if (includePayload && type == DraftType.Purchase)
            return _purchases.RequireEntryReader(connection, user);
        return SnapshotReadAccess.Require(_db, connection, _permissions, user, DraftType.ModuleFor(type!));
    }

    // ------------------------------------------------------------------ readers

    private DocumentDraft? ReadRow(Microsoft.Data.Sqlite.SqliteConnection connection, int draftId) =>
        _db.QuerySingle<DocumentDraft>(connection, @"
SELECT id, draft_key AS draftKey, draft_type AS draftType, payload_json AS payloadJson,
       status, created_by_id AS createdById, created_by_name AS createdByName,
       created_at AS createdAt, updated_at AS updatedAt,
       posted_document_id AS postedDocumentId, posted_at AS postedAt, discard_reason AS discardReason
FROM document_drafts WHERE id = @id;",
            new { id = draftId });

    private static (int Lines, int PartnerId) DescribePayload(string payloadJson)
    {
        try
        {
            using var document = JsonDocument.Parse(payloadJson);
            var root = document.RootElement;
            var lines = root.TryGetProperty("Lines", out var linesElement)
                && linesElement.ValueKind == JsonValueKind.Array
                ? linesElement.GetArrayLength()
                : 0;
            var partner = 0;
            if (root.TryGetProperty("CustomerId", out var customer)
                && customer.ValueKind == JsonValueKind.Number
                && customer.TryGetInt32(out var customerId))
            {
                partner = customerId;
            }
            else if (root.TryGetProperty("SupplierId", out var supplier)
                && supplier.ValueKind == JsonValueKind.Number
                && supplier.TryGetInt32(out var supplierId))
            {
                partner = supplierId;
            }
            return (lines, partner);
        }
        catch (JsonException)
        {
            return (0, 0);
        }
    }

    private string PartnerName(Microsoft.Data.Sqlite.SqliteConnection connection, string type, int partnerId)
    {
        if (partnerId <= 0)
        {
            return string.Empty;
        }

        try
        {
            var table = type == DraftType.Purchase ? "suppliers" : "customers";
            // The table name comes from this file's own list, never from the caller.
            return _db.QuerySingle<string>(connection,
                "SELECT name FROM " + table + " WHERE id = @id;", new { id = partnerId })
                ?? string.Empty;
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    private static bool IsUniqueViolation(Exception exception) =>
        exception.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase);
}
