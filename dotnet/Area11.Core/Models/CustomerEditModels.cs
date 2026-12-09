using Area11.Core.Utils;

namespace Area11.Core.Models;

/// <summary>
/// What the khata page sends when the owner corrects a customer (F-11, Spec 17.3).
/// </summary>
public sealed class CustomerEditInput
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Phone { get; set; }

    /// <summary>Second contact number; null leaves the stored value unchanged, empty clears it.</summary>
    public string? Phone2 { get; set; }

    /// <summary>Separate multiline address; null leaves the stored value unchanged, empty clears it.</summary>
    public string? Address { get; set; }

    /// <summary>normal | vip | doctor - the same three words the bill uses for rates.</summary>
    public string Category { get; set; } = "normal";

    /// <summary>
    /// null means **leave the limit alone**: a cashier may fix a phone number but must not touch
    /// money. 0 means "no limit" (the same rule the bill uses in EnforceCreditLimit).
    /// </summary>
    public long? CreditLimitPaisa { get; set; }

    /// <summary>
    /// The customer's area (owner's point D, 2026-12-03). A **null** place means "leave it alone" -
    /// the same meaning as the limit above, so an older caller that knows nothing about places
    /// cannot wipe one by saving a phone number. 0 is a real instruction: clear the place.
    /// </summary>
    public int? PlaceId { get; set; }

    /// <summary>
    /// The note (point G, 2026-12-03). null means **leave the stored note alone** - the same rule the
    /// place and the limit follow, so a page that only fixes a phone cannot wipe a note. An empty
    /// string is a real instruction: the note is cleared.
    /// </summary>
    public string? Notes { get; set; }
}

/// <summary>What was stored, and anything the owner should read before he walks away.</summary>
public sealed class CustomerEditResult
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public long CreditLimitPaisa { get; set; }

    public bool LimitChanged { get; set; }

    public long OldLimitPaisa { get; set; }

    /// <summary>The note as it is stored after the save (point G; null means no note).</summary>
    public string? Notes { get; set; }

    public string? Phone2 { get; set; }

    public string? Address { get; set; }

    /// <summary>True only when this save really changed the note - the audit and the message use it.</summary>
    public bool NoteChanged { get; set; }

    /// <summary>Things that are allowed but must be said out loud (a shared phone, a limit under the udhaar).</summary>
    public List<string> Warnings { get; } = new();

    public bool HasWarning => Warnings.Count > 0;

    public string WarningText => string.Join(" ", Warnings);

    public string LimitLabel => CreditLimitPaisa <= 0 ? "no limit" : Money.Format(CreditLimitPaisa);
}
