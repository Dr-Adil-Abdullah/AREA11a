namespace Area11.Core.Utils;

/// <summary>
/// The four money cells a counter line shows, worked out in ONE place so the screen, the tests and
/// the receipt can never disagree about what "original" means.
///
/// The owner's rule (2026-12-02, part A): "Original Rs" is the medicine's **saved** selling rate
/// times the quantity - NOT the rate a cashier typed over it. A 5 g item saved at Rs 300, typed
/// down to Rs 250 on the counter, must read:
///
///   Original Rs 300 · Discount Rs 50 · Discount % 16.7% · Final Rs 250
///
/// so the shop can see at a glance how much was given away and from which price.
/// </summary>
public static class LineMoneyDisplay
{
    /// <summary>
    /// The shelf price a counter edit may save permanently. The cashier types a rate **per the
    /// line's selected unit** (a strip of 10 costs Rs 250); the medicine's own saved price is for
    /// **one base unit** (one tablet), so the typed rate is divided back by the pack size.
    ///
    /// Returns 0 when it cannot be known - no pack information, or a nonsense rate. Callers must
    /// treat 0 as "refuse the permanent tick", never as "write zero": a wrong shelf price would
    /// silently re-price every future bill of that medicine.
    /// </summary>
    public static long ShelfPriceFromUnitRate(long unitRatePaisa, double perUnit)
    {
        if (unitRatePaisa <= 0 || !double.IsFinite(perUnit) || perUnit <= 0)
        {
            return 0;
        }

        return Calc.Round(unitRatePaisa / perUnit);
    }

    /// <summary>Original amount in paisa: quantity × the SAVED rate of one unit, rounded exactly.</summary>
    public static long OriginalPaisa(double quantity, long savedRatePaisa)
    {
        if (!double.IsFinite(quantity) || quantity <= 0 || savedRatePaisa <= 0)
        {
            return 0;
        }

        return Calc.Round(quantity * savedRatePaisa);
    }

    /// <summary>
    /// The money taken off this line: original − final. Never negative - a special rate that is
    /// HIGHER than the shelf price is a surcharge, and printing it as a negative discount would be
    /// a lie on the bill.
    /// </summary>
    public static long DiscountPaisa(long originalPaisa, long finalPaisa) =>
        Math.Max(0, originalPaisa - finalPaisa);

    /// <summary>
    /// That discount as a percentage of the original, one decimal, already formatted for the grid.
    /// "0%" when nothing came off, and never a division by zero.
    /// </summary>
    public static string DiscountPercentText(long originalPaisa, long finalPaisa)
    {
        var discount = DiscountPaisa(originalPaisa, finalPaisa);

        if (originalPaisa <= 0 || discount == 0)
        {
            return "0%";
        }

        var percent = discount * 100m / originalPaisa;
        return percent.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "%";
    }

    /// <summary>"Rs 300", "−Rs 50" and "0%" for the three cells beside the final amount.</summary>
    public static (string Original, string Discount, string Percent) Texts(long originalPaisa, long finalPaisa)
    {
        var discount = DiscountPaisa(originalPaisa, finalPaisa);

        return (Money.Format(originalPaisa),
                discount == 0 ? "Rs 0" : "−" + Money.Format(discount),
                DiscountPercentText(originalPaisa, finalPaisa));
    }
}
