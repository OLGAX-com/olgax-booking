using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.BusinessManagement.OperatingHours.Abstractions;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.Modules.Platform.Businesses;

public sealed class BusinessMembers(
    OlgaxBookDbContext db,
    IBusinessAuthorizationService authorization,
    IBusinessAuditLogWriter audit) : IBusinessMembers
{
    private IQueryable<BusinessMemberResponse> Members(Guid businessId) =>
        from member in db.BusinessMemberships.AsNoTracking()
        join user in db.Users on member.UserId equals user.Id
        where member.BusinessId == businessId
        orderby user.FullName, member.Id
        select new BusinessMemberResponse(member.Id, user.Id, user.FullName, user.Email!,
            member.Role, member.Status, member.JoinedAt, member.RevokedAt);

    public async Task<PagedResponse<BusinessMemberResponse>> ListAsync(
        Guid businessId, PaginationQuery query, CancellationToken ct)
    {
        await authorization.AuthorizeAsync(businessId, BusinessPermissions.MembersManage, ct);
        query.Validate();
        var rows = Members(businessId);
        var count = await rows.CountAsync(ct);
        var page = await rows.Skip(query.Skip).Take(query.Take).ToListAsync(ct);
        return PagedResponse<BusinessMemberResponse>.Create(page, query, count);
    }

    public async Task<BusinessMemberResponse> UpdateAsync(
        Guid businessId, Guid membershipId, UpdateMemberRequest request, CancellationToken ct)
    {
        await authorization.AuthorizeAsync(businessId, BusinessPermissions.MembersManage, ct);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Serialize changes per workspace. Recheck permissions after waiting for another writer.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT id FROM businesses WHERE id = {businessId} FOR UPDATE", ct);
        var actor = await authorization.AuthorizeAsync(businessId, BusinessPermissions.MembersManage, ct);
        var member = await db.BusinessMemberships.SingleOrDefaultAsync(
            m => m.BusinessId == businessId && m.Id == membershipId, ct)
            ?? throw new NotFoundException("Membership not found.", "MEMBERSHIP_NOT_FOUND");

        var hasOtherOwner = member.Role == BusinessRole.Owner && await db.BusinessMemberships.AnyAsync(
            m => m.BusinessId == businessId && m.Id != membershipId &&
                m.Role == BusinessRole.Owner && m.Status == BusinessMembershipStatus.Active, ct);
        MembershipPolicy.ValidateChange(actor.Role, member, request, hasOtherOwner);

        var previousRole = member.Role;
        var previousStatus = member.Status;
        member.Role = request.Role ?? previousRole;
        member.Status = request.Status ?? previousStatus;
        if (member.Role != previousRole || member.Status != previousStatus)
        {
            var now = DateTimeOffset.UtcNow;
            member.UpdatedAt = now;
            member.RevokedAt = member.Status == BusinessMembershipStatus.Revoked ? member.RevokedAt ?? now : null;
            await db.SaveChangesAsync(ct);
            await audit.WriteAsync(businessId, actor.UserId,
                member.Status == BusinessMembershipStatus.Revoked && previousStatus != member.Status ? "Revoked" : "Updated",
                "BusinessMembership", membershipId, new
                {
                    previousRole = previousRole.ToString(),
                    role = member.Role.ToString(),
                    previousStatus = previousStatus.ToString(),
                    status = member.Status.ToString()
                }, now, ct);
        }

        var user = await db.Users.AsNoTracking().Where(u => u.Id == member.UserId)
            .Select(u => new { u.FullName, u.Email }).SingleAsync(ct);
        await transaction.CommitAsync(ct);
        return new BusinessMemberResponse(member.Id, member.UserId, user.FullName, user.Email!,
            member.Role, member.Status, member.JoinedAt, member.RevokedAt);
    }
}
