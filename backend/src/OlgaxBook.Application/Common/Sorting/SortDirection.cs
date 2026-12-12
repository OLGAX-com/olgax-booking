using OlgaxBook.Application.Common.Exceptions;

namespace OlgaxBook.Application.Common.Sorting;

/// <summary>
/// Supported sort directions for paginated list endpoints.
/// </summary>
public enum SortDirection
{
    Asc = 0,
    Desc = 1
}

/// <summary>
/// Parses client-supplied <c>sortDirection</c> query parameter values safely.
/// </summary>
public static class SortDirectionParser
{
    public const string InvalidDirectionMessage = "Sort direction must be 'asc' or 'desc'.";

    /// <summary>
    /// Attempts to parse <c>"asc"</c> or <c>"desc"</c> (case-insensitive).
    /// </summary>
    public static bool TryParse(string? value, out SortDirection direction)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            direction = SortDirection.Asc;
            return false;
        }

        var trimmed = value.Trim();

        if (string.Equals(trimmed, "asc", StringComparison.OrdinalIgnoreCase))
        {
            direction = SortDirection.Asc;
            return true;
        }

        if (string.Equals(trimmed, "desc", StringComparison.OrdinalIgnoreCase))
        {
            direction = SortDirection.Desc;
            return true;
        }

        direction = SortDirection.Asc;
        return false;
    }

    /// <summary>
    /// Returns <paramref name="defaultDirection"/> when <paramref name="value"/> is null or whitespace;
    /// otherwise parses <c>"asc"</c> or <c>"desc"</c> or throws <see cref="AppValidationException"/>.
    /// </summary>
    public static SortDirection ParseOrDefault(
        string? value,
        SortDirection defaultDirection = SortDirection.Asc)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return defaultDirection;
        }

        if (TryParse(value, out var parsed))
        {
            return parsed;
        }

        throw AppValidationException.ForField("sortDirection", InvalidDirectionMessage);
    }
}
