namespace Area11.Core.Utils;

/// <summary>Read-only presentation choice over existing guide data; no new navigation level or shop I/O.</summary>
public sealed class GuidePage
{
    private GuidePage(GuideLibrary library, GuideTopic topic)
    {
        Topic = topic;
        Children = Array.AsReadOnly(library.Children(topic.Id).ToArray());
        Headings = Array.AsReadOnly(topic.Blocks.Select((block, index) => new { block, index })
            .Where(item => item.block.Kind == "heading")
            .Select(item => new GuideHeading(item.index, item.block.Text)).ToArray());
    }

    public GuideTopic Topic { get; }
    public IReadOnlyList<GuideTopic> Children { get; }
    public IReadOnlyList<GuideHeading> Headings { get; }
    public bool IsDirectory => Children.Count > 0;

    public static GuidePage? Find(GuideLibrary library, string id)
    {
        ArgumentNullException.ThrowIfNull(library);
        var topic = library.Find(id);
        return topic is null ? null : new GuidePage(library, topic);
    }
}

/// <summary>Current document block location, not a persisted resume ID.</summary>
public sealed record GuideHeading(int BlockIndex, string Title);
