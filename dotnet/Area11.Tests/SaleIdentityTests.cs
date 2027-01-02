using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// Portion 3 (حصہ ۳) on the counter bill: one logical bill - one durable identity.
///
/// The owner's rule behind it: a lost answer must never charge the customer twice. The bill is the
/// one write where a repeat costs the shop both stock and money, so these facts pin:
///   1. the same identity twice saves ONE bill and hands the first one back;
///   2. a content change under the same identity is refused, never silently written;
///   3. a bill without an identity still works exactly as before (the import/tests path);
///   4. an interrupted identity is refused until the owner verifies it;
///   5. the identity row and the bill commit together - never a committed bill with a pending id.
/// </summary>
public sealed class SaleIdentityTests
{
    [Fact]
    public void TheSameIdentitySavesOneBillAndReplaysIt()
    {
        using var test = new TestDatabase();
        var fixture = Fixture(test);
        var id = Guid.NewGuid().ToString("N");

        var first = fixture.Sales.Create(One(fixture.Product), TestData.Owner, id);
        var second = fixture.Sales.Create(One(fixture.Product), TestData.Owner, id);

        Assert.True(first.Ok, first.Error);
        Assert.True(second.Ok, second.Error);

        // The second call is a replay of the SAME bill, not a new one.
        Assert.Equal(first.Value!.SaleId, second.Value!.SaleId);
        Assert.Equal(first.Value.Code, second.Value.Code);
        Assert.Contains(second.Warnings, warning => warning.Contains("already saved earlier", StringComparison.OrdinalIgnoreCase));

        Assert.Equal(1L, Count(test, "SELECT COUNT(1) FROM sales;"));
        Assert.Equal(1L, Count(test, "SELECT COUNT(1) FROM sale_items;"));
    }

    [Fact]
    public void ChangedContentUnderTheSameIdentityIsRefused()
    {
        using var test = new TestDatabase();
        var fixture = Fixture(test);
        var id = Guid.NewGuid().ToString("N");

        Assert.True(fixture.Sales.Create(One(fixture.Product, qty: 1), TestData.Owner, id).Ok);

        // Same identity, different content: this is a different bill pretending to be the old one.
        var changed = fixture.Sales.Create(One(fixture.Product, qty: 2), TestData.Owner, id);

        Assert.False(changed.Ok);
        Assert.False(changed.NoCommitConfirmed); // nothing was written, and Core says so
        Assert.Equal(1L, Count(test, "SELECT COUNT(1) FROM sales;"));
    }

    [Fact]
    public void ABillWithoutAnIdentityStillSaves()
    {
        using var test = new TestDatabase();
        var fixture = Fixture(test);

        var plain = fixture.Sales.Create(One(fixture.Product), TestData.Owner);

        Assert.True(plain.Ok, plain.Error);
        Assert.Equal(1L, Count(test, "SELECT COUNT(1) FROM sales;"));
        Assert.Equal(0L, Count(test, "SELECT COUNT(1) FROM operation_identity;"));
    }

    [Fact]
    public void AnInterruptedIdentityIsRefusedUntilTheOwnerVerifies()
    {
        using var test = new TestDatabase();
        var fixture = Fixture(test);
        var id = Guid.NewGuid().ToString("N");

        // A pending row, then an app start marks it unknown - exactly what a crash leaves behind.
        var billInput = One(fixture.Product);
        var begin = fixture.Identity.BeginComposed(id, OperationIdentityService.OperationSaleCreate,
            Content(billInput), "interrupted bill");
        Assert.Equal(OperationIdentityBeginKind.Proceed, begin.Kind);
        Assert.Equal(1, fixture.Identity.MarkInterrupted());

        var refused = fixture.Sales.Create(billInput, TestData.Owner, id);

        Assert.False(refused.Ok);
        Assert.False(refused.NoCommitConfirmed);
        Assert.Contains("interrupted", refused.Error);
        Assert.Equal(0L, Count(test, "SELECT COUNT(1) FROM sales;"));

        // The owner verifies and says the bill is NOT there. That closes the row as failed, and the
        // SAME identity may then be used once more - the one safe retry the whole design keeps.
        var resolved = fixture.Identity.ResolveVerified(TestData.Owner, id, present: false);
        Assert.True(resolved.Ok, resolved.Error);

        var retried = fixture.Sales.Create(billInput, TestData.Owner, id);
        Assert.True(retried.Ok, retried.Error);
        Assert.Equal(1L, Count(test, "SELECT COUNT(1) FROM sales;"));
    }

    [Fact]
    public void AStalePendingIdentityDoesNotLockTheCounter()
    {
        using var test = new TestDatabase();
        var fixture = Fixture(test);
        var id = Guid.NewGuid().ToString("N");

        // A crash so quick that the startup sweep never ran: only the pending row survived.
        // Its content is the bill's own - exactly what the crashed attempt would have written.
        var billInput = One(fixture.Product);
        var begin = fixture.Identity.BeginComposed(id, OperationIdentityService.OperationSaleCreate,
            Content(billInput), "left behind");
        Assert.Equal(OperationIdentityBeginKind.Proceed, begin.Kind);

        // The counter must still bill, and the same id is safe to use because nothing was written.
        var bill = fixture.Sales.Create(billInput, TestData.Owner, id);

        Assert.True(bill.Ok, bill.Error);
        Assert.Equal(1L, Count(test, "SELECT COUNT(1) FROM sales;"));
        Assert.Equal("committed", Scalar(test,
            "SELECT status FROM operation_identity WHERE operation_id = @id;", id));
    }

    [Fact]
    public void TheIdentityAndTheBillCommitTogether()
    {
        using var test = new TestDatabase();
        var fixture = Fixture(test);
        var id = Guid.NewGuid().ToString("N");

        var saved = fixture.Sales.Create(One(fixture.Product), TestData.Owner, id);

        Assert.True(saved.Ok, saved.Error);
        Assert.Equal("committed", Scalar(test,
            "SELECT status FROM operation_identity WHERE operation_id = @id;", id));
        Assert.Contains(saved.Value!.Code, Scalar(test,
            "SELECT result_json FROM operation_identity WHERE operation_id = @id;", id));

        // A bill that fails inside its transaction must close its identity as failed - never leave
        // it pending (which would block the retry) and never mark it committed (which would lie).
        // Selling more than the shelf holds is a real, controlled failure: the stock rule refuses.
        var other = Guid.NewGuid().ToString("N");
        var refused = fixture.Sales.Create(One(fixture.Product, qty: 200), TestData.Owner, other);
        Assert.False(refused.Ok);
        Assert.True(refused.NoCommitConfirmed); // the rule proved nothing was written
        Assert.Equal("failed", Scalar(test,
            "SELECT status FROM operation_identity WHERE operation_id = @id;", other));
        Assert.Equal(1L, Count(test, "SELECT COUNT(1) FROM sales;"));
    }

    // ------------------------------ helpers ------------------------------

    private static SaleInput One(int productId, int qty = 1) => new()
    {
        RetailDiscountConfirmed = true,
        PaymentMethod = "cash",
        Lines = new List<SaleLineInput>
        {
            new() { ProductId = productId, Unit = "base", Quantity = qty }
        }
    };

    /// <summary>
    /// The same canonical content the bill service binds to an identity. Kept here rather than
    /// shared so the test fails if either side is silently changed.
    /// </summary>
    private static string Content(SaleInput input) =>
        System.Text.Json.JsonSerializer.Serialize(new
        {
            customerId = input.CustomerId,
            doctorId = input.DoctorId,
            paymentMethod = input.PaymentMethod,
            paymentPlanIsExplicit = input.PaymentPlanIsExplicit,
            onlineWalletTag = input.OnlineWalletTag,
            onlineTransactionRef = input.OnlineTransactionRef,
            discountBasis = input.DiscountBasis,
            discountPercent = input.DiscountPercent,
            extraDiscountPaisa = input.ExtraDiscountPaisa,
            redeemPoints = input.RedeemPoints,
            useSpecialRate = input.UseSpecialRate,
            lines = (input.Lines ?? new List<SaleLineInput>()).Select(line => new
            {
                line.ProductId,
                line.BinId,
                line.Unit,
                line.Quantity,
                line.UnitPricePaisa,
                line.PricingMode,
                line.DiscountBasis,
                line.LineDiscountPercent
            }),
            payments = (input.Payments ?? new List<SalePaymentInput>()).Select(part => new
            {
                part.Method,
                part.AmountPaisa,
                part.Tag,
                part.TransactionRef
            })
        }, Json.WriterOptions);

    private static (SaleService Sales, OperationIdentityService Identity, int Product) Fixture(TestDatabase test)
    {
        TestData.EnsureDrawerOpen(test);
        var permissions = new PermissionService(test.Database, test.Log, test.Audit);
        var identity = new OperationIdentityService(test.Database, test.Audit, test.Log);
        var sales = new SaleService(test.Database, test.Audit, new NumberingService(test.Settings),
            test.Settings, permissions, test.Log, identity);
        return (sales, identity, TestData.AddProduct(test, costPaisa: 20000, retailPaisa: 30000));
    }

    private static long Count(TestDatabase test, string sql)
    {
        using var connection = test.Database.Open();
        return Convert.ToInt64(test.Database.Scalar(connection, sql) ?? 0);
    }

    private static string? Scalar(TestDatabase test, string sql, string id)
    {
        using var connection = test.Database.Open();
        return test.Database.Scalar(connection, sql, new { id })?.ToString();
    }
}
