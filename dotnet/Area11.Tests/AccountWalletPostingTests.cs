using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

public sealed class AccountWalletPostingTests
{
    private static long Rows(TestDatabase t, string sql) => t.Database.Read(c => Convert.ToInt64(t.Database.Scalar(c, sql)));
    private static long Balance(TestDatabase t, string tag) => t.Database.Read(c =>
        new OnlineLedgerService(t.Database, t.Audit, t.Log).BalancePaisa(c, tag));

    [Fact]
    public void CollectionAndSupplierPaymentUseTheChosenShopWalletOnceEach()
    {
        using var t = new TestDatabase(); var owner = TestData.Owner;
        var shifts = TestData.Shifts(t); Assert.True(shifts.Open(owner, 50000, "test").Ok);
        var customer = TestData.AddCustomer(t); var supplier = TestData.AddSupplier(t, openingPaisa: 30000);
        var identity = new OperationIdentityService(t.Database, t.Audit, t.Log);
        var customers = new CustomerLedgerService(t.Database, t.Audit, t.Settings, TestData.Permissions(t), t.Log, identity);
        var suppliers = new SupplierLedgerService(t.Database, t.Audit, new NumberingService(t.Settings), t.Settings, TestData.Permissions(t), t.Log, identity);
        var collectId = Guid.NewGuid().ToString("N"); var payId = Guid.NewGuid().ToString("N");
        var received = customers.Collect(owner, customer, 25000, "online", null, collectId, "shop-wallet");
        Assert.True(received.Ok, received.Error); Assert.Equal(-25000L, received.Value!.NewBalancePaisa);
        Assert.Equal(received.Value.PaymentId, customers.Collect(owner, customer, 25000, "online", null, collectId, "shop-wallet").Value!.PaymentId);
        Assert.False(customers.Collect(owner, customer, 25000, "online", null, collectId, "bank").Ok);
        var paid = suppliers.Pay(owner, supplier, 10000, "online", null, payId, "shop-wallet");
        Assert.True(paid.Ok, paid.Error); Assert.Equal(20000L, paid.Value!.NewBalancePaisa);
        Assert.Equal(paid.Value.PaymentId, suppliers.Pay(owner, supplier, 10000, "online", null, payId, "shop-wallet").Value!.PaymentId);
        Assert.False(suppliers.Pay(owner, supplier, 10000, "online", null, payId, "bank").Ok);
        Assert.Equal(2L, Rows(t, "SELECT COUNT(*) FROM payments"));
        Assert.Equal(1L, Rows(t, $"SELECT COUNT(*) FROM payments p JOIN online_entries e ON e.id=p.online_entry_id WHERE e.customer_id={customer} AND e.direction='in' AND p.id={received.Value.PaymentId}"));
        Assert.Equal(1L, Rows(t, $"SELECT COUNT(*) FROM online_entries WHERE supplier_id={supplier} AND direction='out'"));
        Assert.Equal(15000L, Balance(t, "shop-wallet")); Assert.Equal(0L, Balance(t, "bank"));
        Assert.Equal(50000L, shifts.Page(owner).Value!.Current!.ExpectedPaisa);
    }

    [Fact]
    public void SupplierWithoutCashAccessCanCorrectTheWalletButCannotReadItsBalance()
    {
        using var t = new TestDatabase(); var staff = TestData.Cashier(t); var permissions = TestData.Permissions(t);
        Assert.True(permissions.Set(TestData.Owner, staff.Id, Modules.Suppliers, true).Ok);
        Assert.True(permissions.Set(TestData.Owner, staff.Id, Modules.Cash, false).Ok);
        var supplier = TestData.AddSupplier(t); TestData.FundWallet(t, 12300, "small"); TestData.FundWallet(t, 30000, "large");
        var service = new SupplierLedgerService(t.Database, t.Audit, new NumberingService(t.Settings), t.Settings, permissions, t.Log,
            new OperationIdentityService(t.Database, t.Audit, t.Log));
        var request = Guid.NewGuid().ToString("N"); var refused = service.Pay(staff, supplier, 25000, "online", null, request, "small");
        Assert.False(refused.Ok); Assert.True(refused.NoCommitConfirmed); Assert.DoesNotContain("123", refused.Error!);
        Assert.Equal(0L, Rows(t, "SELECT COUNT(*) FROM payments")); Assert.Equal(12300L, Balance(t, "small"));
        Assert.Equal(0L, Rows(t, "SELECT balance_paisa FROM suppliers"));
        var paid = service.Pay(staff, supplier, 25000, "online", null, request, "large");
        Assert.True(paid.Ok, paid.Error); Assert.Equal(-25000L, paid.Value!.NewBalancePaisa);
        Assert.Equal(5000L, Balance(t, "large")); Assert.Equal(1L, Rows(t, "SELECT COUNT(*) FROM payments"));
    }
}
