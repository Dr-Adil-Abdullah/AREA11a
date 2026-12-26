using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>Group 2: a Reports-authorized, read-only snapshot of external cash and wallet flow.</summary>
public sealed class MoneyFlowTests
{
    private static MoneyFlowService Service(TestDatabase test) =>
        new(test.Database, TestData.Permissions(test), test.Log, TestData.Shifts(test), test.Audit);

    [Fact]
    public void SnapshotCountsConfirmedExternalFlowOnce_AndSeparatesPendingAndCountRecords()
    {
        using var test = new TestDatabase();
        var at = Clock.Today() + " 10:00:00";
        int shiftId = 0;

        test.Database.Tx(connection =>
        {
            // Cash tender is canonical in payments. Card is deliberately not a cash-flow channel.
            test.Database.Execute(connection, @"
INSERT INTO payments(date, method, amount_paisa, note) VALUES
(@at, 'cash', 10000, 'cash sale'),
(@at, 'cash', -1000, 'cash refund'),
(@at, 'card', 90000, 'card tender');", new { at });

            // An opening is a balance baseline. Transfers are signed legs but not external flow;
            // their fee is a distinct outflow. An unconfirmed line belongs only in PendingOnline.
            test.Database.Execute(connection, @"
INSERT INTO online_entries(date, tag, direction, amount_paisa, cause, transfer_id, confirmed) VALUES
(@at, 'bank', 'opening', 50000, 'opening', NULL, 1),
(@at, 'bank', 'in', 12000, 'sale', NULL, 1),
(@at, 'bank', 'out', 3500, 'settlement', NULL, 1),
(@at, 'bank', 'transfer_out', 5000, 'transfer', 'move-1', 1),
(@at, 'easypaisa', 'transfer_in', 5000, 'transfer', 'move-1', 1),
(@at, 'bank', 'fee', 250, 'transfer', 'move-1', 1),
(@at, 'jazzcash', 'in', 7000, 'sale', NULL, 0);", new { at });

            test.Database.Execute(connection, @"
INSERT INTO shifts(opened_at, opening_float_paisa, status, note)
VALUES(@at, 0, 'closed', 'Money Flow fixture');", new { at });
            shiftId = (int)test.Database.NextId(connection);
            test.Database.Execute(connection, @"
INSERT INTO cash_movements(operation_id, shift_id, kind, direction, amount_paisa, drawer_effect_paisa,
    reason, note, user_id, user_name, created_at)
VALUES('safe-withdrawal-1', @shift, 'safe_withdrawal', 'in', 4000, 4000,
       'Safe float', 'Move Safe cash to drawer', 1, 'admin', @at),
      ('cash-drop-1', @shift, 'cash_drop', 'out', 1000, -1000,
       'Cash drop', 'Move drawer cash to Safe', 1, 'admin', @at);",
                new { shift = shiftId, at });

            // The cash settle has no separate cash ledger; this is its one source. The real online
            // settlement above is already in online_entries and must not be counted again here.
            test.Database.Execute(connection, @"
INSERT INTO shift_difference_settlements(shift_id, stage, side, kind, tag,
    expected_paisa, counted_paisa, difference_paisa, limit_paisa, reason, created_at)
VALUES(@shift, 'closing', 'cash', 'real', '', 10000, 8000, -2000, 0, 'cash shortfall', @at),
      (@shift, 'closing', 'online', 'real', 'bank', 10000, 6500, -3500, 0, 'wallet fee', @at),
      (@shift, 'closing', 'cash', 'count', '', 5000, 5500, 500, 0, 'recount note', @at);",
                new { shift = shiftId, at });

            test.Database.Execute(connection, @"
INSERT INTO shift_discrepancies(shift_id, stage, expected_paisa, counted_paisa,
    difference_paisa, reason, created_at)
VALUES(@shift, 'closing', 10000, 9000, -1000, 'drawer count variance', @at);",
                new { shift = shiftId, at });

            // Safe variances are a count/decision witness, never drawer or wallet flow.
            test.Database.Execute(connection, @"
INSERT INTO safe_variances(operation_id, expected_paisa, counted_paisa, difference_paisa,
    reason_code, note, counted_by_id, counted_by_name, created_at)
VALUES('safe-count-1', 20000, 18000, -2000, 'counting_error', 'counted notes again', 1, 'admin', @at);",
                new { at });
            var safeVarianceId = (int)test.Database.NextId(connection);
            test.Database.Execute(connection, @"
INSERT INTO safe_variance_resolutions(operation_id, variance_id, action, reason, decided_by_id,
    decided_by_name, created_at)
VALUES('safe-investigation-1', @variance, 'investigate', 'check the notes', 1, 'admin', @at);",
                new { variance = safeVarianceId, at });
        });

        var result = Service(test).Build(ReportRange.Today, TestData.Owner);

        Assert.True(result.Ok, result.Error);
        var report = result.Value!;
        Assert.Equal(10000L, report.Totals.CashInPaisa);
        Assert.Equal(3000L, report.Totals.CashOutPaisa); // cash refund + one real cash settlement
        Assert.Equal(12000L, report.Totals.OnlineInPaisa);
        Assert.Equal(3750L, report.Totals.OnlineOutPaisa); // wallet settlement + fee, not transfer legs
        Assert.Equal(22000L, report.Totals.MoneyInPaisa);
        Assert.Equal(6750L, report.Totals.MoneyOutPaisa);
        Assert.Equal(15250L, report.Totals.NetPaisa);

        Assert.Contains(report.Movements, row => row.Channel == MoneyFlowChannel.Online
                                                   && row.Direction == MoneyFlowDirection.Opening
                                                   && !row.CountsInTotals);
        Assert.Contains(report.Movements, row => row.SourceKind == "shifts"
                                                   && row.Direction == MoneyFlowDirection.Opening
                                                   && row.Description == "Drawer opening float");
        var opening = Assert.Single(report.Movements.Where(row => row.Channel == MoneyFlowChannel.Online
                                                                  && row.WalletTag == "bank"
                                                                  && row.Direction == MoneyFlowDirection.Opening));
        Assert.Equal(0L, opening.BalanceBeforePaisa);
        Assert.Equal(50000L, opening.BalanceAfterPaisa);
        var transferLegs = report.Movements
            .Where(row => row.IsInternal && row.Channel == MoneyFlowChannel.Online).ToList();
        Assert.Equal(2, transferLegs.Count);
        Assert.All(transferLegs, row =>
        {
            Assert.False(row.CountsInTotals);
            Assert.Equal("move-1", row.ReferenceLabel);
        });
        Assert.Contains(transferLegs, row => row.Direction == MoneyFlowDirection.TransferIn
                                             && row.SignedAmountLabel == "+Rs 50");
        Assert.Contains(transferLegs, row => row.Direction == MoneyFlowDirection.TransferOut
                                             && row.SignedAmountLabel == "-Rs 50");

        var safeCashLegs = report.Movements
            .Where(row => row.IsInternal && row.Channel == MoneyFlowChannel.Cash).ToList();
        Assert.Equal(2, safeCashLegs.Count);
        Assert.All(safeCashLegs, row => Assert.False(row.CountsInTotals));
        Assert.Contains(safeCashLegs, row => row.SignedAmountLabel == "+Rs 40");
        Assert.Contains(safeCashLegs, row => row.SignedAmountLabel == "-Rs 10");
        Assert.Equal(1, report.Movements.Count(row => row.Description == "Wallet transfer fee"));
        Assert.Single(report.PendingOnline);
        Assert.True(report.PendingOnline[0].IsPending);
        Assert.False(report.PendingOnline[0].CountsInTotals);
        Assert.Equal(4, report.ReconciliationRecords.Count); // count-only settlement, shift variance, Safe count and Safe decision
        Assert.Contains(report.ReconciliationRecords, row => row.SourceKind == "shift_discrepancies"
                                                            && row.ShiftId == shiftId);
        Assert.Contains(report.ReconciliationRecords, row => row.SourceKind == "shift_difference_settlements"
                                                            && row.ShiftId == shiftId);
        Assert.Contains(report.ReconciliationRecords, row => row.EffectLabel == "No money moved");
        Assert.Contains(report.ReconciliationRecords, row => row.EventLabel == "Safe count variance");
        Assert.Contains(report.ReconciliationRecords, row => row.EventLabel.Contains("Safe variance decision")
                                                             && row.EffectLabel.Contains("no drawer or wallet movement"));

        // Reading Money Flow is a query-only snapshot; it must not create an audit or ledger row.
        using var check = test.Database.Open();
        Assert.Equal(7L, test.Database.QuerySingle<long>(check, "SELECT COUNT(*) FROM online_entries;"));
        Assert.Equal(3L, test.Database.QuerySingle<long>(check, "SELECT COUNT(*) FROM shift_difference_settlements;"));
    }

    [Fact]
    public void CashierWithoutReportsGrant_IsDeniedInsideTheSnapshotReader()
    {
        using var test = new TestDatabase();
        var cashier = TestData.AddUser(test, "cashier");

        var result = Service(test).Build(ReportRange.Today, cashier);

        Assert.False(result.Ok);
        Assert.Contains("permission", result.Error!.ToLowerInvariant());
    }

    [Fact]
    public void UnconfirmedWalletRowsStaySeparateAndDoNotAffectReportedBalancesOrWalkBaselines()
    {
        using var test = new TestDatabase();
        var today = Clock.Today() + " 10:00:00";
        var previousDay = DateTime.ParseExact(Clock.Today(), "yyyy-MM-dd",
            System.Globalization.CultureInfo.InvariantCulture).AddDays(-1)
            .ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) + " 10:00:00";

        test.Database.Tx(connection => test.Database.Execute(connection, @"
INSERT INTO online_entries(date, tag, direction, amount_paisa, cause, confirmed) VALUES
(@previousDay, 'bank', 'in', 40000, 'manual', 1),
(@previousDay, 'bank', 'in', 90000, 'manual', 0),
(@today, 'bank', 'in', 6000, 'manual', 1),
(@today, 'jazzcash', 'in', 7000, 'manual', 0);", new { previousDay, today }));

        var result = Service(test).Build(ReportRange.Today, TestData.Owner);

        Assert.True(result.Ok, result.Error);
        var report = result.Value!;
        Assert.Equal(46000L, report.Buckets.Wallets.Single(wallet => wallet.Tag == "bank").BalancePaisa);
        Assert.Equal(0L, report.Buckets.Wallets.Single(wallet => wallet.Tag == "jazzcash").BalancePaisa);
        Assert.Equal(46000L, report.Buckets.OnlineWalletsPaisa);
        Assert.Single(report.PendingOnline);
        Assert.Equal("jazzcash", report.PendingOnline[0].WalletTag);
        Assert.Equal(6000L, report.Totals.OnlineInPaisa);

        var movement = Assert.Single(report.Movements.Where(row => row.WalletTag == "bank"));
        Assert.Equal(40000L, movement.BalanceBeforePaisa);
        Assert.Equal(46000L, movement.BalanceAfterPaisa);
    }

    [Fact]
    public void CashSaleAndRefundAreLinkedToOneShiftAndCountedOnce()
    {
        using var test = new TestDatabase();
        var opened = TestData.Shifts(test).Open(TestData.Owner, 50000, "cash source fixture");
        Assert.True(opened.Ok, opened.Error);
        var shiftId = opened.Value!.Id;
        var product = TestData.AddProduct(test);

        var sale = TestData.Sales(test).Create(TestData.Cart(product), TestData.Owner);
        Assert.True(sale.Ok, sale.Error);
        var returned = TestData.Returns(test).Create(TestData.Return(sale.Value!, 1), TestData.Owner);
        Assert.True(returned.Ok, returned.Error);

        using (var connection = test.Database.Open())
        {
            Assert.Equal<int?>(shiftId, test.Database.QuerySingle<int?>(connection,
                "SELECT shift_id FROM sales WHERE id = @id;", new { id = sale.Value!.SaleId }));
            Assert.Equal<int?>(shiftId, test.Database.QuerySingle<int?>(connection,
                "SELECT shift_id FROM payments WHERE sale_id = @id AND method = 'cash';",
                new { id = sale.Value.SaleId }));
            Assert.Equal<int?>(shiftId, test.Database.QuerySingle<int?>(connection,
                "SELECT shift_id FROM sale_returns WHERE id = @id;", new { id = returned.Value!.ReturnId }));
        }

        var result = Service(test).Build(ReportRange.Today, TestData.Owner);

        Assert.True(result.Ok, result.Error);
        Assert.Equal(30000L, result.Value!.Totals.CashInPaisa);
        Assert.Equal(30000L, result.Value.Totals.CashOutPaisa);
        var refund = Assert.Single(result.Value.Movements.Where(row => row.SourceKind == "sale_return"));
        Assert.Equal<int?>(shiftId, refund.ShiftId);
        Assert.Equal(30000L, refund.AmountPaisa);
    }

    [Fact]
    public void ReturnKhataOffsetsAndOnlineRefundsAreWitnessesUntilTheWalletPayout()
    {
        using var test = new TestDatabase();
        var customer = TestData.AddCreditCustomer(test);
        var product = TestData.AddProduct(test);
        var sales = TestData.Sales(test);
        var returns = TestData.Returns(test);

        var creditSale = sales.Create(TestData.Cart(product, method: "credit", customerId: customer), TestData.Owner);
        Assert.True(creditSale.Ok, creditSale.Error);
        var offsetInput = TestData.Return(creditSale.Value!, 1);
        offsetInput.ConfirmCustomerKhataOffset = true;
        var offset = returns.Create(offsetInput, TestData.Owner);
        Assert.True(offset.Ok, offset.Error);

        var onlineSaleInput = TestData.Cart(product, method: "online");
        onlineSaleInput.OnlineWalletTag = OnlineLedgerService.Easypaisa;
        var onlineSale = sales.Create(onlineSaleInput, TestData.Owner);
        Assert.True(onlineSale.Ok, onlineSale.Error);
        var onlineInput = TestData.Return(onlineSale.Value!, 1);
        onlineInput.RefundMethod = "online";
        onlineInput.RefundTag = OnlineLedgerService.Easypaisa;
        var onlineReturn = returns.Create(onlineInput, TestData.Owner);
        Assert.True(onlineReturn.Ok, onlineReturn.Error);

        var pending = Service(test).Build(ReportRange.Today, TestData.Owner);

        Assert.True(pending.Ok, pending.Error);
        var offsetRecord = Assert.Single(pending.Value!.ReconciliationRecords
            .Where(row => row.SourceKind == "customer_return_offsets"));
        Assert.Equal(30000L, offsetRecord.RelatedAmountPaisa);
        Assert.Equal(MoneyFlowFilters.Returns, offsetRecord.FilterKey);
        Assert.Contains("no cash or wallet movement", offsetRecord.EffectLabel);
        var pendingRefund = Assert.Single(pending.Value.ReconciliationRecords
            .Where(row => row.SourceKind == "sale_returns"));
        Assert.Contains("pending", pendingRefund.EventLabel, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(MoneyFlowFilters.Returns, pendingRefund.FilterKey);
        Assert.Equal(30000L, pendingRefund.RelatedAmountPaisa);
        Assert.Equal(30000L, pending.Value.Totals.OnlineInPaisa);
        Assert.Equal(0L, pending.Value.Totals.OnlineOutPaisa);
        Assert.DoesNotContain(pending.Value.Movements,
            row => row.SourceKind == "sale_return" && row.Direction == MoneyFlowDirection.Out);

        var payout = returns.WriteOnlineRefund(onlineReturn.Value!.ReturnId, TestData.Owner);
        Assert.True(payout.Ok, payout.Error);
        using (var connection = test.Database.Open())
        {
            Assert.Equal(0L, test.Database.QuerySingle<long>(connection,
                "SELECT unsettled_paisa FROM sale_returns WHERE id = @id;", new { id = onlineReturn.Value.ReturnId }));
            Assert.Equal<int?>(TestData.Shifts(test).Page(TestData.Owner).Value!.Current!.Id,
                test.Database.QuerySingle<int?>(connection,
                    "SELECT shift_id FROM online_entries WHERE return_id = @id AND cause = 'refund';",
                    new { id = onlineReturn.Value.ReturnId }));
        }

        var paid = Service(test).Build(ReportRange.Today, TestData.Owner);
        Assert.True(paid.Ok, paid.Error);
        var paidRefund = Assert.Single(paid.Value!.ReconciliationRecords
            .Where(row => row.SourceKind == "sale_returns"));
        Assert.Contains("payout recorded", paidRefund.EventLabel, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(30000L, paid.Value.Totals.OnlineOutPaisa);
        // The payout is linked to both the return and its sale. Select the wallet outflow by
        // its return filter and direction; the sale link does not make it a sale receipt.
        var refundMovement = Assert.Single(paid.Value.Movements.Where(row =>
            row.Channel == MoneyFlowChannel.Online &&
            row.FilterKey == MoneyFlowFilters.Returns &&
            row.Direction == MoneyFlowDirection.Out));
        Assert.False(refundMovement.IsInternal);
        Assert.True(refundMovement.CountsInTotals);
    }

    [Fact]
    public void CashSaleAndRefundRequireAnOpenShiftBeforeAnyRowsArePosted()
    {
        using var test = new TestDatabase();
        var shifts = TestData.Shifts(test);
        var sales = TestData.Sales(test);
        Assert.True(shifts.Close(TestData.Owner, 0, null).Ok);
        var product = TestData.AddProduct(test);

        var noShiftSale = sales.Create(TestData.Cart(product), TestData.Owner);
        Assert.False(noShiftSale.Ok);
        Assert.Contains("No cash shift is open", noShiftSale.Error!);
        Assert.Equal(0L, test.Database.Read(connection => test.Database.QuerySingle<long>(connection,
            "SELECT COUNT(*) FROM sales;")));

        var reopened = shifts.Open(TestData.Owner, 0, "cash refund guard fixture");
        Assert.True(reopened.Ok, reopened.Error);
        var sale = sales.Create(TestData.Cart(product), TestData.Owner);
        Assert.True(sale.Ok, sale.Error);
        Assert.True(shifts.Close(TestData.Owner, 30000, null).Ok);

        var noShiftRefund = TestData.Returns(test).Create(TestData.Return(sale.Value!, 1), TestData.Owner);
        Assert.False(noShiftRefund.Ok);
        Assert.Contains("No cash shift is open", noShiftRefund.Error!);
        Assert.Equal(0L, test.Database.Read(connection => test.Database.QuerySingle<long>(connection,
            "SELECT COUNT(*) FROM sale_returns;")));
    }

    [Fact]
    public void HandoverIsExportedAsAFrozenWitnessAndNeverAsASecondMovement()
    {
        using var test = new TestDatabase();
        var opened = TestData.Shifts(test).Open(TestData.Owner, 50000, "handover witness fixture");
        Assert.True(opened.Ok, opened.Error);
        var at = Clock.Now();

        test.Database.Tx(connection => test.Database.Execute(connection, @"
INSERT INTO shift_handover_acceptances(
    taken_at, from_user_id, from_name, to_user_id, to_name, accepted, opening_float_paisa,
    cash_sales_paisa, cash_collections_paisa, supplier_cash_in_paisa, supplier_cash_out_paisa,
    cash_refunds_paisa, expenses_paisa, drawings_paisa, expected_paisa, counted_paisa,
    difference_paisa, reason, opened_shift_id, next_shift_id)
VALUES(@at, 1, 'Adil', 1, 'Owner', 1, 50000, 12000, 5000, 1000, 2000,
       1000, 500, 250, 64250, 64000, -250, 'handover count', @shift, NULL);",
            new { at, shift = opened.Value!.Id }));

        var result = Service(test).Build(ReportRange.Today, TestData.Owner);

        Assert.True(result.Ok, result.Error);
        var report = result.Value!;
        var handover = Assert.Single(report.ReconciliationRecords.Where(row => row.SourceKind == "shift_handover_acceptances"));
        Assert.Contains("accepted", handover.EventLabel);
        Assert.Equal(opened.Value!.Id, handover.ShiftId);
        Assert.Contains("Opening", handover.BreakdownLabel);
        Assert.Contains("sales", handover.BreakdownLabel);
        Assert.Contains("Reason: handover count", handover.BreakdownLabel);
        Assert.Equal(MoneyFlowFilters.ShiftAdjustments, handover.FilterKey);
        Assert.Equal(-250L, handover.DifferencePaisa);
        Assert.DoesNotContain(report.Movements, row => row.SourceKind == "shift_handover_acceptances");
        Assert.Equal(0L, report.Totals.MoneyInPaisa);
        Assert.Equal(0L, report.Totals.MoneyOutPaisa);
    }

    [Fact]
    public void MoneyFlowCsvIsOwnerOnlyFormulaSafeAndAuditedBeforeItIsReturned()
    {
        using var test = new TestDatabase();
        var permissions = TestData.Permissions(test);
        var cashier = TestData.AddUser(test, "cashier");
        Assert.True(permissions.Set(TestData.Owner, cashier.Id, Modules.Reports, true).Ok);
        var service = Service(test);
        var denied = service.BuildCsv(ReportRange.Today, cashier);

        Assert.False(denied.Ok);
        Assert.Null(denied.Value);
        Assert.Equal(0L, test.Database.Read(connection => test.Database.QuerySingle<long>(connection,
            "SELECT COUNT(*) FROM audit_logs WHERE action = 'money_flow_csv_prepared';")));

        var customer = TestData.AddCustomer(test, name: "=1+1");
        test.Database.Tx(connection => test.Database.Execute(connection, @"
INSERT INTO payments(date, method, amount_paisa, customer_id, note)
VALUES(@at, 'cash', 10000, @customer, 'CSV formula-safety fixture');",
            new { at = Clock.Now(), customer }));

        var exported = service.BuildCsv(ReportRange.Today, TestData.Owner);

        Assert.True(exported.Ok, exported.Error);
        Assert.Contains("Record type", exported.Value);
        Assert.Contains("'=1+1 · payment #", exported.Value);
        Assert.DoesNotContain("transaction reference", exported.Value!, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1L, test.Database.Read(connection => test.Database.QuerySingle<long>(connection,
            "SELECT COUNT(*) FROM audit_logs WHERE action = 'money_flow_csv_prepared';")));
        var auditDetails = test.Database.Read(connection => test.Database.QuerySingle<string>(connection,
            "SELECT details FROM audit_logs WHERE action = 'money_flow_csv_prepared' ORDER BY id DESC LIMIT 1;"));
        Assert.Contains("Wallet transaction references are not exported", auditDetails);
    }
}
