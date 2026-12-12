namespace OlgaxBook.Application.Common.Contracts;

/// <summary>
/// Standard query parameters for paginated and sortable list endpoints
/// (<c>?page=1&amp;pageSize=20&amp;sortBy=...&amp;sortDirection=asc|desc</c>).
/// </summary>
public record PagedSortQuery : PaginationQuery
{
    public string? SortBy { get; init; }

    public string? SortDirection { get; init; }

    public PagedSortQuery()
    {
    }

    public PagedSortQuery(
        int page,
        int pageSize,
        string? sortBy = null,
        string? sortDirection = null)
        : base(page, pageSize)
    {
        SortBy = sortBy;
        SortDirection = sortDirection;
    }
}
