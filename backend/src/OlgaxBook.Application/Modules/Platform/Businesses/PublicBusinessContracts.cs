namespace OlgaxBook.Application.Modules.Platform.Businesses;

/// <summary>
/// Strictly public-safe summary returned by anonymous public booking discovery endpoints:
/// <c>GET /api/v1/public/businesses/by-slug/{slug}</c> and
/// <c>GET /api/v1/public/businesses/{businessId}</c>.
/// Excludes owner details, member counts, emails, and internal timestamps.
/// </summary>
public sealed record PublicBusinessSummaryResponse(
    Guid Id,
    string Name,
    string Slug,
    string TimeZone,
    string Currency,
    bool PublicBookingEnabled);

public interface IPublicBusinessReader
{
    Task<PublicBusinessSummaryResponse?> GetByIdAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);

    Task<PublicBusinessSummaryResponse?> GetBySlugAsync(
        string normalizedSlug,
        CancellationToken cancellationToken = default);
}

public interface IGetPublicBusinessHandler
{
    Task<PublicBusinessSummaryResponse> GetByIdAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);

    Task<PublicBusinessSummaryResponse> GetBySlugAsync(
        string slug,
        CancellationToken cancellationToken = default);
}
