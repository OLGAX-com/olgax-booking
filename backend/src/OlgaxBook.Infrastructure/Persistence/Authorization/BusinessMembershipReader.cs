using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.Infrastructure.Persistence.Authorization;

/// <summary>
/// Queries live active business memberships from PostgreSQL per request using the
/// unique (business_id, user_id) index so revoked/suspended memberships and inactive
/// businesses lose access immediately.
/// </summary>
public sealed class BusinessMembershipReader : IBusinessMembershipReader
{
    private readonly OlgaxBookDbContext _dbContext;

    public BusinessMembershipReader(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<ActiveBusinessMembership?> GetActiveMembershipAsync(
        Guid userId,
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.BusinessMemberships
            .AsNoTracking()
            .Where(m =>
                m.UserId == userId
                && m.BusinessId == businessId
                && m.Status == BusinessMembershipStatus.Active
                && m.Business.IsActive)
            .Select(m => new ActiveBusinessMembership(m.BusinessId, m.UserId, m.Role))
            .SingleOrDefaultAsync(cancellationToken);
    }
}
