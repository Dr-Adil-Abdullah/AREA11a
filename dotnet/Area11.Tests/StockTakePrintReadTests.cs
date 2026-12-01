using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>Public document preparation only; no Windows spooler/ViewModel execution. UNRUN here.</summary>
public sealed class StockTakePrintReadTests
{
    private static StockTakeService Takes(TestDatabase t) => new(t.Database, t.Audit,
        new NumberingService(t.Settings), t.Settings, TestData.Permissions(t), t.Log);
    private static void Sql(TestDatabase t, string sql, object? args = null) =>
        t.Database.Tx(c => { t.Database.Execute(c, sql, args); });
    private static (StockTakeService S, int Session, int Product, int Line) Seed(TestDatabase t, double? count = 90)
    {
        var p = TestData.AddProduct(t, name: "Synthetic print product", batchQty: 100); var s = Takes(t);
        var opened = s.OpenChecked(TestData.Owner); Assert.True(opened.Ok, opened.Error);
        var line = Assert.Single(opened.StockTakeSessionEdit!.Lines);
        if (count.HasValue) Assert.True(s.CountChecked(TestData.Owner, line.Id, count.Value, "unit", "keep note", line.CountEdit!.EditVersion).Ok);
        return (s, opened.Value!.Id, p, line.Id);
    }
    private static ReceiptDocument Document(ServiceResult<ReceiptDocument> result)
    {
        Assert.True(result.Ok, result.Error); Assert.NotNull(result.Value); return result.Value!;
    }
    private static void Failed(ServiceResult<ReceiptDocument> result)
    {
        Assert.False(result.Ok); Assert.Null(result.Value); Assert.False(string.IsNullOrWhiteSpace(result.Error));
    }
    private static string State(TestDatabase t) => t.Database.Read(c => string.Join("\n", new[] {
        "stock_takes", "stock_take_items", "batches", "stock_movements", "audit_logs", "settings", "sqlite_sequence", "users", "user_permissions",
        "products", "stock_take_stock_revisions", "stock_take_product_revisions", "stock_take_pack_revisions", "stock_take_unit_revision"
    }.Select(table => {
        var cols = t.Database.Query<string>(c, "SELECT name FROM pragma_table_info(@table);", new { table });
        var projection = string.Join("||':'||", cols.Select(col => "quote(\"" + col + "\")"));
        return table + "=" + string.Join(";", t.Database.Query<string>(c, $"SELECT {projection} FROM {table} ORDER BY 1;"));
    })));

    [Theory]
    [InlineData("stock_takes")]
    [InlineData("stock_take_items")]
    [InlineData("products")]
    [InlineData("users")]
    public void ReadSchemaFaultReturnsFailureNeverAnEmptySuccessfulDocument(string table)
    {
        using var t = new TestDatabase(); var a = Seed(t);
        Sql(t, "ALTER TABLE " + table + " RENAME TO synthetic_print_missing;");
        Failed(a.S.BuildSheetDocument(a.Session, TestData.Owner));
    }
    [Fact]
    public void MissingPinnedSessionDoesNotPrintNewestOrEmptySuccess()
    {
        using var t = new TestDatabase(); var a = Seed(t); var before = State(t);
        Failed(a.S.BuildSheetDocument(999999, TestData.Owner)); Assert.Equal(before, State(t));
        Assert.Contains("Synthetic print product", Document(a.S.BuildSheetDocument(a.Session, TestData.Owner)).PlainText);
    }
    [Fact]
    public void NullActorCannotPrepareDocument()
    {
        using var t = new TestDatabase(); var a = Seed(t); var before = State(t);
        Failed(a.S.BuildSheetDocument(a.Session, null)); Assert.Equal(before, State(t));
    }
    [Theory]
    [InlineData("active=0")]
    [InlineData("role='manager'")]
    public void CurrentStoredAccountRequiredNotStaleOwnerObject(string change)
    {
        using var t = new TestDatabase(); var a = Seed(t); Sql(t, "UPDATE users SET " + change + " WHERE id=1;"); var before = State(t);
        Failed(a.S.BuildSheetDocument(a.Session, TestData.Owner)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void DeniedStockTakeModuleIsFailureNotEmptyPrint()
    {
        using var t = new TestDatabase(); var a = Seed(t); var staff = TestData.Cashier(t);
        Sql(t, "INSERT OR REPLACE INTO user_permissions(user_id,module_key,allowed) VALUES(@id,@module,0);", new { id = staff.Id, module = Modules.StockTake });
        var before = State(t); Failed(a.S.BuildSheetDocument(a.Session, staff)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void EnabledHostRequiresProofAndAcceptsAuthenticatedOwner()
    {
        using var t = new TestDatabase(); var a = Seed(t); t.Database.Sessions.Enable(); Failed(a.S.BuildSheetDocument(a.Session, TestData.Owner));
        var login = new AuthService(t.Database, t.Audit, t.Settings, t.Log).Login("admin", "area11"); Assert.True(login.Ok, login.Error);
        var before = State(t); Document(a.S.BuildSheetDocument(a.Session, login.Value)); Assert.Equal(before, State(t));
    }
    [Theory]
    [InlineData("false")]
    [InlineData("malformed")]
    public void CurrentFinancialSwitchOverridesWarmUiCacheWithoutExposingValue(string raw)
    {
        using var t = new TestDatabase(); var a = Seed(t); Assert.True(t.Settings.CurrentFinancialVisibility());
        Sql(t, "UPDATE settings SET value=@raw WHERE key=@key;", new { raw, key = MasterFoundationSettings.ProfitShowMargins });
        var before = State(t); var doc = Document(a.S.BuildSheetDocument(a.Session, TestData.Owner));
        Assert.Contains("hidden", doc.PlainText); Assert.DoesNotContain(Money.Format(-200000), doc.PlainText); Assert.Equal(before, State(t));
    }
    [Fact]
    public void ExplicitPurchaseCostDenyMasksOwnerDocument()
    {
        using var t = new TestDatabase(); var a = Seed(t);
        Sql(t, "INSERT OR REPLACE INTO user_permissions(user_id,module_key,allowed) VALUES(1,@module,0);", new { module = Modules.PurchaseCost });
        Assert.Contains("hidden", Document(a.S.BuildSheetDocument(a.Session, TestData.Owner)).PlainText);
    }
    [Fact]
    public void ShownValueStillUsesOriginalLineSumAndFormatting()
    {
        using var t = new TestDatabase(); var a = Seed(t);
        var doc = Document(a.S.BuildSheetDocument(a.Session, TestData.Owner)); Assert.Contains(Money.Format(-200000), doc.PlainText);
        Assert.Contains("book 100", doc.PlainText); Assert.Contains("counted 90", doc.PlainText); Assert.Equal(1, doc.Copies);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClosedCancelledOrAppliedSheetRemainsPrintableWithoutReposting(bool applied)
    {
        using var t = new TestDatabase(); var a = Seed(t); var form = a.S.LoadSessionEdit(TestData.Owner, a.Session).Value!;
        var closed = applied ? (ServiceResult)a.S.ApplyChecked(TestData.Owner, a.Session, null, form.ApplyVersion)
            : a.S.CancelChecked(TestData.Owner, a.Session, "synthetic cancellation", form.EditVersion);
        Assert.True(closed.Ok, closed.Error); var before = State(t);
        Assert.Contains("counted 90", Document(a.S.BuildSheetDocument(a.Session, TestData.Owner)).PlainText); Assert.Equal(before, State(t));
    }
    [Fact]
    public void DifferencesIncludeZeroAndUncountedNonzeroBookButExcludeEqualCount()
    {
        using var t = new TestDatabase(); var p = TestData.AddProduct(t, name: "Synthetic equal", batchQty: 100);
        var z = TestData.AddProduct(t, name: "Synthetic counted zero", batchQty: 10);
        TestData.AddProduct(t, name: "Synthetic not counted", batchQty: 5); var s = Takes(t); var opened = s.OpenChecked(TestData.Owner);
        Assert.True(opened.Ok, opened.Error); var id = opened.Value!.Id;
        foreach (var row in opened.StockTakeSessionEdit!.Lines.Where(r => r.ProductId == p || r.ProductId == z))
        {
            var edit = s.LoadCountEdit(TestData.Owner, row.Id).Value!;
            Assert.True(s.CountChecked(TestData.Owner, row.Id, row.ProductId == p ? 100 : 0, "unit", null, edit.EditVersion).Ok);
        }
        var before = State(t); var doc = Document(s.BuildSheetDocument(id, TestData.Owner, true));
        Assert.Contains("differences only", doc.PlainText); Assert.Contains("Synthetic counted zero", doc.PlainText);
        Assert.Contains("Synthetic not counted", doc.PlainText); Assert.DoesNotContain("Synthetic equal", doc.PlainText); Assert.Equal(before, State(t));
    }
    [Fact]
    public void AllEqualDifferencesIsVerifiedEmptyDocumentNotAReadFailure()
    {
        using var t = new TestDatabase(); var a = Seed(t, 100); var before = State(t);
        var doc = Document(a.S.BuildSheetDocument(a.Session, TestData.Owner, true));
        Assert.DoesNotContain("Synthetic print product", doc.PlainText); Assert.Contains("Lines", doc.PlainText); Assert.Equal(before, State(t));
    }
    [Fact]
    public void UncountedAndCountedZeroHaveDifferentPaperLabels()
    {
        using var t = new TestDatabase(); var a = Seed(t, count: null);
        Assert.Contains("counted —", Document(a.S.BuildSheetDocument(a.Session, TestData.Owner)).PlainText);
        var edit = a.S.LoadCountEdit(TestData.Owner, a.Line).Value!; Assert.True(a.S.CountChecked(TestData.Owner, a.Line, 0, "unit", null, edit.EditVersion).Ok);
        Assert.Contains("counted 0", Document(a.S.BuildSheetDocument(a.Session, TestData.Owner)).PlainText);
    }
    [Fact]
    public void RepeatedReadNeverChangesStockCountsGuardsAuditOrSequences()
    {
        using var t = new TestDatabase(); var a = Seed(t); var before = State(t);
        Document(a.S.BuildSheetDocument(a.Session, TestData.Owner)); Document(a.S.BuildSheetDocument(a.Session, TestData.Owner, true)); Assert.Equal(before, State(t));
    }
    [Fact]
    public void PreparedDocumentIsDetachedNotALiveViewOrPreviousScreenReceipt()
    {
        using var t = new TestDatabase(); var a = Seed(t); var old = Document(a.S.BuildSheetDocument(a.Session, TestData.Owner)); var text = old.PlainText;
        var edit = a.S.LoadCountEdit(TestData.Owner, a.Line).Value!; Assert.True(a.S.CountChecked(TestData.Owner, a.Line, 80, "unit", null, edit.EditVersion).Ok);
        var newer = Document(a.S.BuildSheetDocument(a.Session, TestData.Owner)); Assert.Equal(text, old.PlainText); Assert.Contains("counted 80", newer.PlainText); Assert.NotEqual(text, newer.PlainText);
    }
    [Fact]
    public void NestedPreparationBorrowsCallerTransactionRatherThanReadingCommittedOldRows()
    {
        using var t = new TestDatabase(); var a = Seed(t); var before = State(t);
        Assert.Throws<InvalidOperationException>(() => t.Database.Tx((Action<Microsoft.Data.Sqlite.SqliteConnection>)(c =>
        {
            t.Database.Execute(c, "UPDATE products SET name='Synthetic pending name' WHERE id=@id;", new { id = a.Product });
            var doc = Document(a.S.BuildSheetDocument(a.Session, TestData.Owner)); Assert.Contains("Synthetic pending name", doc.PlainText);
            Assert.Equal(1, t.Database.QuerySingle<int>(c, "SELECT 1;"));
            throw new InvalidOperationException("synthetic caller rollback");
        })));
        Assert.Equal(before, State(t));
    }
    [Fact]
    public void NestedPreparationChecksAccountOnSameCallerConnection()
    {
        using var t = new TestDatabase(); var a = Seed(t); var before = State(t);
        Assert.Throws<InvalidOperationException>(() => t.Database.Tx((Action<Microsoft.Data.Sqlite.SqliteConnection>)(c =>
        {
            t.Database.Execute(c, "UPDATE users SET active=0 WHERE id=1;");
            Failed(a.S.BuildSheetDocument(a.Session, TestData.Owner));
            Assert.Equal(1, t.Database.QuerySingle<int>(c, "SELECT 1;"));
            throw new InvalidOperationException("synthetic caller rollback");
        })));
        Assert.Equal(before, State(t));
    }
    [Fact]
    public void NestedReadSnapshotReusesCallerAndLeavesItUsable()
    {
        using var t = new TestDatabase(); var a = Seed(t); var before = State(t);
        t.Database.Snapshot(c => { Document(a.S.BuildSheetDocument(a.Session, TestData.Owner)); return t.Database.QuerySingle<int>(c, "SELECT 1;"); });
        Assert.Equal(before, State(t));
    }
    [Fact]
    public void NestedSchemaFailureDoesNotDisposeCommitOrRepairCallerTransaction()
    {
        using var t = new TestDatabase(); var a = Seed(t); var before = State(t);
        Assert.Throws<InvalidOperationException>(() => t.Database.Tx((Action<Microsoft.Data.Sqlite.SqliteConnection>)(c =>
        {
            t.Database.Execute(c, "ALTER TABLE stock_take_items RENAME TO synthetic_print_pending_missing;");
            Failed(a.S.BuildSheetDocument(a.Session, TestData.Owner)); Assert.Equal(1, t.Database.QuerySingle<int>(c, "SELECT 1;"));
            throw new InvalidOperationException("synthetic caller rollback");
        })));
        Assert.Equal(before, State(t)); Document(a.S.BuildSheetDocument(a.Session, TestData.Owner));
    }
    [Fact]
    public void FailedPreparationDoesNotLeakQueryOnlyAndBlockNextValidCount()
    {
        using var t = new TestDatabase(); var a = Seed(t);
        Sql(t, "ALTER TABLE stock_take_items RENAME TO synthetic_print_missing;"); Failed(a.S.BuildSheetDocument(a.Session, TestData.Owner));
        Sql(t, "ALTER TABLE synthetic_print_missing RENAME TO stock_take_items;");
        var edit = a.S.LoadCountEdit(TestData.Owner, a.Line).Value!; Assert.True(a.S.CountChecked(TestData.Owner, a.Line, 80, "unit", null, edit.EditVersion).Ok);
        Assert.Contains("counted 80", Document(a.S.BuildSheetDocument(a.Session, TestData.Owner)).PlainText);
    }
}
