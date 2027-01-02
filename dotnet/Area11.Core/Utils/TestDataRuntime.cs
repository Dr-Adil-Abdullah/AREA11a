using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Area11.Core.Utils;

/// <summary>
/// Process-local, explicit TEST DATA mode. It is not a demo switch and never redirects a normal
/// shop launch. A one-shot folder must contain only the two sentinels created by the test script;
/// an existing database or any other file is refused before Area11 opens it.
/// </summary>
public static class TestDataRuntime
{
    public const string MarkerFileName = "AREA11-TEST-DATA.txt";
    public const string IdFileName = "test-data.id";
    public const string MarkerText = "AREA11 SYNTHETIC TEST DATA - NOT REAL SHOP DATA";

    private static ShopConfig? _testConfig;

    public static bool IsActive { get; private set; }
    public static string? Root { get; private set; }
    public static string? InstanceId { get; private set; }
    public static bool SeedRequested { get; private set; }
    public static ShopConfig Config => _testConfig
        ?? throw new InvalidOperationException("TEST DATA mode has not been configured.");

    public static string DiagnosticsFolder => IsActive
        ? Path.Combine(Root!, "diagnostics")
        : Path.Combine(Path.GetTempPath(), "Area11");

    public static string LocalStateFile => IsActive
        ? Path.Combine(Root!, "local", AppPaths.LocalAlertStateDatabaseName)
        : throw new InvalidOperationException("TEST DATA mode is not active.");

    public static string LockName => IsActive
        ? @"Local\Area11_Test_" + Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(InstanceId!)))[..16]
        : SingleInstanceGuard.ApplicationName;

    /// <summary>Configure once at process start, before any AppPaths/ShopConfig access.</summary>
    public static void Configure(string? folder, bool seedRequested)
    {
        if (IsActive) throw new InvalidOperationException("TEST DATA mode is already configured for this process.");
        var full = ValidateFolder(folder);
        var id = ReadInstanceId(full);
        Root = full;
        InstanceId = id;
        SeedRequested = seedRequested;
        _testConfig = new ShopConfig { Mode = ShopMode.Single, DataFolder = full };
        IsActive = true;
    }

    /// <summary>Validate without changing process state; also used by the synthetic path tests.</summary>
    internal static string ValidateFolder(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
            throw new InvalidOperationException("Choose a new TEST DATA folder with New-Test-Data.ps1.");
        if (!Path.IsPathFullyQualified(folder))
            throw new InvalidOperationException("TEST DATA needs a fully qualified local folder, not a relative path.");

        var full = Path.GetFullPath(folder);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (full.StartsWith(@"\\", StringComparison.Ordinal) || full.StartsWith("//", StringComparison.Ordinal))
            throw new InvalidOperationException("TEST DATA cannot use a network/UNC folder.");
        var root = Path.GetPathRoot(full);
        if (root is not null && string.Equals(full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), comparison))
            throw new InvalidOperationException("TEST DATA cannot use a drive or filesystem root.");
        if (!Directory.Exists(full))
            throw new InvalidOperationException("Run tools/TEST-DATA/New-Test-Data.ps1 first; the TEST DATA folder must already exist.");

        var directory = new DirectoryInfo(full);
        if ((directory.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException("TEST DATA refuses a junction, symlink or other reparse-point folder.");
        EnsureNoReparsePointAncestors(directory);

        var realRoots = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Area11"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Area11"),
            Path.Combine(Path.GetTempPath(), "Area11"),
            AppContext.BaseDirectory
        };
        foreach (var realRoot in realRoots)
        {
            if (string.IsNullOrWhiteSpace(realRoot)) continue;
            var cleanRoot = Path.GetFullPath(realRoot);
            if (IsSameOrUnder(full, cleanRoot, comparison))
                throw new InvalidOperationException("TEST DATA cannot be inside the real shop, diagnostics, temp, or application folder: " + cleanRoot);
        }

        var allowed = new HashSet<string>(new[] { MarkerFileName, IdFileName }, StringComparer.OrdinalIgnoreCase);
        foreach (var entry in Directory.GetFileSystemEntries(full))
        {
            if (!allowed.Contains(Path.GetFileName(entry)))
                throw new InvalidOperationException("TEST DATA refused because the new folder is not empty: " + Path.GetFileName(entry)
                    + ". Use a fresh folder; an existing area11.db is never opened.");
        }

        var marker = Path.Combine(full, MarkerFileName);
        var id = Path.Combine(full, IdFileName);
        if (!File.Exists(marker) || !File.Exists(id))
            throw new InvalidOperationException("TEST DATA needs both sentinel files. Run New-Test-Data.ps1 again in a fresh folder.");
        if ((new FileInfo(marker).Attributes & FileAttributes.ReparsePoint) != 0
            || (new FileInfo(id).Attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException("TEST DATA sentinel files cannot be links.");
        if (!string.Equals(File.ReadAllText(marker).Trim(), MarkerText, StringComparison.Ordinal))
            throw new InvalidOperationException("The TEST DATA marker does not match. Refusing to open this folder.");
        return full;
    }

    internal static string ReadInstanceId(string full)
    {
        var text = File.ReadAllText(Path.Combine(full, IdFileName)).Trim();
        if (!Guid.TryParse(text, out var id))
            throw new InvalidOperationException("The TEST DATA identity file is invalid. Use a fresh folder.");
        return id.ToString("N");
    }

    private static void EnsureNoReparsePointAncestors(DirectoryInfo directory)
    {
        for (DirectoryInfo? current = directory; current is not null; current = current.Parent)
        {
            if (current.Exists && (current.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("TEST DATA refuses a path through a junction, symlink or other reparse-point folder: " + current.FullName);
        }
    }

    private static bool IsSameOrUnder(string path, string root, StringComparison comparison)
    {
        var cleanPath = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var cleanRoot = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (string.Equals(cleanPath, cleanRoot, comparison)) return true;
        var prefix = cleanRoot + Path.DirectorySeparatorChar;
        return cleanPath.StartsWith(prefix, comparison);
    }
}
