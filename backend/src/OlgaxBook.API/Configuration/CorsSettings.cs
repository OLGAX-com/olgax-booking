namespace OlgaxBook.API.Configuration;

public sealed class CorsSettings
{
    public const string SectionName = "Cors";
    public const string PolicyName = "FrontendCors";

    public string[] AllowedOrigins { get; init; } = [];

    public string[] GetValidatedOrigins()
    {
        if (AllowedOrigins is null || AllowedOrigins.Length == 0)
        {
            return [];
        }

        var validated = new List<string>(AllowedOrigins.Length);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var rawOrigin in AllowedOrigins)
        {
            if (string.IsNullOrWhiteSpace(rawOrigin))
            {
                throw new InvalidOperationException(
                    "Cors:AllowedOrigins must not contain empty or whitespace entries.");
            }

            var trimmed = rawOrigin.Trim();
            if (trimmed.Contains('*', StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Wildcard CORS origin '{rawOrigin}' is not allowed. Configure explicit http/https origins.");
            }

            var normalized = trimmed.TrimEnd('/');
            if (!Uri.TryCreate(normalized, UriKind.Absolute, out var uri)
                || (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                || string.IsNullOrWhiteSpace(uri.Host)
                || !string.IsNullOrEmpty(uri.UserInfo)
                || !string.Equals(uri.AbsolutePath, "/", StringComparison.Ordinal)
                || !string.IsNullOrEmpty(uri.Query)
                || !string.IsNullOrEmpty(uri.Fragment))
            {
                throw new InvalidOperationException(
                    $"Invalid CORS origin '{rawOrigin}'. Configure an explicit http or https origin without path, query, fragment, or credentials.");
            }

            var canonicalOrigin = uri.GetLeftPart(UriPartial.Authority);
            if (seen.Add(canonicalOrigin))
            {
                validated.Add(canonicalOrigin);
            }
        }

        return [.. validated];
    }
}

