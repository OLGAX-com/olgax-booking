namespace OlgaxBook.Application.Common.Contracts;

public sealed record PagedResponse<T>
{
    public IReadOnlyList<T> Items { get; }
    public int Page { get; }
    public int PageSize { get; }
    public int TotalCount { get; }
    public int TotalPages { get; }

    public PagedResponse(
        IReadOnlyList<T> items,
        int page,
        int pageSize,
        int totalCount)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentOutOfRangeException.ThrowIfLessThan(page, PaginationQuery.MinPage);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, PaginationQuery.MinPageSize);
        ArgumentOutOfRangeException.ThrowIfNegative(totalCount);

        Items = items;
        Page = page;
        PageSize = pageSize;
        TotalCount = totalCount;
        TotalPages = totalCount == 0
            ? 0
            : ((totalCount - 1) / pageSize) + 1;
    }

    public static PagedResponse<T> Create(
        IReadOnlyList<T> items,
        PaginationQuery pagination,
        int totalCount)
    {
        ArgumentNullException.ThrowIfNull(pagination);

        return new PagedResponse<T>(
            items,
            pagination.NormalizedPage,
            pagination.NormalizedPageSize,
            totalCount);
    }

    public static PagedResponse<T> Empty(
        int page = PaginationQuery.DefaultPage,
        int pageSize = PaginationQuery.DefaultPageSize)
        => new(Array.Empty<T>(), page, pageSize, 0);
}

