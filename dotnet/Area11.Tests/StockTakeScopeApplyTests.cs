using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>D-122/A through public service paths. Synthetic fixtures; execution UNRUN here.</summary>
public sealed class StockTakeScopeApplyTests
{
    private static StockTakeService Takes(TestDatabase t) => new(t.Database, t.Audit,
        new NumberingService(t.Settings), t.Settings, TestData.Permissions(t), t.Log);
    private static void Sql(TestDatabase t, string sql, object? args = null) =>
        t.Database.Tx(c => { t.Database.Execute(c, sql, args); });
    private static (StockTakeService S, int Session, int First, int Target, int Line) Seed(TestDatabase t,
        bool found = true, double? count = 12, bool roomScoped = true, bool categoryScoped = true)
    {
        Sql(t, "INSERT INTO categories(id,name) VALUES(1001,'Synthetic Inside'),(1002,'Synthetic Outside');");
        var first = TestData.AddProduct(t, name: "Synthetic first", batchQty: 100);
        Sql(t, "UPDATE products SET room='R1',category_id=1001 WHERE id=@id;", new { id = first });
        var target = 0;
        if (!found)
        {
            target = TestData.AddProduct(t, name: "Synthetic target", batchQty: 100);
            Sql(t, "UPDATE products SET room='R1',category_id=1001 WHERE id=@id;", new { id = target });
        }
        var s = Takes(t); var opened = s.OpenChecked(TestData.Owner, roomScoped ? "R1" : null, categoryScoped ? 1001 : null);
        Assert.True(opened.Ok, opened.Error); var session = opened.Value!.Id;
        var firstLine = opened.StockTakeSessionEdit!.Lines.Single(r => r.ProductId == first);
        Assert.True(s.CountChecked(TestData.Owner, firstLine.Id, 90, "unit", "keep first", firstLine.CountEdit!.EditVersion).Ok);
        int line;
        if (found)
        {
            target = TestData.AddProduct(t, name: "Synthetic target", batchQty: 0);
            Sql(t, "DELETE FROM batches WHERE product_id=@id;", new { id = target });
            Sql(t, "UPDATE products SET room='R1',category_id=1001 WHERE id=@id;", new { id = target });
            var candidate = Assert.Single(s.LoadFound(TestData.Owner, session).Value!.Where(p => p.Id == target));
            var added = s.AddFoundChecked(TestData.Owner, session, target, candidate.EditVersion); Assert.True(added.Ok, added.Error);
            line = added.StockTakeSessionEdit!.SavedLineId!.Value;
        }
        else line = opened.StockTakeSessionEdit.Lines.Single(r => r.ProductId == target).Id;
        if (count.HasValue)
        {
            var edit = s.LoadCountEdit(TestData.Owner, line); Assert.True(edit.Ok, edit.Error);
            Assert.True(s.CountChecked(TestData.Owner, line, count.Value, "unit", "keep target", edit.Value!.EditVersion).Ok);
        }
        return (s, session, first, target, line);
    }
    private static StockTakeSessionEditForm Review(StockTakeService s, int id, User? user = null)
    {
        var result = s.LoadSessionEdit(user ?? TestData.Owner, id); Assert.True(result.Ok, result.Error); return result.Value!;
    }
    private static void Change(TestDatabase t, int product, string change)
    {
        if (change == "room") Sql(t, "UPDATE products SET room='R2' WHERE id=@id;", new { id = product });
        else if (change == "category") Sql(t, "UPDATE products SET category_id=1002 WHERE id=@id;", new { id = product });
        else Sql(t, "UPDATE products SET active=0 WHERE id=@id;", new { id = product });
    }
    private static string State(TestDatabase t) => t.Database.Read(c => string.Join("\n", new[] {
        "stock_takes", "stock_take_items", "batches", "stock_movements", "audit_logs", "settings", "sqlite_sequence",
        "products", "stock_take_stock_revisions", "stock_take_product_revisions", "stock_take_pack_revisions", "stock_take_unit_revision"
    }.Select(table => {
        var cols = t.Database.Query<string>(c, "SELECT name FROM pragma_table_info(@table);", new { table });
        var projection = string.Join("||':'||", cols.Select(col => "quote(\"" + col + "\")"));
        return table + "=" + string.Join(";", t.Database.Query<string>(c, $"SELECT {projection} FROM {table} ORDER BY 1;"));
    })));
    private static double Stock(TestDatabase t, int product) => t.Database.Read(c => t.Database.QuerySingle<double>(c,
        "SELECT COALESCE(SUM(qty_base),0) FROM batches WHERE product_id=@id;", new { id = product }));
    private static void Conflict(ServiceResult result)
    {
        Assert.False(result.Ok); Assert.True(result.NoCommitConfirmed); Assert.Null(result.StockTakeApply);
        Assert.Contains("inactive or outside", result.Error!); Assert.Contains("Nothing was applied", result.Error!); Assert.Contains("NEW session", result.Error!);
    }

    [Theory]
    [InlineData(false, "room", 12d)]
    [InlineData(false, "category", 12d)]
    [InlineData(false, "inactive", 12d)]
    [InlineData(true, "room", 12d)]
    [InlineData(true, "category", 12d)]
    [InlineData(true, "inactive", 12d)]
    [InlineData(false, "room", 0d)]
    [InlineData(false, "category", 0d)]
    [InlineData(false, "inactive", 0d)]
    [InlineData(true, "room", 0d)]
    [InlineData(true, "category", 0d)]
    [InlineData(true, "inactive", 0d)]
    public void EveryCountedRowIncludingZeroRefusesFreshCheckedAndLegacyWithoutWrites(bool found, string change, double count)
    {
        using var t = new TestDatabase(); var a = Seed(t, found, count); Change(t, a.Target, change);
        var form = Review(a.S, a.Session); var before = State(t);
        Conflict(a.S.ApplyChecked(TestData.Owner, a.Session, "typed note kept", form.ApplyVersion)); Assert.Equal(before, State(t));
        Conflict(a.S.Apply(TestData.Owner, a.Session, "typed note kept")); Assert.Equal(before, State(t)); Assert.Equal(100d, Stock(t, a.First));
        Assert.Equal("keep target", form.Lines.Single(r => r.Id == a.Line).Note);
    }
    [Theory]
    [InlineData(false, "room")]
    [InlineData(false, "category")]
    [InlineData(false, "inactive")]
    [InlineData(true, "room")]
    [InlineData(true, "category")]
    [InlineData(true, "inactive")]
    public void OldReviewCannotBypassCurrentMembershipAndActiveKeepsOriginalCasPriority(bool found, string change)
    {
        using var t = new TestDatabase(); var a = Seed(t, found); var old = Review(a.S, a.Session); Change(t, a.Target, change); var before = State(t);
        var result = a.S.ApplyChecked(TestData.Owner, a.Session, null, old.ApplyVersion);
        if (change == "inactive") { Assert.False(result.Ok); Assert.True(result.NoCommitConfirmed); Assert.Contains("reviewed sheet", result.Error!); }
        else Conflict(result);
        Assert.Equal(before, State(t));
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UncountedInvalidRowRemainsSkippedNotCountedZero(bool found)
    {
        using var t = new TestDatabase(); var a = Seed(t, found, count: null); Change(t, a.Target, "room"); Change(t, a.Target, "inactive");
        var result = a.S.ApplyChecked(TestData.Owner, a.Session, null, Review(a.S, a.Session).ApplyVersion); Assert.True(result.Ok, result.Error);
        Assert.Equal(found ? 0d : 100d, Stock(t, a.Target)); Assert.Equal(90d, Stock(t, a.First));
        Assert.DoesNotContain(a.Line, result.StockTakeApply!.CountedLineIds); Assert.Null(result.StockTakeApply.Sheet.Lines.Single(r => r.Id == a.Line).CountedQtyBase);
    }
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(true, false)]
    public void NullStoredDimensionIsWildcardNotAnInventedGlobalScope(bool found, bool roomWildcard)
    {
        using var t = new TestDatabase(); var a = Seed(t, found, roomScoped: !roomWildcard, categoryScoped: roomWildcard);
        Change(t, a.Target, roomWildcard ? "room" : "category");
        var result = a.S.ApplyChecked(TestData.Owner, a.Session, "stored note", Review(a.S, a.Session).ApplyVersion); Assert.True(result.Ok, result.Error);
        Assert.Equal(12d, Stock(t, a.Target)); Assert.True(result.StockTakeApply!.Session.IsApplied); Assert.Equal("stored note", result.StockTakeApply.Session.Note);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RestoredMembershipAndFreshReviewMayApplyWithoutRebasingStock(bool found)
    {
        using var t = new TestDatabase(); var a = Seed(t, found); Change(t, a.Target, "room"); Change(t, a.Target, "inactive");
        Conflict(a.S.ApplyChecked(TestData.Owner, a.Session, null, Review(a.S, a.Session).ApplyVersion));
        Sql(t, "UPDATE products SET room='R1',active=1 WHERE id=@id;", new { id = a.Target });
        var result = a.S.ApplyChecked(TestData.Owner, a.Session, null, Review(a.S, a.Session).ApplyVersion); Assert.True(result.Ok, result.Error); Assert.Equal(12d, Stock(t, a.Target));
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AuthenticatedOwnerFreshReviewStillRequiresMembership(bool found)
    {
        using var t = new TestDatabase(); var a = Seed(t, found); Change(t, a.Target, "category"); t.Database.Sessions.Enable();
        var login = new AuthService(t.Database, t.Audit, t.Settings, t.Log).Login("admin", "area11"); Assert.True(login.Ok, login.Error); var user = login.Value!;
        var before = State(t); Conflict(a.S.ApplyChecked(user, a.Session, null, Review(a.S, a.Session, user).ApplyVersion)); Assert.Equal(before, State(t));
        var noVersion = a.S.Apply(user, a.Session); Assert.False(noVersion.Ok); Assert.True(noVersion.NoCommitConfirmed); Assert.Equal(before, State(t));
    }
    [Fact]
    public void LaterBadRowIsRejectedBeforeAnyOrdinaryStockWrite()
    {
        using var t = new TestDatabase(); var a = Seed(t); Change(t, a.Target, "room");
        Sql(t, "CREATE TRIGGER synthetic_scope_first_write BEFORE UPDATE OF qty_base ON batches BEGIN SELECT RAISE(ABORT,'first write must not happen'); END;");
        var before = State(t); Conflict(a.S.ApplyChecked(TestData.Owner, a.Session, null, Review(a.S, a.Session).ApplyVersion)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void ReviewRetainsInactiveRowWithoutManufacturingCountEditOrRepairingIt()
    {
        using var t = new TestDatabase(); var a = Seed(t); Change(t, a.Target, "inactive"); var before = State(t);
        var form = Review(a.S, a.Session); var row = form.Lines.Single(r => r.Id == a.Line); Assert.Null(row.CountEdit); Assert.Equal(12d, row.CountedQtyBase);
        Assert.False(a.S.LoadCountEdit(TestData.Owner, a.Line).Ok); Conflict(a.S.ApplyChecked(TestData.Owner, a.Session, null, form.ApplyVersion)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void ClearAndRecountOfMovedActiveProductCannotBlessItsApplyScope()
    {
        using var t = new TestDatabase(); var a = Seed(t); Change(t, a.Target, "room");
        var edit = a.S.LoadCountEdit(TestData.Owner, a.Line).Value!; Assert.True(a.S.ClearCountChecked(TestData.Owner, a.Line, edit.EditVersion).Ok);
        edit = a.S.LoadCountEdit(TestData.Owner, a.Line).Value!; Assert.True(a.S.CountChecked(TestData.Owner, a.Line, 12, "unit", "new count", edit.EditVersion).Ok);
        var before = State(t); Conflict(a.S.ApplyChecked(TestData.Owner, a.Session, null, Review(a.S, a.Session).ApplyVersion)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void D120StillRefusesChangedStockEvenAfterMembershipRestored()
    {
        using var t = new TestDatabase(); var a = Seed(t, found: false); Change(t, a.Target, "room");
        Sql(t, "UPDATE batches SET qty_base=99 WHERE product_id=@id;", new { id = a.Target });
        Sql(t, "UPDATE products SET room='R1' WHERE id=@id;", new { id = a.Target }); var before = State(t);
        var result = a.S.ApplyChecked(TestData.Owner, a.Session, null, Review(a.S, a.Session).ApplyVersion);
        Assert.False(result.Ok); Assert.True(result.NoCommitConfirmed); Assert.Contains("Stock changed", result.Error!); Assert.Equal(before, State(t));
    }
    [Theory]
    [InlineData("BEFORE")]
    [InlineData("AFTER")]
    public void ValidMembershipStatementFaultRollsBackAndSameReviewMayRetry(string timing)
    {
        using var t = new TestDatabase(); var a = Seed(t); var form = Review(a.S, a.Session);
        Sql(t, timing == "BEFORE"
            ? "CREATE TRIGGER synthetic_scope_fault BEFORE INSERT ON batches BEGIN SELECT RAISE(ABORT,'synthetic'); END;"
            : "CREATE TRIGGER synthetic_scope_fault AFTER INSERT ON batches BEGIN SELECT RAISE(ABORT,'synthetic'); END;");
        var before = State(t); var failed = a.S.ApplyChecked(TestData.Owner, a.Session, null, form.ApplyVersion); Assert.False(failed.Ok); Assert.True(failed.NoCommitConfirmed); Assert.Equal(before, State(t));
        Sql(t, "DROP TRIGGER synthetic_scope_fault;"); Assert.True(a.S.ApplyChecked(TestData.Owner, a.Session, null, form.ApplyVersion).Ok);
    }
    [Fact]
    public void ValidMembershipDeferredCommitFaultKeepsUnknownClassification()
    {
        using var t = new TestDatabase(); var a = Seed(t); var form = Review(a.S, a.Session);
        Sql(t, "CREATE TABLE synthetic_scope_deferred(id INTEGER REFERENCES products(id) DEFERRABLE INITIALLY DEFERRED);");
        Sql(t, "CREATE TRIGGER synthetic_scope_commit AFTER INSERT ON batches BEGIN INSERT INTO synthetic_scope_deferred(id) VALUES(-999); END;");
        var before = State(t); var result = a.S.ApplyChecked(TestData.Owner, a.Session, null, form.ApplyVersion); Assert.False(result.Ok); Assert.False(result.NoCommitConfirmed); Assert.Equal(before, State(t));
    }
    [Fact]
    public void AppliedHistoryRemainsReadableAfterProductLeavesScope()
    {
        using var t = new TestDatabase(); var a = Seed(t); Assert.True(a.S.ApplyChecked(TestData.Owner, a.Session, null, Review(a.S, a.Session).ApplyVersion).Ok);
        Change(t, a.Target, "room"); Change(t, a.Target, "inactive"); var before = State(t); var history = Review(a.S, a.Session);
        Assert.True(history.Session.IsApplied); Assert.Null(history.ApplyVersion); Assert.Contains(history.Lines, r => r.Id == a.Line);
        var again = a.S.Apply(TestData.Owner, a.Session); Assert.False(again.Ok); Assert.Contains("only once", again.Error!); Assert.Equal(before, State(t));
    }
}
