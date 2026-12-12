using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// Part 1 of the online-money work: the schema and the rules the owner fixed on 2026-12-06.
///
/// These tests are the receipt for his decisions, one test per promise, so a later change that
/// quietly breaks one of them fails here by name instead of being found at the counter. They read
/// the schema the same way the program does (a fresh, fully migrated database) and they never
/// assume a number: every amount is read back from the row that was written.
///
/// The four promises this file protects above all:
///   * the online book is the single home and has NO stored balance (a second truth is a lie);
///   * migration 030's difference contract still holds: a zero difference can never live there,
///     which is exactly why `shift_notes` exists;
///   * the two new settings start at the values the owner chose (500 rupees, and blocking on);
///   * every new permission has words, is never handed out by rank, and the owner is never locked out.
/// </summary>
public sealed class OnlineMoneyFoundationTests
{
    private static long Scalar(TestDatabase t, string sql, object? parameters = null) =>
        Convert.ToInt64(t.Database.Scalar(t.Database.Open(), sql, parameters) ?? -1L);

    // ---------------------------- the online book ----------------------------

    [Fact]
    public void OnlineBook_IsTheSingleHomeAndStoresNoBalance()
    {
        using var test = new TestDatabase();
        using var connection = test.Database.Open();

        var columns = test.Database.Query<string>(connection, "SELECT name FROM pragma_table_info('online_entries');")
            .ToList();

        // The owner's rule: the balance is worked out from the entries every time. A stored
        // `balance` column would be a second truth and is refused here by name.
        Assert.DoesNotContain("balance", columns);
        Assert.DoesNotContain("balance_paisa", columns);

        // The parts every entry needs to be traceable on its own.
        foreach (var required in new[]
                 {
                     "tag", "direction", "amount_paisa", "fee_paisa", "transfer_id", "cause",
                     "shift_id", "sender_mobile", "sender_account_no", "receiver_mobile",
                     "receiver_account_no", "confirmed"
                 })
        {
            Assert.Contains(required, columns);
        }
    }

    [Fact]
    public void OnlineBook_KeepsTheTwoHalvesOfATagTransferTogetherWithTheFeeApart()
    {
        // Owner, point 6: "a transfer of 10,000 with a fee of 50 is its own line, so the whole
        // amount is traceable." Both halves share one transfer_id; the fee does not hide inside
        // either amount.
        using var test = new TestDatabase();

        // One statement per call: Database.Execute refuses a batch, which is itself the safety rule
        // that keeps a half-run write from landing (each call is its own transaction boundary).
        using (var connection = test.Database.Open())
        {
            test.Database.Execute(connection,
                "INSERT INTO online_entries(date, tag, direction, amount_paisa, fee_paisa, transfer_id, cause, note) VALUES('2026-12-06 10:00:00', 'easypaisa', 'transfer_out', 1000000, 5000, 'T-1', 'transfer', 'to jazzcash');");

            test.Database.Execute(connection,
                "INSERT INTO online_entries(date, tag, direction, amount_paisa, fee_paisa, transfer_id, cause, note) VALUES('2026-12-06 10:00:00', 'jazzcash', 'transfer_in', 1000000, 0, 'T-1', 'transfer', 'from easypaisa');");
        }

        using var read = test.Database.Open();
        Assert.Equal(2L, Scalar(test, "SELECT COUNT(1) FROM online_entries WHERE transfer_id = 'T-1';"));

        // The fee, summed over both halves: the out-half carries the 50 and the in-half carries 0,
        // so a fee written twice would show here as 10,000 instead of 5,000.
        Assert.Equal(5000L, Scalar(test, "SELECT SUM(fee_paisa) FROM online_entries WHERE transfer_id = 'T-1';"));

        // The amount is asserted PER HALF, never as a sum over the pair: 1,000,000 leaves one tag
        // and 1,000,000 arrives on the other, so SUM over the two rows is 2,000,000 and says
        // nothing about whether the move was the size the owner asked for. (This assertion used to
        // read `SUM(...) == 1000000` and was wrong from the first run - the failure was blamed on
        // ordering before the message was actually read.)
        Assert.Equal(1000000L, Scalar(test,
            "SELECT amount_paisa FROM online_entries WHERE transfer_id = 'T-1' AND direction = 'transfer_out';"));
        Assert.Equal(1000000L, Scalar(test,
            "SELECT amount_paisa FROM online_entries WHERE transfer_id = 'T-1' AND direction = 'transfer_in';"));

        // The two halves must be able to sit on different tags - that is the whole point of a move.
        // Each half is asked for by name, never by position: 'transfer_in' sorts before
        // 'transfer_out' alphabetically, so an assertion that reads a list by index is describing
        // SQLite's ORDER BY, not the owner's rule. (Dapper does not fill a tuple, so the two rows are
        // read as small typed rows instead.)
        var halves = test.Database.Query<TransferHalf>(read,
            "SELECT direction AS Direction, tag AS Tag FROM online_entries WHERE transfer_id = 'T-1';").ToList();

        Assert.Equal(2, halves.Count);
        Assert.Equal("easypaisa", halves.Single(half => half.Direction == "transfer_out").Tag);
        Assert.Equal("jazzcash", halves.Single(half => half.Direction == "transfer_in").Tag);
    }

    [Fact]
    public void OnlineBook_MirrorsIntoPaymentsWithOneLink()
    {
        // The Part-2 design: the online book is the home, but the row the rest of the program
        // already reads (`payments`) still exists and points back. An old cash payment keeps a
        // NULL link forever - nothing about an existing bill changes.
        using var test = new TestDatabase();

        using (var connection = test.Database.Open())
        {
            test.Database.Execute(connection,
                "INSERT INTO online_entries(date, tag, direction, amount_paisa, cause) VALUES('2026-12-06', 'bank', 'in', 50000, 'sale');");

            test.Database.Execute(connection,
                "INSERT INTO payments(date, method, amount_paisa, online_entry_id) VALUES('2026-12-06', 'online', 50000, (SELECT id FROM online_entries ORDER BY id DESC LIMIT 1));");

            test.Database.Execute(connection,
                "INSERT INTO payments(date, method, amount_paisa) VALUES('2026-12-06', 'cash', 30000);");
        }

        using var read = test.Database.Open();

        Assert.Equal(50000L, Scalar(test, @"
SELECT p.amount_paisa FROM payments p JOIN online_entries o ON o.id = p.online_entry_id
WHERE p.method = 'online';"));

        Assert.Equal(1L, Scalar(test, "SELECT COUNT(1) FROM payments WHERE method = 'cash' AND online_entry_id IS NULL;"));
    }

    // --------------------- the difference contract (points 8, 20) ---------------------

    [Fact]
    public void DifferenceContract_StillRefusesAZeroDifference()
    {
        // Migration 030's CHECK is deliberate and is NOT relaxed by Part 1. A "counting mistake
        // that a recount explained" ends up at zero, and a zero can never be a money difference -
        // which is exactly why the owner asked for `shift_notes` as the separate witness.
        using var test = new TestDatabase();

        using (var connection = test.Database.Open())
        {
            test.Database.Execute(connection,
                "INSERT INTO shifts(user_id, opened_at, status) VALUES(1, '2026-12-06 09:00:00', 'open');");
        }

        using var write = test.Database.Open();

        var refused = Assert.ThrowsAny<Exception>(() => test.Database.Execute(write, @"
INSERT INTO shift_discrepancies(shift_id, stage, expected_paisa, counted_paisa, difference_paisa, reason)
VALUES((SELECT id FROM shifts ORDER BY id LIMIT 1), 'closing', 100000, 100000, 0, 'no difference');"));

        Assert.Contains("CHECK", refused.Message);
    }

    [Fact]
    public void DifferenceContract_KeepsTheReasonAndTheArithmetic()
    {
        using var test = new TestDatabase();

        using (var connection = test.Database.Open())
        {
            test.Database.Execute(connection,
                "INSERT INTO shifts(user_id, opened_at, status) VALUES(1, '2026-12-06 09:00:00', 'open');");
        }

        var shiftId = Scalar(test, "SELECT id FROM shifts ORDER BY id LIMIT 1;");

        // The arithmetic must still be `difference = counted - expected`: a row that does not add
        // up is refused, so a hand-written or mis-mapped number can never become a witness.
        using (var refusedWrite = test.Database.Open())
        {
            Assert.ThrowsAny<Exception>(() => test.Database.Execute(refusedWrite, @"
INSERT INTO shift_discrepancies(shift_id, stage, expected_paisa, counted_paisa, difference_paisa, reason)
VALUES(@shift, 'closing', 100000, 90000, 100000, 'wrong arithmetic');", new { shift = shiftId }));

            Assert.ThrowsAny<Exception>(() => test.Database.Execute(refusedWrite, @"
INSERT INTO shift_discrepancies(shift_id, stage, expected_paisa, counted_paisa, difference_paisa, reason)
VALUES(@shift, 'opening', 100000, 99500, -500, '  ');", new { shift = shiftId }));
        }

        // A real shortage of 100 rupees: expected 1,000, counted 900. Untouched 030 contract.
        using (var write = test.Database.Open())
        {
            test.Database.Execute(write, @"
INSERT INTO shift_discrepancies(shift_id, stage, expected_paisa, counted_paisa, difference_paisa, reason)
VALUES(@shift, 'closing', 100000, 90000, -10000, 'short by 100');", new { shift = shiftId });
        }

        Assert.Equal(-10000L, Scalar(test, "SELECT difference_paisa FROM shift_discrepancies LIMIT 1;"));
    }

    [Fact]
    public void ShiftNotes_AcceptTheZeroDifferenceThatTheMoneyTableCannotHold()
    {
        // Owner, point 20: a recount that found the missing note under the tray changes no money,
        // so it needs a witness row that DOES allow zero - and it must still demand a real reason.
        using var test = new TestDatabase();

        using (var connection = test.Database.Open())
        {
            test.Database.Execute(connection,
                "INSERT INTO shifts(user_id, opened_at, status) VALUES(1, '2026-12-06 09:00:00', 'open');");
        }

        var shiftId = Scalar(test, "SELECT id FROM shifts ORDER BY id LIMIT 1;");

        using (var write = test.Database.Open())
        {
            test.Database.Execute(write, @"
INSERT INTO shift_notes(shift_id, stage, expected_paisa, counted_paisa, note, user_name)
VALUES(@shift, 'online', 100000, 100000, 'recounted: the 100 note was under the tray', 'Cashier');",
                new { shift = shiftId });

            // Same rule as the money table: no reason, no row.
            Assert.ThrowsAny<Exception>(() => test.Database.Execute(write, @"
INSERT INTO shift_notes(shift_id, stage, expected_paisa, counted_paisa, note)
VALUES(@shift, 'online', 0, 0, '  ');", new { shift = shiftId }));
        }

        Assert.Equal(1L, Scalar(test, "SELECT COUNT(1) FROM shift_notes WHERE shift_id = " + shiftId + ";"));
        Assert.Equal(0L, Scalar(test, "SELECT expected_paisa - counted_paisa FROM shift_notes LIMIT 1;"));
    }


    [Fact]
    public void SettlementKinds_AreTheirOwnRecordSo030IsUntouched()
    {
        // Owner, points 8 and 20. The first design added `kind` to `shift_discrepancies`; the
        // Windows CI proved a migration numbered after 050 cannot touch a 030 table at all (an
        // old-shop fixture runs the 050s BEFORE 030 exists). So the settlement is its own table
        // and 030's contract is not "kept" - it is untouched, which is a stronger promise.
        using var test = new TestDatabase();

        using (var connection = test.Database.Open())
        {
            test.Database.Execute(connection,
                "INSERT INTO shifts(user_id, opened_at, status) VALUES(1, '2026-12-06 09:00:00', 'open');");
        }

        var shiftId = Scalar(test, "SELECT id FROM shifts ORDER BY id LIMIT 1;");

        using (var write = test.Database.Open())
        {
            // A counting mistake that ended at zero: no money changed, and the row may say so.
            test.Database.Execute(write, @"
INSERT INTO shift_difference_settlements(shift_id, stage, side, kind, expected_paisa, counted_paisa,
    difference_paisa, limit_paisa, reason, user_name)
VALUES(@shift, 'closing', 'online', 'count', 100000, 100000, 0, 50000, 'recounted: note was under the tray', 'Cashier');",
                new { shift = shiftId });

            // A real cash shortage: the balance follows it, and it names WHICH half it was.
            test.Database.Execute(write, @"
INSERT INTO shift_difference_settlements(shift_id, stage, side, kind, expected_paisa, counted_paisa,
    difference_paisa, limit_paisa, reason, user_name)
VALUES(@shift, 'closing', 'cash', 'real', 100000, 90000, -10000, 50000, 'bank fee on the transfer', 'Cashier');",
                new { shift = shiftId });

            // The two kinds are the only ones, the two sides are the only ones, and a difference
            // that does not add up cannot be written as if it did.
            Assert.ThrowsAny<Exception>(() => test.Database.Execute(write, @"
INSERT INTO shift_difference_settlements(shift_id, stage, side, kind, expected_paisa, counted_paisa,
    difference_paisa, reason) VALUES(@shift, 'closing', 'card', 'real', 1, 2, 1, 'no such side');",
                new { shift = shiftId }));

            Assert.ThrowsAny<Exception>(() => test.Database.Execute(write, @"
INSERT INTO shift_difference_settlements(shift_id, stage, side, kind, expected_paisa, counted_paisa,
    difference_paisa, reason) VALUES(@shift, 'closing', 'cash', 'maybe', 1, 2, 1, 'no such kind');",
                new { shift = shiftId }));

            Assert.ThrowsAny<Exception>(() => test.Database.Execute(write, @"
INSERT INTO shift_difference_settlements(shift_id, stage, side, kind, expected_paisa, counted_paisa,
    difference_paisa, reason) VALUES(@shift, 'closing', 'cash', 'real', 100000, 90000, 12345, 'bad arithmetic');",
                new { shift = shiftId }));
        }

        Assert.Equal(2L, Scalar(test, "SELECT COUNT(1) FROM shift_difference_settlements;"));
        Assert.Equal(0L, Scalar(test, "SELECT COUNT(1) FROM shift_discrepancies;"));
        Assert.Equal("count", ScalarAsText(test, "SELECT kind FROM shift_difference_settlements WHERE difference_paisa = 0;"));
        Assert.Equal("cash", ScalarAsText(test, "SELECT side FROM shift_difference_settlements WHERE difference_paisa <> 0;"));
    }

    // ------------------------------ spending method ------------------------------

    [Fact]
    public void SpendingMethod_IsNewAndTheOldDrawingTypeIsUntouched()
    {
        // Owner, point 7: `owner_drawings.type` means cash|goods (money vs goods) and must not be
        // re-purposed; the METHOD is the new column. An expense defaults to cash so an old row
        // keeps leaving the drawer exactly as it did before this migration.
        using var test = new TestDatabase();
        using var connection = test.Database.Open();

        var expenseColumns = test.Database.Query<string>(connection, "SELECT name FROM pragma_table_info('expenses');").ToList();
        var drawingColumns = test.Database.Query<string>(connection, "SELECT name FROM pragma_table_info('owner_drawings');").ToList();

        Assert.Contains("paid_method", expenseColumns);
        Assert.Contains("paid_method", drawingColumns);

        // The old type column is still there and still means money/goods.
        Assert.Contains("type", drawingColumns);

        test.Database.Execute(connection, "INSERT INTO expenses(date, title, amount_paisa) VALUES('2026-12-06', 'tea', 5000);");
        Assert.Equal("cash", ScalarAsText(test, "SELECT paid_method FROM expenses LIMIT 1;"));

        // A goods drawing has no method at all - nothing was paid, so NULL is the honest answer
        // and it must stay NULL instead of pretending to be cash.
        test.Database.Execute(connection, "INSERT INTO owner_drawings(date, type, amount_paisa) VALUES('2026-12-06', 'goods', 20000);");
        Assert.Equal(1L, Scalar(test, "SELECT COUNT(1) FROM owner_drawings WHERE paid_method IS NULL;"));
        Assert.Equal(0L, Scalar(test, "SELECT COUNT(1) FROM owner_drawings WHERE paid_method = 'cash';"));
    }

    [Fact]
    public void RefundMethod_IsNewAndTheDrawerAmountIsUntouched()
    {
        // Owner, point 7: `cash_refund_paisa` already means "money that really left the drawer" and
        // is not re-defined. The new pair answers the question it could not: the customer took the
        // money on the wallet instead, so the drawer must not move.
        using var test = new TestDatabase();
        using var connection = test.Database.Open();

        var columns = test.Database.Query<string>(connection, "SELECT name FROM pragma_table_info('sale_returns');").ToList();

        Assert.Contains("cash_refund_paisa", columns);
        Assert.Contains("online_refund_paisa", columns);
        Assert.Contains("refund_method", columns);

        // The meaningful half: the new amount starts at zero on every existing return, so an old
        // refund keeps paying out of the drawer exactly as it did before this migration, and the
        // method stays unset until a person chooses it at refund time.
        var defaults = test.Database.Query<(string Name, string? Value)>(connection,
            "SELECT name, dflt_value FROM pragma_table_info('sale_returns') WHERE name IN ('online_refund_paisa','refund_method');")
            .ToDictionary(row => row.Name, row => row.Value, StringComparer.Ordinal);

        Assert.Equal("0", defaults["online_refund_paisa"]);
        Assert.Null(defaults["refund_method"]);
    }

    // ------------------------------ the owner's khata ------------------------------

    [Fact]
    public void OwnerMark_IsSeparateFromVipSoThePriceNeverMoves()
    {
        // Owner, points 12 and 16: the owner is a customer, but NOT a VIP - VIP picks VipPaisa in
        // SaleService, and a discount for the owner is a bug, not a feature. The mark is its own
        // column, defaults to "not the owner", and a normal customer can never become one by
        // category.
        using var test = new TestDatabase();
        using var connection = test.Database.Open();

        var columns = test.Database.Query<string>(connection, "SELECT name FROM pragma_table_info('customers');").ToList();
        Assert.Contains("is_owner", columns);

        test.Database.Execute(connection,
            "INSERT INTO customers(name, category) VALUES('Normal Person', 'normal');");

        test.Database.Execute(connection,
            "INSERT INTO customers(name, category, is_owner) VALUES('Malik', 'normal', 1);");

        Assert.Equal(0L, Scalar(test, "SELECT is_owner FROM customers WHERE name = 'Normal Person';"));
        Assert.Equal(1L, Scalar(test, "SELECT is_owner FROM customers WHERE name = 'Malik';"));

        // The owner's row must not be a VIP: if it were, the VIP price would apply to him.
        Assert.Equal(0L, Scalar(test, "SELECT COUNT(1) FROM customers WHERE is_owner = 1 AND category = 'vip';"));
    }

    // ------------------------------ the settings ------------------------------

    [Fact]
    public void Settings_StartAtTheOwnersValues()
    {
        using var test = new TestDatabase();

        // Owner, point 8: blocking over the limit is now the default for a new shop.
        Assert.True(test.Settings.GetBool("credit.blockOverLimit"));

        // Owner, points 8 and 2 of this round: two separate limits, 500 rupees each, in the unit
        // the owner speaks. Cash and online are separate on purpose.
        Assert.Equal(500, test.Settings.GetInt("reconcile.cashLimit"));
        Assert.Equal(500, test.Settings.GetInt("reconcile.onlineLimit"));
    }

    [Fact]
    public void Settings_AreKnownKeysSoAnOldShopGetsThemWithoutATypedNumber()
    {
        // A key that is not in the catalogue is a key nobody can find in the workbook - and a
        // missing key must never quietly mean "allowed". Both are known and seeded.
        Assert.Contains("reconcile.cashLimit", SettingsService.KnownKeys);
        Assert.Contains("reconcile.onlineLimit", SettingsService.KnownKeys);
        Assert.Contains("credit.blockOverLimit", SettingsService.KnownKeys);
    }

    [Fact]
    public void BlockOverLimit_ChangedOnlyTheDefaultNotTheManagerSwitch()
    {
        // The owner changed ONE default. The neighbouring credit switch must stay exactly where it
        // was, or the change would be wider than what he asked for.
        //
        // The owner's own exemption at the counter lives in `SaleService.EnforceCreditLimit`
        // (`|| user.IsOwner`) and is pinned by the existing credit-limit tests, not by a setting
        // read here - a test here would only prove the setting, not the sale.
        using var test = new TestDatabase();

        Assert.True(test.Settings.GetBool("credit.blockOverLimit"));
        Assert.True(test.Settings.GetBool("credit.managerCanOverride"));
    }

    // ------------------------------ the permissions ------------------------------

    [Fact]
    public void NewPermissions_HaveWordsAndAreNeverHandedOutByRank()
    {
        // The Staff page builds one row per module and reads its words; a module without words
        // throws and the page dies on open. Rank defaults are the second half of the owner's rule:
        // these four are ticked for a person on purpose, never inherited.
        foreach (var module in Modules.OnlineMoney)
        {
            var help = PermissionDocumentation.For(module);
            Assert.Equal(module, help.Module);
            Assert.False(string.IsNullOrWhiteSpace(help.Title));
            Assert.False(string.IsNullOrWhiteSpace(help.Summary));
            Assert.False(string.IsNullOrWhiteSpace(help.Scope));
            Assert.False(string.IsNullOrWhiteSpace(help.Prerequisites));
            Assert.False(string.IsNullOrWhiteSpace(help.RolloutNote));

            Assert.False(PermissionService.RoleDefault(UserRole.Manager, module));
            Assert.False(PermissionService.RoleDefault(UserRole.Salesman, module));
            Assert.False(PermissionService.RoleDefault(UserRole.Cashier, module));

            // The owner is never locked out of his own shop.
            Assert.True(PermissionService.RoleDefault(UserRole.Owner, module));
        }
    }

    [Fact]
    public void NewPermissions_AreListedAndGroupedForTheStaffPage()
    {
        foreach (var module in Modules.OnlineMoney)
        {
            Assert.Contains(module, Modules.All);
            Assert.True(PermissionDocumentation.IsOnlineMoney(module));
            Assert.True(PermissionDocumentation.IsSensitive(module));
        }

        // Exactly four, no accidental duplication, and each one has its own label.
        Assert.Equal(4, Modules.OnlineMoney.Length);
        Assert.Equal(Modules.OnlineMoney.Length, Modules.OnlineMoney.Distinct().Count());
        Assert.All(Modules.OnlineMoney, module => Assert.NotEqual(module, Modules.Label(module)));
    }

    [Fact]
    public void NewPermissions_AreNotFinancialVisibility()
    {
        // Settling a difference is not the same as seeing profit/cost. If it were, ticking it
        // would silently need the financial main switch and the owner's tab would lie.
        foreach (var module in Modules.OnlineMoney)
        {
            Assert.False(PermissionService.IsFinancialVisibility(module));
        }
    }

    private static string ScalarAsText(TestDatabase t, string sql, object? parameters = null)
    {
        using var connection = t.Database.Open();
        return Convert.ToString(t.Database.Scalar(connection, sql, parameters) ?? string.Empty) ?? string.Empty;
    }
}

/// <summary>
/// One half of a tag move, read back from the book. A named type is used instead of a tuple
/// because Dapper only fills a class, and a positional read would be asserting ORDER BY rather than
/// the rule being tested.
/// </summary>
public sealed class TransferHalf
{
    public string Direction { get; set; } = string.Empty;
    public string Tag { get; set; } = string.Empty;
}
