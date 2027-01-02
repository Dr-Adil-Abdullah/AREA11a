using System.Globalization;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;

namespace Area11.Core.Services;

/// <summary>
/// Returns (Spec §9, U-28, U-32, U-34, U-35). A customer brings medicine back; the shop must refund
/// exactly what it was paid for those units - never more - and the shelf must match what is standing
/// behind the counter.
///
/// The rules, all enforced inside one transaction:
///   • the return hangs on the original bill; an item that is not on that bill is refused;
///   • never more than was sold, counting every earlier return of the same bill;
///   • never more than the bill's remaining value, counting every earlier return;
///   • the khata is reduced only by what is still owed on THIS bill after chronological recoveries;
///     only the already-collected, not-yet-refunded remainder leaves the drawer;
///   • the original bill rows are never edited (15.1.6) - a return is a new record;
///   • goods go back to the SAME batch instantly (U-32), or to quarantine with a permanent
///     Q-number when the cashier deliberately chooses "not back to stock" (U-34).
///
/// The return gets ONE permanent number for all its lines (RET-0001), so the customer leaves with
/// one receipt (U-35).
/// </summary>
public sealed class ReturnService
{
    public const string ReasonDefective = "defective";
    public const string ReasonExpired = "expired";
    public const string ReasonChangedMind = "changed mind";
    public const string ReasonWrongItem = "wrong medicine";
    public const string ReasonOther = "other";

    private const string SplitPermissionMessage =
        "You do not have permission to split a customer return. Ask the owner to tick Split a customer return for this person.";
    private const string CreditOwnerOnlyMessage =
        "Credit/Advance remains owner-only. Choose Cash, Online or Goods parts that cover the return, or ask the owner.";

    public static readonly string[] Reasons =
    {
        ReasonDefective, ReasonExpired, ReasonChangedMind, ReasonWrongItem, ReasonOther
    };

    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly NumberingService _numbering;
    private readonly SettingsService _settings;
    private readonly PermissionService _permissions;
    private readonly LogService _log;
    private readonly OperationIdentityService? _identity;
    private readonly LocationStockService _locations;

    public ReturnService(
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

    /// <summary>Finds a bill by its printed number (INV-0001) - what the cashier types.</summary>
    public ServiceResult<int> FindSale(string? code, User? user)
    {
        var clean = (code ?? string.Empty).Trim();
        if (clean.Length == 0)
        {
            return ServiceResult<int>.Fail("Type the bill number first, for example INV-0001.");
        }

        try
        {
            using var connection = _db.Open();
            RequirePostingReader(connection, user);

            var id = _db.QuerySingle<int?>(connection,
                "SELECT id FROM sales WHERE upper(code) = upper(@code);", new { code = clean });

            return id is null
                ? ServiceResult<int>.Fail($"No bill found with the number {clean}.")
                : ServiceResult<int>.Success(id.Value);
        }
        catch (ValidationException exception) { return ServiceResult<int>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error($"The bill {clean} could not be looked up.", exception);
            return ServiceResult<int>.Fail("The bill could not be looked up.");
        }
    }

    /// <summary>
    /// "Which bill was it?" (F-20, Spec 9.1): the customer has no paper, so the shop looks the bill up
    /// by anything the person can remember - the number, a phone with or without dashes, a name, a
    /// medicine - and can narrow it by date.
    ///
    /// The result is a list, never a guess: two bills of Panadol on the same day are told apart by the
    /// date, the customer and the total, and a person chooses. Nothing is written here, so a wrong
    /// search costs nothing.
    /// </summary>
    public ServiceResult<List<SaleLookupRow>> Search(SaleLookupInput? input, User? user)
    {
        var term = (input?.Text ?? string.Empty).Trim();

        if (!TryReadDate(input?.FromDate, "From", out var fromDate, out var dateError)
            || !TryReadDate(input?.ToDate, "To", out var toDate, out dateError))
        {
            return ServiceResult<List<SaleLookupRow>>.Fail(dateError!);
        }

        if (fromDate.Length > 0 && toDate.Length > 0
            && string.CompareOrdinal(fromDate, toDate) > 0)
        {
            return ServiceResult<List<SaleLookupRow>>.Fail(
                "The 'From' date is after the 'To' date. Swap them, or leave one empty.");
        }

        if (term.Length == 0 && fromDate.Length == 0 && toDate.Length == 0)
        {
            return ServiceResult<List<SaleLookupRow>>.Fail(
                "Type a bill number, a phone number, a name or a medicine - or choose a date. "
                + "An empty search would bring every bill the shop has ever made.");
        }

        try
        {
            // A phone is typed with dashes, spaces or a leading +, but it is stored however the
            // customer was added. Comparing the digits only makes 0300-1234567 and 03001234567 one
            // number - the one thing a person at the counter will not do is retype it properly.
            var digits = new string(term.Where(char.IsDigit).ToArray());

            using var connection = _db.Open();
            RequirePostingReader(connection, user);

            var rows = _db.Query<SaleLookupRow>(connection, @"
SELECT s.id AS saleId, s.code AS code, s.date AS date,
       IFNULL(c.name, '') AS customerName, IFNULL(c.phone, '') AS customerPhone,
       s.total_paisa AS totalPaisa, s.due_paisa AS duePaisa, s.status AS status,
       (SELECT COUNT(1) FROM sale_items i WHERE i.sale_id = s.id) AS lineCount
FROM sales s
LEFT JOIN customers c ON c.id = s.customer_id
WHERE (@term = ''
       OR s.code LIKE @like COLLATE NOCASE
       OR IFNULL(c.name, '') LIKE @like COLLATE NOCASE
       OR IFNULL(c.phone, '') LIKE @like COLLATE NOCASE
       OR (@digits <> '' AND REPLACE(REPLACE(REPLACE(IFNULL(c.phone, ''), '-', ''), ' ', ''), '+', '') LIKE @digits)
       OR EXISTS (SELECT 1 FROM sale_items i
                  WHERE i.sale_id = s.id AND IFNULL(i.name_snapshot, '') LIKE @like COLLATE NOCASE))
  AND (@fromDate = '' OR SUBSTR(s.date, 1, 10) >= @fromDate)
  AND (@toDate = '' OR SUBSTR(s.date, 1, 10) <= @toDate)
ORDER BY s.date DESC, s.id DESC
LIMIT 100;",
                new
                {
                    term,
                    like = "%" + term + "%",
                    digits = digits.Length >= 3 ? "%" + digits + "%" : string.Empty,
                    fromDate,
                    toDate
                });

            return ServiceResult<List<SaleLookupRow>>.Success(rows);
        }
        catch (ValidationException exception) { return ServiceResult<List<SaleLookupRow>>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The bills could not be searched.", exception);
            return ServiceResult<List<SaleLookupRow>>.Fail("The bills could not be searched.");
        }
    }

    /// <summary>
    /// A date typed by a person, in any of the three shapes the shop already uses, turned into the
    /// yyyy-MM-dd the database compares. Empty is allowed (no limit); nonsense is refused by name,
    /// because "From date is not a date" is a sentence the owner can act on.
    /// </summary>
    private static bool TryReadDate(string? text, string which, out string date, out string? error)
    {
        date = string.Empty;
        error = null;

        var clean = (text ?? string.Empty).Trim();
        if (clean.Length == 0)
        {
            return true;
        }

        var formats = new[] { "yyyy-MM-dd", "yyyy/MM/dd", "dd-MM-yyyy", "dd/MM/yyyy" };

        if (!DateTime.TryParseExact(clean, formats, CultureInfo.InvariantCulture, DateTimeStyles.None,
                out var parsed))
        {
            error = "The " + which + " date '" + clean + "' is not a date. Write it as 2026-10-20.";
            return false;
        }

        date = parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return true;
    }

    /// <summary>Every line of a bill, with what already came back and what a full return would refund.</summary>
    public ServiceResult<List<ReturnLineOption>> Lines(int saleId, User? user)
    {
        try
        {
            using var connection = _db.Open();
            RequirePostingReader(connection, user);
            var sale = LoadSale(connection, saleId);
            SaleExceptionService.RequireSaleNotDisputed(_db, connection, saleId);

            var items = ReadItemRows(connection, sale).Cast<ReturnLineOption>().ToList();
            return ServiceResult<List<ReturnLineOption>>.Success(items);
        }
        catch (ValidationException exception)
        {
            return ServiceResult<List<ReturnLineOption>>.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error($"The lines of bill {saleId} could not be loaded for a return.", exception);
            return ServiceResult<List<ReturnLineOption>>.Fail("The bill could not be loaded.");
        }
    }

    /// <summary>What the refund would be, without writing anything (the number the cashier reads out).</summary>
    public ServiceResult<ReturnQuote> Quote(ReturnInput input, User user)
    {
        if (input is null)
            return ServiceResult<ReturnQuote>.Fail("Nothing to quote.");
        if (TenderPolicy.IsCard(input.RefundMethod))
            return ServiceResult<ReturnQuote>.Fail(TenderPolicy.CardRemovedMessage);
        try
        {
            using var connection = _db.Open();
            user = RequirePostingReader(connection, user);
            var plan = Plan(connection, input, user);

            return ServiceResult<ReturnQuote>.Success(new ReturnQuote
            {
                RefundPaisa = plan.RefundPaisa,
                CashPaisa = plan.CashPaisa,
                OnlinePaisa = plan.OnlinePaisa,
                GoodsPaisa = plan.GoodsPaisa,
                RefundMethod = plan.RefundMethod,
                CreditReducedPaisa = plan.CreditPaisa,
                RefundablePaisa = plan.RefundablePaisa,
                Warnings = plan.Warnings
            }, plan.Warnings.ToArray());
        }
        catch (ValidationException exception)
        {
            return ServiceResult<ReturnQuote>.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("The refund could not be calculated.", exception);
            return ServiceResult<ReturnQuote>.Fail("The refund could not be calculated.");
        }
    }

    /// <summary>Current local account/module preflight; not a login-session token.</summary>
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
            _log.Error("Return access could not be checked.", exception);
            return ServiceResult.Fail("Return access could not be checked. Sign in or refresh before taking returns.");
        }
    }

    internal User RequirePostingReader(SqliteConnection connection, User? user) =>
        SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Returns);

    public ServiceResult<ReturnResult> Create(ReturnInput input, User user, string? operationId = null)
    {
        var outcome = new TransactionOutcome();
        if (input is null)
        {
            return new ServiceResult<ReturnResult> { Error = "Nothing to save.", NoCommitConfirmed = true };
        }
        if (TenderPolicy.IsCard(input.RefundMethod))
        {
            return new ServiceResult<ReturnResult>
            {
                Error = TenderPolicy.CardRemovedMessage,
                NoCommitConfirmed = true
            };
        }

        var useIdentity = !string.IsNullOrWhiteSpace(operationId) && _identity is not null;
        if (useIdentity)
        {
            // A committed identity is also a result document. Check the current actor and split
            // grant before reading it, so a revoked user cannot replay somebody else's return.
            var access = AuthorizeCreate(input, user);
            if (access is not null) return access;

            var identity = _identity!.BeginComposed(operationId!, OperationIdentityService.OperationReturnCreate,
                CanonicalContent(input), TrimIdentityNote("Return for sale " + input.SaleId));
            if (identity.Kind == OperationIdentityBeginKind.AlreadyCommitted)
            {
                // Recheck in a fresh read as well as the preflight: permission may have changed
                // while the identity row was being inspected. No business write occurs on replay.
                var replay = AuthorizeReplay(identity, input, user);
                if (replay is not null) return replay;
            }
            if (identity.Kind != OperationIdentityBeginKind.Proceed)
            {
                return Refused(identity);
            }
        }

        try
        {
            var result = _db.Tx(connection =>
            {
                var reader = RequirePostingReader(connection, user);
                // A local bridge keeps the posting call's shape unchanged: the reader is resolved
                // inside the transaction, then the save runs. The bridge only forwards the
                // operation identity into Save so the committed result and its identity agree.
                return Save(connection, input, reader);
                ServiceResult<ReturnResult> Save(SqliteConnection bridgeConnection, ReturnInput bridgeInput, User bridgeReader) =>
                    SaveCore(bridgeConnection, bridgeInput, bridgeReader, operationId, useIdentity);
            }, outcome);
            return result;
        }
        catch (ValidationException exception)
        {
            if (useIdentity && outcome.NoCommitConfirmed) _identity!.ObserveRolledBack(operationId!);
            return new ServiceResult<ReturnResult> { Error = outcome.NoCommitConfirmed ? exception.Message
                : "The return outcome is unconfirmed. Check the returns history before retrying.",
                NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
        catch (Exception exception)
        {
            _log.Error("The return could not be saved.", exception);
            if (useIdentity && outcome.NoCommitConfirmed) _identity!.ObserveRolledBack(operationId!);
            return new ServiceResult<ReturnResult> { Error = outcome.NoCommitConfirmed
                ? "The return could not be saved; no commit was made."
                : "The return outcome is unconfirmed. Check the returns history before retrying.",
                NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
    }

    /// <summary>Authorize before an operation identity is read or reserved; null means allowed.</summary>
    private ServiceResult<ReturnResult>? AuthorizeCreate(ReturnInput input, User user)
    {
        try
        {
            _db.Read(connection =>
            {
                var reader = RequirePostingReader(connection, user);
                RequireSplitPermission(reader, input);
                return true;
            });
            return null;
        }
        catch (Exception exception)
        {
            return CreateAccessError(exception);
        }
    }

    /// <summary>Replay only after the same current-account and split checks, without writing.</summary>
    private ServiceResult<ReturnResult>? AuthorizeReplay(OperationIdentityService.BeginOutcome identity,
        ReturnInput input, User user)
    {
        try
        {
            return _db.Read(connection =>
            {
                var reader = RequirePostingReader(connection, user);
                RequireSplitPermission(reader, input);
                return ReplayCommitted(identity);
            });
        }
        catch (Exception exception)
        {
            return CreateAccessError(exception);
        }
    }

    private ServiceResult<ReturnResult> CreateAccessError(Exception exception)
    {
        if (exception is ValidationException validation)
        {
            return new ServiceResult<ReturnResult> { Error = validation.Message, NoCommitConfirmed = true };
        }
        _log.Error("The return access could not be confirmed before the operation identity was used.", exception);
        return new ServiceResult<ReturnResult>
        {
            Error = "The return access could not be confirmed; no commit was made.",
            NoCommitConfirmed = true
        };
    }

    private void RequireSplitPermission(User user, ReturnInput input)
    {
        if (!IsExplicitSplit(input) || _permissions.Can(user, Modules.ReturnsSplit)) return;
        throw new ValidationException(SplitPermissionMessage);
    }

    /// <summary>Stable content for the identity hash: only what decides this exact return.</summary>
    private static string CanonicalContent(ReturnInput input)
    {
        var lines = input.Lines
            .Select(line => line.SaleItemId.ToString(CultureInfo.InvariantCulture) + ":"
                + line.QtyBase.ToString("R", CultureInfo.InvariantCulture)
                + (line.BinId is int binId ? ":" + binId.ToString(CultureInfo.InvariantCulture) : string.Empty))
            .OrderBy(part => part, StringComparer.Ordinal);

        // Do not change the JSON shape of an old direct return: operation ids committed before C3
        // must still replay the same request instead of looking like a different financial write.
        if (!input.PaymentPlanIsExplicit && !IsSplitRoute(input.RefundMethod)
            && (input.PaymentParts?.Count ?? 0) == 0)
        {
            var legacyPayload = new
            {
                saleId = input.SaleId,
                lines,
                reason = (input.Reason ?? string.Empty).Trim().ToLowerInvariant(),
                restock = input.Restock,
                note = (input.Note ?? string.Empty).Trim(),
                refundMethod = NormaliseRefundMethod(input.RefundMethod),
                refundTag = (input.RefundTag ?? string.Empty).Trim().ToLowerInvariant(),
                confirmCustomerKhataOffset = input.ConfirmCustomerKhataOffset
            };
            return System.Text.Json.JsonSerializer.Serialize(legacyPayload, Json.WriterOptions);
        }

        var payload = new Dictionary<string, object?>
        {
            ["saleId"] = input.SaleId,
            ["lines"] = lines,
            ["reason"] = (input.Reason ?? string.Empty).Trim().ToLowerInvariant(),
            ["restock"] = input.Restock,
            ["note"] = (input.Note ?? string.Empty).Trim(),
            ["refundMethod"] = IsSplitRoute(input.RefundMethod)
                ? PaymentRoutes.Split : NormaliseRefundMethod(input.RefundMethod),
            ["refundTag"] = (input.RefundTag ?? string.Empty).Trim().ToLowerInvariant(),
            ["confirmCustomerKhataOffset"] = input.ConfirmCustomerKhataOffset,
            ["paymentPlanIsExplicit"] = input.PaymentPlanIsExplicit,
            ["paymentParts"] = (input.PaymentParts ?? new List<PaymentPart>())
                .Select(part => part is null
                    ? "<null>"
                    : string.Join("|",
                        part.Route?.Trim().ToLowerInvariant() ?? string.Empty,
                        part.AmountPaisa.ToString(CultureInfo.InvariantCulture),
                        (part.WalletId ?? string.Empty).Trim().ToLowerInvariant(),
                        part.TransactionRef ?? string.Empty))
                .OrderBy(part => part, StringComparer.Ordinal)
                .ToArray()
        };

        // A changed split part conflicts with an earlier operation id just like a changed quantity
        // or refund method does; the part list is sorted so harmless ordering does not create a new id.
        return System.Text.Json.JsonSerializer.Serialize(payload, Json.WriterOptions);
    }

    private static string TrimIdentityNote(string? note) =>
        string.IsNullOrWhiteSpace(note) ? OperationIdentityService.OperationReturnCreate
            : note.Trim().Length <= 120 ? note.Trim() : note.Trim()[..120];

    /// <summary>The stored result of an earlier committed request, if this identity already won.</summary>
    private static ServiceResult<ReturnResult>? ReplayCommitted(OperationIdentityService.BeginOutcome identity)
    {
        if (identity.Kind != OperationIdentityBeginKind.AlreadyCommitted) return null;
        ReturnResult? value = null;
        if (!string.IsNullOrWhiteSpace(identity.ResultJson))
        {
            try { value = System.Text.Json.JsonSerializer.Deserialize<ReturnResult>(identity.ResultJson); }
            catch (System.Text.Json.JsonException) { value = null; }
        }
        // ReturnResult.Warnings/QuarantineCodes are init-only; the stored JSON always carries empty lists.
        value ??= new ReturnResult();
        value.Warnings.Add("This return was already saved earlier; it was not saved again.");
        return ServiceResult<ReturnResult>.Success(value);
    }

    private static ServiceResult<ReturnResult> Refused(OperationIdentityService.BeginOutcome identity) =>
        identity.Kind switch
        {
            OperationIdentityBeginKind.VerificationRequired =>
                new ServiceResult<ReturnResult> { Error = "An interrupted save of this return was never verified. Ask the owner or manager to verify it before trying again.",
                    NoCommitConfirmed = true },
            OperationIdentityBeginKind.ResolvedAlready =>
                new ServiceResult<ReturnResult> { Error = "An interrupted save of this return was already verified and closed. Enter it fresh if it is needed again.",
                    NoCommitConfirmed = true },
            _ => new ServiceResult<ReturnResult> { Error = identity.Error ?? "That save is refused.",
                NoCommitConfirmed = true }
        };

    // ------------------------------------------------------------------ saving

    /// <summary>
    /// Allocates an explicit split without losing a paisa at either the line or the part boundary.
    /// The first pass follows the proportional share; the second fills only the remaining line
    /// value from parts that still have money. Consequently every row sums to its refund and every
    /// column sums to the validated plan total, including halfway-rounding and negative-share cases.
    /// Legacy direct returns deliberately do not use this new allocator.
    /// </summary>
    private static long[,] AllocateSplitShares(ReturnPlan plan)
    {
        var totals = new[] { plan.CashPaisa, plan.CreditPaisa, plan.OnlinePaisa, plan.GoodsPaisa };
        var remainingParts = totals.ToArray();
        var shares = new long[plan.Lines.Count, totals.Length];

        for (var index = 0; index < plan.Lines.Count; index++)
        {
            var lineRemaining = plan.Lines[index].RefundPaisa;

            for (var part = 0; part < totals.Length; part++)
            {
                if (lineRemaining == 0 || remainingParts[part] == 0) continue;
                var ideal = plan.RefundPaisa == 0
                    ? 0L
                    : Calc.Round((double)totals[part] * plan.Lines[index].RefundPaisa / plan.RefundPaisa);
                var share = Math.Max(0L, Math.Min(ideal, Math.Min(remainingParts[part], lineRemaining)));
                shares[index, part] = share;
                remainingParts[part] -= share;
                lineRemaining -= share;
            }

            for (var part = 0; part < totals.Length && lineRemaining > 0; part++)
            {
                var share = Math.Min(remainingParts[part], lineRemaining);
                if (share <= 0) continue;
                shares[index, part] += share;
                remainingParts[part] -= share;
                lineRemaining -= share;
            }

            if (lineRemaining != 0)
                throw new ValidationException("The split parts do not cover the return lines; nothing was written.");
        }

        if (remainingParts.Any(amount => amount != 0))
            throw new ValidationException("The split parts do not add up to the return total; nothing was written.");
        return shares;
    }

    private ServiceResult<ReturnResult> SaveCore(SqliteConnection connection, ReturnInput input, User user,
        string? operationId, bool useIdentity)
    {
        var plan = Plan(connection, input, user);
        var cashShiftId = plan.CashPaisa > 0
            ? CashShiftGuard.RequireOpenShift(_db, connection, "cash refund", plan.CashPaisa)
            : (int?)null;
        var stamp = Clock.Now();
        var code = _numbering.Take(connection, "return");

        var quarantineCodes = new List<string>();
        var cashGiven = 0L;
        var onlineGiven = 0L;
        var creditGiven = 0L;
        int returnId = 0;
        long[,]? splitShares = IsSplitRoute(plan.RefundMethod)
            ? AllocateSplitShares(plan)
            : null;

        for (var index = 0; index < plan.Lines.Count; index++)
        {
            var line = plan.Lines[index];

            long cashShare;
            long creditShare;
            long onlineShare;
            long goodsShare;
            if (splitShares is not null)
            {
                cashShare = splitShares[index, 0];
                creditShare = splitShares[index, 1];
                onlineShare = splitShares[index, 2];
                goodsShare = splitShares[index, 3];
            }
            else
            {
                // Keep the legacy direct allocation unchanged. An explicit split uses the exact
                // row-and-column allocator below instead of independently rounded part shares.
                cashShare = index == plan.Lines.Count - 1
                    ? plan.CashPaisa - cashGiven
                    : Calc.Round((double)plan.CashPaisa * line.RefundPaisa / Math.Max(1, plan.RefundPaisa));
                creditShare = index == plan.Lines.Count - 1
                    ? plan.CreditPaisa - creditGiven
                    : Calc.Round((double)plan.CreditPaisa * line.RefundPaisa / Math.Max(1, plan.RefundPaisa));
                onlineShare = index == plan.Lines.Count - 1
                    ? plan.OnlinePaisa - onlineGiven
                    : Calc.Round((double)plan.OnlinePaisa * line.RefundPaisa / Math.Max(1, plan.RefundPaisa));
                goodsShare = 0;
            }

            cashGiven += cashShare;
            onlineGiven += onlineShare;
            creditGiven += creditShare;

            var restockAllocation = input.Restock
                ? _locations.PlanCustomerReturn(connection, line.Item.SaleItemId, line.Item.ProductId,
                    line.Item.BatchId, line.QtyBase, line.BinId)
                : null;
            line.RestockAllocation = restockAllocation;
            var returnBatchId = restockAllocation?.BatchId ?? line.Item.BatchId;
            var returnBinId = restockAllocation is not null
                ? restockAllocation.BinId
                : line.BinId is int requestedBin ? requestedBin == 0 ? (int?)null : requestedBin : line.Item.BinId;

            string? qcode = null;
            if (!input.Restock)
            {
                qcode = _numbering.Take(connection, "quarantine");
                quarantineCodes.Add(qcode);
            }

            _db.Execute(connection, @"
INSERT INTO sale_returns(date, sale_id, sale_item_id, product_id, batch_id, bin_id, qty_base, refund_paisa,
                         restock, reason, user_id, created_at, qcode, disposition,
                         qty_entered, unit_sold, note, cash_refund_paisa, credit_reduced_paisa, code,
                         online_refund_paisa, product_refund_paisa, unsettled_paisa, refund_method, refund_tag, shift_id)
VALUES(@date, @saleId, @itemId, @productId, @batchId, @binId, @qtyBase, @refund,
       @restock, @reason, @userId, @at, @qcode, @disposition,
       @qtyEntered, @unitSold, @note, @cash, @credit, @code,
       @online, @goods, @unsettled, @method, @tag, @shiftId);",
                new
                {
                    date = stamp,
                    saleId = plan.Sale.Id,
                    itemId = line.Item.SaleItemId,
                    productId = line.Item.ProductId,
                    batchId = returnBatchId,
                    binId = returnBinId,
                    qtyBase = line.QtyBase,
                    refund = line.RefundPaisa,
                    restock = input.Restock ? 1 : 0,
                    reason = string.IsNullOrWhiteSpace(input.Reason) ? ReasonChangedMind : input.Reason.Trim(),
                    userId = user.Id,
                    at = stamp,
                    qcode,
                    disposition = input.Restock ? "restocked" : "quarantine",
                    qtyEntered = line.QtyEntered,
                    unitSold = line.Item.UnitSold,
                    note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim(),
                    cash = cashShare,
                    credit = creditShare,
                    online = onlineShare,
                    goods = goodsShare,
                    unsettled = onlineShare,
                    method = plan.RefundMethod,
                    tag = string.IsNullOrWhiteSpace(plan.WalletId)
                        ? null
                        : plan.WalletId!.Trim().ToLowerInvariant(),
                    code,
                    shiftId = cashShiftId
                });

            var id = (int)_db.NextId(connection);
            DoctorPointsService.ReverseStandardReturn(_db, _audit, connection, plan.Sale.Id,
                line.Item.SaleItemId, id, line.QtyBase, user, stamp);
            if (returnId == 0)
            {
                returnId = id;
            }

            if (input.Restock)
            {
                Restock(connection, line, code, user, stamp, id);
            }
        }

        // Part 4: an online refund leaves the wallet ONCE, and only when the money really goes.
        //
        // My first design put an 'in' row here ("refund owed") and an 'out' row at payout. CI proved
        // it wrong: the 'in' row added money to the wallet that never arrived, so a payout against an
        // EMPTY wallet looked affordable (75000 in - 50000 in - 20000 out = 5000) and the test that
        // says "money cannot leave a wallet the shop does not have" went red. A row that invents an
        // arrival is exactly the quiet lie this book exists to prevent.
        //
        // So the refund row itself is the record of WHAT is owed (online_refund_paisa + method +
        // tag), and the wallet only ever sees the real movement: one 'out' line in
        // WriteOnlineRefund. Nothing is written to the wallet here, which is why an unpaid refund
        // cannot change any balance. The wallet is checked now only for the thing the owner asked
        // about - is this refund possible at all - and the answer is a PENDING line, not money:
        // "the book does not hold enough to pay this yet".
        if (plan.OnlinePaisa > 0)
        {
            var wallet = plan.WalletId ?? string.Empty;
            var balance = new OnlineLedgerService(_db, _audit, _log).BalancePaisa(connection, wallet);

            if (balance < plan.OnlinePaisa)
            {
                plan.Warnings.Add(
                    "Pending: " + wallet + " holds only " + Money.Format(balance) + ", so "
                    + Money.Format(plan.OnlinePaisa) + " cannot go back through it yet. The refund is "
                    + "recorded as owed and no money has moved; move money into " + wallet
                    + " (or settle it in cash) before paying this out.");
            }

            _audit.Record(connection, user, "Returns", "online_refund_pending", "sale_returns",
                returnId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                newValue: wallet + " " + Money.Format(plan.OnlinePaisa),
                details: code + ": owed through the wallet, not paid yet. The wallet is untouched until the payout.");
        }

        // The khata shrinks first (15.2.1). The bill rows themselves are never edited.
        if (plan.CreditPaisa > 0 && plan.Sale.CustomerId is int customerId)
        {
            var offsetOperationId = (operationId ?? code) + ":khata-offset";
            var offsetReason = "Operator confirmed the customer Khata offset on the return form.";
            var offsetNote = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim();
            _db.Execute(connection, @"
INSERT INTO customer_return_offsets(operation_id, return_id, return_code, sale_id, customer_id,
  amount_paisa, reason, note, user_id, user_name, created_at)
VALUES(@operationId, @returnId, @returnCode, @saleId, @customerId, @amount, @reason, @note, @userId, @userName, @at);",
                new
                {
                    operationId = offsetOperationId,
                    returnId,
                    returnCode = code,
                    saleId = plan.Sale.Id,
                    customerId,
                    amount = plan.CreditPaisa,
                    reason = offsetReason,
                    note = offsetNote,
                    userId = user.Id,
                    userName = user.Name,
                    at = stamp
                });
            _db.Execute(connection,
                "UPDATE customers SET balance_paisa = MAX(0, balance_paisa - @amount) WHERE id = @id;",
                new { amount = plan.CreditPaisa, id = customerId });

            _audit.Record(connection, user, "Returns", "khata_offset_operator_confirmed", "customer_return_offsets",
                offsetOperationId,
                oldValue: null,
                newValue: Money.Format(plan.CreditPaisa),
                details: $"{code} against {plan.Sale.Code}: operator confirmed {Money.Format(plan.CreditPaisa)} off customer #{customerId}'s Khata."
                    + (offsetNote is null ? string.Empty : " Note: " + offsetNote));
        }

        // D-57 points belong to the bill's buyer, never its prescription Doctor. New sale snapshots
        // reverse only the actual cash/wallet refund, cumulatively and at the sale-time rate; this
        // works even if Loyalty was switched off after the bill. Legacy bills keep their old rule.
        if (!CustomerLedgerService.TryReverseSaleAwardedPoints(_db, connection, _settings, plan.Sale.Id)
            && plan.Sale.CustomerId is int loyaltyCustomer && _settings.GetBool("loyalty.enabled", false))
        {
            CustomerLedgerService.ReversePoints(_db, connection, _settings, loyaltyCustomer,
                plan.RefundPaisa, _settings.GetInt("loyalty.rupeesPerPoint", 100));
        }

        var qList = quarantineCodes.Count == 0 ? "none" : string.Join(" ", quarantineCodes);
        var mode = input.Restock ? "restock" : "quarantine";

        _audit.Record(connection, user, "Returns", "return_create", "sale_returns", returnId.ToString(),
            newValue: $"{code} against {plan.Sale.Code}: refund {Money.Format(plan.RefundPaisa)} " +
                      $"({plan.RefundMethod}: cash {Money.Format(plan.CashPaisa)}, online {Money.Format(plan.OnlinePaisa)}, " +
                      $"khata {Money.Format(plan.CreditPaisa)}, goods {Money.Format(plan.GoodsPaisa)}), " +
                      $"{mode}, qcodes: {qList}");

        var saved = new ReturnResult
        {
            ReturnId = returnId,
            Code = code,
            RefundPaisa = plan.RefundPaisa,
            CashPaisa = plan.CashPaisa,
            OnlinePaisa = plan.OnlinePaisa,
            GoodsPaisa = plan.GoodsPaisa,
            RefundMethod = plan.RefundMethod,
            CreditReducedPaisa = plan.CreditPaisa,
            QuarantineCodes = quarantineCodes,
            Warnings = plan.Warnings
        };
        if (useIdentity && operationId is not null)
        {
            // Atomic with the business write: the committed result and its identity agree.
            _identity!.Complete(connection, operationId,
                System.Text.Json.JsonSerializer.Serialize(saved, Json.WriterOptions));
        }

        return ServiceResult<ReturnResult>.Success(saved, plan.Warnings.ToArray());
    }

    private void Restock(SqliteConnection connection, PlannedLine line, string code, User user, string stamp,
        int returnRowId)
    {
        var allocation = line.RestockAllocation;
        int? movementBatchId = line.Item.BatchId;
        StockPolicy.RequireProductActive(_db, connection, line.Item.ProductId);
        var requestedBatchId = allocation?.BatchId ?? line.Item.BatchId;
        if (requestedBatchId is int selectedBatchId)
            StockPolicy.RequireBatchActive(_db, connection, line.Item.ProductId, selectedBatchId);
        if (allocation is not null)
        {
            movementBatchId = allocation.BatchId;
            _locations.CaptureIncoming(connection, allocation);
            var changed = _db.Execute(connection,
                "UPDATE batches SET qty_base = qty_base + @qty WHERE id = @id AND active = 1;",
                new { qty = line.QtyBase, id = allocation.BatchId });
            if (changed != 1)
                throw new ValidationException("The return batch changed before restocking; nothing was committed.");
            _locations.WriteIncomingLocation(connection, allocation);
        }
        else if (line.Item.BatchId is int batchId)
        {
            var changed = _db.Execute(connection,
                "UPDATE batches SET qty_base = qty_base + @qty WHERE id = @id AND active = 1;",
                new { qty = line.QtyBase, id = batchId });
            if (changed != 1)
                throw new ValidationException("The return batch changed before restocking; nothing was committed.");
        }
        else
        {
            // An old bill may have no batch (sold before batches were tracked). The stock still has
            // to come back somewhere, so it goes to the newest open batch of that product if one
            // exists; otherwise the movement alone records the truth and the count stays honest.
            var fallback = _db.QuerySingle<int?>(connection, @"
SELECT id FROM batches WHERE product_id = @productId AND active = 1
ORDER BY (expiry_date IS NULL OR expiry_date = '') ASC, expiry_date DESC, id DESC LIMIT 1;",
                new { productId = line.Item.ProductId });

            if (fallback is int fallbackId)
            {
                movementBatchId = fallbackId;
                var changed = _db.Execute(connection,
                    "UPDATE batches SET qty_base = qty_base + @qty WHERE id = @id AND active = 1;",
                    new { qty = line.QtyBase, id = fallbackId });
                if (changed != 1)
                    throw new ValidationException("The return batch changed before restocking; nothing was committed.");
            }
        }

        _db.Execute(connection, @"
INSERT INTO stock_movements(product_id, batch_id, type, qty_base, ref_type, ref_id, ref_code, note, user_id, created_at)
VALUES(@productId, @batchId, 'return_in', @qty, 'sale_return', @returnOf, @code, @note, @userId, @at);",
            new
            {
                productId = line.Item.ProductId,
                batchId = movementBatchId,
                qty = line.QtyBase,
                returnOf = line.Item.SaleItemId,
                code,
                note = $"Return {code}",
                userId = user.Id,
                at = stamp
            });
        if (allocation is not null)
            _locations.Record(connection, allocation, user, returnRowId, returnRowId, code, stamp);
    }

    // ----------------------------------------------------------------- planning

    /// <summary>
    /// The single calculation used by both the preview and the save, so the refund on the screen is
    /// the refund in the database.
    /// </summary>
    private ReturnPlan Plan(SqliteConnection connection, ReturnInput input, User user)
    {
        // Quote and SaveCore both pass through here. Keep the grant check at this shared boundary
        // so a caller cannot bypass it by using the quote or the transactional write directly.
        RequireSplitPermission(user, input);
        var sale = LoadSale(connection, input.SaleId);
        SaleExceptionService.RequireSaleNotDisputed(_db, connection, input.SaleId);
        var warnings = new List<string>();

        if (!string.Equals(sale.Status, "paid", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(sale.Status, "partial", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(sale.Status, "credit", StringComparison.OrdinalIgnoreCase))
        {
            throw new ValidationException("This bill cannot be returned against (it is void or still held).");
        }

        var maxDays = _settings.GetInt("returns.maxDays", 0);
        if (maxDays > 0 && DateTime.TryParse(sale.Date, out var soldOn)
            && (TimeSource.Now - soldOn).TotalDays > maxDays)
        {
            throw new ValidationException(
                $"This bill is {Math.Floor((TimeSource.Now - soldOn).TotalDays):0} days old; " +
                $"returns are allowed for {maxDays} days.");
        }

        var items = ReadItemRows(connection, sale);
        var byId = items.ToDictionary(item => item.SaleItemId);

        var lines = new List<PlannedLine>();
        var seen = new HashSet<int>();

        foreach (var wanted in input.Lines ?? new List<ReturnLineInput>())
        {
            if (wanted.QtyBase <= 0)
            {
                continue;
            }

            if (!byId.TryGetValue(wanted.SaleItemId, out var item))
            {
                throw new ValidationException("An item in this return is not on this bill at all.");
            }

            if (!seen.Add(item.SaleItemId))
            {
                throw new ValidationException($"{item.Name} is listed twice in the same return.");
            }

            if (wanted.QtyBase > item.RemainingBase + 0.0005)
            {
                throw new ValidationException(
                    $"{item.Name}: this bill had {Qty.Format(item.QtyEntered)} {Packs.Display(item.UnitSold)}, " +
                    $"{Qty.Format(item.AlreadyReturnedBase)} already returned - " +
                    $"now only {Qty.Format(item.RemainingUnits)} {Packs.Display(item.UnitSold)} can be returned.");
            }

            var wholeRemainder = Math.Abs(wanted.QtyBase - item.RemainingBase) < 0.0005;

            if (!wholeRemainder && UnitPolicy.RequiresWhole(_db, connection, item.BaseUnit) && !Qty.IsWhole(wanted.QtyBase))
            {
                throw new ValidationException(
                    item.Name + ": a return uses whole " + (item.BaseUnit ?? "unit") + " units; strength is not a stock division.");
            }

            var refund = wholeRemainder
                ? item.RemainingPaisa
                : Calc.Round((double)item.RemainingPaisa * wanted.QtyBase / Math.Max(item.RemainingBase, 0.000001));

            refund = Math.Clamp(refund, 0L, item.RemainingPaisa);

            lines.Add(new PlannedLine
            {
                Item = item,
                QtyBase = wholeRemainder ? item.RemainingBase : wanted.QtyBase,
                QtyEntered = wholeRemainder
                    ? item.RemainingUnits
                    : item.QtyBase <= 0 ? 0 : item.QtyEntered * wanted.QtyBase / item.QtyBase,
                RefundPaisa = refund,
                BinId = wanted.BinId
            });
        }

        if (lines.Count == 0)
        {
            throw new ValidationException("Choose at least one item and a quantity to return.");
        }

        if (sale.ExtraDiscountPaisa > 0)
            warnings.Add($"This bill had Extra Discount {Money.Format(sale.ExtraDiscountPaisa)}. Original item values are used first, then capped by the bill value still refundable. Later items can receive less; the original product prices are unchanged.");
        var requestedRefundTotal = lines.Sum(line => line.RefundPaisa);

        // Two caps protect the same original bill. Line allocations stop repeated products/split
        // lines being returned twice; the bill cap also counts any actual PR money that exceeded a
        // matched line's capacity. The original bill and PR payment remain immutable throughout.
        var remainingLineValue = Math.Max(0, items.Sum(item => item.RemainingPaisa));
        var remainingBillValue = Math.Max(0,
            sale.TotalPaisa - sale.NormalRefundedPaisa - sale.ProvisionalRefundedPaisa);
        var remainingValue = Math.Min(remainingLineValue, remainingBillValue);

        if (requestedRefundTotal > remainingValue)
        {
            var excess = requestedRefundTotal - remainingValue;

            // A previous over-refund has already consumed value that these quantities would normally
            // carry. Keep the quantities requested, reduce refund shares from the last line backwards,
            // and make the consequence explicit instead of paying the same bill value again.
            for (var index = lines.Count - 1; index >= 0 && excess > 0; index--)
            {
                var reduction = Math.Min(excess, lines[index].RefundPaisa);
                lines[index].RefundPaisa -= reduction;
                excess -= reduction;
            }

            warnings.Add(
                (sale.ExtraDiscountPaisa > 0
                    ? "Extra Discount and earlier refunds limit this bill. This return is capped at "
                    : "Earlier no-bill refunds already used this bill's value. This return is capped at ") +
                $"{Money.Format(remainingValue)} instead of {Money.Format(requestedRefundTotal)}.");
        }

        var refundTotal = lines.Sum(line => line.RefundPaisa);

        // For a customer's bill, the shared chronological replay says how much of THAT bill is still
        // owed after recoveries and its own earlier returns. The rest is collected money available
        // for cash back:
        //
        //   remaining value - remaining khata
        //     = original paid + recoveries allocated to this bill - earlier cash refunds.
        //
        // A later collection therefore moves value from khata to cash; it never increases the total.
        long creditAvailable;
        long creditCap;
        long cashCap;

        if (sale.CustomerId is int customerId)
        {
            var settlement = CustomerSettlementLedger.Read(_db, connection, customerId);
            var bill = settlement.Bill(sale.Id) ?? throw new ValidationException(
                "This bill's khata history could not be found, so the refund was not calculated.");

            creditAvailable = Math.Min(remainingValue, Math.Max(0, bill.CreditRemainingPaisa));
            // The customer ledger is not changed by a return unless the operator checks the explicit
            // confirmation on the return screen. The unconfirmed credit remains owed and is never
            // silently converted into cash or a wallet payout.
            creditCap = input.ConfirmCustomerKhataOffset ? creditAvailable : 0;
            cashCap = remainingValue - creditAvailable;
        }
        else
        {
            // A walk-in has no khata to reduce. Any uncollected part of such a historical bill is
            // not cash and can never be handed back.
            creditAvailable = 0;
            creditCap = 0;
            cashCap = Math.Min(remainingValue, Math.Max(0, sale.PaidPaisa - sale.CashRefundedPaisa));
        }

        // The owner, point 7 (2026-12-06): the counter chooses HOW the money goes back at the moment
        // it is handed over. The legacy direct routes stay byte-for-byte compatible; an explicit C3
        // split is validated separately and never falls back to cash for an unknown route.
        var method = NormaliseRefundMethod(input.RefundMethod);
        long credit;
        long cash;
        long online;
        long goods = 0;
        string? wallet = null;

        if (IsExplicitSplit(input))
        {
            if (!IsSplitRoute(input.RefundMethod))
                throw new ValidationException("An explicit C3 return payment plan must use the split method.");
            if (!string.IsNullOrWhiteSpace(input.RefundTag))
                throw new ValidationException(
                    "A split return must put the wallet on its online part, not on RefundTag.");

            var canonical = new PaymentPlan
            {
                Route = PaymentRoutes.Split,
                TotalPaisa = refundTotal,
                Parts = input.PaymentParts ?? new List<PaymentPart>()
            };
            // Keep the wallet explicit without inventing a closed catalog: the existing online
            // ledger accepts new names, and an unpaid refund may precede its first ledger row.
            // The one-wallet rule is validated here; balance and payout are checked separately.
            var validation = ReturnPaymentPlanValidator.Validate(canonical);
            if (!validation.IsValid || !validation.CanPost)
                throw new ValidationException(string.Join(Environment.NewLine, validation.Errors));
            if (!user.IsOwner && validation.CreditPaisa > 0)
                throw new ValidationException(CreditOwnerOnlyMessage);

            cash = validation.CashPaisa;
            online = validation.OnlinePaisa;
            credit = validation.CreditPaisa;
            goods = validation.GoodsPaisa;
            wallet = validation.WalletId?.Trim().ToLowerInvariant();
            method = PaymentRoutes.Split;

            // A return can reduce only value that was actually collected, and can reduce khata only
            // after the operator's explicit confirmation. Goods is a separate split part; it never
            // becomes a hidden cash or Advance remainder.
            if (cash + online > cashCap)
                throw new ValidationException(
                    $"Cash and online parts total {Money.Format(cash + online)}, but only "
                    + $"{Money.Format(cashCap)} of this bill was collected and not yet refunded. "
                    + "Reduce a money part or use an explicit goods part; no cash remainder is invented.");

            if (credit > 0 && sale.CustomerId is not int)
                throw new ValidationException(
                    "This return has a Credit part, but the bill has no customer khata. "
                    + "Choose cash, online, or goods instead.");
            if (credit > 0 && !input.ConfirmCustomerKhataOffset)
                throw new ValidationException(
                    "This return has a Credit part. Check the Khata confirmation box to authorize "
                    + "reducing the customer's outstanding Khata.");
            if (credit > creditAvailable)
                throw new ValidationException(
                    $"The Credit part {Money.Format(credit)} exceeds this bill's outstanding khata "
                    + $"{Money.Format(creditAvailable)}. Reduce the Credit part or choose another part.");
        }
        else
        {
            if ((input.PaymentParts?.Count ?? 0) > 0)
                throw new ValidationException(
                    "A direct return must not contain split parts; choose split instead.");

            credit = Math.Min(creditCap, refundTotal);
            var moneyBack = refundTotal - credit;

            if (method == "product")
            {
                moneyBack = 0;
            }

            cash = method == "cash" ? moneyBack : 0;
            online = method == "online" ? moneyBack : 0;

            if (method != "product" && moneyBack > cashCap)
            {
                if (!input.ConfirmCustomerKhataOffset && creditAvailable > 0)
                {
                    var neededOffset = Math.Min(creditAvailable, moneyBack - cashCap);
                    throw new ValidationException(
                        $"This return would reduce the customer's outstanding Khata by {Money.Format(neededOffset)}. "
                        + "Check the Khata confirmation box to authorize that offset, or reduce the returned quantity "
                        + "to the value already collected on this bill.");
                }

                throw new ValidationException(
                    $"Only {Money.Format(cashCap)} of this bill was collected and not yet refunded, "
                    + $"so {Money.Format(moneyBack)} cannot be paid back. Choose product exchange if no money is moving.");
            }

            if (online > 0 && string.IsNullOrWhiteSpace(input.RefundTag))
            {
                throw new ValidationException(
                    "Choose which wallet the money is going back through (Easypaisa, JazzCash, a bank) - "
                    + "an online refund without a wallet is money nobody can find again.");
            }

            // Preserve the legacy row's refund_tag even on a direct cash/product row when an old
            // caller supplied one. Only the new split path derives it from the online part.
            wallet = input.RefundTag?.Trim().ToLowerInvariant();
        }

        // The split tick is not a Credit/Advance grant. This guard covers both an automatically
        // filled Credit remainder and an explicitly confirmed direct khata offset. The current
        // role was resolved by RequirePostingReader, never trusted from the caller's stale object.
        if (!user.IsOwner && credit > 0)
            throw new ValidationException(CreditOwnerOnlyMessage);

        // A goods-exchange refund is zero money ON PURPOSE, so the "your refund is zero" sentences
        // must not fire for it - they would tell the customer he got nothing while he walks out with
        // new goods.
        if (refundTotal == 0 && method != "product")
        {
            warnings.Add(remainingValue == 0 && sale.ProvisionalRefundedPaisa > 0
                ? "No refundable bill value remains after the linked no-bill refund; the goods can still be returned with a zero refund."
                : sale.ExtraDiscountPaisa > 0 && remainingValue == 0
                    ? "No refundable bill value remains after Extra Discount and earlier returns; these goods can still be returned with a zero refund."
                    : "The refund for these items is zero - they were free or fully discounted.");
        }

        return new ReturnPlan
        {
            Sale = sale,
            Lines = lines,
            RefundPaisa = refundTotal,
            CashPaisa = cash,
            OnlinePaisa = online,
            GoodsPaisa = goods,
            WalletId = wallet,
            RefundMethod = method,
            CreditPaisa = credit,
            RefundablePaisa = cashCap + creditCap,
            Warnings = warnings
        };
    }

    /// <summary>Pending online refunds, with any partial/duplicate/mismatched payout surfaced for review.</summary>
    public ServiceResult<List<PendingOnlineRefund>> PendingOnlineRefunds(User? user)
    {
        try
        {
            return _db.Read(connection =>
            {
                RequirePostingReader(connection, user);

                // A return has one permanent code but one sale_returns row per item. Group the
                // rows before showing or paying a wallet refund; otherwise a two-line return looks
                // like two refunds and a payout can leave only one line's share unpaid.
                var pending = ReadReturnGroups(connection)
                    .Where(group => group.OnlinePaisa > 0 || group.Payouts.Count > 0)
                    .Select(group => new PendingOnlineRefund
                    {
                        ReturnId = group.AnchorId,
                        ReturnCode = group.Code,
                        SaleCode = group.SaleCode,
                        Date = group.Date,
                        WalletTag = group.WalletTag,
                        AmountPaisa = group.OnlinePaisa,
                        UnsettledPaisa = Math.Max(0, group.OnlinePaisa - group.PaidPaisa),
                        OnlineLineCount = group.Payouts.Count,
                        HasWalletMismatch = group.HasWalletMismatch,
                        HasAmountMismatch = group.HasAmountMismatch,
                        AgeDays = group.AgeDays
                    })
                    .Where(row => row.UnsettledPaisa > 0 || row.HasWalletMismatch || row.HasAmountMismatch)
                    .OrderBy(row => row.Date, StringComparer.Ordinal)
                    .ThenBy(row => row.ReturnId)
                    .Take(500)
                    .ToList();
                return ServiceResult<List<PendingOnlineRefund>>.Success(pending);
            });
        }
        catch (ValidationException exception) { return ServiceResult<List<PendingOnlineRefund>>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("Pending online refunds could not be read.", exception);
            return ServiceResult<List<PendingOnlineRefund>>.Fail("Pending online refunds could not be confirmed. Refresh before recording a wallet payout.");
        }
    }

    /// <summary>
    /// The owner's rule for an online refund (point 7, 2026-12-06): **the money is not "refunded"
    /// until it has really left the wallet.** The return is created first as owed; this method writes
    /// one aggregate outflow for the whole return code, only after the owner confirms it left.
    /// </summary>
    public ServiceResult<ReturnResult> WriteOnlineRefund(int returnId, User? user, string? operationId = null)
    {
        try
        {
            return _db.Tx(connection =>
            {
                var reader = RequirePostingReader(connection, user);
                var group = ReadReturnGroups(connection, returnId).SingleOrDefault();
                if (group is null)
                {
                    return ServiceResult<ReturnResult>.Fail(
                        "That refund line is not in this shop's database. Nothing was written.");
                }

                var methods = group.Methods;
                if (methods.Count != 1
                    || (methods[0] != "online" && methods[0] != "split")
                    || group.OnlinePaisa <= 0)
                {
                    return ServiceResult<ReturnResult>.Fail(
                        "This refund has no online part, so there is nothing to send through a wallet. Nothing was written.");
                }
                if (methods[0] == "split" && !_permissions.Can(reader, Modules.ReturnsSplit))
                {
                    return ServiceResult<ReturnResult>.Fail(SplitPermissionMessage);
                }

                // Any existing outflow blocks another one, including an outflow linked to another
                // item row of the same return code. This is the idempotency guard for the whole return.
                if (group.Payouts.Count > 0)
                {
                    return ServiceResult<ReturnResult>.Fail(
                        "This refund's money has already left the wallet (line " + group.Payouts.Min(payout => payout.Id)
                        + "). Nothing was written a second time.");
                }

                if (group.HasWalletMismatch || group.HasAmountMismatch)
                {
                    return ServiceResult<ReturnResult>.Fail(
                        "The return rows or wallet records do not agree, so the payout cannot be written safely. Nothing was written.");
                }

                var chosen = group.WalletTag;
                if (string.IsNullOrWhiteSpace(chosen))
                {
                    return ServiceResult<ReturnResult>.Fail(
                        "This refund has no wallet recorded, so the payout cannot be written. Nothing was written.");
                }

                var anchorId = group.AnchorId;
                var written = new OnlineLedgerService(_db, _audit, _log).Write(connection, reader,
                    new OnlineLedgerService.Line
                    {
                        Tag = chosen,
                        Direction = "out",
                        AmountPaisa = group.OnlinePaisa,
                        Cause = "refund",
                        ReturnId = anchorId,
                        SaleId = group.SaleId,
                        ShiftId = CashShiftGuard.CurrentOpenShiftId(_db, connection),
                        Date = Clock.Now(),
                        Note = "Refund " + group.Code
                    }, operationId);

                if (!written.Ok)
                {
                    return ServiceResult<ReturnResult>.Fail(written.Error
                        ?? "The refund could not be written to the online book. Nothing was written.");
                }

                // Clear every item row of this return, not just the anchor row. The wallet has one
                // aggregate outflow, so no line may remain falsely pending afterwards.
                var cleared = string.IsNullOrWhiteSpace(group.Code)
                    ? _db.Execute(connection,
                        "UPDATE sale_returns SET unsettled_paisa = 0 WHERE id = @id;", new { id = anchorId })
                    : _db.Execute(connection,
                        "UPDATE sale_returns SET unsettled_paisa = 0 WHERE upper(code) = upper(@code);",
                        new { code = group.Code });
                if (cleared != group.Rows.Count)
                    throw new ValidationException("The wallet payout was not linked to every return row. Nothing was committed.");

                _audit.Record(connection, reader, "Returns", "refund_paid_online", "sale_returns",
                    anchorId.ToString(CultureInfo.InvariantCulture),
                    newValue: chosen + " " + Money.Format(group.OnlinePaisa),
                    details: group.Code + ": the money left the wallet " + chosen + ".");

                return ServiceResult<ReturnResult>.Success(new ReturnResult
                {
                    ReturnId = anchorId,
                    Code = group.Code,
                    RefundPaisa = group.RefundPaisa,
                    CashPaisa = group.CashPaisa,
                    CreditReducedPaisa = group.CreditPaisa,
                    OnlinePaisa = group.OnlinePaisa,
                    GoodsPaisa = group.GoodsPaisa,
                    RefundMethod = methods[0]
                });
            });
        }
        catch (ValidationException exception)
        {
            return ServiceResult<ReturnResult>.Fail(exception.Message);
        }
        catch (Exception exception)
        {
            _log.Error("The online refund could not be paid out.", exception);
            return ServiceResult<ReturnResult>.Fail(
                "The online refund could not be paid out. Nothing was written; check the wallet and try again.");
        }
    }

    /// <summary>Reads all item rows and wallet outflows, then joins them by permanent return code.</summary>
    private List<ReturnGroup> ReadReturnGroups(SqliteConnection connection, int? anchorId = null)
    {
        List<ReturnRow> rows;
        if (anchorId is int id)
        {
            var anchorRows = ReadReturnRows(connection, id, null, allRows: false);
            var anchor = anchorRows.SingleOrDefault();
            if (anchor is null) return new List<ReturnGroup>();
            rows = string.IsNullOrWhiteSpace(anchor.Code)
                ? anchorRows
                : ReadReturnRows(connection, null, anchor.Code, allRows: false);
        }
        else
        {
            rows = ReadReturnRows(connection, null, null, allRows: true);
        }

        var payouts = _db.Query<ReturnPayout>(connection, @"
SELECT o.id AS Id, o.return_id AS ReturnId, IFNULL(o.tag, '') AS Tag,
       IFNULL(o.amount_paisa, 0) AS AmountPaisa
FROM online_entries o
WHERE o.direction = 'out' AND o.return_id IS NOT NULL
ORDER BY o.id;");

        return rows.GroupBy(ReturnGroupKey)
            .Select(group =>
            {
                var groupRows = group.ToList();
                var ids = groupRows.Select(row => row.Id).ToHashSet();
                return new ReturnGroup(groupRows,
                    payouts.Where(payout => ids.Contains(payout.ReturnId)).ToList());
            })
            .ToList();
    }

    private List<ReturnRow> ReadReturnRows(SqliteConnection connection, int? anchorId,
        string? anchorCode, bool allRows)
    {
        var sql = @"
SELECT r.id AS Id, IFNULL(r.code, '') AS Code, r.sale_id AS SaleId,
       IFNULL(s.code, '') AS SaleCode, IFNULL(r.date, '') AS Date,
       IFNULL(r.refund_paisa, 0) AS RefundPaisa,
       IFNULL(r.cash_refund_paisa, 0) AS CashPaisa,
       IFNULL(r.credit_reduced_paisa, 0) AS CreditPaisa,
       IFNULL(r.online_refund_paisa, 0) AS OnlinePaisa,
       IFNULL(r.product_refund_paisa, 0) AS GoodsPaisa,
       IFNULL(r.refund_method, '') AS Method, IFNULL(r.refund_tag, '') AS WalletTag,
       CAST(MAX(0, COALESCE(julianday(date('now','localtime')) - julianday(r.date), 0)) AS INTEGER) AS AgeDays
FROM sale_returns r
JOIN sales s ON s.id = r.sale_id";
        if (allRows)
            sql += " ORDER BY r.id;";
        else if (string.IsNullOrWhiteSpace(anchorCode))
            sql += " WHERE r.id = @anchorId ORDER BY r.id;";
        else
            sql += " WHERE upper(r.code) = upper(@anchorCode) ORDER BY r.id;";

        return _db.Query<ReturnRow>(connection, sql, new { anchorId, anchorCode });
    }

    private static string ReturnGroupKey(ReturnRow row) =>
        string.IsNullOrWhiteSpace(row.Code)
            ? "id:" + row.Id.ToString(CultureInfo.InvariantCulture)
            : "code:" + row.Code.Trim().ToUpperInvariant();

    private static List<string> NormalizedWallets(IEnumerable<string> values) =>
        values.Select(value => (value ?? string.Empty).Trim().ToLowerInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private sealed class ReturnRow
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public int SaleId { get; set; }
        public string SaleCode { get; set; } = string.Empty;
        public string Date { get; set; } = string.Empty;
        public long RefundPaisa { get; set; }
        public long CashPaisa { get; set; }
        public long CreditPaisa { get; set; }
        public long OnlinePaisa { get; set; }
        public long GoodsPaisa { get; set; }
        public string Method { get; set; } = string.Empty;
        public string WalletTag { get; set; } = string.Empty;
        public int AgeDays { get; set; }
    }

    private sealed class ReturnPayout
    {
        public int Id { get; set; }
        public int ReturnId { get; set; }
        public string Tag { get; set; } = string.Empty;
        public long AmountPaisa { get; set; }
    }

    private sealed class ReturnGroup
    {
        public ReturnGroup(List<ReturnRow> rows, List<ReturnPayout> payouts)
        {
            Rows = rows;
            Payouts = payouts;
        }

        public List<ReturnRow> Rows { get; }
        public List<ReturnPayout> Payouts { get; }
        public int AnchorId => Rows.Min(row => row.Id);
        public string Code => Rows[0].Code;
        public int SaleId => Rows[0].SaleId;
        public string SaleCode => Rows[0].SaleCode;
        public string Date => Rows.OrderBy(row => row.Id).First().Date;
        public int AgeDays => Rows.OrderBy(row => row.Id).First().AgeDays;
        public long RefundPaisa => Rows.Sum(row => row.RefundPaisa);
        public long CashPaisa => Rows.Sum(row => row.CashPaisa);
        public long CreditPaisa => Rows.Sum(row => row.CreditPaisa);
        public long OnlinePaisa => Rows.Sum(row => row.OnlinePaisa);
        public long GoodsPaisa => Rows.Sum(row => row.GoodsPaisa);
        public long PaidPaisa => Payouts.Sum(row => row.AmountPaisa);
        public IReadOnlyList<string> Methods => Rows
            .Select(row => row.Method.Trim().ToLowerInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToList();
        public IReadOnlyList<int> SaleIds => Rows.Select(row => row.SaleId).Distinct().ToList();
        public string WalletTag => NormalizedWallets(Rows.Select(row => row.WalletTag))
            .FirstOrDefault(tag => tag.Length > 0) ?? string.Empty;

        public bool HasWalletMismatch
        {
            get
            {
                var recorded = NormalizedWallets(Rows.Select(row => row.WalletTag));
                var paid = NormalizedWallets(Payouts.Select(row => row.Tag));
                return recorded.Count > 1 || paid.Count > 1
                    || (Payouts.Count > 0 && (paid.Count != recorded.Count || recorded.Count == 0))
                    || (Payouts.Count > 0 && recorded.Count == 1 && paid.Count == 1
                        && recorded[0] != paid[0]);
            }
        }

        public bool HasAmountMismatch =>
            (Payouts.Count > 0 && PaidPaisa != OnlinePaisa)
            || Methods.Count != 1 || SaleIds.Count != 1;
    }

    // -------------------------------------------------------------------- reads

    private SaleRow LoadSale(SqliteConnection connection, int saleId)
    {
        var sale = _db.QuerySingle<SaleRow>(connection, @"
SELECT s.id, s.code, s.date, s.customer_id AS customerId,
       s.paid_paisa AS paidPaisa, s.total_paisa AS totalPaisa, s.extra_discount_paisa, s.status,
       COALESCE((SELECT SUM(r.cash_refund_paisa) FROM sale_returns r WHERE r.sale_id = s.id), 0) AS cashRefundedPaisa,
       COALESCE((SELECT SUM(r.refund_paisa) FROM sale_returns r WHERE r.sale_id = s.id), 0) AS normalRefundedPaisa,
       COALESCE((SELECT SUM(pr.refund_paisa) FROM provisional_returns pr
                 WHERE pr.linked_sale_id = s.id AND pr.status = 'linked'), 0) AS provisionalRefundedPaisa
FROM sales s WHERE s.id = @id;", new { id = saleId });

        if (sale is null)
        {
            throw new ValidationException("That bill was not found.");
        }

        return sale;
    }

    private List<ItemRow> ReadItemRows(SqliteConnection connection, SaleRow sale)
    {
        // Cypress and older links had no line allocations. Do not guess them during a migration and
        // do not let the Returns screen bless another return before the owner repairs the old link.
        var unreconciled = _db.QuerySingle<string>(connection, @"
SELECT code FROM provisional_returns
WHERE linked_sale_id = @id AND status = 'linked' AND linked_expected_paisa IS NULL
ORDER BY id LIMIT 1;", new { id = sale.Id });

        if (!string.IsNullOrWhiteSpace(unreconciled))
        {
            throw new ValidationException(
                unreconciled + " was linked before sale-line reconciliation existed. Open No bill (PR), " +
                "select it, and attach the same bill again before making another return against this bill.");
        }

        var returned = _db.Query<ReturnedRow>(connection, @"
SELECT sale_item_id AS saleItemId, CAST(SUM(qty_base) AS REAL) AS qty, SUM(refund_paisa) AS refund
FROM sale_returns WHERE sale_id = @id GROUP BY sale_item_id;", new { id = sale.Id })
            .ToDictionary(row => row.SaleItemId);

        var provisionallyReturned = _db.Query<ReturnedRow>(connection, @"
SELECT a.sale_item_id AS saleItemId, CAST(SUM(a.qty_base) AS REAL) AS qty, SUM(a.refund_paisa) AS refund
FROM provisional_return_allocations a
JOIN provisional_items i ON i.id = a.provisional_item_id
JOIN provisional_returns pr ON pr.id = i.provisional_id
JOIN sale_items si ON si.id = a.sale_item_id
WHERE si.sale_id = @id AND pr.status = 'linked'
GROUP BY a.sale_item_id;", new { id = sale.Id })
            .ToDictionary(row => row.SaleItemId);

        var items = _db.Query<ItemRow>(connection, @"
SELECT si.id AS saleItemId, si.product_id AS productId, si.batch_id AS batchId, si.name_snapshot AS name,
       si.qty_base AS qtyBase, si.qty_entered AS qtyEntered, si.unit_sold AS unitSold,
       si.line_total_paisa AS lineTotalPaisa, si.bin_id AS BinId, p.base_unit AS baseUnit
FROM sale_items si LEFT JOIN products p ON p.id = si.product_id WHERE si.sale_id = @id ORDER BY si.id;", new { id = sale.Id });

        foreach (var item in items)
        {
            var normalQty = returned.TryGetValue(item.SaleItemId, out var normal) ? normal.Qty : 0;
            var normalRefund = normal?.Refund ?? 0;
            var provisionalQty = provisionallyReturned.TryGetValue(item.SaleItemId, out var provisional)
                ? provisional.Qty
                : 0;

            item.AlreadyReturnedBase = normalQty + provisionalQty;
            item.AlreadyRefundedPaisa = normalRefund + (provisional?.Refund ?? 0);
        }

        return items;
    }

    // -------------------------------------------------------------------- types

    private sealed class SaleRow
    {
        public int Id { get; set; }

        public string Code { get; set; } = string.Empty;

        public string? Date { get; set; }

        public int? CustomerId { get; set; }

        public long PaidPaisa { get; set; }

        public long TotalPaisa { get; set; }
        public long ExtraDiscountPaisa { get; set; }

        public string? Status { get; set; }

        public long CashRefundedPaisa { get; set; }

        public long NormalRefundedPaisa { get; set; }

        public long ProvisionalRefundedPaisa { get; set; }
    }

    private sealed class ItemRow : ReturnLineOption
    {
        public int? BatchId { get; set; }

        public string? BaseUnit { get; set; }
    }

    private sealed class ReturnedRow
    {
        public int SaleItemId { get; set; }

        public double Qty { get; set; }

        public long Refund { get; set; }
    }

    private sealed class PlannedLine
    {
        public ItemRow Item { get; init; } = new();

        public double QtyBase { get; init; }

        public double QtyEntered { get; init; }

        public long RefundPaisa { get; set; }

        public int? BinId { get; set; }

        public LocationAllocation? RestockAllocation { get; set; }
    }

    /// <summary>
    /// The legacy direct refund method, read forgivingly: a blank or unknown word is cash because
    /// old callers relied on that behaviour. The new split word is canonical too; an unknown C3
    /// plan or part is rejected by Plan instead of being silently converted to cash.
    /// </summary>
    private static string NormaliseRefundMethod(string? method) =>
        (method ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "online" => "online",
            "product" => "product",
            PaymentRoutes.Split => PaymentRoutes.Split,
            _ => "cash"
        };

    private static bool IsSplitRoute(string? method) =>
        string.Equals(method?.Trim(), PaymentRoutes.Split, StringComparison.OrdinalIgnoreCase);

    private static bool IsExplicitSplit(ReturnInput input) =>
        input.PaymentPlanIsExplicit || IsSplitRoute(input.RefundMethod);

    private sealed class ReturnPlan
    {
        public SaleRow Sale { get; init; } = new();

        public List<PlannedLine> Lines { get; init; } = new();

        public long RefundPaisa { get; init; }

        public long CashPaisa { get; init; }

        /// <summary>Part of the refund that went back through a wallet (Part 4).</summary>
        public long OnlinePaisa { get; init; }

        /// <summary>Value settled as goods in an explicit C3 split.</summary>
        public long GoodsPaisa { get; init; }

        /// <summary>The single wallet used by an online direct or split return.</summary>
        public string? WalletId { get; init; }

        /// <summary>cash | online | product | split - what the counter chose, and what the rows record.</summary>
        public string RefundMethod { get; init; } = "cash";

        public long CreditPaisa { get; init; }

        public long RefundablePaisa { get; init; }

        public List<string> Warnings { get; init; } = new();
    }
}
