using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>Linked, audited sale corrections and the default-deny dispute workflow.</summary>
public sealed class SaleExceptionTests
{
    [Fact]
    public void SaleSupervisorPermissionIsDefaultDenyAndIndependentOfManagerRole()
    {
        using var test = new TestDatabase();
        var manager = TestData.AddUser(test, "manager");
        var permissions = TestData.Permissions(test);

        Assert.False(permissions.Can(manager, Modules.SalesSupervisor));
        Assert.False(permissions.Can(manager, Modules.SalesVoidRequest));
        Assert.False(permissions.Can(manager, Modules.SalesVoidApproveSame));
        Assert.False(permissions.Can(manager, Modules.SalesVoidApproveLarge));
        Assert.False(permissions.Can(manager, Modules.SalesVoidApproveCross));
        Assert.False(permissions.Can(manager, Modules.SalesDisputeRaise));
        Assert.False(permissions.Can(manager, Modules.SalesDisputeResolve));
        foreach (var key in new[]
                 {
                     Modules.SalesSupervisor, Modules.SalesVoidRequest, Modules.SalesVoidApproveSame,
                     Modules.SalesVoidApproveLarge, Modules.SalesVoidApproveCross,
                     Modules.SalesDisputeRaise, Modules.SalesDisputeResolve
                 })
            Assert.True(permissions.Can(TestData.Owner, key));

        Grant(test, manager, Modules.SalesVoidApproveSame);
        Assert.True(permissions.Can(manager, Modules.SalesVoidApproveSame));
        Assert.False(permissions.Can(manager, Modules.SalesSupervisor));
        Grant(test, manager, Modules.SalesSupervisor);
        Assert.True(permissions.Can(manager, Modules.SalesSupervisor));

        var revoked = permissions.Set(TestData.Owner, manager.Id, Modules.SalesVoidApproveSame, false);
        Assert.True(revoked.Ok, revoked.Error);
        Assert.False(permissions.Can(manager, Modules.SalesVoidApproveSame));
        Assert.True(permissions.Can(manager, Modules.SalesSupervisor));
    }

    [Fact]
    public void SaleMakerCannotApproveOwnVoidEvenWithSupervisorPermissionAndNonManagerSupervisorCanApprove()
    {
        using var test = new TestDatabase();
        var customerId = TestData.AddCreditCustomer(test);
        var productId = TestData.AddProduct(test);
        var managerSeller = TestData.AddUser(test, "manager");
        var sale = CreditSale(test, productId, customerId, managerSeller);
        var requester = TestData.Cashier(test);
        Grant(test, requester, Modules.Sales);
        Grant(test, requester, Modules.SalesVoidRequest);
        Grant(test, managerSeller, Modules.SalesVoidApproveSame);
        var service = Exceptions(test);

        var request = service.RequestVoid(requester, sale.SaleId, "wrong_item", "The customer never received the bill.");
        Assert.True(request.Ok, request.Error);
        Assert.False(TestData.Permissions(test).Can(managerSeller, Modules.SalesSupervisor));

        var missingSupervisorGrant = service.ApproveVoid(managerSeller, request.Value!.RequestId);
        Assert.False(missingSupervisorGrant.Ok);
        Assert.Contains("Supervisor permission", missingSupervisorGrant.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, Count(test, "sale_void_approvals"));

        Grant(test, managerSeller, Modules.SalesSupervisor);
        var selfApproval = service.ApproveVoid(managerSeller, request.Value.RequestId);
        Assert.False(selfApproval.Ok);
        Assert.Contains("seller", selfApproval.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, Count(test, "sale_void_approvals"));

        var designatedCashier = TestData.Cashier(test);
        Grant(test, designatedCashier, Modules.Sales);
        Grant(test, designatedCashier, Modules.SalesSupervisor);
        Grant(test, designatedCashier, Modules.SalesVoidApproveSame);
        var approved = service.ApproveVoid(designatedCashier, request.Value.RequestId);
        Assert.True(approved.Ok, approved.Error);
        Assert.True(approved.Value!.IsFinalized);
        Assert.Equal("void", SaleStatus(test, sale.SaleId));
    }

    [Fact]
    public void DirectVoidOfAnUncollectedSaleDoesNotTouchBuyerPoints()
    {
        using var test = new TestDatabase();
        var customerId = TestData.AddCreditCustomer(test, phone: null);
        var productId = TestData.AddProduct(test);
        Assert.True(test.Settings.Set("loyalty.enabled", true, TestData.Owner).Ok);
        test.Settings.Reload();
        test.Database.Tx(connection => test.Database.Execute(connection,
            "UPDATE customers SET loyalty_points = 30 WHERE id = @id;", new { id = customerId }));

        var sale = CreditSale(test, productId, customerId);
        Assert.Equal(0L, sale.PaidPaisa);
        Assert.Equal(30, Points(test, customerId));

        ConfigureCashierAndManager(test, out var cashier, out var manager);
        var service = Exceptions(test);
        var request = service.RequestVoid(cashier, sale.SaleId, "wrong_item", "The unpaid bill was never delivered.");
        Assert.True(request.Ok, request.Error);
        var voided = service.ApproveVoid(manager, request.Value!.RequestId);

        Assert.True(voided.Ok, voided.Error);
        Assert.True(voided.Value!.IsFinalized);
        Assert.Equal("void", SaleStatus(test, sale.SaleId));
        Assert.Equal(30, Points(test, customerId));
    }

    [Fact]
    public void SameShiftUncollectedKhataVoidNeedsCashierRequestAndSupervisorApprovalAndReplays()
    {
        using var test = new TestDatabase();
        var customerId = TestData.AddCreditCustomer(test);
        var productId = TestData.AddProduct(test);
        var startingQty = Stock(test, productId);
        var sale = CreditSale(test, productId, customerId);
        var cashier = TestData.Cashier(test);
        var manager = TestData.AddUser(test, "manager");
        Grant(test, cashier, Modules.Sales);
        Grant(test, cashier, Modules.SalesVoidRequest);
        Grant(test, manager, Modules.SalesVoidApproveSame);
        Grant(test, manager, Modules.SalesSupervisor);
        var service = Exceptions(test);

        var request = service.RequestVoid(cashier, sale.SaleId, "wrong_item", "Customer never received this bill.", "void-request-same-1");
        Assert.True(request.Ok, request.Error);
        Assert.False(request.Value!.IsFinalized);
        var duplicate = service.RequestVoid(cashier, sale.SaleId, "wrong_item", "Customer never received this bill.", "void-request-same-2");
        Assert.True(duplicate.Ok, duplicate.Error);
        Assert.True(duplicate.Value!.IsReplay);
        Assert.Equal(request.Value.RequestId, duplicate.Value.RequestId);
        Assert.Equal(1, Count(test, "sale_void_requests"));

        var approved = service.ApproveVoid(manager, request.Value.RequestId);
        Assert.True(approved.Ok, approved.Error);
        Assert.True(approved.Value!.IsFinalized);
        Assert.Equal("void", approved.Value.ResultKind);
        Assert.Equal(startingQty, Stock(test, productId));
        Assert.Equal(0L, CustomerBalance(test, customerId));
        Assert.Equal("void", SaleStatus(test, sale.SaleId));
        Assert.Equal(1, Count(test, "sale_void_customer_adjustments"));
        Assert.Equal(1, Count(test, "sale_void_records"));

        var replay = service.ApproveVoid(manager, request.Value.RequestId);
        Assert.True(replay.Ok, replay.Error);
        Assert.True(replay.Value!.IsReplay);
        Assert.Equal(1, Count(test, "sale_void_records"));
        var requestReplay = service.RequestVoid(cashier, sale.SaleId, "other", "Retry after a lost response.", "void-request-same-3");
        Assert.True(requestReplay.Ok, requestReplay.Error);
        Assert.True(requestReplay.Value!.IsFinalized);
        Assert.True(requestReplay.Value.IsReplay);
        Assert.Equal(1, Count(test, "sale_void_requests"));

        var history = History(test).Search(TestData.Owner, new SaleHistoryFilter
        {
            From = "1900-01-01", To = Clock.Today()
        });
        Assert.True(history.Ok, history.Error);
        Assert.Equal("Void", Assert.Single(history.Value!.Rows).StatusLabel);
    }

    [Fact]
    public void TenThousandRupeesOrMoreNeedsDistinctOwnerAndSupervisorApprovals()
    {
        using var test = new TestDatabase();
        var customerId = TestData.AddCreditCustomer(test);
        var productId = TestData.AddProduct(test, costPaisa: 10_000, retailPaisa: 1_000_000);
        var cashier = TestData.Cashier(test);
        var sale = CreditSale(test, productId, customerId, cashier);
        Assert.True(sale.TotalPaisa >= SaleExceptionService.LargeVoidThresholdPaisa);
        var manager = TestData.AddUser(test, "manager");
        Grant(test, cashier, Modules.Sales);
        Grant(test, cashier, Modules.SalesVoidRequest);
        Grant(test, manager, Modules.SalesVoidApproveLarge);
        Grant(test, manager, Modules.SalesSupervisor);
        var service = Exceptions(test);
        var request = service.RequestVoid(cashier, sale.SaleId, "duplicate_bill", "Duplicate credit bill confirmed.");
        Assert.True(request.Ok, request.Error);

        var first = service.ApproveVoid(manager, request.Value!.RequestId);
        Assert.True(first.Ok, first.Error);
        Assert.False(first.Value!.IsFinalized);
        Assert.Equal("credit", SaleStatus(test, sale.SaleId));
        Assert.Equal(1, Count(test, "sale_void_approvals"));

        var second = service.ApproveVoid(TestData.Owner, request.Value.RequestId);
        Assert.True(second.Ok, second.Error);
        Assert.True(second.Value!.IsFinalized);
        Assert.Equal("void", SaleStatus(test, sale.SaleId));
        Assert.Equal(2, Count(test, "sale_void_approvals"));
    }

    [Fact]
    public void OldShiftVoidRequiresSupervisorPermissionInRequestAndOwnerApproval()
    {
        using var test = new TestDatabase();
        var customerId = TestData.AddCreditCustomer(test);
        var productId = TestData.AddProduct(test);
        var seller = TestData.Cashier(test);
        var sale = CreditSale(test, productId, customerId, seller);
        RotateOpenShift(test);
        var manager = TestData.AddUser(test, "manager");
        Grant(test, manager, Modules.SalesVoidRequest);
        // The owner already has every permission; direct owner permission grants are rejected.
        var service = Exceptions(test);

        var roleOnlyRequest = service.RequestVoid(manager, sale.SaleId, "mistake", "Manager title alone is not Supervisor permission.");
        Assert.False(roleOnlyRequest.Ok);
        Assert.Contains("Supervisor permission", roleOnlyRequest.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, Count(test, "sale_void_requests"));
        Grant(test, manager, Modules.SalesSupervisor);
        var request = service.RequestVoid(manager, sale.SaleId, "mistake", "This bill belongs to the previous shift.");
        Assert.True(request.Ok, request.Error);
        var pending = service.PendingVoidRequest(TestData.Owner, sale.SaleId);
        Assert.True(pending.Ok, pending.Error);
        Assert.Equal("cross", pending.Value!.ApprovalMode);
        Assert.Equal("old_shift", pending.Value.SourceClass);

        var wrongApprover = service.ApproveVoid(manager, request.Value!.RequestId);
        Assert.False(wrongApprover.Ok);
        Assert.Equal(0, Count(test, "sale_void_approvals"));
        var approved = service.ApproveVoid(TestData.Owner, request.Value.RequestId);
        Assert.True(approved.Ok, approved.Error);
        Assert.True(approved.Value!.IsFinalized);
        Assert.Equal("void", SaleStatus(test, sale.SaleId));
    }

    [Fact]
    public void PaidSaleCannotBeDirectlyVoidedAndIsReversedOnlyAfterFullReturnIsSettled()
    {
        using var test = new TestDatabase();
        var productId = TestData.AddProduct(test);
        var sale = TestData.Sales(test).Create(TestData.Cart(productId), TestData.Owner).Value!;
        var cashier = TestData.Cashier(test);
        var manager = TestData.AddUser(test, "manager");
        Grant(test, cashier, Modules.Sales);
        Grant(test, cashier, Modules.SalesVoidRequest);
        Grant(test, manager, Modules.SalesVoidApproveSame);
        Grant(test, manager, Modules.SalesSupervisor);
        var service = Exceptions(test);
        var request = service.RequestVoid(cashier, sale.SaleId, "mistake", "Cashier found a duplicate receipt.");
        Assert.True(request.Ok, request.Error);

        var refused = service.ApproveVoid(manager, request.Value!.RequestId);
        Assert.False(refused.Ok);
        Assert.Contains("Returns", refused.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("paid", SaleStatus(test, sale.SaleId));
        Assert.Equal(0, Count(test, "sale_void_approvals"));
        Assert.Equal(0, Count(test, "sale_void_records"));

        var returned = TestData.Returns(test).Create(TestData.Return(sale, 1), TestData.Owner);
        Assert.True(returned.Ok, returned.Error);
        var approved = service.ApproveVoid(manager, request.Value.RequestId);
        Assert.True(approved.Ok, approved.Error);
        Assert.True(approved.Value!.IsFinalized);
        Assert.Equal("reversed", SaleStatus(test, sale.SaleId));
        Assert.Equal(1, Count(test, "sale_void_return_links"));
        Assert.Equal(1, Count(test, "sale_void_records"));
        Assert.Equal(sale.PaidPaisa, ScalarLong(test, "SELECT paid_paisa FROM sales WHERE id=@id;", new { id = sale.SaleId }));
        Assert.Equal("Reversed", History(test).Open(TestData.Owner, sale.SaleId).Value!.Sale.StatusLabel);
    }

    [Fact]
    public void UnpaidVoidRefusesPriorPaymentOrReturnHistoryWithoutAddingAnApproval()
    {
        using (var paymentTest = new TestDatabase())
        {
            var customerId = TestData.AddCreditCustomer(paymentTest);
            var productId = TestData.AddProduct(paymentTest);
            var sale = CreditSale(paymentTest, productId, customerId);
            ConfigureCashierAndManager(paymentTest, out var cashier, out var manager);
            var service = Exceptions(paymentTest);
            var request = service.RequestVoid(cashier, sale.SaleId, "mistake", "A payment row is found on this bill.");
            Assert.True(request.Ok, request.Error);
            paymentTest.Database.Tx(connection => paymentTest.Database.Execute(connection, @"
INSERT INTO payments(date, method, amount_paisa, sale_id, customer_id, user_id, note)
VALUES(@at, 'cash', 1, @saleId, @customerId, 1, 'legacy payment mismatch');",
                new { at = Clock.Now(), saleId = sale.SaleId, customerId }));
            var refused = service.ApproveVoid(manager, request.Value!.RequestId);
            Assert.False(refused.Ok);
            Assert.Contains("payment row", refused.Error, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(0, Count(paymentTest, "sale_void_approvals"));
            Assert.Equal(0, Count(paymentTest, "sale_void_records"));
        }

        using (var returnTest = new TestDatabase())
        {
            var customerId = TestData.AddCreditCustomer(returnTest);
            var productId = TestData.AddProduct(returnTest);
            var sale = CreditSale(returnTest, productId, customerId);
            var returned = TestData.Return(sale, 1);
            returned.ConfirmCustomerKhataOffset = true;
            var returnResult = TestData.Returns(returnTest).Create(returned, TestData.Owner);
            Assert.True(returnResult.Ok, returnResult.Error);
            ConfigureCashierAndManager(returnTest, out var cashier, out var manager);
            var service = Exceptions(returnTest);
            var request = service.RequestVoid(cashier, sale.SaleId, "mistake", "This bill already has return history.");
            Assert.True(request.Ok, request.Error);
            var refused = service.ApproveVoid(manager, request.Value!.RequestId);
            Assert.False(refused.Ok);
            Assert.Contains("return history", refused.Error, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(0, Count(returnTest, "sale_void_approvals"));
            Assert.Equal(0, Count(returnTest, "sale_void_records"));
            Assert.Equal("credit", SaleStatus(returnTest, sale.SaleId));
        }
    }

    [Fact]
    public void PaidOnlineSaleNeedsAConfirmedWalletOutflowBeforeReversal()
    {
        using var test = new TestDatabase();
        var productId = TestData.AddProduct(test);
        var onlineInput = TestData.Cart(productId, method: "online");
        onlineInput.OnlineWalletTag = OnlineLedgerService.Easypaisa;
        var created = TestData.Sales(test).Create(onlineInput, TestData.Owner);
        Assert.True(created.Ok, created.Error);
        var sale = created.Value!;
        var input = TestData.Return(sale, 1);
        input.RefundMethod = "online";
        input.RefundTag = OnlineLedgerService.Easypaisa;
        var returns = TestData.Returns(test);
        var returnResult = returns.Create(input, TestData.Owner);
        Assert.True(returnResult.Ok, returnResult.Error);
        Assert.True(returnResult.Value!.OnlinePaisa > 0);
        Assert.Equal(returnResult.Value.OnlinePaisa, ScalarLong(test,
            "SELECT unsettled_paisa FROM sale_returns WHERE id=@id;", new { id = returnResult.Value.ReturnId }));
        Assert.Equal(0L, ScalarLong(test, "SELECT COUNT(1) FROM online_entries WHERE direction='out';", new { }));

        ConfigureCashierAndManager(test, out var cashier, out var manager);
        var service = Exceptions(test);
        var request = service.RequestVoid(cashier, sale.SaleId, "mistake", "The online sale was returned in full.");
        Assert.True(request.Ok, request.Error);
        var pending = service.ApproveVoid(manager, request.Value!.RequestId);
        Assert.False(pending.Ok);
        Assert.Contains("pending", pending.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, Count(test, "sale_void_approvals"));

        var paidOut = returns.WriteOnlineRefund(returnResult.Value.ReturnId, TestData.Owner, "refund-reference-1");
        Assert.True(paidOut.Ok, paidOut.Error);
        Assert.Equal(1L, ScalarLong(test, "SELECT COUNT(1) FROM online_entries WHERE direction='out';", new { }));
        Assert.Equal(2, Count(test, "online_entries"));
        var reversed = service.ApproveVoid(manager, request.Value.RequestId);
        Assert.True(reversed.Ok, reversed.Error);
        Assert.True(reversed.Value!.IsFinalized);
        Assert.Equal("reversed", SaleStatus(test, sale.SaleId));
        Assert.Equal(sale.PaidPaisa, ScalarLong(test, "SELECT paid_paisa FROM sales WHERE id=@id;", new { id = sale.SaleId }));
    }

    [Fact]
    public void ProvisionalReturnMustLinkToEverySaleLineBeforeTheBillCanBeReversed()
    {
        using var test = new TestDatabase();
        var productId = TestData.AddProduct(test);
        var customerId = TestData.AddCustomer(test, name: "Buyer", phone: null);
        var doctorId = TestData.AddCustomer(test, name: "Dr. Sana", phone: null, category: "doctor");
        Assert.True(test.Settings.Set("loyalty.enabled", true, TestData.Owner).Ok);
        Assert.True(test.Settings.Set("loyalty.rupeesPerPoint", 100, TestData.Owner).Ok);
        test.Settings.Reload();
        var startingQty = Stock(test, productId);
        var created = TestData.Sales(test).Create(
            TestData.Cart(productId, customerId: customerId, doctorId: doctorId), TestData.Owner);
        Assert.True(created.Ok, created.Error);
        var sale = created.Value!;
        Assert.Equal(3, Points(test, customerId));
        Assert.Equal(0, Points(test, doctorId));
        var provisional = TestData.Provisionals(test).Create(new ProvisionalInput
        {
            CustomerName = "Ali Raza",
            Reason = "Full return before the bill was found.",
            Lines = new List<ProvisionalLineInput>
            {
                new() { ProductId = productId, QtyEntered = 1, RatePaisa = sale.TotalPaisa, Unit = "tablet" }
            }
        }, TestData.Owner);
        Assert.True(provisional.Ok, provisional.Error);
        Assert.Equal(3, Points(test, customerId)); // an unlinked PR has no confirmed points owner yet.
        Assert.Equal(startingQty, Stock(test, productId));
        var linked = TestData.Provisionals(test).Link(provisional.Value!.Id, sale.Code, TestData.Owner);
        Assert.True(linked.Ok, linked.Error);
        Assert.Equal(0, Points(test, customerId));
        Assert.Equal(0, Points(test, doctorId));
        Assert.Equal(3L, ScalarLong(test,
            "SELECT loyalty_points_reversed FROM sales WHERE id = @id;", new { id = sale.SaleId }));
        Assert.Equal(startingQty, Stock(test, productId));

        ConfigureCashierAndManager(test, out var cashier, out var manager);
        var service = Exceptions(test);
        var request = service.RequestVoid(cashier, sale.SaleId, "mistake", "The whole bill was already returned as a linked PR.");
        Assert.True(request.Ok, request.Error);
        var reversed = service.ApproveVoid(manager, request.Value!.RequestId);
        Assert.True(reversed.Ok, reversed.Error);
        Assert.True(reversed.Value!.IsFinalized);
        Assert.Equal("reversed", SaleStatus(test, sale.SaleId));
        Assert.Equal(0, Points(test, customerId)); // final reversal links the PR; it must not reverse twice.
        Assert.Equal(0, Points(test, doctorId));
        Assert.Equal(1, Count(test, "sale_void_provisional_links"));
        Assert.Equal(0, Count(test, "sale_void_return_links"));
        Assert.Equal(startingQty, Stock(test, productId));
    }

    [Fact]
    public void ProvisionalReturnCreatedBeforeADisputeCannotBeAttachedToTheFrozenBill()
    {
        using var test = new TestDatabase();
        var customerId = TestData.AddCreditCustomer(test);
        var productId = TestData.AddProduct(test);
        var sale = CreditSale(test, productId, customerId);
        var provisional = TestData.Provisionals(test).Create(new ProvisionalInput
        {
            CustomerName = "Ali Raza",
            Reason = "No bill was available at the counter.",
            Lines = new List<ProvisionalLineInput>
            {
                new() { ProductId = productId, QtyEntered = 1, RatePaisa = sale.TotalPaisa, Unit = "tablet" }
            }
        }, TestData.Owner);
        Assert.True(provisional.Ok, provisional.Error);
        var cashier = TestData.Cashier(test);
        Grant(test, cashier, Modules.Sales);
        Grant(test, cashier, Modules.SalesDisputeRaise);
        var dispute = Exceptions(test).RaiseDispute(cashier, sale.SaleId, "not_received", "The customer disputes receipt of this bill.");
        Assert.True(dispute.Ok, dispute.Error);

        var link = TestData.Provisionals(test).Link(provisional.Value!.Id, sale.Code, TestData.Owner);
        Assert.False(link.Ok);
        Assert.Contains("DISPUTED", link.Error, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, Count(test, "provisional_return_allocations"));
        Assert.Equal("pending", test.Database.Read(connection => test.Database.QuerySingle<string>(connection,
            "SELECT status FROM provisional_returns WHERE id=@id;", new { id = provisional.Value.Id })));
    }

    [Fact]
    public void OpenDisputeFreezesOnlyItsSaleAndOwnerResolutionIsRequired()
    {
        using var test = new TestDatabase();
        var customerId = TestData.AddCreditCustomer(test);
        var productId = TestData.AddProduct(test, batchQty: 20);
        // Collections are allocated oldest first. Put an undisputed bill first so collecting its exact
        // balance proves a dispute does not freeze the customer's unrelated account history.
        var otherSale = CreditSale(test, productId, customerId);
        var sale = CreditSale(test, productId, customerId);
        var cashier = TestData.Cashier(test);
        var manager = TestData.AddUser(test, "manager");
        Grant(test, cashier, Modules.Sales);
        Grant(test, cashier, Modules.SalesDisputeRaise);
        Grant(test, manager, Modules.SalesDisputeRaise);
        Grant(test, manager, Modules.SalesDisputeResolve);
        var service = Exceptions(test);
        var originalBalance = CustomerBalance(test, customerId);

        var dispute = service.RaiseDispute(cashier, sale.SaleId, "wrong_total", "Customer says the bill total is wrong.");
        Assert.True(dispute.Ok, dispute.Error);
        var duplicate = service.RaiseDispute(cashier, sale.SaleId, "other", "Duplicate call after a lost response.");
        Assert.True(duplicate.Ok, duplicate.Error);
        Assert.Equal(dispute.Value!.Id, duplicate.Value.Id);
        var disputedHistory = History(test).Search(TestData.Owner, new SaleHistoryFilter
        {
            From = "1900-01-01", To = Clock.Today(), OnlyDisputed = true
        });
        Assert.True(disputedHistory.Ok, disputedHistory.Error);
        var disputedRow = Assert.Single(disputedHistory.Value!.Rows);
        Assert.Equal(sale.SaleId, disputedRow.Id);
        Assert.True(disputedRow.IsDisputed);
        Assert.Equal(sale.TotalPaisa, disputedRow.TotalPaisa);
        Assert.Equal(originalBalance, CustomerBalance(test, customerId));
        Assert.Equal("credit", SaleStatus(test, sale.SaleId));

        var note = service.AddDisputeNote(manager, dispute.Value.Id, SaleExceptionService.EvidenceKind, "Receipt photo checked by supervisor.");
        Assert.True(note.Ok, note.Error);
        Assert.Single(service.Dispute(TestData.Owner, sale.SaleId).Value!.Notes);

        var cashierResolve = service.ResolveDispute(cashier, dispute.Value.Id,
            SaleExceptionService.ResolutionValid, "Cashier cannot resolve.");
        Assert.False(cashierResolve.Ok);
        var managerResolve = service.ResolveDispute(manager, dispute.Value.Id,
            SaleExceptionService.ResolutionValid, "Manager cannot resolve.");
        Assert.False(managerResolve.Ok);

        var returns = TestData.Returns(test);
        Assert.False(returns.Lines(sale.SaleId, TestData.Owner).Ok);
        Assert.False(returns.Quote(TestData.Return(sale, 1), TestData.Owner).Ok);
        // Oldest-first allocation must span the earlier undisputed bill before it can reach
        // the disputed one; a single-bill amount would settle only the older bill.
        var collection = TestData.Ledger(test).Collect(TestData.Owner, customerId, originalBalance,
            "online", "Collect through old disputed bill", tag: OnlineLedgerService.Easypaisa);
        Assert.False(collection.Ok);
        Assert.Equal(originalBalance, CustomerBalance(test, customerId));

        // The other sale stays visible and usable; no customer-wide freeze is installed.
        Assert.True(returns.Lines(otherSale.SaleId, TestData.Owner).Ok);
        Assert.True(TestData.Ledger(test).Collect(TestData.Owner, customerId, otherSale.TotalPaisa,
            "online", "Collect the undisputed oldest bill", tag: OnlineLedgerService.Easypaisa).Ok);
    }

    [Fact]
    public void OwnerWriteoffIsNonCashAndDisputeEscalationRemainsOpen()
    {
        using var test = new TestDatabase();
        var customerId = TestData.AddCreditCustomer(test);
        var productId = TestData.AddProduct(test);
        var sale = CreditSale(test, productId, customerId);
        var service = Exceptions(test);
        var dispute = service.RaiseDispute(TestData.Owner, sale.SaleId, "payment_concern", "Payment was disputed by customer.");
        Assert.True(dispute.Ok, dispute.Error);

        var escalation = service.ResolveDispute(TestData.Owner, dispute.Value!.Id,
            SaleExceptionService.ResolutionEscalated, "Owner escalated for a second review.");
        Assert.True(escalation.Ok, escalation.Error);
        Assert.True(service.OpenDisputes(TestData.Owner).Value!.Any(item => item.Id == dispute.Value.Id));

        var writeoff = service.ResolveDispute(TestData.Owner, dispute.Value.Id,
            SaleExceptionService.ResolutionWriteoff, "Owner approved documented non-cash write-off.", 10_000);
        Assert.True(writeoff.Ok, writeoff.Error);
        Assert.Equal(sale.TotalPaisa - 10_000, CustomerBalance(test, customerId));
        Assert.Equal(0, Count(test, "payments"));
        Assert.Equal(0, Count(test, "online_entries"));
        Assert.Equal(1, Count(test, "customer_dispute_adjustments"));
        Assert.Empty(service.OpenDisputes(TestData.Owner).Value!);

        var ledger = TestData.Ledger(test).Page(TestData.Owner, customerId);
        Assert.True(ledger.Ok, ledger.Error);
        Assert.Contains(ledger.Value!.Lines, line => line.Kind == "dispute_writeoff" && line.CreditPaisa == 10_000);
    }

    [Fact]
    public void ThirtyDayDisputeNeedsDistinctSupervisorPermissionBeforeOwnerResolution()
    {
        using var test = new TestDatabase();
        var productId = TestData.AddProduct(test);
        var manager = TestData.AddUser(test, "manager");
        var sale = TestData.Sales(test).Create(TestData.Cart(productId), manager).Value!;
        var cashier = TestData.Cashier(test);
        Grant(test, cashier, Modules.Sales);
        Grant(test, cashier, Modules.SalesDisputeRaise);
        Grant(test, manager, Modules.SalesDisputeResolve);
        var justRaised = Exceptions(test).RaiseDispute(cashier, sale.SaleId, "wrong_item", "The customer reported a mismatch.");
        Assert.True(justRaised.Ok, justRaised.Error);
        var aged = Exceptions(test, () => TimeSource.Now.AddDays(31));
        var dispute = aged.Dispute(TestData.Owner, sale.SaleId);
        Assert.True(dispute.Ok, dispute.Error);
        Assert.True(dispute.Value!.Dispute.RequiresDualApproval);
        Assert.True(aged.ExceptionReport(TestData.Owner).Value!.Any(row => row.SaleId == sale.SaleId && row.IsProminent));

        var noSupervisorGrant = aged.ApproveOverdueDisputeResolution(manager, dispute.Value.Dispute.Id);
        Assert.False(noSupervisorGrant.Ok);
        Assert.Contains("Supervisor permission", noSupervisorGrant.Error, StringComparison.OrdinalIgnoreCase);
        var ownerBeforeSupervisor = aged.ResolveDispute(TestData.Owner, dispute.Value.Dispute.Id,
            SaleExceptionService.ResolutionValid, "Owner reviewed the evidence.");
        Assert.False(ownerBeforeSupervisor.Ok);
        Grant(test, manager, Modules.SalesSupervisor);
        var sellerSelfApproval = aged.ApproveOverdueDisputeResolution(manager, dispute.Value.Dispute.Id);
        Assert.False(sellerSelfApproval.Ok);
        Assert.Contains("seller", sellerSelfApproval.Error, StringComparison.OrdinalIgnoreCase);

        var designatedCashier = TestData.Cashier(test);
        Grant(test, designatedCashier, Modules.Sales);
        Grant(test, designatedCashier, Modules.SalesDisputeResolve);
        Grant(test, designatedCashier, Modules.SalesSupervisor);
        var approved = aged.ApproveOverdueDisputeResolution(designatedCashier, dispute.Value.Dispute.Id);
        Assert.True(approved.Ok, approved.Error);
        var detail = aged.Dispute(TestData.Owner, sale.SaleId);
        Assert.True(detail.Ok, detail.Error);
        Assert.Equal("Cashier", Assert.Single(detail.Value!.Approvals).ApprovedByName);
        Assert.Contains(aged.ExceptionReport(TestData.Owner).Value!, row => row.EventType == "dispute_approval");
        var resolved = aged.ResolveDispute(TestData.Owner, dispute.Value.Dispute.Id,
            SaleExceptionService.ResolutionValid, "Owner reviewed the evidence.");
        Assert.True(resolved.Ok, resolved.Error);
        Assert.Empty(aged.OpenDisputes(TestData.Owner).Value!);
    }

    [Fact]
    public void DisputedSaleVoidMustWaitUntilTheDisputeIsResolvedAndThenUsesOwnerApproval()
    {
        using var test = new TestDatabase();
        var customerId = TestData.AddCreditCustomer(test);
        var productId = TestData.AddProduct(test);
        var seller = TestData.Cashier(test);
        var sale = CreditSale(test, productId, customerId, seller);
        var manager = TestData.AddUser(test, "manager");
        Grant(test, manager, Modules.SalesVoidRequest);
        Grant(test, manager, Modules.SalesSupervisor);
        // Owner approval is already implicit; direct owner permission grants are rejected.
        var service = Exceptions(test);
        var dispute = service.RaiseDispute(TestData.Owner, sale.SaleId, "duplicate_bill", "Owner found duplicate bill evidence.");
        Assert.True(dispute.Ok, dispute.Error);

        var blocked = service.RequestVoid(manager, sale.SaleId, "duplicate_bill", "Attempt while the dispute remains open.");
        Assert.False(blocked.Ok);
        Assert.Equal(0, Count(test, "sale_void_requests"));

        var resolved = service.ResolveDispute(TestData.Owner, dispute.Value!.Id,
            SaleExceptionService.ResolutionValid, "Owner confirms the underlying bill is valid.");
        Assert.True(resolved.Ok, resolved.Error);
        var request = service.RequestVoid(manager, sale.SaleId, "duplicate_bill", "Resolved disputed-source bill needs Owner approval.");
        Assert.True(request.Ok, request.Error);
        var pending = service.PendingVoidRequest(TestData.Owner, sale.SaleId).Value!;
        Assert.Equal("disputed", pending.ApprovalMode);
        Assert.Equal("disputed", pending.SourceClass);
        var result = service.ApproveVoid(TestData.Owner, request.Value!.RequestId);
        Assert.True(result.Ok, result.Error);
        Assert.True(result.Value!.IsFinalized);
        Assert.Equal("void", SaleStatus(test, sale.SaleId));
    }

    private static void ConfigureCashierAndManager(TestDatabase test, out User cashier, out User manager)
    {
        cashier = TestData.Cashier(test);
        manager = TestData.AddUser(test, "manager");
        Grant(test, cashier, Modules.Sales);
        Grant(test, cashier, Modules.SalesVoidRequest);
        Grant(test, manager, Modules.SalesVoidApproveSame);
        Grant(test, manager, Modules.SalesSupervisor);
    }

    private static SaleResult CreditSale(TestDatabase test, int productId, int customerId, User? seller = null)
    {
        var created = TestData.Sales(test).Create(TestData.Cart(productId, method: "credit", customerId: customerId), seller ?? TestData.Owner);
        Assert.True(created.Ok, created.Error);
        return created.Value!;
    }

    private static SaleHistoryService History(TestDatabase test) =>
        new(test.Database,
            new ReceiptService(test.Database, test.Settings, test.Log, TestData.Permissions(test)),
            new ReturnReceiptService(test.Database, test.Settings, test.Log, TestData.Permissions(test)),
            test.Audit, TestData.Permissions(test), test.Log);

    private static SaleExceptionService Exceptions(TestDatabase test, Func<DateTime>? now = null) =>
        new(test.Database, test.Audit, TestData.Permissions(test), test.Log, now);

    private static void Grant(TestDatabase test, User target, string key)
    {
        var result = TestData.Permissions(test).Set(TestData.Owner, target.Id, key, true);
        Assert.True(result.Ok, result.Error);
    }

    private static double Stock(TestDatabase test, int productId) =>
        test.Database.Read(connection => test.Database.QuerySingle<double>(connection,
            "SELECT IFNULL(SUM(qty_base), 0) FROM batches WHERE product_id = @id;", new { id = productId }));

    private static long CustomerBalance(TestDatabase test, int customerId) =>
        test.Database.Read(connection => test.Database.QuerySingle<long>(connection,
            "SELECT balance_paisa FROM customers WHERE id = @id;", new { id = customerId }));

    private static int Points(TestDatabase test, int customerId) =>
        test.Database.Read(connection => test.Database.QuerySingle<int>(connection,
            "SELECT loyalty_points FROM customers WHERE id = @id;", new { id = customerId }));

    private static string SaleStatus(TestDatabase test, int saleId) =>
        test.Database.Read(connection => test.Database.QuerySingle<string>(connection,
            "SELECT status FROM sales WHERE id = @id;", new { id = saleId }) ?? string.Empty);

    private static int Count(TestDatabase test, string table) =>
        test.Database.Read(connection => Convert.ToInt32(test.Database.Scalar(connection,
            "SELECT COUNT(1) FROM " + table + ";") ?? 0));

    private static long ScalarLong(TestDatabase test, string sql, object args) =>
        test.Database.Read(connection => test.Database.QuerySingle<long>(connection, sql, args));

    private static void RotateOpenShift(TestDatabase test)
    {
        test.Database.Tx(connection =>
        {
            test.Database.Execute(connection,
                "UPDATE shifts SET status='closed', closed_at=@at WHERE status='open';", new { at = Clock.Now() });
            test.Database.Execute(connection, @"
INSERT INTO shifts(user_id, opened_at, opening_float_paisa, status, note)
VALUES(1, @at, 0, 'open', 'test next shift');", new { at = Clock.Now() });
        });
    }
}
