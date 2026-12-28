using Area11.Core.Utils;
using System;
using System.IO;
using Xunit;

namespace Area11.Tests;

/// <summary>Fail-closed tests for the explicit one-shot TEST DATA folder guard.</summary>
public sealed class TestDataRuntimeTests
{
    private static string NewFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "area11-test-data-guard-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static void Sentinels(string folder)
    {
        File.WriteAllText(Path.Combine(folder, TestDataRuntime.MarkerFileName), TestDataRuntime.MarkerText);
        File.WriteAllText(Path.Combine(folder, TestDataRuntime.IdFileName), Guid.NewGuid().ToString());
    }

    private static void Cleanup(string folder)
    {
        try { Directory.Delete(folder, recursive: true); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
    }

    [Fact]
    public void FreshSentinelFolder_IsAcceptedWithoutOpeningADatabase()
    {
        var folder = NewFolder();
        try
        {
            Sentinels(folder);
            var validated = TestDataRuntime.ValidateFolder(folder);
            Assert.Equal(Path.GetFullPath(folder), validated);
            Assert.True(Guid.TryParse(TestDataRuntime.ReadInstanceId(validated), out _));
            Assert.False(File.Exists(Path.Combine(validated, "area11.db")));
        }
        finally { Cleanup(folder); }
    }

    [Fact]
    public void ExistingDatabase_IsRefusedAndItsBytesAreNotReadOrChanged()
    {
        var folder = NewFolder();
        try
        {
            Sentinels(folder);
            var database = Path.Combine(folder, "area11.db");
            const string syntheticBytes = "synthetic placeholder; not a real shop database";
            File.WriteAllText(database, syntheticBytes);

            var error = Assert.Throws<InvalidOperationException>(() => TestDataRuntime.ValidateFolder(folder));
            Assert.Contains("not empty", error.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(syntheticBytes, File.ReadAllText(database));
        }
        finally { Cleanup(folder); }
    }

    [Fact]
    public void MissingOrIncorrectSentinel_IsRefused()
    {
        var folder = NewFolder();
        try
        {
            File.WriteAllText(Path.Combine(folder, TestDataRuntime.MarkerFileName), "not the Area11 test marker");
            File.WriteAllText(Path.Combine(folder, TestDataRuntime.IdFileName), Guid.NewGuid().ToString());
            Assert.Throws<InvalidOperationException>(() => TestDataRuntime.ValidateFolder(folder));

            File.WriteAllText(Path.Combine(folder, TestDataRuntime.MarkerFileName), TestDataRuntime.MarkerText);
            File.WriteAllText(Path.Combine(folder, TestDataRuntime.IdFileName), "not-a-guid");
            Assert.Throws<InvalidOperationException>(() => TestDataRuntime.ReadInstanceId(folder));
        }
        finally { Cleanup(folder); }
    }
}
