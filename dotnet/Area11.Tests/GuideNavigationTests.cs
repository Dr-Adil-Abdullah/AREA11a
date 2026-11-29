using System.IO;
using System.Text.Json;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>Public guide location tests only; not WPF keyboard, focus or business-form execution.</summary>
public sealed class GuideNavigationTests
{
    private static GuideLibrary Library()
    {
        var bundle = new GuideBundle { Version = "Synthetic", Date = "2026-11-10" };
        foreach (var id in new[] { "sales", "stock", "customers", "money", "system", "basics" })
            bundle.Topics.Add(new GuideTopic { Id = id, Title = id, Path = "Not a navigation route" });
        bundle.Topics.Add(new GuideTopic { Id = "sales.branch", Parent = "sales", Title = "Branch" });
        bundle.Topics.Add(new GuideTopic { Id = "sales.branch.leaf", Parent = "sales.branch", Title = "Leaf" });
        bundle.Topics.Add(new GuideTopic { Id = "sales.sibling", Parent = "sales", Title = "Sibling" });
        var folder = Path.Combine(Path.GetTempPath(), "area11-guide-navigation", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, "guide.json");
            File.WriteAllText(path, JsonSerializer.Serialize(bundle));
            return GuideLibrary.Load(path);
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact] public void StartsAtHomeAndBackRequestsHostClose()
    {
        var nav = new GuideNavigation(Library());
        Assert.Null(nav.Current); Assert.False(nav.TryGoBack()); Assert.Null(nav.Current);
    }

    [Fact] public void RootBackReachesHomeBeforeRequestingClose()
    {
        var nav = new GuideNavigation(Library()); Assert.True(nav.TryOpen("sales"));
        Assert.True(nav.TryGoBack()); Assert.Null(nav.Current); Assert.False(nav.TryGoBack());
    }

    [Fact] public void FourthStepNeedsFourSeparateBackRequestsToClose()
    {
        var nav = new GuideNavigation(Library()); Assert.True(nav.TryOpen("sales.branch.leaf"));
        Assert.True(nav.TryGoBack()); Assert.Equal("sales.branch", nav.Current!.Id);
        Assert.True(nav.TryGoBack()); Assert.Equal("sales", nav.Current!.Id);
        Assert.True(nav.TryGoBack()); Assert.Null(nav.Current);
        Assert.False(nav.TryGoBack());
    }

    [Fact] public void DirectLeafLinkDoesNotNeedPriorAncestorClicks()
    {
        var nav = new GuideNavigation(Library()); Assert.True(nav.TryOpen("sales.branch.leaf"));
        Assert.True(nav.TryGoBack()); Assert.Equal("sales.branch", nav.Current!.Id);
    }

    [Fact] public void SiblingClicksDoNotCreateBrowserHistoryLevels()
    {
        var nav = new GuideNavigation(Library()); Assert.True(nav.TryOpen("sales.branch.leaf"));
        Assert.True(nav.TryOpen("sales.sibling")); Assert.True(nav.TryGoBack());
        Assert.Equal("sales", nav.Current!.Id);
    }

    [Fact] public void CrossRootLinkUsesDestinationStructure()
    {
        var nav = new GuideNavigation(Library()); Assert.True(nav.TryOpen("sales.branch.leaf"));
        Assert.True(nav.TryOpen("money")); Assert.True(nav.TryGoBack()); Assert.Null(nav.Current);
    }

    [Fact] public void UnknownLinkDoesNotInventOrReplaceCurrentTopic()
    {
        var nav = new GuideNavigation(Library()); Assert.True(nav.TryOpen("sales")); var current = nav.Current;
        Assert.False(nav.TryOpen("missing")); Assert.Same(current, nav.Current);
    }

    [Fact] public void ResetReturnsToHomeWithoutInventingAnExtraLevel()
    {
        var nav = new GuideNavigation(Library()); Assert.True(nav.TryOpen("sales.branch.leaf"));
        nav.Reset(); Assert.Null(nav.Current); Assert.False(nav.TryGoBack());
    }

    [Fact] public void RepeatedHomeBackRemainsAHostCloseRequest()
    {
        var nav = new GuideNavigation(Library()); Assert.False(nav.TryGoBack()); Assert.False(nav.TryGoBack());
        Assert.Null(nav.Current);
    }

    [Fact] public void DisplayPathAndTitleDoNotDefineTheParentRoute()
    {
        var nav = new GuideNavigation(Library()); Assert.True(nav.TryOpen("sales.branch"));
        Assert.True(nav.TryGoBack()); Assert.Equal("sales", nav.Current!.Id);
        Assert.Equal("Not a navigation route", nav.Current.Path);
    }

    [Fact] public void NullLibraryIsRejectedAtConstruction()
    {
        Assert.Throws<ArgumentNullException>((Action)(() => { _ = new GuideNavigation(null!); }));
    }

    [Fact] public void EveryPackagedTopicBacksThroughItsParentsThenHomeThenClose()
    {
        var library = GuideLibrary.Load(Path.Combine(AppContext.BaseDirectory, "Guide", "guide.json"));
        var queue = new Queue<GuideTopic>(library.Roots); var visited = new HashSet<string>();
        while (queue.TryDequeue(out var topic))
        {
            Assert.True(visited.Add(topic.Id)); var nav = new GuideNavigation(library);
            Assert.True(nav.TryOpen(topic.Id));
            for (var parent = library.Find(topic.Parent); parent is not null; parent = library.Find(parent.Parent))
            {
                Assert.True(nav.TryGoBack()); Assert.Same(parent, nav.Current);
            }
            Assert.True(nav.TryGoBack()); Assert.Null(nav.Current); Assert.False(nav.TryGoBack());
            foreach (var child in library.Children(topic.Id)) queue.Enqueue(child);
        }
        Assert.Equal(96, visited.Count);
    }
}
