using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>D-121/A public paths only. Synthetic fixtures; execution UNRUN in this sandbox.</summary>
public sealed class StockTakeFoundEligibilityTests
{
    private static StockTakeService Takes(TestDatabase t) => new(t.Database, t.Audit,
        new NumberingService(t.Settings), t.Settings, TestData.Permissions(t), t.Log);
    private static void Sql(TestDatabase t, string sql, object? args = null) =>
        t.Database.Tx(c => { t.Database.Execute(c, sql, args); });
    private static (StockTakeService S, int Session, int Product) Seed(TestDatabase t, bool scoped = false)
    {
        var stock = TestData.AddProduct(t);
        Sql(t, "INSERT INTO categories(id,name) VALUES(1001,'Synthetic Inside'),(1002,'Synthetic Outside');");
        Sql(t, "UPDATE products SET room='R1',category_id=1001 WHERE id=@id;", new { id = stock });
        var s = Takes(t); var opened = s.OpenChecked(TestData.Owner, scoped ? "R1" : null, scoped ? 1001 : null);
        Assert.True(opened.Ok, opened.Error);
        var product = TestData.AddProduct(t, name: "Synthetic Found", batchQty: 0);
        Sql(t, "DELETE FROM batches WHERE product_id=@id;", new { id = product });
        Sql(t, "UPDATE products SET room='R1',category_id=1001 WHERE id=@id;", new { id = product });
        return (s, opened.Value!.Id, product);
    }
    private static EditVersion Token(StockTakeService s, int session, int product, User? user = null)
    {
        var result = s.LoadFound(user ?? TestData.Owner, session);
        Assert.True(result.Ok, result.Error);
        return Assert.Single(result.Value!.Where(p => p.Id == product)).EditVersion!;
    }
    private static string State(TestDatabase t) => t.Database.Read(c => string.Join("\n", new[] {
        "stock_takes", "stock_take_items", "batches", "stock_movements", "audit_logs", "settings", "sqlite_sequence",
        "products", "stock_take_stock_revisions", "stock_take_product_revisions", "stock_take_pack_revisions", "stock_take_unit_revision"
    }.Select(table => {
        var cols = t.Database.Query<string>(c, "SELECT name FROM pragma_table_info(@table);", new { table });
        var projection = string.Join("||':'||", cols.Select(col => "quote(\"" + col + "\")"));
        return table + "=" + string.Join(";", t.Database.Query<string>(c, $"SELECT {projection} FROM {table} ORDER BY 1;"));
    })));
    private static void Refused(ServiceResult result) { Assert.False(result.Ok); Assert.True(result.NoCommitConfirmed); }

    [Theory]
    [InlineData("checked")]
    [InlineData("legacy")]
    [InlineData("authenticated")]
    public void EligibleNoBatchStillCountsAndAppliesWithExactReceipt(string route)
    {
        using var t = new TestDatabase(); var a = Seed(t); User user = TestData.Owner;
        if (route == "authenticated")
        {
            t.Database.Sessions.Enable();
            var login = new AuthService(t.Database, t.Audit, t.Settings, t.Log).Login("admin", "area11");
            Assert.True(login.Ok, login.Error); user = login.Value!;
        }
        var token = Token(a.S, a.Session, a.Product, user);
        var added = route == "legacy" ? a.S.AddFound(user, a.Session, a.Product)
            : a.S.AddFoundChecked(user, a.Session, a.Product, token);
        Assert.True(added.Ok, added.Error); var saved = added.StockTakeSessionEdit!;
        Assert.Equal(a.Session, saved.SessionId);
        var line = Assert.Single(saved.Lines.Where(r => r.Id == saved.SavedLineId));
        Assert.Equal(a.Product, line.ProductId); Assert.Null(line.BatchId); Assert.Equal(0d, line.SystemQtyBase);
        var edit = a.S.LoadCountEdit(user, line.Id); Assert.True(edit.Ok, edit.Error);
        var counted = a.S.CountChecked(user, line.Id, 3, "unit", "synthetic", edit.Value!.EditVersion);
        Assert.True(counted.Ok, counted.Error);
        var review = a.S.LoadSessionEdit(user, a.Session); Assert.True(review.Ok, review.Error);
        var applied = a.S.ApplyChecked(user, a.Session, null, review.Value!.ApplyVersion);
        Assert.True(applied.Ok, applied.Error); Assert.Equal(1, applied.Value!.NewBatches);
        Assert.True(applied.StockTakeApply!.Session.IsApplied);
        Assert.Equal(3d, t.Database.Read(c => t.Database.QuerySingle<double>(c,
            "SELECT SUM(qty_base) FROM batches WHERE product_id=@id;", new { id = a.Product })));
    }

    [Theory]
    [InlineData(0d, true)]
    [InlineData(7d, true)]
    [InlineData(-5d, true)]
    [InlineData(0d, false)]
    [InlineData(7d, false)]
    [InlineData(-5d, false)]
    public void AnyBatchIncludingInactiveZeroAndHistoricalNegativeIsIneligible(double qty, bool active)
    {
        using var t = new TestDatabase(); var a = Seed(t); var old = Token(a.S, a.Session, a.Product);
        Sql(t, "INSERT INTO batches(product_id,batch_no,qty_base,active) VALUES(@id,'SYN-HISTORY',@qty,@active);", new { id = a.Product, qty, active });
        var before = State(t); var result = a.S.LoadFound(TestData.Owner, a.Session);
        Assert.True(result.Ok, result.Error); Assert.DoesNotContain(result.Value!, p => p.Id == a.Product);
        var catalogue = Assert.Single(a.S.NotOnSheet(TestData.Owner, a.Session));
        Assert.Equal(a.Product, catalogue.Id); Assert.Null(catalogue.EditVersion);
        Refused(a.S.AddFound(TestData.Owner, a.Session, a.Product));
        Refused(a.S.AddFoundChecked(TestData.Owner, a.Session, a.Product, old)); Assert.Equal(before, State(t));
    }

    [Fact]
    public void DeliveryBeforeFreshSearchCannotBecomeNewZeroBookGinti()
    {
        using var t = new TestDatabase(); var a = Seed(t);
        Sql(t, "INSERT INTO batches(product_id,batch_no,qty_base) VALUES(@id,'SYN-DELIVERY',10);", new { id = a.Product });
        var before = State(t);
        Assert.DoesNotContain(a.S.LoadFound(TestData.Owner, a.Session).Value!, p => p.Id == a.Product);
        Refused(a.S.AddFound(TestData.Owner, a.Session, a.Product)); Assert.Equal(before, State(t));
    }

    [Theory]
    [InlineData("R1", 1001, true)]
    [InlineData("R2", 1001, false)]
    [InlineData(null, 1001, false)]
    [InlineData("R1", 1002, false)]
    [InlineData("R1", null, false)]
    public void StoredRoomAndCategoryScopeIsSharedByPickerAndLegacyWriter(string? room, int? category, bool allowed)
    {
        using var t = new TestDatabase(); var a = Seed(t, true);
        Sql(t, "UPDATE products SET room=@room,category_id=@category WHERE id=@id;", new { room, category, id = a.Product });
        var before = State(t); var result = a.S.LoadFound(TestData.Owner, a.Session); Assert.True(result.Ok, result.Error);
        Assert.Equal(allowed, result.Value!.Any(p => p.Id == a.Product));
        var added = a.S.AddFound(TestData.Owner, a.Session, a.Product); Assert.Equal(allowed, added.Ok);
        if (!allowed) { Refused(added); Assert.Equal(before, State(t)); }
    }

    [Theory]
    [InlineData("room")]
    [InlineData("category")]
    public void ScopedProductMoveAfterSearchRejectsBothCheckedAndLegacyAdd(string change)
    {
        using var t = new TestDatabase(); var a = Seed(t, true); var token = Token(a.S, a.Session, a.Product);
        Sql(t, change == "room" ? "UPDATE products SET room='R2' WHERE id=@id;" : "UPDATE products SET category_id=1002 WHERE id=@id;", new { id = a.Product });
        var before = State(t); Refused(a.S.AddFoundChecked(TestData.Owner, a.Session, a.Product, token));
        Refused(a.S.AddFound(TestData.Owner, a.Session, a.Product)); Assert.Equal(before, State(t));
    }

    [Theory]
    [InlineData("room")]
    [InlineData("category")]
    public void GlobalScopeStillPinsDisplayedProductScopeContext(string change)
    {
        using var t = new TestDatabase(); var a = Seed(t); var token = Token(a.S, a.Session, a.Product);
        Sql(t, change == "room" ? "UPDATE products SET room='R2' WHERE id=@id;" : "UPDATE products SET category_id=1002 WHERE id=@id;", new { id = a.Product });
        var before = State(t); Refused(a.S.AddFoundChecked(TestData.Owner, a.Session, a.Product, token)); Assert.Equal(before, State(t));
        Assert.True(a.S.AddFoundChecked(TestData.Owner, a.Session, a.Product, Token(a.S, a.Session, a.Product)).Ok);
    }

    [Fact]
    public void OrdinaryBatchRowCannotReceiveLegacyFoundDuplicate()
    {
        using var t = new TestDatabase(); var a = Seed(t);
        var row = Assert.Single(a.S.LoadSessionEdit(TestData.Owner, a.Session).Value!.Lines);
        var before = State(t); Refused(a.S.AddFound(TestData.Owner, a.Session, row.ProductId)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void NullBatchRowRemainsDuplicateEvenWithoutAnyBatches()
    {
        using var t = new TestDatabase(); var a = Seed(t); Assert.True(a.S.AddFound(TestData.Owner, a.Session, a.Product).Ok);
        var before = State(t); Assert.Empty(a.S.LoadFound(TestData.Owner, a.Session).Value!);
        Refused(a.S.AddFound(TestData.Owner, a.Session, a.Product)); Assert.Equal(before, State(t));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingOrClosedSessionIsFailureNotVerifiedEmpty(bool missing)
    {
        using var t = new TestDatabase(); var a = Seed(t);
        if (!missing) Sql(t, "UPDATE stock_takes SET status='cancelled' WHERE id=@id;", new { id = a.Session });
        var before = State(t); var id = missing ? -999 : a.Session;
        var result = a.S.LoadFound(TestData.Owner, id); Assert.False(result.Ok); Assert.Null(result.Value);
        Assert.All(a.S.NotOnSheet(TestData.Owner, id), p => Assert.Null(p.EditVersion));
        Refused(a.S.AddFound(TestData.Owner, id, a.Product)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void VerifiedEmptySearchIsSuccessfulAndReadOnly()
    {
        using var t = new TestDatabase(); var a = Seed(t); var before = State(t);
        var result = a.S.LoadFound(TestData.Owner, a.Session, "SYNTHETIC-NO-MATCH-57281");
        Assert.True(result.Ok, result.Error); Assert.Empty(result.Value!); Assert.Equal(before, State(t));
    }
    [Theory]
    [InlineData("products")]
    [InlineData("batches")]
    [InlineData("stock_take_pack_revisions")]
    public void ReadSchemaFailureIsNotEmptySuccessOrRawSqlError(string table)
    {
        using var t = new TestDatabase(); var a = Seed(t);
        Sql(t, "ALTER TABLE " + table + " RENAME TO synthetic_missing_table;");
        var result = a.S.LoadFound(TestData.Owner, a.Session); Assert.False(result.Ok); Assert.Null(result.Value);
        Assert.DoesNotContain("no such table", result.Error ?? string.Empty); Assert.Empty(a.S.NotOnSheet(TestData.Owner, a.Session));
    }
    [Fact]
    public void MissingCandidateRevisionFailsWholeReadNotPartialList()
    {
        using var t = new TestDatabase(); var a = Seed(t);
        Sql(t, "DELETE FROM stock_take_pack_revisions WHERE product_id=@id;", new { id = a.Product });
        var before = State(t); var result = a.S.LoadFound(TestData.Owner, a.Session);
        Assert.False(result.Ok); Assert.Null(result.Value); Assert.Equal(before, State(t));
    }
    [Fact]
    public void HiddenCostIsMaskedWithoutChangingEligibilityOrFrozenCost()
    {
        using var t = new TestDatabase(); var a = Seed(t);
        Assert.True(t.Settings.Set(MasterFoundationSettings.ProfitShowMargins, false, TestData.Owner).Ok);
        var p = Assert.Single(a.S.LoadFound(TestData.Owner, a.Session).Value!);
        Assert.False(p.CostKnown); Assert.Equal(0L, p.CostPaisa); Assert.False(p.MarginKnown);
        var add = a.S.AddFoundChecked(TestData.Owner, a.Session, a.Product, p.EditVersion); Assert.True(add.Ok, add.Error);
        Assert.False(add.StockTakeSessionEdit!.Session.CostKnown);
        Assert.Equal(20000L, t.Database.Read(c => t.Database.QuerySingle<long>(c,
            "SELECT system_cost_paisa FROM stock_take_items WHERE product_id=@id;", new { id = a.Product })));
    }
    [Fact]
    public void IneligibleFirstFortyMatchesDoNotHideEligibleCandidate()
    {
        using var t = new TestDatabase(); var a = Seed(t);
        for (var i = 0; i < 45; i++) TestData.AddProduct(t, name: "AAA Synthetic stocked " + i);
        Assert.Contains(a.S.LoadFound(TestData.Owner, a.Session).Value!, p => p.Id == a.Product);
    }
    [Fact]
    public void NameFilterTrimsAndLimitsEligibleRowsToForty()
    {
        using var t = new TestDatabase(); var a = Seed(t);
        for (var i = 0; i < 45; i++)
        {
            var id = TestData.AddProduct(t, name: "ZZZ Synthetic " + i);
            Sql(t, "DELETE FROM batches WHERE product_id=@id;", new { id });
        }
        var result = a.S.LoadFound(TestData.Owner, a.Session, "  ZZZ Synthetic  ");
        Assert.True(result.Ok, result.Error); Assert.Equal(40, result.Value!.Count);
        Assert.All(result.Value!, p => Assert.StartsWith("ZZZ Synthetic", p.Name));
    }
    [Fact]
    public void AuthenticatedHostRequiresProofAndStillRejectsUnversionedAdd()
    {
        using var t = new TestDatabase(); var a = Seed(t); t.Database.Sessions.Enable();
        Assert.False(a.S.LoadFound(TestData.Owner, a.Session).Ok);
        var login = new AuthService(t.Database, t.Audit, t.Settings, t.Log).Login("admin", "area11"); Assert.True(login.Ok, login.Error);
        var user = login.Value!; var token = Token(a.S, a.Session, a.Product, user); var before = State(t);
        Refused(a.S.AddFound(user, a.Session, a.Product)); Assert.Equal(before, State(t));
        Assert.True(a.S.AddFoundChecked(user, a.Session, a.Product, token).Ok);
    }
    [Fact]
    public void RevokedGrantIsFailedReadAndRefusedWriter()
    {
        using var t = new TestDatabase(); var a = Seed(t); var staff = TestData.Cashier(t);
        Assert.True(TestData.Permissions(t).Set(TestData.Owner, staff.Id, Modules.StockTake, true).Ok);
        var token = Token(a.S, a.Session, a.Product, staff);
        Assert.True(TestData.Permissions(t).Set(TestData.Owner, staff.Id, Modules.StockTake, false).Ok);
        var before = State(t); Assert.False(a.S.LoadFound(staff, a.Session).Ok);
        Refused(a.S.AddFoundChecked(staff, a.Session, a.Product, token)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void StockGuardAfterAddStillRefusesEntireApplyWithoutRebase()
    {
        using var t = new TestDatabase(); var a = Seed(t);
        var added = a.S.AddFoundChecked(TestData.Owner, a.Session, a.Product, Token(a.S, a.Session, a.Product)); Assert.True(added.Ok);
        var id = added.StockTakeSessionEdit!.SavedLineId!.Value;
        var edit = a.S.LoadCountEdit(TestData.Owner, id).Value!;
        Assert.True(a.S.CountChecked(TestData.Owner, id, 12, "unit", null, edit.EditVersion).Ok);
        Sql(t, "INSERT INTO batches(product_id,batch_no,qty_base) VALUES(@id,'SYN-LATE',10);", new { id = a.Product });
        var review = a.S.LoadSessionEdit(TestData.Owner, a.Session).Value!; var before = State(t);
        Refused(a.S.ApplyChecked(TestData.Owner, a.Session, null, review.ApplyVersion)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void MultipleOpenSessionsMayStillHoldUnappliedFoundRows()
    {
        using var t = new TestDatabase(); var a = Seed(t); var second = a.S.OpenChecked(TestData.Owner).Value!.Id;
        Assert.True(a.S.AddFoundChecked(TestData.Owner, a.Session, a.Product, Token(a.S, a.Session, a.Product)).Ok);
        Assert.True(a.S.AddFoundChecked(TestData.Owner, second, a.Product, Token(a.S, second, a.Product)).Ok);
        Assert.NotEqual(a.Session, second);
    }
    [Fact]
    public void StockInsertDeleteAbaAfterSearchStillRejectsOldToken()
    {
        using var t = new TestDatabase(); var a = Seed(t); var token = Token(a.S, a.Session, a.Product);
        Sql(t, "INSERT INTO batches(product_id,batch_no,qty_base) VALUES(@id,'SYN-ABA',0);", new { id = a.Product });
        Sql(t, "DELETE FROM batches WHERE product_id=@id;", new { id = a.Product });
        var before = State(t); Refused(a.S.AddFoundChecked(TestData.Owner, a.Session, a.Product, token)); Assert.Equal(before, State(t));
        Assert.True(a.S.AddFoundChecked(TestData.Owner, a.Session, a.Product, Token(a.S, a.Session, a.Product)).Ok);
    }
    [Fact]
    public void StatementFailureRollsBackAndSameTokenCanRetry()
    {
        using var t = new TestDatabase(); var a = Seed(t); var token = Token(a.S, a.Session, a.Product);
        Sql(t, "CREATE TRIGGER synthetic_found_fault AFTER INSERT ON stock_take_items BEGIN SELECT RAISE(ABORT,'synthetic'); END;");
        var before = State(t); Refused(a.S.AddFoundChecked(TestData.Owner, a.Session, a.Product, token)); Assert.Equal(before, State(t));
        Sql(t, "DROP TRIGGER synthetic_found_fault;"); Assert.True(a.S.AddFoundChecked(TestData.Owner, a.Session, a.Product, token).Ok);
    }
    [Fact]
    public void DeferredCommitFailureRemainsUnknownNotSafeReplay()
    {
        using var t = new TestDatabase(); var a = Seed(t); var token = Token(a.S, a.Session, a.Product);
        Sql(t, "CREATE TABLE synthetic_found_deferred(id INTEGER REFERENCES products(id) DEFERRABLE INITIALLY DEFERRED);");
        Sql(t, "CREATE TRIGGER synthetic_found_commit AFTER INSERT ON stock_take_items BEGIN INSERT INTO synthetic_found_deferred(id) VALUES(-999); END;");
        var before = State(t); var result = a.S.AddFoundChecked(TestData.Owner, a.Session, a.Product, token);
        Assert.False(result.Ok); Assert.False(result.NoCommitConfirmed); Assert.Equal(before, State(t));
    }
}
