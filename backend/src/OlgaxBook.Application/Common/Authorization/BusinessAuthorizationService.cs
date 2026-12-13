using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;

namespace OlgaxBook.Application.Common.Authorization;

/// <summary>
/// Enforces per-request live business membership, D2 role permissions, and D8
/// cross-business child resource isolation.
/// </summary>
public sealed class BusinessAuthorizationService : IBusinessAuthorizationService
{
    private const string NonMemberForbiddenMessage =
        "You do not have permission to access this business.";

    private const string InsufficientRoleForbiddenMessage =
        "You do not have permission to perform this action for this business.";

    private readonly ICurrentUser _currentUser;
    private readonly IBusinessMembershipReader _membershipReader;

    public BusinessAuthorizationService(
        ICurrentUser currentUser,
        IBusinessMembershipReader membershipReader)
    {
        _currentUser = currentUser;
        _membershipReader = membershipReader;
    }

    public async Task<ActiveBusinessMembership> AuthorizeAsync(
        Guid businessId,
        string permission,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
        {
            throw new UnauthorizedAppException();
        }

        if (businessId == Guid.Empty)
        {
            throw new ForbiddenException(NonMemberForbiddenMessage);
        }

        var membership = await _membershipReader.GetActiveMembershipAsync(
            _currentUser.UserId.Value,
            businessId,
            cancellationToken);

        if (membership is null)
        {
            throw new ForbiddenException(NonMemberForbiddenMessage);
        }

        if (!BusinessPermissionMatrix.HasPermission(membership.Role, permission))
        {
            throw new ForbiddenException(InsufficientRoleForbiddenMessage);
        }

        return membership;
    }

    public Task<ActiveBusinessMembership> RequireActiveMembershipAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
        => AuthorizeAsync(businessId, BusinessPermissions.BusinessAccess, cancellationToken);

    public void EnsureResourceBelongsToBusiness(
        Guid expectedBusinessId,
        Guid? resourceBusinessId,
        string resourceName = "resource")
    {
        if (resourceBusinessId is null || resourceBusinessId.Value != expectedBusinessId)
        {
            var safeResourceName = string.IsNullOrWhiteSpace(resourceName)
                ? "resource"
                : resourceName.Trim();

            throw new NotFoundException($"The requested {safeResourceName} was not found.");
        }
    }
}
