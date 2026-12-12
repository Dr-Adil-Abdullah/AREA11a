using Area11.Core.Utils;

namespace Area11.Core.Models;

/// <summary>
/// The two lists a name can belong to (owner's point D, 2026-12-03). They are separate on purpose:
/// the owner said a customer's area is NOT the same thing as a supplier's city - a customer lives in
/// a mohalla of this town, a supplier delivers from another city. Keeping them apart means the
/// supplier dropdown is not filled with fifty customer areas.
/// </summary>
public static class PlaceKind
{
    public const string Customer = "customer";
    public const string Supplier = "supplier";
    public const string Any = "any";

    public static bool IsKnown(string? kind) =>
        kind is Customer or Supplier or Any;

    public static string Clean(string? kind) =>
        IsKnown((kind ?? string.Empty).Trim().ToLowerInvariant()) ? (kind ?? string.Empty).Trim().ToLowerInvariant() : Any;

    /// <summary>What the screen calls this list - never the raw column value.</summary>
    public static string LabelFor(string? kind) => Clean(kind) switch
    {
        Supplier => "Supplier city",
        Customer => "Customer area",
        _ => "Place"
    };
}

/// <summary>One name in the place list. `Type` is one of <see cref="PlaceKind"/>.</summary>
public sealed class Place
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Stable key used by partner spreadsheets; unlike a place name it is never guessed.</summary>
    public string? ExternalId { get; set; }

    public string Type { get; set; } = PlaceKind.Any;

    public bool Active { get; set; } = true;

    /// <summary>How many live records point at this name; shown before it is put away.</summary>
    public int InUse { get; set; }

    public string Label => string.IsNullOrWhiteSpace(Name) ? "—" : Name;
}

/// <summary>
/// The words the place box shows about a person's place, and the one place that decides them, so a
/// customer's line and a supplier's line can never describe the same situation differently.
/// </summary>
public static class PlaceWords
{
    /// <summary>A record saved before the list existed, or one saved without a place.</summary>
    public const string NotSet = "Place not set";

    /// <summary>A place that was put away still shows its name - never a blank or an id.</summary>
    public const string PutAwaySuffix = " (put away)";

    /// <summary>What the dropdown's hint says; the same sentence for both lists.</summary>
    public const string ChooseOrAdd = "Pick from the list, or type a new name and press Add.";

    /// <summary>
    /// The honest "nothing chosen" line for a NEW record's dropdown (point G, 2026-12-03). Without it
    /// a combo box with no selection is blank, and the page's loader - which used to pick the first
    /// line - would quietly give the next customer the previous customer's area. An id of 0 is never
    /// a place, so the save stores "no place" exactly as it should.
    /// </summary>
    public const string NoPlaceChoice = "— no place —";

    /// <summary>The first line of a new-record dropdown: the explicit "no place" choice, always first.</summary>
    public static Place NoPlace(IList<Place> options)
    {
        var line = options.OfType<Place>().FirstOrDefault(place => place.Id == 0);

        if (line is null)
        {
            line = new Place { Id = 0, Name = NoPlaceChoice, Type = PlaceKind.Any, Active = true };
            options.Insert(0, line);
        }

        return line;
    }

    public static string Text(string? name, bool active)
    {
        if (string.IsNullOrWhiteSpace(name)) return NotSet;
        return active ? name.Trim() : name.Trim() + PutAwaySuffix;
    }
}

/// <summary>
/// The limits owner's point D is allowed to grow to. Written down so a later change is a decision,
/// not an accident: a customer's photo list stays at three, and the product list is not touched here.
/// </summary>
public static class PlaceLimits
{
    /// <summary>The owner's number for a customer: up to three pictures.</summary>
    public const int CustomerPhotos = 3;
}

/// <summary>
/// The credit limit is a **warning**, never a refusal (owner's point D, 2026-12-03). The owner said a
/// new customer's limit must be recordable even when it is lower than what they already owe - the
/// shop writes the figure down and is told what it means; it is not stopped.
///
/// This class holds the sentence, so the customer form and the customer editor say the same thing.
/// The limit itself is still money: only the owner or a manager may change it (F-11), and the bill
/// still enforces it at the counter - nothing here loosens that.
/// </summary>
public static class CreditLimitWords
{
    /// <summary>
    /// The sentence to show beside a limit that is below the current udhaar, or null when the limit
    /// is zero (no limit) or the udhaar still fits under it.
    /// </summary>
    public static string? BelowUdhaar(long creditLimitPaisa, long balancePaisa)
    {
        if (creditLimitPaisa <= 0) return null;              // 0 = no limit, so nothing to warn about
        if (balancePaisa < 0) return null;                   // the shop owes them; the limit is not reached
        if (creditLimitPaisa >= balancePaisa) return null;
        return "This limit is below what they already owe (" + Money.Format(balancePaisa)
            + "). It is saved as typed; the counter will still enforce it on the next credit bill.";
    }

    /// <summary>
    /// The sentence for a limit the person typed but the shop has decided only an owner may set -
    /// shown when a cashier's form quietly does not send a limit at all.
    /// </summary>
    public const string OwnerOnly =
        "Only the owner or a manager can set the credit limit; the rest of this form is saved.";
}
