using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>Stock → Purchase Bills is a read-only, ordered projection of real purchase postings.</summary>
public sealed class PurchaseHistoryTests
{
    private static PurchaseHistoryService History(TestDatabase test) =>
        new(test.Database, test.Settings, TestData.Permissions(test), test.Log);

    private static PurchaseInput Input(int supplierId, int productId, long cost = 10000,
        double quantity = 1, long paid = 0, string method = "credit") => new()
    {
        SupplierId = supplierId,
        SupplierInvoiceNo = "SUP-100",
        SupplierInvoiceDate = new DateTime(2026, 12, 2),
        PaidPaisa = paid,
        PaidMethod = method,
        Lines = new List<PurchaseLineInput>
        {
            new()
            {
                ProductId = productId,
                Unit = "base",
                Quantity = quantity,
                CostPaisa = cost,
                RetailPaisa = 15000,
                BatchNo = "B-7",
                Expiry = "2027-06"
            }
        }
    };

    private static PurchaseInput SplitCashInput(int supplierId, int productId, long paid,
        long cost = 10000, double quantity = 1, string invoiceNo = "SUP-100")
    {
        var input = Input(supplierId, productId, cost, quantity, paid, "split");
        input.SupplierInvoiceNo = invoiceNo;
        var totalPaisa = Calc.Round(cost * quantity);
        input.PaymentParts = new List<PaymentPart>();
        if (paid > 0) input.PaymentParts.Add(new PaymentPart { Route = "cash", AmountPaisa = paid });
        input.PaymentParts.Add(new PaymentPart { Route = "credit", AmountPaisa = totalPaisa - paid });
        return input;
    }

    private static PurchaseResult Post(TestDatabase test, PurchaseInput input)
    {
        if ((input.PaidMethod == "cash" && input.PaidPaisa > 0)
            || (input.PaidMethod == "split" && input.PaymentParts.Any(part => part.Route == "cash" && part.AmountPaisa > 0)))
        {
            // Several purchases can share this synthetic shift; fund it for the whole test.
            TestData.EnsureDrawerOpen(test, 1_000_000);
        }
        var saved = TestData.Purchases(test).Create(input, TestData.Owner);
        Assert.True(saved.Ok, saved.Error);
        Assert.NotNull(saved.Value);
        return saved.Value!;
    }

    private static PurchaseHistoryFilter All() => new()
    {
        From = "1900-01-01",
        To = "2099-12-31"
    };

    private static void Execute(TestDatabase test, string sql, object? parameters = null) =>
        test.Database.Tx(connection => { test.Database.Execute(connection, sql, parameters); });

    private static long Number(TestDatabase test, string sql)
    {
        using var connection = test.Database.Open();
        return Convert.ToInt64(test.Database.Scalar(connection, sql) ?? 0L);
    }

    private static void Grant(TestDatabase test, User user, string module, bool allowed = true) =>
        Assert.True(TestData.Permissions(test).Set(TestData.Owner, user.Id, module, allowed).Ok);

    [Fact]
    public void HistoryIsNewestFirstAndEachRowCarriesTheBillFields()
    {
        using var test = new TestDatabase();
        var firstProduct = TestData.AddProduct(test, name: "First medicine");
        var secondProduct = TestData.AddProduct(test, name: "Second medicine");
        var supplier = TestData.AddSupplier(test, name: "Ordered depot");
        var first = Post(test, Input(supplier, firstProduct));
        var secondInput = SplitCashInput(supplier, secondProduct, 5000, cost: 20000, quantity: 2, invoiceNo: "SUP-200");
        var second = Post(test, secondInput);
        Execute(test, "UPDATE purchases SET created_at='2026-12-01 09:00:00',date='2026-11-01' WHERE id=@id;", new { id = first.PurchaseId });
        Execute(test, "UPDATE purchases SET created_at='2026-12-03 10:30:00',date='2026-11-02' WHERE id=@id;", new { id = second.PurchaseId });

        var page = History(test).Search(TestData.Owner, All());

        Assert.True(page.Ok, page.Error);
        Assert.Equal(new[] { second.PurchaseId, first.PurchaseId }, page.Value!.Rows.Select(row => row.Id));
        var row = page.Value.Rows[0];
        Assert.Equal(second.Code, row.Code);
        Assert.Contains("03 Dec 2026", row.WhenLabel);
        Assert.Equal(1, row.Items);
        Assert.Equal("Ordered depot", row.SupplierLabel);
        Assert.Equal(Money.Format(40000), row.TotalLabel);
        Assert.Equal(Money.Format(35000), row.DueLabel);
        Assert.Equal("Split", row.MethodLabel);
        Assert.Equal("Part paid", row.StatusLabel);
        Assert.Contains("Second medicine", row.ItemDetailsLabel);
        Assert.Contains("2 base", row.ItemDetailsLabel);
        Assert.Contains("B-7", row.ItemDetailsLabel);
    }

    [Fact]
    public void PurchaseSearchFindsCodeSupplierPhoneSupplierBillItemAndBatch()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test, name: "Search medicine");
        var supplier = TestData.AddSupplier(test, name: "Unique depot");
        Execute(test, "UPDATE suppliers SET phone='0300-9999999' WHERE id=@id;", new { id = supplier });
        var input = Input(supplier, product);
        input.SupplierInvoiceNo = "SUP-777";
        input.Lines[0].BatchNo = "BATCH-777";
        var saved = Post(test, input);

        foreach (var query in new[] { saved.Code, "unique depot", "0300-9999999", "SUP-777", "Search medicine", "BATCH-777" })
        {
            var filter = All();
            filter.Search = query;
            var page = History(test).Search(TestData.Owner, filter);
            Assert.True(page.Ok, page.Error);
            Assert.Equal(saved.PurchaseId, Assert.Single(page.Value!.Rows).Id);
        }
    }

    [Fact]
    public void MethodAndStatusFiltersUseTheStoredPlanAndBillState()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var supplier = TestData.AddSupplier(test, creditLimitPaisa: 100000000);
        var full = Input(supplier, product, paid: 10000, method: "cash");
        full.SupplierInvoiceNo = "FULL";
        Post(test, full);
        var partial = SplitCashInput(supplier, product, 4000, invoiceNo: "PARTIAL");
        Post(test, partial);
        var credit = Input(supplier, product);
        credit.SupplierInvoiceNo = "CREDIT";
        Post(test, credit);
        var split = Input(supplier, product, paid: 4000, method: "split");
        split.SupplierInvoiceNo = "SPLIT";
        split.PaymentParts = new List<PaymentPart>
        {
            new() { Route = "cash", AmountPaisa = 4000 },
            new() { Route = "credit", AmountPaisa = 6000 }
        };
        Post(test, split);

        var service = History(test);
        Assert.Equal(1, service.Search(TestData.Owner, new PurchaseHistoryFilter { From = "1900-01-01", To = "2099-12-31", Method = "cash" }).Value!.Rows.Count);
        Assert.Equal(2, service.Search(TestData.Owner, new PurchaseHistoryFilter { From = "1900-01-01", To = "2099-12-31", Method = "split" }).Value!.Rows.Count);
        Assert.Single(service.Search(TestData.Owner, new PurchaseHistoryFilter { From = "1900-01-01", To = "2099-12-31", Method = "credit" }).Value!.Rows);
        Assert.Equal(2, service.Search(TestData.Owner, new PurchaseHistoryFilter { From = "1900-01-01", To = "2099-12-31", Status = "partial" }).Value!.Rows.Count);
        Assert.Single(service.Search(TestData.Owner, new PurchaseHistoryFilter { From = "1900-01-01", To = "2099-12-31", Status = "unpaid" }).Value!.Rows);
        Assert.Single(service.Search(TestData.Owner, new PurchaseHistoryFilter { From = "1900-01-01", To = "2099-12-31", Status = "paid" }).Value!.Rows);
    }

    [Fact]
    public void OpenLoadsLinesBatchPaymentNoteAndOwnFieldAnswers()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var supplier = TestData.AddSupplier(test);
        var fields = new CustomFieldService(test.Database, test.Audit, TestData.Permissions(test), test.Log);
        var driver = fields.Add(TestData.Owner, CustomFieldEntity.Purchase, "Driver name", "text", null, false);
        Assert.True(driver.Ok, driver.Error);
        var input = SplitCashInput(supplier, product, 4000, quantity: 2);
        input.Notes = "Urgent delivery";
        input.CustomAnswers[driver.Value!.Id] = "Nadeem";
        var saved = Post(test, input);

        var opened = History(test).Open(TestData.Owner, saved.PurchaseId);

        Assert.True(opened.Ok, opened.Error);
        var detail = opened.Value!;
        Assert.Equal(saved.Code, detail.Purchase.Code);
        Assert.Equal("SUP-100", detail.Purchase.SupplierInvoiceNo);
        Assert.Equal("Urgent delivery", detail.Purchase.Notes);
        var line = Assert.Single(detail.Lines);
        Assert.Equal(2d, line.QtyEntered);
        Assert.Equal("base", line.Unit);
        Assert.Equal("B-7", line.BatchNo);
        Assert.Contains("2027-06", line.ExpiryDate);
        Assert.Equal(20000L, line.LineTotalPaisa);
        var payment = Assert.Single(detail.Payments);
        Assert.Equal("cash", payment.Method);
        Assert.Equal(4000L, payment.AmountPaisa);
        Assert.Contains("Actual money rows", detail.PaymentNote);
        var answers = fields.DescribeValues(TestData.Owner, CustomFieldEntity.Purchase, saved.PurchaseId);
        Assert.True(answers.Ok, answers.Error);
        Assert.Contains(answers.Value!, answer => answer.Display.Contains("Nadeem"));
    }

    [Fact]
    public void OlderRowsStayHonestAndZeroPaidSplitKeepsItsPlan()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var supplier = TestData.AddSupplier(test);
        var older = Post(test, SplitCashInput(supplier, product, 4000));
        Execute(test, "UPDATE purchases SET payment_method=NULL WHERE id=@id;", new { id = older.PurchaseId });
        var zero = Input(supplier, product, paid: 0, method: "split");
        zero.SupplierInvoiceNo = "ZERO-SPLIT";
        zero.PaymentParts = new List<PaymentPart>
        {
            new() { Route = "credit", AmountPaisa = 10000 }
        };
        var zeroSaved = Post(test, zero);

        var service = History(test);
        var legacy = service.Search(TestData.Owner, new PurchaseHistoryFilter { From = "1900-01-01", To = "2099-12-31", Method = "legacy" });
        Assert.True(legacy.Ok, legacy.Error);
        Assert.Equal(older.PurchaseId, Assert.Single(legacy.Value!.Rows).Id);
        Assert.Equal("Not recorded (older bill)", legacy.Value.Rows[0].MethodLabel);
        var legacyDetail = service.Open(TestData.Owner, older.PurchaseId).Value!;
        Assert.Contains("no stored payment plan", legacyDetail.PaymentNote);
        using (var connection = test.Database.Open())
        {
            Assert.Equal("split", test.Database.QuerySingle<string>(connection,
                "SELECT payment_method FROM purchases WHERE id=@id;", new { id = zeroSaved.PurchaseId }));
        }
        var zeroRow = Assert.Single(service.Search(TestData.Owner, new PurchaseHistoryFilter { From = "1900-01-01", To = "2099-12-31", Method = "split" }).Value!.Rows);
        Assert.Equal(zeroSaved.PurchaseId, zeroRow.Id);
        Assert.Equal("Split", zeroRow.MethodLabel);
        Assert.Equal("Unpaid", zeroRow.StatusLabel);
        var detail = service.Open(TestData.Owner, zeroSaved.PurchaseId).Value!;
        Assert.Empty(detail.Payments);
        Assert.Contains("No money moved", detail.PaymentNote);
    }

    [Fact]
    public void CostPermissionMasksMoneyButKeepsItemDetailsAndCanBeRestored()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test, name: "Visible item");
        var supplier = TestData.AddSupplier(test);
        var saved = Post(test, SplitCashInput(supplier, product, 4000));
        var staff = TestData.Cashier(test);
        Grant(test, staff, Modules.Purchases);
        var service = History(test);

        var hiddenPage = service.Search(staff, All());
        Assert.True(hiddenPage.Ok, hiddenPage.Error);
        var hidden = Assert.Single(hiddenPage.Value!.Rows);
        Assert.False(hidden.CostKnown);
        Assert.Equal(0L, hidden.TotalPaisa);
        Assert.Equal(0L, hidden.DuePaisa);
        Assert.Equal("hidden", hidden.TotalLabel);
        Assert.Equal("hidden", hidden.DueLabel);
        Assert.Equal("hidden", hidden.MethodLabel);
        Assert.Equal("hidden", hidden.StatusLabel);
        Assert.Contains("Visible item", hidden.ItemDetailsLabel);

        var hiddenDetail = service.Open(staff, saved.PurchaseId).Value!;
        Assert.False(hiddenDetail.Purchase.CostKnown);
        var hiddenLine = Assert.Single(hiddenDetail.Lines);
        Assert.False(hiddenLine.CostKnown);
        Assert.Equal(0L, hiddenLine.CostPaisa);
        Assert.Equal("hidden", hiddenLine.RateLabel);
        var hiddenPayment = Assert.Single(hiddenDetail.Payments);
        Assert.Equal("hidden", hiddenPayment.WhenLabel);
        Assert.Equal("hidden", hiddenPayment.AmountLabel);
        Assert.Equal(string.Empty, hiddenPayment.Date);
        Assert.Contains("View Purchase Cost", hiddenDetail.PaymentNote);

        Grant(test, staff, Modules.PurchaseCost);
        var visible = Assert.Single(service.Search(staff, All()).Value!.Rows);
        Assert.True(visible.CostKnown);
        Assert.Equal(Money.Format(10000), visible.TotalLabel);
        Assert.Equal(Money.Format(10000), service.Open(staff, saved.PurchaseId).Value!.Lines[0].RateLabel);
    }

    [Fact]
    public void AnonymousForgedAndModuleLessReadersAreRefused()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var supplier = TestData.AddSupplier(test);
        var saved = Post(test, Input(supplier, product));
        var staff = TestData.Cashier(test);
        var service = History(test);

        Assert.False(service.Search(null, All()).Ok);
        Assert.False(service.Open(null, saved.PurchaseId).Ok);
        Assert.False(service.Search(new User { Id = staff.Id, Role = "owner" }, All()).Ok);
        Assert.False(service.Open(new User { Id = int.MaxValue, Role = "owner" }, saved.PurchaseId).Ok);
        Assert.False(service.CheckReadAccess(staff).Ok);
    }

    [Theory]
    [InlineData("bad", "2026-12-18", "first")]
    [InlineData("2026-12-01", "bad", "second")]
    [InlineData("2026-12-18", "2026-12-01", "swap")]
    public void BadDateRangesExplainTheProblemInsteadOfShowingAnEmptyShop(string from, string to, string message)
    {
        using var test = new TestDatabase();
        var page = History(test).Search(TestData.Owner, new PurchaseHistoryFilter { From = from, To = to });

        Assert.True(page.Ok, page.Error);
        Assert.Empty(page.Value!.Rows);
        Assert.Contains(message, page.Value.FilterProblem, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void VoidAndAdvanceStatesRemainVisibleWithoutRewritingThePurchase()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var supplier = TestData.AddSupplier(test, creditLimitPaisa: 100000000);
        var full = Post(test, Input(supplier, product, paid: 10000, method: "cash"));
        Execute(test, "UPDATE purchases SET status='void' WHERE id=@id;", new { id = full.PurchaseId });
        var advanceInput = Input(supplier, product, paid: 12000, method: "cash");
        advanceInput.SupplierInvoiceNo = "ADVANCE";
        var advance = Post(test, advanceInput);

        var service = History(test);
        var voidRow = Assert.Single(service.Search(TestData.Owner, new PurchaseHistoryFilter { From = "1900-01-01", To = "2099-12-31", Status = "void" }).Value!.Rows);
        Assert.Equal(full.PurchaseId, voidRow.Id);
        Assert.Equal("Void", voidRow.StatusLabel);
        var advanceRow = service.Open(TestData.Owner, advance.PurchaseId).Value!.Purchase;
        Assert.Equal("advance", advanceRow.Status);
        Assert.Equal("Paid + supplier advance", advanceRow.StatusLabel);
        Assert.Equal(2000L, advanceRow.AdvancePaisa);
        Assert.Equal(0L, advanceRow.DuePaisa);
    }

    [Fact]
    public void StandaloneSupplierSettlementIsNotAllocatedToThePurchaseBill()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var supplier = TestData.AddSupplier(test);
        var saved = Post(test, SplitCashInput(supplier, product, 4000));
        TestData.EnsureDrawerOpen(test);
        var ledger = new SupplierLedgerService(test.Database, test.Audit, new NumberingService(test.Settings),
            test.Settings, TestData.Permissions(test), test.Log);

        var settlement = ledger.Pay(TestData.Owner, supplier, 1000, "cash", "standalone settlement");

        Assert.True(settlement.Ok, settlement.Error);
        Assert.Equal(1L, Number(test, $"SELECT COUNT(*) FROM payments WHERE purchase_id={saved.PurchaseId};"));
        Assert.Equal(1L, Number(test, $"SELECT COUNT(*) FROM payments WHERE supplier_id={supplier} AND purchase_id IS NULL;"));
        var detail = History(test).Open(TestData.Owner, saved.PurchaseId).Value!;
        Assert.Single(detail.Payments);
        Assert.Equal(4000L, detail.Purchase.PaidPaisa);
        Assert.Equal(6000L, detail.Purchase.DuePaisa);
    }

    [Fact]
    public void PostingStoresTheOriginalMethodWithoutChangingPaymentRowsOrSupplierBalance()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var supplier = TestData.AddSupplier(test, creditLimitPaisa: 100000000);
        var input = Input(supplier, product, paid: 4000, method: "split");
        input.PaymentParts = new List<PaymentPart>
        {
            new() { Route = "cash", AmountPaisa = 4000 },
            new() { Route = "credit", AmountPaisa = 6000 }
        };
        var saved = Post(test, input);

        using var connection = test.Database.Open();
        Assert.Equal("split", test.Database.QuerySingle<string>(connection,
            "SELECT payment_method FROM purchases WHERE id=@id;", new { id = saved.PurchaseId }));
        Assert.Equal(4000L, Number(test, $"SELECT SUM(amount_paisa) FROM payments WHERE purchase_id={saved.PurchaseId};"));
        Assert.Equal(1L, Number(test, $"SELECT COUNT(*) FROM payments WHERE purchase_id={saved.PurchaseId};"));
        Assert.Equal(6000L, Number(test, $"SELECT balance_paisa FROM suppliers WHERE id={supplier};"));
        Assert.Equal("split", History(test).Open(TestData.Owner, saved.PurchaseId).Value!.Purchase.Method);
    }
}
