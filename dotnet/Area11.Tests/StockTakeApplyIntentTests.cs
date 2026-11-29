using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>Additive public service paths only. Written, NOT executed in this Linux sandbox.</summary>
public sealed class StockTakeApplyIntentTests
{
    private static StockTakeService Takes(TestDatabase t) => new(t.Database, t.Audit,
        new NumberingService(t.Settings), t.Settings, TestData.Permissions(t), t.Log);
    private static void Sql(TestDatabase t, string sql, object? args = null) => t.Database.Tx(c => { t.Database.Execute(c, sql, args); });
    private static void Refused(ServiceResult result) { Assert.False(result.Ok); Assert.True(result.NoCommitConfirmed); }
    private static StockTakeApplyReceipt Receipt(ServiceResult result)
    { Assert.True(result.Ok, result.Error); return Assert.IsType<StockTakeApplyReceipt>(result.StockTakeApply); }
    private static (StockTakeService S, StockTakeSessionEditForm F, int P, int Line, int Other, int Uncounted) Seed(TestDatabase t)
    {
        var p = TestData.AddProduct(t, name: "A synthetic");
        var other = TestData.AddProduct(t, name: "B synthetic", batchQty: 50);
        var uncounted = TestData.AddProduct(t, name: "C synthetic", batchQty: 30);
        Sql(t, "UPDATE units SET whole_only=0 WHERE name='tablet';");
        var s = Takes(t); var opened = s.Open(TestData.Owner).StockTakeSessionEdit!;
        var line = opened.Lines.Single(r => r.ProductId == p).Id;
        Assert.True(s.Count(TestData.Owner, line, 90, "unit", "reviewed count").Ok);
        Assert.True(s.Count(TestData.Owner, opened.Lines.Single(r => r.ProductId == other).Id, 40, "unit", null).Ok);
        var loaded = s.LoadSessionEdit(TestData.Owner, opened.SessionId); Assert.True(loaded.Ok, loaded.Error);
        return (s, loaded.Value!, p, line, other, uncounted);
    }
    private static string State(TestDatabase t) => t.Database.Read(c => string.Join("\n", new[] {
        "stock_takes", "stock_take_items", "batches", "stock_movements", "audit_logs", "settings", "sqlite_sequence",
        "stock_take_stock_revisions", "stock_take_product_revisions", "stock_take_pack_revisions", "stock_take_unit_revision"
    }.Select(table => {
        var cols = t.Database.Query<string>(c, "SELECT name FROM pragma_table_info(@table);", new { table });
        var projection = string.Join("||':'||", cols.Select(col => "quote(\"" + col + "\")"));
        return table + "=" + string.Join(";", t.Database.Query<string>(c, $"SELECT {projection} FROM {table} ORDER BY 1;"));
    })));
    private static double Stock(TestDatabase t, int product) => t.Database.Read(c =>
        t.Database.QuerySingle<double>(c, "SELECT SUM(qty_base) FROM batches WHERE product_id=@id;", new { id = product }));

    [Fact]
    public void FreshReviewAppliesExactSessionAndLeavesUncountedAlone()
    {
        using var t = new TestDatabase(); var a = Seed(t);
        var result = a.S.ApplyChecked(TestData.Owner, a.F.SessionId, "applied note", a.F.ApplyVersion); var saved = Receipt(result);
        Assert.Equal(a.F.SessionId, saved.SessionId); Assert.True(saved.Session.IsApplied); Assert.Equal("applied note", saved.Session.Note);
        Assert.Equal(90d, Stock(t, a.P)); Assert.Equal(40d, Stock(t, a.Other)); Assert.Equal(30d, Stock(t, a.Uncounted));
        Assert.Equal(2, saved.CountedLineIds.Count); Assert.Equal(3, saved.Sheet.Lines.Count); Assert.Single(saved.Warnings);
        Assert.Equal(400000L, saved.Session.ShortPaisa); Assert.Equal(result.Value!.ShortPaisa, saved.Session.ShortPaisa);
        Assert.Null(saved.Sheet.ApplyVersion); Assert.All(saved.Sheet.Lines, row => Assert.Null(row.CountEdit));
    }
    [Fact]
    public void ReceiptDefensiveCopiesCannotBeChangedThroughLegacyResultOrSheet()
    {
        using var t = new TestDatabase(); var a = Seed(t); var r = a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, a.F.ApplyVersion); var saved = Receipt(r);
        r.Value!.ShortPaisa = 999; r.Value.Warnings.Clear(); saved.Session.Note = "mutated"; saved.Sheet.Lines[0].CountedQtyBase = 1;
        Assert.Equal(400000L, saved.Session.ShortPaisa); Assert.NotEqual("mutated", saved.Session.Note);
        Assert.Equal(90d, saved.Sheet.Lines.Single(row => row.Id == a.Line).CountedQtyBase); Assert.Single(saved.Warnings);
    }
    [Fact]
    public void CheckedNullBaselineIsKnownNoCommit()
    {
        using var t = new TestDatabase(); var a = Seed(t); var before = State(t);
        Refused(a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, null)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void SessionTokenCannotSubstituteForApplyScope()
    {
        using var t = new TestDatabase(); var a = Seed(t); Refused(a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, a.F.EditVersion));
    }
    [Fact]
    public void CountTokenCannotSubstituteForApplyScope()
    {
        using var t = new TestDatabase(); var a = Seed(t); Refused(a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, a.F.Lines[0].CountEdit!.EditVersion));
    }
    [Fact]
    public void WrongSessionRefusesBeforeAnyWrites()
    {
        using var t = new TestDatabase(); var a = Seed(t); var other = a.S.Open(TestData.Owner).Value!.Id; var before = State(t);
        Refused(a.S.ApplyChecked(TestData.Owner, other, null, a.F.ApplyVersion)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void OtherDatabaseCannotConsumeReview()
    {
        using var one = new TestDatabase(); using var two = new TestDatabase(); var a = Seed(one); var b = Seed(two); var before = State(two);
        Refused(b.S.ApplyChecked(TestData.Owner, b.F.SessionId, null, a.F.ApplyVersion)); Assert.Equal(before, State(two));
    }
    [Fact]
    public void ChangedCountRefusesWholeApplyAndPreservesNewCount()
    {
        using var t = new TestDatabase(); var a = Seed(t); Assert.True(a.S.Count(TestData.Owner, a.Line, 80, "unit", null).Ok); var before = State(t);
        Refused(a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, a.F.ApplyVersion)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void ClearRefusesOldSetEvenWhenAnotherCountRemains()
    {
        using var t = new TestDatabase(); var a = Seed(t); Assert.True(a.S.ClearCount(TestData.Owner, a.Line).Ok); var before = State(t);
        Refused(a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, a.F.ApplyVersion)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void PreviouslyUncountedZeroIsANewCountedSet()
    {
        using var t = new TestDatabase(); var a = Seed(t); var row = a.F.Lines.Single(r => r.ProductId == a.Uncounted);
        Assert.True(a.S.Count(TestData.Owner, row.Id, 0, "unit", null).Ok); var before = State(t);
        Refused(a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, a.F.ApplyVersion)); Assert.Equal(before, State(t));
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NewFoundRowInvalidatesOldReviewWhetherCountedOrNot(bool count)
    {
        using var t = new TestDatabase(); var a = Seed(t); var product = TestData.AddProduct(t, name: "Found synthetic", batchQty: 0);
        Sql(t, "DELETE FROM batches WHERE product_id=@id;", new { id = product });
        var added = a.S.AddFound(TestData.Owner, a.F.SessionId, product); Assert.True(added.Ok, added.Error);
        if (count) Assert.True(a.S.Count(TestData.Owner, added.StockTakeSessionEdit!.SavedLineId!.Value, 5, "unit", null).Ok);
        var before = State(t); Refused(a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, a.F.ApplyVersion)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void CountABADoesNotRecoverOldReviewEvenWithSameClockStamp()
    {
        using var t = new TestDatabase(); var a = Seed(t);
        Assert.True(a.S.Count(TestData.Owner, a.Line, 80, "unit", "reviewed count").Ok);
        Assert.True(a.S.Count(TestData.Owner, a.Line, 90, "unit", "reviewed count").Ok);
        Sql(t, "UPDATE stock_take_items SET counted_at=@at WHERE id=@id;", new { at = a.F.Lines.Single(r => r.Id == a.Line).CountedAt, id = a.Line });
        Refused(a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, a.F.ApplyVersion));
    }
    [Fact]
    public void IdenticalCountStillRequiresExplicitNewReview()
    {
        using var t = new TestDatabase(); var a = Seed(t); Assert.True(a.S.Count(TestData.Owner, a.Line, 90, "unit", "reviewed count").Ok);
        Refused(a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, a.F.ApplyVersion));
    }
    [Fact]
    public void SessionNoteChangeRefusesReviewedSheet()
    {
        using var t = new TestDatabase(); var a = Seed(t); Sql(t, "UPDATE stock_takes SET note='new note' WHERE id=@id;", new { id = a.F.SessionId });
        Refused(a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, a.F.ApplyVersion));
    }
    [Fact]
    public void ClosedSessionIsNotRecoveredAsSuccess()
    {
        using var t = new TestDatabase(); var a = Seed(t); Assert.True(a.S.CancelChecked(TestData.Owner, a.F.SessionId, "cancel reason", a.F.EditVersion).Ok); var before = State(t);
        Refused(a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, a.F.ApplyVersion)); Assert.Equal(before, State(t));
    }
    [Theory]
    [InlineData("name='new name'")]
    [InlineData("base_unit='capsule'")]
    [InlineData("box_strips=3")]
    [InlineData("strip_tablets=11")]
    [InlineData("active=0")]
    public void ChangedProductDisplayContextRefusesWithoutStockWrites(string change)
    {
        using var t = new TestDatabase(); var a = Seed(t); Sql(t, "UPDATE products SET " + change + " WHERE id=@id;", new { id = a.P }); var before = State(t);
        Refused(a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, a.F.ApplyVersion)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void PackABACannotHideContextChange()
    {
        using var t = new TestDatabase(); var a = Seed(t); Sql(t, "UPDATE products SET box_strips=3 WHERE id=@id;", new { id = a.P });
        Sql(t, "UPDATE products SET box_strips=2 WHERE id=@id;", new { id = a.P }); Refused(a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, a.F.ApplyVersion));
    }
    [Fact]
    public void UnitPolicyChangeRequiresNewReview()
    {
        using var t = new TestDatabase(); var a = Seed(t); Sql(t, "UPDATE units SET whole_only=1 WHERE name='tablet';");
        Refused(a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, a.F.ApplyVersion));
    }
    [Fact]
    public void UnitPolicyABACannotRecoverOldReview()
    {
        using var t = new TestDatabase(); var a = Seed(t); Sql(t, "UPDATE units SET whole_only=1 WHERE name='tablet';"); Sql(t, "UPDATE units SET whole_only=0 WHERE name='tablet';");
        Refused(a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, a.F.ApplyVersion));
    }
    [Fact]
    public void PriceOnlyChangePreservesFrozenCostMath()
    {
        using var t = new TestDatabase(); var a = Seed(t); Sql(t, "UPDATE products SET cost_paisa=99999,retail_paisa=888888 WHERE id=@id;", new { id = a.P });
        var saved = Receipt(a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, a.F.ApplyVersion)); Assert.Equal(400000L, saved.Session.ShortPaisa);
    }
    [Fact]
    public void StockChangeIsStillRefusedBySeparateD120Guard()
    {
        using var t = new TestDatabase(); var a = Seed(t); Sql(t, "UPDATE batches SET qty_base=99 WHERE product_id=@id;", new { id = a.P }); var before = State(t);
        var r = a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, a.F.ApplyVersion); Refused(r); Assert.Contains("stock", r.Error!, StringComparison.OrdinalIgnoreCase); Assert.Equal(before, State(t));
    }
    [Fact]
    public void ExplicitReviewCannotRebaseChangedFrozenStock()
    {
        using var t = new TestDatabase(); var a = Seed(t); Sql(t, "UPDATE batches SET qty_base=99 WHERE product_id=@id;", new { id = a.P });
        var fresh = a.S.LoadReview(TestData.Owner, a.F.SessionId); Assert.True(fresh.Ok, fresh.Error); var before = State(t);
        Refused(a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, fresh.Value!.Current!.ApplyVersion)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void UncountedStockChangeIsNotANewGlobalLock()
    {
        using var t = new TestDatabase(); var a = Seed(t); Sql(t, "UPDATE batches SET qty_base=29 WHERE product_id=@id;", new { id = a.Uncounted });
        Receipt(a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, a.F.ApplyVersion)); Assert.Equal(29d, Stock(t, a.Uncounted));
    }
    [Fact]
    public void DisabledSessionHostRetainsLegacyUnversionedApply()
    {
        using var t = new TestDatabase(); var a = Seed(t); Receipt(a.S.Apply(TestData.Owner, a.F.SessionId));
    }
    [Fact]
    public void EnabledHostRequiresProofAndVersionEvenOnLegacyEntry()
    {
        using var t = new TestDatabase(); var a = Seed(t); t.Database.Sessions.Enable();
        var auth = new AuthService(t.Database, t.Audit, t.Settings, t.Log); var login = auth.Login("admin", "area11"); Assert.True(login.Ok, login.Error);
        Refused(a.S.Apply(TestData.Owner, a.F.SessionId)); Refused(a.S.Apply(login.Value, a.F.SessionId));
        var form = a.S.LoadSessionEdit(login.Value, a.F.SessionId).Value!; Receipt(a.S.ApplyChecked(login.Value, a.F.SessionId, null, form.ApplyVersion));
    }
    [Theory]
    [InlineData("active=0")]
    [InlineData("role='manager'")]
    public void CurrentStoredOwnerIdentityRequired(string change)
    {
        using var t = new TestDatabase(); var a = Seed(t); Sql(t, "UPDATE users SET " + change + " WHERE id=1;"); var before = State(t);
        Refused(a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, a.F.ApplyVersion)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void ForgedOwnerRoleWithRealCashierIdIsNotAuthority()
    {
        using var t = new TestDatabase(); var a = Seed(t); var staff = TestData.Cashier(t);
        Refused(a.S.ApplyChecked(new User { Id = staff.Id, Role = "owner" }, a.F.SessionId, null, a.F.ApplyVersion));
    }
    [Fact]
    public void VerifiedEmptyReviewIsDifferentFromReadAuthorizationFailure()
    {
        using var t = new TestDatabase(); var s = Takes(t); var empty = s.LoadReview(TestData.Owner);
        Assert.True(empty.Ok, empty.Error); Assert.Null(empty.Value!.Current); Assert.Empty(empty.Value.History);
        var denied = s.LoadReview(new User { Id = 999999, Role = "owner" }); Assert.False(denied.Ok); Assert.Null(denied.Value);
    }
    [Fact]
    public void ReadFailureNeverReturnsSuccessfulEmptyReview()
    {
        using var t = new TestDatabase(); var a = Seed(t); Sql(t, "ALTER TABLE stock_takes RENAME TO synthetic_missing_sessions;");
        var failed = a.S.LoadReview(TestData.Owner); Assert.False(failed.Ok); Assert.Null(failed.Value);
    }
    [Fact]
    public void MissingPinnedSessionDoesNotSubstituteNewest()
    {
        using var t = new TestDatabase(); var a = Seed(t); var failed = a.S.LoadReview(TestData.Owner, 999999);
        Assert.False(failed.Ok); Assert.Null(failed.Value); Assert.Equal(a.F.SessionId, a.S.LoadReview(TestData.Owner).Value!.Current!.SessionId);
    }
    [Fact]
    public void CoherentReviewHasPinnedSessionAndDefensiveHistoryCopies()
    {
        using var t = new TestDatabase(); var a = Seed(t); var next = a.S.Open(TestData.Owner).Value!.Id;
        var latest = a.S.LoadReview(TestData.Owner).Value!; var pinned = a.S.LoadReview(TestData.Owner, a.F.SessionId).Value!;
        Assert.Equal(next, latest.Current!.SessionId); Assert.Equal(a.F.SessionId, pinned.Current!.SessionId);
        pinned.History[0].Note = "mutated"; Assert.NotEqual("mutated", pinned.History[0].Note); Assert.Equal(2, pinned.History.Count);
    }
    [Fact]
    public void FinancialVisibilityChangedAfterReviewMasksExactReceiptAndLegacyValue()
    {
        using var t = new TestDatabase(); var a = Seed(t); Assert.True(t.Settings.Set(MasterFoundationSettings.ProfitShowMargins, false, TestData.Owner).Ok);
        var r = a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, a.F.ApplyVersion); var saved = Receipt(r);
        Assert.False(saved.Session.CostKnown); Assert.Equal(0L, saved.Session.ShortPaisa); Assert.Equal(0L, r.Value!.ShortPaisa);
        Assert.All(saved.Sheet.Lines, row => Assert.Null(row.ValuePaisa)); Assert.Equal(90d, Stock(t, a.P));
    }
    [Theory]
    [InlineData("AFTER UPDATE OF qty_base ON batches")]
    [InlineData("AFTER INSERT ON stock_movements")]
    [InlineData("AFTER UPDATE OF status ON stock_takes")]
    [InlineData("AFTER INSERT ON audit_logs")]
    public void StatementFaultRollsBackEntireApplyThenSameReviewCanRetry(string stage)
    {
        using var t = new TestDatabase(); var a = Seed(t); Sql(t, "CREATE TRIGGER synthetic_apply_fault " + stage + " BEGIN SELECT RAISE(ABORT,'synthetic'); END;"); var before = State(t);
        Refused(a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, a.F.ApplyVersion)); Assert.Equal(before, State(t));
        Sql(t, "DROP TRIGGER synthetic_apply_fault;"); Receipt(a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, a.F.ApplyVersion));
    }
    [Fact]
    public void DeferredCommitFailureIsUnknownAndHasNoReceipt()
    {
        using var t = new TestDatabase(); var a = Seed(t); Sql(t, "CREATE TABLE synthetic_apply_deferred(id INTEGER REFERENCES products(id) DEFERRABLE INITIALLY DEFERRED);");
        Sql(t, "CREATE TRIGGER synthetic_apply_commit AFTER UPDATE OF status ON stock_takes BEGIN INSERT INTO synthetic_apply_deferred(id) VALUES(-999); END;"); var before = State(t);
        var r = a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, a.F.ApplyVersion); Assert.False(r.Ok); Assert.False(r.NoCommitConfirmed); Assert.Null(r.StockTakeApply); Assert.Equal(before, State(t));
    }
    [Fact]
    public void ExactReceiptReflectsStoredTriggerStateNotEarlierComputedSummary()
    {
        using var t = new TestDatabase(); var a = Seed(t);
        Sql(t, "CREATE TRIGGER synthetic_apply_stored AFTER UPDATE OF status ON stock_takes WHEN NEW.status='applied' BEGIN UPDATE stock_takes SET note='synthetic stored',short_paisa=123 WHERE id=NEW.id; END;");
        var r = a.S.ApplyChecked(TestData.Owner, a.F.SessionId, "requested", a.F.ApplyVersion); var saved = Receipt(r);
        Assert.Equal("synthetic stored", saved.Session.Note); Assert.Equal(123L, saved.Session.ShortPaisa); Assert.Equal(123L, r.Value!.ShortPaisa);
    }
    [Fact]
    public void ReplayNeverCreatesSecondMovementsOrInfersOldSuccess()
    {
        using var t = new TestDatabase(); var a = Seed(t); Receipt(a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, a.F.ApplyVersion)); var before = State(t);
        Refused(a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, a.F.ApplyVersion)); Refused(a.S.Apply(TestData.Owner, a.F.SessionId)); Assert.Equal(before, State(t));
    }
    [Theory]
    [InlineData("DELETE FROM stock_take_unit_revision;")]
    [InlineData("DELETE FROM stock_take_pack_revisions;")]
    public void MissingSemanticEvidenceIsAReadAndWriteRefusal(string sql)
    {
        using var t = new TestDatabase(); var a = Seed(t); Sql(t, sql); var before = State(t);
        Assert.False(a.S.LoadSessionEdit(TestData.Owner, a.F.SessionId).Ok); Assert.False(a.S.LoadReview(TestData.Owner).Ok);
        Refused(a.S.ApplyChecked(TestData.Owner, a.F.SessionId, null, a.F.ApplyVersion)); Assert.Equal(before, State(t));
    }
}
