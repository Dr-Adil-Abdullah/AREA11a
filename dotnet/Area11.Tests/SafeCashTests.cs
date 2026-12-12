using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

public sealed class SafeCashTests
{
    private static SafeCashService Safe(TestDatabase test) => new(
        test.Database,
        test.Audit,
        new PermissionService(test.Database, test.Log, test.Audit),
        test.Log,
        new OperationIdentityService(test.Database, test.Audit, test.Log));

    private static ShiftService Shifts(TestDatabase test) => new(
        test.Database,
        test.Audit,
        new PermissionService(test.Database, test.Log, test.Audit),
        test.Log,
        settings: test.Settings);

    private static SafeOpeningInput Opening(int verifierId, byte[]? photo = null) => new()
    {
        VerifiedByUserId = verifierId,
        DenominationCounts = new Dictionary<int, int> { [500] = 2, [100] = 2, [10] = 1 },
        Reason = "first-day cash count",
        Note = "counted beside the owner",
        PhotoBytes = photo
    };

    [Fact]
    public void OwnerOpening_RequiresASeparateSupervisorOrNominatedVerifier_AndLocksTheEvidence()
    {
        using var test = new TestDatabase();
        var service = Safe(test);
        var cashier = TestData.Cashier(test);

        var selfVerified = service.InitializeOpening(TestData.Owner, Opening(TestData.Owner.Id));
        Assert.False(selfVerified.Ok);
        Assert.Contains("second person", selfVerified.Error!, StringComparison.OrdinalIgnoreCase);

        var unapprovedCashier = service.InitializeOpening(TestData.Owner, Opening(cashier.Id));
        Assert.False(unapprovedCashier.Ok);
        Assert.Contains("nominated", unapprovedCashier.Error!, StringComparison.OrdinalIgnoreCase);

        var nominated = service.NominateOpeningVerifier(TestData.Owner, cashier.Id);
        Assert.True(nominated.Ok, nominated.Error);

        var saved = service.InitializeOpening(TestData.Owner, Opening(cashier.Id, TestData.MinimalImageBytes(".png")));
        Assert.True(saved.Ok, saved.Error);
        Assert.Equal(121000L, saved.Value!.OpeningPaisa);
        Assert.Equal(TestData.SeedOwnerName, saved.Value.CountedByName);
        Assert.Equal(cashier.Name, saved.Value.VerifiedByName);
        Assert.True(saved.Value.HasPhoto);
        Assert.NotEmpty(saved.Value.CreatedAt);

        var secondOpening = service.InitializeOpening(TestData.Owner, Opening(cashier.Id));
        Assert.False(secondOpening.Ok);
        Assert.Contains("locked", secondOpening.Error!, StringComparison.OrdinalIgnoreCase);

        var overview = service.Overview(TestData.Owner);
        Assert.True(overview.Ok, overview.Error);
        Assert.Equal(121000L, overview.Value!.BalancePaisa);
        Assert.Equal("500 × 2, 100 × 2, 10 × 1", overview.Value.Opening!.DenominationsLabel);
        Assert.Equal(TestData.SeedOwnerName, overview.Value.Opening.CountedByName);
        Assert.Equal(cashier.Name, overview.Value.Opening.VerifiedByName);
    }

    [Fact]
    public void CashierCanRecordAReadOnlySafeVariance_WithoutChangingTheSafeBalance()
    {
        using var test = new TestDatabase();
        var service = Safe(test);
        var supervisor = TestData.AddUser(test, "manager");
        var opening = service.InitializeOpening(TestData.Owner, Opening(supervisor.Id));
        Assert.True(opening.Ok, opening.Error);

        var cashier = TestData.Cashier(test); // no Cash/shift permission is required just to count
        var count = service.RecordCount(cashier, new SafeVarianceInput
        {
            CountedPaisa = 120000,
            ReasonCode = "counting_error",
            Note = "notes counted twice"
        });

        Assert.True(count.Ok, count.Error);
        Assert.Equal(121000L, count.Value!.ExpectedPaisa);
        Assert.Equal(120000L, count.Value.CountedPaisa);
        Assert.Equal(-1000L, count.Value.DifferencePaisa);
        Assert.True(count.Value.IsOpen);

        var overview = service.Overview(cashier);
        Assert.True(overview.Ok, overview.Error);
        Assert.Equal(121000L, overview.Value!.BalancePaisa);
        Assert.Contains(overview.Value.Variances, row => row.Id == count.Value.Id && row.IsOpen);

        using var connection = test.Database.Open();
        Assert.Equal(1L, Convert.ToInt64(test.Database.Scalar(connection, "SELECT COUNT(1) FROM safe_ledger_entries;")));
        Assert.Equal(1L, Convert.ToInt64(test.Database.Scalar(connection, "SELECT COUNT(1) FROM safe_variances;")));
    }

    [Fact]
    public void UnknownVarianceCannotBeAdjusted_ButOwnerMayInvestigateOrRecount()
    {
        using var test = new TestDatabase();
        var service = Safe(test);
        var supervisor = TestData.AddUser(test, "manager");
        Assert.True(service.InitializeOpening(TestData.Owner, Opening(supervisor.Id)).Ok);
        var count = service.RecordCount(TestData.Cashier(test), new SafeVarianceInput
        {
            CountedPaisa = 120000,
            ReasonCode = "unknown",
            Note = "difference not explained"
        });
        Assert.True(count.Ok, count.Error);

        var adjustment = service.ResolveCount(TestData.Owner, new SafeVarianceResolutionInput
        {
            VarianceId = count.Value!.Id,
            Action = "adjust",
            Reason = "Owner reviewed the count"
        });
        Assert.False(adjustment.Ok);
        Assert.Contains("cannot be adjusted", adjustment.Error!, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(121000L, service.Overview(TestData.Owner).Value!.BalancePaisa);

        var investigation = service.ResolveCount(TestData.Owner, new SafeVarianceResolutionInput
        {
            VarianceId = count.Value.Id,
            Action = "investigate",
            Reason = "Check the paper receipt"
        });
        Assert.True(investigation.Ok, investigation.Error);
        Assert.True(service.Overview(TestData.Owner).Value!.Variances.Single(row => row.Id == count.Value.Id).IsOpen);

        var recount = service.ResolveCount(TestData.Owner, new SafeVarianceResolutionInput
        {
            VarianceId = count.Value.Id,
            Action = "recount",
            Reason = "Second physical count completed",
            Recount = new SafeVarianceInput
            {
                CountedPaisa = 121000,
                ReasonCode = "counting_error",
                Note = "second count matches ledger"
            }
        });
        Assert.True(recount.Ok, recount.Error);
        var history = service.Overview(TestData.Owner).Value!;
        Assert.Equal(121000L, history.BalancePaisa);
        Assert.False(history.Variances.Single(row => row.Id == count.Value.Id).IsOpen);
        Assert.Contains(history.Variances, row => row.Id == recount.Value!.RecountVarianceId && row.DifferencePaisa == 0);
    }

    [Fact]
    public void OwnerAdjustment_IsASeparateLinkedLedgerEntry_AndUpdatesBalanceOnlyOnce()
    {
        using var test = new TestDatabase();
        var service = Safe(test);
        var supervisor = TestData.AddUser(test, "manager");
        Assert.True(service.InitializeOpening(TestData.Owner, Opening(supervisor.Id)).Ok);
        var count = service.RecordCount(TestData.Cashier(test), new SafeVarianceInput
        {
            CountedPaisa = 120000,
            ReasonCode = "counting_error"
        });
        Assert.True(count.Ok, count.Error);

        const string operationId = "safe-adjustment-owner-test";
        var input = new SafeVarianceResolutionInput
        {
            VarianceId = count.Value!.Id,
            Action = "adjust",
            Reason = "Owner verified the denomination sheet"
        };
        var first = service.ResolveCount(TestData.Owner, input, operationId);
        var replay = service.ResolveCount(TestData.Owner, input, operationId);

        Assert.True(first.Ok, first.Error);
        Assert.True(replay.Ok, replay.Error);
        Assert.Equal(first.Value!.Id, replay.Value!.Id);
        var overview = service.Overview(TestData.Owner).Value!;
        Assert.Equal(120000L, overview.BalancePaisa);
        var original = overview.Variances.Single(row => row.Id == count.Value.Id);
        Assert.False(original.IsOpen);
        Assert.NotNull(original.AdjustmentEntryId);
        Assert.Contains(overview.Ledger, row => row.Id == original.AdjustmentEntryId
            && row.Kind == "variance_adjustment" && row.AmountPaisa == -1000);

        using var connection = test.Database.Open();
        Assert.Equal(1L, Convert.ToInt64(test.Database.Scalar(connection,
            "SELECT COUNT(1) FROM safe_variance_resolutions WHERE variance_id = @id;", new { id = count.Value.Id })));
    }

    [Fact]
    public void CashMovementRequiresOpenShiftAndVerifiedOpening_ButShiftCloseAndCashSaleStillWorkBeforeOpening()
    {
        using var test = new TestDatabase();
        var safe = Safe(test);
        var shifts = Shifts(test);
        var opened = shifts.Open(TestData.Owner, 50000, "opening float");
        Assert.True(opened.Ok, opened.Error);

        var dropBeforeOpening = safe.RecordMovement(TestData.Owner, new CashMovementInput
        {
            Kind = CashMovementKinds.CashDrop,
            AmountPaisa = 1000,
            Reason = "safe deposit",
            Note = "pre-opening attempt"
        });
        Assert.False(dropBeforeOpening.Ok);
        Assert.Contains("verified Safe opening", dropBeforeOpening.Error!, StringComparison.OrdinalIgnoreCase);

        var product = TestData.AddProduct(test, retailPaisa: 30000, batchQty: 10);
        var sale = TestData.Sales(test).Create(TestData.Cart(product, qty: 1, method: "cash"), TestData.Owner);
        Assert.True(sale.Ok, sale.Error);
        var closed = shifts.Close(TestData.Owner, 80000, null);
        Assert.True(closed.Ok, closed.Error);
        Assert.Equal("closed", closed.Value!.Status);

        using var connection = test.Database.Open();
        Assert.Equal(0L, Convert.ToInt64(test.Database.Scalar(connection, "SELECT COUNT(1) FROM cash_movements;")));
        Assert.Equal(0L, Convert.ToInt64(test.Database.Scalar(connection, "SELECT COUNT(1) FROM safe_openings;")));
    }

    [Fact]
    public void CashDropIsBoundedByExpectedDrawerCashAndLinkedToTheOpenShift()
    {
        using var test = new TestDatabase();
        var service = Safe(test);
        var shifts = Shifts(test);
        var supervisor = TestData.AddUser(test, "manager");
        Assert.True(service.InitializeOpening(TestData.Owner, Opening(supervisor.Id)).Ok);
        Assert.True(shifts.Open(TestData.Owner, 50000, "opening float").Ok);

        var tooMuch = service.RecordMovement(TestData.Owner, new CashMovementInput
        {
            Kind = CashMovementKinds.CashDrop,
            AmountPaisa = 60000,
            Reason = "cash deposit",
            Note = "larger than drawer"
        });
        Assert.False(tooMuch.Ok);
        Assert.Contains("cannot exceed", tooMuch.Error!, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(121000L, service.Overview(TestData.Owner).Value!.BalancePaisa);

        const string operationId = "cash-drop-shift-link-test";
        var dropInput = new CashMovementInput
        {
            Kind = CashMovementKinds.CashDrop,
            AmountPaisa = 10000,
            Reason = "cash deposit",
            Note = "counted notes moved"
        };
        var first = service.RecordMovement(TestData.Owner, dropInput, operationId);
        var replay = service.RecordMovement(TestData.Owner, dropInput, operationId);
        Assert.True(first.Ok, first.Error);
        Assert.True(replay.Ok, replay.Error);
        Assert.Equal(first.Value!.Id, replay.Value!.Id);
        Assert.Equal(-10000L, first.Value.DrawerEffectPaisa);
        Assert.Equal(131000L, first.Value.SafeBalancePaisa);

        var page = shifts.Page(TestData.Owner).Value!;
        Assert.Equal(40000L, page.Current!.ExpectedPaisa);
        Assert.Equal(-10000L, page.Current.CashMovementsPaisa);
        var movement = service.Movements(TestData.Owner).Value!.Single();
        Assert.Equal(page.Current.Id, movement.ShiftId);
        Assert.Equal("cash_drop", movement.Kind);
        Assert.Equal(131000L, movement.SafeBalanceAfterPaisa);

        using var connection = test.Database.Open();
        Assert.Equal(1L, Convert.ToInt64(test.Database.Scalar(connection, "SELECT COUNT(1) FROM cash_movements;")));
    }
}
