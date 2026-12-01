using System.Text.Json;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>Public Apply paths over synthetic pre-fix saved rows. Additive; execution UNRUN here.</summary>
public sealed class StockTakeFoundApplyPreflightTests
{
    private static StockTakeService Takes(TestDatabase t) => new(t.Database, t.Audit,
        new NumberingService(t.Settings), t.Settings, TestData.Permissions(t), t.Log);
    private static void Sql(TestDatabase t, string sql, object? args = null) =>
        t.Database.Tx(c => { t.Database.Execute(c, sql, args); });
    // Fixture only: reproduce the old persisted canonical row values through PUBLIC SQL/reader APIs.
    // No internal Core types/helpers; not a production repair/rebaseline path or a mock Apply.
    private static string HistoricalRows(TestDatabase t, string sql, int id) => t.Database.Read(c =>
    {
        using var command = c.CreateCommand(); command.CommandText = sql; command.Parameters.AddWithValue("@id", id);
        using var reader = command.ExecuteReader(); var rows = new List<object?[]>();
        while (reader.Read())
        {
            var row = new object?[reader.FieldCount];
            for (var i = 0; i < row.Length; i++) row[i] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            rows.Add(row);
        }
        return JsonSerializer.Serialize(rows);
    });
    private static string HistoricalBaseline(TestDatabase t, int product) => HistoricalRows(t,
        "SELECT product_id,revision FROM stock_take_product_revisions WHERE product_id=@id;", product)
        + "|" + HistoricalRows(t, @"
SELECT b.id,b.product_id,b.qty_base,b.active,r.revision
FROM batches b JOIN stock_take_stock_revisions r ON r.batch_id=b.id
WHERE b.product_id=@id ORDER BY b.id;", product);
    private static int InsertHistoricalRow(TestDatabase t, int session, int product)
    {
        var guard = HistoricalBaseline(t, product);
        Sql(t, @"
INSERT INTO stock_take_items(stock_take_id,product_id,batch_id,system_qty_base,system_cost_paisa,stock_guard)
VALUES(@session,@product,NULL,0,20000,@guard);", new { session, product, guard });
        Sql(t, "UPDATE stock_takes SET items_count=(SELECT COUNT(*) FROM stock_take_items WHERE stock_take_id=@session) WHERE id=@session;", new { session });
        return t.Database.Read(c => t.Database.QuerySingle<int>(c,
            "SELECT id FROM stock_take_items WHERE stock_take_id=@session AND product_id=@product AND batch_id IS NULL;", new { session, product }));
    }
    private static (StockTakeService S, int Session, int Normal, int Found, int Line) Seed(TestDatabase t,
        double? batchQty = 10, bool active = true, double? count = 12)
    {
        var normal = TestData.AddProduct(t, batchQty: 100); var s = Takes(t);
        var opened = s.OpenChecked(TestData.Owner); Assert.True(opened.Ok, opened.Error); var session = opened.Value!.Id;
        var ordinary = Assert.Single(opened.StockTakeSessionEdit!.Lines);
        Assert.True(s.Count(TestData.Owner, ordinary.Id, 90, "unit", "Synthetic ordinary count").Ok);
        var found = TestData.AddProduct(t, batchQty: batchQty ?? 0, name: "Synthetic historical Found");
        if (batchQty is null) Sql(t, "DELETE FROM batches WHERE product_id=@id;", new { id = found });
        else Sql(t, "UPDATE batches SET active=@active WHERE product_id=@id;", new { active, id = found });
        var line = InsertHistoricalRow(t, session, found);
        if (count.HasValue) Assert.True(s.Count(TestData.Owner, line, count.Value, "unit", "Synthetic old count").Ok);
        return (s, session, normal, found, line);
    }
    private static StockTakeSessionEditForm Review(StockTakeService s, int session, User? user = null)
    {
        var result = s.LoadSessionEdit(user ?? TestData.Owner, session); Assert.True(result.Ok, result.Error); return result.Value!;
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
    private static string? Guard(TestDatabase t, int line) => t.Database.Read(c => t.Database.QuerySingle<string>(c,
        "SELECT stock_guard FROM stock_take_items WHERE id=@id;", new { id = line }));
    private static void Conflict(ServiceResult result)
    {
        Assert.False(result.Ok); Assert.True(result.NoCommitConfirmed); Assert.Null(result.StockTakeApply);
        Assert.Contains("counted Found row", result.Error!); Assert.Contains("Nothing was applied", result.Error!); Assert.Contains("NEW session", result.Error!);
    }

    [Theory]
    [InlineData(10d, true)]
    [InlineData(0d, true)]
    [InlineData(-5d, true)]
    [InlineData(10d, false)]
    [InlineData(0d, false)]
    [InlineData(-5d, false)]
    public void EveryExistingBatchRefusesBothCheckedAndUnversionedApplyWithoutAnyWrites(double qty, bool active)
    {
        using var t = new TestDatabase(); var a = Seed(t, qty, active); var form = Review(a.S, a.Session); var before = State(t);
        Conflict(a.S.ApplyChecked(TestData.Owner, a.Session, "new note", form.ApplyVersion)); Assert.Equal(before, State(t));
        Conflict(a.S.Apply(TestData.Owner, a.Session, "new note")); Assert.Equal(before, State(t)); Assert.Equal(100d, Stock(t, a.Normal));
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CountedZeroIsValidatedBeforeThePositiveGintiBranch(bool active)
    {
        using var t = new TestDatabase(); var a = Seed(t, 0, active, 0); var form = Review(a.S, a.Session); var before = State(t);
        Conflict(a.S.ApplyChecked(TestData.Owner, a.Session, null, form.ApplyVersion)); Assert.Equal(before, State(t));
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AuthenticatedOwnerWithFreshReviewCannotBlessOldIneligibleFound(bool zero)
    {
        using var t = new TestDatabase(); var a = Seed(t, zero ? 0 : 10); t.Database.Sessions.Enable();
        var login = new AuthService(t.Database, t.Audit, t.Settings, t.Log).Login("admin", "area11"); Assert.True(login.Ok, login.Error);
        var user = login.Value!; var form = Review(a.S, a.Session, user); var before = State(t);
        Conflict(a.S.ApplyChecked(user, a.Session, null, form.ApplyVersion)); Assert.Equal(before, State(t));
        var noVersion = a.S.Apply(user, a.Session); Assert.False(noVersion.Ok); Assert.True(noVersion.NoCommitConfirmed); Assert.Equal(before, State(t));
    }
    [Fact]
    public void ClearRecountAndFreshReviewNeverRewriteHistoricalStockGuard()
    {
        using var t = new TestDatabase(); var a = Seed(t); var guard = Guard(t, a.Line);
        Assert.True(a.S.ClearCount(TestData.Owner, a.Line).Ok); Assert.True(a.S.Count(TestData.Owner, a.Line, 12, "unit", "recount").Ok);
        var form = Review(a.S, a.Session); Assert.Equal(guard, Guard(t, a.Line)); var before = State(t);
        Conflict(a.S.ApplyChecked(TestData.Owner, a.Session, null, form.ApplyVersion)); Assert.Equal(before, State(t)); Assert.Equal(guard, Guard(t, a.Line));
    }
    [Fact]
    public void LaterInvalidFoundPreflightRunsBeforeFirstOrdinaryBatchWrite()
    {
        using var t = new TestDatabase(); var a = Seed(t); var before = State(t);
        Sql(t, "CREATE TRIGGER synthetic_first_write BEFORE UPDATE OF qty_base ON batches BEGIN SELECT RAISE(ABORT,'first write must not run'); END;");
        Conflict(a.S.ApplyChecked(TestData.Owner, a.Session, null, Review(a.S, a.Session).ApplyVersion)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void OldOrdinaryPlusFoundDuplicateCannotAddAnotherHundred()
    {
        using var t = new TestDatabase(); var a = Seed(t, null, count: null);
        Sql(t, "UPDATE stock_take_items SET product_id=@product,stock_guard=@guard WHERE id=@id;",
            new { product = a.Normal, guard = HistoricalBaseline(t, a.Normal), id = a.Line });
        Assert.True(a.S.Count(TestData.Owner, a.Line, 100, "unit", null).Ok); var before = State(t);
        Conflict(a.S.ApplyChecked(TestData.Owner, a.Session, null, Review(a.S, a.Session).ApplyVersion)); Assert.Equal(before, State(t));
    }
    [Theory]
    [InlineData(12d, 1)]
    [InlineData(0d, 0)]
    public void ValidHistoricalNoBatchStillAppliesPositiveOrZeroAndReturnsExactReceipt(double count, int newBatches)
    {
        using var t = new TestDatabase(); var a = Seed(t, null, count: count); var guard = Guard(t, a.Line);
        var result = a.S.ApplyChecked(TestData.Owner, a.Session, "applied note", Review(a.S, a.Session).ApplyVersion);
        Assert.True(result.Ok, result.Error); Assert.Equal(newBatches, result.Value!.NewBatches); Assert.Equal(count, Stock(t, a.Found)); Assert.Equal(90d, Stock(t, a.Normal));
        var receipt = result.StockTakeApply!; Assert.True(receipt.Session.IsApplied); Assert.Equal(a.Session, receipt.SessionId);
        Assert.Equal("applied note", receipt.Session.Note); Assert.Contains(a.Line, receipt.CountedLineIds);
        Assert.Null(receipt.Sheet.Lines.Single(r => r.Id == a.Line).BatchId); Assert.Equal(guard, Guard(t, a.Line));
    }
    [Fact]
    public void UncountedIneligibleFoundIsSkippedWithoutInventingGlobalLockOrZero()
    {
        using var t = new TestDatabase(); var a = Seed(t, count: null); var result = a.S.ApplyChecked(TestData.Owner, a.Session, null, Review(a.S, a.Session).ApplyVersion);
        Assert.True(result.Ok, result.Error); Assert.Equal(0, result.Value!.NewBatches); Assert.Equal(10d, Stock(t, a.Found)); Assert.Equal(90d, Stock(t, a.Normal));
        Assert.DoesNotContain(a.Line, result.StockTakeApply!.CountedLineIds); Assert.Contains(result.Warnings, w => w.Contains("never counted"));
        Assert.Null(result.StockTakeApply.Sheet.Lines.Single(r => r.Id == a.Line).CountedQtyBase);
    }
    [Fact]
    public void NewPublicAddCountApplyPathIsNotRejectedForBeingOnItsOwnSheet()
    {
        using var t = new TestDatabase(); TestData.AddProduct(t); var s = Takes(t); var session = s.OpenChecked(TestData.Owner).Value!.Id;
        var p = TestData.AddProduct(t, name: "Synthetic valid new Found", batchQty: 0); Sql(t, "DELETE FROM batches WHERE product_id=@id;", new { id = p });
        var product = Assert.Single(s.LoadFound(TestData.Owner, session).Value!); var added = s.AddFoundChecked(TestData.Owner, session, p, product.EditVersion); Assert.True(added.Ok, added.Error);
        var line = added.StockTakeSessionEdit!.SavedLineId!.Value; var edit = s.LoadCountEdit(TestData.Owner, line).Value!;
        Assert.True(s.CountChecked(TestData.Owner, line, 3, "unit", null, edit.EditVersion).Ok);
        var applied = s.ApplyChecked(TestData.Owner, session, null, Review(s, session).ApplyVersion); Assert.True(applied.Ok, applied.Error); Assert.Equal(3d, Stock(t, p));
    }
    [Fact]
    public void AppliedFoundHistoryWithItsOwnGintiIsNotRevalidatedOrBackfilled()
    {
        using var t = new TestDatabase(); var a = Seed(t, null); var result = a.S.ApplyChecked(TestData.Owner, a.Session, null, Review(a.S, a.Session).ApplyVersion); Assert.True(result.Ok);
        var before = State(t); var history = Review(a.S, a.Session); Assert.True(history.Session.IsApplied); Assert.Null(history.ApplyVersion);
        Assert.Null(history.Lines.Single(r => r.Id == a.Line).BatchId);
        var again = a.S.Apply(TestData.Owner, a.Session); Assert.False(again.Ok); Assert.Contains("only once", again.Error!); Assert.Equal(before, State(t));
    }
    [Fact]
    public void TwoDifferentValidFoundProductsDoNotConflictAfterFirstGintiInsert()
    {
        using var t = new TestDatabase(); var a = Seed(t, null);
        var other = TestData.AddProduct(t, name: "Synthetic other Found", batchQty: 0); Sql(t, "DELETE FROM batches WHERE product_id=@id;", new { id = other });
        var add = a.S.AddFoundChecked(TestData.Owner, a.Session, other, Assert.Single(a.S.LoadFound(TestData.Owner, a.Session).Value!).EditVersion); Assert.True(add.Ok);
        Assert.True(a.S.Count(TestData.Owner, add.StockTakeSessionEdit!.SavedLineId!.Value, 4, "unit", null).Ok);
        var result = a.S.ApplyChecked(TestData.Owner, a.Session, null, Review(a.S, a.Session).ApplyVersion); Assert.True(result.Ok, result.Error);
        Assert.Equal(2, result.Value!.NewBatches); Assert.Equal(12d, Stock(t, a.Found)); Assert.Equal(4d, Stock(t, other));
    }
    [Fact]
    public void CostOnlyChangeKeepsFrozenVarianceAndExistingGintiCostLookup()
    {
        using var t = new TestDatabase(); var a = Seed(t, null); Sql(t, "UPDATE products SET cost_paisa=30000 WHERE id=@id;", new { id = a.Found });
        var result = a.S.ApplyChecked(TestData.Owner, a.Session, null, Review(a.S, a.Session).ApplyVersion); Assert.True(result.Ok, result.Error); Assert.Equal(240000L, result.Value!.ExtraPaisa);
        Assert.Equal(30000L, t.Database.Read(c => t.Database.QuerySingle<long>(c, "SELECT cost_paisa FROM batches WHERE product_id=@id;", new { id = a.Found })));
    }
    [Theory]
    [InlineData(null)]
    [InlineData("invalid baseline")]
    public void MissingOrMalformedStockBaselineIsStillRefusedByOriginalD120(string? guard)
    {
        using var t = new TestDatabase(); var a = Seed(t, null); Sql(t, "UPDATE stock_take_items SET stock_guard=@guard WHERE id=@id;", new { guard, id = a.Line });
        var before = State(t); var result = a.S.ApplyChecked(TestData.Owner, a.Session, null, Review(a.S, a.Session).ApplyVersion);
        Assert.False(result.Ok); Assert.True(result.NoCommitConfirmed); Assert.DoesNotContain("counted Found row", result.Error!); Assert.Equal(before, State(t));
    }
    [Fact]
    public void ReceiptAfterValidAddStillHitsD120BeforeNewEligibilityMessage()
    {
        using var t = new TestDatabase(); var a = Seed(t, null); Sql(t, "INSERT INTO batches(product_id,batch_no,qty_base) VALUES(@id,'SYN-LATE',10);", new { id = a.Found });
        var before = State(t); var result = a.S.ApplyChecked(TestData.Owner, a.Session, null, Review(a.S, a.Session).ApplyVersion);
        Assert.False(result.Ok); Assert.True(result.NoCommitConfirmed); Assert.Contains("NEW session", result.Error!); Assert.DoesNotContain("counted Found row", result.Error!); Assert.Equal(before, State(t));
    }
    [Theory]
    [InlineData("BEFORE")]
    [InlineData("AFTER")]
    public void ValidFoundStatementFaultRollsBackThenSameReviewCanRetry(string timing)
    {
        using var t = new TestDatabase(); var a = Seed(t, null); var form = Review(a.S, a.Session);
        Sql(t, timing == "BEFORE"
            ? "CREATE TRIGGER synthetic_found_apply_fault BEFORE INSERT ON batches BEGIN SELECT RAISE(ABORT,'synthetic'); END;"
            : "CREATE TRIGGER synthetic_found_apply_fault AFTER INSERT ON batches BEGIN SELECT RAISE(ABORT,'synthetic'); END;");
        var before = State(t); var failed = a.S.ApplyChecked(TestData.Owner, a.Session, null, form.ApplyVersion); Assert.False(failed.Ok); Assert.True(failed.NoCommitConfirmed); Assert.Equal(before, State(t));
        Sql(t, "DROP TRIGGER synthetic_found_apply_fault;"); Assert.True(a.S.ApplyChecked(TestData.Owner, a.Session, null, form.ApplyVersion).Ok);
    }
    [Fact]
    public void ValidFoundDeferredCommitFailureRemainsUnknownNotSafeReplay()
    {
        using var t = new TestDatabase(); var a = Seed(t, null); var form = Review(a.S, a.Session);
        Sql(t, "CREATE TABLE synthetic_found_apply_deferred(id INTEGER REFERENCES products(id) DEFERRABLE INITIALLY DEFERRED);");
        Sql(t, "CREATE TRIGGER synthetic_found_apply_commit AFTER INSERT ON batches BEGIN INSERT INTO synthetic_found_apply_deferred(id) VALUES(-999); END;");
        var before = State(t); var failed = a.S.ApplyChecked(TestData.Owner, a.Session, null, form.ApplyVersion); Assert.False(failed.Ok); Assert.False(failed.NoCommitConfirmed); Assert.Equal(before, State(t));
    }
    [Fact]
    public void HiddenCostNeverBypassesEligibilityAndDoesNotAppearInRefusal()
    {
        using var t = new TestDatabase(); var a = Seed(t); Assert.True(t.Settings.Set(MasterFoundationSettings.ProfitShowMargins, false, TestData.Owner).Ok);
        var form = Review(a.S, a.Session); Assert.False(form.Session.CostKnown); var before = State(t);
        var result = a.S.ApplyChecked(TestData.Owner, a.Session, null, form.ApplyVersion); Conflict(result); Assert.DoesNotContain("20000", result.Error!); Assert.Equal(before, State(t));
    }
    [Fact]
    public void UnprovedEnabledActorIsRejectedBeforeBusinessConflict()
    {
        using var t = new TestDatabase(); var a = Seed(t); t.Database.Sessions.Enable(); var before = State(t);
        var result = a.S.Apply(TestData.Owner, a.Session); Assert.False(result.Ok); Assert.True(result.NoCommitConfirmed); Assert.DoesNotContain("counted Found row", result.Error!); Assert.Equal(before, State(t));
    }
}
