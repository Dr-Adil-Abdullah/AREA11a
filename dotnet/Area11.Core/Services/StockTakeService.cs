using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;
using System.Globalization;

namespace Area11.Core.Services;

/// <summary>
/// Stock-take, the physical count (Spec 19.2, U-30, F-26).
///
/// How the owner actually uses it: the shop closes, he opens a session `ST-0001`, and the app writes
/// down **the book stock at that moment** for the scope he chose (whole shop, one room, one
/// category). Then he walks the shelves and types what he can hold in his hand. The screen shows
/// **book / counted / difference / value** side by side, so a wrong row is visible before anything is
/// changed.
///
/// Only **Apply** touches stock, only the **owner** may press it, and only **once** (19.2.4). Apply
/// sets every batch to the counted number, writes one `adjust` movement per line with the signed
/// difference, and values the shortage and the excess **at the frozen cost** of the session - not at
/// today's cost, which a purchase might have changed while he was counting.
///
/// A medicine found on the shelf that the book has never seen is not a problem: it gets a batch
/// `GINTI-ST-0001` at Apply, so the stock exists from that day on and the count is complete.
///
/// Negative book stock is corrected like any other number: the non-negative physical count wins
/// (D-93). D-120/A refuses the whole Apply if any counted stock changed since its snapshot;
/// cancel/open a new session and recount, never silently rebase. Revisions are stock evidence,
/// not durable operation identity. Ordinary stock decrements and frozen valuation are unchanged.
/// </summary>
public sealed class StockTakeService
{
    private const int MinimumReasonLength = 3;

    private readonly OperationIdentityService _identity;
    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly NumberingService _numbering;
    private readonly SettingsService _settings;
    private readonly PermissionService _permissions;
    private readonly LogService _log;

    public StockTakeService(
        Database db,
        AuditService audit,
        NumberingService numbering,
        SettingsService settings,
        PermissionService permissions,
        LogService log, OperationIdentityService? identity = null)
    {
        _identity = identity ?? new OperationIdentityService(db, audit, log);
        _db = db;
        _audit = audit;
        _numbering = numbering;
        _settings = settings;
        _permissions = permissions;
        _log = log;
    }

    /// <summary>Opens a session and freezes the book for its scope (19.2.1).</summary>
    public ServiceResult<StockTakeSession> Open(User? user, string? room = null, int? categoryId = null, string? note = null)
    {
        var outcome = new TransactionOutcome();
        if (!_permissions.Can(user, Modules.StockTake))
        {
            return SessionOpenFailure(outcome, "You do not have permission to run a stock-take.");
        }

        try
        {
            return _db.Tx<ServiceResult<StockTakeSession>>(connection =>
            {
                var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.StockTake);
                var canSeeCost = CostPolicy.CanSee(_permissions, _settings, reader);
                var result = OpenInside(connection, user!, room, categoryId, note);
                ProjectSession(result.Value, canSeeCost);
                return new ServiceResult<StockTakeSession> { Ok = true, Value = result.Value,
                    StockTakeSessionEdit = CaptureSessionEdit(connection, result.Value!.Id, reader) };
            }, outcome);
        }
        catch (ValidationException exception)
        {
            return SessionOpenFailure(outcome, exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("The stock-take session could not be opened.", exception);
            return SessionOpenFailure(outcome, "The stock-take could not be opened.");
        }
    }

    private ServiceResult<StockTakeSession> OpenInside(
        SqliteConnection connection, User user, string? room, int? categoryId, string? note)
    {
        var cleanRoom = string.IsNullOrWhiteSpace(room) ? null : room!.Trim();
        var stamp = Clock.Now();
        var code = _numbering.Take(connection, "stockTake");

        _db.Execute(connection, @"
INSERT INTO stock_takes(code, date, status, room, category_id, note, user_id, created_at)
VALUES(@code, @date, 'open', @room, @categoryId, @note, @userId, @at);",
            new
            {
                code,
                date = stamp,
                room = cleanRoom,
                categoryId,
                note = string.IsNullOrWhiteSpace(note) ? null : note!.Trim(),
                userId = user.Id,
                at = stamp
            });

        var sessionId = (int)_db.NextId(connection);

        // The book, frozen now: every live batch in scope. Batches are the only place stock lives,
        // so the sheet is built from batches, not from products - a medicine with two batches is
        // two rows, because the owner counts two separate boxes.
        var count = _db.Execute(connection, @"
INSERT INTO stock_take_items(stock_take_id, product_id, batch_id, system_qty_base, system_cost_paisa, created_at)
SELECT @sessionId, b.product_id, b.id, b.qty_base,
       CASE WHEN b.cost_paisa > 0 THEN b.cost_paisa ELSE p.cost_paisa END,
       @at
FROM batches b
JOIN products p ON p.id = b.product_id
WHERE b.active = 1 AND p.active = 1
  AND (@room IS NULL OR IFNULL(p.room, '') = @room)
  AND (@categoryId IS NULL OR p.category_id = @categoryId)
ORDER BY p.name COLLATE NOCASE, b.expiry_date;",
            new { sessionId, room = cleanRoom, categoryId, at = stamp });

        if (count == 0)
        {
            // Nothing to count is a refusal, not an empty session: an empty ST number would sit in
            // the ledger for ever and teach the owner nothing.
            throw new ValidationException(
                cleanRoom is null && categoryId is null
                    ? "There is no live stock to count yet. Receive stock first."
                    : "No live stock in that scope. Choose another room or category.");
        }

        // Capture inside the same write transaction as the frozen book; never at Count/Apply.
        var frozen = _db.Query<StockGuardRow>(connection,
            "SELECT id, product_id AS productId, batch_id AS batchId FROM stock_take_items WHERE stock_take_id=@sessionId;", new { sessionId });
        foreach (var row in frozen) CaptureStockGuard(connection, row.Id, row.ProductId, row.BatchId);

        _db.Execute(connection, "UPDATE stock_takes SET items_count = @count WHERE id = @id;",
            new { count, id = sessionId });

        _audit.Record(connection, user, "StockTake", "stock_take_open", "stock_takes", code,
            oldValue: null, newValue: count + " batches frozen" + (cleanRoom is null ? string.Empty : " in " + cleanRoom));

        return ServiceResult<StockTakeSession>.Success(LoadSession(connection, sessionId)!);
    }

    /// <summary>
    /// Adds a medicine the book has never seen (found on the shelf, no batch at all). It is counted
    /// later like any other line and becomes a `GINTI-ST-xxxx` batch at Apply (19.2.3).
    /// </summary>
    public ServiceResult AddFound(User? user, int sessionId, int productId, EditVersion? expected = null)
    {
        var outcome = new TransactionOutcome();
        if (!_permissions.Can(user, Modules.StockTake))
        {
            return SessionMutationFailure(outcome, "You do not have permission to run a stock-take.");
        }

        try
        {
            return _db.Tx<ServiceResult>(connection =>
            {
                var writer = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.StockTake);
                RequireFoundEdit(connection, sessionId, productId, expected);
                var session = LoadSession(connection, sessionId)
                    ?? throw new ValidationException("That stock-take was not found.");

                if (!session.IsOpen)
                {
                    throw new ValidationException("Only an open stock-take can be changed.");
                }

                var product = _db.QuerySingle<string>(connection,
                    "SELECT name FROM products WHERE id = @id AND active = 1;", new { id = productId })
                    ?? throw new ValidationException("That medicine is not in the list any more.");

                var already = _db.QuerySingle<int?>(connection, @"
SELECT id FROM stock_take_items
WHERE stock_take_id = @sessionId AND product_id = @productId AND batch_id IS NULL;",
                    new { sessionId, productId });

                if (already is not null)
                {
                    throw new ValidationException(product + " is already on this sheet.");
                }

                // D-121/A: identical eligibility to the picker, rechecked inside the write Tx.
                // Applies even to sessions-disabled unversioned callers; never baseline existing stock as book zero.
                if (ReadFoundProducts(connection, sessionId, productId, string.Empty).Count != 1)
                    throw new ValidationException("This medicine is not eligible for Found. It must match this session's scope, have no batch record (including inactive or zero), and not be on the sheet. Refresh and review; no stock was changed.");

                _db.Execute(connection, @"
INSERT INTO stock_take_items(stock_take_id, product_id, batch_id, system_qty_base, system_cost_paisa, created_at)
VALUES(@sessionId, @productId, NULL, 0, (SELECT cost_paisa FROM products WHERE id = @productId), @at);",
                    new { sessionId, productId, at = Clock.Now() });

                var foundLineId = (int)_db.NextId(connection);
                CaptureStockGuard(connection, foundLineId, productId, null);

                _db.Execute(connection, @"
UPDATE stock_takes SET items_count = (SELECT COUNT(1) FROM stock_take_items WHERE stock_take_id = @sessionId)
WHERE id = @sessionId;", new { sessionId });

                return new ServiceResult { Ok = true,
                    StockTakeSessionEdit = CaptureSessionEdit(connection, sessionId, writer, foundLineId) };
            }, outcome);
        }
        catch (ValidationException exception)
        {
            return SessionMutationFailure(outcome, exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("A found medicine could not be added to the stock-take.", exception);
            return SessionMutationFailure(outcome, "The medicine could not be added to the sheet.");
        }
    }

    /// <summary>Writes one counted number. Nothing in stock changes yet - Apply does that.</summary>
    public ServiceResult Count(User? user, int lineId, double qtyEntered, string? unit, string? note, EditVersion? expected = null)
    {
        var outcome = new TransactionOutcome();
        if (!_permissions.Can(user, Modules.StockTake))
        {
            return CountEditFailure(outcome, "You do not have permission to run a stock-take.");
        }

        if (!double.IsFinite(qtyEntered) || qtyEntered < 0)
        {
            return CountEditFailure(outcome, "A physical count must be a real number of zero or more.");
        }

        try
        {
            return _db.Tx<ServiceResult>(connection =>
            {
                var writer = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.StockTake);
                RequireCountEdit(connection, lineId, expected);
                var line = _db.QuerySingle<LineDbRow>(connection, @"
SELECT i.id, i.stock_take_id AS sessionId, i.product_id AS productId, i.system_qty_base AS systemQtyBase,
       i.system_cost_paisa AS costPaisa, t.status,
       p.box_strips AS boxStrips, p.strip_tablets AS stripTablets, p.base_unit AS baseUnit
FROM stock_take_items i
JOIN stock_takes t ON t.id = i.stock_take_id
JOIN products p ON p.id = i.product_id
WHERE i.id = @id;", new { id = lineId })
                    ?? throw new ValidationException("That line is not on the sheet any more.");

                if (!string.Equals(line.Status, "open", StringComparison.OrdinalIgnoreCase))
                {
                    throw new ValidationException("This stock-take is already " + line.Status + "; the sheet is locked.");
                }

                var perUnit = PerUnit(line, unit);
                var countedBase = Calc.ToBase(qtyEntered, perUnit);
                if (!double.IsFinite(countedBase) || countedBase < 0)
                {
                    throw new ValidationException("A physical count must be a real number of zero or more.");
                }
                if (UnitPolicy.RequiresWhole(_db, connection, line.BaseUnit) && !Qty.IsWhole(countedBase))
                {
                    throw new ValidationException(
                        $"{line.BaseUnit}: count whole {line.BaseUnit} units; ml is strength, not a stock division.");
                }
                var diff = countedBase - line.SystemQtyBase;
                var value = Calc.Round(diff * line.CostPaisa);

                _db.Execute(connection, @"
UPDATE stock_take_items
SET counted_qty_base = @counted, unit_entered = @unit, qty_entered = @entered,
    diff_qty_base = @diff, value_paisa = @value, counted_by = @userId, counted_at = @at, note = @note
WHERE id = @id;",
                    new
                    {
                        counted = countedBase,
                        unit = string.IsNullOrWhiteSpace(unit) ? line.BaseUnit : unit!.Trim().ToLowerInvariant(),
                        entered = qtyEntered,
                        diff,
                        value,
                        userId = user?.Id,
                        at = Clock.Now(),
                        note = string.IsNullOrWhiteSpace(note) ? null : note!.Trim(),
                        id = lineId
                    });

                RefreshTotals(connection, line.SessionId);
                return new ServiceResult { Ok = true, StockTakeCountEdit = CaptureCountEdit(connection, lineId, writer) };
            }, outcome);
        }
        catch (ValidationException exception)
        {
            return CountEditFailure(outcome, exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("The count of line " + lineId + " could not be saved.", exception);
            return CountEditFailure(outcome, "The count could not be saved.");
        }
    }

    /// <summary>Clears a count that was typed on the wrong row (the line stays, the number goes).</summary>
    public ServiceResult ClearCount(User? user, int lineId, EditVersion? expected = null)
    {
        var outcome = new TransactionOutcome();
        if (!_permissions.Can(user, Modules.StockTake))
        {
            return CountEditFailure(outcome, "You do not have permission to run a stock-take.");
        }

        try
        {
            return _db.Tx<ServiceResult>(connection =>
            {
                var writer = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.StockTake);
                RequireCountEdit(connection, lineId, expected);
                var sessionId = _db.QuerySingle<int?>(connection,
                    "SELECT i.stock_take_id FROM stock_take_items i JOIN stock_takes t ON t.id = i.stock_take_id "
                    + "WHERE i.id = @id AND t.status = 'open';", new { id = lineId })
                    ?? throw new ValidationException("That line is not on an open sheet any more.");

                _db.Execute(connection, @"
UPDATE stock_take_items
SET counted_qty_base = NULL, diff_qty_base = NULL, value_paisa = NULL,
    unit_entered = NULL, qty_entered = NULL, counted_by = NULL, counted_at = NULL, note = NULL
WHERE id = @id;", new { id = lineId });

                RefreshTotals(connection, sessionId);
                return new ServiceResult { Ok = true, StockTakeCountEdit = CaptureCountEdit(connection, lineId, writer) };
            }, outcome);
        }
        catch (ValidationException exception)
        {
            return CountEditFailure(outcome, exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("The count of line " + lineId + " could not be cleared.", exception);
            return CountEditFailure(outcome, "The count could not be cleared.");
        }
    }

    /// <summary>
    /// Applies the count (19.2.3). Owner only, once only. Every counted line sets its batch to the
    /// counted number; a found medicine gets its `GINTI-ST-xxxx` batch.
    /// </summary>
    public ServiceResult<StockTakeResult> Apply(User? user, int sessionId, string? note = null, EditVersion? expected = null)
    {
        var outcome = new TransactionOutcome();
        if (user is null || !user.IsOwner)
        {
            return new ServiceResult<StockTakeResult> { Error = "Only the owner can apply a stock-take.", NoCommitConfirmed = true };
        }

        try
        {
            return _db.Tx(connection =>
            {
                var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.StockTake);
                var canSeeCost = CostPolicy.CanSee(_permissions, _settings, reader);
                // An already-applied sheet is a definite refusal for THIS attempt, not an
                // unknown commit. Keep this independent of later changes to counts/unit context.
                if (_db.QuerySingle<string>(connection, "SELECT status FROM stock_takes WHERE id=@sessionId;", new { sessionId }) == "applied")
                    throw new ValidationException("This stock-take is already applied; it can be applied only once. Review its history.");
                RequireApplyEdit(connection, sessionId, expected);
                var operationId = "stocktake.apply." + sessionId.ToString(System.Globalization.CultureInfo.InvariantCulture);
                var content = System.Text.Json.JsonSerializer.Serialize(new
                {
                    sessionId, Sheet = expected?.Fingerprint ?? ApplyEditFingerprint(connection, sessionId), Note = note ?? ""
                }, Json.WriterOptions);
                var begin = _identity.BeginInPostingTransaction(connection, operationId,
                    OperationIdentityService.OperationStockTakeApply, content, "Apply sheet #" + sessionId);
                if (begin.Kind != OperationIdentityBeginKind.Proceed)
                    return ServiceResult<StockTakeResult>.Fail("This sheet can be applied only once. Verify its history; no stock was posted again.");
                var countedLineIds = _db.Query<int>(connection,
                    "SELECT id FROM stock_take_items WHERE stock_take_id=@id AND counted_qty_base IS NOT NULL ORDER BY id;", new { id = sessionId });
                var result = ApplyInside(connection, user, sessionId, note);
                var value = result.Value ?? throw new ValidationException("The applied result could not be captured. Nothing was applied.");
                value.CostKnown = canSeeCost;
                if (!canSeeCost) { value.ShortPaisa = 0; value.ExtraPaisa = 0; }
                var sheet = CaptureSessionEdit(connection, sessionId, reader);
                var stored = sheet.Session;
                if (!stored.IsApplied) throw new ValidationException("The applied session could not be verified. Nothing was applied.");
                var receipt = new StockTakeApplyReceipt(sheet, countedLineIds, value.NewBatches, value.Warnings);
                // The receipt points to the permanent applied sheet. Do not persist valuation or
                // return a historical cost-bearing editor to a caller whose rights may have changed.
                _identity.Complete(connection, operationId, System.Text.Json.JsonSerializer.Serialize(new { sessionId, stored.Code }));
                return new ServiceResult<StockTakeResult> { Ok = true, StockTakeApply = receipt,
                    Value = new StockTakeResult { Code = stored.Code, DiffCount = stored.DiffCount,
                        ShortPaisa = stored.ShortPaisa, ExtraPaisa = stored.ExtraPaisa, CostKnown = stored.CostKnown,
                        NewBatches = receipt.NewBatches, Warnings = receipt.Warnings.ToList() },
                    Warnings = receipt.Warnings };
            }, outcome);
        }
        catch (ValidationException exception)
        {
            return new ServiceResult<StockTakeResult> { Error = outcome.NoCommitConfirmed ? exception.Message
                : "The posting outcome could not be confirmed. Check history before retrying.", NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
        catch (Exception exception)
        {
            _log.Error("Stock-take " + sessionId + " could not be applied.", exception);
            return new ServiceResult<StockTakeResult> { Error = outcome.NoCommitConfirmed
                ? "The stock entry was not applied; no commit was made."
                : "The stock posting outcome could not be confirmed. Check its history before retrying.", NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
    }

    private ServiceResult<StockTakeResult> ApplyInside(SqliteConnection connection, User user, int sessionId, string? note)
    {
        var session = LoadSession(connection, sessionId)
            ?? throw new ValidationException("That stock-take was not found.");

        if (!session.IsOpen)
        {
            throw new ValidationException("This stock-take is already " + session.Status + "; it can be applied only once.");
        }

        var lines = _db.Query<ApplyRow>(connection, @"
SELECT i.id, i.product_id AS productId, i.batch_id AS batchId, i.system_qty_base AS systemQtyBase,
       i.counted_qty_base AS countedQtyBase, i.system_cost_paisa AS costPaisa,
       i.diff_qty_base AS diffQtyBase, i.value_paisa AS valuePaisa, i.stock_guard AS stockGuard,
       p.name AS productName, p.base_unit AS baseUnit
FROM stock_take_items i
JOIN products p ON p.id = i.product_id
WHERE i.stock_take_id = @sessionId AND i.counted_qty_base IS NOT NULL
ORDER BY i.id;", new { sessionId });

        if (lines.Count == 0)
        {
            throw new ValidationException("Nothing has been counted yet, so there is nothing to apply.");
        }

        // D-120/A: preflight the ENTIRE counted set before any batch/movement/status/audit write.
        // Stock may move on other counters; BEGIN IMMEDIATE holds the compare through commit.
        foreach (var line in lines)
            RequireFrozenStock(connection, line);

        // D-121/A: validate saved Found rows, including counted zero, before ANY posting write.
        foreach (var line in lines)
            RequireUnbatchedFound(connection, line);

        // D-122/A: current product membership is required for EVERY counted row, including zero.
        foreach (var line in lines)
            RequireCurrentScope(connection, sessionId, line);

        var stamp = Clock.Now();
        var shortPaisa = 0L;
        var extraPaisa = 0L;
        var diffCount = 0;
        var newBatches = 0;
        var warnings = new List<string>();

        foreach (var line in lines)
        {
            var counted = line.CountedQtyBase ?? 0d;
            if (!double.IsFinite(counted) || counted < 0)
            {
                throw new ValidationException(
                    line.ProductName + ": the physical count must be a real number of zero or more. Nothing was applied.");
            }
            if (UnitPolicy.RequiresWhole(_db, connection, line.BaseUnit) && !Qty.IsWhole(counted))
            {
                throw new ValidationException(
                    line.ProductName + ": apply whole " + line.BaseUnit + " units; ml is strength, not a stock division. Nothing was applied.");
            }

            var diff = counted - line.SystemQtyBase;
            var batchId = line.BatchId;

            if (batchId is null)
            {
                // Found on the shelf, never received. The count is the only evidence it exists.
                if (counted <= 0)
                {
                    continue;
                }

                var batchNo = "GINTI-" + session.Code;
                _db.Execute(connection, @"
INSERT INTO batches(product_id, batch_no, expiry_date, expiry_ym, qty_base, cost_paisa, retail_paisa, is_sample, active, created_at)
VALUES(@productId, @batchNo, NULL, NULL, 0,
       (SELECT cost_paisa FROM products WHERE id = @productId),
       (SELECT retail_paisa FROM products WHERE id = @productId), 0, 1, @at);",
                    new { productId = line.ProductId, batchNo, at = stamp });

                batchId = (int)_db.NextId(connection);
                newBatches++;
            }

            StockPolicy.RequireProductActive(_db, connection, line.ProductId);
            if (batchId is int selectedBatchId)
                StockPolicy.RequireBatchActive(_db, connection, line.ProductId, selectedBatchId);
            var changedBatch = _db.Execute(connection,
                "UPDATE batches SET qty_base = @qty WHERE id = @id AND active = 1;",
                new { qty = counted, id = batchId.Value });
            if (changedBatch != 1)
                throw new ValidationException("The counted batch changed or closed before the stock-take could be applied; nothing was applied.");

            _db.Execute(connection, @"
INSERT INTO stock_movements(product_id, batch_id, type, qty_base, ref_type, ref_id, ref_code, note, user_id, created_at)
VALUES(@productId, @batchId, 'adjust', @diff, 'stock_take', @sessionId, @code, @note, @userId, @at);",
                new
                {
                    productId = line.ProductId,
                    batchId = batchId.Value,
                    diff,
                    sessionId,
                    code = session.Code,
                    note = "Count " + Qty.Format(counted) + " " + line.BaseUnit + " (book " + Qty.Format(line.SystemQtyBase) + ")",
                    userId = user.Id,
                    at = stamp
                });

            if (Math.Abs(diff) > 0.0005)
            {
                diffCount++;

                if (diff < 0)
                {
                    shortPaisa += Math.Abs(Calc.Round(diff * line.CostPaisa));
                }
                else
                {
                    extraPaisa += Calc.Round(diff * line.CostPaisa);
                }
            }
        }

        // A line that was never counted is not silently zeroed: it keeps its book number and is
        // listed in the warning, because "not counted" and "counted zero" are different facts.
        var skipped = _db.QuerySingle<int>(connection, @"
SELECT COUNT(1) FROM stock_take_items WHERE stock_take_id = @sessionId AND counted_qty_base IS NULL;",
            new { sessionId });

        if (skipped > 0)
        {
            warnings.Add(skipped + " line(s) were never counted - their book stock was left untouched.");
        }

        if (newBatches > 0)
        {
            warnings.Add(newBatches + " medicine(s) were found on the shelf and given a GINTI batch.");
        }

        _db.Execute(connection, @"
UPDATE stock_takes
SET status = 'applied', diff_count = @diffCount, short_paisa = @shortPaisa, extra_paisa = @extraPaisa,
    applied_at = @at, applied_by = @userId,
    note = CASE WHEN @note IS NULL THEN note ELSE @note END
WHERE id = @id;",
            new
            {
                diffCount,
                shortPaisa,
                extraPaisa,
                at = stamp,
                userId = user.Id,
                note = string.IsNullOrWhiteSpace(note) ? null : note!.Trim(),
                id = sessionId
            });

        _audit.Record(connection, user, "StockTake", "stock_take_apply", "stock_takes", session.Code,
            oldValue: "open",
            newValue: "applied: " + diffCount + " difference(s), short " + Money.Format(shortPaisa)
                       + ", extra " + Money.Format(extraPaisa));

        // The stock has just moved under the alert board's feet; nothing else to do here, because
        // the board reads the batches live on every page change.

        return ServiceResult<StockTakeResult>.Success(new StockTakeResult
        {
            Code = session.Code,
            DiffCount = diffCount,
            ShortPaisa = shortPaisa,
            ExtraPaisa = extraPaisa,
            NewBatches = newBatches,
            Warnings = warnings
        }, warnings.ToArray());
    }

    /// <summary>Cancels an open session. Nothing in stock changes; a reason is compulsory.</summary>
    public ServiceResult Cancel(User? user, int sessionId, string? reason, EditVersion? expected = null)
    {
        var outcome = new TransactionOutcome();
        if (user is null || !user.CanManage)
        {
            return SessionMutationFailure(outcome, "Only the owner or a manager can cancel a stock-take.");
        }

        var clean = (reason ?? string.Empty).Trim();
        if (clean.Length < MinimumReasonLength)
        {
            return SessionMutationFailure(outcome, "Write a reason of at least " + MinimumReasonLength + " characters for cancelling.");
        }

        try
        {
            return _db.Tx<ServiceResult>(connection =>
            {
                var manager = RequireSessionManager(connection, user);
                RequireSessionEdit(connection, sessionId, expected);
                var session = LoadSession(connection, sessionId)
                    ?? throw new ValidationException("That stock-take was not found.");

                if (!session.IsOpen)
                {
                    throw new ValidationException("This stock-take is already " + session.Status + ".");
                }

                _db.Execute(connection, "UPDATE stock_takes SET status = 'cancelled', note = @note WHERE id = @id;",
                    new { note = "Cancelled: " + clean, id = sessionId });

                _audit.Record(connection, manager, "StockTake", "stock_take_cancel", "stock_takes", session.Code,
                    oldValue: "open", newValue: "cancelled: " + clean);

                return new ServiceResult { Ok = true,
                    StockTakeSessionEdit = CaptureSessionEdit(connection, sessionId, manager, managementOnly: true) };
            }, outcome);
        }
        catch (ValidationException exception)
        {
            return SessionMutationFailure(outcome, exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("Stock-take " + sessionId + " could not be cancelled.", exception);
            return SessionMutationFailure(outcome, "The stock-take could not be cancelled.");
        }
    }

    /// <summary>The open session, or the newest one - what the page opens itself with.</summary>
    public StockTakeSession? Current(User? user)
    {
        try
        {
            using var connection = _db.Open();

            var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.StockTake);
            var canSeeCost = CostPolicy.CanSee(_permissions, _settings, reader);
            var id = _db.QuerySingle<int?>(connection,
                "SELECT id FROM stock_takes WHERE status = 'open' ORDER BY id DESC LIMIT 1;");

            if (id is int openId)
            {
                return ProjectSession(LoadSession(connection, openId), canSeeCost);
            }

            var newest = _db.QuerySingle<int?>(connection, "SELECT id FROM stock_takes ORDER BY id DESC LIMIT 1;");
            return newest is int newestId ? ProjectSession(LoadSession(connection, newestId), canSeeCost) : null;
        }
        catch (ValidationException) { return null; }
        catch (Exception exception)
        {
            _log.Error("The current stock-take could not be read.", exception);
            return null;
        }
    }

    /// <summary>Every session, newest first.</summary>
    public List<StockTakeSession> History(User? user)
    {
        try
        {
            using var connection = _db.Open();

            var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.StockTake);
            var canSeeCost = CostPolicy.CanSee(_permissions, _settings, reader);
            var rows = ReadHistory(connection);
            foreach (var row in rows) ProjectSession(row, canSeeCost);
            return rows;
        }
        catch (ValidationException) { return new List<StockTakeSession>(); }
        catch (Exception exception)
        {
            _log.Error("The stock-take history could not be read.", exception);
            return new List<StockTakeSession>();
        }
    }

    private List<StockTakeSession> ReadHistory(SqliteConnection connection) =>
        _db.Query<StockTakeSession>(connection, @"
SELECT t.id AS id, t.code AS code, t.date AS date, t.status AS status, t.room AS room,
       t.category_id AS categoryId, t.note AS note, t.items_count AS itemsCount, t.diff_count AS diffCount,
       t.short_paisa AS shortPaisa, t.extra_paisa AS extraPaisa, u.name AS userName,
       t.applied_at AS appliedAt, a.name AS appliedBy,
       (SELECT COUNT(1) FROM stock_take_items i
        WHERE i.stock_take_id = t.id AND i.counted_qty_base IS NOT NULL) AS countedLines,
       (SELECT COUNT(1) FROM stock_take_items i WHERE i.stock_take_id = t.id) AS totalLines
FROM stock_takes t
LEFT JOIN users u ON u.id = t.user_id
LEFT JOIN users a ON a.id = t.applied_by
ORDER BY t.id DESC;");

    /// <summary>The sheet of one session, with book / counted / difference / value (19.2.2).</summary>
    public List<StockTakeLine> Sheet(User? user, int sessionId, bool differencesOnly = false)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.StockTake);
                var canSeeCost = CostPolicy.CanSee(_permissions, _settings, reader);
                var lines = ReadSheet(connection, sessionId, differencesOnly);
                var editSession = LoadSession(connection, sessionId);
                if (editSession?.IsOpen == true)
                {
                    // Preserve historical rows for put-away products, but never give them a live editor.
                    var activeProducts = _db.Query<int>(connection, "SELECT id FROM products WHERE active=1;").ToHashSet();
                    foreach (var line in lines)
                        if (activeProducts.Contains(line.ProductId))
                            line.CountEdit = CaptureCountEdit(connection, line.Id, reader, line, editSession);
                }
                ProjectLines(lines, canSeeCost);
                return lines;
            });
        }
        catch (ValidationException) { return new List<StockTakeLine>(); }
        catch (Exception exception)
        {
            _log.Error("The sheet of stock-take " + sessionId + " could not be read.", exception);
            return new List<StockTakeLine>();
        }
    }

    /// <summary>
    /// Portion 11: the sheet on paper. Book next to counted, the difference bolded, the value at the
    /// foot - so the owner walks the shop with the sheet in hand and ticks it off.
    /// </summary>
    public ServiceResult<ReceiptDocument> BuildSheetDocument(int sessionId, User? user, bool differencesOnly = false)
    {
        try
        {
            // One point-in-time authorization, financial projection, session and sheet.
            // This prepares a detached document; printer I/O stays OUTSIDE the read snapshot.
            return _db.Snapshot(connection =>
            {
                var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.StockTake);
                var canSeeCost = CostPolicy.CanSee(_permissions, _settings, reader);
                var session = LoadSession(connection, sessionId);
                if (session is null)
                {
                    return ServiceResult<ReceiptDocument>.Fail("That stock-take session no longer exists.");
                }

                var lines = ReadSheet(connection, sessionId, differencesOnly);
                ProjectLines(lines, canSeeCost);
                var width = ReceiptService.ColumnsForMillimetres(_settings.GetInt("printer.width", 58));
                var document = new ReceiptDocument
                {
                    Title = "Stock-take " + session.Code,
                    Width = width,
                    AutoCut = _settings.GetBool("printer.autoCut", true),
                    Copies = 1
                };

                void Add(string text, ReceiptAlign align = ReceiptAlign.Left, bool bold = false, bool big = false) =>
                    document.Lines.Add(new ReceiptLine(ReceiptService.Fit(text, width), align, bold, big));

                void Pair(string left, string right, bool bold = false) =>
                    document.Lines.Add(new ReceiptLine(ReceiptService.TwoColumns(left, right, width), ReceiptAlign.Left, bold));

                var shop = _settings.GetString("store.name");
                if (!string.IsNullOrWhiteSpace(shop))
                {
                    Add(shop!.Trim(), ReceiptAlign.Center, bold: true);
                }

                Add("STOCK-TAKE", ReceiptAlign.Center, bold: true, big: true);
                Add(session.Code + (string.IsNullOrWhiteSpace(session.Date) ? string.Empty : "  " + session.Date), ReceiptAlign.Center);
                if (!string.IsNullOrWhiteSpace(session.Room))
                {
                    Add(session.Room!.Trim(), ReceiptAlign.Center);
                }

                if (differencesOnly)
                {
                    Add("differences only", ReceiptAlign.Center);
                }

                document.Lines.Add(ReceiptLine.Sep(width));

                long valueTotal = 0;
                var differenceCount = 0;
                foreach (var line in lines)
                {
                    Add(line.ProductName);
                    Add("    " + line.WhereLabel);
                    Pair("    book " + line.BookLabel, "counted " + line.CountedLabel, line.HasDifference);
                    if (line.ValuePaisa is not null)
                    {
                        valueTotal += line.ValuePaisa.Value;
                    }

                    if (line.HasDifference)
                    {
                        differenceCount++;
                    }
                }

                document.Lines.Add(ReceiptLine.Sep(width));
                Pair("Lines", lines.Count.ToString(CultureInfo.InvariantCulture));
                Pair("Differences", differenceCount.ToString(CultureInfo.InvariantCulture), differenceCount > 0);
                Pair("Value", canSeeCost ? Money.Format(valueTotal) : "hidden", bold: true);
                return ServiceResult<ReceiptDocument>.Success(document);
            });
        }
        catch (ValidationException exception) { return ServiceResult<ReceiptDocument>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The stock-take sheet could not be prepared.", exception);
            return ServiceResult<ReceiptDocument>.Fail("The stock-take sheet could not be prepared. Refresh and try again.");
        }
    }

    /// <summary>Searches medicines for legacy catalogue compatibility; only eligible rows carry tokens;
    /// Desktop uses LoadFound to distinguish a verified empty result from a failed read.</summary>
    public List<Product> NotOnSheet(User? user, int sessionId, string? term = null)
    {
        if (_db.Sessions.Enabled)
        {
            var result = LoadFound(user, sessionId, term);
            return result.Ok && result.Value is not null ? result.Value.ToList() : new List<Product>();
        }
        // Disabled-host catalogue compatibility: old clients/tests use this for variant/cost metadata,
        // even without a session or with already-batched products. It is NOT an eligibility promise.
        // Only actually eligible rows receive a Found token; every Add still rechecks D-121/A.
        var text = (term ?? string.Empty).Trim();
        try
        {
            return _db.Snapshot(connection =>
            {
                var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.StockTake);
                var canSeeCost = CostPolicy.CanSee(_permissions, _settings, reader);
                var products = _db.Query<Product>(connection, @"
SELECT p.id AS id, p.name AS name, p.base_unit AS baseUnit, p.box_strips AS boxStrips,
       p.strip_tablets AS stripTablets, p.cost_paisa AS costPaisa, p.retail_paisa AS retailPaisa,
       p.reorder_level AS reorderLevel, p.active AS active, p.strength_value AS strengthValue,
       p.strength_unit AS strengthUnit, p.pack_size_label AS packSizeLabel
FROM products p
WHERE p.active = 1
  AND (@term = '' OR p.name LIKE @like)
  AND NOT EXISTS (SELECT 1 FROM stock_take_items i WHERE i.stock_take_id = @sessionId AND i.product_id = p.id)
ORDER BY p.name COLLATE NOCASE
LIMIT 40;", new { sessionId, term = text, like = "%" + text + "%" });
                foreach (var product in products)
                {
                    if (ReadFoundProducts(connection, sessionId, product.Id, string.Empty).Count == 1)
                        product.EditVersion = new EditVersion(_db, "stock_take_found", product.Id, FoundEditFingerprint(connection, sessionId, product.Id));
                    product.CostKnown = canSeeCost;
                    if (!canSeeCost) product.CostPaisa = 0;
                    product.MarginKnown = false;
                    product.MarginPercent = 0;
                }
                return products;
            });
        }
        catch (ValidationException) { return new List<Product>(); }
        catch (Exception exception)
        {
            _log.Error("The legacy Found catalogue could not be searched.", exception);
            return new List<Product>();
        }
    }

    /// <summary>Coherent authorized, open-session Found search. D-121/A: no batch record at all,
    /// in the stored scope, not already on the sheet. Tokens are comparison evidence, not eligibility.</summary>
    public ServiceResult<IReadOnlyList<Product>> LoadFound(User? user, int sessionId, string? term = null)
    {
        var text = (term ?? string.Empty).Trim();
        try
        {
            return _db.Snapshot(connection =>
            {
                var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.StockTake);
                var session = LoadSession(connection, sessionId)
                    ?? throw new ValidationException("That stock-take was not found. Keep your input and review the session.");
                if (!session.IsOpen) throw new ValidationException("Only an open stock-take can search for Found medicines. Review history instead.");
                var canSeeCost = CostPolicy.CanSee(_permissions, _settings, reader);
                var products = ReadFoundProducts(connection, sessionId, null, text);
                foreach (var product in products)
                {
                    product.EditVersion = new EditVersion(_db, "stock_take_found", product.Id, FoundEditFingerprint(connection, sessionId, product.Id));
                    product.CostKnown = canSeeCost;
                    if (!canSeeCost) product.CostPaisa = 0;
                    product.MarginKnown = false;
                    product.MarginPercent = 0;
                }
                return ServiceResult<IReadOnlyList<Product>>.Success(products.AsReadOnly());
            });
        }
        catch (ValidationException exception) { return ServiceResult<IReadOnlyList<Product>>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The medicines eligible for Found could not be searched.", exception);
            return ServiceResult<IReadOnlyList<Product>>.Fail("The Found search failed. Keep your input and search again; no candidates were verified.");
        }
    }

    // The ONE business predicate for both authorized picker snapshots and every AddFound route.
    // Filtering precedes LIMIT, so ineligible alphabetical matches cannot hide an eligible candidate.
    private List<Product> ReadFoundProducts(SqliteConnection connection, int sessionId, int? productId, string text) =>
        _db.Query<Product>(connection, @"
SELECT p.id AS id, p.name AS name, p.base_unit AS baseUnit, p.box_strips AS boxStrips,
       p.strip_tablets AS stripTablets, p.cost_paisa AS costPaisa, p.retail_paisa AS retailPaisa,
       p.reorder_level AS reorderLevel, p.active AS active, p.strength_value AS strengthValue,
       p.strength_unit AS strengthUnit, p.pack_size_label AS packSizeLabel
FROM products p
JOIN stock_takes t ON t.id=@sessionId AND t.status='open'
WHERE p.active = 1
  AND (@productId IS NULL OR p.id=@productId)
  AND (t.room IS NULL OR IFNULL(p.room, '')=t.room)
  AND (t.category_id IS NULL OR p.category_id=t.category_id)
  AND NOT EXISTS (SELECT 1 FROM batches b WHERE b.product_id=p.id)
  AND NOT EXISTS (SELECT 1 FROM stock_take_items i WHERE i.stock_take_id = @sessionId AND i.product_id = p.id)
  AND (@term = '' OR p.name LIKE @like)
ORDER BY p.name COLLATE NOCASE
LIMIT 40;", new { sessionId, productId, term = text, like = "%" + text + "%" });

    // ------------------------------------------------------------------ helpers

    private const string StockChangedMessage = "Stock changed or its frozen baseline could not be verified. Nothing was applied. Keep this sheet for reference, cancel this stock-take, open a NEW session and count again. Refresh or editing counts cannot repair the old stock baseline.";

    // Only Open/AddFound call this. Count/Clear/Refresh/Apply never rebase an old sheet.
    private void CaptureStockGuard(SqliteConnection connection, int lineId, int productId, int? batchId)
    {
        var guard = StockGuard(connection, productId, batchId);
        if (_db.Execute(connection, "UPDATE stock_take_items SET stock_guard=@guard WHERE id=@lineId;",
            new { guard, lineId }) != 1)
            throw new ValidationException("The frozen stock baseline could not be stored. Open the stock-take again.");
    }

    public ServiceResult<StockTakeResult> ApplyChecked(User? user, int sessionId, string? note, EditVersion? expected)
    {
        if (expected is null) return new ServiceResult<StockTakeResult> { Error = ApplyEditChanged, NoCommitConfirmed = true };
        return Apply(user, sessionId, note, expected);
    }

    /// <summary>Coherent read; null Current is verified empty, never an authorization/read failure.
    /// An explicit pinned ID is never replaced with the newest session on failure.</summary>
    public ServiceResult<StockTakeReviewForm> LoadReview(User? user, int? sessionId = null)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.StockTake);
                var id = sessionId ?? _db.QuerySingle<int?>(connection,
                    "SELECT id FROM stock_takes ORDER BY CASE WHEN status='open' THEN 0 ELSE 1 END,id DESC LIMIT 1;");
                var current = id.HasValue ? CaptureSessionEdit(connection, id.Value, reader) : null;
                var history = ReadHistory(connection);
                var canSeeCost = CostPolicy.CanSee(_permissions, _settings, reader);
                foreach (var row in history) ProjectSession(row, canSeeCost);
                return ServiceResult<StockTakeReviewForm>.Success(new StockTakeReviewForm(current, history));
            });
        }
        catch (ValidationException exception) { return ServiceResult<StockTakeReviewForm>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The stock-take page review could not be loaded.", exception);
            return ServiceResult<StockTakeReviewForm>.Fail("The stock-take review failed. Input kept; no new posting baseline is available.");
        }
    }

    private const string ApplyEditChanged = "The reviewed sheet or its unit context changed. Keep your input; explicitly Refresh and review before a NEW Apply attempt.";
    private void RequireApplyEdit(SqliteConnection connection, int sessionId, EditVersion? expected)
    {
        _db.RequireWriteTransaction(connection);
        if (expected is null && !_db.Sessions.Enabled) return; // Compatibility only, not Desktop protection.
        if (expected is null || !ReferenceEquals(expected.Database, _db) || expected.Scope != "stock_take_apply"
            || expected.Id != sessionId || expected.Fingerprint != ApplyEditFingerprint(connection, sessionId))
            throw new ValidationException(ApplyEditChanged);
    }

    private string ApplyEditFingerprint(SqliteConnection connection, int sessionId)
    {
        // Compare reviewed counts AND their displayed conversion context, not current cost/stock.
        // D-120's separate stored stock guard must still pass; this read NEVER captures/rebases it.
        var missing = _db.QuerySingle<int>(connection, @"
SELECT COUNT(*) FROM stock_take_items i
LEFT JOIN products p ON p.id=i.product_id
LEFT JOIN stock_take_pack_revisions r ON r.product_id=p.id
WHERE i.stock_take_id=@id AND (p.id IS NULL OR r.product_id IS NULL);", new { id = sessionId });
        if (missing != 0 || _db.QuerySingle<int>(connection,
            "SELECT COUNT(*) FROM stock_take_unit_revision WHERE id=1;") != 1)
            throw new ValidationException(ApplyEditChanged);
        return SessionEditFingerprint(connection, sessionId) + "|" + _db.Fingerprint(connection, @"
SELECT i.id,p.id,p.name,p.base_unit,p.box_strips,p.strip_tablets,p.active,r.revision
FROM stock_take_items i JOIN products p ON p.id=i.product_id
JOIN stock_take_pack_revisions r ON r.product_id=p.id
WHERE i.stock_take_id=@id ORDER BY i.id;", sessionId)
            + "|" + _db.Fingerprint(connection, "SELECT id,revision FROM stock_take_unit_revision WHERE id=1;", sessionId)
            + "|" + _db.Fingerprint(connection, "SELECT id,name,active,whole_only FROM units ORDER BY id;", sessionId);
    }

    /// <summary>Open has a new, pinned scope, not an existing edit baseline. The returned ID is authoritative.</summary>
    public ServiceResult<StockTakeSession> OpenChecked(User? user, string? room = null, int? categoryId = null, string? note = null) =>
        Open(user, room, categoryId, note);

    public ServiceResult AddFoundChecked(User? user, int sessionId, int productId, EditVersion? expected)
    {
        if (expected is null) return new ServiceResult { Error = SessionEditChanged, NoCommitConfirmed = true };
        return AddFound(user, sessionId, productId, expected);
    }

    public ServiceResult CancelChecked(User? user, int sessionId, string? reason, EditVersion? expected)
    {
        if (expected is null) return new ServiceResult { Error = SessionEditChanged, NoCommitConfirmed = true };
        return Cancel(user, sessionId, reason, expected);
    }

    /// <summary>One coherent authorized sheet, not Current/newest-session navigation.</summary>
    public ServiceResult<StockTakeSessionEditForm> LoadSessionEdit(User? user, int sessionId)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.StockTake);
                return ServiceResult<StockTakeSessionEditForm>.Success(CaptureSessionEdit(connection, sessionId, reader));
            });
        }
        catch (ValidationException exception) { return ServiceResult<StockTakeSessionEditForm>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The stock-take review could not be loaded.", exception);
            return ServiceResult<StockTakeSessionEditForm>.Fail("The stock-take review could not be loaded. Keep your input and verify before writing.");
        }
    }

    /// <summary>Management-only cancellation does not acquire a new StockTake module requirement.
    /// A manager without that module gets only masked closed/review metadata, no sheet or money.</summary>
    public ServiceResult<StockTakeSessionEditForm> LoadCancelEdit(User? user, int sessionId)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                var manager = RequireSessionManager(connection, user);
                return ServiceResult<StockTakeSessionEditForm>.Success(CaptureSessionEdit(connection, sessionId, manager, managementOnly: true));
            });
        }
        catch (ValidationException exception) { return ServiceResult<StockTakeSessionEditForm>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The cancellation review could not be loaded.", exception);
            return ServiceResult<StockTakeSessionEditForm>.Fail("The cancellation review could not be loaded. Verify the session before cancelling.");
        }
    }

    private const string SessionEditChanged = "The reviewed stock-take or medicine changed. Keep your input; explicitly review the session/search again before a NEW attempt.";
    private static ServiceResult SessionMutationFailure(TransactionOutcome outcome, string error) => new()
    {
        Error = outcome.NoCommitConfirmed ? error : "The stock-take change is unconfirmed. Do not repeat it; verify the sheet/history before reopening.",
        NoCommitConfirmed = outcome.NoCommitConfirmed
    };
    private static ServiceResult<StockTakeSession> SessionOpenFailure(TransactionOutcome outcome, string error) => new()
    {
        Error = outcome.NoCommitConfirmed ? error : "Opening the stock-take is unconfirmed. Do not open another copy; verify history before reopening.",
        NoCommitConfirmed = outcome.NoCommitConfirmed
    };

    private User RequireSessionManager(SqliteConnection connection, User? actor)
    {
        _db.Sessions.Require(actor);
        if (actor is not { Active: true, CanManage: true } || actor.Id <= 0)
            throw new ValidationException("Only the active owner or manager can cancel a stock-take.");
        var current = _db.QuerySingle<User>(connection,
            "SELECT id,name,role,active FROM users WHERE id=@id;", new { id = actor.Id });
        if (current is not { Active: true, CanManage: true } || current.Kind != actor.Kind)
            throw new ValidationException("The management account changed. Sign in again before cancelling.");
        _db.Sessions.Carry(actor, current);
        return current;
    }

    private string SessionEditFingerprint(SqliteConnection connection, int sessionId) =>
        _db.Fingerprint(connection, "SELECT * FROM stock_takes WHERE id=@id;", sessionId)
        + "|" + _db.Fingerprint(connection, "SELECT * FROM stock_take_items WHERE stock_take_id=@id ORDER BY id;", sessionId);

    private string FoundEditFingerprint(SqliteConnection connection, int sessionId, int productId)
    {
        if (_db.QuerySingle<int>(connection, @"
SELECT COUNT(*) FROM products p JOIN stock_take_pack_revisions r ON r.product_id=p.id
WHERE p.id=@id AND p.active=1;", new { id = productId }) != 1)
            throw new ValidationException(SessionEditChanged);
        return sessionId.ToString(CultureInfo.InvariantCulture) + "|" + SessionEditFingerprint(connection, sessionId)
            + "|" + _db.Fingerprint(connection, @"
SELECT p.id,p.name,p.active,p.base_unit,p.box_strips,p.strip_tablets,p.cost_paisa,r.revision,p.room,p.category_id
FROM products p JOIN stock_take_pack_revisions r ON r.product_id=p.id WHERE p.id=@id;", productId)
            + "|" + StockGuard(connection, productId, null);
    }

    private void RequireSessionEdit(SqliteConnection connection, int sessionId, EditVersion? expected)
    {
        _db.RequireWriteTransaction(connection);
        if (expected is null && !_db.Sessions.Enabled) return; // Legacy unversioned automation, not Desktop protection.
        if (expected is null || !ReferenceEquals(expected.Database, _db) || expected.Scope != "stock_take_session"
            || expected.Id != sessionId || expected.Fingerprint != SessionEditFingerprint(connection, sessionId))
            throw new ValidationException(SessionEditChanged);
    }
    private void RequireFoundEdit(SqliteConnection connection, int sessionId, int productId, EditVersion? expected)
    {
        _db.RequireWriteTransaction(connection);
        if (expected is null && !_db.Sessions.Enabled) return;
        if (expected is null || !ReferenceEquals(expected.Database, _db) || expected.Scope != "stock_take_found"
            || expected.Id != productId || expected.Fingerprint != FoundEditFingerprint(connection, sessionId, productId))
            throw new ValidationException(SessionEditChanged);
    }

    private StockTakeSessionEditForm CaptureSessionEdit(SqliteConnection connection, int sessionId, User reader, int? savedLineId = null, bool managementOnly = false)
    {
        var session = LoadSession(connection, sessionId) ?? throw new ValidationException("That stock-take was not found.");
        var version = new EditVersion(_db, "stock_take_session", sessionId, SessionEditFingerprint(connection, sessionId));
        var canRead = _permissions.Can(reader, Modules.StockTake);
        if (!canRead && !managementOnly) throw new ValidationException("The stock-take read permission could not be verified.");
        var canSeeCost = canRead && CostPolicy.CanSee(_permissions, _settings, reader);
        var lines = canRead ? ReadSheet(connection, sessionId, false) : new List<StockTakeLine>();
        if (session.IsOpen)
        {
            var active = _db.Query<int>(connection, "SELECT id FROM products WHERE active=1;").ToHashSet();
            foreach (var line in lines)
                if (active.Contains(line.ProductId))
                    line.CountEdit = CaptureCountEdit(connection, line.Id, reader, line, session);
        }
        ProjectLines(lines, canSeeCost);
        ProjectSession(session, canSeeCost);
        var applyVersion = session.IsOpen && canRead
            ? new EditVersion(_db, "stock_take_apply", sessionId, ApplyEditFingerprint(connection, sessionId)) : null;
        return new StockTakeSessionEditForm(session, lines, version, savedLineId, applyVersion);
    }

    /// <summary>Checked UI entry: never manufacture a fresh baseline at Save/Clear time.</summary>
    public ServiceResult CountChecked(User? user, int lineId, double qtyEntered, string? unit, string? note, EditVersion? expected)
    {
        if (expected is null) return new ServiceResult { Error = CountEditChanged, NoCommitConfirmed = true };
        return Count(user, lineId, qtyEntered, unit, note, expected);
    }

    public ServiceResult ClearCountChecked(User? user, int lineId, EditVersion? expected)
    {
        if (expected is null) return new ServiceResult { Error = CountEditChanged, NoCommitConfirmed = true };
        return ClearCount(user, lineId, expected);
    }

    /// <summary>Explicit authorized review. Failure is not an empty/not-counted row.</summary>
    public ServiceResult<StockTakeCountEditForm> LoadCountEdit(User? user, int lineId)
    {
        try
        {
            return _db.Snapshot(connection =>
            {
                var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.StockTake);
                return ServiceResult<StockTakeCountEditForm>.Success(CaptureCountEdit(connection, lineId, reader));
            });
        }
        catch (ValidationException exception) { return ServiceResult<StockTakeCountEditForm>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The count editor could not be loaded.", exception);
            return ServiceResult<StockTakeCountEditForm>.Fail("The count editor could not be loaded. Keep your input and try an explicit review.");
        }
    }

    private const string CountEditChanged = "The count or its unit context changed. Keep your input; review the latest row before a new attempt.";
    private static ServiceResult CountEditFailure(TransactionOutcome outcome, string error) => new()
    {
        Error = outcome.NoCommitConfirmed ? error : "The count change is unconfirmed. Do not retry; verify the sheet before reopening this page.",
        NoCommitConfirmed = outcome.NoCommitConfirmed
    };

    private void RequireCountEdit(SqliteConnection connection, int lineId, EditVersion? expected)
    {
        _db.RequireWriteTransaction(connection);
        // Old automation/test hosts retain their unversioned API. Authenticated Desktop never does.
        if (expected is null && !_db.Sessions.Enabled) return;
        if (expected is null || !ReferenceEquals(expected.Database, _db) || expected.Scope != "stock_take_count"
            || expected.Id != lineId || expected.Fingerprint != CountEditFingerprint(connection, lineId))
            throw new ValidationException(CountEditChanged);
    }

    private string CountEditFingerprint(SqliteConnection connection, int lineId)
    {
        var evidence = _db.QuerySingle<int>(connection, @"
SELECT COUNT(*) FROM stock_take_items i
JOIN products p ON p.id=i.product_id
JOIN stock_take_pack_revisions r ON r.product_id=p.id
JOIN stock_take_unit_revision u ON u.id=1
WHERE i.id=@id;", new { id = lineId });
        if (evidence != 1) throw new ValidationException(CountEditChanged);
        return _db.Fingerprint(connection, @"
SELECT i.*,t.id,t.status,t.code,t.room,t.category_id,
       p.name,p.box_strips,p.strip_tablets,p.base_unit,p.active,r.revision,u.revision
FROM stock_take_items i JOIN stock_takes t ON t.id=i.stock_take_id
JOIN products p ON p.id=i.product_id
JOIN stock_take_pack_revisions r ON r.product_id=p.id
JOIN stock_take_unit_revision u ON u.id=1
WHERE i.id=@id;", lineId)
            + "|" + _db.Fingerprint(connection, "SELECT id,name,active,whole_only FROM units ORDER BY id;", lineId);
    }

    private StockTakeCountEditForm CaptureCountEdit(SqliteConnection connection, int lineId, User reader, StockTakeLine? loaded = null, StockTakeSession? loadedSession = null)
    {
        var context = _db.QuerySingle<LineDbRow>(connection, @"
SELECT i.id,i.stock_take_id AS sessionId,i.product_id AS productId,
       t.status,p.box_strips AS boxStrips,p.strip_tablets AS stripTablets,p.base_unit AS baseUnit
FROM stock_take_items i JOIN stock_takes t ON t.id=i.stock_take_id
JOIN products p ON p.id=i.product_id WHERE i.id=@id AND p.active=1;", new { id = lineId })
            ?? throw new ValidationException("That medicine is not on an active sheet any more.");
        if (context.Status != "open") throw new ValidationException("This stock-take is locked. Review history instead.");
        var version = new EditVersion(_db, "stock_take_count", lineId, CountEditFingerprint(connection, lineId));
        var line = loaded ?? ReadSheet(connection, context.SessionId, false).Single(row => row.Id == lineId);
        var canSeeCost = CostPolicy.CanSee(_permissions, _settings, reader);
        ProjectLines(new List<StockTakeLine> { line }, canSeeCost);
        var session = loadedSession ?? LoadSession(connection, context.SessionId)!;
        ProjectSession(session, canSeeCost);
        return new StockTakeCountEditForm(line, context.SessionId, context.BoxStrips, context.StripTablets,
            context.BaseUnit, UnitPolicy.RequiresWhole(_db, connection, context.BaseUnit), version, session);
    }

    private string StockGuard(SqliteConnection connection, int productId, int? batchId)
    {
        // Revision evidence is required, not an optional/default-zero fallback. Cost/price edits
        // deliberately do not invalidate frozen valuation. Found rows cover the product's batches.
        var missing = _db.QuerySingle<long>(connection, @"
SELECT COUNT(1) FROM batches b LEFT JOIN stock_take_stock_revisions r ON r.batch_id=b.id
WHERE ((@batchId IS NOT NULL AND b.id=@batchId) OR (@batchId IS NULL AND b.product_id=@productId))
  AND r.batch_id IS NULL;", new { productId, batchId });
        if (missing != 0) throw new ValidationException(StockChangedMessage);
        if (!batchId.HasValue && _db.QuerySingle<long>(connection,
            "SELECT COUNT(1) FROM stock_take_product_revisions WHERE product_id=@productId;", new { productId }) != 1)
            throw new ValidationException(StockChangedMessage);
        // Fingerprint's parameters support id/entity; productId is used only when no batch exists.
        var scopeId = batchId ?? productId;
        return batchId.HasValue
            ? _db.Fingerprint(connection, @"
SELECT b.id,b.product_id,b.qty_base,b.active,r.revision
FROM batches b JOIN stock_take_stock_revisions r ON r.batch_id=b.id
WHERE b.id=@id ORDER BY b.id;", scopeId)
            : _db.Fingerprint(connection,
                "SELECT product_id,revision FROM stock_take_product_revisions WHERE product_id=@id;", productId)
                + "|" + _db.Fingerprint(connection, @"
SELECT b.id,b.product_id,b.qty_base,b.active,r.revision
FROM batches b JOIN stock_take_stock_revisions r ON r.batch_id=b.id
WHERE b.product_id=@id ORDER BY b.id;", scopeId);
    }

    private void RequireFrozenStock(SqliteConnection connection, ApplyRow line)
    {
        if (string.IsNullOrWhiteSpace(line.StockGuard)
            || !string.Equals(line.StockGuard, StockGuard(connection, line.ProductId, line.BatchId), StringComparison.Ordinal))
            throw new ValidationException(StockChangedMessage);
    }

    /// <summary>Validate saved Found rows too, not just new Add/search. A valid old stock guard
    /// may have frozen an already-batched product. Do not reuse the Add predicate: this row is
    /// already on the sheet. Called for the entire counted set before any posting write.</summary>
    private void RequireUnbatchedFound(SqliteConnection connection, ApplyRow line)
    {
        _db.RequireWriteTransaction(connection);
        if (line.BatchId.HasValue) return;
        if (_db.QuerySingle<long>(connection,
            "SELECT EXISTS(SELECT 1 FROM batches WHERE product_id=@productId);", new { productId = line.ProductId }) != 0)
            throw new ValidationException(line.ProductName
                + ": this counted Found row already has a batch record (including inactive or zero). Nothing was applied. Keep this sheet; cancel it, open a NEW session and physically recount.");
    }

    /// <summary>Current eligibility, not a new frozen baseline or the Found Add predicate.
    /// Validate the whole counted set before posting, for ordinary and Found rows alike.</summary>
    private void RequireCurrentScope(SqliteConnection connection, int sessionId, ApplyRow line)
    {
        _db.RequireWriteTransaction(connection);
        if (_db.QuerySingle<long>(connection, @"
SELECT COUNT(*) FROM products p
JOIN stock_takes t ON t.id=@sessionId
WHERE p.id=@productId AND p.active=1
  AND (t.room IS NULL OR IFNULL(p.room, '')=t.room)
  AND (t.category_id IS NULL OR p.category_id=t.category_id);",
            new { sessionId, productId = line.ProductId }) != 1)
            throw new ValidationException(line.ProductName
                + ": this counted medicine is inactive or outside this session's room/category scope. Nothing was applied. Keep this sheet; cancel it, open a NEW session and physically recount.");
    }

    private sealed class StockGuardRow
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public int? BatchId { get; set; }
    }

    // Internal raw sheet/session reads stay separate from public projections: never feed
    // hidden money into Count/Apply or overwrite the frozen historical cost.
    private List<StockTakeLine> ReadSheet(SqliteConnection connection, int sessionId, bool differencesOnly)
    {
        var lines = _db.Query<StockTakeLine>(connection, @"
SELECT i.id AS id, i.product_id AS productId, p.name AS productName, i.batch_id AS batchId,
       b.batch_no AS batchNo, b.expiry_date AS expiryDate, p.rack_no AS rackNo,
       i.system_qty_base AS systemQtyBase, i.counted_qty_base AS countedQtyBase,
       i.unit_entered AS unitEntered, i.qty_entered AS qtyEntered, i.diff_qty_base AS diffQtyBase,
       i.value_paisa AS valuePaisa, u.name AS countedBy, i.counted_at AS countedAt, i.note AS note
FROM stock_take_items i
JOIN products p ON p.id = i.product_id
LEFT JOIN batches b ON b.id = i.batch_id
LEFT JOIN users u ON u.id = i.counted_by
WHERE i.stock_take_id = @sessionId
ORDER BY p.name COLLATE NOCASE, b.expiry_date, i.id;", new { sessionId });

        return differencesOnly
            ? lines.Where(line => line.HasDifference || (!line.IsCounted && Math.Abs(line.SystemQtyBase) > 0.0005)).ToList()
            : lines;
    }

    private static StockTakeSession? ProjectSession(StockTakeSession? session, bool canSeeCost)
    {
        if (session is null) return null;
        session.CostKnown = canSeeCost;
        if (!canSeeCost) { session.ShortPaisa = 0; session.ExtraPaisa = 0; }
        return session;
    }

    private static void ProjectLines(List<StockTakeLine> lines, bool canSeeCost)
    {
        foreach (var line in lines)
        {
            line.CostKnown = canSeeCost;
            if (!canSeeCost) line.ValuePaisa = null;
        }
    }

    private void RefreshTotals(SqliteConnection connection, int sessionId)
    {
        _db.Execute(connection, @"
UPDATE stock_takes
SET items_count = (SELECT COUNT(1) FROM stock_take_items WHERE stock_take_id = @id),
    diff_count  = (SELECT COUNT(1) FROM stock_take_items WHERE stock_take_id = @id
                     AND counted_qty_base IS NOT NULL AND ABS(diff_qty_base) > 0.0005),
    short_paisa = IFNULL((SELECT SUM(-value_paisa) FROM stock_take_items
                          WHERE stock_take_id = @id AND value_paisa < 0), 0),
    extra_paisa = IFNULL((SELECT SUM(value_paisa) FROM stock_take_items
                          WHERE stock_take_id = @id AND value_paisa > 0), 0)
WHERE id = @id;", new { id = sessionId });
    }

    private StockTakeSession? LoadSession(SqliteConnection connection, int id) =>
        _db.QuerySingle<StockTakeSession>(connection, @"
SELECT t.id AS id, t.code AS code, t.date AS date, t.status AS status, t.room AS room,
       t.category_id AS categoryId, t.note AS note, t.items_count AS itemsCount, t.diff_count AS diffCount,
       t.short_paisa AS shortPaisa, t.extra_paisa AS extraPaisa, u.name AS userName,
       t.applied_at AS appliedAt, a.name AS appliedBy,
       (SELECT COUNT(1) FROM stock_take_items i
        WHERE i.stock_take_id = t.id AND i.counted_qty_base IS NOT NULL) AS countedLines,
       (SELECT COUNT(1) FROM stock_take_items i WHERE i.stock_take_id = t.id) AS totalLines
FROM stock_takes t
LEFT JOIN users u ON u.id = t.user_id
LEFT JOIN users a ON a.id = t.applied_by
WHERE t.id = @id;", new { id });

    private static double PerUnit(LineDbRow line, string? unit) =>
        Packs.PerUnit(line.BoxStrips, line.StripTablets, unit);

    // -------------------------------------------------------------------- types

    private sealed class LineDbRow
    {
        public int Id { get; set; }

        public int SessionId { get; set; }

        public int ProductId { get; set; }

        public double SystemQtyBase { get; set; }

        public long CostPaisa { get; set; }

        public string? Status { get; set; }

        public int BoxStrips { get; set; }

        public int StripTablets { get; set; }

        public string BaseUnit { get; set; } = "tablet";
    }

    private sealed class ApplyRow
    {
        public int Id { get; set; }

        public int ProductId { get; set; }

        public int? BatchId { get; set; }

        public double SystemQtyBase { get; set; }

        public double? CountedQtyBase { get; set; }

        public string? StockGuard { get; set; }

        public long CostPaisa { get; set; }

        public double? DiffQtyBase { get; set; }

        public long? ValuePaisa { get; set; }

        public string ProductName { get; set; } = string.Empty;

        public string BaseUnit { get; set; } = "tablet";
    }
}
