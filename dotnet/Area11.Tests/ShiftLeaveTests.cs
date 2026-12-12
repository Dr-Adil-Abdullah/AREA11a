using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// Walking away from your own open drawer (Roman point 1, second half - the owner's eight answers,
/// all A, D-147/D-148). The promises that must hold:
///
///   • the person is warned on every door, sees his own drawer and nobody else's, and may always
///     leave - the shop never stops;
///   • leaving is **written** (who, when, which drawer, the expected money, which door, what he
///     pressed), and a leave that cannot be written is refused (answer 7A) - no half-evidence;
///   • "0" is a count and an empty box is not (the <c>Money.TryParse("")=0</c> trap);
///   • the next person takes the drawer over only with the evidence row, and the difference stays on
///     the leaving person's shift while the new drawer opens with the counted money;
///   • the bell's alert is for the owner and the manager, a manager may end that one alert, and a
///     cashier may do neither;
///   • a power cut cannot lock the taxi door for ever: the next sign-in writes 'crash'/'not_stated'.
/// </summary>
public sealed class ShiftLeaveTests
{
    private const string PersonPin = "4321";

    static ShiftLeaveTests()
    {
        foreach (var temporary in new[] { "Bilal", "Sana", "Cashier", "Gone" })
        {
            AuthService.ResetThrottleForTests(temporary, shop: null);
        }
    }

    private static ShiftService Shifts(TestDatabase test) => TestData.Shifts(test);

    private static ShiftLeaveService Leaves(TestDatabase test) =>
        new(test.Database, test.Audit, Shifts(test), test.Log);

    private static PermissionService Permissions(TestDatabase test) =>
        new(test.Database, test.Log, test.Audit);

    private static User AddPerson(TestDatabase test, string name, string role, bool withCash, bool active = true)
    {
        var id = test.Database.Tx(connection =>
        {
            test.Database.Execute(connection, @"
INSERT INTO users(name, role, active, created_at, pin_hash) VALUES(@name, @role, @active, @at, @pin);",
                new
                {
                    name,
                    role,
                    active = active ? 1 : 0,
                    at = Clock.Now(),
                    pin = PasswordHasher.Hash(PersonPin)
                });

            return (int)test.Database.NextId(connection);
        });

        if (withCash && !string.Equals(role, "owner", StringComparison.Ordinal))
        {
            var granted = Permissions(test).Set(TestData.Owner, id, Modules.Cash, true);
            Assert.True(granted.Ok, granted.Error);
        }

        return new User { Id = id, Name = name, Role = role, Active = active };
    }

    private static int Rows(TestDatabase test)
    {
        using var connection = test.Database.Open();
        return Convert.ToInt32(test.Database.Scalar(connection, "SELECT COUNT(1) FROM shift_leave_records;") ?? 0);
    }

    // ---- 1 ----
    [Fact]
    public void TheBoxShowsWhoOpenedItWhenAndTheExpectedMoney()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test, retailPaisa: 30000, batchQty: 100);
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(bilal, 50000, "morning").Ok);
        Assert.True(TestData.Sales(test).Create(TestData.Cart(product, qty: 1, method: "cash"), bilal).Ok);

        var box = Shifts(test).PendingLeave(bilal);

        Assert.True(box.Ok, box.Error);
        Assert.True(box.Value!.HasWarning);
        Assert.Equal("Bilal", box.Value.OwnerName);
        Assert.Equal(80000L, box.Value.ExpectedPaisa);       // Rs 500 float + one Rs 300 bill
        Assert.Contains("Rs 800", box.Value.WarningLabel);
        Assert.Null(box.Value.LiveEvidence);
    }

    // ---- 2 ----
    [Fact]
    public void LeavingAnyway_WritesExactlyOneRow_AndNoMoneyMoves()
    {
        using var test = new TestDatabase();
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(bilal, 50000, null).Ok);

        var left = Leaves(test).Record(bilal, ShiftLeaveRecord.DoorLogout, ShiftLeaveRecord.HowAnyway);

        Assert.True(left.Ok, left.Error);
        Assert.Equal(50000L, left.Value!.ExpectedPaisa);
        Assert.Equal(ShiftLeaveRecord.DoorLogout, left.Value.Door);
        Assert.Equal(ShiftLeaveRecord.HowAnyway, left.Value.How);
        Assert.True(left.Value.WarningShown);
        Assert.Equal("Bilal", left.Value.UserName);
        Assert.Equal(1, Rows(test));

        // The drawer is still open, the shift untouched: a leave records nothing about the money.
        var current = Shifts(test).Page(TestData.Owner).Value!.Current!;
        Assert.True(current.IsOpen);
        Assert.Equal(50000L, current.ExpectedPaisa);
        Assert.Null(current.ActualPaisa);
    }

    // ---- 3 ----
    [Fact]
    public void TheCross_IsRecordedAsItsOwnWayOut_NotAsTheButton()
    {
        using var test = new TestDatabase();
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(bilal, 10000, null).Ok);

        var left = Leaves(test).Record(bilal, ShiftLeaveRecord.DoorClose, ShiftLeaveRecord.HowCross);

        Assert.True(left.Ok, left.Error);
        Assert.Equal(ShiftLeaveRecord.HowCross, left.Value!.How);
        Assert.Equal("closed the box on the X", left.Value.HowLabel);
    }

    // ---- 4 ----
    [Fact]
    public void LeavingTwice_IsOnePieceOfEvidence_AndSaysSo()
    {
        using var test = new TestDatabase();
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(bilal, 10000, null).Ok);

        var first = Leaves(test).Record(bilal, ShiftLeaveRecord.DoorLogout, ShiftLeaveRecord.HowAnyway);
        var second = Leaves(test).Record(bilal, ShiftLeaveRecord.DoorClose, ShiftLeaveRecord.HowCross);

        Assert.True(second.Ok, second.Error);
        Assert.Equal(first.Value!.Id, second.Value!.Id);
        Assert.Equal(1, Rows(test));
        Assert.Contains("already written down", second.Warnings.Single());
    }

    // ---- 5 ----
    [Fact]
    public void NoOwnDrawer_MeansNothingToWarnAbout_AndNothingToWrite()
    {
        using var test = new TestDatabase();
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);
        var sana = AddPerson(test, "Sana", "cashier", withCash: true);

        // Bilal's drawer is open; Sana must not be told it is hers, and cannot "leave" it.
        Assert.True(Shifts(test).Open(bilal, 10000, null).Ok);

        var sanaBox = Shifts(test).PendingLeave(sana);
        Assert.True(sanaBox.Ok, sanaBox.Error);
        Assert.False(sanaBox.Value!.HasWarning);

        var sanaLeave = Leaves(test).Record(sana, ShiftLeaveRecord.DoorLogout, ShiftLeaveRecord.HowAnyway);
        Assert.True(sanaLeave.Ok, sanaLeave.Error);
        Assert.Null(sanaLeave.Value);
        Assert.Equal(0, Rows(test));
    }

    // ---- 6 ----
    [Fact]
    public void AnEmptyBoxIsNotACount_ButZeroIs()
    {
        using var test = new TestDatabase();
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);
        var sana = AddPerson(test, "Sana", "cashier", withCash: true);

        // The trap every counting box must guard against: the parser turns "" into 0 without complaint,
        // so an empty box would silently claim "the drawer was empty" - the owner's answer 3A forbids it.
        Assert.True(Money.TryParse(string.Empty, out var empty));
        Assert.Equal(0m, empty);
        Assert.True(Money.TryParse("0", out var zero));
        Assert.Equal(0m, zero);

        // "0" is a real count and goes all the way through this service.
        Assert.True(Shifts(test).Open(bilal, 20000, null).Ok);
        Assert.True(Leaves(test).Record(bilal, ShiftLeaveRecord.DoorLogout, ShiftLeaveRecord.HowAnyway).Ok);

        var take = Shifts(test).TakeOver(sana, 0, "the drawer was empty");

        Assert.True(take.Ok, take.Error);
        Assert.Equal(0L, take.Value!.From.ActualPaisa);       // the count that was typed
        Assert.Equal(0L, take.Value.To.OpeningFloatPaisa);    // the new drawer starts from it
        Assert.Equal(-20000L, take.Value.From.DifferencePaisa);
    }

    // ---- 7 ----
    [Fact]
    public void TakeOver_WithoutEvidence_IsRefused_AndSaysWhoMustCloseIt()
    {
        using var test = new TestDatabase();
        var owner = TestData.Owner;
        var sana = AddPerson(test, "Sana", "cashier", withCash: true);

        // The owner opened a drawer and never walked away from it.
        Assert.True(Shifts(test).Open(owner, 20000, null).Ok);

        var take = Shifts(test).TakeOver(sana, 20000, null);

        Assert.False(take.Ok);
        Assert.Contains("was not left open", take.Error);
        Assert.Equal(0, Rows(test));

        // Nothing moved: the owner's drawer is still the open one.
        Assert.Equal(TestData.SeedOwnerName, Shifts(test).Page(owner).Value!.Current!.OpenedBy);
    }

    // ---- 8 ----
    [Fact]
    public void TakeOver_ClosesTheOldDrawerWithTheNewCount_AndOpensTheNewOneWithIt()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test, retailPaisa: 30000, batchQty: 100);
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);
        var sana = AddPerson(test, "Sana", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(bilal, 50000, null).Ok);
        Assert.True(TestData.Sales(test).Create(TestData.Cart(product, qty: 1, method: "cash"), bilal).Ok);
        Assert.True(Leaves(test).Record(bilal, ShiftLeaveRecord.DoorLogout, ShiftLeaveRecord.HowAnyway).Ok);

        // Rs 50 is missing: the difference belongs to Bilal's shift, not to Sana's new drawer.
        var take = Shifts(test).TakeOver(sana, 75000, "short");

        Assert.True(take.Ok, take.Error);

        var takeover = take.Value!;

        Assert.Equal(80000L, takeover.From.ExpectedPaisa);
        Assert.Equal(75000L, takeover.From.ActualPaisa);
        Assert.Equal(-5000L, takeover.From.DifferencePaisa);
        Assert.Equal(75000L, takeover.To.OpeningFloatPaisa);
        Assert.Equal("Sana", takeover.To.OpenedBy);
        Assert.Equal(bilal.Id, takeover.From.UserId);
        Assert.Equal(sana.Id, takeover.To.UserId);

        var current = Shifts(test).Page(sana).Value!.Current!;
        Assert.Equal(takeover.To.Id, current.Id);
        Assert.Equal(sana.Id, current.UserId);
    }

    // ---- 9 ----
    [Fact]
    public void TakeOver_NeedsTheReasonWhenThereIsADifference_AndChangesNothingWithoutIt()
    {
        using var test = new TestDatabase();
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);
        var sana = AddPerson(test, "Sana", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(bilal, 50000, null).Ok);
        Assert.True(Leaves(test).Record(bilal, ShiftLeaveRecord.DoorLogout, ShiftLeaveRecord.HowAnyway).Ok);

        var refused = Shifts(test).TakeOver(sana, 40000, null);

        Assert.False(refused.Ok);
        Assert.Contains("Write the reason", refused.Error);

        // Nothing half-done: Bilal's drawer is still open and Sana has no drawer of her own.
        var page = Shifts(test).Page(TestData.Owner).Value!;
        Assert.Equal(bilal.Id, page.Current!.UserId);
        Assert.Null(page.Current.ActualPaisa);

        // The same count with a reason is accepted, and the shortfall lands on Bilal's shift.
        var accepted = Shifts(test).TakeOver(sana, 40000, "counted twice");
        Assert.True(accepted.Ok, accepted.Error);
        Assert.Equal(-10000L, accepted.Value!.From.DifferencePaisa);
    }

    // ---- 10 ----
    [Fact]
    public void TheEvidenceRow_RecordsWhoDealtWithTheDrawer_AndIsNeverRewritten()
    {
        using var test = new TestDatabase();
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);
        var sana = AddPerson(test, "Sana", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(bilal, 30000, null).Ok);
        var left = Leaves(test).Record(bilal, ShiftLeaveRecord.DoorLogout, ShiftLeaveRecord.HowAnyway).Value!;

        Assert.True(Shifts(test).TakeOver(sana, 30000, null).Ok);

        using var connection = test.Database.Open();

        // The original columns are untouched - the leave is still Bilal's at the money he saw.
        Assert.Equal("Bilal", test.Database.QuerySingle<string>(connection,
            "SELECT user_name FROM shift_leave_records WHERE id = @id;", new { id = left.Id }));
        Assert.Equal(30000L, Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT expected_paisa FROM shift_leave_records WHERE id = @id;", new { id = left.Id })));

        // The takeover only added its three columns.
        Assert.Equal("Sana", test.Database.QuerySingle<string>(connection,
            "SELECT taken_over_by_name FROM shift_leave_records WHERE id = @id;", new { id = left.Id }));
        Assert.Equal(30000L, Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT taken_over_paisa FROM shift_leave_records WHERE id = @id;", new { id = left.Id })));

        Assert.Equal(1, Rows(test));
    }

    // ---- 11 ----
    [Fact]
    public void AfterTakeOver_TheNewPersonBillsInTheirOwnName_AndTheCounterIsFreeAgain()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test, retailPaisa: 30000, batchQty: 100);
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);
        var sana = AddPerson(test, "Sana", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(bilal, 50000, null).Ok);
        Assert.True(Leaves(test).Record(bilal, ShiftLeaveRecord.DoorLogout, ShiftLeaveRecord.HowAnyway).Ok);

        // Before the takeover: the bill is refused, and the sentence names the Shift page.
        var blocked = TestData.Sales(test).Create(TestData.Cart(product, qty: 1, method: "cash"), sana);
        Assert.False(blocked.Ok);
        Assert.Contains("left open by Bilal", blocked.Error);
        Assert.Contains("take it over", blocked.Error);

        Assert.True(Shifts(test).TakeOver(sana, 50000, null).Ok);

        // After it: the same bill goes through, on Sana's drawer.
        var allowed = TestData.Sales(test).Create(TestData.Cart(product, qty: 1, method: "cash"), sana);
        Assert.True(allowed.Ok, allowed.Error);

        using var connection = test.Database.Open();
        Assert.Equal("Sana", test.Database.QuerySingle<string>(connection,
            "SELECT user_name FROM audit_logs WHERE action = 'sale_create' ORDER BY id DESC LIMIT 1;"));
    }

    // ---- 12 ----
    [Fact]
    public void EndingAnAlert_FollowsTheGrantedPermission_NotTheRank()
    {
        using var test = new TestDatabase();
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        // A manager, a cashier, and one manager the owner has ticked "End alerts" for (D-150).
        var manager = AddPerson(test, "Sana", "manager", withCash: true);
        var cashier = AddPerson(test, "Cashier", "cashier", withCash: true);
        var granted = AddPerson(test, "Gone", "manager", withCash: true);

        Assert.True(Permissions(test).Set(TestData.Owner, granted.Id, Modules.AlertsDismiss, true).Ok);

        Assert.True(Shifts(test).Open(bilal, 40000, null).Ok);
        var left = Leaves(test).Record(bilal, ShiftLeaveRecord.DoorLogout, ShiftLeaveRecord.HowAnyway).Value!;

        var alerts = TestData.Alerts(test);
        var key = "shift_left_open:" + left.Id;

        // The manager's RANK grants nothing here - that is the owner's whole point.
        Assert.False(Permissions(test).Can(manager, Modules.AlertsDismiss));
        Assert.False(alerts.Dismiss(manager, key, "I am the manager").Ok);

        // And the cashier cannot either.
        Assert.False(alerts.Dismiss(cashier, key, "not mine to end").Ok);

        // The person the owner ticked can - which is the only door besides the owner himself.
        var ended = alerts.Dismiss(granted, key, "counted it and took it over");
        Assert.True(ended.Ok, ended.Error);

        // The role boundary also covers history; the separate Ended() reader must not leak this
        // owner/manager-only drawer alert to a cashier. Authorized views get a useful, named row.
        Assert.DoesNotContain(alerts.Ended(cashier), row => row.Key == key);
        Assert.Contains(alerts.Ended(manager), row => row.Key == key);
        var ownerHistory = Assert.Single(alerts.Ended(TestData.Owner));
        Assert.Equal(key, ownerHistory.Key);
        Assert.Contains("Bilal", ownerHistory.Title);
        Assert.Equal("Drawer left unattended", ownerHistory.TypeLabel);

        // Audited in full: who, which alert, and why.
        using var connection = test.Database.Open();
        Assert.Equal("Gone", test.Database.QuerySingle<string>(connection,
            "SELECT user_name FROM alert_dismissals WHERE alert_key = @key;", new { key }));
        Assert.Equal("Gone", test.Database.QuerySingle<string>(connection,
            "SELECT user_name FROM audit_logs WHERE action = 'alert_dismiss' ORDER BY id DESC LIMIT 1;"));
    }

    // ---- 12a ----
    [Fact]
    public void ARefusedDismissal_LeavesALineInTheAudit_ButNeverSilencesTheAlert()
    {
        using var test = new TestDatabase();
        TestData.AddProduct(test, batchQty: -3);

        var manager = AddPerson(test, "Sana", "manager", withCash: true);
        var alerts = TestData.Alerts(test);
        var live = alerts.Report(TestData.Owner).Live.Single(alert => alert.Type == "negstock");

        var refused = alerts.Dismiss(manager, live.Key, "I am the manager");

        Assert.False(refused.Ok);

        using var connection = test.Database.Open();

        // 1. The attempt is written: who, which alert, and that no permission covered it.
        Assert.Equal(1L, Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT COUNT(1) FROM audit_logs WHERE action = 'alert_dismiss_refused' AND user_name = 'Sana';")));
        Assert.Contains("no AlertsDismiss permission", test.Database.QuerySingle<string>(connection,
            "SELECT new_value FROM audit_logs WHERE action = 'alert_dismiss_refused';"));

        // 2. It is NOT a dismissal: nothing in alert_dismissals, so the alert is still live on the
        //    board. A refusal that silenced an alert would be the very thing the owner forbade.
        Assert.Equal(0L, Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT COUNT(1) FROM alert_dismissals;")));
        Assert.Equal(1, alerts.Report(TestData.Owner).Live.Count(alert => alert.Type == "negstock"));
        Assert.True(alerts.Report(TestData.Owner).NegativeCount > 0);
    }

    // ---- 12b ----
    [Fact]
    public void TheOwnerAlwaysEndsAnAlert_WithOrWithoutTheTick()
    {
        using var test = new TestDatabase();

        // A price/stock alert - the kind the owner said is the important one. Built the way this
        // suite already builds it (AlertKindTests): a batch that is already minus on the shelf.
        // My first version sold more than the shelf held and expected the same alert; the run said
        // otherwise, so the recipe comes from the suite's own usage now, not from my guess.
        TestData.AddProduct(test, batchQty: -3, name: "Augmentin 625mg");

        var alerts = TestData.Alerts(test);
        var live = alerts.Report(TestData.Owner).Live.Single(alert => alert.Type == "negstock");

        // No tick exists for the owner, and the owner still ends it - locking himself out would be
        // a trap, not a control (his answer on 2026-12-03).
        var ended = alerts.Dismiss(TestData.Owner, live.Key, "counted the shelf, stock is fine");
        Assert.True(ended.Ok, ended.Error);
    }

    // ---- 13 (the 7A guard) ----
    [Fact]
    public void ALeaveThatCannotBeWritten_IsRefused_NotSwallowed()
    {
        using var test = new TestDatabase();
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(bilal, 30000, null).Ok);

        // Break the table the record must land in. This is the database failing, not a rule.
        using (var connection = test.Database.Open())
        {
            test.Database.Execute(connection, "DROP TABLE shift_leave_records;");
        }

        var left = Leaves(test).Record(bilal, ShiftLeaveRecord.DoorLogout, ShiftLeaveRecord.HowAnyway);

        Assert.False(left.Ok);
        Assert.Contains("not been let go", left.Error);

        // And the drawer is exactly where it was: no half-leave.
        var current = Shifts(test).Page(TestData.Owner).Value!.Current!;
        Assert.True(current.IsOpen);
        Assert.Equal(30000L, current.ExpectedPaisa);
    }

    // ---- 14 (the crash door) ----
    [Fact]
    public void ACrashIsWrittenAtTheNextSignIn_SoAPowerCutCannotLockTheTakeoverDoor()
    {
        using var test = new TestDatabase();
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);
        var sana = AddPerson(test, "Sana", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(bilal, 20000, null).Ok);

        // Nobody pressed anything: no leave exists, so without the crash row Sana could not take over.
        Assert.False(Shifts(test).TakeOver(sana, 20000, null).Ok);

        var row = Leaves(test).RecordIfCrashed(sana);

        Assert.NotNull(row);
        Assert.Equal(ShiftLeaveRecord.DoorCrash, row!.Door);
        Assert.Equal(ShiftLeaveRecord.HowNotStated, row.How);
        Assert.False(row.WarningShown);              // no box was on the screen - the row says so
        Assert.Equal(20000L, row.ExpectedPaisa);
        Assert.Equal(bilal.Id, row.UserId);          // the drawer's owner, not the person signing in

        Assert.True(Shifts(test).TakeOver(sana, 20000, null).Ok);

        // And it is written once: a second sign-in finds the live row and writes nothing.
        Assert.Equal(1, Rows(test));
    }
}
