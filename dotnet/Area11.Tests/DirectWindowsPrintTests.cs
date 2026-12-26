using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>Public fresh readers and simulated post-dialog handoff. No Windows queue/dialog or live data.</summary>
public sealed class DirectWindowsPrintTests
{
    private static OrderPadPrintService Reader(TestDatabase t) => new(t.Database, TestData.Permissions(t),
        new ReorderService(t.Database, t.Audit, t.Settings, TestData.Permissions(t), t.Log));
    private static OrderPadPrintSelection Pick(int id, double qty = 35, int? supplier = null) => new(id, qty, "tablet", 2, 10, supplier);
    private static void Sql(TestDatabase t, string sql, object? args = null) =>
        t.Database.Tx(c => { t.Database.Execute(c, sql, args); });
    private static ReceiptDocument Read(TestDatabase t, User? user, params OrderPadPrintSelection[] picks)
    {
        var result = Reader(t).Build(user, picks); Assert.True(result.Ok, result.Error); return Assert.IsType<ReceiptDocument>(result.Value);
    }
    private static void Denied(TestDatabase t, User? user, params OrderPadPrintSelection[] picks)
    {
        var result = Reader(t).Build(user, picks); Assert.False(result.Ok); Assert.Null(result.Value); Assert.NotEmpty(result.Error!);
    }
    private static string State(TestDatabase t) => t.Database.Read(c => string.Join("\n", new[]
    {
        "products", "batches", "suppliers", "purchases", "purchase_items", "stock_movements", "settings", "audit_logs", "sqlite_sequence"
    }.Select(table =>
    {
        var columns = t.Database.Query<string>(c, "SELECT name FROM pragma_table_info(@table);", new { table });
        var projection = string.Join("||':'||", columns.Select(column => "quote(\"" + column + "\")"));
        return table + "=" + string.Join(";", t.Database.Query<string>(c, $"SELECT {projection} FROM {table} ORDER BY 1;"));
    })));
    private static int Buy(TestDatabase t, int product, string supplierName)
    {
        var supplier = TestData.AddSupplier(t, supplierName);
        var result = TestData.Purchases(t).Create(new PurchaseInput
        {
            SupplierId = supplier,
            PaidMethod = "split",
            PaymentParts = new List<PaymentPart>
            {
                new() { Route = "credit", AmountPaisa = 100000 }
            },
            Lines = new() { new() { ProductId = product, Unit = "base", Quantity = 10, CostPaisa = 10000,
                RetailPaisa = 30000, BatchNo = supplierName, Expiry = "2027-06" } }
        }, TestData.Owner);
        Assert.True(result.Ok, result.Error); return supplier;
    }

    [Fact]
    public void CurrentOrderKeepsRequestedQuantityPackAndNoMoney()
    {
        using var t = new TestDatabase(); var id = TestData.AddProduct(t, name: "Fresh medicine"); var before = State(t);
        var paper = Read(t, TestData.Owner, Pick(id));
        Assert.Contains("Fresh medicine", paper.PlainText); Assert.Contains("1 box + 1 strip + 5 tablet", paper.PlainText);
        Assert.DoesNotContain("profit", paper.PlainText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Rs ", paper.PlainText); Assert.Equal(before, State(t));
    }

    [Fact]
    public void CurrentNamesAreReadRatherThanOldScreenText()
    {
        using var t = new TestDatabase(); var id = TestData.AddProduct(t, name: "Old name"); var pick = Pick(id);
        Sql(t, "UPDATE products SET name='Fresh name' WHERE id=@id;", new { id });
        var paper = Read(t, TestData.Owner, pick); Assert.Contains("Fresh name", paper.PlainText); Assert.DoesNotContain("Old name", paper.PlainText);
    }

    [Theory]
    [InlineData(0d)]
    [InlineData(-1d)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void InvalidQuantityRefusesEntireOrder(double qty)
    {
        using var t = new TestDatabase(); var id = TestData.AddProduct(t); var before = State(t);
        Denied(t, TestData.Owner, Pick(id, qty)); Assert.Equal(before, State(t));
    }

    [Fact]
    public void DuplicateSelectionIsNotMergedOrPrintedTwice()
    {
        using var t = new TestDatabase(); var id = TestData.AddProduct(t);
        Denied(t, TestData.Owner, Pick(id), Pick(id));
    }

    [Theory]
    [InlineData("base_unit='capsule'")]
    [InlineData("box_strips=3")]
    [InlineData("strip_tablets=12")]
    [InlineData("active=0")]
    public void PackUnitOrActiveChangeRefusesInsteadOfSilentlyReinterpretingQuantity(string edit)
    {
        using var t = new TestDatabase(); var id = TestData.AddProduct(t); var pick = Pick(id);
        Sql(t, "UPDATE products SET " + edit + " WHERE id=" + id + ";"); var before = State(t);
        Denied(t, TestData.Owner, pick); Assert.Equal(before, State(t));
    }

    [Fact]
    public void MissingOrEmptySelectionRefusesWithoutFallbackToOtherProducts()
    {
        using var t = new TestDatabase(); TestData.AddProduct(t);
        Denied(t, TestData.Owner); Denied(t, TestData.Owner, Pick(999999));
    }

    [Fact]
    public void TwoSupplierIdentitiesNeverMakeOneOrderEvenWhenDisplayNamesCouldMatch()
    {
        using var t = new TestDatabase(); var a = TestData.AddProduct(t); var b = TestData.AddProduct(t);
        Denied(t, TestData.Owner, Pick(a, supplier: 1), Pick(b, supplier: 2));
    }

    [Fact]
    public void NewLastSupplierRequiresExplicitReviewOfPinnedOrder()
    {
        using var t = new TestDatabase(); var id = TestData.AddProduct(t); var first = Buy(t, id, "First agent");
        var pick = Pick(id, supplier: first); Read(t, TestData.Owner, pick);
        Buy(t, id, "Other agent"); Denied(t, TestData.Owner, pick);
    }

    [Fact]
    public void SameSupplierRenamedUsesCurrentNameNotCachedRecipient()
    {
        using var t = new TestDatabase(); var id = TestData.AddProduct(t); var supplier = Buy(t, id, "Old agent");
        Sql(t, "UPDATE suppliers SET name='Fresh agent' WHERE id=@supplier;", new { supplier });
        var paper = Read(t, TestData.Owner, Pick(id, supplier: supplier));
        Assert.Contains("Fresh agent", paper.PlainText); Assert.DoesNotContain("Old agent", paper.PlainText);
    }

    [Theory]
    [InlineData("false")]
    [InlineData("invalid-json")]
    public void PersistedDisabledOrInvalidSwitchOverridesWarmSettings(string raw)
    {
        using var t = new TestDatabase(); var id = TestData.AddProduct(t);
        Read(t, TestData.Owner, Pick(id));
        Sql(t, "UPDATE settings SET value=@raw WHERE key='reorder.enabled';", new { raw });
        Denied(t, TestData.Owner, Pick(id));
    }

    [Theory]
    [InlineData("active=0")]
    [InlineData("role='manager'")]
    public void CurrentStoredAccountRequiredEvenWhenOldObjectSaysOwner(string edit)
    {
        using var t = new TestDatabase(); var id = TestData.AddProduct(t);
        Sql(t, "UPDATE users SET " + edit + " WHERE id=1;"); Denied(t, TestData.Owner, Pick(id));
    }

    [Fact]
    public void CurrentReorderGrantIsRequiredAndAnonymousIsDenied()
    {
        using var t = new TestDatabase(); var id = TestData.AddProduct(t); var manager = TestData.AddUser(t, "manager");
        Read(t, manager, Pick(id));
        Assert.True(TestData.Permissions(t).Set(TestData.Owner, manager.Id, Modules.Reorder, false).Ok);
        Denied(t, manager, Pick(id)); Denied(t, null, Pick(id));
    }

    [Fact]
    public void EnabledSessionAcceptsRealOwnerAndRejectsForgedOrRevokedObjects()
    {
        using var t = new TestDatabase(); var id = TestData.AddProduct(t); t.Database.Sessions.Enable();
        var auth = new AuthService(t.Database, t.Audit, t.Settings, t.Log); var login = auth.Login("admin", "area11");
        Assert.True(login.Ok, login.Error); var owner = Assert.IsType<User>(login.Value);
        Read(t, owner, Pick(id)); Denied(t, new User { Id = owner.Id, Role = owner.Role }, Pick(id));
        t.Database.Sessions.Revoke(owner); Denied(t, owner, Pick(id));
    }

    [Fact]
    public void DialogTimePackChangeCannotReachSubmitAndNeverWritesBusinessData()
    {
        using var t = new TestDatabase(); var id = TestData.AddProduct(t); var pick = Pick(id); var submits = 0; string? beforeRead = null;
        var result = DocumentPrintService.Print(() =>
        {
            Sql(t, "UPDATE products SET strip_tablets=12 WHERE id=@id;", new { id }); beforeRead = State(t); return true;
        }, () => true, () =>
        {
            var read = Reader(t).Build(TestData.Owner, new[] { pick });
            return read.Ok ? ServiceResult<IReadOnlyList<ReceiptDocument>>.Success(new[] { read.Value! })
                : ServiceResult<IReadOnlyList<ReceiptDocument>>.Fail(read.Error!);
        }, _ => submits++);
        Assert.False(result.Ok); Assert.Equal(0, submits); Assert.Equal(beforeRead, State(t));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancelOrSuccessfulHandoffDoesNotRecordAnOrderOrPostAnything(bool accepted)
    {
        using var t = new TestDatabase(); var id = TestData.AddProduct(t); var before = State(t); var submits = 0;
        var result = DocumentPrintService.Print(() => accepted, () => true, () =>
        {
            var read = Reader(t).Build(TestData.Owner, new[] { Pick(id) }); Assert.True(read.Ok, read.Error);
            return ServiceResult<IReadOnlyList<ReceiptDocument>>.Success(new[] { read.Value! });
        }, _ => submits++);
        Assert.Equal(accepted, result.Ok); Assert.Equal(accepted ? 1 : 0, submits); Assert.Equal(before, State(t));
    }

    [Theory]
    [InlineData("purchase")]
    [InlineData("voucher")]
    [InlineData("stocktake")]
    public void RealCurrentDocumentReaderRefusesModuleRevokedWhileDialogOpen(string route)
    {
        using var t = new TestDatabase(); var id = TestData.AddProduct(t); var actor = TestData.AddUser(t, "manager");
        var purchase = TestData.Purchases(t).Create(new PurchaseInput { SupplierId = TestData.AddSupplier(t), PaidMethod = "split",
            PaymentParts = new List<PaymentPart> { new() { Route = "credit", AmountPaisa = 10000 } },
            Lines = new() { new() { ProductId = id, Unit = "base", Quantity = 1, CostPaisa = 10000,
                RetailPaisa = 30000, BatchNo = "DIRECT", Expiry = "2027-06" } } }, TestData.Owner);
        Assert.True(purchase.Ok, purchase.Error);
        var expense = TestData.CashOut(t).AddExpense(TestData.Owner, new ExpenseInput { Title = "Synthetic rent", Category = "rent", AmountPaisa = 10000 });
        Assert.True(expense.Ok, expense.Error);
        var takes = new StockTakeService(t.Database, t.Audit, new NumberingService(t.Settings), t.Settings, TestData.Permissions(t), t.Log);
        var opened = takes.Open(TestData.Owner); Assert.True(opened.Ok, opened.Error);
        ServiceResult<ReceiptDocument> Build() => route switch
        {
            "purchase" => TestData.Purchases(t).BuildInvoiceDocument(purchase.Value!.PurchaseId, actor),
            "voucher" => TestData.CashOut(t).BuildVoucherDocument(ExpenseService.KindExpense, expense.Value!.Id, actor),
            _ => takes.BuildSheetDocument(opened.Value!.Id, actor)
        };
        var module = route == "purchase" ? Modules.Purchases : route == "voucher" ? Modules.Cash : Modules.StockTake;
        Assert.True(Build().Ok); var submits = 0; string? beforeRead = null;
        var result = DocumentPrintService.Print(() =>
        {
            Assert.True(TestData.Permissions(t).Set(TestData.Owner, actor.Id, module, false).Ok); beforeRead = State(t); return true;
        }, () => true, () =>
        {
            var read = Build(); return read.Ok ? ServiceResult<IReadOnlyList<ReceiptDocument>>.Success(new[] { read.Value! })
                : ServiceResult<IReadOnlyList<ReceiptDocument>>.Fail(read.Error!);
        }, _ => submits++);
        Assert.False(result.Ok); Assert.Equal(0, submits); Assert.Equal(beforeRead, State(t));
    }
}
