namespace Area11.Core.Models;

/// <summary>
/// One correction to a supplier (owner's point E, 2026-12-03). The owner asked that everything he
/// types when creating a supplier can be corrected afterwards - this never existed before: there was
/// CreateSupplier and nothing to fix a typo with.
///
/// The same three promises as the customer editor:
///   • **nothing moves but these fields.** `balance_paisa` is history; this type cannot reach it.
///   • **null means "leave it alone"**, so an older caller (a purchase page that fixes a phone) does
///     not clear a city or a limit it knows nothing about. 0 on the limit or the place is a REAL
///     instruction: clear it.
///   • **a refusal changes nothing** - the whole correction is one transaction.
/// </summary>
public sealed class SupplierEditInput
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Phone { get; set; }

    public string? Agency { get; set; }

    /// <summary>The note the owner keeps about this company. Null = leave the stored note alone.</summary>
    public string? Notes { get; set; }

    /// <summary>The street address. Null = leave it, "" = clear it (point G; same rule as the note).</summary>
    public string? Address { get; set; }

    /// <summary>null = leave the place alone; 0 = clear it; a positive id must exist and be live.</summary>
    public int? PlaceId { get; set; }

    /// <summary>null = leave the limit alone; 0 = block new credit; any other value is paisa.</summary>
    public long? CreditLimitPaisa { get; set; }

    /// <summary>What the page last read, so a second counter's change is not overwritten silently.</summary>
    public EditVersion? Expected { get; set; }
}

/// <summary>What was stored, plus anything the owner should read before walking away.</summary>
public sealed class SupplierEditResult
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Phone { get; set; }

    public string? Agency { get; set; }

    public string? Notes { get; set; }

    public string? Address { get; set; }

    public int PlaceId { get; set; }

    public long CreditLimitPaisa { get; set; }

    public List<string> Warnings { get; } = new();

    public string LimitLabel => CreditLimitPaisa <= 0 ? "0 (no new credit)" : Utils.Money.Format(CreditLimitPaisa);
}
