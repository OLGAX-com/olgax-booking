using System.Collections.Frozen;
using System.Text.RegularExpressions;

using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Common.Validation;

namespace OlgaxBook.Application.Modules.Platform.Businesses;

public interface ICreateBusinessHandler
{
    Task<BusinessResponse> HandleAsync(
        CreateBusinessRequest request,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Validates workspace creation inputs (D6 currency, D10 slug rules, IANA time zone),
/// derives ownership strictly from <see cref="ICurrentUser"/>, and delegates atomic creation.
/// </summary>
public sealed partial class CreateBusinessHandler : ICreateBusinessHandler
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

    private readonly ICurrentUser _currentUser;
    private readonly IBusinessCreationStore _businessCreationStore;

    public CreateBusinessHandler(
        ICurrentUser currentUser,
        IBusinessCreationStore businessCreationStore)
    {
        _currentUser = currentUser;
        _businessCreationStore = businessCreationStore;
    }

    public async Task<BusinessResponse> HandleAsync(
        CreateBusinessRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
        {
            throw new UnauthorizedAppException();
        }

        var errors = new ValidationErrorBuilder();

        errors.ValidateRequiredText(request.Name, "name", "Business name", MaxNameLength);

        var normalizedSlug = request.Slug?.Trim().ToLowerInvariant() ?? string.Empty;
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

        var trimmedTimeZone = request.TimeZone?.Trim() ?? string.Empty;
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

        errors.ValidateAllowedCurrency(request.Currency, "currency");

        errors.ThrowIfHasErrors();

        var trimmedName = request.Name.Trim();
        var normalizedCurrency = request.Currency.Trim().ToUpperInvariant();

        return await _businessCreationStore.CreateAsync(
            _currentUser.UserId.Value,
            trimmedName,
            normalizedSlug,
            trimmedTimeZone,
            normalizedCurrency,
            cancellationToken);
    }

    private static bool IsValidIanaTimeZone(string timeZone)
        => TimeZoneInfo.TryConvertIanaIdToWindowsId(timeZone, out _)
            && TimeZoneInfo.TryFindSystemTimeZoneById(timeZone, out _);

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex SlugPattern();
}
