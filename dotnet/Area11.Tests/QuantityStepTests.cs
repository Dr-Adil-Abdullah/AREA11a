using Area11.Core.Models;
using Area11.Core.Services;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// Portion 5 (PT-131 / D-125): the counter quantity step. Typing any decimal always works;
/// + / − moves only by the managed unit's step; a typed zero never silently removes a line;
/// nothing commits above stock. WPF interaction is Windows acceptance, not this suite.
/// </summary>
public sealed class QuantityStepTests
{
    // ----- pure helper: Effective ----------------------------------------------------

    [Fact]
    public void Effective_FallsBackToDefault_ForMissingOrInvalidStoredStep()
    {
        Assert.Equal(0.25d, QuantityStep.Effective(0d, wholeOnly: false));
        Assert.Equal(0.25d, QuantityStep.Effective(-1d, wholeOnly: false));
        Assert.Equal(0.25d, QuantityStep.Effective(double.NaN, wholeOnly: false));
        Assert.Equal(0.25d, QuantityStep.Effective(double.PositiveInfinity, wholeOnly: false));
        Assert.Equal(1d, QuantityStep.Effective(0d, wholeOnly: true));
        Assert.Equal(1d, QuantityStep.Effective(double.NaN, wholeOnly: true));
    }

    [Fact]
    public void Effective_KeepsConfiguredStep_AndHonorsWholeOnlyFloor()
    {
        Assert.Equal(0.5d, QuantityStep.Effective(0.5d, wholeOnly: false));
        Assert.Equal(2d, QuantityStep.Effective(2d, wholeOnly: true));
        Assert.Equal(1d, QuantityStep.Effective(1d, wholeOnly: true));
        Assert.True(QuantityStep.IsValidStep(0.125d));
        Assert.False(QuantityStep.IsValidStep(0d));
        Assert.False(QuantityStep.IsValidStep(-2d));
        Assert.False(QuantityStep.IsValidStep(double.NaN));
        Assert.False(QuantityStep.IsValidStep(double.PositiveInfinity));
    }

    // ----- pure helper: Evaluate -------------------------------------------------------

    [Fact]
    public void Evaluate_Empty_IsNeverZero()
    {
        Assert.Equal(QuantityEditStatus.Empty, QuantityStep.Evaluate(null).Status);
        Assert.Equal(QuantityEditStatus.Empty, QuantityStep.Evaluate("").Status);
        Assert.Equal(QuantityEditStatus.Empty, QuantityStep.Evaluate("   ").Status);
    }

    [Fact]
    public void Evaluate_Invalid_GarbageAndNegative()
    {
        Assert.Equal(QuantityEditStatus.Invalid, QuantityStep.Evaluate("abc").Status);
        Assert.Equal(QuantityEditStatus.Invalid, QuantityStep.Evaluate("1..2").Status);
        Assert.Equal(QuantityEditStatus.Invalid, QuantityStep.Evaluate("-2").Status);
        Assert.Equal(QuantityEditStatus.Invalid, QuantityStep.Evaluate("NaN").Status);
        Assert.Equal(QuantityEditStatus.Invalid, QuantityStep.Evaluate("Infinity").Status);
    }

    [Fact]
    public void Evaluate_TooLarge_IsRefused()
    {
        Assert.Equal(QuantityEditStatus.Ok, QuantityStep.Evaluate("1000000000").Status);
        Assert.Equal(QuantityEditStatus.TooLarge, QuantityStep.Evaluate("1000000001").Status);
    }

    [Fact]
    public void Evaluate_AnyTypedDecimal_IsAllowed()
    {
        var small = QuantityStep.Evaluate("0.125");
        Assert.Equal(QuantityEditStatus.Ok, small.Status);
        Assert.Equal(0.125d, small.Value, 9);
        var comma = QuantityStep.Evaluate("1,234.5");
        Assert.Equal(QuantityEditStatus.Ok, comma.Status);
        Assert.Equal(1234.5d, comma.Value, 9);
        var two = QuantityStep.Evaluate("2.5");
        Assert.Equal(QuantityEditStatus.Ok, two.Status);
        Assert.Equal(2.5d, two.Value, 9);
    }

    [Fact]
    public void Evaluate_Zero_IsADistinctStatus_NotOk()
    {
        Assert.Equal(QuantityEditStatus.Zero, QuantityStep.Evaluate("0").Status);
        Assert.Equal(QuantityEditStatus.Zero, QuantityStep.Evaluate("0.000").Status);
        Assert.Equal(QuantityEditStatus.Ok, QuantityStep.Evaluate("0.25").Status);
    }

    // ----- pure helper: stock and steps --------------------------------------------------

    [Fact]
    public void WithinStock_UsesBinaryToleranceOnly()
    {
        Assert.True(QuantityStep.WithinStock(10d, 10d));
        Assert.True(QuantityStep.WithinStock(10d + 1e-10d, 10d));
        Assert.False(QuantityStep.WithinStock(10.001d, 10d));
        Assert.False(QuantityStep.WithinStock(-1d, 10d));
        Assert.True(QuantityStep.WithinStock(0d, 0d));
        Assert.False(QuantityStep.WithinStock(0.5d, 0d));
    }

    [Fact]
    public void Advance_MovesOnlyByTheGivenStep()
    {
        Assert.Equal(0.5d, QuantityStep.Advance(0.25d, 0.25d, +1), 9);
        Assert.Equal(0d, QuantityStep.Advance(0.25d, 0.25d, -1), 9);
        Assert.Equal(3d, QuantityStep.Advance(2d, 1d, +1), 9);
        Assert.Equal(0.3d, QuantityStep.Snap(0.1d + 0.2d), 9);
    }

    [Fact]
    public void WholeOnly_RecognizesWholeNumbers()
    {
        Assert.True(QuantityStep.IsWholeNumber(3d));
        Assert.True(QuantityStep.IsWholeNumber(2.0d));
        Assert.False(QuantityStep.IsWholeNumber(2.5d));
        Assert.False(QuantityStep.IsWholeNumber(double.NaN));
    }

    // ----- managed unit service: persistence and validation --------------------------------

    [Fact]
    public void Migration_SeedsInjectionStep_One_AndDefault_025()
    {
        using var test = new TestDatabase();
        var products = Service(test);

        var units = products.GetUnits().Value!;
        var injection = units.Single(row => row.Name == "injection");
        var ml = units.Single(row => row.Name == "ml");
        Assert.True(injection.WholeOnly);
        Assert.Equal(1d, injection.QtyStep, 9);
        Assert.Equal(0.25d, ml.QtyStep, 9);
    }

    [Fact]
    public void AddUnit_UsesDefaultStep_AndPersistsConfiguredStep()
    {
        using var test = new TestDatabase();
        var products = Service(test);

        var defaulted = products.AddUnit(TestData.Owner, "syntheticdefaultstep");
        Assert.True(defaulted.Ok, defaulted.Error);
        var configured = products.AddUnit(TestData.Owner, "syntheticconfiguredstepl", qtyStep: 0.75d);
        Assert.True(configured.Ok, configured.Error);

        var units = products.GetUnits(activeOnly: false).Value!;
        Assert.Equal(0.25d, units.Single(row => row.Id == defaulted.Value).QtyStep, 9);
        Assert.Equal(0.75d, units.Single(row => row.Id == configured.Value).QtyStep, 9);
    }

    [Fact]
    public void AddUnit_Rejects_BadStep_AndCreatesNothing()
    {
        using var test = new TestDatabase();
        var products = Service(test);

        Assert.False(products.AddUnit(TestData.Owner, "syntheticbadstep1", qtyStep: 0d).Ok);
        Assert.False(products.AddUnit(TestData.Owner, "syntheticbadstep2", qtyStep: -0.5d).Ok);
        Assert.False(products.AddUnit(TestData.Owner, "syntheticbadstep3", qtyStep: double.NaN).Ok);
        Assert.False(products.AddUnit(TestData.Owner, "syntheticbadstep4", qtyStep: double.PositiveInfinity).Ok);
        Assert.False(products.AddUnit(TestData.Owner, "syntheticbadstep5", qtyStep: 1000000001d).Ok);

        var units = products.GetUnits(activeOnly: false).Value!;
        Assert.DoesNotContain(units, row => row.Name.StartsWith("syntheticbadstep", StringComparison.Ordinal));
    }

    [Fact]
    public void AddUnit_WholeOnly_NeedsWholeStep_AndDefaultsToOne()
    {
        using var test = new TestDatabase();
        var products = Service(test);

        Assert.False(products.AddUnit(TestData.Owner, "syntheticfractionalstep", wholeOnly: true, qtyStep: 0.5d).Ok);
        var whole = products.AddUnit(TestData.Owner, "syntheticwholestep", wholeOnly: true);
        Assert.True(whole.Ok, whole.Error);
        Assert.Equal(1d, products.GetUnits(activeOnly: false).Value!.Single(row => row.Id == whole.Value).QtyStep, 9);
        var two = products.AddUnit(TestData.Owner, "syntheticstepviatwo", wholeOnly: true, qtyStep: 2d);
        Assert.True(two.Ok, two.Error);
    }

    [Fact]
    public void UpdateUnit_SetsStep_AndReadsItBack()
    {
        using var test = new TestDatabase();
        var products = Service(test);

        var added = products.AddUnit(TestData.Owner, "syntheticupdatestep");
        Assert.True(added.Ok, added.Error);
        Assert.True(products.UpdateUnit(TestData.Owner, added.Value, "syntheticupdatestep", 15, qtyStep: 0.5d).Ok);
        var after = products.GetUnits(activeOnly: false).Value!.Single(row => row.Id == added.Value);
        Assert.Equal(0.5d, after.QtyStep, 9);
        Assert.False(after.WholeOnly);
    }

    [Fact]
    public void UpdateUnit_Rejects_BadStep_AndKeepsTheOldOne()
    {
        using var test = new TestDatabase();
        var products = Service(test);

        var added = products.AddUnit(TestData.Owner, "synthetickeepstep", 15, qtyStep: 0.5d);
        Assert.True(added.Ok, added.Error);
        var id = added.Value;

        Assert.False(products.UpdateUnit(TestData.Owner, id, "synthetickeepstep", 15, qtyStep: 0d).Ok);
        Assert.False(products.UpdateUnit(TestData.Owner, id, "synthetickeepstep", 15, qtyStep: -1d).Ok);
        Assert.False(products.UpdateUnit(TestData.Owner, id, "synthetickeepstep", 15, qtyStep: double.NaN).Ok);
        Assert.False(products.UpdateUnit(TestData.Owner, id, "synthetickeepstep", 15, qtyStep: double.PositiveInfinity).Ok);
        Assert.False(products.UpdateUnit(TestData.Owner, id, "synthetickeepstep", 15, qtyStep: 1000000001d).Ok);

        var kept = products.GetUnits(activeOnly: false).Value!.Single(row => row.Id == id);
        Assert.Equal(0.5d, kept.QtyStep, 9);
        Assert.Equal(15, kept.SortOrder);
    }

    [Fact]
    public void UpdateUnit_WholeOnly_RepairsInheritedFractionalStep_AndRefusesExplicitOne()
    {
        using var test = new TestDatabase();
        var products = Service(test);

        var added = products.AddUnit(TestData.Owner, "syntheticwholeafter", qtyStep: 0.5d);
        Assert.True(added.Ok, added.Error);
        var id = added.Value;

        // Flipping to whole-only WITHOUT a step change repairs the inherited 0.5 to the next whole (1).
        var repaired = products.UpdateUnit(TestData.Owner, id, "syntheticwholeafter", 15, wholeOnly: true);
        Assert.True(repaired.Ok, repaired.Error);
        var afterRepair = products.GetUnits(activeOnly: false).Value!.Single(row => row.Id == id);
        Assert.True(afterRepair.WholeOnly);
        Assert.Equal(1d, afterRepair.QtyStep, 9);

        // A fractional step typed EXPLICITLY for an already whole-only unit is refused and kept out.
        var refused = products.UpdateUnit(TestData.Owner, id, "syntheticwholeafter", 15, wholeOnly: true, qtyStep: 0.5d);
        Assert.False(refused.Ok);
        Assert.Contains("whole step", refused.Error ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        var keptFraction = products.GetUnits(activeOnly: false).Value!.Single(row => row.Id == id);
        Assert.Equal(1d, keptFraction.QtyStep, 9);

        Assert.True(products.UpdateUnit(TestData.Owner, id, "syntheticwholeafter", 15, qtyStep: 2d).Ok);
        Assert.True(products.GetUnits(activeOnly: false).Value!.Single(row => row.Id == id).QtyStep == 2d);
    }

    private static ProductService Service(TestDatabase test) => new(test.Database, test.Audit, test.Log);
}
