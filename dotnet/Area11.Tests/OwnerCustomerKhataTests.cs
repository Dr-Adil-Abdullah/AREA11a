using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// Original point 12: the separately marked owner account can use the ordinary sale and khata
/// arithmetic, without entering ordinary customer lists or becoming a VIP price tier.
/// </summary>
public sealed class OwnerCustomerKhataTests
{
    private static void Execute(TestDatabase test, string sql, object? parameters = null) =>
        test.Database.Tx(connection => test.Database.Execute(connection, sql, parameters));

    private static long Number(TestDatabase test, string sql, object? parameters = null)
    {
        using var connection = test.Database.Open();
        return Convert.ToInt64(test.Database.Scalar(connection, sql, parameters) ?? 0L);
    }

    [Fact]
    public void ExplicitOwnerRouteIsIdempotentHiddenFromOrdinaryListsAndReadsFreshData()
    {
        using var test = new TestDatabase();
        var ordinaryId = TestData.AddCustomer(test, name: "Ordinary customer");
        var partners = TestData.Partners(test);
        var ledger = TestData.Ledger(test);

        var created = partners.EnsureOwnerCustomer(TestData.Owner);
        Assert.True(created.Ok, created.Error);
        Assert.True(created.Value!.IsOwner);
        Assert.Equal("normal", created.Value.Category);

        var again = partners.EnsureOwnerCustomer(TestData.Owner);
        Assert.True(again.Ok, again.Error);
        Assert.Equal(created.Value.Id, again.Value!.Id);
        Assert.Equal(1L, Number(test, "SELECT COUNT(1) FROM customers WHERE IFNULL(is_owner, 0) = 1;"));

        var partnerRows = partners.GetCustomers(actor: TestData.Owner);
        Assert.True(partnerRows.Ok, partnerRows.Error);
        Assert.DoesNotContain(partnerRows.Value!, row => row.Id == created.Value.Id);
        Assert.Contains(partnerRows.Value!, row => row.Id == ordinaryId);

        var ledgerRows = ledger.List(TestData.Owner);
        Assert.True(ledgerRows.Ok, ledgerRows.Error);
        Assert.DoesNotContain(ledgerRows.Value!, row => row.Id == created.Value.Id);
        Assert.Contains(ledgerRows.Value!, row => row.Id == ordinaryId);

        // A long-lived page must resolve the current row again, not trust its old display object.
        Execute(test, "UPDATE customers SET name='Fresh owner name', category='vip' WHERE id=@id;",
            new { id = created.Value.Id });
        var refreshed = partners.GetOwnerCustomer(TestData.Owner);
        Assert.True(refreshed.Ok, refreshed.Error);
        Assert.Equal(created.Value.Id, refreshed.Value!.Id);
        Assert.Equal("Fresh owner name", refreshed.Value.Name);
        Assert.Equal("normal", refreshed.Value.Category);
        Assert.True(refreshed.Value.IsOwner);

        var cashier = TestData.Cashier(test);
        Assert.False(partners.GetOwnerCustomer(cashier).Ok);
        Assert.False(partners.EnsureOwnerCustomer(cashier).Ok);
    }

    [Fact]
    public void OwnerCreditSaleUsesRetailAndTheOrdinaryLedgerReadsItBackAsMatching()
    {
        using var test = new TestDatabase();
        var owner = TestData.Partners(test).EnsureOwnerCustomer(TestData.Owner);
        Assert.True(owner.Ok, owner.Error);
        // This case concerns retail pricing and ledger reads, not the separate hard-zero limit rule.
        Execute(test, "UPDATE customers SET credit_limit_paisa=@limit WHERE id=@id;",
            new { id = owner.Value!.Id, limit = 1_000_000L });
        var productId = TestData.AddProduct(test, retailPaisa: 30000);
        Execute(test, "UPDATE products SET vip_paisa=25000 WHERE id=@id;", new { id = productId });
        // Simulate a legacy/stale category: the separate mark remains authoritative for pricing.
        Execute(test, "UPDATE customers SET category='vip' WHERE id=@id;", new { id = owner.Value!.Id });

        var input = TestData.Cart(productId, method: "credit", customerId: owner.Value.Id);
        input.UseSpecialRate = true;
        var sale = TestData.Sales(test).Create(input, TestData.Owner);

        Assert.True(sale.Ok, sale.Error);
        Assert.Equal(30000L, sale.Value!.TotalPaisa);
        Assert.Equal(30000L, Number(test,
            "SELECT total_paisa FROM sales WHERE id=@id;", new { id = sale.Value.SaleId }));
        Assert.Equal(30000L, Number(test,
            "SELECT balance_paisa FROM customers WHERE id=@id;", new { id = owner.Value.Id }));

        var page = TestData.Ledger(test).Page(TestData.Owner, owner.Value.Id);
        Assert.True(page.Ok, page.Error);
        Assert.True(page.Value!.Summary.IsOwner);
        Assert.Equal("normal", page.Value.Summary.Category);
        Assert.Equal(30000L, page.Value.StoredPaisa);
        Assert.Equal(30000L, page.Value.ExpectedPaisa);
        Assert.True(page.Value.BooksMatch, page.Value.BooksLabel);
        Assert.Single(page.Value.Lines);
        Assert.Equal("bill", page.Value.Lines[0].Kind);

        var reread = TestData.Partners(test).GetOwnerCustomer(TestData.Owner);
        Assert.True(reread.Ok, reread.Error);
        Assert.Equal(30000L, reread.Value!.BalancePaisa);
        Assert.Equal("normal", reread.Value.Category);
    }

    [Fact]
    public void NonOwnerCannotPostOrReadOrCollectOnTheMarkedAccount()
    {
        using var test = new TestDatabase();
        var partners = TestData.Partners(test);
        var owner = partners.EnsureOwnerCustomer(TestData.Owner);
        Assert.True(owner.Ok, owner.Error);
        var ownerId = owner.Value!.Id;
        var ledger = TestData.Ledger(test);
        TestData.EnsureDrawerOpen(test);

        var ownerCollection = ledger.Collect(TestData.Owner, ownerId, 10000, "cash", "owner khata test");
        Assert.True(ownerCollection.Ok, ownerCollection.Error);
        Assert.True(ledger.Page(TestData.Owner, ownerId).Ok);
        Assert.True(ledger.PaymentReceipt(TestData.Owner, ownerCollection.Value!.PaymentId).Ok);

        var cashier = TestData.Cashier(test);
        Assert.True(TestData.Permissions(test).Set(TestData.Owner, cashier.Id, Modules.Customers, true).Ok);
        Assert.False(partners.GetOwnerCustomer(cashier).Ok);
        Assert.False(partners.EnsureOwnerCustomer(cashier).Ok);
        Assert.False(partners.LoadCustomerEditForm(cashier, ownerId).Ok);
        Assert.False(ledger.Page(cashier, ownerId).Ok);
        Assert.False(ledger.Collect(cashier, ownerId, 1000, "cash", null).Ok);
        Assert.False(ledger.PaymentReceipt(cashier, ownerCollection.Value.PaymentId).Ok);

        var productId = TestData.AddProduct(test);
        var sale = TestData.Sales(test).Create(
            TestData.Cart(productId, method: "credit", customerId: ownerId), cashier);
        Assert.False(sale.Ok);
        Assert.Contains("Only the owner", sale.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);

        Assert.Equal(0L, Number(test, "SELECT COUNT(1) FROM sales;"));
        Assert.Equal(1L, Number(test, "SELECT COUNT(1) FROM payments WHERE customer_id=@id;", new { id = ownerId }));
        Assert.Equal(-10000L, Number(test, "SELECT balance_paisa FROM customers WHERE id=@id;", new { id = ownerId }));
    }

    [Fact]
    public void AStaleDoctorCategoryCannotTurnTheOwnerKhataIntoADoctor()
    {
        using var test = new TestDatabase();
        var owner = TestData.Partners(test).EnsureOwnerCustomer(TestData.Owner);
        Assert.True(owner.Ok, owner.Error);
        var ownerId = owner.Value!.Id;
        Execute(test, "UPDATE customers SET category='doctor' WHERE id=@id;", new { id = ownerId });

        var productId = TestData.AddProduct(test);
        var sale = TestData.Sales(test).Create(
            TestData.Cart(productId, doctorId: ownerId), TestData.Owner);

        Assert.False(sale.Ok);
        Assert.Contains("selected doctor", sale.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0L, Number(test, "SELECT COUNT(1) FROM sales;"));
    }

    [Fact]
    public void UnauthorizedParkedOwnerKhataKeepsItsRecoveryDraftAndCannotPost()
    {
        using var test = new TestDatabase();
        var owner = TestData.Partners(test).EnsureOwnerCustomer(TestData.Owner);
        Assert.True(owner.Ok, owner.Error);
        var ownerId = owner.Value!.Id;
        var productId = TestData.AddProduct(test);
        var held = TestData.Holds(test).Hold(
            TestData.Cart(productId, method: "cash", customerId: ownerId), TestData.Owner);
        Assert.True(held.Ok, held.Error);

        var cashier = TestData.Cashier(test);
        var holds = TestData.Holds(test);
        var parked = holds.List(TestData.Owner).Value!.Single();
        var resumed = holds.Resume(cashier, parked.Id);
        Assert.True(resumed.Ok, resumed.Error);
        Assert.Equal(ownerId, resumed.Value!.CustomerId);

        var recoveryId = resumed.Value.RecoveryDraftId;
        var drafts = TestData.Drafts(test);
        var opened = drafts.OpenSale(cashier, recoveryId);
        Assert.True(opened.Ok, opened.Error);
        Assert.Equal(ownerId, opened.Value!.CustomerId);

        // The UI refuses to reconstruct an account the cashier cannot resolve. The Core post gate
        // is still authoritative if a caller bypasses that screen guard.
        var post = drafts.PostSale(cashier, recoveryId);
        Assert.False(post.Ok);
        Assert.Contains("Only the owner", post.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.True(post.NoCommitConfirmed, post.Error);
        Assert.Equal(0L, Number(test, "SELECT COUNT(1) FROM sales;"));
        Assert.Equal(1L, Number(test,
            "SELECT CASE WHEN status='draft' THEN 1 ELSE 0 END FROM document_drafts WHERE id=@id;",
            new { id = recoveryId }));

        var stillSaved = drafts.OpenSale(TestData.Owner, recoveryId);
        Assert.True(stillSaved.Ok, stillSaved.Error);
        Assert.Equal(ownerId, stillSaved.Value!.CustomerId);
        Assert.Single(stillSaved.Value.Lines);
    }

    [Fact]
    public void OwnerCustomerIdSurvivesDraftSaveAndReload()
    {
        using var test = new TestDatabase();
        var owner = TestData.Partners(test).EnsureOwnerCustomer(TestData.Owner);
        Assert.True(owner.Ok, owner.Error);
        var productId = TestData.AddProduct(test);
        var drafts = TestData.Drafts(test);
        var input = TestData.Cart(productId, method: "credit", customerId: owner.Value!.Id);

        var saved = drafts.SaveSaleDraft(TestData.Owner, input);
        Assert.True(saved.Ok, saved.Error);
        var reopened = drafts.OpenSale(TestData.Owner, saved.Value!.Id);

        Assert.True(reopened.Ok, reopened.Error);
        Assert.Equal(owner.Value.Id, reopened.Value!.CustomerId);
        Assert.Equal(1L, Number(test,
            "SELECT CASE WHEN status='draft' THEN 1 ELSE 0 END FROM document_drafts WHERE id=@id;",
            new { id = saved.Value.Id }));
        Assert.Equal(0L, Number(test, "SELECT COUNT(1) FROM sales;"));
    }
}
