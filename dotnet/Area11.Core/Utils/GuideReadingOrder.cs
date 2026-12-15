namespace Area11.Core.Utils;

/// <summary>
/// Flattens the authored guide tree into reading order: a topic, then its children in data order (pre-order).
/// Read-only projection for previous/next navigation. It owns no history, no storage and no UI;
/// structural Back (<see cref="GuideNavigation"/>) remains the only way Back is computed.
/// </summary>
public static class GuideReadingOrder
{
    /// <summary>Every topic exactly once, in the order a reader reaches it.</summary>
    public static IReadOnlyList<GuideTopic> Flatten(GuideLibrary library)
    {
        ArgumentNullException.ThrowIfNull(library);
        var ordered = new List<GuideTopic>();
        void Visit(GuideTopic topic)
        {
            ordered.Add(topic);
            foreach (var child in library.Children(topic.Id)) Visit(child);
        }
        foreach (var root in library.Roots) Visit(root);
        return Array.AsReadOnly(ordered.ToArray());
    }

    /// <summary>Position and neighbours in the reading order. -1 means "no such topic/neighbour".</summary>
    public static (int Index, int Previous, int Next) Neighbours(GuideLibrary library, string? currentId)
    {
        ArgumentNullException.ThrowIfNull(library);
        var ordered = Flatten(library);
        var index = -1;
        if (!string.IsNullOrEmpty(currentId))
        {
            for (var i = 0; i < ordered.Count; i++)
            {
                if (string.Equals(ordered[i].Id, currentId, StringComparison.Ordinal)) { index = i; break; }
            }
        }
        var previous = index > 0 ? index - 1 : -1;
        var next = index >= 0 && index < ordered.Count - 1 ? index + 1 : -1;
        return (index, previous, next);
    }
}
