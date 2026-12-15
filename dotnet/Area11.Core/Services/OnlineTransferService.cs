using System;
using System.Collections.Generic;
using System.Linq;
using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;
using System.Globalization;

namespace Area11.Core.Services;

/// <summary>
/// Moving money from one wallet to another: Easypaisa to JazzCash, a bank to a wallet, or the
/// reverse. Part 6 of the owner's twenty-three points, and the first piece of it.
///
/// **Why it is its own door and not two calls to <see cref="OnlineLedgerService.Write"/>.** Two calls
/// would be two transactions, and a move that left Easypaisa and never arrived in JazzCash is the
/// worst row this book could hold: the money would be gone from one wallet, absent from the other,
/// and the shop's total quietly smaller. So both halves and the fee are written here, inside the
/// caller's single transaction, and a refusal at any point leaves nothing behind.
///
/// **One id, three rows.** The id is minted here, not by the caller, so the halves can never be
/// separated by a typo or a forgotten argument: the outgoing line, the incoming line and the fee
/// line all carry the same `transfer_id`. Nothing in this class writes half a move.
///
/// **The amount is the money moved; the fee is its own line.** The owner's rule, kept exactly as he
/// set it in Part 2: a Rs 1000 move with a Rs 50 charge is "1000 left Easypaisa, 1000 arrived in
/// JazzCash, 50 left Easypaisa as a fee" - never "1050 left and 1000 arrived" in one line, because
/// then the owner could not see which rupee was the money and which was the charge.
///
/// **The balance never goes below zero in the wallet it leaves.** The outgoing side is asked about
/// the amount AND the fee together, inside the transaction, because the fee leaves the same wallet.
/// </summary>
public sealed class OnlineTransferService
{
    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly LogService _log;
    private readonly OnlineLedgerService _book;
    private readonly PermissionService _permissions;
    private readonly OperationIdentityService? _identity;

    public OnlineTransferService(Database db, AuditService audit, LogService log, OnlineLedgerService book,
        OperationIdentityService? identity = null)
    {
        _db = db;
        _audit = audit;
        _log = log;
        _permissions = new PermissionService(db, log, audit);
        _book = book;
        _identity = identity;
    }

    // Reconciliation authority is not an unlimited wallet-to-wallet transfer grant.
    private void RequireOwner(SqliteConnection connection, User actor)
    {
        var current = SnapshotReadAccess.Require(_db, connection, _permissions, actor, Modules.Cash);
        if (!current.IsOwner) throw new ValidationException("Only the owner can move money between wallets.");
    }

    /// <summary>What one move came out as, so the counter can print a slip that names both wallets.</summary>
    public sealed class Moved
    {
        public string TransferId { get; set; } = string.Empty;
        public string FromTag { get; set; } = string.Empty;
        public string ToTag { get; set; } = string.Empty;
        public long AmountPaisa { get; set; }
        public long FeePaisa { get; set; }
        public long FromBalanceAfterPaisa { get; set; }
        public long ToBalanceAfterPaisa { get; set; }
        public string At { get; set; } = string.Empty;
    }

    /// <summary>One move, as the counter says it. Built by the page, never by this service.</summary>
    public sealed class TransferInput
    {
        public string FromTag { get; init; } = string.Empty;
        public string ToTag { get; init; } = string.Empty;
        public long AmountPaisa { get; init; }

        /// <summary>Point 6: a fee is its own row and leaves the FROM wallet, never folded into the amount.</summary>
        public long FeePaisa { get; init; }

        public int? ShiftId { get; init; }
        public string? Note { get; init; }
        public string? TransactionRef { get; init; }
        public string? Date { get; init; }
    }

    /// <summary>
    /// Reads the move and refuses in exactly the same places, but writes nothing. The page uses it to
    /// show both balances the move would leave BEFORE Save - the same service, so a preview can never
    /// promise something the write would refuse.
    /// </summary>
    public ServiceResult<Moved> Preview(User? user, TransferInput move)
    {
        if (user is null)
        {
            return Fail("Sign in first.");
        }

        var check = Check(move, out var fromTag, out var toTag);
        if (check is not null)
        {
            return Fail(check);
        }

        try
        {
            return _db.Read(connection =>
            {
                RequireOwner(connection, user);
                var fromBalance = _book.BalancePaisa(connection, fromTag);
                var needed = move.AmountPaisa + move.FeePaisa;
                if (fromBalance < needed)
                {
                    return Fail(NotEnough(fromBalance, fromTag, needed, move));
                }

                return ServiceResult<Moved>.Success(new Moved
                {
                    TransferId = string.Empty,
                    FromTag = fromTag,
                    ToTag = toTag,
                    AmountPaisa = move.AmountPaisa,
                    FeePaisa = move.FeePaisa,
                    FromBalanceAfterPaisa = fromBalance - needed,
                    ToBalanceAfterPaisa = _book.BalancePaisa(connection, toTag) + move.AmountPaisa,
                    At = string.Empty
                });
            });
        }
        catch (Exception exception)
        {
            _log.Error("An online transfer preview could not be read.", exception);
            return Fail("The move could not be checked. Nothing was written.");
        }
    }

    public ServiceResult<Moved> Move(User? user, TransferInput move, string? operationId = null)
    {
        if (user is null)
        {
            return Fail("Sign in first.");
        }

        var check = Check(move, out var fromTag, out var toTag);
        if (check is not null)
        {
            return Fail(check);
        }

        var useIdentity = !string.IsNullOrWhiteSpace(operationId) && _identity is not null;
        var outcome = new TransactionOutcome();

        try
        {
            using (var access = _db.Open()) RequireOwner(access, user);
            if (useIdentity)
            {
                var identity = _identity!.BeginComposed(operationId!, OperationIdentityService.OperationOnlineTransferCreate,
                    System.Text.Json.JsonSerializer.Serialize(new
                    {
                        fromTag,
                        toTag,
                        amountPaisa = move.AmountPaisa,
                        feePaisa = move.FeePaisa,
                        note = (move.Note ?? string.Empty).Trim()
                    }, Json.WriterOptions),
                    TrimIdentityNote("Move " + fromTag + " to " + toTag));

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

            var at = string.IsNullOrWhiteSpace(move.Date) ? Clock.Now() : move.Date!.Trim();
            var transferId = NextTransferId();

            return _db.Tx(connection =>
            {
                RequireOwner(connection, user);
                var currentShiftId = CashShiftGuard.CurrentOpenShiftId(_db, connection);
                if (move.ShiftId is int requestedShiftId && requestedShiftId != currentShiftId)
                    throw new ValidationException("The drawer changed after this transfer was reviewed. Refresh the wallet page before confirming.");
                var provenanceShiftId = currentShiftId;

                // Inside the transaction: the balance is read from the rows this move is about to
                // change, so two counters moving the same money cannot both pass the check.
                var fromBalance = _book.BalancePaisa(connection, fromTag);
                var needed = move.AmountPaisa + move.FeePaisa;

                if (fromBalance < needed)
                {
                    throw new ValidationException(NotEnough(fromBalance, fromTag, needed, move));
                }

                // 1) The money leaving. The fee rides on this line's `fee_paisa` as the link, and
                //    OnlineLedgerService writes the fee's own row - the same rule as Part 2, so the
                //    balance counts the charge once, through the row.
                var leaving = _book.Write(connection, user, new OnlineLedgerService.Line
                {
                    Tag = fromTag,
                    Direction = "transfer_out",
                    AmountPaisa = move.AmountPaisa,
                    FeePaisa = move.FeePaisa,
                    Cause = "transfer",
                    TransferId = transferId,
                    ShiftId = provenanceShiftId,
                    TransactionRef = move.TransactionRef,
                    Note = string.IsNullOrWhiteSpace(move.Note) ? "To " + toTag : move.Note!.Trim(),
                    Date = at
                });

                if (!leaving.Ok)
                {
                    throw new ValidationException(leaving.Error ?? "The move could not be written to the online book.");
                }

                // 2) The money arriving. No fee here: the charge was written against the FROM wallet,
                //    and a second charge row would take the same rupees twice.
                var arriving = _book.Write(connection, user, new OnlineLedgerService.Line
                {
                    Tag = toTag,
                    Direction = "transfer_in",
                    AmountPaisa = move.AmountPaisa,
                    FeePaisa = 0,
                    Cause = "transfer",
                    TransferId = transferId,
                    ShiftId = provenanceShiftId,
                    // The reference belongs to the move, not to both halves: the one-id-once rule
                    // counts arriving lines, so sending it twice would refuse the second half of a
                    // perfectly good move.
                    TransactionRef = null,
                    Note = string.IsNullOrWhiteSpace(move.Note) ? "From " + fromTag : move.Note!.Trim(),
                    Date = at
                });

                if (!arriving.Ok)
                {
                    // The caller's transaction rolls back, so the leaving row is gone too. The message
                    // names the arrival because that is the half that failed; "Nothing was moved" is true.
                    throw new ValidationException("The money could not arrive in " + toTag + ": " + arriving.Error
                        + " Nothing was moved.");
                }

                _audit.Record(connection, user, Modules.Cash, "online_transfer", "online_entries",
                    leaving.Value!.EntryId.ToString(CultureInfo.InvariantCulture),
                    oldValue: string.Empty,
                    newValue: fromTag + " -> " + toTag + " " + Money.Format(move.AmountPaisa)
                              + (move.FeePaisa > 0 ? " (+fee " + Money.Format(move.FeePaisa) + ")" : string.Empty)
                              + " / " + transferId);

                _log.Info("Online transfer " + transferId + ": " + fromTag + " -> " + toTag + " "
                          + Money.Format(move.AmountPaisa));

                var stored = new Moved
                {
                    TransferId = transferId,
                    FromTag = fromTag,
                    ToTag = toTag,
                    AmountPaisa = move.AmountPaisa,
                    FeePaisa = move.FeePaisa,
                    FromBalanceAfterPaisa = leaving.Value!.BalanceAfterPaisa,
                    ToBalanceAfterPaisa = arriving.Value!.BalanceAfterPaisa,
                    At = at
                };

                if (useIdentity)
                {
                    // Atomic with the business write: the committed result and its identity agree.
                    _identity!.Complete(connection, operationId!,
                        System.Text.Json.JsonSerializer.Serialize(stored, Json.WriterOptions));
                }

                return ServiceResult<Moved>.Success(stored);
            }, outcome);
        }
        catch (ValidationException exception)
        {
            if (useIdentity && outcome.NoCommitConfirmed) _identity!.ObserveRolledBack(operationId!);
            return new ServiceResult<Moved> { Error = outcome.NoCommitConfirmed ? exception.Message
                : "Verify both wallet histories before retrying. " + exception.Message, NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
        catch (Exception exception)
        {
            _log.Error("An online transfer from " + fromTag + " to " + toTag + " could not be written.", exception);
            if (useIdentity && outcome.NoCommitConfirmed) _identity!.ObserveRolledBack(operationId!);
            return new ServiceResult<Moved> { Error = outcome.NoCommitConfirmed
                ? "The move was not recorded. Nothing was moved - refresh before retrying."
                : "The move outcome is unconfirmed. Check both wallets' history before trying again.", NoCommitConfirmed = outcome.NoCommitConfirmed };
        }
    }

    /// <summary>Every refusal the page must give before anything is written, in one place for both doors.</summary>
    private static string? Check(TransferInput move, out string fromTag, out string toTag)
    {
        fromTag = (move.FromTag ?? string.Empty).Trim().ToLowerInvariant();
        toTag = (move.ToTag ?? string.Empty).Trim().ToLowerInvariant();

        // The wallets are named by the owner's own examples, so the sentence at the counter is the
        // sentence he wrote: "Easypaisa to JazzCash".
        if (fromTag.Length == 0)
        {
            return "Choose the wallet the money is leaving (for example Easypaisa or JazzCash).";
        }

        if (toTag.Length == 0)
        {
            return "Choose the wallet the money is going into (for example Easypaisa or JazzCash).";
        }

        if (string.Equals(fromTag, toTag, StringComparison.Ordinal))
        {
            // Two lines in one wallet would cancel out to zero: it would look like a move in the list
            // and not be one. The money did not move, and saying it did would be a false row.
            return "The money cannot move from " + fromTag + " into " + fromTag
                   + " - choose two different wallets, or leave this screen if nothing moved.";
        }

        if (move.AmountPaisa <= 0)
        {
            return "Enter the amount to move - a move of nothing records nothing.";
        }

        if (move.FeePaisa > long.MaxValue - move.AmountPaisa) return "That amount and fee are too large.";

        if (move.FeePaisa < 0)
        {
            return "A fee cannot be negative. If a wallet returned money, record that as its own line.";
        }

        return null;
    }

    private static string NotEnough(long fromBalance, string fromTag, long needed, TransferInput move) =>
        "There is only " + Money.Format(fromBalance) + " in " + fromTag + ", so " + Money.Format(needed)
        + " cannot leave it"
        + (move.FeePaisa > 0
            ? " (" + Money.Format(move.AmountPaisa) + " moved and " + Money.Format(move.FeePaisa) + " fee)"
            : string.Empty)
        + ". The online balance never goes below zero - move a smaller amount, or put money into "
        + fromTag + " first. Nothing was moved.";

    /// <summary>
    /// The move's own name: minted here so both halves carry one id, and never reused. "T-" plus the
    /// time and a short tail is enough to be unique and to read aloud to the wallet's helpline, which
    /// is exactly what the owner does with a transfer id.
    /// </summary>
    private static string NextTransferId() =>
        "T-" + DateTime.UtcNow.ToString("yyMMddHHmmss", CultureInfo.InvariantCulture)
            + "-" + Guid.NewGuid().ToString("N").Substring(0, 4).ToUpperInvariant();

    private ServiceResult<Moved>? ReplayCommitted(OperationIdentityService.BeginOutcome identity)
    {
        if (identity.Kind != OperationIdentityBeginKind.AlreadyCommitted) return null;

        Moved? value = null;
        if (!string.IsNullOrWhiteSpace(identity.ResultJson))
        {
            try { value = System.Text.Json.JsonSerializer.Deserialize<Moved>(identity.ResultJson); }
            catch (System.Text.Json.JsonException) { value = null; }
        }

        var message = "This move was already saved earlier; it was not moved again.";
        return ServiceResult<Moved>.Success(value ?? new Moved(), new[] { message });
    }

    private static ServiceResult<Moved> Refused(OperationIdentityService.BeginOutcome identity) =>
        identity.Kind switch
        {
            OperationIdentityBeginKind.VerificationRequired =>
                new ServiceResult<Moved>
                {
                    Error = "An interrupted save of this move was never verified. Ask the owner or manager to verify it before trying again.",
                    NoCommitConfirmed = true
                },
            OperationIdentityBeginKind.ResolvedAlready =>
                new ServiceResult<Moved>
                {
                    Error = "An interrupted save of this move was already verified and closed. Enter it fresh if it is needed again.",
                    NoCommitConfirmed = true
                },
            _ => new ServiceResult<Moved>
            {
                Error = identity.Error ?? "That move is refused.",
                NoCommitConfirmed = true
            }
        };

    private static string TrimIdentityNote(string note) =>
        note.Length <= 120 ? note : note[..120];

    private static ServiceResult<Moved> Fail(string reason) =>
        new() { Ok = false, Error = reason, NoCommitConfirmed = true };
}
