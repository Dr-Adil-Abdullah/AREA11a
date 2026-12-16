using System.Linq;
using Area11.Core.Models;
using Area11.Core.Services;
using Xunit;

namespace Area11.Tests;

/// <summary>The Counter's initial space/dot marker opens the full catalog without changing its order.</summary>
public sealed class CounterSearchMarkerTests
{
    [Theory]
    [InlineData(" ", "")]
    [InlineData("    ", "")]
    [InlineData(".", "")]
    [InlineData(".   ", "")]
    [InlineData(".  panadol", "panadol")]
    [InlineData(".  500mg", "500mg")]
    [InlineData(" panadol 500mg ", "panadol 500mg")]
    [InlineData("panadol. 500mg", "panadol. 500mg")]
    public void CounterSearchParserKeepsOnlyTheQueryAfterAnInitialMarker(string input, string expected)
    {
        Assert.Equal(expected, PackagingPolicy.ParseCounterSearch(input).Term);
    }

    [Fact]
    public void EmptySearchStaysClosedButSpaceAndDotMarkersAreActive()
    {
        var empty = PackagingPolicy.ParseCounterSearch(string.Empty);
        Assert.False(empty.IsActive);
        Assert.Equal(string.Empty, empty.Term);

        foreach (var marker in new[] { " ", "    ", "\t", ".", ".   " })
        {
            var query = PackagingPolicy.ParseCounterSearch(marker);
            Assert.True(query.IsActive);
            Assert.Equal(string.Empty, query.Term);
        }
    }

    [Fact]
    public void SpaceAndDotMarkersShowAllProductsInCatalogOrder()
    {
        var catalog = new[]
        {
            new Product { Id = 8, Name = "Zinc syrup" },
            new Product { Id = 3, Name = "Aspirin" },
            new Product { Id = 5, Name = "Vitamin tablets" }
        };

        foreach (var marker in new[] { " ", "." })
        {
            var term = PackagingPolicy.ParseCounterSearch(marker).Term;
            var shown = catalog.Where(product => PackagingPolicy.Matches(product, term));
            Assert.Equal(new[] { 8, 3, 5 }, shown.Select(product => product.Id));
        }
    }

    [Fact]
    public void DotMarkerThenLettersOrDigitsFiltersLikeAnOrdinarySearch()
    {
        var panadol = new Product
        {
            Id = 12,
            Name = "Panadol",
            StrengthValue = 500,
            StrengthUnit = "mg"
        };
        var disprin = new Product { Id = 13, Name = "Disprin" };

        Assert.True(PackagingPolicy.Matches(panadol,
            PackagingPolicy.ParseCounterSearch(". panadol 500mg").Term));
        Assert.True(PackagingPolicy.Matches(panadol,
            PackagingPolicy.ParseCounterSearch(". 500mg").Term));
        Assert.False(PackagingPolicy.Matches(disprin,
            PackagingPolicy.ParseCounterSearch(". panadol 500mg").Term));
    }
}
