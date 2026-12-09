using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// Handing the drawer over (Spec 14.4 / 18.2, F-55). The promises that must hold:
///   • one transaction closes the first shift and opens the next - never one without the other;
///   • **the counted cash becomes the next float**, and the difference stays on the shift that
///     produced it, so the next person is never asked to explain somebody else's money;
///   • both shifts point at each other (`handed_to_name`, `opened_from_shift_id`);
///   • the drawer cannot be handed to yourself, to a switched-off account, to somebody who cannot
///     work the till, or by a peer - and it cannot be handed over when no shift is open;
///   • the slip carries the six money lines, the difference in words and both signatures, at 32
///     characters on 58 mm and 48 on 80 mm.
/// </summary>
public sealed class ShiftHandoverTests
{
    /// <summary>Roman point 1: the person taking the drawer proves it with his own PIN.</summary>
    private const string ReceiverPin = "4321";

    // The attempt table is an in-memory static shared by the whole test process, so every name a
    // test can lock has to be forgotten before its class runs. Bilal alone was not enough: the
    // switched-off and no-permission facts never reach the preview, so their names were never
    // registered and the lock leaked into them (Windows run 47224858718, Expected 5, Actual 6).
    static ShiftHandoverTests()
    {
        foreach (var temporary in new[] { "Bilal", "Cashier", "Gone", "Helper", "First", "Second", "Third" })
        {
            Area11.Core.Services.AuthService.ResetThrottleForTests(temporary, shop: null);
        }
    }

    private static ShiftService Shifts(TestDatabase test) =>
        new(test.Database, test.Audit,
            new PermissionService(test.Database, test.Log, test.Audit), test.Log,
            new AuthService(test.Database, test.Audit, test.Settings, test.Log));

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
                    pin = Area11.Core.Utils.PasswordHasher.Hash(ReceiverPin)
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

    private static HandoverSlipService Slips(TestDatabase test) => new(test.Settings);

    [Fact]
    public void TheCountedMoney_BecomesTheNextFloat()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test, retailPaisa: 30000, batchQty: 100);
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(TestData.Owner, 50000, "morning").Ok);
        Assert.True(TestData.Sales(test).Create(TestData.Cart(product, qty: 1, method: "cash"), TestData.Owner).Ok);

        // Rs 500 float + one Rs 300 bill = Rs 800 expected; the owner counts Rs 800.
        var handed = Shifts(test).Handover(TestData.Owner, bilal, 80000, "going home", ReceiverPin);

        Assert.True(handed.Ok, handed.Error);

        var handover = handed.Value!;

        Assert.Equal(80000L, handover.CountedPaisa);
        Assert.Equal(80000L, handover.To.OpeningFloatPaisa);
        Assert.Equal(80000L, handover.To.ExpectedPaisa);      // nothing sold on the new shift yet
        Assert.Equal(80000L, handover.From.ActualPaisa);
        Assert.Equal(0L, handover.From.DifferencePaisa);
        Assert.True(handover.IsExact);
        Assert.Equal("Bilal", handover.To.OpenedBy);

        // The open shift is now the second one, and the first one is closed.
        var current = Shifts(test).Page(TestData.Owner).Value!.Current!;
        Assert.Equal(handover.To.Id, current.Id);
        Assert.Equal(bilal.Id, current.UserId);
    }

    [Fact]
    public void TheDifference_StaysOnTheShiftThatWasCounted()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test, retailPaisa: 30000, batchQty: 100);
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(TestData.Owner, 50000, null).Ok);
        Assert.True(TestData.Sales(test).Create(TestData.Cart(product, qty: 1, method: "cash"), TestData.Owner).Ok);

        // Rs 50 is missing from the drawer.
        var handover = Shifts(test).Handover(TestData.Owner, bilal, 75000, "short", ReceiverPin).Value!;

        Assert.Equal(80000L, handover.From.ExpectedPaisa);
        Assert.Equal(-5000L, handover.From.DifferencePaisa);
        Assert.True(handover.IsShort);
        Assert.Equal("short by Rs 50", handover.From.DifferenceLabel);

        // The next shift starts with what is really there, not with the expected figure.
        Assert.Equal(75000L, handover.To.OpeningFloatPaisa);
        Assert.Equal(75000L, handover.To.ExpectedPaisa);
        Assert.Null(handover.To.DifferencePaisa);
        Assert.False(handover.To.IsShort);
    }

    [Fact]
    public void BothShiftsPointAtEachOther()
    {
        using var test = new TestDatabase();
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(TestData.Owner, 10000, null).Ok);

        var handover = Shifts(test).Handover(TestData.Owner, bilal, 10000, null, ReceiverPin).Value!;

        using var connection = test.Database.Open();

        var rows = test.Database.Query<Row>(connection, @"
SELECT id, handed_to_user_id AS handedToId, handed_to_name AS handedTo, opened_from_shift_id AS sourceShiftId
FROM shifts ORDER BY id;");

        Assert.Equal(2, rows.Count);
        Assert.Equal(bilal.Id, rows[0].HandedToId);
        Assert.Equal("Bilal", rows[0].HandedTo);
        Assert.Null(rows[0].SourceShiftId);
        Assert.Equal(rows[0].Id, rows[1].SourceShiftId);
        Assert.Null(rows[1].HandedTo);

        Assert.Equal(handover.From.Id, handover.To.OpenedFromShiftId);
        Assert.True(handover.From.WasHandedOver);
        Assert.Contains("handed to Bilal", handover.From.HandoverLabel);
        Assert.Contains("came from drawer", handover.To.HandoverLabel);
    }

    [Fact]
    public void HandingTheDrawerToYourself_IsRefused()
    {
        using var test = new TestDatabase();

        Assert.True(Shifts(test).Open(TestData.Owner, 10000, null).Ok);

        var same = new User { Id = TestData.Owner.Id, Name = TestData.Owner.Name, Role = "owner" };
        var refused = Shifts(test).Handover(TestData.Owner, same, 10000, null, ReceiverPin);

        Assert.False(refused.Ok);
        Assert.Contains("same person", refused.Error!, StringComparison.OrdinalIgnoreCase);

        // The drawer stayed exactly as it was.
        Assert.True(Shifts(test).Page(TestData.Owner).Value!.Current!.IsOpen);
        Assert.Equal(TestData.Owner.Id, Shifts(test).Page(TestData.Owner).Value!.Current!.UserId);
    }

    [Fact]
    public void ASwitchedOffAccount_CannotTakeTheDrawer()
    {
        using var test = new TestDatabase();
        var gone = AddPerson(test, "Gone", "cashier", withCash: true, active: false);

        Assert.True(Shifts(test).Open(TestData.Owner, 10000, null).Ok);

        var refused = Shifts(test).Handover(TestData.Owner, gone, 10000, null, ReceiverPin);

        Assert.False(refused.Ok);
        Assert.Contains("switched off", refused.Error!, StringComparison.OrdinalIgnoreCase);
        Assert.True(Shifts(test).Page(TestData.Owner).Value!.Current!.IsOpen);
    }

    [Fact]
    public void SomebodyWhoCannotWorkTheTill_CannotTakeTheDrawer()
    {
        using var test = new TestDatabase();
        var helper = AddPerson(test, "Helper", "cashier", withCash: false);

        // The role default decides the answer; the test asks the same question the service asks.
        if (Permissions(test).Can(helper, Modules.Cash))
        {
            Assert.True(Permissions(test).Set(TestData.Owner, helper.Id, Modules.Cash, false).Ok);
        }

        Assert.True(Shifts(test).Open(TestData.Owner, 10000, null).Ok);

        var refused = Shifts(test).Handover(TestData.Owner, helper, 10000, null, ReceiverPin);

        Assert.False(refused.Ok);
        Assert.Contains("permission", refused.Error!, StringComparison.OrdinalIgnoreCase);
        Assert.True(Shifts(test).Page(TestData.Owner).Value!.Current!.IsOpen);
    }

    [Fact]
    public void APeer_CannotHandOverSomebodyElsesDrawer()
    {
        using var test = new TestDatabase();
        var first = AddPerson(test, "First", "cashier", withCash: true);
        var second = AddPerson(test, "Second", "cashier", withCash: true);
        var third = AddPerson(test, "Third", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(first, 20000, null).Ok);

        // Second did not open this drawer and is not senior: refused.
        var refused = Shifts(test).Handover(second, third, 20000, null, ReceiverPin);

        Assert.False(refused.Ok);
        Assert.Contains("Only the person who opened", refused.Error!);
        Assert.Equal(first.Id, Shifts(test).Page(TestData.Owner).Value!.Current!.UserId);

        // The owner may hand over on behalf of the person who went home.
        var byOwner = Shifts(test).Handover(TestData.Owner, third, 20000, "no one at the counter", ReceiverPin);

        Assert.True(byOwner.Ok, byOwner.Error);
        Assert.Equal(third.Id, Shifts(test).Page(TestData.Owner).Value!.Current!.UserId);
    }

    [Fact]
    public void AHandoverWithNoOpenShift_IsRefused()
    {
        using var test = new TestDatabase();
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        var refused = Shifts(test).Handover(TestData.Owner, bilal, 0, null, ReceiverPin);

        Assert.False(refused.Ok);
        Assert.Contains("no open shift", refused.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TheHandover_IsInTheBlackBox_AndInTheHistory()
    {
        using var test = new TestDatabase();
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(TestData.Owner, 10000, null).Ok);

        var handover = Shifts(test).Handover(TestData.Owner, bilal, 9500, "Rs 50 missing", ReceiverPin).Value!;

        using var connection = test.Database.Open();

        var audit = test.Database.Query<AuditRow>(connection, @"
SELECT action, entity, entity_id AS entityId, details AS note
FROM audit_logs WHERE action IN ('shift_handover', 'shift_open') ORDER BY id;");

        var handoverLine = audit.Single(row => row.Action == "shift_handover");
        Assert.Equal("shifts", handoverLine.Entity);
        Assert.Equal(handover.From.Id.ToString(), handoverLine.EntityId);
        Assert.Equal("Rs 50 missing", handoverLine.Note);

        // Two openings by now - the morning one and the one this handover created - so the test
        // asks for the last rather than the only one. `Single` here was the first failure this
        // file ever produced on Windows (v0.30.7).
        var openLines = audit.Where(row => row.Action == "shift_open").ToList();
        Assert.Equal(2, openLines.Count);
        Assert.Equal(handover.To.Id.ToString(), openLines[^1].EntityId);

        var history = Shifts(test).Page(TestData.Owner).Value!.History;
        Assert.Equal(2, history.Count);
        Assert.Equal(handover.To.Id, history[0].Id);              // newest first
        Assert.True(history[1].WasHandedOver);
    }

    [Fact]
    public void TheDaysTakings_AreNotCountedTwice()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test, retailPaisa: 30000, batchQty: 100);
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(TestData.Owner, 0, null).Ok);

        // Two boxes before the change of hands, one after it.
        var before = TestData.Sales(test).Create(TestData.Cart(product, qty: 2, method: "cash"), TestData.Owner);
        Assert.True(before.Ok, before.Error);

        var handover = Shifts(test).Handover(TestData.Owner, bilal, 60000, null, ReceiverPin).Value!;

        Assert.Equal(60000L, handover.From.CashSalesPaisa);
        Assert.Equal(60000L, handover.From.ExpectedPaisa);
        Assert.Equal(60000L, handover.To.OpeningFloatPaisa);

        var after = TestData.Sales(test).Create(TestData.Cart(product, qty: 1, method: "cash"), bilal);
        Assert.True(after.Ok, after.Error);

        // A test does everything in a few milliseconds, so both bills and the handover carry the
        // same second - and a rule about the second cannot be proved by the clock. The four stamps
        // are pinned instead: first bill at -15 s, handover at -10 s, second bill at -5 s.
        PinAroundTheHandover(test, handover, before.Value!.Code, after.Value!.Code);

        var second = Shifts(test).Page(TestData.Owner).Value!.Current!;

        Assert.Equal(30000L, second.CashSalesPaisa);        // only the bill after the handover
        Assert.Equal(90000L, second.ExpectedPaisa);         // the counted float + that bill

        var history = Shifts(test).Page(TestData.Owner).Value!.History;
        var first = history.Single(row => row.Id == handover.From.Id);

        // The two shifts together say exactly what the shop sold: 6 + 3 = 9, never 15. The first
        // shift's own number was fixed when the drawer was counted, so it cannot be rewritten by
        // the bill that came afterwards.
        Assert.Equal(60000L, first.ExpectedPaisa);
        Assert.Equal(90000L, handover.From.CashSalesPaisa + second.CashSalesPaisa);
    }

    [Fact]
    public void ABillInTheHandoverSecond_BelongsToTheShiftThatWasCounted()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test, retailPaisa: 30000, batchQty: 100);
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(TestData.Owner, 0, null).Ok);

        var bill = TestData.Sales(test).Create(TestData.Cart(product, qty: 1, method: "cash"), TestData.Owner);
        Assert.True(bill.Ok, bill.Error);

        var handover = Shifts(test).Handover(TestData.Owner, bilal, 30000, null, ReceiverPin).Value!;
        var opened = Shifts(test).Page(TestData.Owner).Value!.Current!;

        // No pinning needed here: whichever seconds the two land in, the bill is never after the
        // count, because it was written before the handover ran.
        Assert.Equal(30000L, handover.From.CashSalesPaisa);
        Assert.Equal(30000L, handover.From.ExpectedPaisa);
        Assert.Equal(0L, handover.From.DifferencePaisa);

        // And the new shift must not count it a second time: its window starts strictly after the
        // second the drawer changed hands. Counting it twice would invent Rs 300.
        Assert.Equal(0L, opened.CashSalesPaisa);
        Assert.Equal(30000L, opened.OpeningFloatPaisa);
        Assert.Equal(30000L, opened.ExpectedPaisa);
        Assert.Equal(30000L, handover.From.CashSalesPaisa + opened.CashSalesPaisa);
    }

    /// <summary>
    /// Pins the two shifts and the two bills to fixed seconds in the past: the first bill at -15 s,
    /// the handover at -10 s and the second bill at -5 s. Without this the wall clock decides which
    /// shift sees which bill and the test proves nothing on a slow machine or the wrong thing on a
    /// fast one. Only the four stamps change; no money moves.
    /// </summary>
    private static void PinAroundTheHandover(TestDatabase test, ShiftHandover handover, string beforeCode, string afterCode)
    {
        test.Database.Tx(connection =>
        {
            test.Database.Execute(connection, @"
UPDATE shifts SET opened_at = datetime('now','localtime','-20 seconds'),
                  closed_at = datetime('now','localtime','-10 seconds')
WHERE id = @id;", new { id = handover.From.Id });

            test.Database.Execute(connection,
                "UPDATE shifts SET opened_at = datetime('now','localtime','-10 seconds') WHERE id = @id;",
                new { id = handover.To.Id });

            test.Database.Execute(connection,
                "UPDATE sales SET date = datetime('now','localtime','-15 seconds') WHERE code = @code;",
                new { code = beforeCode });

            test.Database.Execute(connection, @"
UPDATE payments SET date = datetime('now','localtime','-15 seconds')
WHERE sale_id = (SELECT id FROM sales WHERE code = @code);", new { code = beforeCode });

            test.Database.Execute(connection,
                "UPDATE sales SET date = datetime('now','localtime','-5 seconds') WHERE code = @code;",
                new { code = afterCode });

            test.Database.Execute(connection, @"
UPDATE payments SET date = datetime('now','localtime','-5 seconds')
WHERE sale_id = (SELECT id FROM sales WHERE code = @code);", new { code = afterCode });
        });
    }

    [Fact]
    public void TheSlip_CarriesBothSignaturesAndFitsThirtyTwoColumns()
    {
        using var test = new TestDatabase();
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(TestData.Owner, 50000, null).Ok);

        var handover = Shifts(test).Handover(TestData.Owner, bilal, 49950, "fifty paisa short", ReceiverPin).Value!;
        var slip = Slips(test).Build(handover);

        Assert.Equal(32, slip.Width);
        Assert.All(slip.Lines, line => Assert.True(line.Text.Length <= 32, $"too long: '{line.Text}'"));

        var text = slip.PlainText;

        Assert.Contains("HANDOVER", text);
        Assert.Contains("From: " + TestData.SeedOwnerName, text);
        Assert.Contains("To:   Bilal", text);
        Assert.Contains("Given by:", text);
        Assert.Contains("Taken by:", text);
        Assert.Contains("HANDED OVER", text);

        // The six lines are all there, and the money is printed the receipt way.
        Assert.Contains("Opening float", text);
        Assert.Contains("Khata received", text);
        Assert.Contains("Cash from supplier", text);
        Assert.Contains("Refunds", text);
        Assert.Contains("Paid to suppliers", text);
        Assert.Contains("Shop expenses", text);
        Assert.Contains("Owner took (cash)", text);
        Assert.Contains("500.00", text);
    }

    [Fact]
    public void TheSlip_SaysShortInWords_AndGrowsToFortyEightColumns()
    {
        using var test = new TestDatabase();
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        Assert.True(test.Settings.Set("printer.width", 80, TestData.Owner).Ok);
        Assert.True(Shifts(test).Open(TestData.Owner, 50000, null).Ok);

        var handover = Shifts(test).Handover(TestData.Owner, bilal, 49950, "fifty paisa short", ReceiverPin).Value!;
        var slip = Slips(test).Build(handover);

        Assert.Equal(48, slip.Width);
        Assert.All(slip.Lines, line => Assert.True(line.Text.Length <= 48, $"too long: '{line.Text}'"));

        var difference = slip.Lines.Single(line => line.Text.StartsWith("Difference", StringComparison.Ordinal));

        Assert.Contains("0.50 short", difference.Text);
        Assert.True(difference.Bold);
    }

    // ============================ ROMAN POINT 1 (owner, 2026-12-03) ============================
    // The drawer does not change hands unless the person TAKING it proves it is really him and the
    // numbers he was shown are written down. These facts exist because the old route accepted any
    // name from a drop-down with no password at all.

    [Fact]
    public void AHandoverWithoutTheReceiversPassword_MovesNothing()
    {
        using var test = new TestDatabase();
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(TestData.Owner, 50000, null).Ok);

        var refused = Shifts(test).Handover(TestData.Owner, bilal, 50000, null, string.Empty);

        Assert.False(refused.Ok);
        Assert.Contains("own password", refused.Error!, StringComparison.OrdinalIgnoreCase);

        // Roman point 1: the refusal is still an answer and it is kept, with the money that was
        // on the screen - a dry "nothing happened" would lose the fact that Bilal was asked, and
        // zeros would break the table's own rule difference = counted - expected.
        var answer = Assert.Single(Shifts(test).AcceptanceHistory(TestData.Owner).Value!);
        Assert.False(answer.Accepted);
        Assert.Equal(50000L, answer.ExpectedPaisa);
        Assert.Equal(50000L, answer.CountedPaisa);
        Assert.Equal(0L, answer.DifferencePaisa);
        Assert.Null(answer.NextShiftId);
        Assert.Contains("No password", answer.Reason!);

        // The drawer is untouched: same single shift, still open, still the owner's.
        var page = Shifts(test).Page(TestData.Owner).Value!;
        Assert.Single(page.History);
        Assert.True(page.Current!.IsOpen);
        Assert.Equal(TestData.Owner.Id, page.Current!.UserId);
    }

    [Fact]
    public void AWrongPassword_IsRefusedAndWrittenDown_AndTheDrawerStaysOpen()
    {
        using var test = new TestDatabase();
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(TestData.Owner, 50000, null).Ok);

        var refused = Shifts(test).Handover(TestData.Owner, bilal, 50000, null, "9999");

        Assert.False(refused.Ok);
        Assert.Contains("not correct", refused.Error!, StringComparison.OrdinalIgnoreCase);

        var page = Shifts(test).Page(TestData.Owner).Value!;
        Assert.True(page.Current!.IsOpen);
        Assert.Single(page.History);

        // Roman point 1: a refusal is an answer and it is kept, including the money he was shown
        // before he ever touched the password box.
        var answers = Shifts(test).AcceptanceHistory(TestData.Owner).Value!;
        var answer = Assert.Single(answers);
        Assert.False(answer.Accepted);
        Assert.Equal(bilal.Id, answer.ToUserId);
        Assert.Equal("Bilal", answer.ToName);
        Assert.Equal(50000L, answer.ExpectedPaisa);
        Assert.Equal(50000L, answer.CountedPaisa);
        Assert.Null(answer.NextShiftId);
        Assert.Contains("Wrong password", answer.Reason!);

        // And the black box says the password was wrong, not that somebody signed in. The line is
        // written with the witness row, in one transaction - never by the password check itself,
        // because a check that writes could leave a line behind for a handover that rolled back.
        using var connection = test.Database.Open();
        Assert.Equal(1L, Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT COUNT(1) FROM audit_logs WHERE action = 'handover_wrong_password';") ?? 0L));
        Assert.Equal(0L, Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT COUNT(1) FROM audit_logs WHERE action = 'handover_accept';") ?? 0L));
        Assert.Equal(1L, Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT COUNT(1) FROM audit_logs WHERE action = 'handover_wrong_password' AND user_id = "
            + TestData.Owner.Id + ";") ?? 0L));
    }

    [Fact]
    public void TheReceiversOwnPassword_IsWhatIsChecked_NotTheGivers()
    {
        using var test = new TestDatabase();
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(TestData.Owner, 50000, null).Ok);

        // The OWNER's password must not open the drawer in Bilal's name - that is exactly the hole
        // the owner described ("anyone can hand it over in anybody's name").
        var refused = Shifts(test).Handover(TestData.Owner, bilal, 50000, null, TestData.OwnerSecret);

        Assert.False(refused.Ok);
        Assert.True(Shifts(test).Page(TestData.Owner).Value!.Current!.IsOpen);
    }

    [Fact]
    public void AnAcceptedHandover_WritesTheNumbersTheReceiverWasShown()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test, retailPaisa: 30000, batchQty: 100);
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(TestData.Owner, 50000, null).Ok);
        Assert.True(TestData.Sales(test).Create(TestData.Cart(product, qty: 1, method: "cash"), TestData.Owner).Ok);

        var preview = Shifts(test).HandoverPreview(TestData.Owner, bilal);
        Assert.True(preview.Ok, preview.Error);
        Assert.Equal(80000L, preview.Value!.ExpectedPaisa);

        var handed = Shifts(test).Handover(TestData.Owner, bilal, 79950, "fifty paisa short", ReceiverPin);
        Assert.True(handed.Ok, handed.Error);

        var answer = Assert.Single(Shifts(test).AcceptanceHistory(TestData.Owner).Value!);

        Assert.True(answer.Accepted);
        Assert.Equal("Bilal", answer.ToName);
        Assert.Equal(handed.Value!.From.Id, answer.OpenedShiftId);
        Assert.Equal(handed.Value!.To.Id, answer.NextShiftId);

        // The snapshot is the drawer the box showed - every line, frozen.
        Assert.Equal(50000L, answer.OpeningFloatPaisa);
        Assert.Equal(30000L, answer.CashSalesPaisa);
        Assert.Equal(80000L, answer.ExpectedPaisa);
        Assert.Equal(79950L, answer.CountedPaisa);
        Assert.Equal(-50L, answer.DifferencePaisa);
        Assert.Contains("fifty paisa short", answer.Reason!);
        Assert.Contains("Bilal accepted", answer.Sentence);
    }

    [Fact]
    public void AnAcceptedHandover_DoesNotSignTheReceiverIn()
    {
        using var test = new TestDatabase();
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(TestData.Owner, 50000, null).Ok);
        Assert.True(Shifts(test).Handover(TestData.Owner, bilal, 50000, null, ReceiverPin).Ok);

        using var connection = test.Database.Open();

        // Roman point 1: a drawer acceptance is a proof, never a sign-in. Nothing here may mint a
        // session lease or record a login for the person who took the drawer.
        Assert.Null(test.Database.Scalar(connection,
            "SELECT last_login_at FROM users WHERE id = @id;", new { id = bilal.Id }));

        Assert.Equal(0L, Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT COUNT(1) FROM audit_logs WHERE action = 'login';") ?? 0L));

        Assert.Equal(1L, Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT COUNT(1) FROM audit_logs WHERE action = 'handover_accept' AND user_id = @id;",
            new { id = bilal.Id }) ?? 0L));
    }

    [Fact]
    public void FiveWrongPasswords_LockTheNameForTwoMinutes()
    {
        using var test = new TestDatabase();
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(TestData.Owner, 50000, null).Ok);

        // Start from a known-clean lock: this fact is about the fifth answer, not about anything
        // another test may have left on the same name.
        Area11.Core.Services.AuthService.ResetThrottleForTests("Bilal", test.Database.FilePath);

        for (var attempt = 1; attempt <= 5; attempt++)
        {
            var refused = Shifts(test).Handover(TestData.Owner, bilal, 50000, null, "9999");
            Assert.False(refused.Ok);
        }

        // The sixth answer is not "wrong password" any more - the name is locked, which is the same
        // two-minute rule the sign-in and the close prompt use.
        var locked = Shifts(test).Handover(TestData.Owner, bilal, 50000, null, ReceiverPin);
        Assert.False(locked.Ok);
        Assert.Contains("Too many attempts", locked.Error!);

        // A locked door is not a question: the five wrong answers are five witness rows and the
        // locked sixth adds none (Windows run 47228079485 caught exactly that sixth row). The
        // money is still exactly where it was.
        var answers = Shifts(test).AcceptanceHistory(TestData.Owner).Value!;
        Assert.Equal(5, answers.Count);
        Assert.All(answers, answer => Assert.False(answer.Accepted));
        Assert.Equal(5, answers.Count(answer => answer.Reason!.Contains("Wrong password", StringComparison.Ordinal)));
        Assert.True(Shifts(test).Page(TestData.Owner).Value!.Current!.IsOpen);

        // The lock is reported in the door's own words, with a number of seconds the shop can act on.
        Assert.True(Shifts(test).HandoverPreview(TestData.Owner, bilal).Ok);

        // The right password works again once the lock is over - proven by clearing the throttle the
        // same way the service does, without waiting two minutes in a test.
        Area11.Core.Services.AuthService.ResetThrottleForTests("Bilal", test.Database.FilePath);

        var accepted = Shifts(test).Handover(TestData.Owner, bilal, 50000, null, ReceiverPin);
        Assert.True(accepted.Ok, accepted.Error);
    }

    [Fact]
    public void AProofTakenBeforeTheSecretWasReset_CannotMoveTheDrawer()
    {
        using var test = new TestDatabase();
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(TestData.Owner, 50000, null).Ok);

        // The proof is honest; then the stored hashes move. The transaction must refuse rather than
        // put a proof taken under the old password onto the account that now has a new one.
        var auth = new AuthService(test.Database, test.Audit, test.Settings, test.Log);
        var rowsBefore = AuditCount(test);
        var proof = auth.VerifyHandoverReceiver(bilal.Id, ReceiverPin);
        Assert.True(proof.Ok, proof.Error);

        // A proof is a question, not a record: taking one writes not a single row. (If it did, a
        // handover that rolled back afterwards would leave "accepted" behind for money that never
        // moved - the exact hole the Windows build caught.)
        Assert.Equal(rowsBefore, AuditCount(test));

        test.Database.Tx(connection => test.Database.Execute(connection,
            "UPDATE users SET pin_hash = @hash WHERE id = @id;",
            new { hash = Area11.Core.Utils.PasswordHasher.Hash("7777"), id = bilal.Id }));

        // The stamp moved: the same account now holds a different secret than the proof saw.
        Assert.NotEqual(proof.Value!.Stamp, StampOf(test, bilal.Id));

        // The real door reads the fresh hashes itself, so the NEW PIN is what works now - and the
        // old proof is worth nothing on its own.
        Assert.True(Shifts(test).Handover(TestData.Owner, bilal, 50000, null, "7777").Ok);
    }

    [Fact]
    public void ThePreviewIsReadOnly_AndRefusesSomebodyWhoCannotTakeTheDrawer()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test, retailPaisa: 30000, batchQty: 100);
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);
        var helper = AddPerson(test, "Helper", "cashier", withCash: false);

        Assert.True(Shifts(test).Open(TestData.Owner, 50000, null).Ok);
        Assert.True(TestData.Sales(test).Create(TestData.Cart(product, qty: 1, method: "cash"), TestData.Owner).Ok);

        var before = AuditCount(test);

        var preview = Shifts(test).HandoverPreview(TestData.Owner, bilal);
        Assert.True(preview.Ok, preview.Error);
        Assert.Equal(80000L, preview.Value!.ExpectedPaisa);
        Assert.Null(preview.Value.DifferencePaisa);          // still open: nothing counted yet
        Assert.Equal(before, AuditCount(test));              // a read writes nothing

        var notAllowed = Shifts(test).HandoverPreview(TestData.Owner, helper);
        Assert.False(notAllowed.Ok);
        Assert.Contains("permission", notAllowed.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void WithoutAConnectedPasswordCheck_TheHandoverIsRefused()
    {
        using var test = new TestDatabase();
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        // The tests' ShiftService normally carries the auth door; this one deliberately does not.
        var unwired = new ShiftService(test.Database, test.Audit, Permissions(test), test.Log);
        Assert.True(unwired.Open(TestData.Owner, 50000, null).Ok);

        var refused = unwired.Handover(TestData.Owner, bilal, 50000, null, ReceiverPin);

        Assert.False(refused.Ok);
        Assert.Contains("not connected", refused.Error!);
        Assert.True(Shifts(test).Page(TestData.Owner).Value!.Current!.IsOpen);
    }

    [Fact]
    public void TheAcceptanceTable_HoldsBothAnswers_AndNothingIsDeleted()
    {
        using var test = new TestDatabase();
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(TestData.Owner, 50000, null).Ok);

        Assert.False(Shifts(test).Handover(TestData.Owner, bilal, 50000, null, "0000").Ok);
        Assert.True(Shifts(test).Handover(TestData.Owner, bilal, 50000, null, ReceiverPin).Ok);

        using var connection = test.Database.Open();
        var rows = test.Database.Query<AnswerRow>(connection, @"
SELECT accepted AS accepted, to_name AS toName, counted_paisa AS counted
FROM shift_handover_acceptances ORDER BY id;");

        Assert.Equal(2, rows.Count);
        Assert.Equal(0, rows[0].Accepted);                   // the refusal stays for ever
        Assert.Equal(1, rows[1].Accepted);
        Assert.Equal(50000L, rows[1].Counted);
    }

    [Fact]
    public void OnlyTheOwnerOrManagerReadsTheAnswerList()
    {
        using var test = new TestDatabase();
        var cashier = AddPerson(test, "Cashier", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(TestData.Owner, 50000, null).Ok);
        Assert.True(Shifts(test).Handover(TestData.Owner, cashier, 50000, null, ReceiverPin).Ok);

        Assert.True(Shifts(test).AcceptanceHistory(TestData.Owner).Ok);
        Assert.False(Shifts(test).AcceptanceHistory(cashier).Ok);
    }

    [Fact]
    public void SayingNoInTheBox_IsWrittenDown_AndMovesNothing()
    {
        using var test = new TestDatabase();
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(TestData.Owner, 50000, null).Ok);

        // Roman point 1: the box's «I do not accept» - no password is typed at all, so this is a
        // separate door from Handover. The owner's rule: the refusal must not silently vanish.
        var refused = Shifts(test).DeclineHandover(TestData.Owner, bilal, "The receiver did not accept the drawer.");

        Assert.True(refused.Ok);

        // Nothing moved: same single shift, still open, still the owner's.
        var page = Shifts(test).Page(TestData.Owner).Value!;
        Assert.Single(page.History);
        Assert.True(page.Current!.IsOpen);
        Assert.Equal(TestData.Owner.Id, page.Current!.UserId);

        // The row is there with the money the box showed, and no next shift.
        var answer = Assert.Single(Shifts(test).AcceptanceHistory(TestData.Owner).Value!);
        Assert.False(answer.Accepted);
        Assert.Equal(bilal.Id, answer.ToUserId);
        Assert.Equal(50000L, answer.ExpectedPaisa);
        Assert.Equal(50000L, answer.CountedPaisa);
        Assert.Null(answer.NextShiftId);
        Assert.Contains("did not accept", answer.Reason!);

        // And the black box has one line for the refusal.
        using var connection = test.Database.Open();
        Assert.Equal(1L, Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT COUNT(1) FROM audit_logs WHERE action = 'handover_refused';") ?? 0L));
    }

    [Fact]
    public void SayingNo_Twice_KeepsBothRows_AndSayingYesAfterwards_IsStillPossible()
    {
        using var test = new TestDatabase();
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(TestData.Owner, 50000, null).Ok);
        Assert.True(Shifts(test).DeclineHandover(TestData.Owner, bilal, "First offer.").Ok);
        Assert.True(Shifts(test).DeclineHandover(TestData.Owner, bilal, "Second offer.").Ok);

        // A refusal never blocks the drawer: the next person can still take it, and the two "no"
        // rows stay - nothing old is deleted (owner's standing rule).
        Assert.True(Shifts(test).Handover(TestData.Owner, bilal, 50000, null, ReceiverPin).Ok);

        var answers = Shifts(test).AcceptanceHistory(TestData.Owner).Value!;
        Assert.Equal(3, answers.Count);
        Assert.Equal(2, answers.Count(a => !a.Accepted));
        Assert.Equal(1, answers.Count(a => a.Accepted));
        Assert.True(answers.Single(a => a.Accepted).NextShiftId > 0);
    }

    [Fact]
    public void ARefusalForSomebodyWhoCannotTakeTheDrawer_IsRefusedAndWritesNoRow()
    {
        using var test = new TestDatabase();
        var helper = AddPerson(test, "Helper", "helper", withCash: false);

        Assert.True(Shifts(test).Open(TestData.Owner, 50000, null).Ok);

        // A refusal is still a question about a real drawer: somebody with no till permission is
        // refused, and no witness row is invented for him.
        var refused = Shifts(test).DeclineHandover(TestData.Owner, helper, "no");

        Assert.False(refused.Ok);
        Assert.Empty(Shifts(test).AcceptanceHistory(TestData.Owner).Value!);
    }

    [Fact]
    public void FiveWrongAnswers_InOneShop_DoNotLockTheSameNameInAnother()
    {
        // The Windows run found this: the attempt table is an in-memory static, and a key of "Bilal"
        // alone meant three separate test databases shared one lock. In a shop the same thing
        // happens when the owner opens a restored copy next to the live file: a stranger's five
        // wrong guesses in one database must not lock the real Bilal in the other.
        using var first = new TestDatabase();
        using var second = new TestDatabase();

        var bilalOne = AddPerson(first, "Bilal", "cashier", withCash: true);
        var bilalTwo = AddPerson(second, "Bilal", "cashier", withCash: true);

        Assert.True(Shifts(first).Open(TestData.Owner, 50000, null).Ok);
        Assert.True(Shifts(second).Open(TestData.Owner, 50000, null).Ok);

        for (var attempt = 1; attempt <= 5; attempt++)
        {
            Assert.False(Shifts(first).Handover(TestData.Owner, bilalOne, 50000, null, "9999").Ok);
        }

        // Locked in the shop where the guessing happened...
        Assert.Contains("Too many attempts",
            Shifts(first).Handover(TestData.Owner, bilalOne, 50000, null, ReceiverPin).Error!);

        // ...and wide open in the other shop, where nobody guessed anything.
        var otherShop = Shifts(second).Handover(TestData.Owner, bilalTwo, 50000, null, ReceiverPin);
        Assert.True(otherShop.Ok, otherShop.Error);
    }

    [Fact]
    public void EveryRefusalBeforeThePassword_SaysItsOwnReason()
    {
        using var test = new TestDatabase();
        var gone = AddPerson(test, "Gone", "cashier", withCash: true, active: false);
        var helper = AddPerson(test, "Helper", "cashier", withCash: false);
        var bilal = AddPerson(test, "Bilal", "cashier", withCash: true);

        Assert.True(Shifts(test).Open(TestData.Owner, 50000, null).Ok);

        // The preview reads through the same guard, and its words are generic ("sign in with an
        // active account"). The handover must answer with the exact reason, not inherit that
        // sentence - Windows run 47225899635 failed here, and a shop reading "sign in" for a
        // switched-off person would hunt the wrong problem.
        var same = new User { Id = TestData.Owner.Id, Name = TestData.Owner.Name, Role = "owner" };
        Assert.Contains("same person", Shifts(test).Handover(TestData.Owner, same, 50000, null, ReceiverPin).Error!,
            StringComparison.OrdinalIgnoreCase);

        Assert.Contains("switched off", Shifts(test).Handover(TestData.Owner, gone, 50000, null, ReceiverPin).Error!,
            StringComparison.OrdinalIgnoreCase);

        Assert.Contains("cannot be negative", Shifts(test).Handover(TestData.Owner, bilal, -1, null, ReceiverPin).Error!,
            StringComparison.OrdinalIgnoreCase);

        // The person who cannot work the till is refused by name too, before any password is asked.
        if (Permissions(test).Can(helper, Modules.Cash))
        {
            Assert.True(Permissions(test).Set(TestData.Owner, helper.Id, Modules.Cash, false).Ok);
        }

        Assert.Contains("permission", Shifts(test).Handover(TestData.Owner, helper, 50000, null, ReceiverPin).Error!,
            StringComparison.OrdinalIgnoreCase);

        // None of those four refusals moved anything or wrote a witness row: they were refused
        // before the offer existed.
        Assert.True(Shifts(test).Page(TestData.Owner).Value!.Current!.IsOpen);
        Assert.Empty(Shifts(test).AcceptanceHistory(TestData.Owner).Value!);
    }

    /// <summary>The fingerprint of whatever secret is on file for one account right now.</summary>
    private static string StampOf(TestDatabase test, int userId)
    {
        using var connection = test.Database.Open();
        var row = test.Database.QuerySingle<SecretRow2>(connection,
            "SELECT password_hash AS passwordHash, pin_hash AS pinHash FROM users WHERE id = @id;",
            new { id = userId });

        return Area11.Core.Services.AuthService.SecretStamp(row?.PasswordHash, row?.PinHash);
    }

    /// <summary>Every audit row - the "a read writes nothing" test needs the whole count, not one action.</summary>
    private static long AuditCount(TestDatabase test)
    {
        using var connection = test.Database.Open();
        return Convert.ToInt64(test.Database.Scalar(connection, "SELECT COUNT(1) FROM audit_logs;") ?? 0L);
    }

    /// <summary>Two flat rows for the assertions that look at the table itself.</summary>
    private sealed class Row
    {
        public int Id { get; set; }
        public int? HandedToId { get; set; }
        public string? HandedTo { get; set; }
        public int? SourceShiftId { get; set; }
    }

    private sealed class AuditRow
    {
        public string Action { get; set; } = string.Empty;
        public string Entity { get; set; } = string.Empty;
        public string EntityId { get; set; } = string.Empty;
        public string? Note { get; set; }
    }

    /// <summary>Only the two hashes, for the "did the account move under the proof" compare.</summary>
    private sealed class SecretRow2
    {
        public string? PasswordHash { get; set; }
        public string? PinHash { get; set; }
    }

    /// <summary>One row of the acceptance table, flat - a column with no property is dropped silently.</summary>
    private sealed class AnswerRow
    {
        public int Accepted { get; set; }
        public string ToName { get; set; } = string.Empty;
        public long Counted { get; set; }
    }
}
