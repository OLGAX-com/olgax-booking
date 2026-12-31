using System.ComponentModel.DataAnnotations;

using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.Application.Modules.Platform.Businesses;

public sealed record InviteMemberRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required] BusinessRole? Role,
    Guid? StaffMemberId = null);

public sealed record AcceptInvitationRequest(
    [Required, MaxLength(128)] string Token,
    string? FullName = null,
    string? Password = null);

public sealed record InvitationResponse(Guid Id, DateTimeOffset ExpiresAtUtc);
public sealed record PreviewInvitationRequest([Required, MaxLength(128)] string Token);
public sealed record InvitationPreview(string BusinessName, string Email, BusinessRole Role, DateTimeOffset ExpiresAtUtc);
public sealed record AcceptedInvitation(Guid BusinessId, Guid MembershipId, string Email);

public interface IInvitationService
{
    Task<InvitationPreview> PreviewAsync(PreviewInvitationRequest request, CancellationToken ct);
    Task<InvitationResponse> InviteAsync(Guid businessId, InviteMemberRequest request, CancellationToken ct);
    Task<AcceptedInvitation> AcceptAsync(AcceptInvitationRequest request, CancellationToken ct);
}
