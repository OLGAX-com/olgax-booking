namespace OlgaxBook.Infrastructure.Persistence;

/// <summary>
/// Builds PostgreSQL <c>ILIKE</c> contains patterns with explicit literal wildcard escaping.
/// Always pass <see cref="EscapeCharacter"/> as the third argument to <c>EF.Functions.ILike</c>
/// because Npgsql's 2-argument overload emits <c>ESCAPE ''</c> (no escape character).
/// </summary>
internal static class PostgreSqlLikePattern
{
    public const string EscapeCharacter = "\\";

    public static string Contains(string rawSearch)
    {
        var escaped = rawSearch
            .Trim()
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);

        return $"%{escaped}%";
    }
}
