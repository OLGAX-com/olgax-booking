using OlgaxBook.Application.Common.Authorization;

namespace OlgaxBook.Application.Common.Interfaces;

/// <summary>
/// Reads live active business memberships from persistence so revoked or suspended
/// memberships lose access immediately on the next request (per architecture decision D2).
/// </summary>
public interface IBusinessMembershipReader
{
    Task<ActiveBusinessMembership?> GetActiveMembershipAsync(
        Guid userId,
        Guid businessId,
        CancellationToken cancellationToken = default);
}
