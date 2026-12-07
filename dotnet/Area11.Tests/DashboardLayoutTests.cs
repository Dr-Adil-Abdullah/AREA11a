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
        Assert.Equal("list", t.Settings.GetString("stock.view"));
        foreach (var layout in new[] { "03", "09", "01" })
        {
            // The Settings screen also writes stock.view on its main Save. Include it in the exact
            // checked form, as the UI must, so a layout change cannot trip an un-loaded baseline.
            var formResult = t.Settings.LoadEditForm(TestData.Owner, new[] { key, "stock.view" });
            Assert.True(formResult.Ok, formResult.Error);
            var form = formResult.Value!;
            var saved = t.Settings.SaveEditForm(new Dictionary<string, object?>
            {
                [key] = layout,
                ["stock.view"] = form.GetString("stock.view")
            }, TestData.Owner, form);
            Assert.True(saved.Ok, saved.Error);
            var reopened = new SettingsService(t.Database, t.Audit, t.Log, TestData.Permissions(t));
            reopened.Reload();
            Assert.Equal(layout, reopened.GetString(key));
            Assert.Equal("list", reopened.GetString("stock.view"));
            Assert.Equal("side", reopened.GetString("pos.searchLayout"));
        }
        Assert.False(t.Settings.Set(key, "02", TestData.Owner).Ok);
        Assert.Equal("01", DashboardLayouts.Normalize("unknown"));
    }

}
