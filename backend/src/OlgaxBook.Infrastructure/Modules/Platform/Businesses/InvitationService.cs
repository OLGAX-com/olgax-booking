using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

using OlgaxBook.Application.BusinessManagement.OperatingHours.Abstractions;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Events;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;
using OlgaxBook.Infrastructure.Persistence;
using OlgaxBook.Infrastructure.Persistence.Identity;

namespace OlgaxBook.Infrastructure.Modules.Platform.Businesses;

public sealed class InvitationService(
    OlgaxBookDbContext db, IBusinessAuthorizationService authorization, ICurrentUser current,
    UserManager<ApplicationUser> users, IRegisterUserHandler registration, IEventPublisher events,
    IBusinessAuditLogWriter audit, IConfiguration configuration) : IInvitationService
{
    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private Task LockAsync(Guid businessId, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT id FROM businesses WHERE id = {businessId} FOR UPDATE", ct);

    private async Task<StaffMember?> StaffAsync(Guid businessId, Guid? id, CancellationToken ct)
    {
        if (id is null) return null;
        var staff = await db.StaffMembers.FromSqlInterpolated(
            $"SELECT * FROM staff_members WHERE business_id = {businessId} AND id = {id.Value} FOR UPDATE")
            .SingleOrDefaultAsync(ct);
        if (staff is null || !staff.IsActive)
            throw AppValidationException.ForField("staffMemberId", "Choose an active staff profile in this workspace.");
        if (staff.UserId != null)
            throw new ConflictException("This staff profile is already linked.", "STAFF_LINKED");
        return staff;
    }

    private async Task<BusinessMembership?> CheckMembershipAsync(
        Guid businessId, Guid userId, BusinessRole inviter, bool linkStaff, CancellationToken ct)
    {
        var member = await db.BusinessMemberships.SingleOrDefaultAsync(
            m => m.BusinessId == businessId && m.UserId == userId, ct);
        if (member?.Status == BusinessMembershipStatus.Active)
            throw new ConflictException("This account is already a member.", "ALREADY_MEMBER");
        if (member?.Role == BusinessRole.Owner && inviter != BusinessRole.Owner)
            throw new ForbiddenException("Only owners can manage another owner.");
        if (linkStaff && await db.StaffMembers.AnyAsync(s => s.BusinessId == businessId && s.UserId == userId, ct))
            throw new ConflictException("This account already has a staff profile.", "STAFF_LINKED");
        return member;
    }

    public async Task<InvitationResponse> InviteAsync(Guid businessId, InviteMemberRequest request, CancellationToken ct)
    {
        await authorization.AuthorizeAsync(businessId, BusinessPermissions.MembersManage, ct);
        var email = request.Email.Trim().ToLowerInvariant();
        if (!MailAddress.TryCreate(email, out var parsed) || parsed.Address != email ||
            !parsed.Host.Contains('.') || email.Any(char.IsWhiteSpace))
            throw AppValidationException.ForField("email", "Enter a valid email address.");
        var role = request.Role ?? throw AppValidationException.ForField("role", "Choose a role.");
        var key = users.NormalizeEmail(email)!;
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockAsync(businessId, ct);
        var actor = await authorization.AuthorizeAsync(businessId,
            role == BusinessRole.Owner ? BusinessPermissions.OwnersManage : BusinessPermissions.MembersManage, ct);
        await StaffAsync(businessId, request.StaffMemberId, ct);
        var account = await users.FindByEmailAsync(email);
        if (account != null)
            await CheckMembershipAsync(businessId, account.Id, actor.Role, request.StaffMemberId.HasValue, ct);

        var now = DateTimeOffset.UtcNow;
        var pending = db.BusinessInvitations.Where(i => i.BusinessId == businessId &&
            i.Status == BusinessInvitationStatus.Pending &&
            (i.NormalizedEmail == key || (request.StaffMemberId != null && i.StaffMemberId == request.StaffMemberId)));
        if (await pending.AnyAsync(i => i.ExpiresAt > now, ct))
            throw new ConflictException("An invitation is already pending for this email or staff profile.", "INVITE_PENDING");
        await pending.ExecuteUpdateAsync(update => update
            .SetProperty(i => i.Status, BusinessInvitationStatus.Expired).SetProperty(i => i.UpdatedAt, now), ct);
        var invite = new BusinessInvitation
        {
            Id = Guid.NewGuid(), BusinessId = businessId, Email = email, NormalizedEmail = key,
            Role = role, StaffMemberId = request.StaffMemberId, InvitedByUserId = actor.UserId,
            TokenHash = Hash(token), ExpiresAt = now.AddDays(7), CreatedAt = now, UpdatedAt = now
        };
        db.BusinessInvitations.Add(invite);
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync(businessId, actor.UserId, "Created", "BusinessInvitation", invite.Id,
            new { role = role.ToString(), invite.StaffMemberId }, now, ct);
        await tx.CommitAsync(ct);

        // A fragment keeps the secret out of web server request URLs.
        var origin = configuration["App:FrontendBaseUrl"] ?? configuration["Frontend:BaseUrl"] ?? "http://localhost:5173";
        var url = $"{origin.TrimEnd('/')}/invitations/accept#token={token}";
        await events.PublishAsync(new BusinessInvitationCreatedEvent(businessId, invite.Id, email, now, url), ct);
        return new InvitationResponse(invite.Id, invite.ExpiresAt);
    }

    public async Task<InvitationPreview> PreviewAsync(PreviewInvitationRequest request, CancellationToken ct)
    {
        var hash = Hash(request.Token);
        var info = await db.BusinessInvitations.AsNoTracking()
            .Where(i => i.TokenHash == hash && i.Business.IsActive && i.Status == BusinessInvitationStatus.Pending)
            .Select(i => new InvitationPreview(i.Business.Name, i.Email, i.Role, i.ExpiresAt))
            .SingleOrDefaultAsync(ct);
        if (info == null || info.ExpiresAtUtc <= DateTimeOffset.UtcNow)
            throw AppValidationException.ForField("token", "This invitation is invalid, expired or already used.");
        return info;
    }

    public async Task<AcceptedInvitation> AcceptAsync(AcceptInvitationRequest request, CancellationToken ct)
    {
        var hash = Hash(request.Token);
        var query = db.BusinessInvitations.Where(i => i.TokenHash == hash && i.Business.IsActive);
        var businessId = await query.Select(i => (Guid?)i.BusinessId).SingleOrDefaultAsync(ct)
            ?? throw AppValidationException.ForField("token", "Invalid invitation link.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockAsync(businessId, ct);
        var invite = await query.SingleOrDefaultAsync(ct);
        if (invite == null || invite.Status != BusinessInvitationStatus.Pending || invite.ExpiresAt <= DateTimeOffset.UtcNow)
            throw AppValidationException.ForField("token", "This invitation has expired or has already been used.");

        var sender = await db.BusinessMemberships.SingleOrDefaultAsync(m => m.BusinessId == businessId &&
            m.UserId == invite.InvitedByUserId && m.Status == BusinessMembershipStatus.Active, ct);
        if (sender == null || !BusinessPermissionMatrix.HasPermission(sender.Role,
            invite.Role == BusinessRole.Owner ? BusinessPermissions.OwnersManage : BusinessPermissions.MembersManage))
            throw new ForbiddenException("Ask a workspace owner for a new invitation.");

        var staff = await StaffAsync(businessId, invite.StaffMemberId, ct);
        Guid userId;
        if (current.IsAuthenticated && current.UserId is Guid id)
        {
            var user = await users.FindByIdAsync(id.ToString());
            if (user == null || !user.IsActive || user.NormalizedEmail != invite.NormalizedEmail)
                throw new ForbiddenException("Sign in with the email address that received this invitation.");
            userId = id;
        }
        else
        {
            if (string.IsNullOrWhiteSpace(request.FullName) || string.IsNullOrEmpty(request.Password))
                throw new UnauthorizedAppException("Sign in or create an account to accept this invitation.");
            var created = await registration.HandleAsync(
                new RegisterUserRequest(request.FullName, invite.Email, request.Password), ct);
            userId = created.Id;
        }

        var member = await CheckMembershipAsync(businessId, userId, sender.Role, staff != null, ct);
        var now = DateTimeOffset.UtcNow;
        if (member == null)
        {
            member = new BusinessMembership
            {
                Id = Guid.NewGuid(), BusinessId = businessId, UserId = userId, CreatedAt = now, JoinedAt = now
            };
            db.BusinessMemberships.Add(member);
        }
        member.Role = invite.Role;
        member.Status = BusinessMembershipStatus.Active;
        member.RevokedAt = null;
        member.UpdatedAt = now;
        if (staff != null)
        {
            staff.UserId = userId;
            staff.UpdatedAt = now;
        }
        invite.Status = BusinessInvitationStatus.Accepted;
        invite.AcceptedAt = now;
        invite.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
        await audit.WriteAsync(businessId, userId, "Accepted", "BusinessInvitation", invite.Id,
            new { membershipId = member.Id, role = member.Role.ToString(), invite.StaffMemberId }, now, ct);
        await tx.CommitAsync(ct);
        return new AcceptedInvitation(businessId, member.Id, invite.Email);
    }
}
