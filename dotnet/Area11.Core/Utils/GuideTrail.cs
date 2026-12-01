namespace Area11.Core.Utils;

/// <summary>Measured breadcrumb projection only. Parent navigation remains GuideNavigation's job.</summary>
public sealed record GuideTrailSelection(IReadOnlyList<int> Visible, IReadOnlyList<int> Hidden);

public static class GuideTrail
{
    public static IReadOnlyList<GuideTopic> Ancestors(GuideLibrary library, GuideTopic topic)
    {
        var trail = new Stack<GuideTopic>();
        for (GuideTopic? current = topic; current is not null; current = library.Find(current.Parent)) trail.Push(current);
        return Array.AsReadOnly(trail.ToArray());
    }

    /// <summary>Widths include margins, already capped at half the actual viewport by the view.</summary>
    public static GuideTrailSelection Fit(double width, IReadOnlyList<double> widths, double moreWidth)
    {
        var visible = Enumerable.Range(0, widths.Count).ToList();
        var hidden = new List<int>();
        if (!double.IsFinite(width) || width <= 0) return new(visible.AsReadOnly(), hidden.AsReadOnly());
        int Rows()
        {
            var rows = 1; var used = 0.0;
            var items = visible.Select(index => widths[index]).ToList();
            if (hidden.Count > 0) items.Insert(Math.Min(1, items.Count), moreWidth);
            foreach (var size in items)
            {
                var item = double.IsFinite(size) ? Math.Clamp(size, 0, width) : width;
                if (used > 0 && used + item > width) { rows++; used = 0; }
                used += item;
            }
            return rows;
        }
        // Hide middle ancestors first, then root if necessary. Always retain parent/current.
        while (Rows() > 2 && visible.Count > 2)
        {
            var removeAt = visible.Count > 3 ? 1 : 0;
            hidden.Add(visible[removeAt]); visible.RemoveAt(removeAt);
        }
        hidden.Sort();
        return new(visible.AsReadOnly(), hidden.AsReadOnly());
    }

    public static (string English, string Urdu) Labels(GuideTopic topic) => topic.Id switch
    {
        "system.settings" => ("Settings", "سیٹنگز"),
        "system.settings.fields" => ("Fields", "فیلڈز"),
        "system.settings.fields.native" => ("Built-in Fields", "بلٹ اِن فیلڈز"),
        "sales.pos" => ("Counter", "کاؤنٹر"),
        "sales.pos.search" => ("Search & Cart", "چیز تلاش کرنا اور کارٹ"),
        _ when topic.Parent.Length == 0 => (GuideHomeCards.Describe(topic.Id).English, topic.Title),
        _ => (string.Empty, topic.Title)
    };
}
