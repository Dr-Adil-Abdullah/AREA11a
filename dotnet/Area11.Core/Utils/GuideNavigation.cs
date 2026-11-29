namespace Area11.Core.Utils;

/// <summary>
/// Read-only guide location, not browser click history. A direct search/context link still goes
/// back through its structural parents. False from TryGoBack asks the host to close at home.
/// </summary>
public sealed class GuideNavigation
{
    private readonly GuideLibrary _library;

    public GuideNavigation(GuideLibrary library)
    {
        ArgumentNullException.ThrowIfNull(library);
        _library = library;
    }

    public GuideTopic? Current { get; private set; }

    public bool TryOpen(string id)
    {
        var topic = _library.Find(id);
        if (topic is null) return false;
        Current = topic;
        return true;
    }

    public void Reset() => Current = null;

    public bool TryGoBack()
    {
        if (Current is null) return false;
        Current = _library.Find(Current.Parent);
        return true;
    }
}
