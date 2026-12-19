using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>
/// The owner's part A: editing the rate on the counter must NOT move "Original Rs".
/// A 5 g item whose saved rate is Rs 300, typed down to Rs 250, has to read
/// Original Rs 300 · Discount Rs 50 · Discount % 16.7% · Final Rs 250.
/// </summary>
public class PosOriginalPriceTests
{
    [Fact]
    public void The_owner_example_keeps_the_saved_300_as_original()
    {
        const long savedRate = 30000;   // Rs 300 for the 5 g unit, as saved in the medicine
        const long typedFinal = 25000;  // Rs 250 typed at the counter

        var original = LineMoneyDisplay.OriginalPaisa(1, savedRate);

        Assert.Equal(30000, original);                 // never 500, never the typed rate
        Assert.Equal(5000, LineMoneyDisplay.DiscountPaisa(original, typedFinal));
        Assert.Equal("16.7%", LineMoneyDisplay.DiscountPercentText(original, typedFinal));

        var (originalText, discountText, percentText) = LineMoneyDisplay.Texts(original, typedFinal);
        Assert.Equal("Rs 300", originalText);
        Assert.Equal("−Rs 50", discountText);
        Assert.Equal("16.7%", percentText);
    }

    [Fact]
    public void An_untouched_line_shows_no_discount()
    {
        var original = LineMoneyDisplay.OriginalPaisa(1, 30000);

        Assert.Equal(0, LineMoneyDisplay.DiscountPaisa(original, 30000));
        Assert.Equal("0%", LineMoneyDisplay.DiscountPercentText(original, 30000));

        var (_, discountText, _) = LineMoneyDisplay.Texts(original, 30000);
        Assert.Equal("Rs 0", discountText);  // no "−Rs 0"
    }

    [Fact]
    public void The_saved_rate_times_a_fractional_quantity_is_the_original()
    {
        // 2.5 grams at Rs 300 per gram = Rs 750, so edits cannot inflate the original.
        var original = LineMoneyDisplay.OriginalPaisa(2.5, 30000);

        Assert.Equal(75000, original);
        Assert.Equal(25000, LineMoneyDisplay.DiscountPaisa(original, 50000));
        Assert.Equal("33.3%", LineMoneyDisplay.DiscountPercentText(original, 50000));
    }

    [Fact]
    public void A_higher_special_rate_is_never_a_negative_discount()
    {
        var original = LineMoneyDisplay.OriginalPaisa(1, 30000);

        Assert.Equal(0, LineMoneyDisplay.DiscountPaisa(original, 35000));
        Assert.Equal("0%", LineMoneyDisplay.DiscountPercentText(original, 35000));
    }

    [Fact]
    public void Nonsense_input_shows_zero_rather_than_a_crash()
    {
        Assert.Equal(0, LineMoneyDisplay.OriginalPaisa(0, 30000));
        Assert.Equal(0, LineMoneyDisplay.OriginalPaisa(-2, 30000));
        Assert.Equal(0, LineMoneyDisplay.OriginalPaisa(1, 0));
        Assert.Equal(0, LineMoneyDisplay.OriginalPaisa(double.NaN, 30000));
        Assert.Equal("0%", LineMoneyDisplay.DiscountPercentText(0, 0));
    }

    [Fact]
    public void The_percentage_is_rounded_to_one_decimal()
    {
        // Rs 250 off Rs 300 is 83.33...% - one decimal, invariant point, so the grid never wobbles.
        Assert.Equal("83.3%", LineMoneyDisplay.DiscountPercentText(30000, 5000));

        // Two thirds is 66.666...%, shown as 66.7%.
        Assert.Equal("66.7%", LineMoneyDisplay.DiscountPercentText(30000, 10000));
    }
}
