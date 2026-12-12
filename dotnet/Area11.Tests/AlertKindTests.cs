using System.Globalization;
using System.IO;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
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

    private static void RecordLegacyDismissal(TestDatabase test, string key, string type, int entityId,
        string identityKind)
    {
        test.Database.Tx(connection =>
        {
            test.Database.Execute(connection, @"
INSERT INTO alert_dismissals(alert_key, alert_type, entity_id, reason, user_name, created_at)
VALUES(@key, @type, @entityId, 'legacy decision', 'Owner', '2026-11-29 10:00:00');",
                new { key, type, entityId });
            var dismissalId = test.Database.NextId(connection);
            test.Database.Execute(connection, @"
INSERT INTO alert_dismissal_legacy_identity(dismissal_id, identity_kind)
VALUES(@dismissalId, @identityKind);", new { dismissalId, identityKind });
            return 0;
        });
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

    /// <summary>Moves one medicine's batches to a chosen number of days from today.</summary>
    private static int ExpiringIn(TestDatabase test, string name, int days)
    {
        var product = TestData.AddProduct(test, batchQty: 40, name: name);
        var date = DateTime.ParseExact(Clock.Today(), "yyyy-MM-dd", CultureInfo.InvariantCulture)
            .AddDays(days)
            .ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        test.Database.Tx(connection => test.Database.Execute(connection,
            "UPDATE batches SET expiry_date = @date WHERE product_id = @productId;",
            new { productId = product, date }));

        return product;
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
    public void ShelvesBelowTheReorderLevel_GetOneLineEach_KeyedByMedicine()
    {
        using var test = new TestDatabase();
        var panadol = LowShelf(test, "Panadol 500mg", 2);
        var augmentin = LowShelf(test, "Augmentin 625mg", 1);

        // Before product identities, lowstock:<count> meant the whole folded set. Here the old
        // count (2) equals Augmentin's product id (2): the preserved row must remain history only,
        // never silence today's product-level alert.
        Assert.Equal(2, augmentin);
        RecordLegacyDismissal(test, "lowstock:2", "lowstock", 2, "lowstock_group");
        RecordLegacyDismissal(test, "expired:4", "expired", 4, "expired_group");
        RecordLegacyDismissal(test, "expiry_soon:3", "expiry_soon", 3, "expiry_legacy");

        var report = Alerts(test).Report();

        // Roman III (owner, Dec 2026): the fold is gone. One low shelf, one line, one key.
        // The old key carried the COUNT of low shelves, so buying one medicine changed the key
        // and its dismissal stopped applying - it looked like one alert had cleared them all.
        Assert.Equal(2, report.LowStockCount);

        var lines = report.Live.Where(alert => alert.Type == "lowstock").ToList();
        Assert.Equal(2, lines.Count);
        Assert.Equal(
            new List<string> { "lowstock:" + panadol, "lowstock:" + augmentin }.OrderBy(key => key, StringComparer.Ordinal).ToList(),
            lines.Select(line => line.Key).OrderBy(key => key, StringComparer.Ordinal).ToList());
        var legacyHistory = Alerts(test).Ended().ToDictionary(item => item.Type, StringComparer.Ordinal);
        Assert.Equal("Legacy low-stock group (2 product(s))", legacyHistory["lowstock"].Title);
        Assert.Equal("Legacy expired-stock group (4 batch(es))", legacyHistory["expired"].Title);
        Assert.Equal("Legacy near-expiry group (3 batch(es))", legacyHistory["expiry_soon"].Title);

        // The point is not which number appears - product ids are 1 and 2 in a fresh database - but
        // that the key follows the MEDICINE and never the number of low shelves. A third shelf must
        // therefore create a third key rather than renumber the two that are already there.
        var third = LowShelf(test, "Calpol syrup", 1);
        var keysBefore = lines.Select(line => line.Key).ToList();
        var withThird = Alerts(test).Report().Live.Where(alert => alert.Type == "lowstock").ToList();
        Assert.Equal(3, withThird.Count);
        Assert.All(keysBefore, key => Assert.Contains(withThird, line => line.Key == key));
        Assert.Contains(withThird, line => line.Key == "lowstock:" + third);

        // Each line names its own medicine and quotes its own two numbers.
        var panadolLine = lines.Single(line => line.ProductId == panadol);
        Assert.Contains("Panadol 500mg", panadolLine.Title);
        Assert.Contains("reorder level", panadolLine.Title);
        Assert.Contains("on the shelf:", panadolLine.Detail);
        Assert.Contains("reorder level:", panadolLine.Detail);
        Assert.Equal(1, panadolLine.Count);
        Assert.Equal(new[] { panadol }, panadolLine.ProductIds);

        // Serious: a shelf that is nearly empty is a decision about money, not housekeeping.
        Assert.All(lines, line => Assert.True(line.IsSerious));
        Assert.All(lines, line => Assert.False(line.IsLight));

        // The same text key now carries two identities: history keeps both the old aggregate
        // decision and the new product-specific decision, with the latter named by product id.
        var currentKey = "lowstock:" + augmentin;
        Assert.True(Alerts(test).Dismiss(TestData.Owner, currentKey, "counted current shelf").Ok);
        var sameKeyHistory = Alerts(test).Ended().Where(item => item.Key == currentKey).ToList();
        Assert.Equal(2, sameKeyHistory.Count);
        Assert.Contains(sameKeyHistory, item => item.Title == "Legacy low-stock group (2 product(s))");
        Assert.Contains(sameKeyHistory, item => item.Title == "Augmentin 625mg");
    }

    /// <summary>
    /// The exact fault the owner reported, in one test: two low shelves, buy enough of one of
    /// them, and the other one must still be there with its own dismissal still meaningful.
    /// </summary>
    [Fact]
    public void BuyingOneMedicine_LeavesTheOtherLowShelf_AndItsDismissalStillApplies()
    {
        using var test = new TestDatabase();
        var panadol = LowShelf(test, "Panadol 500mg", 1);
        var augmentin = LowShelf(test, "Augmentin 625mg", 1);
        var before = Alerts(test).Report().Live.Where(alert => alert.Type == "lowstock").ToList();
        Assert.Equal(2, before.Count);

        // The shop puts the Augmentin line away, with the reason the box demands. The key is the
        // medicine's own, exactly as the board built it.
        var ownKey = before.Single(line => line.ProductId == augmentin).Key;
        Assert.Equal("lowstock:" + augmentin, ownKey);
        var dismiss = Alerts(test).Dismiss(TestData.Owner, ownKey, "ordered from the company");
        Assert.True(dismiss.Ok, dismiss.Error);

        // One line is silenced; the Panadol line is untouched and still live.
        var afterDismiss = Alerts(test).Report().Live.Where(alert => alert.Type == "lowstock").ToList();
        Assert.Single(afterDismiss);
        Assert.Equal(panadol, afterDismiss[0].ProductId);

        // Now the panadol shelf is filled. Its own line disappears because the shelf is healthy -
        // not because a count changed - and the Augmentin dismissal is still exactly where it was.
        test.Database.Tx(connection => test.Database.Execute(connection,
            "UPDATE batches SET qty_base = 50 WHERE product_id = @id;", new { id = panadol }));

        var afterRestock = Alerts(test).Report().Live.Where(alert => alert.Type == "lowstock").ToList();
        Assert.Empty(afterRestock);

        // Put one back on the shelf: the Augmentin line must NOT reappear behind its dismissal.
        test.Database.Tx(connection => test.Database.Execute(connection,
            "UPDATE batches SET qty_base = 1 WHERE product_id = @id;", new { id = augmentin }));
        var afterAgain = Alerts(test).Report().Live.Where(alert => alert.Type == "lowstock").ToList();
        Assert.Empty(afterAgain);

        // ...and the Panadol line does come back, because nothing was ever said about it.
        test.Database.Tx(connection => test.Database.Execute(connection,
            "UPDATE batches SET qty_base = 1 WHERE product_id = @id;", new { id = panadol }));
        var final = Alerts(test).Report().Live.Where(alert => alert.Type == "lowstock").ToList();
        Assert.Single(final);
        Assert.Equal(panadol, final[0].ProductId);
        Assert.Equal("lowstock:" + panadol, final[0].Key);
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
        Assert.Equal("expired:" + product, expired.Key);
        Assert.Equal(1, expired.Count);
        Assert.Contains("Calpol syrup has expired stock", expired.Title);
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

        // The acknowledgement belongs to this computer only; it is not a shop dismissal/history row.
        Assert.Empty(after.Ended);
        var key = "shift_open:" + shiftId;
        var local = TestData.AlertLocalState(test).Get(key);
        Assert.NotNull(local);
        Assert.True(local!.IsRead);

        var otherCounterState = new AlertLocalStateStore(
            Path.Combine(Path.GetDirectoryName(test.Database.FilePath)!, "other-counter-alerts.db"));
        var otherCounter = new AlertService(test.Database, test.Settings, test.Audit,
            TestData.Permissions(test), test.Log, localState: otherCounterState);
        Assert.Equal(1, otherCounter.Report().ShiftOpenCount);

        using var connection = test.Database.Open();
        Assert.Equal(0, test.Database.QuerySingle<int>(connection,
            "SELECT COUNT(*) FROM alert_dismissals WHERE alert_key = @key;", new { key = "shift_open:" + shiftId }));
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
    public void PuttingAReminderAway_IsStoredOnlyOnThisComputer()
    {
        using var test = new TestDatabase();
        var cashier = TestData.Cashier(test);
        var shiftId = OpenDrawer(test, DateTime.Today.AddDays(-1).AddHours(21));
        var key = "shift_open:" + shiftId;

        Assert.True(Alerts(test).DismissLight(cashier, key).Ok);

        var local = TestData.AlertLocalState(test).Get(key);
        Assert.NotNull(local);
        Assert.True(local!.IsRead);

        using var connection = test.Database.Open();
        Assert.Equal(0, test.Database.QuerySingle<int>(connection,
            "SELECT COUNT(*) FROM alert_dismissals WHERE alert_key = @key;", new { key }));
        Assert.Equal(0, test.Database.QuerySingle<int>(connection, @"
SELECT COUNT(*) FROM audit_logs WHERE module = 'Alerts' AND entity_id = @key AND action = 'alert_seen';",
            new { key }));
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
    [InlineData("stock_mismatch", false, AlertSeverity.Red)]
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
            "supplier_cutoff", "lowstock", "expired", "expiry_soon", "stock_mismatch", "shift_open", "shift_left_open",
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
    [InlineData("stock_mismatch", false, true)]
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
    public void LowShelfLines_AreOrderedLowestFirst()
    {
        using var test = new TestDatabase();
        var augmentin = LowShelf(test, "Augmentin 625mg", 1);
        var almostEmpty = LowShelf(test, "Panadol 500mg", 0);

        var lines = Alerts(test).Report().Live.Where(alert => alert.Type == "lowstock").ToList();

        // The query orders lowest first, so the medicine the operator most needs opens the group.
        Assert.Equal(almostEmpty, lines[0].ProductId);
        Assert.Equal(augmentin, lines[1].ProductId);
        Assert.All(lines, line => Assert.Equal(1, line.Count));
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

    // ---------------------------------------------------------------------------------------
    // Product-based alerts carry the single medicine represented by their stable identity.
    // ---------------------------------------------------------------------------------------

    [Fact]
    public void LowShelfItems_CarryOneMedicineEach_WorstFirst()
    {
        using var test = new TestDatabase();
        LowShelf(test, "Augmentin 625mg", 1);
        var almostEmpty = LowShelf(test, "Panadol 500mg", 0);
        LowShelf(test, "Calpol syrup", 4);
        LowShelf(test, "Brufen 400mg", 7);
        LowShelf(test, "Motilium 10mg", 9);

        var lines = Alerts(test).Report().Live.Where(alert => alert.Type == "lowstock").ToList();

        // Roman III: five low shelves are five lines now, one medicine each. The Products page
        // focuses the one medicine represented by a line; no other product is folded into it.
        Assert.Equal(5, lines.Count);
        Assert.Equal(5, lines.Select(line => line.ProductId).Distinct().Count());
        Assert.All(lines, line => Assert.Single(line.ProductIds));

        // Worst first: the shelf with nothing on it leads.
        Assert.Equal(almostEmpty, lines[0].ProductId);
    }

    [Fact]
    public void ANearingExpiryLine_ListsEachMedicineOnce_NearestDateFirst()
    {
        using var test = new TestDatabase();

        var later = ExpiringIn(test, "Zed syrup", 60);
        var nearest = ExpiringIn(test, "Alpha tablets", 5);

        // A second batch of the same medicine must not repeat its id: one row on the screen is one
        // highlight, and a repeated id would read as two medicines.
        var shared = TestData.AddProduct(test, batchQty: 10, name: "Mid cream");
        test.Database.Tx(connection => test.Database.Execute(connection,
            "UPDATE batches SET expiry_date = date('now','localtime','+12 days') WHERE product_id = @productId;",
            new { productId = shared }));
        test.Database.Tx(connection => test.Database.Execute(connection, @"
INSERT INTO batches(product_id, batch_no, expiry_date, expiry_ym, qty_base, cost_paisa, retail_paisa,
                    is_sample, active, created_at)
VALUES(@productId, 'B-2', date('now','localtime','+40 days'), '2027-06', 5, 20000, 30000, 0, 1, datetime('now'));",
            new { productId = shared }));

        var report = Alerts(test).Report();
        var lines = report.Live.Where(alert => alert.Type == "expiry_soon").ToList();

        // Four batches across three medicines produce three expiry_soon + product items. The shared
        // medicine appears once and carries its same-type batches only as detail/action choices.
        Assert.Equal(3, report.ExpirySoonCount);
        Assert.Equal(3, lines.Count);
        Assert.Equal(nearest, lines[0].ProductId);
        Assert.Equal(shared, lines[1].ProductId);
        Assert.Equal(later, lines[2].ProductId);
        Assert.All(lines, line => Assert.Equal(1, line.Count));
        Assert.All(lines, line => Assert.Equal("expiry_soon:" + line.ProductId, line.Key));
        Assert.Equal(new[] { shared }, lines[1].ProductIds);
        Assert.Equal(2, lines[1].ExpiryBatches.Count);
    }

    [Fact]
    public void ASingleMedicineLine_CarriesJustThatMedicine_AndACashLineCarriesNone()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test, batchQty: -3, name: "Panadol 500mg");

        var minus = Alerts(test).Report().Live.Single(alert => alert.Type == "negstock");
        Assert.Equal(new[] { product }, minus.ProductIds);

        var shiftId = OpenDrawer(test, DateTime.Today.AddDays(-1));
        var drawer = Alerts(test).Report().Live.Single(alert => alert.Key == "shift_open:" + shiftId);
        Assert.Empty(drawer.ProductIds);

        // The single-medicine field stays as it was, so nothing that reads it changes meaning.
        Assert.Equal(0, drawer.ProductId);
    }

    // ---------------------------------------------------------------------------------------
    // Point 2, correction 3: the black box opens on the last 30 days, with the dates visible.
    // ---------------------------------------------------------------------------------------

    [Fact]
    public void TheBlackBoxOpensOnTheLastThirtyDays_AndTheVisibleDatesBoundTheRead()
    {
        using var test = new TestDatabase();
        var today = DateTime.ParseExact(Clock.Today(), "yyyy-MM-dd", CultureInfo.InvariantCulture);

        // Two lines of our own: one inside the default 30 days, one far outside it. The seeded
        // database already writes its own lines "today", so the checks below name OUR ids and
        // never count the whole page.
        RecordAt(test, today.AddDays(-2), "shift_close", "900012");
        RecordAt(test, today.AddDays(-40), "shift_close", "900013");

        var month = TestData.AuditHistory(test).Read(FilterFor(today.AddDays(-29), today), TestData.Owner);
        Assert.True(month.Ok, month.Error);

        // The default period holds the recent line and leaves the 40-day-old one out.
        Assert.Contains(month.Value!.Rows, row => row.EntityId == "900012");
        Assert.DoesNotContain(month.Value.Rows, row => row.EntityId == "900013");

        // Narrowing the boxes to today drops the 2-day-old line; widening them to 60 days brings
        // the old one back. That is exactly what changing the two dates on the screen does.
        var todayOnly = TestData.AuditHistory(test).Read(FilterFor(today, today), TestData.Owner);
        Assert.DoesNotContain(todayOnly.Value!.Rows, row => row.EntityId == "900012");

        var wider = TestData.AuditHistory(test).Read(FilterFor(today.AddDays(-59), today), TestData.Owner);
        Assert.Contains(wider.Value!.Rows, row => row.EntityId == "900013");
    }

    /// <summary>The filter the page builds from its two visible dates.</summary>
    private static AuditFilter FilterFor(DateTime from, DateTime to)
    {
        var filter = new AuditFilter { Limit = 500 };
        filter.FromDate = from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        filter.ToDate = to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return filter;
    }

    /// <summary>One audit line stamped at a chosen day - the only way to test an old period.</summary>
    private static void RecordAt(TestDatabase test, DateTime at, string action, string entityId)
    {
        test.Database.Tx(connection => test.Database.Execute(connection, @"
INSERT INTO audit_logs(at, user_id, user_name, action, module, entity, entity_id, old_value, new_value, details)
VALUES(@at, @userId, @name, @action, 'Cash', 'shifts', @entityId, NULL, NULL, NULL);",
            new
            {
                at = at.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " 12:00:00",
                userId = TestData.Owner.Id,
                name = TestData.Owner.Name,
                action,
                entityId
            }));
    }
}
