using System.Collections.Frozen;
using System.Text.RegularExpressions;

using OlgaxBook.Application.Common.Validation;

namespace OlgaxBook.Application.Modules.Platform.Businesses;

/// <summary>
/// Shared validation and normalization helpers for business workspace creation and profile updates.
/// </summary>
public static partial class BusinessValidation
{
    public const int MaxNameLength = 200;
    public const int MaxSlugLength = 100;
    public const int MaxTimeZoneLength = 100;

    /// <summary>
    /// Reserved top-level route names per architecture decision D10.
    /// </summary>
    public static readonly FrozenSet<string> ReservedSlugs = FrozenSet.ToFrozenSet(
        [
            "admin",
            "api",
            "auth",
            "login",
            "register",
            "settings",
            "public",
            "health",
            "book",
            "app"
        ],
        StringComparer.Ordinal);

    public static void ValidateBusinessInputs(
        ValidationErrorBuilder errors,
        string? name,
        string? slug,
        string? timeZone,
        string? currency)
    {
        ArgumentNullException.ThrowIfNull(errors);

        ValidateProfileInputs(errors, name, timeZone, currency);

        var normalizedSlug = NormalizeSlug(slug);
        if (string.IsNullOrEmpty(normalizedSlug))
        {
            errors.Add("slug", "Business slug is required.");
        }
        else if (normalizedSlug.Length > MaxSlugLength)
        {
            errors.Add("slug", $"Business slug must not exceed {MaxSlugLength} characters.");
        }
        else if (!SlugPattern().IsMatch(normalizedSlug))
        {
            errors.Add(
                "slug",
                "Business slug must contain only lowercase letters, numbers, and single hyphens, and cannot start or end with a hyphen.");
        }
        else if (ReservedSlugs.Contains(normalizedSlug))
        {
            errors.Add("slug", "This business slug is reserved and cannot be used.");
        }
    }

    public static void ValidateProfileInputs(
        ValidationErrorBuilder errors, string? name, string? timeZone, string? currency)
    {
        errors.ValidateRequiredText(name, "name", "Business name", MaxNameLength);
        var trimmedTimeZone = NormalizeTimeZone(timeZone);
        if (string.IsNullOrEmpty(trimmedTimeZone))
        {
            errors.Add("timeZone", "Time zone is required.");
        }
        else if (trimmedTimeZone.Length > MaxTimeZoneLength)
        {
            errors.Add("timeZone", $"Time zone must not exceed {MaxTimeZoneLength} characters.");
        }
        else if (!IsValidIanaTimeZone(trimmedTimeZone))
        {
            errors.Add(
                "timeZone",
                "Time zone must be a valid IANA time zone identifier (for example, Asia/Colombo).");
        }

        errors.ValidateAllowedCurrency(currency, "currency");
    }

    public static string NormalizeName(string? name) => name?.Trim() ?? string.Empty;

    public static string NormalizeSlug(string? slug) => slug?.Trim().ToLowerInvariant() ?? string.Empty;

    public static string NormalizeTimeZone(string? timeZone) => timeZone?.Trim() ?? string.Empty;

    public static string NormalizeCurrency(string? currency) => currency?.Trim().ToUpperInvariant() ?? string.Empty;

    private static bool IsValidIanaTimeZone(string timeZone)
        => TimeZoneInfo.TryConvertIanaIdToWindowsId(timeZone, out _)
            && TimeZoneInfo.TryFindSystemTimeZoneById(timeZone, out _);

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex SlugPattern();
}
