using OlgaxBook.Application.Common.Authorization;

namespace OlgaxBook.Application.Common.Interfaces;

/// <summary>
/// Reusable business membership and permission guard enforcing architecture decisions
/// D2 (live role/permission matrix) and D8 (403 for non-members/insufficient role,
/// 404 for cross-business child resources).
/// </summary>
public interface IBusinessAuthorizationService
{
    /// <summary>
    /// Verifies that the current user is authenticated, holds a live active membership
    /// in <paramref name="businessId"/>, and has <paramref name="permission"/>.
    /// </summary>
    Task<ActiveBusinessMembership> AuthorizeAsync(
        Guid businessId,
        string permission,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Verifies that the current user holds any live active membership in
    /// <paramref name="businessId"/> (<see cref="BusinessPermissions.BusinessAccess"/>).
    /// </summary>
    Task<ActiveBusinessMembership> RequireActiveMembershipAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Enforces D8 cross-business isolation for child resources: throws
    /// <see cref="Exceptions.NotFoundException"/> (HTTP 404) when the resource does not
    /// exist or belongs to a different business, avoiding cross-tenant existence leaks.
    /// </summary>
    void EnsureResourceBelongsToBusiness(
        Guid expectedBusinessId,
        Guid? resourceBusinessId,
        string resourceName = "resource");
}
