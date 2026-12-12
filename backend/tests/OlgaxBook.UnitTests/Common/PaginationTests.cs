using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;

namespace OlgaxBook.UnitTests.Common;

public sealed class PaginationTests
{
    [Fact]
    public void PaginationQuery_Defaults_ArePage1AndPageSize20()
    {
        var query = new PaginationQuery();

        Assert.Equal(PaginationQuery.DefaultPage, query.Page);
        Assert.Equal(PaginationQuery.DefaultPageSize, query.PageSize);
        Assert.Equal(1, query.NormalizedPage);
        Assert.Equal(20, query.NormalizedPageSize);
        Assert.Equal(0, query.Skip);
        Assert.Equal(20, query.Take);
    }

    [Theory]
    [InlineData(-5, 0, 1, 1)]
    [InlineData(0, 20, 1, 20)]
    [InlineData(3, 500, 3, 100)]
    [InlineData(2, 25, 2, 25)]
    public void PaginationQuery_Normalize_ClampsOutOfRangeValues(
        int page,
        int pageSize,
        int expectedPage,
        int expectedPageSize)
    {
        var query = new PaginationQuery(page, pageSize);

        var normalized = query.Normalize();

        Assert.Equal(expectedPage, normalized.Page);
        Assert.Equal(expectedPageSize, normalized.PageSize);
        Assert.Equal((expectedPage - 1) * expectedPageSize, query.Skip);
        Assert.Equal(expectedPageSize, query.Take);
    }

    [Fact]
    public void PaginationQuery_Validate_ThrowsAppValidationException_WhenPageAndPageSizeOutOfRange()
    {
        var query = new PaginationQuery(page: 0, pageSize: 101);

        var ex = Assert.Throws<AppValidationException>(() => query.Validate());

        Assert.True(ex.Errors.ContainsKey("page"));
        Assert.True(ex.Errors.ContainsKey("pageSize"));
    }

    [Fact]
    public void PaginationQuery_Validate_ThrowsAppValidationException_WhenOffsetOverflowsInt32()
    {
        var query = new PaginationQuery(page: int.MaxValue, pageSize: 100);

        var ex = Assert.Throws<AppValidationException>(() => query.Validate());

        Assert.True(ex.Errors.ContainsKey("page"));
    }

    [Fact]
    public void PaginationQuery_Validate_DoesNotThrow_ForValidBounds()
    {
        var query = new PaginationQuery(page: 2, pageSize: 50);

        var exception = Record.Exception(() => query.Validate());

        Assert.Null(exception);
    }

    [Theory]
    [InlineData(0, 20, 0)]
    [InlineData(1, 20, 1)]
    [InlineData(20, 20, 1)]
    [InlineData(21, 20, 2)]
    [InlineData(100, 25, 4)]
    public void PagedResponse_CalculatesTotalPagesAccurately(
        int totalCount,
        int pageSize,
        int expectedTotalPages)
    {
        var response = new PagedResponse<string>(["item"], page: 1, pageSize: pageSize, totalCount: totalCount);

        Assert.Equal(expectedTotalPages, response.TotalPages);
        Assert.Equal(totalCount, response.TotalCount);
        Assert.Equal(1, response.Page);
        Assert.Equal(pageSize, response.PageSize);
    }

    [Fact]
    public void PagedResponse_Create_UsesNormalizedPaginationValues()
    {
        var query = new PaginationQuery(page: 0, pageSize: 500);

        var response = PagedResponse<string>.Create(["a", "b"], query, totalCount: 2);

        Assert.Equal(1, response.Page);
        Assert.Equal(PaginationQuery.MaxPageSize, response.PageSize);
        Assert.Equal(2, response.TotalCount);
        Assert.Equal(1, response.TotalPages);
    }

    [Fact]
    public void PagedResponse_Empty_ReturnsZeroItemsAndZeroTotalPages()
    {
        var response = PagedResponse<int>.Empty();

        Assert.Empty(response.Items);
        Assert.Equal(PaginationQuery.DefaultPage, response.Page);
        Assert.Equal(PaginationQuery.DefaultPageSize, response.PageSize);
        Assert.Equal(0, response.TotalCount);
        Assert.Equal(0, response.TotalPages);
    }
}
