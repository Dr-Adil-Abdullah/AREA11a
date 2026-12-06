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

        // The counter counted 250 against a book that says 300: a difference of -50. The owner
        // recounts, finds the missing note, and says it was a COUNTING MISTAKE.
        var settled = Shifts(t).Settle(TestData.Owner, "online", "count",
            easy.MovedPaisa, 25000, "the fifty was under the tray - recounted");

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
        Assert.Contains("online", note);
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
            easy.MovedPaisa, -30000, "bank charged for the transfer");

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

    [Fact]
    public void ANonOwnerCannotSettleOverTheOnlineLimit()
    {
        using var t = new TestDatabase();
        Opening(t, OnlineLedgerService.Easypaisa, 100000);
        var staff = TestData.AddUser(t, "cashier");
        Assert.True(TestData.Permissions(t).Set(TestData.Owner, staff.Id, Modules.Cash, true).Ok);
        Assert.True(TestData.Permissions(t).Set(TestData.Owner, staff.Id, Modules.PaymentsReconcile, true).Ok);

        Assert.True(Shifts(t).Open(TestData.Owner, 0, "morning").Ok);
        var current = Shifts(t).Page(TestData.Owner).Value!.Current!;
        var easy = current.Wallets.Single(wallet => wallet.Tag == OnlineLedgerService.Easypaisa);

        // The limit is Rs 500 by default: a difference of Rs 600 is over it.
        var over = Shifts(t).Settle(staff, "online", "real", easy.MovedPaisa, -60000, "bank charge");
        Assert.False(over.Ok);
        Assert.Contains("over the limit", over.Error!);
        Assert.Contains("Rs 500", over.Error!);
        Assert.Equal(0L, Count(t, "SELECT COUNT(*) FROM shift_difference_settlements;"));

        // Exactly on the limit is allowed: 500 is within 500.
        var onLimit = Shifts(t).Settle(staff, "online", "real", easy.MovedPaisa, -50000, "bank charge");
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
        Assert.True(Shifts(t).Open(TestData.Owner, 0, "morning").Ok);

        // The ONLINE limit is set to zero and the CASH limit stays at 500. A cashier settling an
        // online difference must be refused - the cash limit must never lend itself to the wallet.
        t.Settings.Set("reconcile.onlineLimit", "0", TestData.Owner);

        var online = Shifts(t).Settle(staff, "online", "real", 0, -100, "small charge");
        Assert.False(online.Ok);
        Assert.Contains("limit is zero", online.Error!);

        var cash = Shifts(t).Settle(staff, "cash", "real", 50000, 49700, "small shortfall");
        Assert.True(cash.Ok, cash.Error);

        // The owner is not held by either limit.
        t.Settings.Set("reconcile.onlineLimit", "500", TestData.Owner);
        var owner = Shifts(t).Settle(TestData.Owner, "online", "real", 0, -900000, "a real loss, owner decided");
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
        var unticked = Shifts(t).Settle(staff, "cash", "count", 50000, 50000, "recount found it");
        Assert.False(unticked.Ok);
        Assert.Contains("payments.reconcile", unticked.Error!);

        // The owner has the tick and the words, but a two-letter reason is not a reason.
        var shortReason = Shifts(t).Settle(TestData.Owner, "cash", "count", 50000, 50000, "ab");
        Assert.False(shortReason.Ok);
        Assert.Contains("three letters", shortReason.Error!);

        Assert.Equal(0L, Count(t, "SELECT COUNT(*) FROM shift_difference_settlements;"));
        Assert.Equal(0L, Count(t, "SELECT COUNT(*) FROM shift_notes;"));
    }

    [Fact]
    public void TheSettleIsInTheBlackBoxWithTheLimitItWasMadeUnder()
    {
        using var t = new TestDatabase();
        Assert.True(Shifts(t).Open(TestData.Owner, 0, "morning").Ok);

        Assert.True(Shifts(t).Settle(TestData.Owner, "cash", "real", 100000, 99700, "tea money short").Ok);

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

        Assert.True(Shifts(t).Settle(TestData.Owner, "cash", "real", 500000, 499700, "short").Ok);

        var after = t.Database.Scalar(t.Database.Open(),
            "SELECT IFNULL(expected_paisa, 0) FROM shifts WHERE id = " + shift.Value.Id + ";");

        // The shift row is untouched: the settle is a NEW witness line, never an edit of the past.
        Assert.Equal(Convert.ToInt64(before ?? 0L), Convert.ToInt64(after ?? 0L));
        Assert.Equal(1L, Count(t, "SELECT COUNT(*) FROM shift_difference_settlements;"));
    }
}
