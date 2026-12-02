using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// The two kinds of alert (D-50) and the light door.
///
/// The owner's rule from 16.4 has not moved: money or stock that is wrong now is ended only by the
/// owner, with a written reason. What is new is the other door - a *reminder* (an open drawer from an
/// earlier day, a bill that only needs a confirming word) may be put away by anybody, because it
/// blocks nobody and hides no money.
///
/// These tests pin the line between the two doors, because that line is the whole safety of the
/// feature: a cashier must never be able to silence "stock is minus" with one click.
/// </summary>
public sealed class AlertKindTests
{
    private static AlertService Alerts(TestDatabase test) => TestData.Alerts(test);

    /// <summary>Puts one medicine below its reorder level (TestData sets reorder_level = 10).</summary>
    private static int LowShelf(TestDatabase test, string name, double qty)
    {
        var product = TestData.AddProduct(test, batchQty: qty, name: name);
        Assert.True(product > 0);
        return product;
    }

    /// <summary>Writes a shift row with the hour the test needs - the drawer of "yesterday".</summary>
    private static int OpenDrawer(TestDatabase test, DateTime openedAt)
    {
        return test.Database.Tx(connection =>
        {
            test.Database.Execute(connection, @"
INSERT INTO shifts(user_id, opened_at, opening_float_paisa, expected_paisa, actual_paisa,
                   difference_paisa, status)
VALUES(@userId, @at, 0, 0, 0, 0, 'open');",
                new { userId = TestData.Owner.Id, at = openedAt.ToString("yyyy-MM-dd HH:mm:ss") });

            return (int)test.Database.NextId(connection);
        });
    }

    private static void ExpireEverything(TestDatabase test, int productId)
    {
        test.Database.Tx(connection =>
        {
            test.Database.Execute(connection,
                "UPDATE batches SET expiry_date = '2020-01-31' WHERE product_id = @productId;",
                new { productId });

            return 0;
        });
    }

    [Fact]
    public void ShelvesBelowTheReorderLevel_BecomeOneFoldedLine()
    {
        using var test = new TestDatabase();
        LowShelf(test, "Panadol 500mg", 2);
        LowShelf(test, "Augmentin 625mg", 1);

        var report = Alerts(test).Report();

        // Two medicines, one line: the owner asked for a count, not a wall of names.
        Assert.Equal(1, report.LowStockCount);

        var low = report.Live.Single(alert => alert.Type == "lowstock");
        Assert.Equal(2, low.Count);
        Assert.Equal("lowstock:2", low.Key);
        Assert.Contains("2 medicines", low.Title);
        Assert.Contains("reorder level", low.Title);
        Assert.Contains("buy them", low.Detail);

        // Serious: a shelf that is nearly empty is a decision about money, not housekeeping.
        Assert.True(low.IsSerious);
        Assert.False(low.IsLight);
    }

    [Fact]
    public void AFullShelf_RaisesNoLowStockLine()
    {
        using var test = new TestDatabase();
        TestData.AddProduct(test, batchQty: 100);

        var report = Alerts(test).Report();

        Assert.Equal(0, report.LowStockCount);
        Assert.Empty(report.Live);
    }

    [Fact]
    public void AnExpiredBatch_IsSeriousAndShowsTheMoneyAtCost()
    {
        using var test = new TestDatabase();

        // 4 tablets at cost 20000 paisa (Rs 200) = Rs 800 written off if nobody acts.
        var product = TestData.AddProduct(test, costPaisa: 20000, batchQty: 4, name: "Calpol syrup");
        ExpireEverything(test, product);

        var report = Alerts(test).Report();

        Assert.Equal(1, report.ExpiredCount);

        var expired = report.Live.Single(alert => alert.Type == "expired");
        Assert.True(expired.IsSerious);
        Assert.Contains("1 batch has expired", expired.Title);
        Assert.Contains("800", expired.Title);
        Assert.Contains("write them off", expired.Detail);
    }

    [Fact]
    public void NearingExpiry_IsAGreenReminderAndCanBePutAway()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test, batchQty: 100, name: "Calpol syrup");

        test.Database.Tx(connection => test.Database.Execute(connection,
            "UPDATE batches SET expiry_date = date('now','localtime','+30 days') WHERE product_id = @productId;",
            new { productId = product }));

        var report = Alerts(test).Report();
        var reminder = report.Live.Single(alert => alert.Type == AlertService.TypeExpirySoon);

        Assert.Equal(AlertSeverity.Green, reminder.Severity);
        Assert.Equal(AlertSeverity.Green, report.BellSeverity);
        Assert.True(reminder.IsLight);
        Assert.Contains("nearing expiry", reminder.Title, StringComparison.Ordinal);
        Assert.True(Alerts(test).DismissLight(TestData.Cashier(test), reminder.Key).Ok);
        Assert.Equal(AlertSeverity.None, Alerts(test).Report().BellSeverity);
    }

    [Fact]
    public void ADrawerLeftOpenFromYesterday_IsAReminder()
    {
        using var test = new TestDatabase();
        var shiftId = OpenDrawer(test, DateTime.Today.AddDays(-1).AddHours(21));

        var report = Alerts(test).Report();

        Assert.Equal(1, report.ShiftOpenCount);

        var drawer = report.Live.Single();
        Assert.Equal("shift_open:" + shiftId, drawer.Key);
        Assert.Equal("Drawer left open", drawer.TypeLabel);
        Assert.True(drawer.IsLight);
        Assert.False(drawer.IsSerious);
        Assert.Contains(TestData.SeedOwnerName, drawer.Detail);
    }

    [Fact]
    public void TodaysOpenDrawer_IsNotAReminder()
    {
        using var test = new TestDatabase();

        // Opening the drawer this morning is normal - the shift page is looking after it.
        OpenDrawer(test, DateTime.Now);

        Assert.Equal(0, Alerts(test).Report().ShiftOpenCount);
    }

    [Fact]
    public void TheBell_SeparatesTheOwnerSWorkFromTheHousekeeping()
    {
        using var test = new TestDatabase();

        TestData.AddProduct(test, batchQty: -3); // legacy fixture, not a new D-93 sale

        OpenDrawer(test, DateTime.Today.AddDays(-2).AddHours(20));

        var report = Alerts(test).Report();

        Assert.Equal(1, report.SeriousCount);
        Assert.Equal(1, report.LightCount);
        Assert.Equal(2, report.LiveCount);

        Assert.Contains("1 needs the owner", report.BellText);
        Assert.Contains("1 reminder", report.BellText);
    }

    [Fact]
    public void AnEmptyBoard_SaysSoInTheBell()
    {
        using var test = new TestDatabase();

        var report = Alerts(test).Report();

        Assert.False(report.HasLive);
        Assert.Equal("Nothing needs attention.", report.BellText);
        Assert.Equal(string.Empty, report.SummaryText);
    }

    [Fact]
    public void ACashierCanPutAReminderAway()
    {
        using var test = new TestDatabase();
        var cashier = TestData.Cashier(test);
        var shiftId = OpenDrawer(test, DateTime.Today.AddDays(-1).AddHours(21));

        var result = Alerts(test).DismissLight(cashier, "shift_open:" + shiftId);

        Assert.True(result.Ok, result.Error);

        var after = Alerts(test).Report();
        Assert.Equal(0, after.LiveCount);

        // Nothing was hidden from the record: the row says who put it away and, in plain words, that
        // nobody wrote a reason.
        var ended = after.Ended.Single();
        Assert.Equal("Cashier", ended.EndedBy);
        Assert.Equal("seen by Cashier", ended.Reason);
    }

    [Fact]
    public void ACashierCannotPutAProblemAway()
    {
        using var test = new TestDatabase();
        var cashier = TestData.Cashier(test);

        TestData.AddProduct(test, batchQty: -3); // legacy fixture, not a new D-93 sale

        var negative = Alerts(test).Report().Live.Single(alert => alert.Type == "negstock");

        var result = Alerts(test).DismissLight(cashier, negative.Key);

        Assert.False(result.Ok);
        Assert.Contains("owner", result.Error!);

        // And it is still on the board: a refused click must change nothing.
        Assert.Equal(1, Alerts(test).Report().LiveCount);
    }

    [Fact]
    public void PuttingAReminderAway_IsWrittenInTheBlackBox()
    {
        using var test = new TestDatabase();
        var cashier = TestData.Cashier(test);
        var shiftId = OpenDrawer(test, DateTime.Today.AddDays(-1).AddHours(21));

        Alerts(test).DismissLight(cashier, "shift_open:" + shiftId);

        using var connection = test.Database.Open();
        var action = test.Database.QuerySingle<string>(connection, @"
SELECT action FROM audit_logs
WHERE module = 'Alerts' AND entity_id = @id
ORDER BY id DESC LIMIT 1;",
            new { id = "shift_open:" + shiftId });

        Assert.Equal("alert_seen", action);
    }

    [Fact]
    public void AnUnknownKey_IsRefused()
    {
        using var test = new TestDatabase();

        Assert.False(Alerts(test).DismissLight(TestData.Owner, "nonsense:12").Ok);
        Assert.False(Alerts(test).DismissLight(TestData.Owner, string.Empty).Ok);
        Assert.False(Alerts(test).DismissLight(null, "shift_open:1").Ok);
    }

    [Fact]
    public void TheOwner_CanStillEndAProblemWithAReason()
    {
        using var test = new TestDatabase();

        TestData.AddProduct(test, batchQty: -3); // legacy fixture, not a new D-93 sale

        var negative = Alerts(test).Report().Live.Single(alert => alert.Type == "negstock");

        Assert.True(Alerts(test).Dismiss(TestData.Owner, negative.Key, "counted the shelf").Ok);
        Assert.Equal(0, Alerts(test).Report().LiveCount);
    }

    [Theory]
    [InlineData("shift_open", true, AlertSeverity.Green)]
    [InlineData("provisional_linked", true, AlertSeverity.Green)]
    [InlineData("expiry_soon", true, AlertSeverity.Green)]
    [InlineData("negstock", false, AlertSeverity.Red)]
    [InlineData("lowstock", false, AlertSeverity.Yellow)]
    [InlineData("expired", false, AlertSeverity.Red)]
    [InlineData("quarantine", false, AlertSeverity.Yellow)]
    [InlineData("supplier_cutoff", false, AlertSeverity.Yellow)]
    [InlineData("shift_opening_difference", false, AlertSeverity.Red)]
    [InlineData("shift_closing_difference", false, AlertSeverity.Red)]
    public void TheKindOfAnAlert_IsDecidedInOnePlace(string type, bool isReminder, AlertSeverity severity)
    {
        Assert.Equal(isReminder, AlertItem.IsReminderType(type));

        var alert = new AlertItem { Type = type };
        Assert.Equal(isReminder, alert.IsLight);
        Assert.Equal(!isReminder, alert.IsSerious);
        Assert.Equal(severity, alert.Severity);
    }

    [Fact]
    public void TheBell_UsesTheMostSevereActiveColour()
    {
        var report = new AlertReport();
        Assert.Equal(AlertSeverity.None, report.BellSeverity);

        report.Live.Add(new AlertItem { Type = "expiry_soon" });
        Assert.Equal(AlertSeverity.Green, report.BellSeverity);

        report.Live.Add(new AlertItem { Type = "lowstock" });
        Assert.Equal(AlertSeverity.Yellow, report.BellSeverity);

        report.Live.Add(new AlertItem { Type = "shift_closing_difference" });
        Assert.Equal(AlertSeverity.Red, report.BellSeverity);

        report.Live.Clear();
        Assert.Equal(AlertSeverity.None, report.BellSeverity);
    }

    [Fact]
    public void EveryKind_HasAWordForTheScreen()
    {
        var labels = new[]
        {
            "negstock", "quarantine", "provisional", "provisional_linked",
            "supplier_cutoff", "lowstock", "expired", "expiry_soon", "shift_open",
            "shift_opening_difference", "shift_closing_difference"
        };

        foreach (var type in labels)
        {
            var label = new AlertItem { Type = type }.TypeLabel;

            // A raw key on the screen ("lowstock") is the thing that makes a shop app look unfinished.
            Assert.NotEqual(type, label);
            Assert.False(string.IsNullOrWhiteSpace(label));
        }
    }

    // ---------------------------------------------------------------------------------------
    // Point 2: the board's four filter boxes and the "same medicine" a stock line must open.
    // ---------------------------------------------------------------------------------------

    [Theory]
    [InlineData("shift_open", true, false)]
    [InlineData("shift_opening_difference", true, false)]
    [InlineData("shift_closing_difference", true, false)]
    [InlineData("negstock", false, true)]
    [InlineData("quarantine", false, true)]
    [InlineData("supplier_cutoff", false, true)]
    [InlineData("lowstock", false, true)]
    [InlineData("expired", false, true)]
    [InlineData("expiry_soon", false, true)]
    [InlineData("provisional", false, false)]
    [InlineData("provisional_linked", false, false)]
    public void EveryKind_BelongsToExactlyOneFilterBox(string type, bool cashShift, bool stock)
    {
        // One list decides the boxes, and no kind may fall into two: a line that is in both boxes
        // would disappear from "Other" and from neither of the two the owner actually checks.
        Assert.Equal(cashShift, AlertItem.IsCashShiftType(type));
        Assert.Equal(stock, AlertItem.IsStockType(type));
        Assert.False(cashShift && stock);

        var alert = new AlertItem { Type = type };
        Assert.Equal(cashShift, alert.IsCashShift);
        Assert.Equal(stock, alert.IsStock);
    }

    [Fact]
    public void AMinusStockLine_CarriesItsOwnMedicine()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test, batchQty: -3, name: "Panadol 500mg"); // legacy minus row

        var line = Alerts(test).Report().Live.Single(alert => alert.Type == "negstock");

        // Without this the page could only open "some" medicine, which is worse than opening none.
        Assert.Equal(product, line.ProductId);
    }

    [Fact]
    public void AFoldedLowShelfLine_NamesItsWorstShelf()
    {
        using var test = new TestDatabase();
        LowShelf(test, "Augmentin 625mg", 1);
        var almostEmpty = LowShelf(test, "Panadol 500mg", 0);

        var line = Alerts(test).Report().Live.Single(alert => alert.Type == "lowstock");

        // The query orders lowest first, so the medicine the operator most needs is the one opened.
        Assert.Equal(almostEmpty, line.ProductId);
        Assert.Equal(2, line.Count);
    }

    [Fact]
    public void AnExpiredBatchLine_CarriesTheMedicine_AndAShiftLineCarriesNone()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        ExpireEverything(test, product);

        var line = Alerts(test).Report().Live.Single(alert => alert.Type == "expired");
        Assert.Equal(product, line.ProductId);

        using var shop = new TestDatabase();
        var shift = OpenDrawer(shop, DateTime.Today.AddDays(-1));

        var shiftLine = Alerts(shop).Report().Live.Single(alert => alert.Type == "shift_open");
        Assert.Equal(0, shiftLine.ProductId);
        Assert.True(shiftLine.IsCashShift);
        Assert.Equal(shift, shiftLine.EntityId);
    }

    /// <summary>
    /// The board's four boxes, run on the same data the page reads: each live line must appear in
    /// exactly one of cash/shift, stock/expiry or "other", and "All" must hold them all. A line in
    /// two boxes would vanish from "Other"; a line in none would vanish from every box but "All".
    /// </summary>
    [Fact]
    public void TheFourFilterBoxes_SplitTheBoardWithoutLosingALine()
    {
        using var test = new TestDatabase();

        LowShelf(test, "Panadol 500mg", 1);                          // lowstock  -> stock
        TestData.AddProduct(test, batchQty: -3, name: "Augmentin 625mg"); // negstock -> stock
        OpenDrawer(test, DateTime.Today.AddDays(-1));                 // shift_open -> cash

        var live = Alerts(test).Report().Live;
        Assert.True(live.Count >= 3, "the test needs at least three live lines");

        var cash = live.Count(line => line.IsCashShift);
        var stock = live.Count(line => line.IsStock);
        var other = live.Count(line => !line.IsCashShift && !line.IsStock);

        Assert.True(cash >= 1);
        Assert.True(stock >= 2);
        Assert.Equal(live.Count, cash + stock + other);
    }
}
