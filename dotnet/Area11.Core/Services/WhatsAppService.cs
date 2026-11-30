using System.IO;
using System.Globalization;
using Area11.Core.Models;
using Area11.Core.Utils;

namespace Area11.Core.Services;

/// <summary>
/// Portion 12: one shared road to WhatsApp. Every page that can send - the order pad, a bill, a
/// statement, a report - builds the same native-app link, prepares the same PDF file, and tells
/// the owner where the file sits so she can attach it by hand. Opening WhatsApp is never evidence
/// of delivery: the owner presses Send herself, and when the app is missing the page says so.
///
/// Money note: this service only *describes* documents that already exist. It never posts, pays
/// or changes a balance - a share that moved money would be a second, invisible counter.
/// </summary>
public sealed class WhatsAppService
{
    private readonly SettingsService _settings;
    private readonly LogService _log;
    private readonly PdfExportFileStore _files;
    private const int MaximumNameAttempts = 8;

    public WhatsAppService(SettingsService settings, LogService log, PdfExportFileStore? files = null)
    {
        _settings = settings;
        _log = log;
        _files = files ?? new PdfExportFileStore();
    }

    /// <summary>
    /// The digits WhatsApp dials. A mobile typed the Pakistani way - `0300-1234567` - becomes
    /// `923001234567`; `+92 ...` and `92...` are accepted as they are; null or blank means "let
    /// the owner pick the contact". Same rule as the reorder link (T-09), one spelling everywhere.
    /// </summary>
    public static string? NormalizePhone(string? phone)
    {
        var digits = new string((phone ?? string.Empty).Where(char.IsDigit).ToArray());
        if (digits.Length == 0)
        {
            return null;
        }

        if (digits.StartsWith("92", StringComparison.Ordinal))
        {
            return digits;
        }

        if (digits.StartsWith("0", StringComparison.Ordinal) && digits.Length > 1)
        {
            return "92" + digits[1..];
        }

        return digits;
    }

    /// <summary>The native-app link: opens WhatsApp Desktop (or the phone app) with the text ready.</summary>
    public static string BuildAppLink(string? phone, string text)
    {
        var number = NormalizePhone(phone);
        var link = "whatsapp://send?text=" + Uri.EscapeDataString(text ?? string.Empty);
        return number is null ? link : "whatsapp://send?phone=" + number + "&text=" + Uri.EscapeDataString(text ?? string.Empty);
    }

    /// <summary>The web fallback: the same text through the browser when the app is missing.</summary>
    public static string BuildWebLink(string? phone, string text)
    {
        var number = NormalizePhone(phone);
        var escaped = Uri.EscapeDataString(text ?? string.Empty);
        return number is null
            ? "https://wa.me/?text=" + escaped
            : "https://wa.me/" + number + "?text=" + escaped;
    }

    /// <summary>
    /// The customer's profile as WhatsApp text: who, where to call, what is owed. Short on purpose -
    /// the statement carries the movements; this is the nudge the owner forwards.
    /// </summary>
    public string BuildCustomerProfile(string name, string? phone, long balancePaisa, long limitPaisa)
    {
        var lines = new List<string>
        {
            "Salam, " + (name ?? string.Empty).Trim() + ",",
            "Your khata at " + ShopName() + ": " + Money.Format(balancePaisa)
                + (balancePaisa > 0 ? " outstanding." : balancePaisa < 0 ? " advance with us." : " settled, thank you.")
        };

        if (limitPaisa > 0)
        {
            lines.Add("Credit limit: " + Money.Format(limitPaisa) + ".");
        }

        if (!string.IsNullOrWhiteSpace(phone))
        {
            lines.Add("Shop: " + ShopPhone());
        }

        lines.Add("Please visit or reply to clear your balance. Thank you.");
        return string.Join("\n", lines);
    }

    /// <summary>The supplier's profile as WhatsApp text: who, and what the shop still has to pay.</summary>
    public string BuildSupplierProfile(string name, string? agency, long payablePaisa)
    {
        var who = (name ?? string.Empty).Trim();
        if (!string.IsNullOrWhiteSpace(agency))
        {
            who += " (" + agency!.Trim() + ")";
        }

        return string.Join("\n", new[]
        {
            "Salam, " + who + ",",
            ShopName() + " payable: " + Money.Format(payablePaisa) + ".",
            "Please confirm the balance. Thank you."
        });
    }

    public bool PreparePdfEnabled => _settings.GetBool(MasterFoundationSettings.WhatsAppPreparePdf, true);

    /// <summary>
    /// Where the PDF files land: the owner's folder when she set one, else the shop's `exports`
    /// folder beside the data. The folder is created on use, never on reading.
    /// </summary>
    public string ExportDirectory
    {
        get
        {
            var chosen = (_settings.GetString(MasterFoundationSettings.WhatsAppExportDirectory) ?? string.Empty).Trim();
            return chosen.Length > 0 ? chosen : AppPaths.ExportsFolder;
        }
    }

    /// <summary>
    /// Each request gets a UTC timestamp plus a random identifier, NOT a clock-based identity.
    /// Write/flush/close an exclusively created .partial first, then publish without overwrite.
    /// An existing final OR staging file is never opened for writing or deleted. Collisions retry
    /// with a fresh name; permission/disk/write/flush/close failures are NOT retried as collisions.
    /// Only our own staging file is eligible for failure cleanup; a crash can leave a .partial,
    /// which is never returned as a ready PDF. This does not change any document contents.
    /// </summary>
    public ServiceResult<string> PreparePdf(string title, IEnumerable<string> lines, string fileName)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return ServiceResult<string>.Fail("The PDF needs a title.");
        }
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return ServiceResult<string>.Fail("The PDF needs a file name.");
        }

        string? pendingPath = null;
        var ownsPending = false;
        try
        {
            var safe = SanitizeFileName(fileName);
            var stem = Path.GetFileNameWithoutExtension(safe);
            // Leave room for the timestamp, GUID and .pdf.partial inside one file-name component.
            if (stem.Length > 100) stem = stem[..100];
            var content = PdfWriter.Write(title, lines ?? Enumerable.Empty<string>());
            var folder = Path.GetFullPath(ExportDirectory);
            _files.CreateDirectory(folder);
            for (var attempt = 0; attempt < MaximumNameAttempts; attempt++)
            {
                var stamp = _files.UtcNow.ToUniversalTime().ToString("yyyyMMdd_HHmmss_fffffff'Z'", CultureInfo.InvariantCulture);
                var path = Path.Combine(folder, stem + "_" + stamp + "_" + _files.NewId().ToString("N") + ".pdf");
                pendingPath = path + ".partial";
                Stream output;
                try
                {
                    output = _files.CreateNew(pendingPath);
                }
                catch (IOException exception) when (IsNameCollision(exception))
                {
                    continue; // Never owned this staging file, so never delete it.
                }

                ownsPending = true; // Before Write/Flush/Dispose, any of which can fail.
                using (output)
                {
                    output.Write(content, 0, content.Length);
                    _files.Flush(output);
                }
                try
                {
                    _files.Publish(pendingPath, path);
                }
                catch (IOException exception) when (IsNameCollision(exception))
                {
                    _files.Delete(pendingPath); // Only the staging file acquired by this request.
                    ownsPending = false;
                    continue;
                }
                ownsPending = false; // Successful move consumed the staging path.
                return ServiceResult<string>.Success(path);
            }
            throw new IOException("A unique PDF name could not be reserved after eight attempts. Please retry.");
        }
        catch (Exception exception)
        {
            var retained = string.Empty;
            if (ownsPending && pendingPath is not null)
            {
                try { _files.Delete(pendingPath); }
                catch (Exception cleanupFailure)
                {
                    _log.Error("Incomplete PDF staging cleanup failed: " + pendingPath, cleanupFailure);
                    retained = " An incomplete temporary file remains at " + pendingPath + "; do not attach it.";
                }
            }
            _log.Error("The PDF file could not be prepared; no existing PDF was overwritten.", exception);
            var reason = exception is UnauthorizedAccessException
                ? "Check export-folder write permission. "
                : exception is IOException ? "Check free disk space and the export folder. " : string.Empty;
            return ServiceResult<string>.Fail("The PDF file could not be prepared. " + reason
                + "No existing PDF was overwritten. " + exception.Message + retained);
        }
    }

    // Windows ERROR_FILE_EXISTS / ERROR_ALREADY_EXISTS, and Unix EEXIST for isolated Core tests.
    // Do not use File.Exists as a preflight or to classify arbitrary I/O failures: it is a race.
    private static bool IsNameCollision(IOException exception) => (exception.HResult & 0xFFFF) is 80 or 183 or 17;

    /// <summary>Shop name for the message text; never blank on a message the owner forwards.</summary>
    private string ShopName()
    {
        var shop = (_settings.GetString("store.name") ?? string.Empty).Trim();
        return shop.Length > 0 ? shop : "Area11";
    }

    private string ShopPhone()
    {
        var phone = (_settings.GetString("store.phone") ?? string.Empty).Trim();
        return phone.Length > 0 ? phone : "the shop";
    }

    private static string SanitizeFileName(string? fileName)
    {
        var raw = (fileName ?? string.Empty).Trim();
        var invalid = Path.GetInvalidFileNameChars().ToHashSet();
        var clean = new string(raw.Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray()).Trim();
        if (!clean.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            clean += ".pdf";
        }

        return clean;
    }
}

/// <summary>
/// Narrow public filesystem/clock seam for isolated export fault tests, like IconFileStore.
/// Production CreateNew is exclusive; Publish must never replace an existing destination.
/// Ownership transfers only when CreateNew returns. No app data or financial state is written.
/// </summary>
public class PdfExportFileStore
{
    public virtual DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
    public virtual Guid NewId() => Guid.NewGuid();
    public virtual void CreateDirectory(string folder) => Directory.CreateDirectory(folder);
    public virtual Stream CreateNew(string path) => new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
    public virtual void Flush(Stream output)
    {
        if (output is FileStream file) file.Flush(flushToDisk: true);
        else output.Flush();
    }
    public virtual void Publish(string pendingPath, string path) => File.Move(pendingPath, path, overwrite: false);
    public virtual void Delete(string ownedPendingPath) => File.Delete(ownedPendingPath);
}
