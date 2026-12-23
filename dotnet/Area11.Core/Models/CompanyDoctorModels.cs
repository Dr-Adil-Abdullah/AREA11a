using Area11.Core.Utils;

namespace Area11.Core.Models;

/// <summary>
/// One doctor as the **company** sheet shows him (owner's point B, 2026-12-03).
///
/// A doctor is still a customer whose category is "doctor" (migration 023) - the shop keeps one
/// phone book and one rate tier, and the Doctors page did not change. What this row adds is the
/// company link: which companies' medicines this doctor writes. A doctor may be on several
/// companies' sheets ("he writes GSK and Getz"), and the same doctor on two sheets is one person,
/// not two - the id is the customer id.
/// </summary>
public sealed class CompanyDoctorRow
{
    /// <summary>The doctor's customer id - the same number the Doctors page and every bill use.</summary>
    public int DoctorId { get; set; }

    /// <summary>The sheet line's own id - what the page selects to take one doctor off.</summary>
    public int Id { get; set; }

    public int CompanyId { get; set; }

    public string CompanyName { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? Phone { get; set; }

    /// <summary>1 = Monday ... 7 = Sunday; null when this sheet has no fixed day for him.</summary>
    public int? VisitDay { get; set; }

    public string? Note { get; set; }

    public string PhoneLabel => string.IsNullOrWhiteSpace(Phone) ? "-" : Phone!.Trim();

    public string DayLabel => VisitDays.Label(VisitDay);

    public string NoteLabel => string.IsNullOrWhiteSpace(Note) ? "-" : Note!.Trim();

    /// <summary>"Monday" for the sheet line, or "no fixed day" - never a blank cell.</summary>
    public string ScheduleLabel => VisitDays.Label(VisitDay);

    public string FullLabel => CompanyName + " · " + Name + " (" + DayLabel + ")";
}

/// <summary>
/// One doctor in the picker inside a company's tab (point B). Only the three things the picker
/// needs: the id the sheet stores, the name to read, and the phone to tell two doctors apart.
/// The row is built from the customer list, so a doctor the shop never entered cannot be chosen.
/// </summary>
public sealed class CompanyDoctorOption
{
    public CompanyDoctorOption(int id, string? name, string? phone)
    {
        Id = id;
        Name = (name ?? string.Empty).Trim();
        Phone = (phone ?? string.Empty).Trim();
    }

    /// <summary>The customer id - the same number the Doctors page and every bill use.</summary>
    public int Id { get; }

    public string Name { get; }

    public string Phone { get; }

    /// <summary>"Dr Aslam · 0300-1234567", or just the name when no phone was written.</summary>
    public string Label => Phone.Length == 0 ? Name : Name + " · " + Phone;
}

/// <summary>
/// What the owner asked to be warned about (point B): "both have the same day".
///
/// This is a WARNING, never a refusal (U-30) - a company really does send two people on one day,
/// and a shop that cannot write that down would lie on its own sheet. The sentence names both
/// people and the day, because "same day" alone does not tell the owner which line to look at.
/// </summary>
public static class SameDayWords
{
    /// <summary>
    /// "Same day as another rep: Imran. Both come on Monday" - the sentence the sheet shows, or an
    /// empty string when there is nothing to say. <paramref name="others"/> is every other active
    /// rep of the same company that already sits on that day.
    /// </summary>
    public static string ForRep(int? day, IEnumerable<string?> others)
    {
        if (day is null or VisitDays.None) return string.Empty;

        var names = others.Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (names.Count == 0) return string.Empty;

        // One name: "Both come on Monday." Several: "All three come on Monday." - never "Both" for
        // three people, because the sheet must not claim a number it did not count.
        return "Same day as another rep: " + string.Join(", ", names)
               + (names.Count == 1 ? ". Both come on " : ". All of them come on ")
               + VisitDays.Label(day) + ".";
    }

    /// <summary>The same promise for the doctors' list of one company.</summary>
    public static string ForDoctor(int? day, IEnumerable<string?> others)
    {
        if (day is null or VisitDays.None) return string.Empty;

        var names = others.Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (names.Count == 0) return string.Empty;

        return "Same day as another doctor: " + string.Join(", ", names)
               + (names.Count == 1 ? ". Both are visited on " : ". All of them are visited on ")
               + VisitDays.Label(day) + ".";
    }
}
