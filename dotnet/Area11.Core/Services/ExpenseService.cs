using System.Globalization;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;

namespace Area11.Core.Services;

/// <summary>
/// Expenses and owner drawings (F-32, Spec 9.1 and 14.4). This is the last hole in the drawer:
/// before it existed, paying the tea boy out of the till made the shift look **short**.
///
/// The three rules that keep the books honest:
///   • **an expense is not a purchase.** No stock arrives and no supplier's account moves; only
///     cash leaves the drawer. Recording rent must never raise a payable.
///   • **a cash drawing leaves the drawer; a goods drawing leaves the shelf.** Goods are valued at
///     *purchase cost* - the money the shop actually spent - never at the selling price, because the
///     owner must not book a profit on medicine he took home.
///   • **nothing is edited or deleted.** A wrong entry is corrected by a second entry that says so;
///     the audit log keeps both (the same rule as write-off and stock-take).
///
/// The shift/galla report uses each cash row's shift provenance: a linked entry lowers that drawer,
/// while an entry made without an active drawer stays recorded but is excluded from every count.
/// </summary>
public sealed class ExpenseService
{
    public const string KindExpense = "expense";
    public const string KindDrawingCash = "drawing_cash";
    public const string KindDrawingGoods = "drawing_goods";

    private const string NoActiveShiftWarning =
        "No shift is open and ready. This cash transaction was saved outside the drawer and will not be included in a drawer count.";

    /// <summary>The shop's usual costs; "other" is always there so nothing is ever refused for a missing word.</summary>
    public static readonly string[] Categories = ExpenseCategories.All;

    public static readonly string[] Types = { "cash", "goods" };

    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly SettingsService _settings;
    private readonly PermissionService _permissions;
    private readonly LogService _log;

    private readonly OperationIdentityService? _identity;

    public ExpenseService(Database db, AuditService audit, SettingsService settings,
        PermissionService permissions, LogService log, OperationIdentityService? identity = null)
    {
        _db = db;
        _audit = audit;
        _settings = settings;
        _permissions = permissions;
        _log = log;
        _identity = identity;
    }

    public static string CategoryLabel(string? category) => ExpenseCategoryService.Label(category);

    // ------------------------------------------------------------------ expenses

    /// <summary>Records money the shop spent. Cash / shifts permission: it is the drawer's money.</summary>
    public ServiceResult<ExpenseResult> AddExpense(User? user, ExpenseInput input, string? operationId = null)
    {
        var outcome = new TransactionOutcome();
        if (!_permissions.Can(user, Modules.Cash))
        {
            return new ServiceResult<ExpenseResult> { Error = "You do not have permission to record an expense.", NoCommitConfirmed = true };
        }

        if (input is null)
        {
            return new ServiceResult<ExpenseResult> { Error = "Nothing to save.", NoCommitConfirmed = true };
        }
        if (TenderPolicy.IsCard(input.PaidMethod))
        {
            return new ServiceResult<ExpenseResult>
            {
                Error = TenderPolicy.CardRemovedMessage,
                NoCommitConfirmed = true
            };
        }

        var title = (input.Title ?? string.Empty).Trim();
        if (title.Length < 3)
        {
            return new ServiceResult<ExpenseResult> { Error = "Write what the money was spent on (at least three letters).", NoCommitConfirmed = true };
        }

        if (input.AmountPaisa <= 0)
        {
            return new ServiceResult<ExpenseResult> { Error = "The amount must be more than zero.", NoCommitConfirmed = true };
        }

        // Owner's word (Nov 2026): the word must be on the shop's own list - silently filing a
        // mistyped category under "Other" would hide spending in the wrong drawer.
        var wanted = (input.Category ?? "other").Trim();
        var category = new ExpenseCategoryService(_db, _audit, _permissions, _log).FindActive(wanted)?.Name;

        if (category is null)
        {
            return new ServiceResult<ExpenseResult> { Error =
                "Unknown expense category '" + wanted + "'. Add it in Expenses, Manage categories.", NoCommitConfirmed = true };
        }

        // Part 5, the owner's rule: an expense paid from a wallet must never be counted against the
        // drawer. The method is read here, once, so the row and the wallet line can never disagree.
        var paidMethod = NormalisePaidMethod(input.PaidMethod);
        var wallet = (input.Tag ?? string.Empty).Trim().ToLowerInvariant();

        if (paidMethod == "online" && wallet.Length == 0)
        {
            return new ServiceResult<ExpenseResult> { Error =
                "Choose which wallet paid this expense (Easypaisa, JazzCash, a bank) - an online "
                + "expense without a wallet is money the book cannot follow.", NoCommitConfirmed = true };
        }

        var useIdentity = !string.IsNullOrWhiteSpace(operationId) && _identity is not null;
        if (useIdentity)
        {
            var canonical = System.Text.Json.JsonSerializer.Serialize(new
            {
                category = wanted,
                title,
                amountPaisa = input.AmountPaisa,
                paidMethod,
                wallet = paidMethod == "online" ? wallet : string.Empty,
                note = (input.Note ?? string.Empty).Trim(),
                custom = CanonicalAnswers(input.CustomAnswers)
            }, Json.WriterOptions);
            var identity = _identity!.BeginComposed(operationId!, OperationIdentityService.OperationExpenseCreate,
                canonical, TrimIdentityNote(title));
            var replay = ReplayExpense(identity);
            if (replay is not null)
            {
                return replay;
            }
            if (identity.Kind != OperationIdentityBeginKind.Proceed)
            {
                return RefusedExpense(identity);
            }
        }

        try
        {
            var result = _db.Tx(connection =>
            {
                SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Cash);
                var warnings = new List<string>();
                int? cashShiftId = null;
                var shiftExcluded = 0;
                if (paidMethod == "cash")
                {
                    cashShiftId = CashShiftGuard.CurrentOpenShiftId(_db, connection);
                    if (cashShiftId is null)
                    {
                        shiftExcluded = 1;
                        warnings.Add(NoActiveShiftWarning);
                    }
                }
                var stamp = Clock.Now();

                _db.Execute(connection, @"
INSERT INTO expenses(date, category, title, amount_paisa, paid_method, note, user_id, shift_id, shift_excluded, created_at)
VALUES(@at, @category, @title, @amount, @paidMethod, @note, @userId, @shiftId, @shiftExcluded, @at);",
                    new
                    {
                        at = stamp,
                        category,
                        title,
                        amount = input.AmountPaisa,
                        paidMethod,
                        note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note!.Trim(),
                        userId = user?.Id,
                        shiftId = cashShiftId,
                        shiftExcluded
                    });

                var id = (int)_db.NextId(connection);

                // The wallet is not a second truth: the expense row says what left, and the book
                // records the same money leaving the wallet, in the same transaction. A legacy card expense
                // touches neither the drawer nor a wallet, so it gets no line at all - and that is
                // exactly what keeps the closing count honest.
                if (paidMethod == "online")
                {
                    var paid = new OnlineLedgerService(_db, _audit, _log).Write(connection, user!,
                        new OnlineLedgerService.Line
                        {
                            Tag = wallet,
                            Direction = "out",
                            AmountPaisa = input.AmountPaisa,
                            Cause = "expense",
                            ExpenseId = id,
                            ShiftId = CashShiftGuard.CurrentOpenShiftId(_db, connection),
                            Date = stamp,
                            Note = title
                        });

                    if (!paid.Ok)
                    {
                        throw new ValidationException(
                            "The expense could not be written to the online book. " + paid.Error
                            + " The expense was not saved.");
                    }
                }

                // The owner's own expense questions (Portion 18): validated and stored in the
                // same transaction as the expense, so a missing required answer refuses the save.
                var expenseFields = new CustomFieldService(_db, _audit, _permissions, _log);
                var expenseAnswers = expenseFields.SaveNewRecordValuesInTransaction(
                    connection, user!, CustomFieldEntity.Expense, id, input.CustomAnswers);
                if (!expenseAnswers.Ok) throw new ValidationException(expenseAnswers.Error ?? "The expense's extra answers could not be saved.");

                _audit.Record(connection, user, "Cash", "expense", "expenses", id.ToString(),
                    newValue: Money.Format(input.AmountPaisa) + " (" + CategoryLabel(category) + ": " + title + ")");

                var saved = new ExpenseResult
                {
                    Id = id,
                    Kind = KindExpense,
                    AmountPaisa = input.AmountPaisa,
                    Warnings = warnings
                };
                if (useIdentity)
                {
                    // Atomic with the business write: the stored result is exactly what the caller saw.
                    _identity!.Complete(connection, operationId!,
                        System.Text.Json.JsonSerializer.Serialize(saved, Json.WriterOptions));
                }

                return saved;
            }, outcome);

            return ServiceResult<ExpenseResult>.Success(result, result.Warnings.ToArray());
        }
        catch (ValidationException exception)
        {
            if (useIdentity && outcome.NoCommitConfirmed) _identity!.ObserveRolledBack(operationId!);
            return new ServiceResult<ExpenseResult> { Error = outcome.NoCommitConfirmed ? exception.Message
                : "The posting outcome could not be confirmed. Check history before retrying.", NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
        catch (Exception exception)
        {
            _log.Error("An expense could not be saved.", exception);
            if (useIdentity && outcome.NoCommitConfirmed) _identity!.ObserveRolledBack(operationId!);
            return new ServiceResult<ExpenseResult> { Error = outcome.NoCommitConfirmed
                ? "The entry was not saved; no commit was made."
                : "The posting outcome could not be confirmed. Check expense/drawing history before retrying.", NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
    }

    // ------------------------------------------------------------------ drawings

    /// <summary>
    /// The owner takes money or goods out of his own shop. **Owner only**: this line reduces what the
    /// business owns, and no cashier may decide that.
    /// </summary>
    public ServiceResult<DrawingResult> AddDrawing(User? user, DrawingInput input, string? operationId = null)
    {
        if (user is null || !user.IsOwner)
        {
            return new ServiceResult<DrawingResult> { Error = "Only the owner can take money or goods out of the shop.", NoCommitConfirmed = true };
        }

        if (input is null)
        {
            return new ServiceResult<DrawingResult> { Error = "Nothing to save.", NoCommitConfirmed = true };
        }

        var type = (input.Type ?? "cash").Trim().ToLowerInvariant();
        if (type != "goods" && TenderPolicy.IsCard(input.PaidMethod))
        {
            return new ServiceResult<DrawingResult>
            {
                Error = TenderPolicy.CardRemovedMessage,
                NoCommitConfirmed = true
            };
        }

        // Cheap checks first, exactly like the other money routes: an invalid request must never
        // leave a durable pending identity behind for the owner to verify by mistake.
        if (type == "goods")
        {
            if (input.ProductId <= 0)
            {
                return new ServiceResult<DrawingResult> { Error = "Choose the medicine the owner took.", NoCommitConfirmed = true };
            }

            if (!double.IsFinite(input.QtyEntered) || input.QtyEntered <= 0)
            {
                return new ServiceResult<DrawingResult> { Error = "The quantity must be more than zero.", NoCommitConfirmed = true };
            }
        }
        else if (input.AmountPaisa <= 0)
        {
            return new ServiceResult<DrawingResult> { Error = "The amount must be more than zero.", NoCommitConfirmed = true };
        }

        var useIdentity = !string.IsNullOrWhiteSpace(operationId) && _identity is not null;
        if (useIdentity)
        {
            var canonical = System.Text.Json.JsonSerializer.Serialize(new
            {
                type,
                amountPaisa = input.AmountPaisa,
                productId = input.ProductId,
                batchId = input.BatchId ?? 0,
                qtyEntered = input.QtyEntered.ToString("R", CultureInfo.InvariantCulture),
                unit = (input.Unit ?? "unit").Trim().ToLowerInvariant(),
                note = (input.Note ?? string.Empty).Trim()
            }, Json.WriterOptions);
            var identity = _identity!.BeginComposed(operationId!, OperationIdentityService.OperationDrawingCreate,
                canonical, TrimIdentityNote(type == "goods" ? "Owner takes goods" : "Owner takes cash"));
            var replay = ReplayDrawing(identity);
            if (replay is not null)
            {
                return replay;
            }
            if (identity.Kind != OperationIdentityBeginKind.Proceed)
            {
                return RefusedDrawing(identity);
            }
        }

        return type == "goods"
            ? AddGoodsDrawing(user, input, operationId, useIdentity)
            : AddCashDrawing(user, input, operationId, useIdentity);
    }

    private ServiceResult<DrawingResult> AddCashDrawing(User user, DrawingInput input, string? operationId, bool useIdentity)
    {
        var outcome = new TransactionOutcome();
        if (input.AmountPaisa <= 0)
        {
            return new ServiceResult<DrawingResult> { Error = "The amount must be more than zero.", NoCommitConfirmed = true };
        }

        try
        {
            var result = _db.Tx(connection =>
            {
                SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Cash);
                var stamp = Clock.Now();

                // Part 5: the owner's own money can leave through a wallet too. The type stays 'cash'
                // (goods is a different fact - the shelf moved), and paid_method says which pocket.
                var drawingMethod = NormalisePaidMethod(input.PaidMethod);
                var drawingWallet = (input.Tag ?? string.Empty).Trim().ToLowerInvariant();
                // Physical cash belongs to the active, taken-over drawer when one is available.
                // An unshifted cash drawing is still recorded, but gets an explicit exclusion marker
                // so a same-second opening cannot pull it into a later drawer's count.
                var warnings = new List<string>();
                int? cashShiftId = null;
                var shiftExcluded = 0;
                if (drawingMethod == "cash")
                {
                    cashShiftId = CashShiftGuard.CurrentOpenShiftId(_db, connection);
                    if (cashShiftId is null)
                    {
                        shiftExcluded = 1;
                        warnings.Add(NoActiveShiftWarning);
                    }
                }

                if (drawingMethod == "online" && drawingWallet.Length == 0)
                {
                    // Inside the transaction lambda there is no ServiceResult to return - the refusal
                    // that rolls back cleanly is the exception, exactly as the other refusals here.
                    throw new ValidationException(
                        "Choose which wallet the money came out of - a drawing without a wallet is money "
                        + "nobody can find again. Nothing was saved.");
                }

                _db.Execute(connection, @"
INSERT INTO owner_drawings(date, type, amount_paisa, paid_method, note, user_id, shift_id, shift_excluded, created_at)
VALUES(@at, 'cash', @amount, @paidMethod, @note, @userId, @shiftId, @shiftExcluded, @at);",
                    new
                    {
                        at = stamp,
                        amount = input.AmountPaisa,
                        paidMethod = drawingMethod,
                        note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note!.Trim(),
                        userId = user.Id,
                        shiftId = cashShiftId,
                        shiftExcluded
                    });

                var id = (int)_db.NextId(connection);

                if (drawingMethod == "online")
                {
                    var drawn = new OnlineLedgerService(_db, _audit, _log).Write(connection, user,
                        new OnlineLedgerService.Line
                        {
                            Tag = drawingWallet,
                            Direction = "out",
                            AmountPaisa = input.AmountPaisa,
                            Cause = "drawing",
                            DrawingId = id,
                            ShiftId = CashShiftGuard.CurrentOpenShiftId(_db, connection),
                            Date = stamp,
                            Note = "Owner drawing"
                        });

                    if (!drawn.Ok)
                    {
                        throw new ValidationException(
                            "The drawing could not be written to the online book. " + drawn.Error
                            + " Nothing was saved.");
                    }
                }

                _audit.Record(connection, user, "Cash", "owner_drawing", "owner_drawings", id.ToString(),
                    newValue: Money.Format(input.AmountPaisa) + " (" + drawingMethod + ")");

                var saved = new DrawingResult
                {
                    Id = id,
                    Type = "cash",
                    AmountKnown = true,
                    AmountPaisa = input.AmountPaisa,
                    Warnings = warnings
                };
                if (useIdentity)
                {
                    // Atomic with the business write: the stored result is exactly what the caller saw.
                    _identity!.Complete(connection, operationId!,
                        System.Text.Json.JsonSerializer.Serialize(saved, Json.WriterOptions));
                }

                return saved;
            }, outcome);

            return ServiceResult<DrawingResult>.Success(result, result.Warnings.ToArray());
        }
        catch (ValidationException exception)
        {
            if (useIdentity && outcome.NoCommitConfirmed) _identity!.ObserveRolledBack(operationId!);
            return new ServiceResult<DrawingResult> { Error = outcome.NoCommitConfirmed ? exception.Message
                : "The posting outcome could not be confirmed. Check history before retrying.", NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
        catch (Exception exception)
        {
            _log.Error("An owner drawing could not be saved.", exception);
            if (useIdentity && outcome.NoCommitConfirmed) _identity!.ObserveRolledBack(operationId!);
            return new ServiceResult<DrawingResult> { Error = outcome.NoCommitConfirmed
                ? "The entry was not saved; no commit was made."
                : "The posting outcome could not be confirmed. Check expense/drawing history before retrying.", NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
    }

    /// <summary>
    /// Medicine taken by the owner: stock leaves the chosen batch, valued at **cost**, and no money
    /// moves. D-93 refuses a quantity that would take the batch or product below zero.
    /// </summary>
    private ServiceResult<DrawingResult> AddGoodsDrawing(User user, DrawingInput input, string? operationId, bool useIdentity)
    {
        var outcome = new TransactionOutcome();
        if (input.ProductId <= 0)
        {
            return new ServiceResult<DrawingResult> { Error = "Choose the medicine the owner took.", NoCommitConfirmed = true };
        }

        if (input.QtyEntered <= 0)
        {
            return new ServiceResult<DrawingResult> { Error = "The quantity must be more than zero.", NoCommitConfirmed = true };
        }

        try
        {
            var result = _db.Tx(connection =>
            {
                var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Cash);
                var canSeeCost = CostPolicy.CanSee(_permissions, _settings, reader);
                var saved = SaveGoods(connection, user, input);
                if (saved.Value is { } value)
                {
                    value.AmountKnown = canSeeCost;
                    if (!canSeeCost) value.AmountPaisa = 0;
                }
                if (useIdentity && saved.Value is not null)
                {
                    // Atomic with the business write: the committed result IS what the caller acknowledged.
                    _identity!.Complete(connection, operationId!,
                        System.Text.Json.JsonSerializer.Serialize(saved.Value, Json.WriterOptions));
                }
                return saved;
            }, outcome);

            if (!result.Ok || result.Value is null)
            {
                if (useIdentity && outcome.NoCommitConfirmed) _identity!.ObserveRolledBack(operationId!);
                return result;
            }

            return ServiceResult<DrawingResult>.Success(result.Value, result.Value.Warnings.ToArray());
        }
        catch (ValidationException exception)
        {
            if (useIdentity && outcome.NoCommitConfirmed) _identity!.ObserveRolledBack(operationId!);
            return new ServiceResult<DrawingResult> { Error = outcome.NoCommitConfirmed ? exception.Message
                : "The posting outcome could not be confirmed. Check history before retrying.", NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
        catch (Exception exception)
        {
            _log.Error("A goods drawing could not be saved.", exception);
            if (useIdentity && outcome.NoCommitConfirmed) _identity!.ObserveRolledBack(operationId!);
            return new ServiceResult<DrawingResult> { Error = outcome.NoCommitConfirmed
                ? "The entry was not saved; no commit was made."
                : "The posting outcome could not be confirmed. Check expense/drawing history before retrying.", NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
    }

    private ServiceResult<DrawingResult> SaveGoods(SqliteConnection connection, User user, DrawingInput input)
    {
        var product = _db.QuerySingle<ProductRow>(connection, @"
SELECT id, name, base_unit AS baseUnit, box_strips AS boxStrips, strip_tablets AS stripTablets,
       cost_paisa AS costPaisa
FROM products WHERE id = @id AND active = 1;",
            new { id = input.ProductId })
            ?? throw new ValidationException("That medicine is not in the list any more.");

        var batch = input.BatchId is int wanted
            ? _db.QuerySingle<BatchDbRow>(connection, @"
SELECT id, batch_no AS batchNo, qty_base AS qtyBase, cost_paisa AS costPaisa
FROM batches WHERE id = @id AND product_id = @productId AND active = 1;",
                new { id = wanted, productId = product.Id })
            : _db.QuerySingle<BatchDbRow>(connection, @"
SELECT id, batch_no AS batchNo, qty_base AS qtyBase, cost_paisa AS costPaisa
FROM batches WHERE product_id = @productId AND active = 1
ORDER BY (expiry_date IS NULL OR expiry_date = '') ASC, expiry_date ASC, id ASC LIMIT 1;",
                new { productId = product.Id });

        if (batch is null)
        {
            throw new ValidationException(product.Name + " has no live batch, so there is nothing to take.");
        }

        var perUnit = Packs.PerUnit(product.BoxStrips, product.StripTablets, input.Unit);
        var qtyBase = Calc.ToBase(input.QtyEntered, perUnit);

        if (!double.IsFinite(qtyBase) || qtyBase <= 0)
        {
            throw new ValidationException("The quantity must be a real number more than zero.");
        }

        var costPaisa = batch.CostPaisa > 0 ? batch.CostPaisa : product.CostPaisa;
        var valuePaisa = Calc.Round(qtyBase * costPaisa);
        var stamp = Clock.Now();
        var note = Qty.Format(input.QtyEntered) + " " + (input.Unit ?? product.BaseUnit) + " "
                   + product.Name + " (" + batch.BatchNo + ")"
                   + (string.IsNullOrWhiteSpace(input.Note) ? string.Empty : " - " + input.Note!.Trim());

        var stockAfter = StockPolicy.Decrease(_db, connection, product.Id, batch.Id, qtyBase,
            product.Name, product.BaseUnit, "take as a goods drawing");

        _db.Execute(connection, @"
INSERT INTO stock_movements(product_id, batch_id, type, qty_base, ref_type, ref_code, note, user_id, created_at)
VALUES(@productId, @batchId, 'drawing', @qty, 'owner_drawing', NULL, @note, @userId, @at);",
            new
            {
                productId = product.Id,
                batchId = batch.Id,
                qty = -qtyBase,
                note,
                userId = user.Id,
                at = stamp
            });

        _db.Execute(connection, @"
INSERT INTO owner_drawings(date, type, amount_paisa, note, user_id, created_at)
VALUES(@at, 'goods', @value, @note, @userId, @at);",
            new
            {
                at = stamp,
                value = valuePaisa,
                note,
                userId = user.Id
            });

        var id = (int)_db.NextId(connection);

        _audit.Record(connection, user, "Cash", "owner_drawing_goods", "owner_drawings", id.ToString(),
            newValue: note + " = " + Money.Format(valuePaisa) + " at cost");

        var saved = new DrawingResult
        {
            Id = id,
            Type = "goods",
            AmountPaisa = valuePaisa,
            QtyBase = qtyBase,
            StockAfterBase = stockAfter
        };

        return ServiceResult<DrawingResult>.Success(saved);
    }


    private static string TrimIdentityNote(string? note) =>
        string.IsNullOrWhiteSpace(note) ? OperationIdentityService.OperationDrawingCreate
            : note.Trim().Length <= 120 ? note.Trim() : note.Trim()[..120];

    /// <summary>Stable, order-independent rendering of the owner's own answers for the identity hash.</summary>
    private static string CanonicalAnswers(Dictionary<int, string?>? answers) =>
        answers is null
            ? "null"
            : string.Join(",", answers.OrderBy(pair => pair.Key).Select(pair =>
                pair.Key.ToString(CultureInfo.InvariantCulture) + ":" + (pair.Value ?? string.Empty).Trim()));

    /// <summary>The stored result of an earlier committed expense, if this identity already won.</summary>
    private static ServiceResult<ExpenseResult>? ReplayExpense(OperationIdentityService.BeginOutcome identity)
    {
        if (identity.Kind != OperationIdentityBeginKind.AlreadyCommitted) return null;
        ExpenseResult? value = null;
        if (!string.IsNullOrWhiteSpace(identity.ResultJson))
        {
            try { value = System.Text.Json.JsonSerializer.Deserialize<ExpenseResult>(identity.ResultJson); }
            catch (System.Text.Json.JsonException) { value = null; }
        }
        value ??= new ExpenseResult();
        value.Warnings.Add("This expense was already saved earlier; it was not saved again.");
        return ServiceResult<ExpenseResult>.Success(value, value.Warnings.ToArray());
    }

    private static ServiceResult<ExpenseResult> RefusedExpense(OperationIdentityService.BeginOutcome identity) =>
        identity.Kind switch
        {
            OperationIdentityBeginKind.VerificationRequired =>
                new ServiceResult<ExpenseResult> { Error = "An interrupted save of this expense was never verified. Ask the owner or manager to verify it before trying again.",
                    NoCommitConfirmed = true },
            OperationIdentityBeginKind.ResolvedAlready =>
                new ServiceResult<ExpenseResult> { Error = "An interrupted save of this expense was already verified and closed. Enter it fresh if it is needed again.",
                    NoCommitConfirmed = true },
            _ => new ServiceResult<ExpenseResult> { Error = identity.Error ?? "That save is refused.",
                NoCommitConfirmed = true }
        };

    /// <summary>The stored result of an earlier committed owner drawing, if this identity already won.</summary>
    private static ServiceResult<DrawingResult>? ReplayDrawing(OperationIdentityService.BeginOutcome identity)
    {
        if (identity.Kind != OperationIdentityBeginKind.AlreadyCommitted) return null;
        DrawingResult? value = null;
        if (!string.IsNullOrWhiteSpace(identity.ResultJson))
        {
            try { value = System.Text.Json.JsonSerializer.Deserialize<DrawingResult>(identity.ResultJson); }
            catch (System.Text.Json.JsonException) { value = null; }
        }
        value ??= new DrawingResult();
        value.Warnings.Add("This owner's drawing was already recorded earlier; it was not recorded again.");
        return ServiceResult<DrawingResult>.Success(value, value.Warnings.ToArray());
    }

    private static ServiceResult<DrawingResult> RefusedDrawing(OperationIdentityService.BeginOutcome identity) =>
        identity.Kind switch
        {
            OperationIdentityBeginKind.VerificationRequired =>
                new ServiceResult<DrawingResult> { Error = "An interrupted save of this drawing was never verified. Ask the owner or manager to verify it before trying again.",
                    NoCommitConfirmed = true },
            OperationIdentityBeginKind.ResolvedAlready =>
                new ServiceResult<DrawingResult> { Error = "An interrupted save of this drawing was already verified and closed. Enter it fresh if it is needed again.",
                    NoCommitConfirmed = true },
            _ => new ServiceResult<DrawingResult> { Error = identity.Error ?? "That save is refused.",
                NoCommitConfirmed = true }
        };

    // ------------------------------------------------------------------ reading

    /// <summary>Expenses and drawings on one list, newest first - what the screen shows.</summary>
    public List<CashOutRow> List(User? user, int limit = 200)
    {
        try
        {
            using var connection = _db.Open();

            var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Cash);
            var canSeeCost = CostPolicy.CanSee(_permissions, _settings, reader);
            var rows = _db.Query<CashOutRow>(connection, @"
SELECT e.id AS id, 'expense' AS kind, e.date AS date, e.category AS category,
       e.title AS title, e.amount_paisa AS amountPaisa, e.note AS note, IFNULL(u.name, '') AS userName,
       0 AS sortKind
FROM expenses e
LEFT JOIN users u ON u.id = e.user_id
UNION ALL
SELECT d.id AS id, CASE WHEN d.type = 'goods' THEN 'drawing_goods' ELSE 'drawing_cash' END AS kind,
       d.date AS date, d.type AS category, 'Owner drawing' AS title, d.amount_paisa AS amountPaisa,
       d.note AS note, IFNULL(u.name, '') AS userName,
       1 AS sortKind
FROM owner_drawings d
LEFT JOIN users u ON u.id = d.user_id
UNION ALL
-- The purchase itself is the link. Only its original paid-now amount is shown: later
-- supplier payments cannot add a row here. No second expense, cash movement or P&L entry.
SELECT p.id AS id, 'purchase_paid' AS kind, p.date AS date, 'Purchase' AS category,
       p.code AS title, p.paid_paisa AS amountPaisa, 'Paid at purchase (report only)' AS note,
       IFNULL(u.name, '') AS userName, 2 AS sortKind
FROM purchases p LEFT JOIN users u ON u.id = p.user_id
WHERE @showPurchases = 1 AND p.paid_paisa > 0
-- The source tables have their own ids, so `id` alone cannot order two entries saved in the same
-- second: they could swap places between two reads. sortKind (0 = expense, 1 = drawing) makes the
-- order unique and therefore repeatable; Dapper drops a column that no property claims. Within one
-- second the page therefore shows expenses first, then drawings, newest id first in each group.
ORDER BY date DESC, sortKind, id DESC
LIMIT @limit;",
                new { limit, showPurchases = canSeeCost && _permissions.Can(reader, Modules.Purchases) ? 1 : 0 });

            // The owner's answered questions, one query for the whole page (Portion 18): each
            // expense row carries its answers as a single display line. Drawings have no fields.
            var extras = _db.Query<ExpenseExtra>(connection, @"
SELECT v.entity_id AS expenseId,
       GROUP_CONCAT(IFNULL(f.label, '') || ': ' || IFNULL(v.value, ''), ' · ') AS line
FROM custom_values v
LEFT JOIN custom_fields f ON f.id = v.field_id
WHERE v.entity = 'expense' AND IFNULL(v.value, '') <> ''
GROUP BY v.entity_id;");

            var byExpense = new Dictionary<int, string>();
            foreach (var extra in extras)
            {
                byExpense[extra.ExpenseId] = extra.Line ?? string.Empty;
            }

            foreach (var row in rows)
            {
                row.AmountKnown = row.Kind != KindDrawingGoods || canSeeCost;
                if (!row.AmountKnown) row.AmountPaisa = 0;
                if (row.Kind == "expense" && byExpense.TryGetValue(row.Id, out var line))
                {
                    row.ExtraLabel = line;
                }
            }

            return rows;
        }
        catch (ValidationException) { return new List<CashOutRow>(); }
        catch (Exception exception)
        {
            _log.Error("The cash-out list could not be read.", exception);
            return new List<CashOutRow>();
        }
    }

    /// <summary>
    /// Portion 11: the expense (or drawing) as a voucher for the file. Expenses and drawings live in
    /// two tables with their own ids, so the kind picks the table; read-only, changes nothing.
    /// </summary>
    public ServiceResult<ReceiptDocument> BuildVoucherDocument(string kind, int id, User? user)
    {
        var what = (kind ?? string.Empty).Trim().ToLowerInvariant();
        if (what is not (KindExpense or KindDrawingCash or KindDrawingGoods))
        {
            return ServiceResult<ReceiptDocument>.Fail("That cash-out entry is not valid.");
        }

        try
        {
            using var connection = _db.Open();
            var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Cash);
            var showAmount = what != KindDrawingGoods || CostPolicy.CanSee(_permissions, _settings, reader);
            CashOutVoucher? voucher = what == KindExpense
                ? _db.QuerySingle<CashOutVoucher>(connection, @"
SELECT e.title AS title, e.amount_paisa AS amountPaisa, e.category AS category,
       e.date AS date, e.note AS note, IFNULL(u.name, '') AS userName
FROM expenses e
LEFT JOIN users u ON u.id = e.user_id
WHERE e.id = @id;", new { id })
                : _db.QuerySingle<CashOutVoucher>(connection, @"
SELECT 'Owner drawing' AS title, d.amount_paisa AS amountPaisa, d.type AS category,
       d.date AS date, d.note AS note, IFNULL(u.name, '') AS userName
FROM owner_drawings d
LEFT JOIN users u ON u.id = d.user_id
WHERE d.id = @id
  AND d.type = @type;", new { id, type = what == KindDrawingGoods ? "goods" : "cash" });
            if (voucher is null)
            {
                return ServiceResult<ReceiptDocument>.Fail("That cash-out entry no longer exists.");
            }

            var width = ReceiptService.ColumnsForMillimetres(_settings.GetInt("printer.width", 58));
            var drawing = what != KindExpense;
            var document = new ReceiptDocument
            {
                Title = (drawing ? "Drawing " : "Expense ") + "#" + id,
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

            Add(drawing ? "OWNER DRAWING" : "EXPENSE VOUCHER", ReceiptAlign.Center, bold: true, big: true);
            Add("#" + id, ReceiptAlign.Center, bold: true);
            if (!string.IsNullOrWhiteSpace(voucher.Date))
            {
                Add(voucher.Date!.Trim(), ReceiptAlign.Center);
            }

            document.Lines.Add(ReceiptLine.Sep(width));
            Add(voucher.Title, ReceiptAlign.Left, bold: true);
            if (!string.IsNullOrWhiteSpace(voucher.Category))
            {
                Add(drawing ? "Type: " + voucher.Category!.Trim() : "Category: " + CategoryLabel(voucher.Category));
            }

            if (!string.IsNullOrWhiteSpace(voucher.Note))
            {
                Add("Note: " + voucher.Note!.Trim());
            }

            if (!string.IsNullOrWhiteSpace(voucher.UserName))
            {
                Add("By: " + voucher.UserName!.Trim());
            }

            document.Lines.Add(ReceiptLine.Sep(width));
            Pair("Amount", showAmount ? Money.Format(voucher.AmountPaisa) : "hidden", bold: true);
            return ServiceResult<ReceiptDocument>.Success(document);
        }
        catch (ValidationException exception) { return ServiceResult<ReceiptDocument>.Fail(exception.Message); }
        catch (Exception exception)
        {
            _log.Error("The cash-out voucher could not be prepared.", exception);
            return ServiceResult<ReceiptDocument>.Fail("The cash-out voucher could not be prepared. Refresh and try again.");
        }
    }

    /// <summary>Today's totals for the top of the screen.</summary>
    public CashOutToday Today(User? user)
    {
        try
        {
            using var connection = _db.Open();
            var reader = SnapshotReadAccess.Require(_db, connection, _permissions, user, Modules.Cash);
            var canSeeCost = CostPolicy.CanSee(_permissions, _settings, reader);
            var from = Clock.Today();
            var to = from + " 23:59:59";

            var today = _db.QuerySingle<CashOutToday>(connection, @"
SELECT
  IFNULL((SELECT SUM(e.amount_paisa) FROM expenses e
          WHERE e.date >= @from AND e.date <= @to), 0) AS expensePaisa,
  IFNULL((SELECT SUM(d.amount_paisa) FROM owner_drawings d
          WHERE d.type = 'cash' AND d.date >= @from AND d.date <= @to), 0) AS drawingCashPaisa,
  IFNULL((SELECT SUM(d.amount_paisa) FROM owner_drawings d
          WHERE d.type = 'goods' AND d.date >= @from AND d.date <= @to), 0) AS drawingGoodsCostPaisa,
  (SELECT COUNT(1) FROM expenses e WHERE e.date >= @from AND e.date <= @to)
  + (SELECT COUNT(1) FROM owner_drawings d WHERE d.date >= @from AND d.date <= @to) AS entries;",
                new { from, to }) ?? new CashOutToday();
            today.CashKnown = true;
            today.GoodsCostKnown = canSeeCost;
            if (!canSeeCost) today.DrawingGoodsCostPaisa = 0;
            return today;
        }
        catch (ValidationException) { return new CashOutToday(); }
        catch (Exception exception)
        {
            _log.Error("Today's cash-out could not be read.", exception);
            return new CashOutToday();
        }
    }

    /// <summary>True while a drawer is open - the form warns when the money cannot reach a count.</summary>
    public bool ShiftOpen()
    {
        using var connection = _db.Open();
        return OpenShift(connection) is not null;
    }

    private object? OpenShift(SqliteConnection connection) =>
        _db.Scalar(connection, "SELECT id FROM shifts WHERE status = 'open' ORDER BY id DESC LIMIT 1;");

    /// <summary>The few columns this service reads from `products`.</summary>
    /// <summary>
    /// cash or online for new entries; the public cash-out doors refuse Card before normalization.
    /// Other legacy/unknown values keep their established cash fallback, and the closing count still
    /// records only physical cash.
    /// wrong in a way nobody can explain from the rows.
    /// </summary>
    private static string NormalisePaidMethod(string? method)
    {
        var clean = (method ?? "cash").Trim().ToLowerInvariant();
        return clean is "cash" or "online" ? clean : "cash";
    }

    private sealed class ProductRow
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string BaseUnit { get; set; } = "tablet";

        public int BoxStrips { get; set; }

        public int StripTablets { get; set; }

        public long CostPaisa { get; set; }
    }

    private sealed class CashOutVoucher
    {
        public string Title { get; set; } = string.Empty;

        public long AmountPaisa { get; set; }

        public string? Category { get; set; }

        public string? Date { get; set; }

        public string? Note { get; set; }

        public string? UserName { get; set; }
    }

    private sealed class BatchDbRow
    {
        public int Id { get; set; }

        public string BatchNo { get; set; } = string.Empty;

        public double QtyBase { get; set; }

        public long CostPaisa { get; set; }
    }

    private sealed class ExpenseExtra
    {
        public int ExpenseId { get; set; }

        public string? Line { get; set; }
    }
}
