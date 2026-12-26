using Area11.Core.Utils;

namespace Area11.Core.Models;

public sealed class Category
{
    [System.Text.Json.Serialization.JsonIgnore]
    public EditVersion? EditVersion { get; internal set; }

    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public int? ParentId { get; set; }

    public int SortOrder { get; set; }

    public bool Active { get; set; } = true;

    /// <summary>The parent's current name for management/read views; never a historical snapshot.</summary>
    public string? ParentName { get; set; }

    /// <summary>Current products linked to this row. Putting the row away never deletes them.</summary>
    public int ProductCount { get; set; }

    public string ParentLabel => ParentName ?? "Top level";

    public string CatalogLabel => Active ? Name : Name + " (put away)";

    public string ActiveLabel => Active ? "Active" : "Put away";

    public override string ToString() => Name;
}

/// <summary>A managed base/strength unit. Names are canonical lower-case, case-insensitively unique.</summary>
public sealed class Unit
{
    [System.Text.Json.Serialization.JsonIgnore]
    public EditVersion? EditVersion { get; internal set; }

    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public bool Active { get; set; } = true;

    /// <summary>Whole stock quantities are required for this unit; the flag survives a rename.</summary>
    public bool WholeOnly { get; set; }

    /// <summary>Counter + / − step for this unit (D-125). Default 0.25; the owner sets it per unit.</summary>
    public double QtyStep { get; set; } = 0.25;

    public int SortOrder { get; set; }

    /// <summary>Current products using this as their stock-count base unit.</summary>
    public int ProductCount { get; set; }

    /// <summary>Current products using this only as a descriptive strength unit.</summary>
    public int StrengthCount { get; set; }

    public int UsageCount => ProductCount + StrengthCount;

    public string ActiveLabel => Active ? "Active" : "Put away";

    public string QuantityLabel => (WholeOnly ? "Whole units" : "Fractions allowed") + " · step " + Qty.Format(QtyStep);

    public string CatalogLabel => Active ? Name : Name + " (put away)";

    public override string ToString() => Name;
}

public sealed class Company
{
    [System.Text.Json.Serialization.JsonIgnore]
    public EditVersion? EditVersion { get; internal set; }

    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Phone { get; set; }

    public string? Notes { get; set; }

    /// <summary>The company's medical rep (F-44, Spec 8.3.3) - the man who comes on the visit day.</summary>
    public string? RepName { get; set; }

    public string? RepPhone { get; set; }

    /// <summary>1 = Monday ... 7 = Sunday; null = no fixed day.</summary>
    public int? VisitDay { get; set; }

    public bool Active { get; set; } = true;

    /// <summary>Owner-defined catalogue order; migration 026 adds this to existing company rows.</summary>
    public int SortOrder { get; set; }

    /// <summary>Current products linked to this row; historical documents are not counted or changed.</summary>
    public int ProductCount { get; set; }

    public string ActiveLabel => Active ? "Active" : "Put away";

    public override string ToString() => Name;
}

public sealed class Customer
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Phone { get; set; }

    /// <summary>Optional second contact number; NULL for customers saved before migration 059.</summary>
    public string? Phone2 { get; set; }

    /// <summary>A separate mailing/street address; never inferred from notes or the customer's area.</summary>
    public string? Address { get; set; }

    public string? Category { get; set; }

    public long CreditLimitPaisa { get; set; }

    public long BalancePaisa { get; set; }

    public int LoyaltyPoints { get; set; }

    public string? Photo { get; set; }

    public bool Active { get; set; } = true;

    /// <summary>The owner's customer account mark (migration 050); this is not a VIP price tier.</summary>
    public bool IsOwner { get; set; }

    /// <summary>
    /// The customer's area (owner's point D, 2026-12-03). 0 when nothing is set - which is the
    /// honest value for every customer saved before the list existed.
    /// </summary>
    public int PlaceId { get; set; }

    /// <summary>
    /// The owner's own note about this customer (point G, 2026-12-03): typed on the new-customer
    /// card, now visible on the correction card as well. NULL is a real value - "no note" - and is
    /// never turned into an empty string on the way in or out.
    /// </summary>
    public string? Notes { get; set; }

    public override string ToString() => Name;
}

public sealed class Supplier
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Agency { get; set; }

    public string? Phone { get; set; }

    public long BalancePaisa { get; set; }

    public string? Notes { get; set; }

    /// <summary>
    /// The company's street address (point G, 2026-12-03). The column existed since the first
    /// migration and the CSV import could fill it, but no screen ever showed it - so a typo the
    /// import brought in could not be corrected. NULL means "not written", not "empty".
    /// </summary>
    public string? Address { get; set; }

    public bool Active { get; set; } = true;

    /// <summary>
    /// The city this supplier delivers from (owner's point E, 2026-12-03), from the shared place
    /// list. 0 when nothing is set - never a guess.
    /// </summary>
    public int PlaceId { get; set; }

    /// <summary>
    /// The owner's ceiling on this company's newly unpaid payable. 0 = no new credit, never an
    /// unlimited option. Existing over-limit balances remain readable and are not rewritten.
    /// </summary>
    public long CreditLimitPaisa { get; set; }

    public override string ToString() => Name;
}
