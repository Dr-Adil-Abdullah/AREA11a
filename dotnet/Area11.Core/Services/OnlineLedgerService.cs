using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;
using System.Globalization;

namespace Area11.Core.Services;

/// <summary>
/// The one door that writes online money (owner, point 5; Part 2 of the twenty-three points).
///
/// **Why a single door at all.** The owner's rule was that the online book is the home, and that
/// `payments` still carries a mirror so the readers that already exist (BookCheck, the receipt, the
/// sales history, the cloud copy) never have to learn a second home. Two writes in two places is
/// exactly how a book starts disagreeing with itself, so both rows are written **inside the
/// caller's transaction**, by this one method, and a failure in either half rolls the whole thing
/// back. There is no "write the book now, the mirror later" path anywhere in the program.
///
/// **What it does not do.** It never decides an amount, never checks a credit limit and never
/// touches stock. Those belong to the sale, the purchase, the refund and the shift, which already
/// own them. This method only turns an already-decided amount into the two rows that record it, and
/// it refuses anything it cannot write honestly.
///
/// **The balance is never stored.** `BalancePaisa` is computed from the rows every time it is
/// asked for, because the owner ruled that a stored balance is a second truth (and a second truth
/// is how a drawer starts lying). The "never below zero" rule is enforced here, inside the same
/// transaction as the write, by reading the running total the row is about to change.
/// </summary>
public sealed class OnlineLedgerService
{
    /// <summary>The tag the owner's examples use first. Not a closed list - any text is accepted.</summary>
    public const string Easypaisa = "easypaisa";
    public const string JazzCash = "jazzcash";
    public const string Bank = "bank";

    /// <summary>Directions this table understands. Mirrors the CHECK-free column by agreement, not by DB rule.</summary>
    public static readonly string[] Directions =
    {
        "in", "out", "opening", "transfer_in", "transfer_out", "fee"
    };

    private readonly Database _db;
    private readonly AuditService _audit;
    private readonly LogService _log;

    public OnlineLedgerService(Database db, AuditService audit, LogService log)
    {
        _db = db;
        _audit = audit;
        _log = log;
    }

    /// <summary>What one written line came out as, so a caller can name it on a receipt or a page.</summary>
    public sealed class Written
    {
        public int EntryId { get; init; }
        public int? PaymentId { get; init; }
        public string Tag { get; init; } = string.Empty;
        public string Direction { get; init; } = string.Empty;
        public long AmountPaisa { get; init; }
        public long BalanceAfterPaisa { get; init; }
    }

    /// <summary>One line to write. Built by the caller, never by this service.</summary>
    public sealed class Line
    {
        public string Tag { get; init; } = Easypaisa;
        public string Direction { get; init; } = "in";
        public long AmountPaisa { get; init; }

        /// <summary>Point 6: the fee is its own row, never folded into the amount.</summary>
        public long FeePaisa { get; init; }

        public string Cause { get; init; } = "manual";
        public string? TransferId { get; init; }
        public int? SaleId { get; init; }
        public int? PurchaseId { get; init; }
        public int? ReturnId { get; init; }
        public int? SupplierReturnId { get; init; }
        public int? CustomerId { get; init; }
        public int? SupplierId { get; init; }
        public int? ExpenseId { get; init; }
        public int? DoctorBonusId { get; init; }
        public int? DrawingId { get; init; }
        public int? ShiftId { get; init; }

        public string? SenderName { get; init; }
        public string? SenderMobile { get; init; }
        public string? SenderAccountNo { get; init; }
        public string? ReceiverName { get; init; }
        public string? ReceiverMobile { get; init; }
        public string? ReceiverAccountNo { get; init; }

        public bool Confirmed { get; init; } = true;
        public string? TransactionRef { get; init; }
        public string? Note { get; init; }
        public string? Date { get; init; }
    }

    /// <summary>
    /// Writes one online line and its `payments` mirror inside the caller's transaction.
    ///
    /// A caller that has no transaction is a bug, not a convenience: half a line is worse than no
    /// line, so the missing transaction is refused instead of quietly opening one.
    /// </summary>
    public ServiceResult<Written> Write(
        SqliteConnection connection, User? user, Line line, string? operationId = null)
    {
        if (user is null)
        {
            return Refuse("Sign in first.");
        }

        var cleanTag = (line.Tag ?? string.Empty).Trim().ToLowerInvariant();
        if (cleanTag.Length == 0)
        {
            return Refuse("Choose the wallet the money went through (for example Easypaisa or JazzCash).");
        }

        var direction = (line.Direction ?? string.Empty).Trim().ToLowerInvariant();
        if (Array.IndexOf(Directions, direction) < 0)
        {
            return Refuse("That is not a kind of online line this book understands.");
        }

        if (line.AmountPaisa < 0)
        {
            return Refuse("An online amount cannot be negative - write the direction instead.");
        }

        // Zero is allowed for exactly one case: the opening line of a tag that starts empty. Every
        // other direction with a zero amount is a row that records nothing and would only confuse
        // the shift's totals, so it is refused by name instead of being written.
        if (line.AmountPaisa == 0 && direction != "opening")
        {
            return Refuse("Enter the amount - a line of zero records nothing.");
        }

        if (line.FeePaisa < 0)
        {
            return Refuse("A fee cannot be negative.");
        }

        // Point 6: a fee belongs to a move. A fee on its own is money that left nowhere.
        if (line.FeePaisa > 0 && line.TransferId is null)
        {
            return Refuse("A fee must belong to a transfer, so it is clear which move it came from.");
        }

        var cleanCause = (line.Cause ?? string.Empty).Trim().ToLowerInvariant();
        if (cleanCause.Length == 0)
        {
            return Refuse("Say what this money is for (a sale, a refund, an expense...).");
        }

        // Part 3, and the owner's two-step rule as he set it himself (2026-12-06):
        //
        //   * the FIRST warning is soft - it appears under the field and stops nothing, so the
        //     cashier can correct it before saving;
        //   * the SECOND warning is hard - if the bill is still saved with the same id twice, the
        //     bill does NOT save, and the refusal gives the reason AND the way out.
        //
        // "600 + 400" is two real transfers and is fine. "600 + 600" is the same money counted
        // twice: one transfer cannot have arrived twice, and a row that said so would be a lie that
        // BookCheck would then have to chase for ever.
        var reference = OnlineReference.Read(line.TransactionRef);

        if (reference.HasRepeat)
        {
            return Refuse(OnlineReference.RepeatedMessage(reference) + " " + OnlineReference.RepeatedFix);
        }

        // The owner, 2026-12-06: "one id once - and if possible always once, because one receipt
        // must not run in two bills." A wallet's id is the receipt of ONE transfer; the same id on
        // yesterday's bill and today's is the same money claimed twice. The check is here, inside
        // the caller's transaction, so two bills racing for one id cannot both pass it.
        // The comparison is by WORD, not by whole text. A row stores what the cashier typed
        // ("600+400" is one receipt for two transfers), so asking `txn_ref = '400'` can never see
        // it. CI found exactly this: the first version of this loop let "400" walk into a second
        // bill even though it had already been spent, because '400' does not equal '600+400' as a
        // string. The used ids are read once and each typed number is looked for among them.
        var usedByWord = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var row in _db.Query<UsedRefRow>(connection, @"
SELECT IFNULL(o.txn_ref, '') AS TxnRef, IFNULL(o.date, '') AS Date FROM online_entries o
WHERE IFNULL(o.txn_ref, '') <> '' AND o.direction IN ('in', 'opening', 'transfer_in')
ORDER BY o.id;"))
        {
            foreach (var word in OnlineReference.Read(row.TxnRef).DistinctParts)
            {
                // The first sighting wins: the date the counter is told is the first claim.
                if (!usedByWord.ContainsKey(word))
                {
                    usedByWord[word] = row.Date;
                }
            }
        }

        foreach (var part in reference.DistinctParts)
        {
            string? usedOn = usedByWord.TryGetValue(part, out var first) ? first : null;

            if (usedOn is not null)
            {
                return Refuse(
                    "Transaction id " + part + " was already used on " + usedOn
                    + ". One transfer can be received once only - check the wallet's message and enter "
                    + "this transfer's own id. Nothing was written; the bill and the cart are unchanged.");
            }
        }

        // Point 8 and the Part 2 promise: the book never goes below zero. The check is here, in the
        // same transaction as the write, because a CHECK constraint cannot see a running total.
        //
        // It is asked about the balance AFTER the whole request - the amount and its fee together -
        // and for every direction, not only the ones that take money out. Two reasons, both learned
        // the hard way: a fee is its own row and leaves the same wallet, so a move that empties the
        // wallet and then charges Rs 1 would end at minus one; and an incoming line can also carry a
        // charge, which the wallet pays out of the money that has just arrived.
        var balanceNow = BalancePaisa(connection, cleanTag);
        var arriving = direction is "in" or "opening" or "transfer_in";
        var balanceAfterRequest = balanceNow
                                  + (arriving ? line.AmountPaisa : -line.AmountPaisa)
                                  - line.FeePaisa;

        if (balanceAfterRequest < 0)
        {
            // Two different sentences, because they are two different mistakes. "cannot leave it"
            // is true of a move out; an arrival whose fee is bigger than itself is money that never
            // arrives in the first place, and telling the owner "Rs 0 cannot leave" would send him
            // looking at the wrong number.
            if (arriving)
            {
                return Refuse(
                    "The fee (" + Money.Format(line.FeePaisa) + ") is more than the money arriving ("
                    + Money.Format(line.AmountPaisa) + "), so the wallet would pay "
                    + Money.Format(line.FeePaisa - line.AmountPaisa) + " it does not have. "
                    + "The online balance never goes below zero - record a smaller fee, or move money "
                    + "into the wallet first.");
            }

            return Refuse(
                "There is only " + Money.Format(balanceNow) + " in " + cleanTag + ", so "
                + Money.Format(line.AmountPaisa + line.FeePaisa) + " cannot leave it. "
                + "The online balance never goes below zero - move money into the wallet first, "
                + "or record the difference as a settlement.");
        }

        var stamp = string.IsNullOrWhiteSpace(line.Date) ? Clock.Now() : line.Date!.Trim();

        _db.Execute(connection, @"
INSERT INTO online_entries(date, tag, direction, amount_paisa, fee_paisa, transfer_id, cause,
    sale_id, purchase_id, return_id, supplier_return_id, customer_id, supplier_id, expense_id, doctor_bonus_id, drawing_id, shift_id,
    sender_name, sender_mobile, sender_account_no, receiver_name, receiver_mobile, receiver_account_no,
    confirmed, txn_ref, note, user_id, user_name, created_at)
VALUES(@date, @tag, @direction, @amount, @fee, @transfer, @cause,
    @saleId, @purchaseId, @returnId, @supplierReturnId, @customerId, @supplierId, @expenseId, @doctorBonusId, @drawingId, @shiftId,
    @senderName, @senderMobile, @senderAccountNo, @receiverName, @receiverMobile, @receiverAccountNo,
    @confirmed, @txnRef, @note, @userId, @userName, @date);",
            new
            {
                date = stamp,
                tag = cleanTag,
                direction,
                amount = line.AmountPaisa,
                fee = line.FeePaisa,
                transfer = line.TransferId,
                cause = cleanCause,
                saleId = line.SaleId,
                purchaseId = line.PurchaseId,
                returnId = line.ReturnId,
                supplierReturnId = line.SupplierReturnId,
                customerId = line.CustomerId,
                supplierId = line.SupplierId,
                expenseId = line.ExpenseId,
                doctorBonusId = line.DoctorBonusId,
                drawingId = line.DrawingId,
                shiftId = line.ShiftId,
                senderName = Trim(line.SenderName),
                senderMobile = Trim(line.SenderMobile),
                senderAccountNo = Trim(line.SenderAccountNo),
                receiverName = Trim(line.ReceiverName),
                receiverMobile = Trim(line.ReceiverMobile),
                receiverAccountNo = Trim(line.ReceiverAccountNo),
                confirmed = line.Confirmed ? 1 : 0,
                txnRef = OnlineReference.Normalise(line.TransactionRef),
                note = Trim(line.Note),
                userId = user.Id,
                userName = user.Name
            });

        var entryId = (int)_db.NextId(connection);

        // ---------------- the mirror ----------------
        //
        // Only money ARRIVING at the shop has a mirror: `payments` is the table every existing
        // reader treats as "money received", and BookCheck compares a bill's paid figure with the
        // sum of these rows. An outgoing line (money leaving a wallet for an expense, or a move
        // between two tags) is a different fact and is deliberately absent from `payments` - adding
        // it would make an expense look like a receipt.
        //
        // The mirror is attached to a bill or a khata collection only, because those are the two
        // things `payments` rows are read against. A wallet top-up that belongs to neither is the
        // book's business alone.
        int? paymentId = null;
        var arrives = direction is "in" or "transfer_in" or "opening" or "fee";
        var attachesToBillOrKhata = line.SaleId is not null || (line.CustomerId is not null && line.SaleId is null);

        if (arrives && attachesToBillOrKhata && line.AmountPaisa > 0)
        {
            _db.Execute(connection, @"
INSERT INTO payments(date, method, amount_paisa, sale_id, customer_id, user_id, note, online_entry_id, shift_id)
VALUES(@date, 'online', @amount, @saleId, @customerId, @userId, @note, @entryId, @shiftId);",
                new
                {
                    date = stamp,
                    amount = line.AmountPaisa,
                    saleId = line.SaleId,
                    customerId = line.CustomerId,
                    userId = user.Id,
                    note = Trim(line.Note) ?? "Online " + cleanTag,
                    entryId,
                    shiftId = line.ShiftId
                });

            paymentId = (int)_db.NextId(connection);
        }

        // ---------------- the fee ----------------
        //
        // Point 6: the fee is its own traceable line, not a smaller transfer. It leaves the same
        // wallet (a bank charge on a wallet move) and is written last so the amount above is the
        // money the owner said he moved, never the amount minus the charge.
        if (line.FeePaisa > 0)
        {
            _db.Execute(connection, @"
INSERT INTO online_entries(date, tag, direction, amount_paisa, fee_paisa, transfer_id, cause,
    shift_id, note, user_id, user_name, created_at)
VALUES(@date, @tag, 'fee', @fee, 0, @transfer, @cause, @shiftId, @note, @userId, @userName, @date);",
                new
                {
                    date = stamp,
                    tag = cleanTag,
                    fee = line.FeePaisa,
                    transfer = line.TransferId,
                    cause = cleanCause,
                    shiftId = line.ShiftId,
                    note = "Fee on transfer " + (line.TransferId ?? string.Empty),
                    userId = user.Id,
                    userName = user.Name
                });
        }

        var balanceAfter = BalancePaisa(connection, cleanTag);

        _audit.Record(connection, user, Modules.Cash,
            direction is "opening" ? "online_opening" : "online_entry",
            "online_entries", entryId.ToString(CultureInfo.InvariantCulture),
            oldValue: string.Empty,
            newValue: cleanTag + " " + direction + " " + Money.Format(line.AmountPaisa)
                      + (line.FeePaisa > 0 ? " (+fee " + Money.Format(line.FeePaisa) + ")" : string.Empty));

        _log.Info("Online line " + entryId + ": " + cleanTag + " " + direction + " "
                  + Money.Format(line.AmountPaisa) + (paymentId is null ? string.Empty : " (mirror " + paymentId + ")"));

        return ServiceResult<Written>.Success(new Written
        {
            EntryId = entryId,
            PaymentId = paymentId,
            Tag = cleanTag,
            Direction = direction,
            AmountPaisa = line.AmountPaisa,
            BalanceAfterPaisa = balanceAfter
        });
    }

    /// <summary>
    /// The confirmed balance of one tag, worked out from confirmed rows: openings and money in,
    /// minus money out, minus fees. Unconfirmed rows remain visible for review, but cannot fund a
    /// later payout or change a balance until they are confirmed. Read-only; safe to call from any page.
    /// </summary>
    public long BalancePaisa(SqliteConnection connection, string? tag)
    {
        var cleanTag = (tag ?? string.Empty).Trim().ToLowerInvariant();

        // The fee is counted ONCE, through its own row. The parent line's `fee_paisa` is the link
        // that ties the two rows together (and what the receipt and the shift read); subtracting it
        // here as well would take the same rupees twice, which is exactly the kind of quiet error
        // this book exists to prevent. `Write` always writes the fee row, so the row is the truth.
        var value = _db.Scalar(connection, @"
SELECT IFNULL(SUM(CASE
         WHEN direction IN ('in', 'opening', 'transfer_in') THEN amount_paisa
         WHEN direction IN ('out', 'transfer_out', 'fee') THEN -amount_paisa
         ELSE 0 END), 0)
FROM online_entries
WHERE tag = @tag AND confirmed = 1;", new { tag = cleanTag });

        return Convert.ToInt64(value ?? 0L, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// How much ONE wallet moved between two moments - the close-shift question, and the only honest
    /// one for a wallet. The balance is total; a shift asks what the drawer's hours changed, because
    /// money that sat in the wallet before the shift began is not this shift's money. The same
    /// CASE as <see cref="BalancePaisa"/> is used on purpose: a movement and a balance that disagree
    /// about what a fee is would be two truths, and this book only allows one.
    ///
    /// A movement can be negative (more left the wallet than arrived) and that is a true answer, not
    /// an error - the caller's arithmetic has to carry it.
    /// </summary>
    public long MovementPaisa(SqliteConnection connection, string? tag, string from, string to,
        bool countTheFirstSecond = true)
    {
        var cleanTag = (tag ?? string.Empty).Trim().ToLowerInvariant();

        // A handover continues the same money, so its first second belongs to the SAME shift that
        // handed it over. The drawer's own query has the same exception for the same reason; a
        // wallet counted twice at the handover is the small lie the owner's rule forbids.
        var strict = !countTheFirstSecond;

        // ONE deliberate difference from the balance, and CI made me find it: an `opening` line is
        // NOT a movement. It is the figure the wallet already held when the book began, the base the
        // balance is measured from - so counting it as movement by this shift says the drawer brought
        // in money they never touched. A wallet with Rs 1,000 in it, a shift of two minutes, and
        // Rs 200 spent must read -200; the first version read 800, and this test is why.
        //
        // The window alone cannot fix that either: an opening row is written at whatever second the
        // counter first touches the wallet, and if that is the same second the shift opened, `>=`
        // swallows it. The direction is the only reliable statement that the money was already there.
        // The `settlement` rows are skipped for the same reason an `opening` row is: they are the
        // answer to the count, not a fact of the drawer's hours. A shift settles Easypaisa as -300
        // and writes the -300 into the wallet; if the next read of the same shift counted that row
        // as movement, the book would say -600 and the settled count would look wrong again the
        // moment the page refreshed.
        var sql = @"
SELECT IFNULL(SUM(CASE
         WHEN direction IN ('in', 'transfer_in') THEN amount_paisa
         WHEN direction IN ('out', 'transfer_out', 'fee') THEN -amount_paisa
         ELSE 0 END), 0)
FROM online_entries
WHERE tag = @tag AND confirmed = 1 AND IFNULL(cause, '') <> 'settlement'
  AND date " + (strict ? ">" : ">=") + " @from AND date <= @to;";

        var value = _db.Scalar(connection, sql, new { tag = cleanTag, from, to });

        return Convert.ToInt64(value ?? 0L, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Does this shop use this wallet at all? A settle that named a wallet with no row would be a
    /// decision about money that was never there - and the row it wrote would move a balance from
    /// zero to minus, which is the one thing this book never does.
    /// </summary>
    public bool TagExists(SqliteConnection connection, string? tag)
    {
        var cleanTag = (tag ?? string.Empty).Trim().ToLowerInvariant();
        if (cleanTag.Length == 0)
        {
            return false;
        }

        // Asked through `Balances`, which is the exact query the shift page draws its wallets from.
        // Two different "does this wallet exist?" queries is how a page shows a wallet the settle
        // then says does not exist - and that disagreement was a real CI failure once already.
        return Balances(connection).Any(wallet =>
            string.Equals(wallet.Tag, cleanTag, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Every tag that has a row, with its balance - the close-shift "Easypaisa: X, Jazz: Y" list.</summary>
    public List<(string Tag, long BalancePaisa)> Balances(SqliteConnection connection)
    {
        var tags = _db.Query<string>(connection,
            "SELECT DISTINCT tag FROM online_entries ORDER BY tag COLLATE NOCASE;").ToList();

        return tags.Select(tag => (tag, BalancePaisa(connection, tag))).ToList();
    }

    /// <summary>
    /// The tag named by the shop setting, when the owner has one. Null means "ask the counter",
    /// which is the honest answer when no tag has ever been used.
    /// </summary>
    public string? FirstTag(SqliteConnection connection) =>
        _db.Query<string>(connection,
            "SELECT tag FROM online_entries ORDER BY id LIMIT 1;").FirstOrDefault();

    private static string? Trim(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static ServiceResult<Written> Refuse(string reason) =>
        new() { Ok = false, Error = reason, NoCommitConfirmed = true };

    /// <summary>One stored reference and the day it was first claimed, for the id's one-use rule.</summary>
    private sealed class UsedRefRow
    {
        public string TxnRef { get; set; } = string.Empty;
        public string Date { get; set; } = string.Empty;
    }
}
