using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Area11.Core.Utils;

/// <summary>PC-local presentation only. Never a business setting, login secret or resume route.</summary>
public sealed record GuidePreferences(int Format = 1, int Columns = 0, int TextSize = 17, string Theme = "System")
{
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsValid => Format == 1 && Columns is 0 or 2 or 3 && TextSize is 17 or 20
        && Theme is "System" or "Light" or "Dark";
}

public sealed record GuidePreferenceRead(GuidePreferences Value, string? Warning);

/// <summary>Explicit local file boundary. Reading never repairs/overwrites malformed data.</summary>
public sealed class GuidePreferenceStore
{
    private readonly string _file;
    public GuidePreferenceStore(string folder, string scope)
    {
        if (scope.Length != 64 || scope.Any(c => !Uri.IsHexDigit(c))) throw new ArgumentException("Invalid guide scope.", nameof(scope));
        _file = Path.Combine(folder, scope + ".json");
    }

    // users.id is AUTOINCREMENT and not display name. A different database path is a separate scope.
    // Restore/replacement at the SAME path may reuse this cosmetic scope; this is not durable account identity.
    public static string ScopeKey(string? databasePath, int? userId)
    {
        var scope = !string.IsNullOrWhiteSpace(databasePath) && userId is > 0
            ? Path.GetFullPath(databasePath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).ToUpperInvariant()
                + "\nuser:" + userId.Value.ToString(CultureInfo.InvariantCulture)
            : "pc-fallback";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("guide-v1\n" + scope)));
    }

    public GuidePreferenceRead Read()
    {
        try
        {
            if (new FileInfo(_file).Length > 16384) throw new InvalidDataException("Guide preference file is too large.");
            var json = File.ReadAllText(_file);
            if (json.Length > 16384) throw new InvalidDataException("Guide preference file is too large.");
            using var document = JsonDocument.Parse(json);
            foreach (var field in new[] { "Format", "Columns", "TextSize", "Theme" })
                if (!document.RootElement.TryGetProperty(field, out _)) throw new InvalidDataException("Missing guide preference field.");
            var value = JsonSerializer.Deserialize<GuidePreferences>(json);
            if (value is null || !value.IsValid) throw new InvalidDataException("Invalid guide preferences.");
            return new(value, null);
        }
        catch (FileNotFoundException) { return new(new(), null); }
        catch (DirectoryNotFoundException) { return new(new(), null); }
        // InvalidDataException derives from SystemException, not IOException.
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            return new(new(), "گائیڈ کی پسند نہیں پڑھی گئی؛ عارضی اصل ترتیب ہے۔ محفوظ فائل نہیں بدلی۔");
        }
    }

    /// <returns>Null only after successful replacement; otherwise a visible, non-secret warning.</returns>
    public string? Write(GuidePreferences value)
    {
        if (!value.IsValid) return "گائیڈ کی پسند درست نہیں؛ محفوظ نہیں کی گئی۔";
        var temporary = _file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllText(temporary, JsonSerializer.Serialize(value));
            File.Move(temporary, _file, true);
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return "پسند ابھی لاگو ہے مگر محفوظ نہیں ہوئی؛ اگلی بار آخری محفوظ ترتیب آئے گی۔";
        }
        finally
        {
            try { if (File.Exists(temporary)) File.Delete(temporary); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { /* Do not hide the write outcome. */ }
        }
    }
}
