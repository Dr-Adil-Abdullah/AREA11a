namespace Area11.Core.Models;

/// <summary>Pure owner-layout rules shared by the service and the popup view model.</summary>
public static class PhysicalAuditLayoutRules
{
    public const int MaximumCustomNameLength = 8;

    /// <summary>Blank means automatic. Every other name is ASCII letters/numbers only, at most 8.</summary>
    public static string? CustomNameError(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (!string.Equals(value, value.Trim(), StringComparison.Ordinal))
            return "A name cannot start or end with a space.";
        if (value.Length > MaximumCustomNameLength)
            return "A custom name can contain at most 8 characters.";
        foreach (var character in value)
        {
            if (character is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or >= '0' and <= '9') continue;
            return "Use only English letters and numbers. Dash and space are not allowed.";
        }
        return null;
    }

    public static int NextRowNumber(IEnumerable<PhysicalAuditDimension>? rows)
    {
        var maximum = rows?.Select(row => row.Number).DefaultIfEmpty(0).Max() ?? 0;
        return maximum == int.MaxValue ? int.MaxValue : maximum + 1;
    }

    public static int NextColumnNumber(IEnumerable<PhysicalAuditDimension>? columns)
    {
        var maximum = columns?.Select(column => column.Number).DefaultIfEmpty(0).Max() ?? 0;
        return maximum == int.MaxValue ? int.MaxValue : maximum + 1;
    }

    /// <summary>
    /// A single-letter sequence may suggest the next letter after the greatest existing letter;
    /// skipped letters are never filled. Multi-letter names such as CA/CB require the owner to type.
    /// </summary>
    public static string? SuggestColumnName(IEnumerable<PhysicalAuditDimension>? columns,
        out bool ownerNameRequired)
    {
        var names = columns?.Select(column => column.CustomName)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name!.Trim())
            .ToList() ?? new List<string>();
        ownerNameRequired = false;
        if (names.Count == 0) return null;
        if (names.Any(name => name.Length != 1 || !IsAsciiLetter(name[0])))
        {
            ownerNameRequired = true;
            return null;
        }

        var greatest = names.Max(name => char.ToUpperInvariant(name[0]));
        if (greatest >= 'Z')
        {
            ownerNameRequired = true;
            return null;
        }
        return ((char)(greatest + 1)).ToString();
    }

    private static bool IsAsciiLetter(char value) => value is >= 'A' and <= 'Z' or >= 'a' and <= 'z';
}
