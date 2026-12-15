using Area11.Core.Data;
using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// Portion 4 (حصہ ۴) — durable identity on the five direct money routes. A write that never got a
/// verified outcome must never be silently repeated: the identity lives in the shop's database,
/// the result travels with it, and an interrupted request waits for the owner's verification.
/// Financial formulas, historical bills and already-committed identities are never rewritten.
/// </summary>
public sealed class OperationIdentityCashRoutesTests
{
    private static (TestDatabase Test, User Owner, OperationIdentityService Identity) Setup()
    {
        var test = new TestDatabase();
        var login = new AuthService(test.Database, test.Audit, test.Settings, test.Log)
            .Login("admin", "area11");
        Assert.True(login.Ok, login.Error);
        return (test, login.Value!, new OperationIdentityService(test.Database, test.Audit, test.Log));
    }

    private static (string Status, string? ResultJson) Row(TestDatabase test, string operationId)
    {
        using var connection = test.Database.Open();
        var row = test.Database.QuerySingle<OperationIdentity>(connection,
            "SELECT operation_id AS OperationId, shop_key AS ShopKey, operation AS Operation, " +
            "content_hash AS ContentHash, status AS Status, result_json AS ResultJson, " +
            "note AS Note, created_at AS CreatedAt, finished_at AS FinishedAt " +
            "FROM operation_identity WHERE operation_id = @id;", new { id = operationId });

        Assert.NotNull(row);
        return (row.Status, row.ResultJson);
    }

    private static long OperationIdentityRows(TestDatabase test, string operationId)
    {
        using var connection = test.Database.Open();
        return Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT COUNT(1) FROM operation_identity WHERE operation_id = @id;", new { id = operationId }) ?? 0L);
    }

    private static long CountRows(TestDatabase test, string sql)
    {
        using var connection = test.Database.Open();
        return Convert.ToInt64(test.Database.Scalar(connection, sql) ?? 0L);
    }

    private static long CountRows(TestDatabase test, string sql, object parameters)
    {
        using var connection = test.Database.Open();
        return Convert.ToInt64(test.Database.Scalar(connection, sql, parameters) ?? 0L);
    }

    private static ReturnService Returns(TestDatabase test, OperationIdentityService identity) =>
        new(test.Database, test.Audit, new NumberingService(test.Settings), test.Settings,
            new PermissionService(test.Database, test.Log, test.Audit), test.Log, identity);

    private static CustomerLedgerService Ledger(TestDatabase test, OperationIdentityService identity) =>
        new(test.Database, test.Audit, test.Settings,
            new PermissionService(test.Database, test.Log, test.Audit), test.Log, identity);

    private static SupplierLedgerService SupplierLedger(TestDatabase test, OperationIdentityService identity) =>
        new(test.Database, test.Audit, new NumberingService(test.Settings), test.Settings,
            new PermissionService(test.Database, test.Log, test.Audit), test.Log, identity);

    private static ExpenseService CashOut(TestDatabase test, OperationIdentityService identity) =>
        new(test.Database, test.Audit, test.Settings,
            new PermissionService(test.Database, test.Log, test.Audit), test.Log, identity);

    // ------------------------------------------------------------------ returns

    [Fact]
    public void ARepeatedReturnPress_ReplaysTheSavedReturn_WithoutDoublingIt()
    {
        var (test, owner, identity) = Setup();
        using (test)
        {
            var product = TestData.AddProduct(test, batchQty: 100);
            var sales = TestData.Sales(test);
            var sold = sales.Create(TestData.Cart(product, 5), owner);
            Assert.True(sold.Ok, sold.Error);

            var returns = Returns(test, identity);
            var input = TestData.Return(sold.Value!, 2);
            var first = returns.Create(input, owner, "op-return-replay-1");
            var second = returns.Create(input, owner, "op-return-replay-1");

            Assert.True(first.Ok, first.Error);
            Assert.True(second.Ok, second.Error);
            Assert.Equal(first.Value!.ReturnId, second.Value!.ReturnId);
            Assert.Equal(first.Value.Code, second.Value.Code);
            Assert.Contains(second.Value!.Warnings, warning => warning.Contains("not saved again", StringComparison.Ordinal));
            Assert.Equal(1, CountRows(test,
                "SELECT COUNT(1) FROM sale_returns WHERE code = @code;", new { code = first.Value.Code }));
            Assert.Equal(1, CountRows(test,
                "SELECT COUNT(1) FROM audit_logs WHERE action = 'return_create';"));
            Assert.Equal(97, CountRows(test,
                "SELECT CAST(qty_base AS INTEGER) FROM batches WHERE product_id = @id;", new { id = product }));
        }
    }

    [Fact]
    public void TheSameReturnIdentity_DifferentDetails_IsRefused_AndWritesNothing()
    {
        var (test, owner, identity) = Setup();
        using (test)
        {
            var product = TestData.AddProduct(test);
            var sales = TestData.Sales(test);
            var sold = sales.Create(TestData.Cart(product, 5), owner);
            Assert.True(sold.Ok, sold.Error);

            var returns = Returns(test, identity);
            Assert.True(returns.Create(TestData.Return(sold.Value!, 2), owner, "op-return-conflict-1").Ok);

            var refused = returns.Create(TestData.Return(sold.Value!, 3), owner, "op-return-conflict-1");

            Assert.False(refused.Ok);
            Assert.Equal(1, CountRows(test, "SELECT COUNT(1) FROM sale_returns;"));
            Assert.Equal("committed", Row(test, "op-return-conflict-1").Status);
        }
    }

    [Fact]
    public void AReturnThatOvershootsTheBill_RollsBack_MarksFailed_AndAFixedRetryProceeds()
    {
        var (test, owner, identity) = Setup();
        using (test)
        {
            var product = TestData.AddProduct(test);
            var sales = TestData.Sales(test);
            var sold = sales.Create(TestData.Cart(product, 5), owner);
            Assert.True(sold.Ok, sold.Error);

            var returns = Returns(test, identity);
            var overshoot = returns.Create(TestData.Return(sold.Value!, 999), owner, "op-return-fix-1");

            Assert.False(overshoot.Ok);
            Assert.Equal("failed", Row(test, "op-return-fix-1").Status);
            Assert.Equal(0, CountRows(test, "SELECT COUNT(1) FROM sale_returns;"));

            var fixedRetry = returns.Create(TestData.Return(sold.Value!, 1), owner, "op-return-fix-1");
            Assert.True(fixedRetry.Ok, fixedRetry.Error);
            Assert.Equal("committed", Row(test, "op-return-fix-1").Status);
            Assert.Equal(1, CountRows(test, "SELECT COUNT(1) FROM sale_returns;"));
        }
    }

    [Fact]
    public void AnInterruptedReturn_WaitsForVerification_ThenRetryIsAllowedWhenAbsent()
    {
        var (test, owner, identity) = Setup();
        using (test)
        {
            var product = TestData.AddProduct(test);
            var sales = TestData.Sales(test);
            var sold = sales.Create(TestData.Cart(product, 2), owner);
            Assert.True(sold.Ok, sold.Error);

            Assert.Equal(OperationIdentityBeginKind.Proceed,
                identity.BeginComposed("op-return-interrupted-1", OperationIdentityService.OperationReturnCreate,
                    "{\"saleId\":0}", "interrupted").Kind);
            Assert.Equal(1, identity.MarkInterrupted());

            var returns = Returns(test, identity);
            var blocked = returns.Create(TestData.Return(sold.Value!, 1), owner, "op-return-interrupted-1");
            Assert.False(blocked.Ok);
            Assert.True(blocked.NoCommitConfirmed);

            Assert.True(identity.ResolveVerified(owner, "op-return-interrupted-1", present: false).Ok);
            var retry = returns.Create(TestData.Return(sold.Value!, 1), owner, "op-return-interrupted-1");
            Assert.True(retry.Ok, retry.Error);
            Assert.Equal(1, CountRows(test, "SELECT COUNT(1) FROM sale_returns;"));
        }
    }

    [Fact]
    public void AVerifiedPresentReturn_IsClosedForever_NeverRetried()
    {
        var (test, owner, identity) = Setup();
        using (test)
        {
            var product = TestData.AddProduct(test);
            var sales = TestData.Sales(test);
            var sold = sales.Create(TestData.Cart(product, 1), owner);
            Assert.True(sold.Ok, sold.Error);

            Assert.Equal(OperationIdentityBeginKind.Proceed,
                identity.BeginComposed("op-return-present-1", OperationIdentityService.OperationReturnCreate,
                    "{\"saleId\":0}", "interrupted").Kind);
            Assert.Equal(1, identity.MarkInterrupted());
            Assert.True(identity.ResolveVerified(owner, "op-return-present-1", present: true).Ok);

            var returns = Returns(test, identity);
            var refused = returns.Create(TestData.Return(sold.Value!, 1), owner, "op-return-present-1");
            Assert.False(refused.Ok);
            Assert.Equal(0, CountRows(test, "SELECT COUNT(1) FROM sale_returns;"));
        }
    }

    // ------------------------------------------------------------------ customer collections

    [Fact]
    public void ARepeatedCollectionPress_ReplaysTheSameReceipt_WithoutCollectingTwice()
    {
        var (test, owner, identity) = Setup();
        using (test)
        {
            var product = TestData.AddProduct(test, retailPaisa: 30000);
            var customerId = TestData.AddCreditCustomer(test);
            var sales = TestData.Sales(test);
            var sold = sales.Create(TestData.Cart(product, 1, "credit", customerId: customerId), owner);
            Assert.True(sold.Ok, sold.Error);

            var ledger = Ledger(test, identity);
            var first = ledger.Collect(owner, customerId, 10000, "cash", null, "op-collection-replay-1");
            var second = ledger.Collect(owner, customerId, 10000, "cash", null, "op-collection-replay-1");

            Assert.True(first.Ok, first.Error);
            Assert.True(second.Ok, second.Error);
            Assert.Equal(first.Value!.PaymentId, second.Value!.PaymentId);
            Assert.Equal(first.Value.Code, second.Value.Code);
            Assert.Contains(second.Warnings, warning => warning.Contains("not received again", StringComparison.Ordinal));
            Assert.Equal(1, CountRows(test,
                "SELECT COUNT(1) FROM payments WHERE customer_id = @id;", new { id = customerId }));
            Assert.Equal(1, CountRows(test,
                "SELECT COUNT(1) FROM audit_logs WHERE action = 'customer_collect';"));
            Assert.Equal(20000, CountRows(test,
                "SELECT balance_paisa FROM customers WHERE id = @id;", new { id = customerId }));
        }
    }

    [Fact]
    public void ACollectionAboveTheBalance_RollsBack_MarksFailed_AndAFixedRetryProceeds()
    {
        var (test, owner, identity) = Setup();
        using (test)
        {
            var product = TestData.AddProduct(test, retailPaisa: 30000);
            var customerId = TestData.AddCreditCustomer(test);
            var sales = TestData.Sales(test);
            Assert.True(sales.Create(TestData.Cart(product, 1, "credit", customerId: customerId), owner).Ok);

            var ledger = Ledger(test, identity);

            // Part 5 (owner, 2026-12-06): a collection ABOVE the balance is no longer a refusal - it is
            // the customer's advance. What this test proves is the IDENTITY dance (refused -> marked
            // failed -> corrected retry -> committed), and that promise must not be lost with the old
            // rule. The refusal used here is one Part 5 introduced, and it happens INSIDE the
            // transaction (so the attempt is really marked failed): an online collection with no
            // wallet named.
            var refused = ledger.Collect(owner, customerId, 90000, "online", null, "op-collection-fix-1");

            Assert.False(refused.Ok);
            Assert.Equal("failed", Row(test, "op-collection-fix-1").Status);
            Assert.Equal(0, CountRows(test, "SELECT COUNT(1) FROM payments;"));

            var fixedRetry = ledger.Collect(owner, customerId, 10000, "cash", null, "op-collection-fix-1");
            Assert.True(fixedRetry.Ok, fixedRetry.Error);
            Assert.Equal("committed", Row(test, "op-collection-fix-1").Status);
            Assert.Equal(1, CountRows(test, "SELECT COUNT(1) FROM payments;"));
            Assert.Equal(20000, CountRows(test,
                "SELECT balance_paisa FROM customers WHERE id = @id;", new { id = customerId }));
        }
    }

    // ------------------------------------------------------------------ supplier payments

    [Fact]
    public void ARepeatedSupplierPaymentPress_ReplaysTheSameReceipt_WithoutPayingTwice()
    {
        var (test, owner, identity) = Setup();
        using (test)
        {
            TestData.EnsureDrawerOpen(test);
            var supplierId = TestData.AddSupplier(test, openingPaisa: 123000);

            var ledger = SupplierLedger(test, identity);
            var first = ledger.Pay(owner, supplierId, 50000, "cash", null, "op-payment-replay-1");
            var second = ledger.Pay(owner, supplierId, 50000, "cash", null, "op-payment-replay-1");

            Assert.True(first.Ok, first.Error);
            Assert.True(second.Ok, second.Error);
            Assert.Equal(first.Value!.PaymentId, second.Value!.PaymentId);
            Assert.Equal(first.Value.Code, second.Value.Code);
            Assert.Contains(second.Warnings, warning => warning.Contains("not paid again", StringComparison.Ordinal));
            Assert.Equal(1, CountRows(test,
                "SELECT COUNT(1) FROM payments WHERE supplier_id = @id;", new { id = supplierId }));
            Assert.Equal(1, CountRows(test,
                "SELECT COUNT(1) FROM audit_logs WHERE action = 'supplier_pay';"));
            Assert.Equal(73000, CountRows(test,
                "SELECT balance_paisa FROM suppliers WHERE id = @id;", new { id = supplierId }));
        }
    }

    [Fact]
    public void ASupplierPaymentAboveThePayable_RollsBack_MarksFailed_AndAFixedRetryProceeds()
    {
        var (test, owner, identity) = Setup();
        using (test)
        {
            TestData.EnsureDrawerOpen(test);
            var supplierId = TestData.AddSupplier(test, openingPaisa: 50000);

            var ledger = SupplierLedger(test, identity);

            // Same reason as the collection above: paying above the payable is now the supplier's
            // advance (spec 9.1.3). The refusal used here also happens inside the transaction: an
            // online payment from a wallet that holds nothing. That is a real cashier mistake - the
            // owner's own rule is that the wallet never goes below zero - and it marks the attempt
            // failed exactly like the old over-payment did.
            var refused = ledger.Pay(owner, supplierId, 90000, "online", null, "op-payment-fix-1");

            Assert.False(refused.Ok);
            Assert.Equal("failed", Row(test, "op-payment-fix-1").Status);
            Assert.Equal(0, CountRows(test, "SELECT COUNT(1) FROM payments;"));

            var fixedRetry = ledger.Pay(owner, supplierId, 20000, "cash", null, "op-payment-fix-1");
            Assert.True(fixedRetry.Ok, fixedRetry.Error);
            Assert.Equal("committed", Row(test, "op-payment-fix-1").Status);
            Assert.Equal(30000, CountRows(test,
                "SELECT balance_paisa FROM suppliers WHERE id = @id;", new { id = supplierId }));
        }
    }

    // ------------------------------------------------------------------ expenses and drawings

    [Fact]
    public void ARepeatedExpensePress_ReplaysTheSavedExpense_WithoutWritingTwice()
    {
        var (test, owner, identity) = Setup();
        using (test)
        {
            var cashOut = CashOut(test, identity);
            var input = new ExpenseInput { Category = "rent", Title = "August rent", AmountPaisa = 150000 };

            var first = cashOut.AddExpense(owner, input, "op-expense-replay-1");
            var second = cashOut.AddExpense(owner, input, "op-expense-replay-1");

            Assert.True(first.Ok, first.Error);
            Assert.True(second.Ok, second.Error);
            Assert.Equal(first.Value!.Id, second.Value!.Id);
            Assert.Contains("No shift", first.Value!.WarningText, StringComparison.OrdinalIgnoreCase);
            Assert.Contains(second.Value!.Warnings, warning => warning.Contains("not saved again", StringComparison.Ordinal));
            Assert.Contains(second.Value!.Warnings, warning => warning.Contains("drawer count", StringComparison.OrdinalIgnoreCase));
            Assert.Equal(1, CountRows(test, "SELECT COUNT(1) FROM expenses WHERE title = 'August rent';"));
            Assert.Equal(1, CountRows(test,
                "SELECT COUNT(1) FROM audit_logs WHERE action = 'expense';"));
        }
    }

    [Fact]
    public void AnExpenseWithUnknownCategory_NeverCreatesAnIdentityRow()
    {
        var (test, owner, identity) = Setup();
        using (test)
        {
            var cashOut = CashOut(test, identity);
            var result = cashOut.AddExpense(owner,
                new ExpenseInput { Category = "no-such-category", Title = "Ghost entry", AmountPaisa = 10000 },
                "op-expense-none-1");

            Assert.False(result.Ok);
            Assert.Equal(0, OperationIdentityRows(test, "op-expense-none-1"));
        }
    }

    [Fact]
    public void AnInvalidDrawing_NeverCreatesAnIdentityRow()
    {
        var (test, owner, identity) = Setup();
        using (test)
        {
            var cashOut = CashOut(test, identity);
            var result = cashOut.AddDrawing(owner,
                new DrawingInput { Type = "cash", AmountPaisa = 0 }, "op-drawing-none-1");

            Assert.False(result.Ok);
            Assert.Equal(0, OperationIdentityRows(test, "op-drawing-none-1"));
        }
    }

    [Fact]
    public void ARepeatedCashDrawingPress_ReplaysTheSavedDrawing_WithoutWritingTwice()
    {
        var (test, owner, identity) = Setup();
        using (test)
        {
            var cashOut = CashOut(test, identity);
            var input = new DrawingInput { Type = "cash", AmountPaisa = 200000 };

            var first = cashOut.AddDrawing(owner, input, "op-drawing-replay-1");
            var second = cashOut.AddDrawing(owner, input, "op-drawing-replay-1");

            Assert.True(first.Ok, first.Error);
            Assert.True(second.Ok, second.Error);
            Assert.Equal(first.Value!.Id, second.Value!.Id);
            Assert.Contains("No shift", first.Value!.WarningText, StringComparison.OrdinalIgnoreCase);
            Assert.Contains(second.Value!.Warnings, warning => warning.Contains("not recorded again", StringComparison.Ordinal));
            Assert.Contains(second.Value!.Warnings, warning => warning.Contains("drawer count", StringComparison.OrdinalIgnoreCase));
            Assert.Equal(1, CountRows(test, "SELECT COUNT(1) FROM owner_drawings WHERE type = 'cash';"));
            Assert.Equal(1, CountRows(test,
                "SELECT COUNT(1) FROM audit_logs WHERE action = 'owner_drawing';"));
        }
    }

    [Fact]
    public void AnInterruptedOwnerDrawing_WaitsForVerification_ThenRetryIsAllowed()
    {
        var (test, owner, identity) = Setup();
        using (test)
        {
            Assert.Equal(OperationIdentityBeginKind.Proceed,
                identity.BeginComposed("op-drawing-interrupted-1", OperationIdentityService.OperationDrawingCreate,
                    "{\"type\":\"cash\"}", "interrupted").Kind);
            Assert.Equal(1, identity.MarkInterrupted());

            var cashOut = CashOut(test, identity);
            var blocked = cashOut.AddDrawing(owner,
                new DrawingInput { Type = "cash", AmountPaisa = 100000 }, "op-drawing-interrupted-1");
            Assert.False(blocked.Ok);
            Assert.True(blocked.NoCommitConfirmed);

            Assert.True(identity.ResolveVerified(owner, "op-drawing-interrupted-1", present: false).Ok);
            var retry = cashOut.AddDrawing(owner,
                new DrawingInput { Type = "cash", AmountPaisa = 100000 }, "op-drawing-interrupted-1");
            Assert.True(retry.Ok, retry.Error);
            Assert.Equal(1, CountRows(test, "SELECT COUNT(1) FROM owner_drawings;"));
        }
    }

    [Fact]
    public void AGoodsDrawingThatExceedsStock_RollsBack_MarksFailed_AndAFixedRetryProceeds()
    {
        var (test, owner, identity) = Setup();
        using (test)
        {
            var product = TestData.AddProduct(test, batchQty: 5);

            var cashOut = CashOut(test, identity);
            var input = new DrawingInput { Type = "goods", ProductId = product, QtyEntered = 999, Unit = "unit" };
            var refused = cashOut.AddDrawing(owner, input, "op-goods-fix-1");

            Assert.False(refused.Ok);
            Assert.Equal("failed", Row(test, "op-goods-fix-1").Status);
            Assert.Equal(0, CountRows(test, "SELECT COUNT(1) FROM owner_drawings WHERE type = 'goods';"));

            input.QtyEntered = 2;
            var fixedRetry = cashOut.AddDrawing(owner, input, "op-goods-fix-1");
            Assert.True(fixedRetry.Ok, fixedRetry.Error);
            Assert.Equal("committed", Row(test, "op-goods-fix-1").Status);
            Assert.Equal(1, CountRows(test, "SELECT COUNT(1) FROM owner_drawings WHERE type = 'goods';"));
            Assert.Equal(1, CountRows(test,
                "SELECT COUNT(1) FROM stock_movements WHERE type = 'drawing' AND note LIKE '%B-1%';"));
        }
    }

    [Fact]
    public void ARepeatedGoodsDrawingPress_ReplaysTheSameEntry_WithoutTakingStockTwice()
    {
        var (test, owner, identity) = Setup();
        using (test)
        {
            var product = TestData.AddProduct(test, batchQty: 10);

            var cashOut = CashOut(test, identity);
            var input = new DrawingInput { Type = "goods", ProductId = product, QtyEntered = 2, Unit = "unit" };

            var first = cashOut.AddDrawing(owner, input, "op-goods-replay-1");
            var second = cashOut.AddDrawing(owner, input, "op-goods-replay-1");

            Assert.True(first.Ok, first.Error);
            Assert.True(second.Ok, second.Error);
            Assert.Equal(first.Value!.Id, second.Value!.Id);
            Assert.Equal(1, CountRows(test, "SELECT COUNT(1) FROM owner_drawings WHERE type = 'goods';"));
            Assert.Equal(1, CountRows(test,
                "SELECT COUNT(1) FROM stock_movements WHERE type = 'drawing';"));
            Assert.Equal(8, CountRows(test,
                "SELECT CAST(qty_base AS INTEGER) FROM batches WHERE product_id = @id;", new { id = product }));
        }
    }

    [Fact]
    public void ACashier_CannotStartAnOwnerDrawing_AndNoIdentityRowIsCreated()
    {
        var (test, owner, identity) = Setup();
        using (test)
        {
            var cashier = TestData.AddUser(test, "cashier");

            var cashOut = CashOut(test, identity);
            var result = cashOut.AddDrawing(cashier,
                new DrawingInput { Type = "cash", AmountPaisa = 10000 }, "op-drawing-cashier-1");

            Assert.False(result.Ok);
            Assert.Equal(0, OperationIdentityRows(test, "op-drawing-cashier-1"));
        }
    }
}
