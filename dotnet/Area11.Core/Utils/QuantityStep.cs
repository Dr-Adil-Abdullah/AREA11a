using System.Globalization;

namespace Area11.Core.Utils;

/// <summary>What the counter quantity editor made of the typed text.</summary>
public enum QuantityEditStatus
{
    /// <summary>A positive quantity within the sanity ceiling.</summary>
    Ok,
    /// <summary>Nothing typed — never treated as zero.</summary>
    Empty,
    /// <summary>Not a number, or a negative quantity.</summary>
    Invalid,
    /// <summary>Above the sanity ceiling far above any shelf.</summary>
    TooLarge,
    /// <summary>Exactly zero; needs an explicit confirmation before the line disappears.</summary>
    Zero
}

/// <summary>Result of <see cref="QuantityStep.Evaluate"/>.</summary>
public readonly record struct QuantityEditResult(QuantityEditStatus Status, double Value);

/// <summary>
/// PT-131 / D-125 — the counter cart's quantity rules (portion 5). Pure logic only: no I/O, no UI,
/// no storage. The +/- buttons move by the managed unit's step; typed text may hold any decimal;
/// whole-only rows must keep the base-unit demand a whole number; nothing commits above stock.
/// Quantities are REAL (double), same contract as <see cref="Qty"/>.
/// </summary>
public static class QuantityStep
{
    /// <summary>The owner-decided default used until a managed unit row says otherwise.</summary>
    public const double DefaultStep = 0.25d;

    /// <summary>Far above any pharmacy shelf; blocks nonsense, never real stock.</summary>
    public const double MaxQuantity = 1_000_000_000d;

    /// <summary>A stored step is usable only if it is finite and above zero.</summary>
    public static bool IsValidStep(double step) => double.IsFinite(step) && step > 0d;

    /// <summary>Whole-only rows step by at least one whole unit; everything else keeps its stored step.</summary>
    public static double Effective(double stored, bool wholeOnly)
    {
        if (!IsValidStep(stored))
        {
            return wholeOnly ? 1d : DefaultStep;
        }

        // Steps are validated positive, so half-up == away-from-zero here; Math.Round is reserved to Calc.
        return wholeOnly ? Math.Max(1d, Math.Floor(stored + 0.5d)) : stored;
    }

    /// <summary>True when the value is a finite whole number within binary tolerance.</summary>
    public static bool IsWholeNumber(double value)
    {
        if (!double.IsFinite(value))
        {
            return false;
        }

        var floor = Math.Floor(value);
        return Math.Abs(value - floor) < 1e-9d || Math.Abs(value - (floor + 1d)) < 1e-9d;
    }

    /// <summary>Rounds binary dust away from values that came from 0.25-style steps; away-from-zero at the 6th decimal.</summary>
    public static double Snap(double value)
    {
        var scaled = value * 1_000_000d;
        var rounded = scaled >= 0d ? Math.Floor(scaled + 0.5d) : Math.Ceiling(scaled - 0.5d);
        return rounded / 1_000_000d;
    }

    /// <summary>Evaluates typed text without deciding what zero means (the caller confirms removal).</summary>
    public static QuantityEditResult Evaluate(string? text)
    {
        var clean = (text ?? string.Empty).Trim().Replace(",", string.Empty, StringComparison.Ordinal);
        if (clean.Length == 0)
        {
            return new QuantityEditResult(QuantityEditStatus.Empty, 0d);
        }

        if (!double.TryParse(clean, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) || !double.IsFinite(parsed))
        {
            return new QuantityEditResult(QuantityEditStatus.Invalid, 0d);
        }

        if (parsed < 0d)
        {
            return new QuantityEditResult(QuantityEditStatus.Invalid, 0d);
        }

        if (parsed > MaxQuantity)
        {
            return new QuantityEditResult(QuantityEditStatus.TooLarge, 0d);
        }

        return parsed == 0d
            ? new QuantityEditResult(QuantityEditStatus.Zero, 0d)
            : new QuantityEditResult(QuantityEditStatus.Ok, parsed);
    }

    /// <summary>One press of + or − from the current quantity.</summary>
    public static double Advance(double current, double step, int direction) =>
        Snap(current + Math.Sign(direction) * step);

    /// <summary>True when the requested base-unit demand fits the on-hand base stock (binary tolerance only). A negative demand is not "within stock".</summary>
    public static bool WithinStock(double requestedBase, double availableBase) =>
        double.IsFinite(requestedBase) && requestedBase >= 0d
        && requestedBase <= Math.Max(0d, availableBase) + Math.Max(1e-9d, Math.Abs(requestedBase) * 1e-12d);
}
