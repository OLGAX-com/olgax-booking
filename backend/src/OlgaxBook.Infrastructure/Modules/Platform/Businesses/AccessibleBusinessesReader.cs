using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.Modules.Platform.Businesses;

/// <summary>
/// Queries PostgreSQL for active businesses where the authenticated user holds an
/// <see cref="BusinessMembershipStatus.Active"/> membership.
/// </summary>
public sealed class AccessibleBusinessesReader : IAccessibleBusinessesReader
{
    private const string AccountSuspendedMessage = "Your account is suspended or inactive.";
    private const string AccountSuspendedErrorCode = "ACCOUNT_SUSPENDED";

    private readonly OlgaxBookDbContext _dbContext;

    public AccessibleBusinessesReader(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<BusinessResponse>> GetAccessibleByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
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

        return await _dbContext.BusinessMemberships
            .AsNoTracking()
            .Where(m =>
                m.UserId == userId
                && m.Status == BusinessMembershipStatus.Active
                && m.Business.IsActive)
            .OrderBy(m => m.Business.Name)
            .ThenBy(m => m.Business.Id)
            .Select(m => new BusinessResponse(
                m.Business.Id,
                m.Business.Name,
                m.Business.Slug,
                m.Business.TimeZone,
                m.Business.Currency,
                m.Business.IsActive,
                m.Role,
                m.Business.CreatedAt))
            .ToListAsync(cancellationToken);
    }
}
