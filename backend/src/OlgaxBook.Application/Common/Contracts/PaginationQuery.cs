using OlgaxBook.Application.Common.Exceptions;

namespace OlgaxBook.Application.Common.Contracts;

public record PaginationQuery
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 20;
    public const int MinPage = 1;
    public const int MinPageSize = 1;
    public const int MaxPageSize = 100;

    public int Page { get; init; } = DefaultPage;
    public int PageSize { get; init; } = DefaultPageSize;

    public PaginationQuery()
    {
    }

    public PaginationQuery(int page, int pageSize)
    {
        Page = page;
        PageSize = pageSize;
    }

    public int NormalizedPage => Page < MinPage ? MinPage : Page;

    public int NormalizedPageSize => Math.Clamp(PageSize, MinPageSize, MaxPageSize);

    public int Skip
    {
        get
        {
            long skip = (long)(NormalizedPage - 1) * NormalizedPageSize;
            return skip > int.MaxValue ? int.MaxValue : (int)skip;
        }
    }

    public int Take => NormalizedPageSize;

    public PaginationQuery Normalize() => new(NormalizedPage, NormalizedPageSize);

    public void Validate()
    {
        Dictionary<string, string[]>? errors = null;

        if (Page < MinPage)
        {
            errors ??= new Dictionary<string, string[]>(StringComparer.Ordinal);
            errors["page"] = [$"Page must be greater than or equal to {MinPage}."];
        }

        if (PageSize < MinPageSize || PageSize > MaxPageSize)
        {
            errors ??= new Dictionary<string, string[]>(StringComparer.Ordinal);
            errors["pageSize"] = [$"Page size must be between {MinPageSize} and {MaxPageSize}."];
        }

        if (errors is null && (long)(Page - 1) * PageSize > int.MaxValue)
        {
            errors = new Dictionary<string, string[]>(StringComparer.Ordinal)
            {
                ["page"] = ["The requested page exceeds the maximum supported offset."]
            };
        }

        if (errors is not null)
        {
            throw new AppValidationException(errors);
        }
    }
}

