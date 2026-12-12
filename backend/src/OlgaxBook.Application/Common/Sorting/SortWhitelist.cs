using System.Linq.Expressions;

using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Validation;

namespace OlgaxBook.Application.Common.Sorting;

/// <summary>
/// Factory entry point for building reusable, type-safe server-side sort whitelists.
/// </summary>
public static class SortWhitelist
{
    public static SortWhitelistBuilder<T> For<T>() => new();
}

/// <summary>
/// Fluent builder for configuring an immutable <see cref="SortWhitelist{T}"/>.
/// Store the built whitelist as a <c>static readonly</c> field per query handler.
/// </summary>
public sealed class SortWhitelistBuilder<T>
{
    private readonly Dictionary<string, Func<IQueryable<T>, bool, IOrderedQueryable<T>>> _sorters =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly List<string> _canonicalFieldNames = [];
    private string? _defaultField;
    private SortDirection _defaultDirection = SortDirection.Asc;
    private Func<IOrderedQueryable<T>, IOrderedQueryable<T>>? _tieBreaker;

    /// <summary>
    /// Registers an allowed <c>sortBy</c> field name mapped to a strongly-typed
    /// EF Core-translatable key selector (avoids value-type boxing).
    /// </summary>
    public SortWhitelistBuilder<T> Add<TKey>(
        string fieldName,
        Expression<Func<T, TKey>> keySelector)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fieldName);
        ArgumentNullException.ThrowIfNull(keySelector);

        var normalizedName = fieldName.Trim();
        if (_sorters.ContainsKey(normalizedName))
        {
            throw new InvalidOperationException(
                $"Sort field '{normalizedName}' has already been registered.");
        }

        _sorters[normalizedName] = (query, descending) =>
            descending
                ? query.OrderByDescending(keySelector)
                : query.OrderBy(keySelector);

        _canonicalFieldNames.Add(normalizedName);
        return this;
    }

    /// <summary>
    /// Sets the default sort field and direction used when <c>sortBy</c> is omitted.
    /// </summary>
    public SortWhitelistBuilder<T> WithDefault(
        string fieldName,
        SortDirection direction = SortDirection.Asc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fieldName);

        _defaultField = fieldName.Trim();
        _defaultDirection = direction;
        return this;
    }

    /// <summary>
    /// Sets the deterministic secondary sort (tie-breaker, e.g., <c>x =&gt; x.Id</c>)
    /// so paginated records never shift unpredictably when primary sort values are equal.
    /// </summary>
    public SortWhitelistBuilder<T> WithTieBreaker<TKey>(
        Expression<Func<T, TKey>> tieBreakerSelector,
        SortDirection direction = SortDirection.Asc)
    {
        ArgumentNullException.ThrowIfNull(tieBreakerSelector);

        _tieBreaker = direction == SortDirection.Desc
            ? ordered => ordered.ThenByDescending(tieBreakerSelector)
            : ordered => ordered.ThenBy(tieBreakerSelector);

        return this;
    }

    /// <summary>
    /// Validates the whitelist configuration and creates an immutable <see cref="SortWhitelist{T}"/>.
    /// </summary>
    public SortWhitelist<T> Build()
    {
        if (_sorters.Count == 0)
        {
            throw new InvalidOperationException(
                "SortWhitelist must register at least one sortable field.");
        }

        if (string.IsNullOrWhiteSpace(_defaultField) || !_sorters.ContainsKey(_defaultField))
        {
            throw new InvalidOperationException(
                "SortWhitelist must specify a default sort field that is registered in the whitelist.");
        }

        if (_tieBreaker is null)
        {
            throw new InvalidOperationException(
                "SortWhitelist must specify a deterministic tie-breaker (e.g., Id).");
        }

        return new SortWhitelist<T>(
            new Dictionary<string, Func<IQueryable<T>, bool, IOrderedQueryable<T>>>(
                _sorters,
                StringComparer.OrdinalIgnoreCase),
            _canonicalFieldNames.OrderBy(name => name, StringComparer.Ordinal).ToArray(),
            _defaultField,
            _defaultDirection,
            _tieBreaker);
    }
}

/// <summary>
/// Immutable, server-side whitelisted sorter for <see cref="IQueryable{T}"/> queries.
/// Rejects unwhitelisted <c>sortBy</c> fields and invalid <c>sortDirection</c> values with
/// <see cref="Exceptions.AppValidationException"/> (HTTP 400 ValidationProblemDetails).
/// </summary>
public sealed class SortWhitelist<T>
{
    private readonly Dictionary<string, Func<IQueryable<T>, bool, IOrderedQueryable<T>>> _sorters;
    private readonly string _defaultField;
    private readonly SortDirection _defaultDirection;
    private readonly Func<IOrderedQueryable<T>, IOrderedQueryable<T>> _tieBreaker;

    internal SortWhitelist(
        Dictionary<string, Func<IQueryable<T>, bool, IOrderedQueryable<T>>> sorters,
        IReadOnlyList<string> allowedFields,
        string defaultField,
        SortDirection defaultDirection,
        Func<IOrderedQueryable<T>, IOrderedQueryable<T>> tieBreaker)
    {
        _sorters = sorters;
        AllowedFields = allowedFields;
        _defaultField = defaultField;
        _defaultDirection = defaultDirection;
        _tieBreaker = tieBreaker;
    }

    /// <summary>
    /// Canonical list of allowed <c>sortBy</c> field names for this endpoint.
    /// </summary>
    public IReadOnlyList<string> AllowedFields { get; }

    /// <summary>
    /// Validates <paramref name="sortBy"/> and <paramref name="sortDirection"/> and records
    /// any failures in <paramref name="errors"/> without throwing immediately.
    /// </summary>
    public void Validate(
        string? sortBy,
        string? sortDirection,
        ValidationErrorBuilder errors)
    {
        ArgumentNullException.ThrowIfNull(errors);

        if (!string.IsNullOrWhiteSpace(sortBy) && !_sorters.ContainsKey(sortBy.Trim()))
        {
            errors.Add(
                "sortBy",
                $"Invalid sortBy value. Allowed values are: {string.Join(", ", AllowedFields)}.");
        }

        if (!string.IsNullOrWhiteSpace(sortDirection)
            && !SortDirectionParser.TryParse(sortDirection, out _))
        {
            errors.Add("sortDirection", SortDirectionParser.InvalidDirectionMessage);
        }
    }

    /// <summary>
    /// Validates <paramref name="sortBy"/> and <paramref name="sortDirection"/>, throws
    /// <see cref="Exceptions.AppValidationException"/> on invalid input, and applies the
    /// whitelisted primary sort followed by the deterministic tie-breaker.
    /// </summary>
    public IOrderedQueryable<T> Apply(
        IQueryable<T> query,
        string? sortBy,
        string? sortDirection)
    {
        ArgumentNullException.ThrowIfNull(query);

        var errors = new ValidationErrorBuilder();
        Validate(sortBy, sortDirection, errors);
        errors.ThrowIfHasErrors();

        var field = string.IsNullOrWhiteSpace(sortBy) ? _defaultField : sortBy.Trim();
        var direction = string.IsNullOrWhiteSpace(sortDirection)
            ? _defaultDirection
            : SortDirectionParser.ParseOrDefault(sortDirection, _defaultDirection);

        var primaryOrdered = _sorters[field](query, direction == SortDirection.Desc);
        return _tieBreaker(primaryOrdered);
    }

    /// <summary>
    /// Applies whitelisted sorting using <see cref="PagedSortQuery.SortBy"/> and
    /// <see cref="PagedSortQuery.SortDirection"/>.
    /// </summary>
    public IOrderedQueryable<T> Apply(IQueryable<T> query, PagedSortQuery queryParams)
    {
        ArgumentNullException.ThrowIfNull(queryParams);
        return Apply(query, queryParams.SortBy, queryParams.SortDirection);
    }
}
