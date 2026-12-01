using System.IO;
using System.Text.Json;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>Public guide presentation projection, not WPF scrolling/layout/heading activation proof.</summary>
public sealed class GuidePageTests
{
    private static GuideLibrary Library()
    {
        var bundle = new GuideBundle { Version = "Synthetic", Date = "2026-11-10" };
        foreach (var id in new[] { "sales", "stock", "customers", "money", "system", "basics" })
            bundle.Topics.Add(new GuideTopic { Id = id, Title = id });
        bundle.Topics.Add(new GuideTopic { Id = "sales.branch", Parent = "sales", Title = "Branch" });
        bundle.Topics.Add(new GuideTopic { Id = "sales.sibling", Parent = "sales", Title = "Sibling" });
        bundle.Topics.Add(new GuideTopic
        {
            Id = "sales.branch.leaf", Parent = "sales.branch", Title = "Leaf",
            Blocks = new()
            {
                new GuideBlock { Kind = "paragraph", Text = "Purpose" },
                new GuideBlock { Kind = "heading", Text = "First heading" },
                new GuideBlock { Kind = "table", Rows = new() { new() { "heading", "Cell" } } },
                new GuideBlock { Kind = "item", Text = "Step" },
                new GuideBlock { Kind = "heading", Text = "Second heading" }
            }
        });
        var folder = Path.Combine(Path.GetTempPath(), "area11-guide-page", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, "guide.json"); File.WriteAllText(path, JsonSerializer.Serialize(bundle));
            return GuideLibrary.Load(path);
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact] public void NullLibraryIsRejected()
        => Assert.Throws<ArgumentNullException>((Action)(() => { _ = GuidePage.Find(null!, "sales"); }));

    [Fact] public void UnknownTopicDoesNotInventAPage()
        => Assert.Null(GuidePage.Find(Library(), "missing"));

    [Fact] public void RootWithChildrenIsADirectory()
        => Assert.True(GuidePage.Find(Library(), "sales")!.IsDirectory);

    [Fact] public void IntermediateBranchIsADirectoryNotAnArticle()
        => Assert.True(GuidePage.Find(Library(), "sales.branch")!.IsDirectory);

    [Fact] public void LeafIsAnArticleWithoutChildRows()
    {
        var page = GuidePage.Find(Library(), "sales.branch.leaf")!;
        Assert.False(page.IsDirectory); Assert.Empty(page.Children);
    }

    [Fact] public void DirectoryContainsOnlyDirectChildrenInAuthoredOrder()
    {
        var page = GuidePage.Find(Library(), "sales")!;
        Assert.Equal(new[] { "sales.branch", "sales.sibling" }, page.Children.Select(child => child.Id));
        Assert.DoesNotContain(page.Children, child => child.Id == "sales.branch.leaf");
    }

    [Fact] public void OutlineKeepsRealBodyBlockIndicesAndTitles()
    {
        var page = GuidePage.Find(Library(), "sales.branch.leaf")!;
        Assert.Equal(new[] { 1, 4 }, page.Headings.Select(heading => heading.BlockIndex));
        Assert.Equal(new[] { "First heading", "Second heading" }, page.Headings.Select(heading => heading.Title));
    }

    [Fact] public void DuplicateHeadingNamesRemainSeparateTargets()
    {
        var library = Library(); var topic = library.Find("sales.branch.leaf")!; topic.Blocks[4].Text = "First heading";
        var page = GuidePage.Find(library, topic.Id)!;
        Assert.Equal(2, page.Headings.Count); Assert.Equal(page.Headings[0].Title, page.Headings[1].Title);
        Assert.NotEqual(page.Headings[0].BlockIndex, page.Headings[1].BlockIndex);
    }

    [Fact] public void TableCellsAndItemsDoNotBecomeOutlineHeadings()
    {
        var page = GuidePage.Find(Library(), "sales.branch.leaf")!;
        Assert.DoesNotContain(page.Headings, heading => heading.BlockIndex == 2 || heading.BlockIndex == 3);
    }

    [Fact] public void NoHeadingsProducesAnEmptyOutline()
        => Assert.Empty(GuidePage.Find(Library(), "sales.sibling")!.Headings);

    [Fact] public void DirectoryProjectionKeepsItsFullAuthoredBody()
    {
        var library = Library(); var topic = library.Find("sales")!;
        topic.Blocks.Add(new GuideBlock { Kind = "paragraph", Text = "Complete directory guidance" });
        var page = GuidePage.Find(library, topic.Id)!;
        Assert.Same(topic, page.Topic); Assert.Equal("Complete directory guidance", Assert.Single(page.Topic.Blocks).Text);
        Assert.True(page.IsDirectory);
    }

    [Fact] public void OutlineProjectionDoesNotChangeStructuralNavigation()
    {
        var library = Library(); var nav = new GuideNavigation(library); Assert.True(nav.TryOpen("sales.branch.leaf"));
        var before = nav.Current; _ = GuidePage.Find(library, before!.Id);
        Assert.Same(before, nav.Current); Assert.True(nav.TryGoBack()); Assert.Equal("sales.branch", nav.Current!.Id);
    }

    [Fact] public void ProjectionCollectionsCannotBeClearedByAConsumer()
    {
        var page = GuidePage.Find(Library(), "sales")!;
        var children = Assert.IsAssignableFrom<ICollection<GuideTopic>>(page.Children);
        Assert.Throws<NotSupportedException>((Action)(() => children.Clear())); Assert.Equal(2, page.Children.Count);
    }

    [Fact] public void AllPackagedTopicsHaveExactDirectChildrenAndHeadingTargetsWithoutChangingContent()
    {
        var library = GuideLibrary.Load(Path.Combine(AppContext.BaseDirectory, "Guide", "guide.json"));
        var queue = new Queue<GuideTopic>(library.Roots); var visited = new HashSet<string>();
        while (queue.TryDequeue(out var topic))
        {
            Assert.True(visited.Add(topic.Id)); var before = JsonSerializer.Serialize(topic);
            var page = GuidePage.Find(library, topic.Id)!;
            Assert.Equal(library.Children(topic.Id).Select(child => child.Id), page.Children.Select(child => child.Id));
            Assert.Equal(page.Children.Count > 0, page.IsDirectory);
            var expected = topic.Blocks.Select((block, index) => (block, index)).Where(item => item.block.Kind == "heading").ToArray();
            Assert.Equal(expected.Select(item => item.index), page.Headings.Select(heading => heading.BlockIndex));
            Assert.Equal(expected.Select(item => item.block.Text), page.Headings.Select(heading => heading.Title));
            Assert.Equal(before, JsonSerializer.Serialize(topic));
            foreach (var child in page.Children) queue.Enqueue(child);
        }
        Assert.Equal(96, visited.Count);
    }
}
