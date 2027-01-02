using Area11.Core.Services;

namespace Area11.Desktop;

/// <summary>
/// TEST DATA must never read or change the Windows Run keys. Every write is refused; reads report
/// only the absence of a test-owned entry, never the state of the real shop's startup entries.
/// </summary>
internal sealed class TestDataAutoStartStore : ICheckedAutoStartStore
{
    public AutoStartEntry Capture() => throw new InvalidOperationException(
        "TEST DATA mode never reads Windows startup entries.");


    public void Replace(AutoStartEntry expected, AutoStartEntry replacement) => Refuse();

    public void Enable(string exePath) => Refuse();

    public void Disable() => Refuse();

    public bool IsEnabled() => false;

    private static void Refuse() => throw new InvalidOperationException(
        "TEST DATA mode never reads or changes Windows startup entries.");
}
