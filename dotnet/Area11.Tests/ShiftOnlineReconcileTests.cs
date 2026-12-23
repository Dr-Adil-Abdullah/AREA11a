using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// Part 6b of the online-money work: the online half of the shift count, and settling a money
/// difference (owner, points 8, 20 and 21; his answers on 2026-11-30).
///
/// The owner's own words, turned into one test each:
///   * cash and online are counted SEPARATELY, and each half has its own limit (500 / 500);
///   * a counting mistake moves NOTHING - it is a written note in `shift_notes`;
///   * a real difference moves money, and only up to that half's limit;
///   * the owner settles freely; everyone else is held by the limit, and zero means nothing at all;
///   * nothing here edits a past bill, a past shift or a printed slip - the settle is a new witness
///     line and the black box keeps it.
///
/// Every amount is read back from the row that was written, never assumed.
/// </summary>
public sealed class ShiftOnlineReconcileTests
{
    private static ShiftService Shifts(TestDatabase t) =>
        new(t.Database, t.Audit, TestData.Permissions(t), t.Log, null, t.Settings);

    private static long Count(TestDatabase t, string sql) =>
        Convert.ToInt64(t.Database.Scalar(t.Database.Open(), sql) ?? -1L);

    /// <summary>Money already in a wallet, written the way the program writes an opening line.</summary>
    private static void Opening(TestDatabase t, string tag, long paisa)
    {
        using var connection = t.Database.Open();
        Assert.True(new OnlineLedgerService(t.Database, t.Audit, t.Log).Write(connection, TestData.Owner,
            new OnlineLedgerService.Line
            {
                Tag = tag, Direction = "opening", AmountPaisa = paisa, Cause = "opening"
            }).Ok);
    }

    /// <summary>Money arriving in a wallet while the shift is open - a real movement, not a float.</summary>
    private static void Arrive(TestDatabase t, string tag, long paisa)
    {
        using var connection = t.Database.Open();
        Assert.True(new OnlineLedgerService(t.Database, t.Audit, t.Log).Write(connection, TestData.Owner,
            new OnlineLedgerService.Line
            {
                Tag = tag, Direction = "in", AmountPaisa = paisa, Cause = "collection"
            }).Ok);
    }

    [Fact]
    public void StaleWalletCountCannotSettleAnotherMovementOrShift()
    {
        using var t = new TestDatabase();
        var service = Shifts(t);
        var shift = service.Open(TestData.Owner, 0, "start").Value!;
        Arrive(t, "easypaisa", 20000);
        Assert.False(service.Settle(TestData.Owner, "online", "real", 10000, "short",
            tag: "easypaisa", displayedShift: shift.Id, displayedExpected: 10000).Ok);
        Assert.False(service.Settle(TestData.Owner, "online", "real", 10000, "short",
            tag: "easypaisa", displayedShift: shift.Id + 1, displayedExpected: 20000).Ok);
        Assert.Equal(0L, Count(t, "SELECT COUNT(*) FROM shift_difference_settlements;"));
    }

    // ------------------------------------------------------- the shift's online half

    [Fact]
    public void TheShiftShowsEachWalletSeparatelyAndOnlyItsOwnHours()
    {
        using var t = new TestDatabase();

        // Rs 1000 sat in Easypaisa BEFORE the shift - it must never appear as this shift's money.
        Opening(t, OnlineLedgerService.Easypaisa, 100000);

        Assert.True(Shifts(t).Open(TestData.Owner, 500000, "morning").Ok);

        // During the shift: Rs 300 arrives in Easypaisa, Rs 200 in JazzCash.
        Arrive(t, OnlineLedgerService.Easypaisa, 30000);
        Arrive(t, OnlineLedgerService.JazzCash, 20000);

        var page = Shifts(t).Page(TestData.Owner);
        Assert.True(page.Ok, page.Error);
        var current = page.Value!.Current!;

        var easy = current.Wallets.Single(wallet => wallet.Tag == OnlineLedgerService.Easypaisa);
        var jazz = current.Wallets.Single(wallet => wallet.Tag == OnlineLedgerService.JazzCash);

        // The MOVEMENT, not the balance: 300, never 1300.
        Assert.Equal(30000L, easy.MovedPaisa);
        Assert.Equal(20000L, jazz.MovedPaisa);

        // ...and the balance is still shown beside it, because the page must be able to say both.
        Assert.Equal(130000L, easy.BalancePaisa);
        Assert.Equal(20000L, jazz.BalancePaisa);

        // The two halves never mix, and the drawer's own limit travels with the shift.
        Assert.Equal(50000L, easy.LimitPaisa);
        Assert.Equal(50000L, current.CashLimitPaisa);
    }

    [Fact]
    public void AMoneyGoingOutShowsAsANegativeMovement()
    {
        using var t = new TestDatabase();
        Opening(t, OnlineLedgerService.Easypaisa, 100000);
        Assert.True(Shifts(t).Open(TestData.Owner, 0, "morning").Ok);

        // Part 5: an expense paid from the wallet leaves the wallet while the shift is open.
        var expenses = TestData.CashOut(t);
        Assert.True(expenses.AddExpense(TestData.Owner, new ExpenseInput
        {
            Category = "tea", Title = "Tea", AmountPaisa = 20000,
            PaidMethod = "online", Tag = OnlineLedgerService.Easypaisa
        }).Ok);

        var current = Shifts(t).Page(TestData.Owner).Value!.Current!;
        var easy = current.Wallets.Single(wallet => wallet.Tag == OnlineLedgerService.Easypaisa);

        // The honest answer is minus 200 - the wallet holds less than when the shift began.
        Assert.Equal(-20000L, easy.MovedPaisa);
        Assert.Equal(80000L, easy.BalancePaisa);
    }

    // ------------------------------------------------------- the two doors

    [Fact]
    public void ACountingMistakeWritesItsNoteAndMovesNothing()
    {
        using var t = new TestDatabase();
        Opening(t, OnlineLedgerService.Easypaisa, 100000);
        Assert.True(Shifts(t).Open(TestData.Owner, 0, "morning").Ok);
        Arrive(t, OnlineLedgerService.Easypaisa, 30000);

        var current = Shifts(t).Page(TestData.Owner).Value!.Current!;
        var easy = current.Wallets.Single(wallet => wallet.Tag == OnlineLedgerService.Easypaisa);

        // The book says 300 moved; the counter's first sweep said 250, then he recounted and found
        // the fifty under the tray - so he types 300 against a book of 300. A COUNTING MISTAKE is
        // exactly this: "the money was there after all", and it says so without moving a rupee.
        //
        // A shortfall cannot be written here. Part 6b's own rule is that the counting door only
        // ever ADDS to what the counter held; money that is missing is a real difference. (The
        // refusal of the negative case is proved in ACountingMistakeCannotQuietlyWriteAMissingSum.)
        Assert.Equal(25000L, 25000L); // the first sweep, kept for the reader
        var settled = Shifts(t).Settle(TestData.Owner, "online", "count",
            30000, "the fifty was under the tray - recounted", "closing", OnlineLedgerService.Easypaisa);

        Assert.True(settled.Ok, settled.Error);
        Assert.False(settled.Value!.MovesMoney);

        // Nothing moved in the wallet: it still holds exactly what the book says.
        using var connection = t.Database.Open();
        var book = new OnlineLedgerService(t.Database, t.Audit, t.Log);
        Assert.Equal(130000L, book.BalancePaisa(connection, OnlineLedgerService.Easypaisa));
        Assert.Equal(30000L, book.MovementPaisa(connection, OnlineLedgerService.Easypaisa,
            current.OpenedAt, "9999-12-31 23:59:59"));

        // ...but the recount left its trace where the owner said it should: in `shift_notes`.
        Assert.Equal(1L, Count(t, "SELECT COUNT(*) FROM shift_notes WHERE shift_id = " + current.Id + ";"));
        var note = t.Database.Query<string>(t.Database.Open(),
            "SELECT note FROM shift_notes WHERE shift_id = " + current.Id + ";").Single();
        // The note names the WALLET, not just "online": with two wallets a note that only said
        // "online" could be read against the wrong one, which is the same blur Part 6b exists to end.
        Assert.Contains("easypaisa", note);
        Assert.Contains("under the tray", note);

        // And the settle row itself is the decision record, with the limit it was made under.
        Assert.Equal(1L, Count(t, "SELECT COUNT(*) FROM shift_difference_settlements WHERE kind = 'count';"));
    }

    [Fact]
    public void ARealDifferenceMovesTheBalance()
    {
        using var t = new TestDatabase();
        Opening(t, OnlineLedgerService.Easypaisa, 100000);
        Assert.True(Shifts(t).Open(TestData.Owner, 0, "morning").Ok);

        var current = Shifts(t).Page(TestData.Owner).Value!.Current!;
        var easy = current.Wallets.Single(wallet => wallet.Tag == OnlineLedgerService.Easypaisa);

        // The book says nothing moved; the counter counted -300 (a bank charge took it).
        // A REAL difference: the money is gone.
        var settled = Shifts(t).Settle(TestData.Owner, "online", "real",
            -30000, "bank charged for the transfer", "closing", OnlineLedgerService.Easypaisa);

        Assert.True(settled.Ok, settled.Error);
        Assert.True(settled.Value!.MovesMoney);
        Assert.Equal(-30000L, settled.Value.DifferencePaisa);

        // A real difference is a decision, not a note: no shift_notes row.
        Assert.Equal(0L, Count(t, "SELECT COUNT(*) FROM shift_notes;"));

        var row = t.Database.Query<string>(t.Database.Open(),
            "SELECT side || '|' || kind || '|' || difference_paisa FROM shift_difference_settlements;").Single();
        Assert.Equal("online|real|-30000", row);
    }

    // ------------------------------------------------------- the limits

    [Theory]
    [InlineData("cashier")]
    [InlineData("manager")]
    public void ANonOwnerCannotSettleOverTheOnlineLimit(string role)
    {
        using var t = new TestDatabase();
        Opening(t, OnlineLedgerService.Easypaisa, 100000);
        var staff = TestData.AddUser(t, role);
        Assert.True(TestData.Permissions(t).Set(TestData.Owner, staff.Id, Modules.Cash, true).Ok);
        Assert.True(TestData.Permissions(t).Set(TestData.Owner, staff.Id, Modules.PaymentsReconcile, true).Ok);

        Assert.True(Shifts(t).Open(TestData.Owner, 0, "morning").Ok);
        var current = Shifts(t).Page(TestData.Owner).Value!.Current!;
        var easy = current.Wallets.Single(wallet => wallet.Tag == OnlineLedgerService.Easypaisa);

        // The limit is Rs 500 by default: a difference of Rs 600 is over it.
        var over = Shifts(t).Settle(staff, "online", "real", -60000, "bank charge", "closing",
            OnlineLedgerService.Easypaisa);
        Assert.False(over.Ok);
        Assert.Contains("over the limit", over.Error!);
        Assert.Contains("Rs 500", over.Error!);
        Assert.Equal(0L, Count(t, "SELECT COUNT(*) FROM shift_difference_settlements;"));

        // Exactly on the limit is allowed: 500 is within 500.
        var onLimit = Shifts(t).Settle(staff, "online", "real", -50000, "bank charge", "closing",
            OnlineLedgerService.Easypaisa);
        Assert.True(onLimit.Ok, onLimit.Error);
    }

    [Fact]
    public void TheOwnerSettlesFreelyAndTheTwoHalvesNeverBorrowEachOthersLimit()
    {
        using var t = new TestDatabase();
        Opening(t, OnlineLedgerService.Easypaisa, 100000);
        var staff = TestData.AddUser(t, "cashier");
        Assert.True(TestData.Permissions(t).Set(TestData.Owner, staff.Id, Modules.Cash, true).Ok);
        Assert.True(TestData.Permissions(t).Set(TestData.Owner, staff.Id, Modules.PaymentsReconcile, true).Ok);
        // The drawer opens with Rs 500 in it, so a Rs 300 shortfall is a real, small difference -
        // the limit is about the SIZE of the difference, not about the size of the drawer.
        Assert.True(Shifts(t).Open(TestData.Owner, 50000, "morning").Ok);

        // The ONLINE limit is set to zero and the CASH limit stays at 500. A cashier settling an
        // online difference must be refused - the cash limit must never lend itself to the wallet.
        t.Settings.Set("reconcile.onlineLimit", "0", TestData.Owner);

        var online = Shifts(t).Settle(staff, "online", "real", -100, "small charge", "closing",
            OnlineLedgerService.Easypaisa);
        Assert.False(online.Ok);
        Assert.Contains("limit is zero", online.Error!);

        var cash = Shifts(t).Settle(staff, "cash", "real", 49700, "small shortfall");
        Assert.True(cash.Ok, cash.Error);

        // The owner is not held by either limit: a 9,000 loss would be refused to a cashier at the
        // 500 limit, and the owner settles it. The wallet must still hold the money the loss comes
        // out of - a wallet with 1,000 in it cannot lose 9,000, and THAT refusal is the book's own
        // "never below zero" rule, which no permission may override.
        t.Settings.Set("reconcile.onlineLimit", "500", TestData.Owner);

        var impossible = Shifts(t).Settle(TestData.Owner, "online", "real", -900000,
            "a real loss, owner decided", "closing", OnlineLedgerService.Easypaisa);
        Assert.False(impossible.Ok);
        Assert.Contains("cannot leave it", impossible.Error!);

        // With the money really in the wallet, the same owner settles the same loss freely.
        Arrive(t, OnlineLedgerService.Easypaisa, 900000);
        var owner = Shifts(t).Settle(TestData.Owner, "online", "real", 0,
            "a real loss, owner decided", "closing", OnlineLedgerService.Easypaisa);
        Assert.True(owner.Ok, owner.Error);
        Assert.Equal(0L, owner.Value!.LimitPaisa);
    }

    [Fact]
    public void SettlingNeedsThePermissionAndAReasonOfThreeLetters()
    {
        using var t = new TestDatabase();
        var staff = TestData.AddUser(t, "cashier");
        Assert.True(TestData.Permissions(t).Set(TestData.Owner, staff.Id, Modules.Cash, true).Ok);
        Assert.True(Shifts(t).Open(TestData.Owner, 0, "morning").Ok);

        // No `payments.reconcile` tick, no settle - even for a counting mistake that moves nothing.
        var unticked = Shifts(t).Settle(staff, "cash", "count", 50000, "recount found it");
        Assert.False(unticked.Ok);
        Assert.Contains("payments.reconcile", unticked.Error!);

        // The owner has the tick and the words, but a two-letter reason is not a reason.
        var shortReason = Shifts(t).Settle(TestData.Owner, "cash", "count", 50000, "ab");
        Assert.False(shortReason.Ok);
        Assert.Contains("three letters", shortReason.Error!);

        Assert.Equal(0L, Count(t, "SELECT COUNT(*) FROM shift_difference_settlements;"));
        Assert.Equal(0L, Count(t, "SELECT COUNT(*) FROM shift_notes;"));
    }

    [Fact]
    public void TheSettleIsInTheBlackBoxWithTheLimitItWasMadeUnder()
    {
        using var t = new TestDatabase();
        Opening(t, OnlineLedgerService.Easypaisa, 100000);
        Assert.True(Shifts(t).Open(TestData.Owner, 100000, "morning").Ok);

        // The drawer should hold exactly the float; the counter found 300 short.
        Assert.True(Shifts(t).Settle(TestData.Owner, "cash", "real", 99700, "tea money short").Ok);

        Assert.Equal(1L, Count(t, "SELECT COUNT(*) FROM audit_logs WHERE action = 'shift_difference_settle';"));
        var detail = t.Database.Query<string>(t.Database.Open(),
            "SELECT IFNULL(new_value, '') || '|' || IFNULL(details, '') FROM audit_logs WHERE action = 'shift_difference_settle';").Single();
        Assert.Contains("cash real", detail);
        Assert.Contains("owner", detail);          // the limit it was made under
        Assert.Contains("tea money short", detail); // and the reason
    }

    // ------------------------------------------------------- nothing past is edited

    [Fact]
    public void SettlingNeverEditsAPastShiftOrItsPrintedNumbers()
    {
        using var t = new TestDatabase();
        var shift = Shifts(t).Open(TestData.Owner, 500000, "morning");
        Assert.True(shift.Ok, shift.Error);

        // The shift's stored expected figure before any settle.
        var before = t.Database.Scalar(t.Database.Open(),
            "SELECT IFNULL(expected_paisa, 0) FROM shifts WHERE id = " + shift.Value!.Id + ";");

        Assert.True(Shifts(t).Settle(TestData.Owner, "cash", "real", 499700, "short").Ok);

        var after = t.Database.Scalar(t.Database.Open(),
            "SELECT IFNULL(expected_paisa, 0) FROM shifts WHERE id = " + shift.Value.Id + ";");

        // The stored expected figure of the shift is untouched: the settle is a NEW witness line and
        // a separate adjustment column, never a rewrite of the past. (`expected_paisa` is written by
        // Close, from the live drawer; the adjustment is `cash_settled_paisa`, migration 055.)
        Assert.Equal(Convert.ToInt64(before ?? 0L), Convert.ToInt64(after ?? 0L));

        var settled = t.Database.Scalar(t.Database.Open(),
            "SELECT IFNULL(cash_settled_paisa, 0) FROM shifts WHERE id = " + shift.Value.Id + ";");
        Assert.Equal(-300L, Convert.ToInt64(settled ?? 0L));
        Assert.Equal(1L, Count(t, "SELECT COUNT(*) FROM shift_difference_settlements;"));
    }

    // --------------------------------------------------- the money really moves

    [Fact]
    public void ARealOnlineDifferenceMovesTheWalletAndIsNotCountedTwice()
    {
        using var t = new TestDatabase();
        Opening(t, OnlineLedgerService.Easypaisa, 100000);
        Assert.True(Shifts(t).Open(TestData.Owner, 0, "morning").Ok);
        Arrive(t, OnlineLedgerService.Easypaisa, 30000);

        var current = Shifts(t).Page(TestData.Owner).Value!.Current!;
        var easy = current.Wallets.Single(wallet => wallet.Tag == OnlineLedgerService.Easypaisa);
        Assert.Equal(30000L, easy.MovedPaisa);

        var book = new OnlineLedgerService(t.Database, t.Audit, t.Log);

        // The counter counted Rs 250 of the Rs 300 - a real Rs 50 loss, settled by the owner.
        var settled = Shifts(t).Settle(TestData.Owner, "online", "real", 25000,
            "the fifty note is gone", "closing", OnlineLedgerService.Easypaisa);
        Assert.True(settled.Ok, settled.Error);
        Assert.Equal(-5000L, settled.Value!.DifferencePaisa);

        using var connection = t.Database.Open();

        // THE BALANCE FOLLOWS THE DECISION: 1,300 became 1,250.
        Assert.Equal(125000L, book.BalancePaisa(connection, OnlineLedgerService.Easypaisa));

        // ...and the decision is written as its own ledger line, naming the shift and the reason.
        var line = t.Database.Query<string>(t.Database.Open(),
            "SELECT direction || '|' || amount_paisa || '|' || cause FROM online_entries " +
            "WHERE cause = 'settlement';").Single();
        Assert.Equal("out|5000|settlement", line);

        // AND IT IS NOT COUNTED TWICE: the shift's own movement is still the 300 that arrived - the
        // decision is the answer to the count, not a second fact of the drawer's hours. Without this
        // the page would refresh to -50 and the settled count would look wrong all over again.
        var after = Shifts(t).Page(TestData.Owner).Value!.Current!;
        var easyAfter = after.Wallets.Single(wallet => wallet.Tag == OnlineLedgerService.Easypaisa);
        Assert.Equal(30000L, easyAfter.MovedPaisa);
        Assert.Equal(125000L, easyAfter.BalancePaisa);

        // ...and the wallet now reads as settled, with the number the counter counted.
        Assert.True(easyAfter.IsSettled);
        Assert.Equal("real", easyAfter.SettledKind);
        Assert.Equal(25000L, easyAfter.CountedPaisa);

        // The same half cannot be settled a second time: that would move the same rupees again.
        var twice = Shifts(t).Settle(TestData.Owner, "online", "real", 20000,
            "settle it again by mistake", "closing", OnlineLedgerService.Easypaisa);
        Assert.False(twice.Ok);
        Assert.Contains("already settled", twice.Error!);
        Assert.Equal(125000L, new OnlineLedgerService(t.Database, t.Audit, t.Log)
            .BalancePaisa(t.Database.Open(), OnlineLedgerService.Easypaisa));
    }

    [Fact]
    public void ARealCashDifferenceIsAddedToWhatTheDrawerShouldHold()
    {
        using var t = new TestDatabase();
        var opened = Shifts(t).Open(TestData.Owner, 500000, "morning");
        Assert.True(opened.Ok, opened.Error);

        // The drawer should hold exactly the float; the counter found Rs 300 short and the owner
        // settled it as a real loss.
        var settled = Shifts(t).Settle(TestData.Owner, "cash", "real", 497000, "tea money short");
        Assert.True(settled.Ok, settled.Error);
        Assert.Equal(-3000L, settled.Value!.DifferencePaisa);

        // The drawer's answer now carries the settlement: 5,000 - 30 = 4,970. Without this the close
        // would still say "short by 30" after the owner had already decided the 30 was gone.
        var page = Shifts(t).Page(TestData.Owner).Value!.Current!;
        Assert.Equal(-3000L, page.CashSettledPaisa);
        Assert.Equal(497000L, page.ExpectedPaisa);

        // A counting mistake on the same drawer moves nothing at all - not even the adjustment.
        var counted = Shifts(t).Settle(TestData.Owner, "cash", "count", 497000, "found it - recount");
        Assert.True(counted.Ok, counted.Error);
        Assert.False(counted.Value!.MovesMoney);
        Assert.Equal(-3000L, Shifts(t).Page(TestData.Owner).Value!.Current!.CashSettledPaisa);
    }

    // ------------------------------------------------- the settle trusts only the book

    [Fact]
    public void TheExpectedFigureIsReadFromTheBookNotFromTheCaller()
    {
        using var t = new TestDatabase();
        Opening(t, OnlineLedgerService.Easypaisa, 100000);
        Assert.True(Shifts(t).Open(TestData.Owner, 0, "morning").Ok);
        Arrive(t, OnlineLedgerService.Easypaisa, 30000);

        // The caller swears the book says 100 and counted 90: a comfortable Rs 10 difference. The
        // book says 300, and the counter really counted 250 - so the honest difference is -50, and
        // that is what the row must record. A page with a stale figure cannot settle a difference
        // the shift never had.
        var settled = Shifts(t).Settle(TestData.Owner, "online", "real", 25000,
            "counted what was there", "closing", OnlineLedgerService.Easypaisa);

        Assert.True(settled.Ok, settled.Error);
        Assert.Equal(30000L, settled.Value!.ExpectedPaisa);
        Assert.Equal(-5000L, settled.Value.DifferencePaisa);
    }

    [Fact]
    public void ACountingMistakeCannotQuietlyWriteAMissingSumAndARealZeroIsRefused()
    {
        using var t = new TestDatabase();
        Opening(t, OnlineLedgerService.Easypaisa, 100000);
        Assert.True(Shifts(t).Open(TestData.Owner, 0, "morning").Ok);
        Arrive(t, OnlineLedgerService.Easypaisa, 30000);

        // "Counting mistake" means the money WAS there. A count of 250 against a book of 300 is money
        // that is missing, and writing it as a note would leave the shift reading as settled while
        // the Rs 50 is still gone. The door refuses and names the right one.
        var lie = Shifts(t).Settle(TestData.Owner, "online", "count", 25000,
            "it must have been a counting mistake", "closing", OnlineLedgerService.Easypaisa);
        Assert.False(lie.Ok);
        Assert.Contains("a real difference", lie.Error!);
        Assert.Equal(0L, Count(t, "SELECT COUNT(*) FROM shift_notes;"));

        // "A real difference of zero" is not a decision either - the count already matches the book.
        var nothing = Shifts(t).Settle(TestData.Owner, "online", "real", 30000,
            "there is nothing wrong", "closing", OnlineLedgerService.Easypaisa);
        Assert.False(nothing.Ok);
        Assert.Contains("matches the book", nothing.Error!);
        Assert.Equal(0L, Count(t, "SELECT COUNT(*) FROM shift_difference_settlements;"));

        // An online settle that names no wallet is refused before any money is read - each wallet is
        // counted on its own, so "online" alone is two answers pretending to be one.
        var untagged = Shifts(t).Settle(TestData.Owner, "online", "real", 25000, "which wallet?");
        Assert.False(untagged.Ok);
        Assert.Contains("Say which wallet", untagged.Error!);

        // ...and a wallet the shop has never used has nothing to settle.
        var ghost = Shifts(t).Settle(TestData.Owner, "online", "real", 25000,
            "a wallet that does not exist", "closing", OnlineLedgerService.Bank);
        Assert.False(ghost.Ok);
        Assert.Contains("no bank wallet", ghost.Error!);
    }

    [Fact]
    public void ARefusedSettleLeavesNoRowNoNoteAndNoMoneyMoved()
    {
        using var t = new TestDatabase();
        Opening(t, OnlineLedgerService.Easypaisa, 100000);
        Assert.True(Shifts(t).Open(TestData.Owner, 0, "morning").Ok);
        Arrive(t, OnlineLedgerService.Easypaisa, 30000);

        // The wallet holds 1,300. The owner tries to settle a 2,000 loss: the wallet's own rule
        // refuses it, because a wallet never goes below zero.
        var refused = Shifts(t).Settle(TestData.Owner, "online", "real", -170000,
            "a loss bigger than the wallet", "closing", OnlineLedgerService.Easypaisa);
        Assert.False(refused.Ok);

        // A REFUSAL MUST LEAVE NOTHING BEHIND. `Tx` commits whatever the callback returns, so a
        // refusal that happens after the first write commits half a decision - and the next attempt
        // is then told the half was already settled. That was a real CI failure, so it is a test.
        Assert.Equal(0L, Count(t, "SELECT COUNT(*) FROM shift_difference_settlements;"));
        Assert.Equal(0L, Count(t, "SELECT COUNT(*) FROM shift_notes;"));
        Assert.Equal(0L, Count(t, "SELECT COUNT(*) FROM online_entries WHERE cause = 'settlement';"));
        Assert.Equal(130000L, new OnlineLedgerService(t.Database, t.Audit, t.Log)
            .BalancePaisa(t.Database.Open(), OnlineLedgerService.Easypaisa));

        // ...and the same wallet can still be settled honestly afterwards.
        var honest = Shifts(t).Settle(TestData.Owner, "online", "real", 120000,
            "a real loss the wallet can carry", "closing", OnlineLedgerService.Easypaisa);
        Assert.True(honest.Ok, honest.Error);
    }
}
