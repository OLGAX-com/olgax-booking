using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Sorting;

namespace OlgaxBook.UnitTests.Common;

public sealed class SortWhitelistTests
{
    private sealed record SampleItem(int Id, string Name, decimal Price);

    private static readonly SortWhitelist<SampleItem> SampleSort = SortWhitelist
        .For<SampleItem>()
        .Add("name", x => x.Name)
        .Add("price", x => x.Price)
        .WithDefault("name", SortDirection.Asc)
        .WithTieBreaker(x => x.Id)
        .Build();

    private static readonly SampleItem[] SampleData =
    [
        new(3, "Haircut", 2500m),
        new(1, "Beard Trim", 1500m),
        new(4, "Coloring", 2500m),
        new(2, "Facial", 2500m)
    ];

    [Theory]
    [InlineData("asc", SortDirection.Asc)]
    [InlineData("ASC", SortDirection.Asc)]
    [InlineData(" desc ", SortDirection.Desc)]
    public void SortDirectionParser_TryParse_AcceptsValidDirectionsCaseInsensitively(
        string rawValue,
        SortDirection expected)
    {
        var parsed = SortDirectionParser.TryParse(rawValue, out var actual);

        Assert.True(parsed);
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ascending")]
    [InlineData("down")]
    public void SortDirectionParser_TryParse_RejectsInvalidValues(string? rawValue)
    {
        var parsed = SortDirectionParser.TryParse(rawValue, out _);

        Assert.False(parsed);
    }

    [Fact]
    public void SortWhitelist_Apply_UsesDefaultSort_WhenSortByAndDirectionAreOmitted()
    {
        var sorted = SampleSort.Apply(SampleData.AsQueryable(), sortBy: null, sortDirection: null).ToList();

        Assert.Equal(["Beard Trim", "Coloring", "Facial", "Haircut"], sorted.Select(x => x.Name));
    }

    [Fact]
    public void SortWhitelist_Apply_SortsDescendingAndAppliesDeterministicTieBreaker()
    {
        // Items with Price 2500m have Ids 3, 4, 2 -> tie-breaker (Id asc) guarantees order 2, 3, 4.
        var query = new PagedSortQuery(page: 1, pageSize: 20, sortBy: "PRICE", sortDirection: "desc");

        var sorted = SampleSort.Apply(SampleData.AsQueryable(), query).ToList();

        Assert.Equal([2, 3, 4, 1], sorted.Select(x => x.Id));
    }

    [Fact]
    public void SortWhitelist_Apply_ThrowsAppValidationException_WhenSortByIsNotWhitelisted()
    {
        var ex = Assert.Throws<AppValidationException>(() =>
            SampleSort.Apply(SampleData.AsQueryable(), sortBy: "passwordHash", sortDirection: "asc"));

        Assert.True(ex.Errors.ContainsKey("sortBy"));
        Assert.Contains("name", ex.Errors["sortBy"][0]);
        Assert.Contains("price", ex.Errors["sortBy"][0]);
    }

    [Fact]
    public void SortWhitelist_Apply_AccumulatesBothSortByAndSortDirectionErrors()
    {
        var ex = Assert.Throws<AppValidationException>(() =>
            SampleSort.Apply(SampleData.AsQueryable(), sortBy: "unknownField", sortDirection: "sideways"));

        Assert.True(ex.Errors.ContainsKey("sortBy"));
        Assert.True(ex.Errors.ContainsKey("sortDirection"));
    }

    [Fact]
    public void SortWhitelistBuilder_Build_Throws_WhenTieBreakerIsMissing()
    {
        var builder = SortWhitelist
            .For<SampleItem>()
            .Add("name", x => x.Name)
            .WithDefault("name");

        Assert.Throws<InvalidOperationException>(() => builder.Build());
    }
}
