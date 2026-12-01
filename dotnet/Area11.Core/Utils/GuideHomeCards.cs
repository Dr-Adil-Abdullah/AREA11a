namespace Area11.Core.Utils;

/// <summary>Presentation labels only. Does not create roots, change guide content or read a shop.</summary>
public sealed record GuideHomeCard(string English, string Urdu, string Purpose, string Icon);

public static class GuideHomeCards
{
    public static GuideHomeCard Describe(string id) => id switch
    {
        "sales" => new("Sales", "سیل", "فروخت کے کام کی رہنمائی", "receipt"),
        "stock" => new("Stock", "سٹاک", "خریداری اور سٹاک کی رہنمائی", "box"),
        "customers" => new("Customers", "کسٹمرز", "کسٹمرز کے کام کی رہنمائی", "people"),
        "money" => new("Money", "منی", "مالی کام اور رپورٹ کی رہنمائی", "wallet"),
        "system" => new("System", "سسٹم", "سیٹنگز اور نظام کی رہنمائی", "sliders"),
        "basics" => new("Basics", "شروعات", "استعمال کی بنیادی باتیں", "book"),
        _ => new("Guide", "رہنمائی", "موضوع کھول کر رہنمائی پڑھیں", "book")
    };

    /// <summary>Uses actual card/viewport DIPs, not outer window pixels. No saved preference yet.</summary>
    public static int ColumnsFor(double availableWidth, double measuredCardWidth, bool pinned)
    {
        if (!double.IsFinite(availableWidth) || !double.IsFinite(measuredCardWidth)
            || availableWidth <= 0 || measuredCardWidth <= 0) return 1;
        var maximum = pinned ? 2 : 3;
        // Initial spacious-reading budget in client DIPs, NOT a claimed Windows measurement.
        // Keep the approved small-window two-column cap even with a compact fallback font.
        if (availableWidth < 1100) maximum = Math.Min(maximum, 2);
        return (int)Math.Clamp(Math.Floor(availableWidth / measuredCardWidth), 1, maximum);
    }
}
