using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Domain.BusinessManagement;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.Modules.Platform.Businesses;

/// <summary>
/// Reads active business public-safe summary fields and resolves the effective
/// <c>booking.publicBookingEnabled</c> setting for anonymous public booking pages.
/// </summary>
public sealed class PublicBusinessReader : IPublicBusinessReader
{
    private readonly OlgaxBookDbContext _dbContext;

    public PublicBusinessReader(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PublicBusinessSummaryResponse?> GetByIdAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        var business = await _dbContext.Businesses
            .AsNoTracking()
            .Where(b => b.Id == businessId && b.IsActive)
            .Select(b => new
            {
                b.Id,
                b.Name,
                b.Slug,
                b.TimeZone,
                b.Currency
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (business is null)
        {
            return null;
        }

        var publicBookingEnabled = await ReadPublicBookingEnabledAsync(business.Id, cancellationToken);
        return new PublicBusinessSummaryResponse(
            business.Id,
            business.Name,
            business.Slug,
            business.TimeZone,
            business.Currency,
            publicBookingEnabled);
    }

    public async Task<PublicBusinessSummaryResponse?> GetBySlugAsync(
        string normalizedSlug,
        CancellationToken cancellationToken = default)
    {
        var business = await _dbContext.Businesses
            .AsNoTracking()
            .Where(b => b.Slug == normalizedSlug && b.IsActive)
            .Select(b => new
            {
                b.Id,
                b.Name,
                b.Slug,
                b.TimeZone,
                b.Currency
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (business is null)
        {
            return null;
        }

        var publicBookingEnabled = await ReadPublicBookingEnabledAsync(business.Id, cancellationToken);
        return new PublicBusinessSummaryResponse(
            business.Id,
            business.Name,
            business.Slug,
            business.TimeZone,
            business.Currency,
            publicBookingEnabled);
    }

    private async Task<bool> ReadPublicBookingEnabledAsync(
        Guid businessId,
        CancellationToken cancellationToken)
    {
        var rawValue = await _dbContext.BusinessSettings
            .AsNoTracking()
            .Where(s => s.BusinessId == businessId && s.SettingKey == BusinessSettingKeys.PublicBookingEnabled)
            .Select(s => s.SettingValue)
            .SingleOrDefaultAsync(cancellationToken);

        return bool.TryParse(rawValue, out var parsed)
            ? parsed
            : BusinessSettingsDefaults.PublicBookingEnabled;
    }
}
