using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Domain.Modules.BusinessManagement.Entities;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.Modules.Platform.Businesses;

/// <summary>
/// Reads and updates <see cref="Business"/> workspace profile identity details (<c>M1-F06</c>),
/// enforcing slug uniqueness and writing <c>Business</c> audit log entries on change.
/// </summary>
public sealed class BusinessProfileStore : IBusinessProfileStore
{
    private const string DuplicateSlugMessage = "A business with this slug already exists.";
    private const string DuplicateSlugErrorCode = "BUSINESS_SLUG_ALREADY_EXISTS";

    private readonly OlgaxBookDbContext _dbContext;

    public BusinessProfileStore(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<BusinessProfileResponse> GetAsync(
        Guid businessId,
        BusinessRole callerRole,
        CancellationToken cancellationToken = default)
    {
        var business = await _dbContext.Businesses
            .AsNoTracking()
            .SingleOrDefaultAsync(b => b.Id == businessId && b.IsActive, cancellationToken);

        if (business is null)
        {
            throw new NotFoundException(
                $"Business '{businessId}' was not found.",
                "business_not_found");
        }

        return ToResponse(business, callerRole);
    }

    public async Task<BusinessProfileResponse> UpdateAsync(
        Guid businessId,
        Guid? actorUserId,
        BusinessRole callerRole,
        string name,
        string normalizedSlug,
        string timeZone,
        string normalizedCurrency,
        CancellationToken cancellationToken = default)
    {
        var business = await _dbContext.Businesses
            .SingleOrDefaultAsync(b => b.Id == businessId && b.IsActive, cancellationToken);

        if (business is null)
        {
            throw new NotFoundException(
                $"Business '{businessId}' was not found.",
                "business_not_found");
        }

        var slugConflict = await _dbContext.Businesses
            .AsNoTracking()
            .AnyAsync(b => b.Id != businessId && b.Slug == normalizedSlug, cancellationToken);

        if (slugConflict)
        {
            throw new ConflictException(DuplicateSlugMessage, DuplicateSlugErrorCode);
        }

        var changedFields = new List<string>(4);
        if (!string.Equals(business.Name, name, StringComparison.Ordinal))
        {
            changedFields.Add("name");
        }
        if (!string.Equals(business.Slug, normalizedSlug, StringComparison.Ordinal))
        {
            changedFields.Add("slug");
        }
        if (!string.Equals(business.TimeZone, timeZone, StringComparison.Ordinal))
        {
            changedFields.Add("timeZone");
        }
        if (!string.Equals(business.Currency, normalizedCurrency, StringComparison.Ordinal))
        {
            changedFields.Add("currency");
        }

        if (changedFields.Count > 0)
        {
            var now = DateTimeOffset.UtcNow;
            business.Name = name;
            business.Slug = normalizedSlug;
            business.TimeZone = timeZone;
            business.Currency = normalizedCurrency;
            business.UpdatedAt = now;

            var auditLog = new BusinessAuditLog
            {
                Id = Guid.NewGuid(),
                BusinessId = businessId,
                ActorUserId = actorUserId,
                Action = "Updated",
                EntityType = "Business",
                EntityId = businessId,
                Metadata = JsonSerializer.Serialize(new { changedFields }),
                OccurredAt = now,
            };

            await _dbContext.BusinessAuditLogs.AddAsync(auditLog, cancellationToken);

            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex)
                when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                throw new ConflictException(DuplicateSlugMessage, ex, DuplicateSlugErrorCode);
            }
        }

        return ToResponse(business, callerRole);
    }

    public async Task<BusinessProfileResponse> UpdateStatusAsync(
        Guid businessId,
        Guid? actorUserId,
        BusinessRole callerRole,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        var business = await _dbContext.Businesses
            .SingleOrDefaultAsync(b => b.Id == businessId && b.IsActive, cancellationToken);

        if (business is null)
        {
            throw new NotFoundException(
                $"Business '{businessId}' was not found.",
                "business_not_found");
        }

        if (business.IsActive != isActive)
        {
            var now = DateTimeOffset.UtcNow;
            business.IsActive = isActive;
            business.UpdatedAt = now;

            var auditLog = new BusinessAuditLog
            {
                Id = Guid.NewGuid(),
                BusinessId = businessId,
                ActorUserId = actorUserId,
                Action = "Updated",
                EntityType = "Business",
                EntityId = businessId,
                Metadata = JsonSerializer.Serialize(new
                {
                    changedFields = new[] { "isActive" },
                    isActive,
                }),
                OccurredAt = now,
            };

            await _dbContext.BusinessAuditLogs.AddAsync(auditLog, cancellationToken);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return ToResponse(business, callerRole);
    }

    private static BusinessProfileResponse ToResponse(
        Business business,
        BusinessRole callerRole) =>
        new(
            business.Id,
            business.Name,
            business.Slug,
            business.TimeZone,
            business.Currency,
            business.IsActive,
            callerRole,
            business.CreatedAt,
            business.UpdatedAt);
}
