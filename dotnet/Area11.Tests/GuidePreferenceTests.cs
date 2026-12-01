using System.IO;
using System.Text.Json;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>Isolated local files only; no live PC settings, business DB or WPF.</summary>
public sealed class GuidePreferenceTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "area11-guide-prefs", Guid.NewGuid().ToString("N"));
    private static string Scope(int user = 1) => GuidePreferenceStore.ScopeKey(Path.Combine(Path.GetTempPath(), "guide-business.db"), user);
    private GuidePreferenceStore Store(int user = 1) => new(_folder, Scope(user));
    public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

    [Fact] public void MissingFileDefaultsWithoutCreatingAnything()
    {
        var read = Store().Read(); Assert.Equal(new GuidePreferences(), read.Value); Assert.Null(read.Warning);
        Assert.False(Directory.Exists(_folder));
    }

    [Fact] public void RoundTripStoresOnlyCosmeticSettings()
    {
        var value = new GuidePreferences(Columns: 3, TextSize: 20, Theme: "Dark");
        Assert.Null(Store().Write(value)); Assert.Equal(value, Store().Read().Value);
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(_folder, Scope() + ".json")));
        Assert.Equal(new[] { "Columns", "Format", "TextSize", "Theme" }, document.RootElement.EnumerateObject().Select(property => property.Name).OrderBy(name => name).ToArray());
    }

    [Fact] public void DifferentLoginIdsDoNotSharePreferences()
    {
        Assert.Null(Store(1).Write(new(Columns: 2)));
        Assert.Equal(0, Store(2).Read().Value.Columns); Assert.NotEqual(Scope(1), Scope(2));
    }

    [Fact] public void DatabasePathIsPartOfScope()
    {
        Assert.NotEqual(GuidePreferenceStore.ScopeKey(Path.Combine(_folder, "one.db"), 1),
            GuidePreferenceStore.ScopeKey(Path.Combine(_folder, "two.db"), 1));
    }

    [Fact] public void ScopeDoesNotRequireOrStoreDisplayName()
    {
        var key = Scope(); Assert.Equal(64, key.Length); Assert.All(key, c => Assert.True(Uri.IsHexDigit(c)));
        Assert.Equal(key, Scope());
    }

    [Fact] public void MissingOrUnreliableIdentityUsesExplicitPcFallback()
    {
        Assert.Equal(GuidePreferenceStore.ScopeKey(null, null), GuidePreferenceStore.ScopeKey("ignored", 0));
        Assert.Equal(GuidePreferenceStore.ScopeKey(null, null), GuidePreferenceStore.ScopeKey(null, 12));
        Assert.NotEqual(Scope(), GuidePreferenceStore.ScopeKey(null, null));
    }

    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"Format\":2,\"Columns\":0,\"TextSize\":17,\"Theme\":\"System\"}")]
    [InlineData("{\"Format\":1,\"Columns\":7,\"TextSize\":17,\"Theme\":\"System\"}")]
    [InlineData("{\"Format\":1,\"Columns\":0,\"TextSize\":17,\"Theme\":\"Unknown\"}")]
    public void MalformedOrUnsupportedReadDoesNotRepairStoredBytes(string json)
    {
        Directory.CreateDirectory(_folder); var file = Path.Combine(_folder, Scope() + ".json"); File.WriteAllText(file, json);
        var read = Store().Read(); Assert.NotNull(read.Warning); Assert.Equal(new GuidePreferences(), read.Value);
        Assert.Equal(json, File.ReadAllText(file));
    }

    [Fact] public void OversizedReadIsRefusedWithoutChangingFile()
    {
        Directory.CreateDirectory(_folder); var file = Path.Combine(_folder, Scope() + ".json");
        var json = new string(' ', 17000); File.WriteAllText(file, json);
        Assert.NotNull(Store().Read().Warning); Assert.Equal(json, File.ReadAllText(file));
    }

    [Fact] public void InvalidWriteKeepsLastVerifiedFile()
    {
        Assert.Null(Store().Write(new(Columns: 2))); var file = Path.Combine(_folder, Scope() + ".json"); var bytes = File.ReadAllBytes(file);
        Assert.NotNull(Store().Write(new(TextSize: 999))); Assert.Equal(bytes, File.ReadAllBytes(file));
        Assert.Equal(2, Store().Read().Value.Columns);
    }

    [Fact] public void BlockedFolderReportsWriteFailure()
    {
        Directory.CreateDirectory(_folder); var blocked = Path.Combine(_folder, "blocked"); File.WriteAllText(blocked, "unchanged");
        var store = new GuidePreferenceStore(blocked, Scope());
        Assert.NotNull(store.Write(new(Theme: "Dark"))); Assert.Equal("unchanged", File.ReadAllText(blocked));
    }

    [Fact] public void ReplacementFailureKeepsExistingTarget()
    {
        Directory.CreateDirectory(_folder); var target = Path.Combine(_folder, Scope() + ".json"); Directory.CreateDirectory(target);
        Assert.NotNull(Store().Write(new(Columns: 3))); Assert.True(Directory.Exists(target));
        Assert.Empty(Directory.GetFiles(_folder, "*.tmp"));
    }

    [Fact] public void ResetChangesOnlyTheChosenGuideScope()
    {
        Assert.Null(Store(1).Write(new(Columns: 3, Theme: "Dark"))); Assert.Null(Store(2).Write(new(Columns: 2)));
        Assert.Null(Store(1).Write(new())); Assert.Equal(new GuidePreferences(), Store(1).Read().Value);
        Assert.Equal(2, Store(2).Read().Value.Columns);
    }

    [Fact] public void ScopeRejectsTraversalOrUnhashedFilename()
    {
        Assert.Throws<ArgumentException>(() => new GuidePreferenceStore(_folder, "../other"));
    }

    [Fact] public void SavedSettingsCannotOpenSidebarOrChangeNavigation()
    {
        Assert.Null(Store().Write(new(Columns: 3, TextSize: 20, Theme: "Dark")));
        _ = Store().Read(); var sidebar = new GuideSidebar();
        Assert.False(sidebar.IsOpen); Assert.False(sidebar.IsPinRequested);
    }
}
