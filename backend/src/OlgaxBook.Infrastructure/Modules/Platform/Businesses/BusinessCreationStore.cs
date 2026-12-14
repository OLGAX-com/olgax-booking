using Microsoft.EntityFrameworkCore;

using Npgsql;

using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.Modules.Platform.Businesses;

/// <summary>
/// Persists a new <see cref="Business"/> and its initial active <see cref="BusinessRole.Owner"/>
/// <see cref="BusinessMembership"/> atomically in PostgreSQL.
/// </summary>
public sealed class BusinessCreationStore : IBusinessCreationStore
{
    private const string DuplicateSlugMessage = "A business with this slug already exists.";
    private const string DuplicateSlugErrorCode = "BUSINESS_SLUG_ALREADY_EXISTS";
    private const string AccountSuspendedMessage = "Your account is suspended or inactive.";
    private const string AccountSuspendedErrorCode = "ACCOUNT_SUSPENDED";

    private readonly OlgaxBookDbContext _dbContext;

    public BusinessCreationStore(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<BusinessResponse> CreateAsync(
        Guid ownerUserId,
        string name,
        string normalizedSlug,
        string timeZone,
        string normalizedCurrency,
        CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == ownerUserId)
            .Select(u => new { u.Id, u.IsActive })
            .SingleOrDefaultAsync(cancellationToken);

        if (user is null)
        {
            throw new UnauthorizedAppException();
        }

        if (!user.IsActive)
        {
            throw new ForbiddenException(AccountSuspendedMessage, AccountSuspendedErrorCode);
        }

        var slugExists = await _dbContext.Businesses
            .AsNoTracking()
            .AnyAsync(b => b.Slug == normalizedSlug, cancellationToken);

        if (slugExists)
        {
            throw new ConflictException(DuplicateSlugMessage, DuplicateSlugErrorCode);
        }

        var businessId = Guid.NewGuid();
        var business = new Business
        {
            Id = businessId,
            Name = name,
            Slug = normalizedSlug,
            IsActive = true,
            TimeZone = timeZone,
            Currency = normalizedCurrency
        };

        var membership = new BusinessMembership
        {
            Id = Guid.NewGuid(),
            BusinessId = businessId,
            UserId = ownerUserId,
            Role = BusinessRole.Owner,
            Status = BusinessMembershipStatus.Active,
            JoinedAt = DateTimeOffset.UtcNow
        };

        _dbContext.Businesses.Add(business);
        _dbContext.BusinessMemberships.Add(membership);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ConflictException(DuplicateSlugMessage, ex, DuplicateSlugErrorCode);
        }

        return new BusinessResponse(
            business.Id,
            business.Name,
            business.Slug,
            business.TimeZone,
            business.Currency,
            business.IsActive,
            membership.Role,
            business.CreatedAt);
    }
}
