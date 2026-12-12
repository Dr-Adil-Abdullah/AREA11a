using Area11.Core.Utils;

namespace Area11.Core.Services;

/// <summary>
/// The transaction id of an online payment, and the one question the owner asked about it
/// (Part 3; his words: "transaction id is only a warning - 600 + 400 is fine, 600 + 600 is a hard
/// warning").
///
/// **What he meant, in the shop's language.** A wallet payment has a reference number from the
/// wallet. On a split bill the online part may be more than one transfer: Rs 600 from one wallet
/// and Rs 400 from another is two real transfers and perfectly normal. But **the same reference
/// used twice on the same bill** is the same money counted twice - a double entry, not a split.
/// That is the only case that earns a warning, and it is the case this class refuses.
///
/// **Why a refusal and not a repair.** The program never edits a reference number. If the same one
/// repeats, the honest answer is "check this" and leave the rows exactly as the owner typed them.
///
/// **Why the numbers are read, not the text.** "600+400" is a shape, not a value: the cashier may
/// type "600,400", "600 + 400" or "600 | 400", and each is the same bill - two transfers. So the
/// text is read for its **numbers**, exactly as they were written, and only a repeated number is
/// refused. A reference that has no digits (a bank's letter code) is a single reference and is
/// accepted beside anything else, because it cannot be "the same number twice".
/// </summary>
public static class OnlineReference
{
    /// <summary>How many characters of a reference are kept. Long enough for any wallet, short enough to print.</summary>
    public const int MaxLength = 40;

    /// <summary>
    /// Reads a typed reference into the parts the counter should talk about.
    ///
    /// Returns the **distinct** numbers it contains, in the order they were typed, and whether the
    /// same number appeared twice. Text with no digits is returned as one part (the trimmed text),
    /// so a letter-only code still has a name in a message.
    /// </summary>
    public static ReferenceReading Read(string? text)
    {
        var clean = (text ?? string.Empty).Trim();

        if (clean.Length == 0)
        {
            // No reference is not an error: most wallets send the id by SMS and the cashier may not
            // have it yet. The owner's rule is a warning, never a block - so silence is allowed here.
            return new ReferenceReading(Array.Empty<string>(), Array.Empty<string>(), false, clean);
        }

        var parts = Split(clean);
        var seen = new List<string>();
        var repeated = new List<string>();

        foreach (var part in parts)
        {
            if (seen.Any(item => string.Equals(item, part, StringComparison.Ordinal)))
            {
                if (!repeated.Any(item => string.Equals(item, part, StringComparison.Ordinal)))
                {
                    repeated.Add(part);
                }

                continue;
            }

            seen.Add(part);
        }

        return new ReferenceReading(parts, seen, repeated.Count > 0, clean);
    }

    /// <summary>
    /// The reference as the paper and the row should hold it: trimmed, cut to
    /// <see cref="MaxLength"/>, and with the same number written once - because the row records
    /// what was received, and the same transfer cannot have been received twice.
    /// </summary>
    public static string? Normalise(string? text)
    {
        var reading = Read(text);

        if (reading.Clean.Length == 0)
        {
            return null;
        }

        var kept = reading.Parts.Count == 1
            ? reading.Parts[0]
            : string.Join("+", reading.DistinctParts);

        return kept.Length <= MaxLength ? kept : kept[..MaxLength];
    }

    /// <summary>
    /// The sentence the counter shows when the same reference was typed twice. It names the
    /// numbers, because "duplicate" alone tells the cashier nothing to look for, and it tells him
    /// what to do next rather than only what is wrong.
    /// </summary>
    public static string RepeatedMessage(ReferenceReading reading)
    {
        var numbers = string.Join(", ", reading.RepeatedParts);

        return "The same transaction id (" + numbers + ") was entered more than once on this bill. "
               + "One transfer can only be received once - check the wallet's message and give each "
               + "transfer its own id, or leave the second one out.";
    }

    /// <summary>
    /// The way out, in the same sentence as the refusal. The owner's standing rule is that nothing
    /// may ever block silently: every block carries its reason AND what to do next - here, correct
    /// the field (the cart is never lost, so the cashier fixes one number and saves again).
    /// </summary>
    public const string RepeatedFix =
        "Correct the transaction id under the online amount (one id per transfer, for example "
        + "600+400), or clear the field if the wallet has not sent the id yet. The bill and the cart "
        + "are unchanged - nothing was saved.";

    /// <summary>One reference, read: what was typed, the parts, and whether a part repeated.</summary>
    public sealed record ReferenceReading(
        IReadOnlyList<string> Parts,
        IReadOnlyList<string> DistinctParts,
        bool HasRepeat,
        string Clean)
    {
        /// <summary>The parts that appeared more than once. Empty when the reference is clean.</summary>
        public IReadOnlyList<string> RepeatedParts =>
            Parts.Where(part => Parts.Count(item => string.Equals(item, part, StringComparison.Ordinal)) > 1)
                 .Distinct(StringComparer.Ordinal)
                 .ToList();
    }

    /// <summary>
    /// Splits on the separators a cashier actually types between two ids. A number is read whole:
    /// "600-400" is two ids even though the dash is also a minus sign, because a reference any
    /// wallet prints has no arithmetic in it.
    /// </summary>
    private static List<string> Split(string clean)
    {
        var parts = new List<string>();
        var current = new System.Text.StringBuilder();
        var hasDigit = false;

        foreach (var character in clean)
        {
            var separator = character is '+' or ',' or '|' or '/' or ';' or '-' or '&'
                            || char.IsWhiteSpace(character);

            if (separator)
            {
                if (current.Length > 0)
                {
                    parts.Add(current.ToString());
                    current.Clear();
                    hasDigit = false;
                }

                continue;
            }

            current.Append(character);
            hasDigit |= char.IsDigit(character);
        }

        if (current.Length > 0)
        {
            parts.Add(current.ToString());
        }

        // Text without a single digit is one reference (a bank's letter code), never many. Splitting
        // it on spaces would invent parts the owner never wrote.
        if (!hasDigit && parts.Count == 0)
        {
            return new List<string> { clean };
        }

        if (!clean.Any(char.IsDigit))
        {
            return new List<string> { clean };
        }

        return parts;
    }
}
