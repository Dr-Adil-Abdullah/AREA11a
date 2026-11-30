using System.IO;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

public sealed class GuideTrailTests
{
    private static GuideLibrary Library() => GuideLibrary.Load(Path.Combine(AppContext.BaseDirectory, "Guide", "guide.json"));

    [Fact] public void FieldsTrailUsesExactStructuralIds()
    {
        var library = Library(); var topic = library.Find("system.settings.fields.native")!;
        Assert.Equal(new[] { "system", "system.settings", "system.settings.fields", "system.settings.fields.native" },
            GuideTrail.Ancestors(library, topic).Select(item => item.Id).ToArray());
    }

    [Fact] public void RootHasNoInventedAncestor()
    {
        var library = Library(); Assert.Single(GuideTrail.Ancestors(library, library.Find("sales")!));
    }

    [Fact] public void FourCappedChipsWrapToTwoRowsWithoutHidingAnything()
    {
        var fit = GuideTrail.Fit(100, new double[] { 48, 48, 48, 48 }, 48);
        Assert.Equal(new[] { 0, 1, 2, 3 }, fit.Visible.ToArray()); Assert.Empty(fit.Hidden);
    }

    [Fact] public void LongPathHidesOnlyAncestorsAndPreservesOrder()
    {
        var fit = GuideTrail.Fit(100, Enumerable.Repeat(48.0, 10).ToArray(), 48);
        Assert.Equal(new[] { 0, 8, 9 }, fit.Visible.ToArray());
        Assert.Equal(Enumerable.Range(1, 7).ToArray(), fit.Hidden.ToArray());
        Assert.Equal(Enumerable.Range(0, 10).ToArray(), fit.Visible.Concat(fit.Hidden).OrderBy(index => index).ToArray());
    }

    [Fact] public void WiderViewportNeedsNoOverflow()
    {
        var fit = GuideTrail.Fit(1000, Enumerable.Repeat(48.0, 10).ToArray(), 48);
        Assert.Equal(10, fit.Visible.Count); Assert.Empty(fit.Hidden);
    }

    [Fact] public void ProjectionDoesNotMutateInputOrNavigation()
    {
        var widths = new double[] { 48, 48, 48, 48, 48 }; var original = widths.ToArray();
        var library = Library(); var navigation = new GuideNavigation(library);
        Assert.True(navigation.TryOpen("system.settings.fields.native"));
        _ = GuideTrail.Fit(100, widths, 48);
        Assert.Equal(original, widths); Assert.Equal("system.settings.fields.native", navigation.Current!.Id);
        Assert.True(navigation.TryGoBack()); Assert.Equal("system.settings.fields", navigation.Current!.Id);
    }

    [Fact] public void InitialZeroWidthDoesNotLoseAnyAncestor()
    {
        var fit = GuideTrail.Fit(0, new double[] { 48, 48, 48 }, 48);
        Assert.Equal(3, fit.Visible.Count); Assert.Empty(fit.Hidden);
    }

    [Fact] public void EmptyPathIsSafe()
    {
        var fit = GuideTrail.Fit(100, Array.Empty<double>(), 48);
        Assert.Empty(fit.Visible); Assert.Empty(fit.Hidden);
    }

    [Fact] public void LabelsSeparateEnglishAndUrduWithoutChangingSource()
    {
        var topic = Library().Find("system.settings.fields.native")!; var original = topic.Title;
        var labels = GuideTrail.Labels(topic);
        Assert.Equal("Built-in Fields", labels.English); Assert.NotEmpty(labels.Urdu); Assert.Equal(original, topic.Title);
    }

    [Fact] public void UnknownLabelsFallBackToFullAuthoredTitle()
    {
        var topic = new GuideTopic { Id = "other.topic", Parent = "other", Title = "اصل عنوان" };
        var labels = GuideTrail.Labels(topic); Assert.Empty(labels.English); Assert.Equal(topic.Title, labels.Urdu);
    }

    [Fact] public void RepeatedFitAcrossResizeRetainsAllLevels()
    {
        var widths = Enumerable.Repeat(48.0, 8).ToArray();
        foreach (var width in new[] { 100.0, 300, 1000, 100 })
        {
            var fit = GuideTrail.Fit(width, widths, 48);
            Assert.Contains(6, fit.Visible); Assert.Contains(7, fit.Visible);
            Assert.Equal(8, fit.Visible.Count + fit.Hidden.Count);
        }
    }

    [Fact] public void ClickingAncestorStillUsesItsParentNotVisitedHistory()
    {
        var library = Library(); var navigation = new GuideNavigation(library);
        Assert.True(navigation.TryOpen("system.settings.fields.native"));
        Assert.True(navigation.TryOpen("system.settings")); Assert.True(navigation.TryGoBack());
        Assert.Equal("system", navigation.Current!.Id);
    }
}
