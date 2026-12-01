using System.IO;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>Public presentation contracts only; these are not WPF font, sizing or focus tests.</summary>
public sealed class GuideHomeCardsTests
{
    [Theory]
    [InlineData("sales", "Sales", "سیل", "receipt")]
    [InlineData("stock", "Stock", "سٹاک", "box")]
    [InlineData("customers", "Customers", "کسٹمرز", "people")]
    [InlineData("money", "Money", "منی", "wallet")]
    [InlineData("system", "System", "سسٹم", "sliders")]
    [InlineData("basics", "Basics", "شروعات", "book")]
    public void EachRootHasSeparateBilingualLabelsAndOneFamilyIcon(string id, string english, string urdu, string icon)
    {
        var card = GuideHomeCards.Describe(id);
        Assert.Equal(english, card.English); Assert.Equal(urdu, card.Urdu); Assert.Equal(icon, card.Icon);
        Assert.False(string.IsNullOrWhiteSpace(card.Purpose));
        Assert.DoesNotContain('\n', card.Purpose);
    }

    [Theory]
    [InlineData(700, 300, false, 2)]
    [InlineData(1100, 300, false, 3)]
    [InlineData(700, 100, false, 2)]
    [InlineData(1366, 300, false, 3)]
    [InlineData(1366, 300, true, 2)]
    [InlineData(280, 300, false, 1)]
    [InlineData(600, 300, true, 2)]
    [InlineData(900, 300, true, 2)]
    [InlineData(700, 400, false, 1)]
    [InlineData(5000, 300, false, 3)]
    public void ColumnsUseProvidedMeasurementsAndPinCap(double width, double measured, bool pinned, int expected)
        => Assert.Equal(expected, GuideHomeCards.ColumnsFor(width, measured, pinned));

    [Fact] public void BadMeasurementsFallBackToOneColumn()
    {
        foreach (var invalid in new[] { 0.0, -1, double.NaN, double.PositiveInfinity, double.NegativeInfinity })
        {
            Assert.Equal(1, GuideHomeCards.ColumnsFor(invalid, 300, false));
            Assert.Equal(1, GuideHomeCards.ColumnsFor(900, invalid, true));
        }
    }

    [Fact] public void UnknownMetadataHasReadableFallbackWithoutCreatingTopics()
    {
        var fallback = GuideHomeCards.Describe("not-a-root");
        Assert.Equal("Guide", fallback.English); Assert.Equal("book", fallback.Icon);
        Assert.NotEmpty(fallback.Urdu); Assert.NotEmpty(fallback.Purpose);
    }

    [Fact] public void AllAndOnlySixPackagedRootsHaveReviewedLabels()
    {
        var library = GuideLibrary.Load(Path.Combine(AppContext.BaseDirectory, "Guide", "guide.json"));
        Assert.Equal(new[] { "sales", "stock", "customers", "money", "system", "basics" },
            library.Roots.Select(topic => topic.Id).ToArray());
        Assert.All(library.Roots, topic => Assert.NotEqual("Guide", GuideHomeCards.Describe(topic.Id).English));
        Assert.Equal(6, library.Roots.Select(topic => GuideHomeCards.Describe(topic.Id).English).Distinct().Count());
    }

    [Fact] public void HomeResetAfterDirectDeepLinkLeavesBackAsHostCloseRequest()
    {
        var library = GuideLibrary.Load(Path.Combine(AppContext.BaseDirectory, "Guide", "guide.json"));
        var navigation = new GuideNavigation(library);
        Assert.True(navigation.TryOpen("system.settings.fields.native"));
        navigation.Reset(); Assert.Null(navigation.Current); Assert.False(navigation.TryGoBack());
    }
}
