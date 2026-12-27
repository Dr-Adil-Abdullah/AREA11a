using System;
using System.Collections.Generic;
using System.Linq;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Area11.Tests;

/// <summary>Purchase C: paper-bill metadata, exact discount allocation and explicit advances.</summary>
public sealed class PurchaseBillDetailsTests
{
    private static int Product(TestDatabase test, string name, long cost = 10000, long retail = 20000) =>
        TestData.AddProduct(test, costPaisa: cost, retailPaisa: retail, batchQty: 0, name: name);

    private static PurchaseLineInput Line(int product, long cost, double quantity = 1,
        bool sample = false, string batch = "C-1") => new()
        {
            ProductId = product,
            Unit = "base",
            Quantity = quantity,
            CostPaisa = cost,
            RetailPaisa = 20000,
            BatchNo = batch,
            Expiry = "2099-12",
            IsSample = sample
        };

    private static PurchaseInput Bill(int supplier, params PurchaseLineInput[] lines) => new()
    {
        SupplierId = supplier,
        Lines = lines.ToList()
    };

    private static ServiceResult<PurchaseResult> CreateBill(TestDatabase test, PurchaseInput input)
    {
        FinalizeBillPayment(input);
        return TestData.Purchases(test).Create(input, TestData.Owner);
    }

    private static void FinalizeBillPayment(PurchaseInput input)
    {
        // Every Line in this fixture is a base-unit line. Finalize after the test has assigned
        // its discount, so the explicit Credit remainder is the actual final bill total.
        var subtotal = input.Lines.Where(line => !line.IsSample).Sum(line =>
            Calc.Round(Math.Max(0, line.CostPaisa) * line.Quantity));
        var total = subtotal - input.DiscountPaisa;
        var route = input.PaidMethod?.Trim().ToLowerInvariant();
        if (total > input.PaidPaisa && route is "cash" or "online")
            TestData.ExplicitSplit(input, total);
    }

    private static long Number(TestDatabase test, string sql)
    {
        using var connection = test.Database.Open();
        return Convert.ToInt64(test.Database.Scalar(connection, sql) ?? 0L);
    }

    private static string Text(TestDatabase test, string sql)
    {
        using var connection = test.Database.Open();
        return Convert.ToString(test.Database.Scalar(connection, sql)) ?? string.Empty;
    }

    private static SupplierLedgerService Ledger(TestDatabase test) => new(test.Database, test.Audit,
        new NumberingService(test.Settings), test.Settings, TestData.Permissions(test), test.Log);

    [Fact]
    public void DiscountIsAllocatedExactlyAcrossChargedLinesAndSamples()
    {
        using var test = new TestDatabase();
        var first = Product(test, "Discount A", cost: 1000);
        var second = Product(test, "Discount B", cost: 500);
        var sample = Product(test, "Discount sample", cost: 9999);
        var supplier = TestData.AddSupplier(test);
        var input = Bill(supplier,
            Line(first, 1000, quantity: 3, batch: "D-A"),
            Line(second, 500, quantity: 3, batch: "D-B"),
            Line(sample, 9999, quantity: 2, sample: true, batch: "D-S"));
        input.SupplierInvoiceNo = "  BILL-7  ";
        input.SupplierInvoiceDate = new DateTime(2026, 12, 1);
        input.DiscountPaisa = 1000;

        var saved = CreateBill(test, input);

        Assert.True(saved.Ok, saved.Error);
        Assert.Equal(4500L, saved.Value!.SubtotalPaisa);
        Assert.Equal(1000L, saved.Value.DiscountPaisa);
        Assert.Equal(3500L, saved.Value.TotalPaisa);
        Assert.Equal(667L, Number(test, $"SELECT discount_paisa FROM purchase_items WHERE product_id={first};"));
        Assert.Equal(333L, Number(test, $"SELECT discount_paisa FROM purchase_items WHERE product_id={second};"));
        Assert.Equal(0L, Number(test, $"SELECT discount_paisa FROM purchase_items WHERE product_id={sample};"));
        Assert.Equal(2333L, Number(test, $"SELECT line_total_paisa FROM purchase_items WHERE product_id={first};"));
        Assert.Equal(1167L, Number(test, $"SELECT line_total_paisa FROM purchase_items WHERE product_id={second};"));
        Assert.Equal(0L, Number(test, $"SELECT line_total_paisa FROM purchase_items WHERE product_id={sample};"));
        Assert.Equal(778L, Number(test, $"SELECT cost_paisa FROM batches WHERE product_id={first} AND purchase_id={saved.Value.PurchaseId};"));
        Assert.Equal(389L, Number(test, $"SELECT cost_paisa FROM batches WHERE product_id={second} AND purchase_id={saved.Value.PurchaseId};"));
        Assert.Equal(0L, Number(test, $"SELECT cost_paisa FROM batches WHERE product_id={sample} AND purchase_id={saved.Value.PurchaseId};"));
        Assert.Equal(4500L, Number(test, "SELECT SUM(line_total_paisa + discount_paisa) FROM purchase_items;"));
        Assert.Equal("BILL-7", Text(test, "SELECT supplier_invoice_no FROM purchases;"));
        Assert.StartsWith("2026-12-01", Text(test, "SELECT date FROM purchases;"));
        Assert.Equal(3500L, Number(test, $"SELECT balance_paisa FROM suppliers WHERE id={supplier};"));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1001)]
    public void InvalidDiscountRollsBackTheWholePurchase(long discount)
    {
        using var test = new TestDatabase();
        var product = Product(test, "Invalid discount", cost: 1000);
        var supplier = TestData.AddSupplier(test);
        var input = Bill(supplier, Line(product, 1000));
        input.DiscountPaisa = discount;

        var saved = CreateBill(test, input);

        Assert.False(saved.Ok);
        Assert.True(saved.NoCommitConfirmed);
        Assert.Equal(0L, Number(test, "SELECT COUNT(*) FROM purchases;"));
        Assert.Equal(0L, Number(test, "SELECT COUNT(*) FROM purchase_items;"));
        Assert.Equal(0L, Number(test, "SELECT COUNT(*) FROM stock_movements;"));
        Assert.Equal(0L, Number(test, $"SELECT balance_paisa FROM suppliers WHERE id={supplier};"));
    }

    [Fact]
    public void DuplicateSupplierBillIsRefusedOnlyForTheSameSupplier()
    {
        using var test = new TestDatabase();
        var product = Product(test, "Duplicate bill product");
        var supplier = TestData.AddSupplier(test, name: "First supplier");
        var first = Bill(supplier, Line(product, 1000));
        first.SupplierInvoiceNo = "  SAME-1  ";
        Assert.True(CreateBill(test, first).Ok);

        var duplicate = Bill(supplier, Line(product, 1000));
        duplicate.SupplierInvoiceNo = "SAME-1";
        var refused = CreateBill(test, duplicate);
        Assert.False(refused.Ok);
        Assert.Contains("already used", refused.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1L, Number(test, "SELECT COUNT(*) FROM purchases;"));

        var otherSupplier = TestData.AddSupplier(test, name: "Second supplier");
        var other = Bill(otherSupplier, Line(product, 1000));
        other.SupplierInvoiceNo = "SAME-1";
        Assert.True(CreateBill(test, other).Ok);
        Assert.Equal(2L, Number(test, "SELECT COUNT(*) FROM purchases;"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t ")]
    public void BlankSupplierBillNumbersRemainAllowed(string? invoiceNo)
    {
        using var test = new TestDatabase();
        var product = Product(test, "Blank bill product");
        var supplier = TestData.AddSupplier(test);
        var input = Bill(supplier, Line(product, 1000));
        input.SupplierInvoiceNo = invoiceNo;

        var saved = CreateBill(test, input);

        Assert.True(saved.Ok, saved.Error);
        Assert.Equal(1L, Number(test, "SELECT COUNT(*) FROM purchases;"));
        Assert.Equal(0L, Number(test, "SELECT COUNT(*) FROM purchases WHERE supplier_invoice_no IS NOT NULL;"));
    }

    [Fact]
    public void DatabaseTriggerAlsoRejectsDuplicateInsertAndUpdate()
    {
        using var test = new TestDatabase();
        var product = Product(test, "Raw trigger product");
        var supplier = TestData.AddSupplier(test);
        var first = Bill(supplier, Line(product, 1000));
        first.SupplierInvoiceNo = "RAW-1";
        Assert.True(CreateBill(test, first).Ok);

        var duplicate = Assert.Throws<SqliteException>(() => test.Database.Tx(connection =>
            test.Database.Execute(connection, @"
INSERT INTO purchases(code, supplier_id, supplier_invoice_no, total_paisa)
VALUES('RAW-DUP', @supplier, @invoiceNo, 1);", new { supplier, invoiceNo = " \tRAW-1\r\n" })));
        Assert.Contains("Duplicate supplier bill", duplicate.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1L, Number(test, "SELECT COUNT(*) FROM purchases;"));

        test.Database.Tx(connection => test.Database.Execute(connection, @"
INSERT INTO purchases(code, supplier_id, supplier_invoice_no, total_paisa)
VALUES('RAW-OTHER', @supplier, 'OTHER', 1);", new { supplier }));
        var otherId = Number(test, "SELECT id FROM purchases WHERE code='RAW-OTHER';");
        Assert.Throws<SqliteException>(() => test.Database.Tx(connection =>
            test.Database.Execute(connection,
                "UPDATE purchases SET supplier_invoice_no='RAW-1' WHERE id=@id;", new { id = otherId })));
        Assert.Equal("OTHER", Text(test, $"SELECT supplier_invoice_no FROM purchases WHERE id={otherId};"));
    }

    [Fact]
    public void OverpaymentKeepsFullPaymentAndReconcilesSupplierAdvance()
    {
        using var test = new TestDatabase();
        var product = Product(test, "Advance product");
        var supplier = TestData.AddSupplier(test);
        var input = Bill(supplier, Line(product, 10000));
        input.SupplierInvoiceNo = "PAPER-ADV";
        input.SupplierInvoiceDate = new DateTime(2026, 12, 2);
        input.DiscountPaisa = 1000;
        input.PaidMethod = "cash";
        input.PaidPaisa = 11000;
        TestData.EnsureDrawerOpen(test, input.PaidPaisa);

        var saved = CreateBill(test, input);

        Assert.True(saved.Ok, saved.Error);
        Assert.Equal(9000L, saved.Value!.TotalPaisa);
        Assert.Equal(11000L, saved.Value.PaidPaisa);
        Assert.Equal(0L, saved.Value.DuePaisa);
        Assert.Equal(2000L, saved.Value.AdvancePaisa);
        Assert.Equal(2000L, saved.Value.SupplierAdvancePaisa);
        Assert.Equal(-2000L, Number(test, $"SELECT balance_paisa FROM suppliers WHERE id={supplier};"));
        Assert.Equal(11000L, Number(test, $"SELECT amount_paisa FROM payments WHERE purchase_id={saved.Value.PurchaseId};"));

        var page = Ledger(test).Page(TestData.Owner, supplier);
        Assert.True(page.Ok, page.Error);
        Assert.True(page.Value!.BooksMatch, page.Value.BooksLabel);
        Assert.Equal(-2000L, page.Value.ExpectedPaisa);
        Assert.Contains("advance", page.Value.Summary.PayableLabel, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Ledger(test).List(TestData.Owner, onlyOwing: true).Value!,
            row => row.Id == supplier);

        var invoice = TestData.Purchases(test).BuildInvoiceDocument(saved.Value.PurchaseId, TestData.Owner);
        Assert.True(invoice.Ok, invoice.Error);
        Assert.Contains("PAPER-ADV", invoice.Value!.PlainText);
        Assert.Contains("2026-12-02", invoice.Value.PlainText);
        Assert.Contains("Supplier discount", invoice.Value.PlainText);
        Assert.Contains("Supplier advance", invoice.Value.PlainText);
        Assert.Contains(Money.Format(2000), invoice.Value.PlainText);
    }

    [Fact]
    public void OverpaymentCanSettleOldPayableWithoutInventingAdvance()
    {
        using var test = new TestDatabase();
        var product = Product(test, "Old payable product");
        var supplier = TestData.AddSupplier(test, openingPaisa: 5000);
        var input = Bill(supplier, Line(product, 10000));
        input.PaidMethod = "cash";
        input.PaidPaisa = 15000;
        TestData.EnsureDrawerOpen(test, input.PaidPaisa);

        var saved = CreateBill(test, input);

        Assert.True(saved.Ok, saved.Error);
        Assert.Equal(5000L, saved.Value!.AdvancePaisa);
        Assert.Equal(0L, saved.Value.SupplierAdvancePaisa);
        Assert.Equal(0L, Number(test, $"SELECT balance_paisa FROM suppliers WHERE id={supplier};"));
        Assert.Contains(saved.Value.Warnings, warning => warning.Contains("existing balance", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void DiscountedBatchCostFeedsSaleProfitSnapshot()
    {
        using var test = new TestDatabase();
        var product = Product(test, "Discount profit product");
        var supplier = TestData.AddSupplier(test);
        var purchase = Bill(supplier, Line(product, 10000, quantity: 2, batch: "PROFIT-1"));
        purchase.DiscountPaisa = 1000;
        Assert.True(CreateBill(test, purchase).Ok);
        Assert.Equal(9500L, Number(test, "SELECT cost_paisa FROM batches WHERE batch_no='PROFIT-1';"));

        var sale = TestData.Sales(test).Create(new SaleInput
        {
            PaymentMethod = "cash",
            TenderedPaisa = 20000,
            RetailDiscountConfirmed = true,
            Lines = new List<SaleLineInput>
            {
                new() { ProductId = product, Unit = "base", Quantity = 1 }
            }
        }, TestData.Owner);

        Assert.True(sale.Ok, sale.Error);
        Assert.Equal(9500L, Number(test, "SELECT cost_paisa_at_sale FROM sale_items;"));
        Assert.Equal(10500L, Number(test,
            "SELECT line_total_paisa - qty_base * cost_paisa_at_sale FROM sale_items;"));
    }

    [Fact]
    public void DraftRoundTripKeepsBillMetadataAndDiscount()
    {
        using var test = new TestDatabase();
        var product = Product(test, "Draft bill product", cost: 1000);
        var supplier = TestData.AddSupplier(test);
        var input = Bill(supplier, Line(product, 1000));
        input.SupplierInvoiceNo = "DRAFT-1";
        input.SupplierInvoiceDate = new DateTime(2026, 11, 15);
        input.DiscountPaisa = 100;
        var drafts = TestData.Drafts(test);

        FinalizeBillPayment(input);
        var savedDraft = drafts.SavePurchaseDraft(TestData.Owner, input);
        Assert.True(savedDraft.Ok, savedDraft.Error);
        var opened = drafts.OpenPurchase(TestData.Owner, savedDraft.Value!.Id);
        Assert.True(opened.Ok, opened.Error);
        Assert.Equal("DRAFT-1", opened.Value!.SupplierInvoiceNo);
        Assert.Equal((DateTime?)new DateTime(2026, 11, 15), opened.Value.SupplierInvoiceDate);
        Assert.Equal(100L, opened.Value.DiscountPaisa);

        var posted = drafts.PostPurchase(TestData.Owner, savedDraft.Value.Id);
        Assert.True(posted.Ok, posted.Error);
        Assert.Equal(900L, posted.Value!.TotalPaisa);
        Assert.Equal(100L, Number(test, "SELECT discount_paisa FROM purchase_items;"));
        Assert.StartsWith("2026-11-15", Text(test, "SELECT date FROM purchases;"));
    }

    [Fact]
    public void PurchaseAdvanceCannotExceedTheRemainingSupplierLimit()
    {
        using var test = new TestDatabase();
        var product = Product(test, "Remaining advance product");
        var supplier = TestData.AddSupplier(test, openingPaisa: -400000, creditLimitPaisa: long.MaxValue);
        TestData.FundWallet(test, 130000, OnlineLedgerService.Bank);
        var input = Bill(supplier, Line(product, 10000));
        input.PaidMethod = "online";
        input.PaidPaisa = 130000;
        input.WalletTag = OnlineLedgerService.Bank;

        var saved = CreateBill(test, input);

        Assert.False(saved.Ok);
        Assert.Contains("remaining supplier advance limit", saved.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(Money.Format(100000), saved.Error ?? string.Empty);
        Assert.Equal(-400000L, Number(test, $"SELECT balance_paisa FROM suppliers WHERE id={supplier};"));
        Assert.Equal(0L, Number(test, "SELECT COUNT(*) FROM purchases;"));
        Assert.Equal(0L, Number(test, "SELECT COUNT(*) FROM online_entries WHERE direction='out';"));
    }

    [Fact]
    public void DisabledAdvancePolicyStillRefusesWithoutPosting()
    {
        using var test = new TestDatabase();
        Assert.True(test.Settings.Set("advance.supplier.enabled", false, TestData.Owner).Ok);
        var product = Product(test, "Disabled advance product");
        var supplier = TestData.AddSupplier(test);
        var input = Bill(supplier, Line(product, 10000));
        input.PaidMethod = "cash";
        input.PaidPaisa = 12000;
        TestData.EnsureDrawerOpen(test, input.PaidPaisa);

        var saved = CreateBill(test, input);

        Assert.False(saved.Ok);
        Assert.Contains("advances are disabled", saved.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0L, Number(test, "SELECT COUNT(*) FROM purchases;"));
        Assert.Equal(0L, Number(test, $"SELECT balance_paisa FROM suppliers WHERE id={supplier};"));
    }
}
