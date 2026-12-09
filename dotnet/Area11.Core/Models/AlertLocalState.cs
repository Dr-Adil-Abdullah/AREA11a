namespace Area11.Core.Models;

/// <summary>
/// Per-computer presentation state for one stable alert/event identity. Severity and whether the
/// underlying condition is active are derived from the shop data; they are intentionally not stored
/// here. The local store uses these timestamps only for read/ack and notification snooze behavior.
/// </summary>
public sealed class AlertLocalState
{
    public string AlertKey { get; set; } = string.Empty;

    /// <summary>Null until this event is read/acknowledged on this computer.</summary>
    public string? ReadAt { get; set; }

    /// <summary>Null unless notifications for this identity are locally snoozed.</summary>
    public string? SnoozeUntil { get; set; }

    public string UpdatedAt { get; set; } = string.Empty;

    public bool IsRead => ReadAt is not null;
}
