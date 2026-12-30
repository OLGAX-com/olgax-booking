using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.Application.Modules.Platform.Businesses;

public sealed record BusinessMemberResponse(
    Guid MembershipId, Guid UserId, string FullName, string Email,
    BusinessRole Role, BusinessMembershipStatus Status,
    DateTimeOffset JoinedAtUtc, DateTimeOffset? RevokedAtUtc);

public sealed record UpdateMemberRequest(BusinessRole? Role = null, BusinessMembershipStatus? Status = null);

public interface IBusinessMembers
{
    Task<PagedResponse<BusinessMemberResponse>> ListAsync(Guid businessId, PaginationQuery query, CancellationToken ct);
    Task<BusinessMemberResponse> UpdateAsync(Guid businessId, Guid membershipId, UpdateMemberRequest request, CancellationToken ct);
}

public static class MembershipPolicy
{
    public static void ValidateChange(BusinessRole actor, BusinessMembership member,
        UpdateMemberRequest request, bool hasOtherOwner)
    {
        var affectsOwner = member.Role == BusinessRole.Owner || request.Role == BusinessRole.Owner;
        if (affectsOwner && !BusinessPermissionMatrix.HasPermission(actor, BusinessPermissions.OwnersManage))
        {
            throw new ForbiddenException("Only an owner can grant ownership or manage another owner.");
        }

        if (request.Role is null && request.Status is null)
        {
            throw AppValidationException.ForField("request", "Provide a role or membership status.");
        }

        if (member.Role == BusinessRole.Owner && member.Status == BusinessMembershipStatus.Active &&
            ((request.Role ?? member.Role) != BusinessRole.Owner ||
             (request.Status ?? member.Status) != BusinessMembershipStatus.Active) && !hasOtherOwner)
        {
            throw new ConflictException("Promote another active owner first.", "LAST_ACTIVE_OWNER");
        }
    }
}
