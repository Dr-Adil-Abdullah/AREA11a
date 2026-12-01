using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>D-120/A through public services, additive to the original StockTakeTests. UNRUN here.</summary>
public sealed class StockTakeStockGuardTests
{
    private static StockTakeService Takes(TestDatabase t) => new(t.Database, t.Audit,
        new NumberingService(t.Settings), t.Settings, new PermissionService(t.Database, t.Log, t.Audit), t.Log);
    private static void Sql(TestDatabase t, string sql, object? args = null) =>
        t.Database.Tx(c => { t.Database.Execute(c, sql, args); });
    private static string State(TestDatabase t) => t.Database.Read(c => string.Join("|", new[] {
        t.Database.QuerySingle<string>(c, "SELECT group_concat(id || ':' || qty_base, '|') FROM batches;"),
        t.Database.QuerySingle<string>(c, "SELECT group_concat(id || ':' || status, '|') FROM stock_takes;"),
        Convert.ToString(t.Database.Scalar(c, "SELECT COUNT(*) FROM stock_movements;")),
        Convert.ToString(t.Database.Scalar(c, "SELECT COUNT(*) FROM audit_logs;")),
        t.Database.QuerySingle<string>(c, "SELECT group_concat(batch_id || ':' || revision, '|') FROM stock_take_stock_revisions;"),
        t.Database.QuerySingle<string>(c, "SELECT group_concat(product_id || ':' || revision, '|') FROM stock_take_product_revisions;") }));
    private static void Refused(Area11.Core.Utils.ServiceResult result)
    {
        Assert.False(result.Ok); Assert.True(result.NoCommitConfirmed);
        Assert.Contains("NEW session", result.Error!); Assert.Contains("Nothing was applied", result.Error!);
    }
    private static (int Session, int Line, int Batch) OpenCount(TestDatabase t, StockTakeService s, int product, double count = 90)
    {
        var opened = s.Open(TestData.Owner); Assert.True(opened.Ok, opened.Error);
        var line = s.Sheet(TestData.Owner, opened.Value!.Id).First(l => l.ProductId == product);
        Assert.True(s.Count(TestData.Owner, line.Id, count, "unit", "physical count").Ok);
        return (opened.Value.Id, line.Id, line.BatchId!.Value);
    }

    [Fact]
    public void UnchangedStockAppliesWithOriginalFrozenQuantityAndValueRules()
    {
        using var t = new TestDatabase(); var p = TestData.AddProduct(t, batchQty: 100); var s = Takes(t); var a = OpenCount(t, s, p);
        var result = s.Apply(TestData.Owner, a.Session); Assert.True(result.Ok, result.Error);
        Assert.Equal(200000L, result.Value!.ShortPaisa); Assert.Equal(1, result.Value.DiffCount);
        Assert.Equal(90d, t.Database.Read(c => t.Database.QuerySingle<double>(c, "SELECT qty_base FROM batches WHERE id=@id;", new { id = a.Batch })));
        Assert.False(s.Apply(TestData.Owner, a.Session).Ok);
    }

    [Theory]
    [InlineData(95d)]
    [InlineData(105d)]
    [InlineData(99.99999d)]
    public void ChangedCountedBatchRefusesWholeApplyWithoutAnyPosting(double current)
    {
        using var t = new TestDatabase(); var p = TestData.AddProduct(t, batchQty: 100); var s = Takes(t); var a = OpenCount(t, s, p);
        Sql(t, "UPDATE batches SET qty_base=@current WHERE id=@id;", new { current, id = a.Batch }); var before = State(t);
        var result = s.Apply(TestData.Owner, a.Session); Refused(result); Assert.Equal(before, State(t));
        Assert.Equal(90d, s.Sheet(TestData.Owner, a.Session).Single().CountedQtyBase);
        Assert.True(s.Current(TestData.Owner)!.IsOpen);
    }

    [Fact]
    public void QuantityReturningToOriginalStillRefusesBecauseRevisionChanged()
    {
        using var t = new TestDatabase(); var p = TestData.AddProduct(t, batchQty: 100); var s = Takes(t); var a = OpenCount(t, s, p);
        Sql(t, "UPDATE batches SET qty_base=95 WHERE id=@id;", new { id = a.Batch });
        Sql(t, "UPDATE batches SET qty_base=100 WHERE id=@id;", new { id = a.Batch });
        var before = State(t); Refused(s.Apply(TestData.Owner, a.Session)); Assert.Equal(before, State(t));
    }

    [Fact]
    public void ActualSaleAfterCountingIsNotUndoneByApply()
    {
        using var t = new TestDatabase(); var p = TestData.AddProduct(t, batchQty: 100); var s = Takes(t); var a = OpenCount(t, s, p);
        var sold = TestData.Sales(t).Create(TestData.Cart(p, qty: 5), TestData.Owner); Assert.True(sold.Ok, sold.Error);
        var before = State(t); Refused(s.Apply(TestData.Owner, a.Session)); Assert.Equal(before, State(t));
    }

    [Fact]
    public void DeactivateAndReactivateIsNotAnUnchangedBatch()
    {
        using var t = new TestDatabase(); var p = TestData.AddProduct(t, batchQty: 100); var s = Takes(t); var a = OpenCount(t, s, p);
        Sql(t, "UPDATE batches SET active=0 WHERE id=@id;", new { id = a.Batch });
        Sql(t, "UPDATE batches SET active=1 WHERE id=@id;", new { id = a.Batch });
        Refused(s.Apply(TestData.Owner, a.Session));
    }

    [Fact]
    public void MovingBatchToAnotherProductAndBackStillRefuses()
    {
        using var t = new TestDatabase(); var p = TestData.AddProduct(t, batchQty: 100); var other = TestData.AddProduct(t, name: "Other", batchQty: 10);
        var s = Takes(t); var a = OpenCount(t, s, p);
        Sql(t, "UPDATE batches SET product_id=@other WHERE id=@id;", new { other, id = a.Batch });
        Sql(t, "UPDATE batches SET product_id=@p WHERE id=@id;", new { p, id = a.Batch });
        Refused(s.Apply(TestData.Owner, a.Session));
    }

    [Fact]
    public void PriceAndCostEditsDoNotInvalidateFrozenValuation()
    {
        using var t = new TestDatabase(); var p = TestData.AddProduct(t, batchQty: 100); var s = Takes(t); var a = OpenCount(t, s, p);
        Sql(t, "UPDATE products SET cost_paisa=30000 WHERE id=@p;", new { p });
        Sql(t, "UPDATE batches SET cost_paisa=30000,retail_paisa=40000 WHERE id=@id;", new { id = a.Batch });
        var result = s.Apply(TestData.Owner, a.Session); Assert.True(result.Ok, result.Error); Assert.Equal(200000L, result.Value!.ShortPaisa);
    }

    [Fact]
    public void NoOpQuantityUpdateDoesNotInventAStockChange()
    {
        using var t = new TestDatabase(); var p = TestData.AddProduct(t, batchQty: 100); var s = Takes(t); var a = OpenCount(t, s, p);
        Sql(t, "UPDATE batches SET qty_base=qty_base,active=active WHERE id=@id;", new { id = a.Batch });
        Assert.True(s.Apply(TestData.Owner, a.Session).Ok);
    }

    [Fact]
    public void ChangesToAnUncountedProductDoNotPreventApplyingUnchangedCountedStock()
    {
        using var t = new TestDatabase(); var p = TestData.AddProduct(t, batchQty: 100); var other = TestData.AddProduct(t, name: "Uncounted", batchQty: 20);
        var s = Takes(t); var a = OpenCount(t, s, p); Sql(t, "UPDATE batches SET qty_base=19 WHERE product_id=@other;", new { other });
        var result = s.Apply(TestData.Owner, a.Session); Assert.True(result.Ok, result.Error); Assert.Contains("never counted", string.Join(" ", result.Value!.Warnings));
    }

    [Fact]
    public void ChangedSecondCountedLineCannotPartiallyApplyFirstLine()
    {
        using var t = new TestDatabase(); var p = TestData.AddProduct(t, name: "First", batchQty: 100); var other = TestData.AddProduct(t, name: "Second", batchQty: 20);
        var s = Takes(t); var a = OpenCount(t, s, p); var second = s.Sheet(TestData.Owner, a.Session).Single(l => l.ProductId == other);
        Assert.True(s.Count(TestData.Owner, second.Id, 15, "unit", null).Ok);
        Sql(t, "UPDATE batches SET qty_base=19 WHERE product_id=@other;", new { other }); var before = State(t);
        Refused(s.Apply(TestData.Owner, a.Session)); Assert.Equal(before, State(t));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("invalid baseline")]
    public void MissingLegacyOrMalformedBaselineIsNeverBlessedAtApply(string? guard)
    {
        using var t = new TestDatabase(); var p = TestData.AddProduct(t, batchQty: 100); var s = Takes(t); var a = OpenCount(t, s, p);
        Sql(t, "UPDATE stock_take_items SET stock_guard=@guard WHERE id=@id;", new { guard, id = a.Line }); var before = State(t);
        Refused(s.Apply(TestData.Owner, a.Session)); Assert.Equal(before, State(t));
    }

    [Fact]
    public void CountAgainAndReadRefreshCannotRepairTheOldStockBaseline()
    {
        using var t = new TestDatabase(); var p = TestData.AddProduct(t, batchQty: 100); var s = Takes(t); var a = OpenCount(t, s, p);
        Sql(t, "UPDATE batches SET qty_base=95 WHERE id=@id;", new { id = a.Batch });
        Assert.True(s.Count(TestData.Owner, a.Line, 89, "unit", "new typed count").Ok);
        _ = s.Current(TestData.Owner); _ = s.History(TestData.Owner); _ = s.Sheet(TestData.Owner, a.Session);
        Refused(s.Apply(TestData.Owner, a.Session));
    }

    [Fact]
    public void ClearThenCountDoesNotRebaseStockEither()
    {
        using var t = new TestDatabase(); var p = TestData.AddProduct(t, batchQty: 100); var s = Takes(t); var a = OpenCount(t, s, p);
        Sql(t, "UPDATE batches SET qty_base=95 WHERE id=@id;", new { id = a.Batch });
        Assert.True(s.ClearCount(TestData.Owner, a.Line).Ok); Assert.True(s.Count(TestData.Owner, a.Line, 89, "unit", null).Ok);
        Refused(s.Apply(TestData.Owner, a.Session));
    }

    [Fact]
    public void ExplicitCancelNewSessionAndRecountIsTheRecoveryPath()
    {
        using var t = new TestDatabase(); var p = TestData.AddProduct(t, batchQty: 100); var s = Takes(t); var a = OpenCount(t, s, p);
        Sql(t, "UPDATE batches SET qty_base=95 WHERE id=@id;", new { id = a.Batch }); Refused(s.Apply(TestData.Owner, a.Session));
        Assert.True(s.Cancel(TestData.Owner, a.Session, "Stock changed; recount").Ok); var b = OpenCount(t, s, p);
        Assert.NotEqual(a.Session, b.Session); Assert.True(s.Apply(TestData.Owner, b.Session).Ok);
        Assert.Equal(90d, s.Sheet(TestData.Owner, a.Session).Single().CountedQtyBase);
    }

    [Fact]
    public void MissingRevisionEvidenceRefusesInsteadOfDefaultingToZero()
    {
        using var t = new TestDatabase(); var p = TestData.AddProduct(t, batchQty: 100); var s = Takes(t); var a = OpenCount(t, s, p);
        Sql(t, "DELETE FROM stock_take_stock_revisions WHERE batch_id=@id;", new { id = a.Batch }); Refused(s.Apply(TestData.Owner, a.Session));
    }

    private static (int Session, int Found, int Line) FoundCount(TestDatabase t, StockTakeService s, double count = 3)
    {
        TestData.AddProduct(t, name: "Existing", batchQty: 10);
        var found = TestData.AddProduct(t, name: "Found", batchQty: 0);
        // AddProduct creates a batch; a found-only fixture needs a product with none.
        Sql(t, "DELETE FROM batches WHERE product_id=@found;", new { found });
        var session = s.Open(TestData.Owner).Value!.Id; Assert.True(s.AddFound(TestData.Owner, session, found).Ok);
        var line = s.Sheet(TestData.Owner, session).Single(l => l.ProductId == found);
        Assert.True(s.Count(TestData.Owner, line.Id, count, "unit", null).Ok); return (session, found, line.Id);
    }

    [Fact]
    public void UnchangedFoundProductStillCreatesGintiBatch()
    {
        using var t = new TestDatabase(); var s = Takes(t); var a = FoundCount(t, s);
        var result = s.Apply(TestData.Owner, a.Session); Assert.True(result.Ok, result.Error); Assert.Equal(1, result.Value!.NewBatches);
    }

    [Fact]
    public void ReceiptAfterFoundRowWasAddedRefusesApply()
    {
        using var t = new TestDatabase(); var s = Takes(t); var a = FoundCount(t, s);
        Sql(t, "INSERT INTO batches(product_id,batch_no,qty_base) VALUES(@p,'LATER',5);", new { p = a.Found }); var before = State(t);
        Refused(s.Apply(TestData.Owner, a.Session)); Assert.Equal(before, State(t));
    }

    [Fact]
    public void FoundInsertDeleteReturningToNoBatchesIsStillChanged()
    {
        using var t = new TestDatabase(); var s = Takes(t); var a = FoundCount(t, s);
        Sql(t, "INSERT INTO batches(product_id,batch_no,qty_base) VALUES(@p,'TRANSIENT',5);", new { p = a.Found });
        Sql(t, "DELETE FROM batches WHERE product_id=@p;", new { p = a.Found });
        Refused(s.Apply(TestData.Owner, a.Session));
    }

    [Fact]
    public void FoundProductCostOnlyChangeKeepsOriginalVarianceCost()
    {
        using var t = new TestDatabase(); var s = Takes(t); var a = FoundCount(t, s);
        Sql(t, "UPDATE products SET cost_paisa=30000 WHERE id=@p;", new { p = a.Found }); Assert.True(s.Apply(TestData.Owner, a.Session).Ok);
    }

    [Fact]
    public void MissingFoundProductRevisionFailsClosed()
    {
        using var t = new TestDatabase(); var s = Takes(t); var a = FoundCount(t, s);
        Sql(t, "DELETE FROM stock_take_product_revisions WHERE product_id=@p;", new { p = a.Found }); Refused(s.Apply(TestData.Owner, a.Session));
    }

    [Fact]
    public void RolledBackStockChangeDoesNotInvalidateFrozenEvidence()
    {
        using var t = new TestDatabase(); var p = TestData.AddProduct(t, batchQty: 100); var s = Takes(t); var a = OpenCount(t, s, p);
        Assert.Throws<InvalidOperationException>(() => t.Database.Tx((Action<Microsoft.Data.Sqlite.SqliteConnection>)(c =>
        {
            t.Database.Execute(c, "UPDATE batches SET qty_base=95 WHERE id=@id;", new { id = a.Batch });
            throw new InvalidOperationException("synthetic rollback");
        })));
        Assert.True(s.Apply(TestData.Owner, a.Session).Ok);
    }

    [Fact]
    public void SecondBatchOfSameProductIsIndependentWhenNotCounted()
    {
        using var t = new TestDatabase(); var p = TestData.AddProduct(t, batchQty: 100);
        Sql(t, "INSERT INTO batches(product_id,batch_no,qty_base) VALUES(@p,'UNCOUNTED',20);", new { p });
        var s = Takes(t); var a = OpenCount(t, s, p);
        Sql(t, "UPDATE batches SET qty_base=19 WHERE product_id=@p AND id<>@id;", new { p, id = a.Batch });
        Assert.True(s.Apply(TestData.Owner, a.Session).Ok);
    }

    [Fact]
    public void TwoOpenSessionsCannotBothOverwriteTheSameBatch()
    {
        using var t = new TestDatabase(); var p = TestData.AddProduct(t, batchQty: 100); var s = Takes(t);
        var first = OpenCount(t, s, p); var second = OpenCount(t, s, p, 80);
        Assert.True(s.Apply(TestData.Owner, first.Session).Ok); var before = State(t);
        Refused(s.Apply(TestData.Owner, second.Session)); Assert.Equal(before, State(t));
    }

    [Fact]
    public void MovementFailureRollsBackNewStockRevisionWithThePosting()
    {
        using var t = new TestDatabase(); var p = TestData.AddProduct(t, batchQty: 100); var s = Takes(t); var a = OpenCount(t, s, p);
        Sql(t, "CREATE TRIGGER stock_guard_post_fault BEFORE INSERT ON stock_movements BEGIN SELECT RAISE(ABORT,'synthetic fault'); END;");
        var before = State(t); var failed = s.Apply(TestData.Owner, a.Session); Assert.False(failed.Ok); Assert.True(failed.NoCommitConfirmed);
        Assert.Equal(before, State(t)); Sql(t, "DROP TRIGGER stock_guard_post_fault;"); Assert.True(s.Apply(TestData.Owner, a.Session).Ok);
    }

    [Fact]
    public void FoundZeroIsAlsoARecordedCountAndCannotBypassStockChangeRefusal()
    {
        using var t = new TestDatabase(); var s = Takes(t); var a = FoundCount(t, s, 0);
        Sql(t, "INSERT INTO batches(product_id,batch_no,qty_base) VALUES(@p,'LATER',5);", new { p = a.Found });
        Refused(s.Apply(TestData.Owner, a.Session));
    }

    [Fact]
    public void GuardFailureLeavesApplyPostingGuardReadyOnlyBecauseNoCommitIsConfirmed()
    {
        using var t = new TestDatabase(); var p = TestData.AddProduct(t, batchQty: 100); var s = Takes(t); var a = OpenCount(t, s, p);
        Sql(t, "UPDATE batches SET qty_base=95 WHERE id=@id;", new { id = a.Batch }); var guard = new PostingAttemptGuard();
        Assert.True(guard.TryBegin()); var result = s.Apply(TestData.Owner, a.Session); guard.ObserveFailure(result);
        Assert.True(guard.Ready); Refused(result); Refused(s.Apply(TestData.Owner, a.Session));
    }
}
