using System.IO;
using System.Text.Json;
using Area11.Core.Utils;
using Xunit;

namespace Area11.Tests;

/// <summary>Reading-order projection only; not WPF/buttons/keyboard execution.</summary>
public sealed class GuideReadingOrderTests
{
    private static GuideLibrary Library()
    {
        var bundle = new GuideBundle { Version = "ReadingOrder", Date = "2026-11-30" };
        foreach (var id in new[] { "sales", "stock", "customers", "money", "system", "basics" })
            bundle.Topics.Add(new GuideTopic { Id = id, Title = id });
        // Authored (data) order must win, deeper children visited before the next sibling.
        bundle.Topics.Add(new GuideTopic { Id = "sales.branch", Parent = "sales", Title = "branch" });
        bundle.Topics.Add(new GuideTopic { Id = "sales.zebra", Parent = "sales", Title = "zebra" });
        bundle.Topics.Add(new GuideTopic { Id = "sales.branch.leaf", Parent = "sales.branch", Title = "leaf" });
        var folder = Path.Combine(Path.GetTempPath(), "area11-guide-reading-order", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var path = Path.Combine(folder, "guide.json");
            File.WriteAllText(path, JsonSerializer.Serialize(bundle));
            return GuideLibrary.Load(path);
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact] public void NullLibraryIsRejected()
        => Assert.Throws<ArgumentNullException>((Action)(() => { _ = GuideReadingOrder.Flatten(null!); }));

    [Fact] public void Flatten_UsesPreOrder_AndRespectsAuthoredOrder()
        => Assert.Equal(
            new[] { "sales", "sales.branch", "sales.branch.leaf", "sales.zebra",
                    "stock", "customers", "money", "system", "basics" },
            GuideReadingOrder.Flatten(Library()).Select(topic => topic.Id).ToArray());

    [Fact] public void Flatten_VisitsEveryTopicExactlyOnce()
    {
        var flat = GuideReadingOrder.Flatten(Library());
        Assert.Equal(9, flat.Count);
        Assert.Equal(flat.Count, flat.Select(topic => topic.Id).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact] public void Neighbours_FirstTopic_HasNoPrevious()
    {
        var (index, previous, next) = GuideReadingOrder.Neighbours(Library(), "sales");
        Assert.Equal(0, index); Assert.Equal(-1, previous); Assert.Equal(1, next);
    }

    [Fact] public void Neighbours_LastTopic_HasNoNext()
    {
        var (index, previous, next) = GuideReadingOrder.Neighbours(Library(), "basics");
        Assert.Equal(8, index); Assert.Equal(7, previous); Assert.Equal(-1, next);
    }

    [Fact] public void Neighbours_MiddleTopic_ReportsBoth()
    {
        var (index, previous, next) = GuideReadingOrder.Neighbours(Library(), "sales.branch");
        Assert.Equal(1, index); Assert.Equal(0, previous); Assert.Equal(2, next);
        var nested = GuideReadingOrder.Neighbours(Library(), "sales.branch.leaf");
        Assert.Equal(2, nested.Index); Assert.Equal(1, nested.Previous); Assert.Equal(3, nested.Next);
    }

    [Fact] public void Neighbours_UnknownId_ReturnsNoPosition()
    {
        var (index, previous, next) = GuideReadingOrder.Neighbours(Library(), "no.such.topic");
        Assert.Equal(-1, index); Assert.Equal(-1, previous); Assert.Equal(-1, next);
    }

    [Fact] public void Neighbours_NullId_ReturnsNoPosition()
    {
        var (index, previous, next) = GuideReadingOrder.Neighbours(Library(), null);
        Assert.Equal(-1, index); Assert.Equal(-1, previous); Assert.Equal(-1, next);
    }
}
