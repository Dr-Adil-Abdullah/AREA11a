using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>Public loaded editors/real schema only. Additive; .NET/provider execution UNRUN here.</summary>
public sealed class StockTakeCountEditTests
{
    private static StockTakeService Takes(TestDatabase t) => new(t.Database, t.Audit,
        new NumberingService(t.Settings), t.Settings, TestData.Permissions(t), t.Log);
    private static void Sql(TestDatabase t, string sql) => t.Database.Tx(c => { t.Database.Execute(c, sql); });
    private static (StockTakeService S, int Session, int Line) Seed(TestDatabase t)
    {
        Sql(t, "UPDATE units SET whole_only=1 WHERE name='tablet';");
        TestData.AddProduct(t); var s = Takes(t); var opened = s.Open(TestData.Owner);
        Assert.True(opened.Ok, opened.Error);
        return (s, opened.Value!.Id, Assert.Single(s.Sheet(TestData.Owner, opened.Value.Id)).Id);
    }
    private static StockTakeCountEditForm Load(StockTakeService s, int id, User? actor = null)
    {
        var result = s.LoadCountEdit(actor ?? TestData.Owner, id); Assert.True(result.Ok, result.Error);
        return Assert.IsType<StockTakeCountEditForm>(result.Value);
    }
    private static StockTakeCountEditForm Saved(ServiceResult result)
    { Assert.True(result.Ok, result.Error); return Assert.IsType<StockTakeCountEditForm>(result.StockTakeCountEdit); }
    private static void Refused(ServiceResult result) { Assert.False(result.Ok); Assert.True(result.NoCommitConfirmed); }
    private static string State(TestDatabase t) => t.Database.Read(c => string.Join("\n", new[] {
        "stock_take_items", "stock_takes", "batches", "stock_movements", "audit_logs", "stock_take_pack_revisions", "stock_take_unit_revision"
    }.Select(table => {
        var cols = t.Database.Query<string>(c, "SELECT name FROM pragma_table_info(@table);", new { table });
        var projection = string.Join("||':'||", cols.Select(column => "quote(\"" + column + "\")"));
        return table + "=" + string.Join(";", t.Database.Query<string>(c, $"SELECT {projection} FROM {table} ORDER BY 1;"));
    })));

    [Fact]
    public void LoadedSheetHasImmutablePackAndLocalBaseline()
    {
        using var t = new TestDatabase(); var a = Seed(t); var form = Load(a.S, a.Line);
        Assert.Equal(a.Session, form.SessionId); Assert.Equal(2, form.BoxStrips); Assert.Equal(10, form.StripTablets);
        Assert.True(form.WholeOnly); Assert.Null(form.CountedQtyBase);
        Assert.NotNull(Assert.Single(a.S.Sheet(TestData.Owner, a.Session)).CountEdit);
        Assert.DoesNotContain("Fingerprint", System.Text.Json.JsonSerializer.Serialize(form));
    }
    [Fact]
    public void ExactCountReceiptAndNextBaselineAllowDeliberateNextEdit()
    {
        using var t = new TestDatabase(); var a = Seed(t); var f = Load(a.S, a.Line);
        var saved = Saved(a.S.CountChecked(TestData.Owner, a.Line, 4, "box", "physical", f.EditVersion));
        Assert.Equal(80d, saved.CountedQtyBase); Assert.Equal(-20d, saved.DiffQtyBase);
        Assert.Equal(400000L, saved.ShortPaisa); Assert.Equal(1, saved.CountedLines); Assert.Equal("physical", saved.Note);
        Assert.NotSame(f.EditVersion, saved.EditVersion); Assert.Null(f.CountedQtyBase);
        Assert.Equal(90d, Saved(a.S.CountChecked(TestData.Owner, a.Line, 90, "unit", null, saved.EditVersion)).CountedQtyBase);
    }
    [Fact]
    public void StaleSaveDoesNotOverwriteNewCountOrTotals()
    {
        using var t = new TestDatabase(); var a = Seed(t); var f = Load(a.S, a.Line);
        Saved(a.S.CountChecked(TestData.Owner, a.Line, 90, "unit", "new", f.EditVersion)); var state = State(t);
        Refused(a.S.CountChecked(TestData.Owner, a.Line, 80, "unit", "old", f.EditVersion)); Assert.Equal(state, State(t));
    }
    [Fact]
    public void StaleClearDoesNotEraseNewCount()
    {
        using var t = new TestDatabase(); var a = Seed(t); var f = Load(a.S, a.Line);
        Saved(a.S.CountChecked(TestData.Owner, a.Line, 90, "unit", null, f.EditVersion)); var state = State(t);
        Refused(a.S.ClearCountChecked(TestData.Owner, a.Line, f.EditVersion)); Assert.Equal(state, State(t));
    }
    [Fact]
    public void ClearReceiptIsUncountedNotZeroAndStaleSaveRefuses()
    {
        using var t = new TestDatabase(); var a = Seed(t);
        var f = Saved(a.S.CountChecked(TestData.Owner, a.Line, 0, "unit", null, Load(a.S, a.Line).EditVersion));
        var cleared = Saved(a.S.ClearCountChecked(TestData.Owner, a.Line, f.EditVersion));
        Assert.Null(cleared.CountedQtyBase); Assert.Null(cleared.ValuePaisa); Assert.Equal(0, cleared.CountedLines);
        var state = State(t); Refused(a.S.CountChecked(TestData.Owner, a.Line, 80, "unit", null, f.EditVersion)); Assert.Equal(state, State(t));
    }
    [Fact]
    public void EvenTwoClearsOnUncountedRowConsumeTheFirstBaseline()
    {
        using var t = new TestDatabase(); var a = Seed(t); var f = Load(a.S, a.Line);
        Saved(a.S.ClearCountChecked(TestData.Owner, a.Line, f.EditVersion));
        Refused(a.S.ClearCountChecked(TestData.Owner, a.Line, f.EditVersion));
    }
    [Fact]
    public void NoteOnlyEditInvalidatesOldBaseline()
    {
        using var t = new TestDatabase(); var a = Seed(t);
        var f = Saved(a.S.CountChecked(TestData.Owner, a.Line, 90, "unit", "original", Load(a.S, a.Line).EditVersion));
        Saved(a.S.CountChecked(TestData.Owner, a.Line, 90, "unit", "new", f.EditVersion));
        Refused(a.S.CountChecked(TestData.Owner, a.Line, 90, "unit", "original", f.EditVersion));
    }
    [Fact]
    public void CountReturningToSameValuesInSameSecondStillConflicts()
    {
        using var t = new TestDatabase(); var a = Seed(t);
        Sql(t, "UPDATE stock_take_items SET counted_qty_base=90,counted_at='2026-11-10 12:00:00';"); var f = Load(a.S, a.Line);
        Sql(t, "UPDATE stock_take_items SET counted_qty_base=80;"); Sql(t, "UPDATE stock_take_items SET counted_qty_base=90;");
        Refused(a.S.ClearCountChecked(TestData.Owner, a.Line, f.EditVersion));
    }
    [Theory]
    [InlineData("UPDATE products SET box_strips=3;", "UPDATE products SET box_strips=2;")]
    [InlineData("UPDATE products SET strip_tablets=12;", "UPDATE products SET strip_tablets=10;")]
    [InlineData("UPDATE products SET base_unit='ml';", "UPDATE products SET base_unit='tablet';")]
    [InlineData("UPDATE products SET active=0;", "UPDATE products SET active=1;")]
    [InlineData("UPDATE units SET whole_only=0 WHERE name='tablet';", "UPDATE units SET whole_only=1 WHERE name='tablet';")]
    [InlineData("UPDATE units SET active=0 WHERE name='tablet';", "UPDATE units SET active=1 WHERE name='tablet';")]
    [InlineData("UPDATE units SET name='renamed' WHERE name='tablet';", "UPDATE units SET name='tablet' WHERE name='renamed';")]
    public void ContextABAInvalidatesOldCountAndClear(string first, string second)
    {
        using var t = new TestDatabase(); var a = Seed(t); var f = Load(a.S, a.Line); Sql(t, first); Sql(t, second); var before = State(t);
        Refused(a.S.CountChecked(TestData.Owner, a.Line, 1, "box", null, f.EditVersion));
        Refused(a.S.ClearCountChecked(TestData.Owner, a.Line, f.EditVersion)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void NewPackMustBeExplicitlyReviewedBeforeItsConversionCanBeUsed()
    {
        using var t = new TestDatabase(); var a = Seed(t); var f = Load(a.S, a.Line); Sql(t, "UPDATE products SET box_strips=3,strip_tablets=12;");
        Refused(a.S.CountChecked(TestData.Owner, a.Line, 1, "box", null, f.EditVersion));
        Assert.Equal(36d, Saved(a.S.CountChecked(TestData.Owner, a.Line, 1, "box", null, Load(a.S, a.Line).EditVersion)).CountedQtyBase);
    }
    [Fact]
    public void MissingCheckedVersionsNeverBecomeFreshBaselines()
    {
        using var t = new TestDatabase(); var a = Seed(t); var before = State(t);
        Refused(a.S.CountChecked(TestData.Owner, a.Line, 80, "unit", null, null)); Refused(a.S.ClearCountChecked(TestData.Owner, a.Line, null)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void AnotherDatabaseTokenIsNotAccepted()
    {
        using var one = new TestDatabase(); using var two = new TestDatabase(); var a = Seed(one); var b = Seed(two);
        Refused(b.S.CountChecked(TestData.Owner, b.Line, 80, "unit", null, Load(a.S, a.Line).EditVersion));
    }
    [Fact]
    public void AnotherLineTokenIsNotAccepted()
    {
        using var t = new TestDatabase(); var a = Seed(t); TestData.AddProduct(t, name: "Other");
        var opened = a.S.Open(TestData.Owner); Assert.True(opened.Ok); var other = a.S.Sheet(TestData.Owner, opened.Value!.Id).First();
        Refused(a.S.CountChecked(TestData.Owner, other.Id, 80, "unit", null, Load(a.S, a.Line).EditVersion));
    }
    [Theory]
    [InlineData("cancelled")]
    [InlineData("applied")]
    public void ClosedSessionsRefuseButHistoricalSheetRemainsReadable(string status)
    {
        using var t = new TestDatabase(); var a = Seed(t); var f = Load(a.S, a.Line);
        t.Database.Tx(c => { t.Database.Execute(c, "UPDATE stock_takes SET status=@status;", new { status }); });
        Refused(a.S.CountChecked(TestData.Owner, a.Line, 80, "unit", null, f.EditVersion));
        Refused(a.S.ClearCountChecked(TestData.Owner, a.Line, f.EditVersion));
        Assert.False(a.S.LoadCountEdit(TestData.Owner, a.Line).Ok); Assert.Null(Assert.Single(a.S.Sheet(TestData.Owner, a.Session)).CountEdit);
    }
    [Theory]
    [InlineData("UPDATE users SET active=0 WHERE id=1;")]
    [InlineData("UPDATE users SET role='cashier' WHERE id=1;")]
    public void StoredActorChangesRefuseInsideWrite(string change)
    {
        using var t = new TestDatabase(); var a = Seed(t); var f = Load(a.S, a.Line); Sql(t, change); var before = State(t);
        Refused(a.S.CountChecked(TestData.Owner, a.Line, 80, "unit", null, f.EditVersion));
        Refused(a.S.ClearCountChecked(TestData.Owner, a.Line, f.EditVersion)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void EnabledSessionRequiresLoginAndVersionEvenOnLegacyDoors()
    {
        using var t = new TestDatabase(); var a = Seed(t); t.Database.Sessions.Enable();
        var login = new AuthService(t.Database, t.Audit, t.Settings, t.Log).Login("admin", "area11"); Assert.True(login.Ok, login.Error);
        var user = login.Value!; var f = Load(a.S, a.Line, user);
        Refused(a.S.Count(user, a.Line, 80, "unit", null)); Refused(a.S.ClearCount(user, a.Line));
        Saved(a.S.CountChecked(user, a.Line, 80, "unit", null, f.EditVersion));
    }
    [Fact]
    public void HiddenCostsNeverAppearInCountReceiptOrBecomeValuationInput()
    {
        using var t = new TestDatabase(); var a = Seed(t);
        Assert.True(t.Settings.Set(MasterFoundationSettings.ProfitShowMargins, false, TestData.Owner).Ok);
        var saved = Saved(a.S.CountChecked(TestData.Owner, a.Line, 90, "unit", null, Load(a.S, a.Line).EditVersion));
        Assert.False(saved.CostKnown); Assert.Null(saved.ValuePaisa); Assert.Equal(0L, saved.ShortPaisa);
        Assert.True(a.S.Apply(TestData.Owner, a.Session).Ok);
        Assert.Equal(200000L, t.Database.Read(c => t.Database.QuerySingle<long>(c, "SELECT short_paisa FROM stock_takes;")));
    }
    [Theory]
    [InlineData(-1d)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(1.5d)]
    public void InvalidCountsRefuseWithWholeUnitAndFiniteRules(double count)
    {
        using var t = new TestDatabase(); var a = Seed(t); var before = State(t);
        Refused(a.S.CountChecked(TestData.Owner, a.Line, count, "unit", null, Load(a.S, a.Line).EditVersion)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void StockChangeDoesNotRebaseD120WhenCountIsEdited()
    {
        using var t = new TestDatabase(); var a = Seed(t); var f = Load(a.S, a.Line);
        Sql(t, "UPDATE batches SET qty_base=95;"); Saved(a.S.CountChecked(TestData.Owner, a.Line, 90, "unit", null, f.EditVersion));
        var result = a.S.Apply(TestData.Owner, a.Session); Refused(result); Assert.Contains("NEW session", result.Error!);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TriggerFaultRollsBackCountClearRevisionAndTotalsThenAllowsOneRetry(bool clear)
    {
        using var t = new TestDatabase(); var a = Seed(t);
        var f = Saved(a.S.CountChecked(TestData.Owner, a.Line, 90, "unit", null, Load(a.S, a.Line).EditVersion));
        Sql(t, "CREATE TRIGGER count_edit_fault AFTER UPDATE ON stock_takes BEGIN SELECT RAISE(ABORT,'synthetic'); END;"); var before = State(t);
        var failed = clear ? a.S.ClearCountChecked(TestData.Owner, a.Line, f.EditVersion) : a.S.CountChecked(TestData.Owner, a.Line, 80, "unit", null, f.EditVersion);
        Refused(failed); Assert.Equal(before, State(t)); Sql(t, "DROP TRIGGER count_edit_fault;");
        Saved(clear ? a.S.ClearCountChecked(TestData.Owner, a.Line, f.EditVersion) : a.S.CountChecked(TestData.Owner, a.Line, 80, "unit", null, f.EditVersion));
    }
    [Fact]
    public void NoOpPackAndPriceChangesDoNotInvalidateCountContext()
    {
        using var t = new TestDatabase(); var a = Seed(t); var f = Load(a.S, a.Line);
        Sql(t, "UPDATE products SET box_strips=box_strips,cost_paisa=123,retail_paisa=456;"); Sql(t, "UPDATE batches SET cost_paisa=123;");
        var saved = Saved(a.S.CountChecked(TestData.Owner, a.Line, 90, "unit", null, f.EditVersion)); Assert.Equal(200000L, saved.ShortPaisa);
    }
    [Theory]
    [InlineData("DELETE FROM stock_take_pack_revisions;")]
    [InlineData("DELETE FROM stock_take_unit_revision;")]
    public void MissingRevisionEvidenceRefusesWithoutInventingDefaults(string sql)
    {
        using var t = new TestDatabase(); var a = Seed(t); var f = Load(a.S, a.Line); Sql(t, sql); var before = State(t);
        Refused(a.S.CountChecked(TestData.Owner, a.Line, 80, "unit", null, f.EditVersion)); Assert.Equal(before, State(t)); Assert.False(a.S.LoadCountEdit(TestData.Owner, a.Line).Ok);
    }
    [Fact]
    public void VerifiedNoCommitAndUnknownFailuresDriveExistingPublicLocalGuard()
    {
        using var t = new TestDatabase(); var a = Seed(t); var guard = new PostingAttemptGuard(); Assert.True(guard.TryBegin());
        guard.ObserveFailure(a.S.ClearCountChecked(TestData.Owner, a.Line, null)); Assert.True(guard.Ready);
        Assert.True(guard.TryBegin()); guard.ObserveFailure(new ServiceResult { Error = "Unknown synthetic outcome" }); Assert.False(guard.Ready);
        Assert.False(guard.TryBegin());
    }
    [Fact]
    public void RevokedStaffCannotUseEarlierCountEditor()
    {
        using var t = new TestDatabase(); var a = Seed(t); var staff = TestData.Cashier(t);
        Assert.True(TestData.Permissions(t).Set(TestData.Owner, staff.Id, Modules.StockTake, true).Ok);
        var f = Load(a.S, a.Line, staff);
        Assert.True(TestData.Permissions(t).Set(TestData.Owner, staff.Id, Modules.StockTake, false).Ok);
        Refused(a.S.CountChecked(staff, a.Line, 80, "unit", null, f.EditVersion));
        Refused(a.S.ClearCountChecked(staff, a.Line, f.EditVersion));
    }
    [Fact]
    public void AnotherRowsCountDoesNotInvalidateThisLineBaseline()
    {
        using var t = new TestDatabase(); TestData.AddProduct(t); TestData.AddProduct(t, name: "Other"); var s = Takes(t);
        var opened = s.Open(TestData.Owner); Assert.True(opened.Ok); var rows = s.Sheet(TestData.Owner, opened.Value!.Id);
        var first = rows[0].CountEdit!; var second = rows[1].CountEdit!;
        Saved(s.CountChecked(TestData.Owner, first.LineId, 90, "unit", null, first.EditVersion));
        Assert.Equal(2, Saved(s.CountChecked(TestData.Owner, second.LineId, 80, "unit", null, second.EditVersion)).CountedLines);
    }
    [Fact]
    public void ReceiptUsesActualTriggerStoredNoteAndVersion()
    {
        using var t = new TestDatabase(); var a = Seed(t); var f = Load(a.S, a.Line);
        Sql(t, "CREATE TRIGGER count_edit_note AFTER UPDATE OF counted_qty_base ON stock_take_items BEGIN UPDATE stock_take_items SET note='stored' WHERE id=NEW.id; END;");
        var saved = Saved(a.S.CountChecked(TestData.Owner, a.Line, 90, "unit", "typed", f.EditVersion)); Assert.Equal("stored", saved.Note);
        Saved(a.S.ClearCountChecked(TestData.Owner, a.Line, saved.EditVersion));
    }
    [Fact]
    public void DeferredCommitFailureIsNotAdvertisedAsSafeRetry()
    {
        using var t = new TestDatabase(); var a = Seed(t); var f = Load(a.S, a.Line);
        Sql(t, "CREATE TABLE count_edit_deferred(id INTEGER REFERENCES products(id) DEFERRABLE INITIALLY DEFERRED);");
        Sql(t, "CREATE TRIGGER count_edit_commit AFTER UPDATE OF counted_qty_base ON stock_take_items BEGIN INSERT INTO count_edit_deferred(id) VALUES(-999); END;");
        var before = State(t); var result = a.S.CountChecked(TestData.Owner, a.Line, 80, "unit", null, f.EditVersion);
        Assert.False(result.Ok); Assert.False(result.NoCommitConfirmed); Assert.Contains("unconfirmed", result.Error!); Assert.Equal(before, State(t));
    }

}
