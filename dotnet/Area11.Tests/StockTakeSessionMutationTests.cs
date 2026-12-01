using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>Public service and loaded-baseline paths only. Additive; execution UNRUN here.</summary>
public sealed class StockTakeSessionMutationTests
{
    private static StockTakeService Takes(TestDatabase t) => new(t.Database, t.Audit,
        new NumberingService(t.Settings), t.Settings, TestData.Permissions(t), t.Log);
    private static void Sql(TestDatabase t, string sql, object? args = null) => t.Database.Tx(c => { t.Database.Execute(c, sql, args); });
    private static StockTakeSessionEditForm Saved(ServiceResult result)
    { Assert.True(result.Ok, result.Error); return Assert.IsType<StockTakeSessionEditForm>(result.StockTakeSessionEdit); }
    private static void Refused(ServiceResult r) { Assert.False(r.Ok); Assert.True(r.NoCommitConfirmed); }
    private static (StockTakeService S, StockTakeSessionEditForm Form, int Found) Seed(TestDatabase t)
    {
        TestData.AddProduct(t); var s = Takes(t); var f = Saved(s.OpenChecked(TestData.Owner));
        var p = TestData.AddProduct(t, name: "Synthetic found", batchQty: 0);
        Sql(t, "DELETE FROM batches WHERE product_id=@p;", new { p }); return (s, f, p);
    }
    private static EditVersion FoundToken(StockTakeService s, int session, int product) =>
        s.NotOnSheet(TestData.Owner, session).Single(p => p.Id == product).EditVersion!;
    private static string State(TestDatabase t) => t.Database.Read(c => string.Join("\n", new[] {
        "stock_takes", "stock_take_items", "batches", "stock_movements", "audit_logs", "settings", "sqlite_sequence",
        "stock_take_stock_revisions", "stock_take_product_revisions", "stock_take_pack_revisions", "stock_take_unit_revision"
    }.Select(table => {
        var cols = t.Database.Query<string>(c, "SELECT name FROM pragma_table_info(@table);", new { table });
        var projection = string.Join("||':'||", cols.Select(col => "quote(\"" + col + "\")"));
        return table + "=" + string.Join(";", t.Database.Query<string>(c, $"SELECT {projection} FROM {table} ORDER BY 1;"));
    })));
    private static User Manager(TestDatabase t)
    {
        var staff = TestData.Cashier(t); Sql(t, "UPDATE users SET role='manager' WHERE id=@id;", new { id = staff.Id });
        return new User { Id = staff.Id, Name = staff.Name, Role = "manager" };
    }

    [Fact]
    public void OpenReturnsItsExactFrozenSessionAndDefensiveCopies()
    {
        using var t = new TestDatabase(); TestData.AddProduct(t); var result = Takes(t).OpenChecked(TestData.Owner, note: "opening");
        var f = Saved(result); Assert.Equal(result.Value!.Id, f.SessionId); Assert.Equal("opening", f.Session.Note);
        var row = Assert.Single(f.Lines); Assert.Equal(100d, row.SystemQtyBase); Assert.NotNull(row.CountEdit);
        row.ProductName = "mutated"; f.Session.Status = "cancelled"; Assert.NotEqual("mutated", Assert.Single(f.Lines).ProductName); Assert.True(f.Session.IsOpen);
    }
    [Fact]
    public void MultipleOpenSessionsRemainAllowedWithoutReplacingFirstReceipt()
    {
        using var t = new TestDatabase(); TestData.AddProduct(t); var s = Takes(t);
        var first = Saved(s.OpenChecked(TestData.Owner)); var second = Saved(s.OpenChecked(TestData.Owner));
        Assert.NotEqual(first.SessionId, second.SessionId); Assert.Equal(second.SessionId, s.Current(TestData.Owner)!.Id);
        Assert.Equal(first.SessionId, s.LoadSessionEdit(TestData.Owner, first.SessionId).Value!.SessionId);
    }
    [Fact]
    public void EmptyScopeRollsBackNumberAuditAndSessionWithKnownFailure()
    {
        using var t = new TestDatabase(); TestData.AddProduct(t); var s = Takes(t); var before = State(t);
        Refused(s.OpenChecked(TestData.Owner, "absent synthetic room")); Assert.Equal(before, State(t));
    }
    [Fact]
    public void OpenTrimsScopeAndKeepsOriginalBookCost()
    {
        using var t = new TestDatabase(); TestData.AddProduct(t); Sql(t, "UPDATE products SET room='A';");
        var f = Saved(Takes(t).OpenChecked(TestData.Owner, " A ", note: " note "));
        Assert.Equal("A", f.Session.Room); Assert.Equal("note", f.Session.Note); Assert.Single(f.Lines);
    }
    [Fact]
    public void HiddenOpenAndAddedReceiptNeverRevealRawValues()
    {
        using var t = new TestDatabase(); var a = Seed(t);
        Assert.True(t.Settings.Set(MasterFoundationSettings.ProfitShowMargins, false, TestData.Owner).Ok);
        var opened = Saved(a.S.OpenChecked(TestData.Owner)); Assert.False(opened.Session.CostKnown);
        Assert.All(opened.Lines, line => Assert.Null(line.ValuePaisa));
        var added = Saved(a.S.AddFoundChecked(TestData.Owner, a.Form.SessionId, a.Found, FoundToken(a.S, a.Form.SessionId, a.Found)));
        Assert.False(added.Session.CostKnown); Assert.All(added.Lines, line => Assert.Null(line.ValuePaisa));
    }
    [Theory]
    [InlineData("UPDATE users SET active=0 WHERE id=1;")]
    [InlineData("UPDATE users SET role='cashier' WHERE id=1;")]
    public void OpenAndAddRejectChangedStoredActor(string change)
    {
        using var t = new TestDatabase(); var a = Seed(t); var token = FoundToken(a.S, a.Form.SessionId, a.Found);
        Sql(t, change); var before = State(t);
        Refused(a.S.OpenChecked(TestData.Owner));
        Refused(a.S.AddFoundChecked(TestData.Owner, a.Form.SessionId, a.Found, token)); Assert.Equal(before, State(t));
    }
    [Theory]
    [InlineData("stock_takes")]
    [InlineData("audit_logs")]
    public void OpenStatementFaultRollsBackWholeStateAndAllowsFreshAttempt(string table)
    {
        using var t = new TestDatabase(); TestData.AddProduct(t); var s = Takes(t);
        Sql(t, "CREATE TRIGGER synthetic_open_fault AFTER INSERT ON " + table + " BEGIN SELECT RAISE(ABORT,'synthetic'); END;"); var before = State(t);
        Refused(s.OpenChecked(TestData.Owner)); Assert.Equal(before, State(t)); Sql(t, "DROP TRIGGER synthetic_open_fault;"); Saved(s.OpenChecked(TestData.Owner));
    }
    [Fact]
    public void AddedReceiptHasActualLineIdentityAndImmediateCountEditor()
    {
        using var t = new TestDatabase(); var a = Seed(t);
        var saved = Saved(a.S.AddFoundChecked(TestData.Owner, a.Form.SessionId, a.Found, FoundToken(a.S, a.Form.SessionId, a.Found)));
        var row = saved.Lines.Single(line => line.Id == saved.SavedLineId); Assert.Equal(a.Found, row.ProductId); Assert.Null(row.BatchId);
        Assert.NotNull(row.CountEdit); Assert.True(a.S.CountChecked(TestData.Owner, row.Id, 3, "unit", null, row.CountEdit!.EditVersion).Ok);
        Assert.True(a.S.Apply(TestData.Owner, a.Form.SessionId).Ok);
    }
    [Fact]
    public void AddReplayIsRefusedNotInferredAsSuccess()
    {
        using var t = new TestDatabase(); var a = Seed(t); var token = FoundToken(a.S, a.Form.SessionId, a.Found);
        Saved(a.S.AddFoundChecked(TestData.Owner, a.Form.SessionId, a.Found, token)); var before = State(t);
        Refused(a.S.AddFoundChecked(TestData.Owner, a.Form.SessionId, a.Found, token)); Assert.Equal(before, State(t));
        Refused(a.S.AddFound(TestData.Owner, a.Form.SessionId, a.Found)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void ChangedCountSetInvalidatesDisplayedFoundSelection()
    {
        using var t = new TestDatabase(); var a = Seed(t); var token = FoundToken(a.S, a.Form.SessionId, a.Found);
        Assert.True(a.S.Count(TestData.Owner, a.Form.Lines[0].Id, 90, "unit", null).Ok); var before = State(t);
        Refused(a.S.AddFoundChecked(TestData.Owner, a.Form.SessionId, a.Found, token)); Assert.Equal(before, State(t));
    }
    [Theory]
    [InlineData("UPDATE products SET cost_paisa=12345 WHERE name='Synthetic found';")]
    [InlineData("UPDATE products SET box_strips=3 WHERE name='Synthetic found';")]
    [InlineData("UPDATE products SET active=0 WHERE name='Synthetic found';")]
    public void ChangedFoundProductContextRefusesWithoutWrites(string change)
    {
        using var t = new TestDatabase(); var a = Seed(t); var token = FoundToken(a.S, a.Form.SessionId, a.Found); Sql(t, change); var before = State(t);
        Refused(a.S.AddFoundChecked(TestData.Owner, a.Form.SessionId, a.Found, token)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void PackABABeforeAddIsNotFreshSelection()
    {
        using var t = new TestDatabase(); var a = Seed(t); var token = FoundToken(a.S, a.Form.SessionId, a.Found);
        Sql(t, "UPDATE products SET box_strips=3 WHERE id=@id;", new { id = a.Found }); Sql(t, "UPDATE products SET box_strips=2 WHERE id=@id;", new { id = a.Found });
        Refused(a.S.AddFoundChecked(TestData.Owner, a.Form.SessionId, a.Found, token));
    }
    [Fact]
    public void FoundReceiptAndDeletionABABeforeAddInvalidatesSearch()
    {
        using var t = new TestDatabase(); var a = Seed(t); var token = FoundToken(a.S, a.Form.SessionId, a.Found);
        Sql(t, "INSERT INTO batches(product_id,batch_no,qty_base) VALUES(@id,'SYN-ABA',0);", new { id = a.Found });
        Sql(t, "DELETE FROM batches WHERE product_id=@id;", new { id = a.Found });
        Refused(a.S.AddFoundChecked(TestData.Owner, a.Form.SessionId, a.Found, token));
    }
    [Fact]
    public void AnotherSessionCannotConsumeFoundToken()
    {
        using var t = new TestDatabase(); var a = Seed(t); var token = FoundToken(a.S, a.Form.SessionId, a.Found); var second = Saved(a.S.OpenChecked(TestData.Owner));
        Refused(a.S.AddFoundChecked(TestData.Owner, second.SessionId, a.Found, token));
    }
    [Fact]
    public void AnotherDatabaseCannotConsumeFoundToken()
    {
        using var one = new TestDatabase(); using var two = new TestDatabase(); var a = Seed(one); var b = Seed(two);
        Refused(b.S.AddFoundChecked(TestData.Owner, b.Form.SessionId, b.Found, FoundToken(a.S, a.Form.SessionId, a.Found)));
    }
    [Fact]
    public void SessionTokenIsNotAFoundScopeToken()
    {
        using var t = new TestDatabase(); var a = Seed(t); Refused(a.S.AddFoundChecked(TestData.Owner, a.Form.SessionId, a.Found, a.Form.EditVersion));
    }
    [Fact]
    public void CheckedNullVersionsAreKnownRefusals()
    {
        using var t = new TestDatabase(); var a = Seed(t); var before = State(t);
        Refused(a.S.AddFoundChecked(TestData.Owner, a.Form.SessionId, a.Found, null)); Refused(a.S.CancelChecked(TestData.Owner, a.Form.SessionId, "reason", null)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void AddTotalsFaultRollsBackNewLineAndGuardThenRetriesOnce()
    {
        using var t = new TestDatabase(); var a = Seed(t); var token = FoundToken(a.S, a.Form.SessionId, a.Found);
        Sql(t, "CREATE TRIGGER synthetic_add_fault AFTER UPDATE OF items_count ON stock_takes BEGIN SELECT RAISE(ABORT,'synthetic'); END;"); var before = State(t);
        Refused(a.S.AddFoundChecked(TestData.Owner, a.Form.SessionId, a.Found, token)); Assert.Equal(before, State(t));
        Sql(t, "DROP TRIGGER synthetic_add_fault;"); Saved(a.S.AddFoundChecked(TestData.Owner, a.Form.SessionId, a.Found, token));
    }
    [Fact]
    public void CancelReceiptClosesSameSessionWithoutDeletingCounts()
    {
        using var t = new TestDatabase(); var a = Seed(t); Assert.True(a.S.Count(TestData.Owner, a.Form.Lines[0].Id, 90, "unit", "count note").Ok);
        var loaded = a.S.LoadSessionEdit(TestData.Owner, a.Form.SessionId).Value!;
        var saved = Saved(a.S.CancelChecked(TestData.Owner, a.Form.SessionId, " owner reason ", loaded.EditVersion));
        Assert.Equal(a.Form.SessionId, saved.SessionId); Assert.Equal("cancelled", saved.Session.Status); Assert.Equal("Cancelled: owner reason", saved.Session.Note);
        Assert.Equal(90d, Assert.Single(saved.Lines).CountedQtyBase); Assert.Null(Assert.Single(saved.Lines).CountEdit);
    }
    [Fact]
    public void StaleCancelDoesNotLockNewCount()
    {
        using var t = new TestDatabase(); var a = Seed(t); Assert.True(a.S.Count(TestData.Owner, a.Form.Lines[0].Id, 90, "unit", null).Ok); var before = State(t);
        Refused(a.S.CancelChecked(TestData.Owner, a.Form.SessionId, "old reason", a.Form.EditVersion)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void CountClearABAInvalidatesCancelEvenWhenVisibleCountReturnsNull()
    {
        using var t = new TestDatabase(); var a = Seed(t); var line = a.Form.Lines[0].Id;
        Assert.True(a.S.Count(TestData.Owner, line, 90, "unit", null).Ok); Assert.True(a.S.ClearCount(TestData.Owner, line).Ok);
        Refused(a.S.CancelChecked(TestData.Owner, a.Form.SessionId, "old reason", a.Form.EditVersion));
    }
    [Fact]
    public void AddFoundInvalidatesCancelReviewedBeforeAddition()
    {
        using var t = new TestDatabase(); var a = Seed(t); Saved(a.S.AddFoundChecked(TestData.Owner, a.Form.SessionId, a.Found, FoundToken(a.S, a.Form.SessionId, a.Found)));
        Refused(a.S.CancelChecked(TestData.Owner, a.Form.SessionId, "old reason", a.Form.EditVersion));
    }
    [Fact]
    public void RepeatCancelNeverBecomesInferredSuccessOrSecondAudit()
    {
        using var t = new TestDatabase(); var a = Seed(t); Saved(a.S.CancelChecked(TestData.Owner, a.Form.SessionId, "reason", a.Form.EditVersion)); var before = State(t);
        Refused(a.S.CancelChecked(TestData.Owner, a.Form.SessionId, "reason", a.Form.EditVersion)); Refused(a.S.Cancel(TestData.Owner, a.Form.SessionId, "reason")); Assert.Equal(before, State(t));
    }
    [Theory]
    [InlineData("UPDATE users SET active=0 WHERE id=1;")]
    [InlineData("UPDATE users SET role='manager' WHERE id=1;")]
    [InlineData("DELETE FROM users WHERE id=1;")]
    public void CurrentManagementIdentityIsRequiredEvenOnLegacyCancel(string change)
    {
        using var t = new TestDatabase(); var a = Seed(t); Sql(t, change); var before = State(t);
        Refused(a.S.Cancel(TestData.Owner, a.Form.SessionId, "reason")); Assert.Equal(before, State(t));
    }
    [Fact]
    public void ForgedManagerRoleDoesNotAuthorizeRealCashierId()
    {
        using var t = new TestDatabase(); var a = Seed(t); var cashier = TestData.Cashier(t);
        Refused(a.S.Cancel(new User { Id = cashier.Id, Role = "manager" }, a.Form.SessionId, "forged"));
    }
    [Fact]
    public void ManagerWithoutStockTakeModuleCanCancelButGetsNoSheetOrMoney()
    {
        using var t = new TestDatabase(); var a = Seed(t); var manager = Manager(t);
        Assert.True(TestData.Permissions(t).Set(TestData.Owner, manager.Id, Modules.StockTake, false).Ok);
        var loaded = a.S.LoadCancelEdit(manager, a.Form.SessionId); Assert.True(loaded.Ok, loaded.Error);
        Assert.Empty(loaded.Value!.Lines); Assert.False(loaded.Value.Session.CostKnown);
        var saved = Saved(a.S.CancelChecked(manager, a.Form.SessionId, "manager reason", loaded.Value.EditVersion));
        Assert.Empty(saved.Lines); Assert.Equal("cancelled", saved.Session.Status); Assert.Equal(0L, saved.Session.ShortPaisa);
    }
    [Fact]
    public void ShortReasonIsKnownNoCommitAndRetainsValidBaseline()
    {
        using var t = new TestDatabase(); var a = Seed(t); Refused(a.S.CancelChecked(TestData.Owner, a.Form.SessionId, "no", a.Form.EditVersion));
        Saved(a.S.CancelChecked(TestData.Owner, a.Form.SessionId, "valid reason", a.Form.EditVersion));
    }
    [Fact]
    public void CancelAuditFaultRollsBackStatusNoteAndAudit()
    {
        using var t = new TestDatabase(); var a = Seed(t);
        Sql(t, "CREATE TRIGGER synthetic_cancel_fault AFTER INSERT ON audit_logs BEGIN SELECT RAISE(ABORT,'synthetic'); END;"); var before = State(t);
        Refused(a.S.CancelChecked(TestData.Owner, a.Form.SessionId, "reason", a.Form.EditVersion)); Assert.Equal(before, State(t));
        Sql(t, "DROP TRIGGER synthetic_cancel_fault;"); Saved(a.S.CancelChecked(TestData.Owner, a.Form.SessionId, "reason", a.Form.EditVersion));
    }
    [Fact]
    public void AnotherSessionCannotBeCancelledWithFirstToken()
    {
        using var t = new TestDatabase(); var a = Seed(t); var second = Saved(a.S.OpenChecked(TestData.Owner));
        Refused(a.S.CancelChecked(TestData.Owner, second.SessionId, "reason", a.Form.EditVersion));
        Refused(a.S.CancelChecked(TestData.Owner, a.Form.SessionId, "reason", FoundToken(a.S, a.Form.SessionId, a.Found)));
        using var other = new TestDatabase(); var b = Seed(other);
        Refused(b.S.CancelChecked(TestData.Owner, b.Form.SessionId, "reason", a.Form.EditVersion));
    }
    [Fact]
    public void AuthenticatedHostClosesUnversionedDoorsAndRejectsUnprovedActor()
    {
        using var t = new TestDatabase(); var a = Seed(t); t.Database.Sessions.Enable();
        var auth = new AuthService(t.Database, t.Audit, t.Settings, t.Log); var login = auth.Login("admin", "area11"); Assert.True(login.Ok, login.Error); var user = login.Value!;
        Refused(a.S.Cancel(TestData.Owner, a.Form.SessionId, "unproved")); Refused(a.S.AddFound(user, a.Form.SessionId, a.Found)); Refused(a.S.Cancel(user, a.Form.SessionId, "unversioned"));
        var form = a.S.LoadSessionEdit(user, a.Form.SessionId); Assert.True(form.Ok); Saved(a.S.CancelChecked(user, a.Form.SessionId, "proved", form.Value!.EditVersion));
    }
    [Theory]
    [InlineData("open")]
    [InlineData("add")]
    [InlineData("cancel")]
    public void DeferredCommitFailureIsUnknownNotSafeRetry(string route)
    {
        using var t = new TestDatabase(); var a = Seed(t); var token = FoundToken(a.S, a.Form.SessionId, a.Found);
        Sql(t, "CREATE TABLE synthetic_session_deferred(id INTEGER REFERENCES products(id) DEFERRABLE INITIALLY DEFERRED);");
        var trigger = route == "open" ? "AFTER INSERT ON stock_takes" : route == "add" ? "AFTER INSERT ON stock_take_items" : "AFTER UPDATE OF status ON stock_takes";
        Sql(t, "CREATE TRIGGER synthetic_session_commit " + trigger + " BEGIN INSERT INTO synthetic_session_deferred(id) VALUES(-999); END;"); var before = State(t);
        ServiceResult result = route == "open" ? a.S.OpenChecked(TestData.Owner) : route == "add"
            ? a.S.AddFoundChecked(TestData.Owner, a.Form.SessionId, a.Found, token)
            : a.S.CancelChecked(TestData.Owner, a.Form.SessionId, "reason", a.Form.EditVersion);
        Assert.False(result.Ok); Assert.False(result.NoCommitConfirmed); Assert.Contains("unconfirmed", result.Error!); Assert.Equal(before, State(t));
    }
    [Fact]
    public void RevokedStockTakeGrantRefusesAddBeforeAnyWrite()
    {
        using var t = new TestDatabase(); var a = Seed(t); var staff = TestData.Cashier(t);
        Assert.True(TestData.Permissions(t).Set(TestData.Owner, staff.Id, Modules.StockTake, true).Ok);
        var selected = a.S.NotOnSheet(staff, a.Form.SessionId).Single(p => p.Id == a.Found);
        Assert.True(TestData.Permissions(t).Set(TestData.Owner, staff.Id, Modules.StockTake, false).Ok);
        Refused(a.S.AddFoundChecked(staff, a.Form.SessionId, a.Found, selected.EditVersion));
    }
}
