using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

public sealed class DashboardLayoutTests
{
    [Fact]
    public void DashboardChoiceSurvivesReopenAndDoesNotChangeTheCounter()
    {
        using var t = new TestDatabase();
        const string key = DashboardLayouts.Key;
        Assert.Equal("01", t.Settings.GetString(key));
        foreach (var layout in new[] { "03", "09", "01" })
        {
            var saved = t.Settings.SaveEditForm(new Dictionary<string, object?> { [key] = layout }, TestData.Owner, t.Settings.LoadEditForm(TestData.Owner, new[] { key }).Value!);
            Assert.True(saved.Ok, saved.Error);
            var reopened = new SettingsService(t.Database, t.Audit, t.Log, TestData.Permissions(t));
            reopened.Reload();
            Assert.Equal(layout, reopened.GetString(key));
            Assert.Equal("side", reopened.GetString("pos.searchLayout"));
        }
        Assert.False(t.Settings.Set(key, "02", TestData.Owner).Ok);
        Assert.Equal("01", DashboardLayouts.Normalize("unknown"));
    }

}
