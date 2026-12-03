using Area11.Core.Services;
using Area11.Core.Utils;

namespace Area11.Core.Models;

/// <summary>
/// The owner's point G (2026-12-03): one photo picker can bring **several pictures at once**, and
/// the few that fit before a limit is reached are kept.
///
/// Until today the gallery took one file per press. The owner asked for the phone's normal habit -
/// select five pictures, press once - and for the honest answer when only some of them fit: a
/// customer that already has two pictures and a limit of three must store **one** and say plainly
/// that four were not stored. Not store none, and never pretend five were saved.
///
/// This type is the one rule, in Core, so the window and the tests cannot disagree about the order
/// (the owner's order: first chosen, first saved) or about the words.
/// </summary>
public sealed class PhotoSavePlan
{
    /// <summary>What happened to one chosen picture.</summary>
    public sealed class Slot
    {
        /// <summary>Where the picture came from. Only the refusal messages use it; it is never stored.</summary>
        public string SourcePath { get; init; } = string.Empty;

        /// <summary>The stored photo's id; 0 when this picture was not saved.</summary>
        public int PhotoId { get; init; }

        public bool Saved => PhotoId > 0;

        /// <summary>Why this one was not saved; empty for a saved picture.</summary>
        public string Refusal { get; init; } = string.Empty;

        /// <summary>True when the record was already full - the one reason that stops the list.</summary>
        public bool Full { get; init; }

        /// <summary>The refusal a picture gets when the list was already full and it was never opened.</summary>
        public const string FullRefusal = "Limit reached.";
    }

    public List<Slot> Slots { get; } = new();

    /// <summary>The per-record limit this run worked under (a customer's three, otherwise six).</summary>
    public int Limit { get; set; }

    /// <summary>True when the list was cut short because the record is full.</summary>
    public bool LimitReached => Slots.Any(slot => slot.Full);

    public int SavedCount => Slots.Count(slot => slot.Saved);

    public int RefusedCount => Slots.Count(slot => !slot.Saved);

    public bool AnySaved => SavedCount > 0;

    /// <summary>
    /// The one sentence the window shows after a multi-picture add. The three shapes are three
    /// different happenings, and one sentence for all of them is how a shop stops trusting the
    /// screen:
    ///   • all saved    - "3 photos added. The originals are still where they were - these are copies."
    ///   • some saved   - "1 photo added. 4 were not stored: this customer keeps at most 3 photos. …"
    ///   • none saved   - the specific reason is repeated (it is the only useful sentence then).
    /// </summary>
    public string Summary(string entityLabel)
    {
        var kind = string.IsNullOrWhiteSpace(entityLabel) ? "record" : entityLabel.Trim().ToLowerInvariant();

        if (Slots.Count == 0)
        {
            return "No picture was chosen.";
        }

        if (SavedCount == 0)
        {
            var first = Slots[0].Refusal;
            return string.IsNullOrWhiteSpace(first) ? "No photo was added." : first;
        }

        var savedWords = SavedCount == 1 ? "1 photo added" : SavedCount + " photos added";

        if (RefusedCount == 0)
        {
            return savedWords + ". The originals are still where they were - these are copies.";
        }

        var refused = RefusedCount + (RefusedCount == 1 ? " was" : " were") + " not stored"
                      + (LimitReached ? ": this " + kind + " keeps at most " + Limit + " photos" : string.Empty);

        // The order matters: first what WAS done, then what was not, then the promise that nothing old moved.
        return savedWords + ". " + refused
               + ". Nothing already in the gallery was removed - put one away first if the limit is reached.";
    }

    /// <summary>
    /// The per-picture refusals as one readable line, for the second line of the status box. The
    /// pictures that were never opened because the record was full are left out on purpose: the
    /// summary already counts them, and repeating "Limit reached" five times explains nothing new.
    /// </summary>
    public string Details()
    {
        var lines = Slots
            .Where(slot => !slot.Saved && slot.Refusal.Length > 0 && !slot.Full)
            .Select(slot => FileLabel(slot.SourcePath) + ": " + slot.Refusal)
            .ToList();
        return string.Join("  ", lines);
    }

    private static string FileLabel(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "A picture";
        try
        {
            var name = System.IO.Path.GetFileName(path);
            return string.IsNullOrWhiteSpace(name) ? "A picture" : name;
        }
        catch (ArgumentException)
        {
            return "A picture";
        }
    }
}

/// <summary>
/// The one doorway a multi-picture add walks through, in Core so every caller saves in the same
/// order with the same stopping rule (point G).
/// </summary>
public static class MultiPhotoAdd
{
    /// <summary>
    /// Adds the pictures one by one, **in the order the owner chose them**, and stops only when the
    /// record is full. A refusal for another reason does not stop the list: the next file may still
    /// be good, which is what a person selecting five photos expects.
    ///
    /// The caller supplies the single-picture add (the real one is <c>PhotoService.Add</c>); this
    /// method itself never touches the disk or the database, so a test can prove the stopping rule
    /// without a photo folder.
    /// </summary>
    public static PhotoSavePlan Run(
        IEnumerable<string?> chosen,
        int limit,
        Func<string, ServiceResult<PhotoItem>> addOne)
    {
        var plan = new PhotoSavePlan { Limit = limit > 0 ? limit : 1 };

        if (addOne is null || chosen is null)
        {
            return plan;
        }

        var clean = chosen.Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(path => path!.Trim())
            .ToList();

        var full = false;

        foreach (var source in clean)
        {
            if (full || plan.SavedCount >= plan.Limit)
            {
                // The record is full; the remaining files are not even opened, and they are STILL
                // counted - a silent tail of the list is exactly what the owner must not get.
                full = true;
                plan.Slots.Add(new PhotoSavePlan.Slot
                {
                    SourcePath = source,
                    Refusal = PhotoSavePlan.Slot.FullRefusal,
                    Full = true
                });
                continue;
            }

            var added = addOne(source);

            if (added is { Ok: true, Value: not null } && added.Value.Id > 0)
            {
                plan.Slots.Add(new PhotoSavePlan.Slot { SourcePath = source, PhotoId = added.Value.Id });
                continue;
            }

            var refusal = string.IsNullOrWhiteSpace(added?.Error) ? "The photo was not saved." : added!.Error!;

            // Another process may have filled the record between two adds: the service's own sentence
            // is then the proof, and the rest are counted honestly instead of refused one by one.
            if (PhotoService.IsLimitMessage(refusal)) full = true;

            plan.Slots.Add(new PhotoSavePlan.Slot { SourcePath = source, Refusal = refusal, Full = full });
        }

        return plan;
    }
}
