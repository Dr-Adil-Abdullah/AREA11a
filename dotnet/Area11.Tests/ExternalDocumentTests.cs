using System.Globalization;
using System.Text.Json;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>Public external reader and renderer, real isolated schema/posting services.
/// These are NOT WPF modal-dialog, WhatsApp delivery or physical printer tests.</summary>
public sealed class ExternalDocumentTests
{
    private static DateOnly Today => DateOnly.ParseExact(Clock.Today(), "yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static ExternalDocumentService Documents(TestDatabase t) => new(t.Database, t.Settings, TestData.Permissions(t), t.Log);
    private static ExternalDocumentPeriod Period(int from = -5, int to = -3) =>
        ExternalDocumentPeriod.Choose(ExternalPeriodChoice.Custom, Today.AddDays(from), Today.AddDays(to), Today).Value!;
    private static string Stamp(int offset, string time = "12:00:00") => Today.AddDays(offset).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " " + time;
    private static void DateRow(TestDatabase t, string table, int id, int offset, string time = "12:00:00")
    {
        var sql = table switch
        {
            "sales" => "UPDATE sales SET date=@at WHERE id=@id;",
            "payments" => "UPDATE payments SET date=@at WHERE id=@id;",
            "purchases" => "UPDATE purchases SET date=@at WHERE id=@id;",
            "sale_returns" => "UPDATE sale_returns SET date=@at WHERE id=@id;",
            "supplier_returns" => "UPDATE supplier_returns SET date=@at WHERE id=@id;",
            _ => throw new ArgumentException("Unknown isolated fixture table.", nameof(table))
        };
        t.Database.Tx(c => t.Database.Execute(c, sql, new { at = Stamp(offset, time), id }));
    }
    private static SaleResult Bill(TestDatabase t, int customer, string name, int qty, int day, string method = "credit")
    {
        var product = TestData.AddProduct(t, costPaisa: 10000, retailPaisa: 20000, name: name);
        var saved = TestData.Sales(t).Create(TestData.Cart(product, qty: qty, method: method, customerId: customer), TestData.Owner);
        Assert.True(saved.Ok, saved.Error); DateRow(t, "sales", saved.Value!.SaleId, day);
        return saved.Value;
    }
    private static CollectionResult Collect(TestDatabase t, int customer, long amount, int day)
    {
        var result = TestData.Ledger(t).Collect(TestData.Owner, customer, amount, "cash", null);
        Assert.True(result.Ok, result.Error); DateRow(t, "payments", result.Value!.PaymentId, day); return result.Value;
    }
    private static SupplierLedgerService Suppliers(TestDatabase t) =>
        new(t.Database, t.Audit, new NumberingService(t.Settings), t.Settings, TestData.Permissions(t), t.Log);
    private static PurchaseResult Purchase(TestDatabase t, int supplier, int product, int day, long paid = 0)
    {
        // Keep the original paid amount. Every underpayment, including zero, becomes an
        // explicit Split plan with the exact Credit remainder; full/overpayments stay Cash.
        if (paid > 0) TestData.EnsureDrawerOpen(t, paid);
        var input = new PurchaseInput
        {
            SupplierId = supplier, PaidPaisa = paid, PaidMethod = "cash",
            Lines = new List<PurchaseLineInput>
            {
                new() { ProductId = product, Unit = "base", Quantity = 2, CostPaisa = 10000, RetailPaisa = 20000, BatchNo = "EXT", Expiry = "2027-06" }
            }
        };
        if (paid < 20000) TestData.ExplicitSplit(input, 20000);
        var result = TestData.Purchases(t).Create(input, TestData.Owner);
        Assert.True(result.Ok, result.Error); DateRow(t, "purchases", result.Value!.PurchaseId, day); return result.Value;
    }
    private static void NoSensitiveFields(object value)
    {
        var json = JsonSerializer.Serialize(value, value.GetType()).ToLowerInvariant();
        Assert.DoesNotContain("profit", json); Assert.DoesNotContain("lifetime", json);
    }

    [Fact]
    public void CustomerHasThreeDisjointSectionsAndOnlySelectedGoodsDetails()
    {
        using var t = new TestDatabase(); var customer = TestData.AddCreditCustomer(t);
        t.Database.Tx(c => t.Database.Execute(c, "UPDATE customers SET opening_balance_paisa=50000,balance_paisa=50000 WHERE id=@customer;", new { customer }));
        Bill(t, customer, "before-only-secret-name", 2, -6);
        var center = Bill(t, customer, "selected-medicine", 3, -5);
        var returnInput = TestData.Return(center, 1);
        returnInput.ConfirmCustomerKhataOffset = true;
        var returned = TestData.Returns(t).Create(returnInput, TestData.Owner);
        Assert.True(returned.Ok, returned.Error); DateRow(t, "sale_returns", returned.Value!.ReturnId, -4);
        Collect(t, customer, 10000, -3);
        Bill(t, customer, "after-only-secret-name", 1, -2); Collect(t, customer, 5000, -1);
        var result = Documents(t).Customer(TestData.Owner, customer, Period());
        Assert.True(result.Ok, result.Error); var data = result.Value!;
        Assert.Equal(90000L, data.PreviousBalancePaisa); Assert.Equal(15000L, data.SubsequentChangePaisa);
        Assert.Equal(60000L, data.BillsPaisa); Assert.Equal(20000L, data.ReturnsPaisa); Assert.Equal(10000L, data.PaymentsPaisa);
        Assert.Equal(30000L, data.SelectedChangePaisa); Assert.Equal(3, data.Entries.Count);
        Assert.False(data.HistoryNeedsReview);
        Assert.Contains(data.Entries, e => e.Kind == "bill" && e.Goods.Any(g => g.Name == "selected-medicine"));
        Assert.Contains(data.Entries, e => e.Kind == "return" && e.Goods.Count == 1);
        var json = JsonSerializer.Serialize(data);
        Assert.DoesNotContain("before-only-secret-name", json); Assert.DoesNotContain("after-only-secret-name", json);
        NoSensitiveFields(data);
        var paper = Documents(t).AccountPaper(data);
        Assert.All(paper.Lines, line => Assert.True(line.Text.Length <= paper.Width));
        var unwrapped = paper.PlainText.Replace(Environment.NewLine, string.Empty);
        Assert.Contains("1. PREVIOUS BALANCE", unwrapped); Assert.Contains("2. SELECTED PERIOD", unwrapped); Assert.Contains("3. SUBSEQUENT CHANGE ONLY", unwrapped);
        Assert.DoesNotContain("before-only-secret-name", unwrapped); Assert.DoesNotContain("after-only-secret-name", unwrapped);
        Assert.Contains("Rate per base unit", unwrapped);
    }

    [Fact]
    public void DayBoundaryIncludesMidnightAndLastSecondButNotAdjacentDays()
    {
        using var t = new TestDatabase(); var id = TestData.AddCreditCustomer(t);
        var before = Bill(t, id, "previous", 1, -6); DateRow(t, "sales", before.SaleId, -6, "23:59:59");
        var first = Bill(t, id, "first", 1, -5); DateRow(t, "sales", first.SaleId, -5, "00:00:00");
        var last = Bill(t, id, "last", 1, -3); DateRow(t, "sales", last.SaleId, -3, "23:59:59");
        var after = Bill(t, id, "next", 1, -2); DateRow(t, "sales", after.SaleId, -2, "00:00:00");
        var data = Documents(t).Customer(TestData.Owner, id, Period()).Value!;
        Assert.Equal(20000L, data.PreviousBalancePaisa); Assert.Equal(40000L, data.BillsPaisa); Assert.Equal(20000L, data.SubsequentChangePaisa);
        Assert.Equal(new[] { first.Code, last.Code }, data.Entries.Select(e => e.Code));
    }

    [Fact]
    public void LaterReductionIsSignedAndNotTheCurrentCumulativeBalance()
    {
        using var t = new TestDatabase(); var id = TestData.AddCreditCustomer(t);
        Bill(t, id, "before", 3, -6); Bill(t, id, "middle", 1, -4); Collect(t, id, 10000, -1);
        var data = Documents(t).Customer(TestData.Owner, id, Period()).Value!;
        Assert.Equal(60000L, data.PreviousBalancePaisa); Assert.Equal(20000L, data.SelectedChangePaisa); Assert.Equal(-10000L, data.SubsequentChangePaisa);
        Assert.Contains("-100.00", Documents(t).AccountPaper(data).PlainText);
    }

    [Fact]
    public void CashBillAndItsPaymentAreDetailedWithoutDoubleReducingDebt()
    {
        using var t = new TestDatabase(); var id = TestData.AddCustomer(t);
        Bill(t, id, "cash goods", 1, -4, "cash");
        var data = Documents(t).Customer(TestData.Owner, id, Period()).Value!;
        Assert.Equal(20000L, data.BillsPaisa); Assert.Equal(20000L, data.PaymentsPaisa);
        Assert.Equal(0L, data.SelectedChangePaisa); Assert.Equal(2, data.Entries.Count);
        Assert.All(data.Entries, e => Assert.Equal(0L, e.AccountChangePaisa));
    }

    [Fact]
    public void CashReturnIsIncludedEvenThoughItDoesNotReduceDebt()
    {
        using var t = new TestDatabase(); var id = TestData.AddCustomer(t);
        var bill = Bill(t, id, "cash goods", 2, -5, "cash");
        var ret = TestData.Returns(t).Create(TestData.Return(bill, 1), TestData.Owner);
        Assert.True(ret.Ok, ret.Error); DateRow(t, "sale_returns", ret.Value!.ReturnId, -4);
        var data = Documents(t).Customer(TestData.Owner, id, Period()).Value!;
        Assert.Equal(20000L, data.ReturnsPaisa); Assert.Equal(0L, data.SelectedChangePaisa);
        Assert.Equal(0L, Assert.Single(data.Entries, e => e.Kind == "return").AccountChangePaisa);
    }

    [Fact]
    public void CustomerReturnReplayRetainsTheExistingZeroClamp()
    {
        using var t = new TestDatabase(); var id = TestData.AddCreditCustomer(t); var bill = Bill(t, id, "goods", 1, -4);
        // Legacy/corrupt history fixture: return credit exceeds debt. Readers must preserve the
        // existing replay clamp, not change stored history or claim the refund amount is debt change.
        var returnInput = TestData.Return(bill, 1);
        returnInput.ConfirmCustomerKhataOffset = true;
        var ret = TestData.Returns(t).Create(returnInput, TestData.Owner);
        Assert.True(ret.Ok, ret.Error); DateRow(t, "sale_returns", ret.Value!.ReturnId, -3);
        t.Database.Tx(c => t.Database.Execute(c, "UPDATE sale_returns SET credit_reduced_paisa=50000 WHERE id=@id;", new { id = ret.Value.ReturnId }));
        var data = Documents(t).Customer(TestData.Owner, id, Period()).Value!;
        Assert.Equal(0L, data.SelectedChangePaisa);
        Assert.Equal(-20000L, Assert.Single(data.Entries, e => e.Kind == "return").AccountChangePaisa);
    }

    [Fact]
    public void EmptySelectedPeriodStillHasOnlyTheTwoAllowedOutsideScalars()
    {
        using var t = new TestDatabase(); var id = TestData.AddCreditCustomer(t);
        Bill(t, id, "before", 1, -7); Bill(t, id, "after", 1, -1);
        var data = Documents(t).Customer(TestData.Owner, id, Period()).Value!;
        Assert.Empty(data.Entries); Assert.Equal(20000L, data.PreviousBalancePaisa); Assert.Equal(20000L, data.SubsequentChangePaisa);
        Assert.Equal(0L, data.BillsPaisa); Assert.Equal(0L, data.SelectedChangePaisa);
    }

    [Fact]
    public void FutureEntriesDoNotEnterSelectedOrAfterTodaySections()
    {
        using var t = new TestDatabase(); var id = TestData.AddCreditCustomer(t);
        Bill(t, id, "future-only-name", 1, 1);
        var result = Documents(t).Customer(TestData.Owner, id, Period());
        Assert.True(result.Ok, result.Error); Assert.Empty(result.Value!.Entries);
        Assert.Equal(0L, result.Value.SubsequentChangePaisa); Assert.Equal(0L, result.Value.PreviousBalancePaisa);
    }

    [Fact]
    public void UnknownOrMalformedAccountFailsInsteadOfReturningAZeroStatement()
    {
        using var t = new TestDatabase(); var service = Documents(t);
        Assert.False(service.Customer(TestData.Owner, 999999, Period()).Ok);
        var id = TestData.AddCreditCustomer(t); var bill = Bill(t, id, "goods", 1, -4);
        t.Database.Tx(c => t.Database.Execute(c, "UPDATE sales SET date='bad-date' WHERE id=@id;", new { id = bill.SaleId }));
        var result = service.Customer(TestData.Owner, id, Period()); Assert.False(result.Ok); Assert.Null(result.Value);
    }

    [Fact]
    public void AnotherCustomerCannotAppearInTheSelectedAccount()
    {
        using var t = new TestDatabase(); var first = TestData.AddCreditCustomer(t); var second = TestData.AddCreditCustomer(t, "Other");
        Bill(t, first, "first goods", 1, -4); Bill(t, second, "other-only-secret", 9, -4);
        var data = Documents(t).Customer(TestData.Owner, first, Period()).Value!;
        Assert.Equal(20000L, data.BillsPaisa); Assert.Single(data.Entries);
        Assert.DoesNotContain("other-only-secret", JsonSerializer.Serialize(data));
    }

    [Fact]
    public void SupplierOpeningPurchasesImmediatePaymentAndLaterPaymentAreSeparated()
    {
        using var t = new TestDatabase(); var id = TestData.AddSupplier(t, openingPaisa: 10000);
        var product = TestData.AddProduct(t); Purchase(t, id, product, -7);
        Purchase(t, id, product, -4, paid: 5000);
        var payment = Suppliers(t).Pay(TestData.Owner, id, 3000, "cash", null);
        Assert.True(payment.Ok, payment.Error); DateRow(t, "payments", payment.Value!.PaymentId, -1);
        var result = Documents(t).Supplier(TestData.Owner, id, Period()); Assert.True(result.Ok, result.Error);
        var data = result.Value!;
        Assert.Equal(30000L, data.PreviousBalancePaisa); Assert.Equal(20000L, data.BillsPaisa); Assert.Equal(5000L, data.PaymentsPaisa);
        Assert.Equal(15000L, data.SelectedChangePaisa); Assert.Equal(-3000L, data.SubsequentChangePaisa); Assert.Equal(2, data.Entries.Count);
        NoSensitiveFields(data); Assert.True(data.IsSupplier);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SupplierReturnHasGoodsAndCashVersusCreditDebtEffect(bool cash)
    {
        using var t = new TestDatabase(); var id = TestData.AddSupplier(t); var product = TestData.AddProduct(t, batchQty: 0);
        Purchase(t, id, product, -5);
        var batch = t.Database.Read(c => t.Database.QuerySingle<int>(c, "SELECT id FROM batches WHERE product_id=@product ORDER BY id DESC LIMIT 1;", new { product }));
        if (cash) TestData.EnsureDrawerOpen(t);
        var result = Suppliers(t).Return(TestData.Owner, new SupplierReturnInput
        {
            SupplierId = id, CashReceived = cash,
            Lines = new List<SupplierReturnLineInput> { new() { ProductId = product, BatchId = batch, QtyEntered = 1, Unit = "base" } }
        });
        Assert.True(result.Ok, result.Error); DateRow(t, "supplier_returns", result.Value!.ReturnId, -4);
        var data = Documents(t).Supplier(TestData.Owner, id, Period()).Value!;
        Assert.Equal(10000L, data.ReturnsPaisa); Assert.Equal(cash ? 20000L : 10000L, data.SelectedChangePaisa);
        Assert.Single(Assert.Single(data.Entries, e => e.Kind == "return").Goods);
    }

    [Fact]
    public void SupplierOnlyReaderCanPrepareAccountingStatementWithoutDirectCostGrant()
    {
        using var t = new TestDatabase(); var user = TestData.AddUser(t, "cashier"); var id = TestData.AddSupplier(t);
        Assert.True(TestData.Permissions(t).Set(TestData.Owner, user.Id, Modules.Suppliers, true).Ok);
        Assert.False(TestData.Permissions(t).Can(user, Modules.PurchaseCost));
        Assert.True(Documents(t).Supplier(user, id, Period()).Ok);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RevokedAccountPermissionBlocksTheFreshExternalRead(bool supplier)
    {
        using var t = new TestDatabase(); var user = TestData.AddUser(t, "manager");
        var id = supplier ? TestData.AddSupplier(t) : TestData.AddCustomer(t);
        var service = Documents(t);
        var before = supplier ? service.Supplier(user, id, Period()) : service.Customer(user, id, Period()); Assert.True(before.Ok, before.Error);
        Assert.True(TestData.Permissions(t).Set(TestData.Owner, user.Id, supplier ? Modules.Suppliers : Modules.Customers, false).Ok);
        var after = supplier ? service.Supplier(user, id, Period()) : service.Customer(user, id, Period()); Assert.False(after.Ok); Assert.Null(after.Value);
    }

    [Fact]
    public void EnabledHostRejectsForgedAndLoggedOutActors()
    {
        using var t = new TestDatabase(); var id = TestData.AddCustomer(t); t.Database.Sessions.Enable();
        var service = Documents(t); Assert.False(service.Customer(TestData.Owner, id, Period()).Ok);
        var auth = new AuthService(t.Database, t.Audit, t.Settings, t.Log); var login = auth.Login("admin", "area11");
        Assert.True(login.Ok, login.Error); var user = login.Value!;
        Assert.True(service.Customer(user, id, Period()).Ok); auth.Logout(user);
        Assert.False(service.Customer(user, id, Period()).Ok);
    }

    [Fact]
    public void ChangedStoredRoleOrInactiveOwnerCannotReadExternalAccounts()
    {
        using var t = new TestDatabase(); var id = TestData.AddCustomer(t); var user = TestData.AddUser(t, "manager");
        t.Database.Tx(c => t.Database.Execute(c, "UPDATE users SET active=0 WHERE id=@id;", new { id = user.Id }));
        Assert.False(Documents(t).Customer(user, id, Period()).Ok);
        t.Database.Tx(c => t.Database.Execute(c, "UPDATE users SET active=1,role='cashier' WHERE id=@id;", new { id = user.Id }));
        Assert.False(Documents(t).Customer(user, id, Period()).Ok);
    }

    [Fact]
    public void MissingOrYesterdayConfirmedPeriodHasNoImplicitAllTimeFallback()
    {
        using var t = new TestDatabase(); var id = TestData.AddCustomer(t); var service = Documents(t);
        Assert.False(service.Customer(TestData.Owner, id, null!).Ok);
        var old = ExternalDocumentPeriod.Choose(ExternalPeriodChoice.Day, Today.AddDays(-1), Today.AddDays(-1), Today.AddDays(-1)).Value!;
        Assert.False(service.Customer(TestData.Owner, id, old).Ok); Assert.False(service.Sales(TestData.Owner, old).Ok);
    }

    [Fact]
    public void SalesSummaryContainsSelectedAmountsAndNoInternalReportObjectEvenForOwner()
    {
        using var t = new TestDatabase(); var id = TestData.AddCreditCustomer(t);
        Bill(t, id, "before", 2, -7); Bill(t, id, "middle", 1, -4); Bill(t, id, "after", 3, -1);
        var result = Documents(t).Sales(TestData.Owner, Period()); Assert.True(result.Ok, result.Error);
        Assert.Equal(1, result.Value!.Bills); Assert.Equal(20000L, result.Value.SalesPaisa); NoSensitiveFields(result.Value);
        var paper = Documents(t).SalesPaper(result.Value); Assert.DoesNotContain("Profit", paper.PlainText); Assert.DoesNotContain("Lifetime", paper.PlainText);
    }

    [Fact]
    public void SalesReturnIsCountedByItsOwnDateNotTheOriginalBillDate()
    {
        using var t = new TestDatabase(); var id = TestData.AddCustomer(t); var bill = Bill(t, id, "goods", 2, -7, "cash");
        var ret = TestData.Returns(t).Create(TestData.Return(bill, 1), TestData.Owner); Assert.True(ret.Ok, ret.Error);
        DateRow(t, "sale_returns", ret.Value!.ReturnId, -4);
        var data = Documents(t).Sales(TestData.Owner, Period()).Value!;
        Assert.Equal(0L, data.SalesPaisa); Assert.Equal(20000L, data.RefundsPaisa); Assert.Equal(-20000L, data.NetSalesPaisa);
    }

    [Fact]
    public void ProductExternalDataAndCsvHaveNoHiddenColumnEvenForFullyAllowedOwner()
    {
        using var t = new TestDatabase(); var id = TestData.AddCreditCustomer(t); var bill = Bill(t, id, "goods", 1, -4);
        var product = t.Database.Read(c => t.Database.QuerySingle<int>(c, "SELECT product_id FROM sale_items WHERE sale_id=@id;", new { id = bill.SaleId }));
        var service = Documents(t); var result = service.Product(TestData.Owner, product, Period(), csv: true); Assert.True(result.Ok, result.Error);
        NoSensitiveFields(result.Value!); Assert.Single(result.Value!.Entries);
        var csv = ExternalDocumentService.ProductCsv(result.Value).ToLowerInvariant();
        Assert.DoesNotContain("profit", csv); Assert.DoesNotContain("lifetime", csv); Assert.Contains(bill.Code.ToLowerInvariant(), csv);
        Assert.DoesNotContain("Profit", service.ProductPaper(result.Value).PlainText);
    }

    [Fact]
    public void ProductExternalPeriodExcludesOlderAndLaterPurchasesAndSales()
    {
        using var t = new TestDatabase(); var supplier = TestData.AddSupplier(t); var product = TestData.AddProduct(t);
        Purchase(t, supplier, product, -7); var middle = Purchase(t, supplier, product, -4); Purchase(t, supplier, product, -1);
        var data = Documents(t).Product(TestData.Owner, product, Period()).Value!;
        Assert.Single(data.Entries); Assert.Equal(middle.Code, data.Entries[0].Code);
    }

    [Fact]
    public void ProductPricesRemainMaskedWithoutCostPermissionAndCsvNeedsItsOwnGrant()
    {
        using var t = new TestDatabase(); var supplier = TestData.AddSupplier(t); var product = TestData.AddProduct(t);
        Purchase(t, supplier, product, -4); var manager = TestData.AddUser(t, "manager");
        var service = Documents(t); var result = service.Product(manager, product, Period()); Assert.True(result.Ok, result.Error);
        var row = Assert.Single(result.Value!.Entries); Assert.Null(row.RatePaisa); Assert.Null(row.AmountPaisa);
        Assert.False(service.Product(manager, product, Period(), csv: true).Ok);
        Assert.True(TestData.Permissions(t).Set(TestData.Owner, manager.Id, Modules.Import, true).Ok);
        var csvData = service.Product(manager, product, Period(), csv: true); Assert.True(csvData.Ok, csvData.Error);
        Assert.Null(Assert.Single(csvData.Value!.Entries).RatePaisa);
    }

    [Fact]
    public void ReportAndProductPermissionsAreRecheckedIndependently()
    {
        using var t = new TestDatabase(); var user = TestData.AddUser(t, "manager"); var product = TestData.AddProduct(t);
        var service = Documents(t); Assert.True(service.Sales(user, Period()).Ok); Assert.True(service.Product(user, product, Period()).Ok);
        Assert.True(TestData.Permissions(t).Set(TestData.Owner, user.Id, Modules.Reports, false).Ok);
        Assert.True(TestData.Permissions(t).Set(TestData.Owner, user.Id, Modules.Products, false).Ok);
        Assert.False(service.Sales(user, Period()).Ok); Assert.False(service.Product(user, product, Period()).Ok);
    }

    [Fact]
    public void InternalProfitStillRequiresOwnerDelegationAndTheExistingGlobalSwitch()
    {
        using var t = new TestDatabase(); var user = TestData.AddUser(t, "manager"); var permissions = TestData.Permissions(t);
        Assert.True(ProfitPolicy.CanSee(permissions, t.Settings, TestData.Owner)); Assert.False(ProfitPolicy.CanSee(permissions, t.Settings, user));
        Assert.False(permissions.Set(user, user.Id, Modules.Profit, true).Ok);
        Assert.True(permissions.Set(TestData.Owner, user.Id, Modules.Profit, true).Ok); Assert.True(ProfitPolicy.CanSee(permissions, t.Settings, user));
        Assert.True(permissions.Set(TestData.Owner, user.Id, Modules.Profit, false).Ok); Assert.False(ProfitPolicy.CanSee(permissions, t.Settings, user));
        Assert.True(t.Settings.Set(MasterFoundationSettings.ProfitShowMargins, false, TestData.Owner).Ok);
        Assert.False(ProfitPolicy.CanSee(permissions, t.Settings, TestData.Owner));
    }

    [Fact]
    public void BulkSummaryContainsOnlyTheThreeAllowedPeriodAmountsPerAccount()
    {
        using var t = new TestDatabase(); var a = TestData.AddCreditCustomer(t, "First"); var b = TestData.AddCreditCustomer(t, "Second");
        Bill(t, a, "one", 1, -4); Bill(t, b, "two", 2, -4);
        var service = Documents(t);
        var job = service.AccountBatchPaper(new[] { service.Customer(TestData.Owner, a, Period()).Value!, service.Customer(TestData.Owner, b, Period()).Value! });
        Assert.Equal(2, job.Documents.Count); Assert.Contains("First", job.Summary!.PlainText); Assert.Contains("Second", job.Summary.PlainText);
        NoSensitiveFields(job); Assert.All(job.Documents, doc => Assert.DoesNotContain("Lifetime", doc.PlainText));
    }

    [Theory]
    [InlineData(58)]
    [InlineData(80)]
    public void NarrowAndWidePaperWrapAllSelectedNamesWithoutTruncatingThem(int width)
    {
        using var t = new TestDatabase(); var id = TestData.AddCreditCustomer(t); var name = new string('Z', 140);
        Bill(t, id, name, 1, -4); Assert.True(t.Settings.Set("printer.width", width, TestData.Owner).Ok);
        var service = Documents(t); var doc = service.AccountPaper(service.Customer(TestData.Owner, id, Period()).Value!);
        Assert.Equal(width == 80 ? 48 : 32, doc.Width); Assert.All(doc.Lines, line => Assert.True(line.Text.Length <= doc.Width));
        Assert.Contains(name, doc.PlainText.Replace(Environment.NewLine, string.Empty));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExistingHistoryMismatchWarningIsPreservedWithoutExposingTheStoredAmount(bool supplier)
    {
        using var t = new TestDatabase();
        var id = supplier ? TestData.AddSupplier(t) : TestData.AddCustomer(t);
        t.Database.Tx(c => t.Database.Execute(c, supplier
            ? "UPDATE suppliers SET balance_paisa=99999999 WHERE id=@id;"
            : "UPDATE customers SET balance_paisa=99999999 WHERE id=@id;", new { id }));
        var service = Documents(t);
        var result = supplier ? service.Supplier(TestData.Owner, id, Period()) : service.Customer(TestData.Owner, id, Period());
        Assert.True(result.Ok, result.Error); Assert.True(result.Value!.HistoryNeedsReview);
        Assert.DoesNotContain("99999999", JsonSerializer.Serialize(result.Value));
        Assert.Contains("NOTE:", service.AccountPaper(result.Value).PlainText);
    }

    [Fact]
    public void PreparingAllExternalModelsDoesNotWriteBusinessOrAuditRows()
    {
        using var t = new TestDatabase(); var id = TestData.AddCustomer(t); var supplier = TestData.AddSupplier(t); var product = TestData.AddProduct(t);
        var before = t.Database.Read(c => Convert.ToInt64(t.Database.Scalar(c, "SELECT COUNT(*) FROM audit_logs;")));
        var service = Documents(t); Assert.True(service.Customer(TestData.Owner, id, Period()).Ok); Assert.True(service.Supplier(TestData.Owner, supplier, Period()).Ok);
        Assert.True(service.Sales(TestData.Owner, Period()).Ok); Assert.True(service.Product(TestData.Owner, product, Period()).Ok);
        Assert.Equal(before, t.Database.Read(c => Convert.ToInt64(t.Database.Scalar(c, "SELECT COUNT(*) FROM audit_logs;"))));
        Assert.Equal(0L, t.Database.Read(c => Convert.ToInt64(t.Database.Scalar(c, "SELECT COUNT(*) FROM sales;"))));
    }
}
