using System.Globalization;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>Prescription-only Doctor rewards, their reversals, and the Owner's manual bonus flow.</summary>
public sealed class DoctorPointsTests
{
    private static DoctorPointsService Points(TestDatabase test) =>
        new(test.Database, test.Audit, TestData.Permissions(test), test.Log);

    private static int AddPrescriptionProduct(TestDatabase test, long costPaisa = 20000,
        long retailPaisa = 30000, double batchQty = 100, string name = "Rx product")
    {
        var id = TestData.AddProduct(test, costPaisa, retailPaisa, batchQty, name);
        test.Database.Tx(connection => test.Database.Execute(connection,
            "UPDATE products SET is_prescription = 1 WHERE id = @id;", new { id }));
        return id;
    }

    private static SaleResult Post(TestDatabase test, SaleInput input)
    {
        var result = TestData.Sales(test).Create(input, TestData.Owner);
        Assert.True(result.Ok, result.Error);
        return result.Value!;
    }

    private static long Scalar(TestDatabase test, string sql, object? parameters = null)
    {
        using var connection = test.Database.Open();
        return Convert.ToInt64(test.Database.Scalar(connection, sql, parameters) ?? 0L);
    }

    private static string TextScalar(TestDatabase test, string sql, object? parameters = null)
    {
        using var connection = test.Database.Open();
        return Convert.ToString(test.Database.Scalar(connection, sql, parameters)) ?? string.Empty;
    }

    private sealed class SaleSnapshot
    {
        public SaleSnapshot() { }

        public int ProductId { get; set; }
        public bool IsPrescriptionAtSale { get; set; }
        public long TaxPaisaAtSale { get; set; }
        public long NetRxValuePaisa { get; set; }
        public long DoctorPointsCenti { get; set; }
        public long LineTotalPaisa { get; set; }
        public long DiscountPaisa { get; set; }
    }

    [Fact]
    public void MixedBillAwardsOnlyProductMasterPrescriptionLines_AndKeepsBuyerLoyaltySeparate()
    {
        using var test = new TestDatabase();
        var rxProduct = AddPrescriptionProduct(test);
        var regularProduct = TestData.AddProduct(test, name: "Regular product");
        var buyer = TestData.AddCustomer(test, name: "Buyer", phone: null);
        var doctor = TestData.AddCustomer(test, name: "Dr. Sana", phone: null, category: "doctor");
        Assert.True(test.Settings.Set("loyalty.enabled", true, TestData.Owner).Ok);
        Assert.True(test.Settings.Set("loyalty.rupeesPerPoint", 100, TestData.Owner).Ok);
        test.Settings.Reload();

        var input = TestData.Cart(rxProduct, qty: 2, customerId: buyer, doctorId: doctor);
        input.Lines.Add(new SaleLineInput { ProductId = regularProduct, Unit = "base", Quantity = 1 });
        var sale = Post(test, input);

        using var connection = test.Database.Open();
        var rows = test.Database.Query<SaleSnapshot>(connection, @"
SELECT product_id AS productId, is_prescription_at_sale AS isPrescriptionAtSale,
       tax_paisa_at_sale AS taxPaisaAtSale, net_rx_value_paisa AS netRxValuePaisa,
       doctor_points_centi AS doctorPointsCenti, line_total_paisa AS lineTotalPaisa,
       discount_paisa AS discountPaisa
FROM sale_items WHERE sale_id = @saleId ORDER BY id;", new { saleId = sale.SaleId });
        var rx = Assert.Single(rows.Where(row => row.ProductId == rxProduct));
        var regular = Assert.Single(rows.Where(row => row.ProductId == regularProduct));

        Assert.True(rx.IsPrescriptionAtSale);
        Assert.Equal(60000L, rx.NetRxValuePaisa); // two Rs 300 Rx units
        Assert.Equal(600L, rx.DoctorPointsCenti);  // 6.00 Doctor points
        Assert.False(regular.IsPrescriptionAtSale);
        Assert.Equal(0L, regular.NetRxValuePaisa);
        Assert.Equal(0L, regular.DoctorPointsCenti);
        Assert.Equal(1L, Scalar(test, "SELECT COUNT(*) FROM doctor_points_ledger WHERE event_type = 'sale' AND sale_id = @saleId;",
            new { saleId = sale.SaleId }));
        Assert.Equal(600L, Scalar(test, "SELECT SUM(points_centi) FROM doctor_points_ledger WHERE event_type = 'sale' AND sale_id = @saleId;",
            new { saleId = sale.SaleId }));

        // Buyer loyalty remains its own ledger/account. Doctor attribution never credits the Doctor's
        // customer-loyalty points, even though this bill records both people.
        Assert.Equal(9L, Scalar(test, "SELECT loyalty_points FROM customers WHERE id = @id;", new { id = buyer }));
        Assert.Equal(0L, Scalar(test, "SELECT loyalty_points FROM customers WHERE id = @id;", new { id = doctor }));
    }

    [Fact]
    public void NormalCustomerCannotBePostedAsTheBillDoctor()
    {
        using var test = new TestDatabase();
        var product = TestData.AddProduct(test);
        var ordinaryCustomer = TestData.AddCustomer(test, name: "Ordinary customer", phone: null, category: "normal");
        var input = TestData.Cart(product, doctorId: ordinaryCustomer);

        var result = TestData.Sales(test).Create(input, TestData.Owner);

        Assert.False(result.Ok);
        Assert.Contains("doctor list", result.Error ?? string.Empty);
        Assert.Equal(0L, Scalar(test, "SELECT COUNT(*) FROM sales;"));
    }

    [Fact]
    public void RxNetValueExcludesAllocatedTaxAndExtraDiscountWithoutRewritingSaleItemTotal()
    {
        using var test = new TestDatabase();
        Assert.True(test.Settings.Set("bill.roundMode", "none", TestData.Owner).Ok);
        Assert.True(test.Settings.Set("tax.enabled", true, TestData.Owner).Ok);
        Assert.True(test.Settings.Set("tax.percent", 10, TestData.Owner).Ok);
        test.Settings.Reload();

        var allowance = new PricingAllowanceService(test.Database, test.Audit, test.Log).ForUser(TestData.Owner);
        allowance.ExtraDiscount = true;
        allowance.ExtraLimitPaisa = 1000;
        Assert.True(new PricingAllowanceService(test.Database, test.Audit, test.Log)
            .Save(TestData.Owner, allowance).Ok);

        var product = AddPrescriptionProduct(test);
        var doctor = TestData.AddCustomer(test, name: "Dr. Amina", phone: null, category: "doctor");
        var input = TestData.Cart(product, doctorId: doctor);
        input.ExtraDiscountPaisa = 1000;
        var sale = Post(test, input);

        var snapshot = test.Database.Read(connection => test.Database.QuerySingle<SaleSnapshot>(connection, @"
SELECT product_id AS productId, is_prescription_at_sale AS isPrescriptionAtSale,
       tax_paisa_at_sale AS taxPaisaAtSale, net_rx_value_paisa AS netRxValuePaisa,
       doctor_points_centi AS doctorPointsCenti, line_total_paisa AS lineTotalPaisa,
       discount_paisa AS discountPaisa
FROM sale_items WHERE sale_id = @saleId;", new { saleId = sale.SaleId }));

        Assert.NotNull(snapshot);
        Assert.Equal(32000L, sale.TotalPaisa);                 // Rs 300 + Rs 30 tax - Rs 10 Extra Discount
        Assert.Equal(33000L, snapshot!.LineTotalPaisa);         // historical item total stays untouched by Extra Discount
        Assert.Equal(0L, snapshot.DiscountPaisa);
        Assert.Equal(3000L, snapshot.TaxPaisaAtSale);
        Assert.Equal(29000L, snapshot.NetRxValuePaisa);         // 330 - 30 tax - 10 Extra Discount
        Assert.Equal(290L, snapshot.DoctorPointsCenti);         // 2.90 points
    }

    [Fact]
    public void PartialReturnsReverseTheOriginalSnapshotOnce_AndMonthlyActivityCarriesTheLedgerBalance()
    {
        using var test = new TestDatabase();
        var product = AddPrescriptionProduct(test);
        var doctor = TestData.AddCustomer(test, name: "Dr. Bilal", phone: null, category: "doctor");
        var sale = Post(test, TestData.Cart(product, qty: 4, doctorId: doctor));
        Assert.Equal(1200L, Scalar(test,
            "SELECT SUM(points_centi) FROM doctor_points_ledger WHERE sale_id = @saleId AND event_type = 'sale';",
            new { saleId = sale.SaleId }));

        var returns = TestData.Returns(test);
        var first = returns.Create(TestData.Return(sale, 1), TestData.Owner);
        Assert.True(first.Ok, first.Error);
        var second = returns.Create(TestData.Return(sale, 3), TestData.Owner);
        Assert.True(second.Ok, second.Error);

        Assert.Equal(0L, Scalar(test,
            "SELECT SUM(points_centi) FROM doctor_points_ledger WHERE sale_item_id = @saleItemId;",
            new { saleItemId = TestData.SaleItemIdOf(sale) }));
        Assert.Equal(0L, Scalar(test,
            "SELECT SUM(net_rx_value_paisa) FROM doctor_points_ledger WHERE sale_item_id = @saleItemId;",
            new { saleItemId = TestData.SaleItemIdOf(sale) }));
        Assert.Equal(2L, Scalar(test,
            "SELECT COUNT(*) FROM doctor_points_ledger WHERE sale_item_id = @saleItemId AND event_type = 'return';",
            new { saleItemId = TestData.SaleItemIdOf(sale) }));

        var today = DateTime.ParseExact(Clock.Today(), "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var report = Points(test).MonthlyActivity(TestData.Owner, today.Year, today.Month);
        Assert.True(report.Ok, report.Error);
        var row = Assert.Single(report.Value!.Where(item => item.DoctorId == doctor));
        Assert.Equal(120000L, row.EligibleNetValuePaisa);
        Assert.Equal(120000L, row.ReversedNetRxValuePaisa);
        Assert.Equal(1200L, row.AccruedPointsCenti);
        Assert.Equal(1200L, row.ReversedPointsCenti);
        Assert.Equal(0L, row.MonthNetPointsCenti);
        Assert.Equal(0L, row.BalancePointsCenti);
    }

    [Fact]
    public void OwnerApprovesAndPaysCashAndOnlineMilestones_AndLaterReturnsCanMakeBalanceNegative()
    {
        using var test = new TestDatabase();
        var product = AddPrescriptionProduct(test, costPaisa: 10000, retailPaisa: 5_000_000);
        var doctor = TestData.AddCustomer(test, name: "Dr. Hira", phone: null, category: "doctor");
        var points = Points(test);
        var firstSale = Post(test, TestData.Cart(product, doctorId: doctor));

        var firstQueue = points.ListBonuses(TestData.Owner);
        Assert.True(firstQueue.Ok, firstQueue.Error);
        var firstBonus = Assert.Single(firstQueue.Value!);
        Assert.Equal("pending", firstBonus.Status);
        Assert.False(points.PayBonus(TestData.Owner, firstBonus.Id, "cash").Ok); // approval is required

        var manager = TestData.AddUser(test, "manager");
        var permissions = TestData.Permissions(test);
        Assert.True(permissions.Set(TestData.Owner, manager.Id, Modules.Customers, true).Ok);
        Assert.True(permissions.Set(TestData.Owner, manager.Id, Modules.Products, true).Ok);
        var nonOwnerApproval = points.ApproveBonus(manager, firstBonus.Id);
        Assert.False(nonOwnerApproval.Ok);
        Assert.Contains("Only the Owner", nonOwnerApproval.Error ?? string.Empty);

        Assert.Equal(50000L, Scalar(test, "SELECT SUM(points_centi) FROM doctor_points_ledger WHERE doctor_id = @id;",
            new { id = doctor }));

        Assert.True(points.ApproveBonus(TestData.Owner, firstBonus.Id).Ok);
        var cashPayment = points.PayBonus(TestData.Owner, firstBonus.Id, "cash");
        Assert.True(cashPayment.Ok, cashPayment.Error);
        Assert.Equal(0L, Scalar(test, "SELECT SUM(points_centi) FROM doctor_points_ledger WHERE doctor_id = @id;",
            new { id = doctor }));
        Assert.Equal(1L, Scalar(test,
            "SELECT COUNT(*) FROM expenses WHERE title = @title AND paid_method = 'cash' AND amount_paisa = 50000;",
            new { title = "Doctor bonus — Dr. Hira" }));

        // The paid row, payment and ledger debit are permanent facts.
        Assert.ThrowsAny<Exception>(() => test.Database.Tx(connection => test.Database.Execute(connection,
            "UPDATE doctor_bonuses SET paid_by_name = 'tampered' WHERE id = @id;", new { id = firstBonus.Id })));

        TestData.FundWallet(test, 50000, OnlineLedgerService.Easypaisa);
        var secondSale = Post(test, TestData.Cart(product, doctorId: doctor));
        var secondQueue = points.ListBonuses(TestData.Owner);
        Assert.True(secondQueue.Ok, secondQueue.Error);
        var secondBonus = Assert.Single(secondQueue.Value!.Where(row => row.Status == "pending"));
        Assert.NotEqual(firstBonus.Id, secondBonus.Id);
        Assert.True(points.ApproveBonus(TestData.Owner, secondBonus.Id).Ok);
        var onlinePayment = points.PayBonus(TestData.Owner, secondBonus.Id, "online", OnlineLedgerService.Easypaisa);
        Assert.True(onlinePayment.Ok, onlinePayment.Error);
        Assert.Equal(1L, Scalar(test, @"
SELECT COUNT(*) FROM online_entries
WHERE doctor_bonus_id = @bonusId AND expense_id IS NOT NULL AND direction = 'out'
  AND amount_paisa = 50000 AND tag = 'easypaisa';", new { bonusId = secondBonus.Id }));
        Assert.Equal(0L, Scalar(test, "SELECT SUM(points_centi) FROM doctor_points_ledger WHERE doctor_id = @id;",
            new { id = doctor }));

        var returned = TestData.Returns(test).Create(TestData.Return(firstSale, 1), TestData.Owner);
        Assert.True(returned.Ok, returned.Error);
        Assert.Equal(-50000L, Scalar(test, "SELECT SUM(points_centi) FROM doctor_points_ledger WHERE doctor_id = @id;",
            new { id = doctor }));
        Assert.Equal(2L, Scalar(test, "SELECT COUNT(*) FROM doctor_bonuses WHERE doctor_id = @id AND status = 'paid';",
            new { id = doctor }));

        // Future sales first offset the post-payout reversal; only the next 500-point threshold
        // creates a new pending milestone. Nothing is paid automatically.
        Post(test, TestData.Cart(product, doctorId: doctor));
        Assert.Equal(0L, Scalar(test, "SELECT SUM(points_centi) FROM doctor_points_ledger WHERE doctor_id = @id;",
            new { id = doctor }));
        Post(test, TestData.Cart(product, doctorId: doctor));
        Assert.Equal(50000L, Scalar(test, "SELECT SUM(points_centi) FROM doctor_points_ledger WHERE doctor_id = @id;",
            new { id = doctor }));
        var finalQueue = points.ListBonuses(TestData.Owner);
        Assert.True(finalQueue.Ok, finalQueue.Error);
        Assert.Equal(3, finalQueue.Value!.Count);
        Assert.Single(finalQueue.Value.Where(row => row.Status == "pending"));
        Assert.Equal("paid", finalQueue.Value.Single(row => row.Id == firstBonus.Id).Status);
        Assert.Equal("paid", finalQueue.Value.Single(row => row.Id == secondBonus.Id).Status);
        Assert.NotEqual(secondSale.SaleId, firstSale.SaleId);
    }

    [Fact]
    public void ApprovedBonusWaitsAfterReturnUntilFiveHundredPointsAreAvailable()
    {
        using var test = new TestDatabase();
        var product = AddPrescriptionProduct(test, costPaisa: 10000, retailPaisa: 2_500_000);
        var doctor = TestData.AddCustomer(test, name: "Dr. Omar", phone: null, category: "doctor");
        var points = Points(test);
        var sale = Post(test, TestData.Cart(product, qty: 2, doctorId: doctor)); // 500.00 points
        var queue = points.ListBonuses(TestData.Owner);
        Assert.True(queue.Ok, queue.Error);
        var bonus = Assert.Single(queue.Value!);

        var returned = TestData.Returns(test).Create(TestData.Return(sale, 1), TestData.Owner);
        Assert.True(returned.Ok, returned.Error);
        Assert.True(points.ApproveBonus(TestData.Owner, bonus.Id).Ok);
        var earlyPayment = points.PayBonus(TestData.Owner, bonus.Id, "online", OnlineLedgerService.Easypaisa);
        Assert.False(earlyPayment.Ok);
        Assert.Contains("250.00", earlyPayment.Error ?? string.Empty);
        Assert.Equal("approved", TextScalar(test, "SELECT status FROM doctor_bonuses WHERE id = @id;", new { id = bonus.Id }));
        Assert.Equal(0L, Scalar(test, "SELECT COUNT(*) FROM doctor_bonus_payments WHERE bonus_id = @id;", new { id = bonus.Id }));

        TestData.FundWallet(test, 50000, OnlineLedgerService.Easypaisa);
        Post(test, TestData.Cart(product, doctorId: doctor)); // new 250 points restore the live balance to 500
        Assert.Equal(50000L, Scalar(test, "SELECT SUM(points_centi) FROM doctor_points_ledger WHERE doctor_id = @id;",
            new { id = doctor }));
        var paid = points.PayBonus(TestData.Owner, bonus.Id, "online", OnlineLedgerService.Easypaisa);
        Assert.True(paid.Ok, paid.Error);
        Assert.Equal(0L, Scalar(test, "SELECT SUM(points_centi) FROM doctor_points_ledger WHERE doctor_id = @id;",
            new { id = doctor }));
        Assert.Equal("paid", TextScalar(test, "SELECT status FROM doctor_bonuses WHERE id = @id;", new { id = bonus.Id }));
    }
}
