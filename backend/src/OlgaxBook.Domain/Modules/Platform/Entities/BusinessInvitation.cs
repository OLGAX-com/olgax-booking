using OlgaxBook.Domain.Common;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;

namespace OlgaxBook.Domain.Modules.Platform.Entities;

public class BusinessInvitation : AuditableEntity
{
    public Guid BusinessId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string NormalizedEmail { get; set; } = string.Empty;
    public BusinessRole Role { get; set; }
    public Guid? StaffMemberId { get; set; }
    public Guid InvitedByUserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public BusinessInvitationStatus Status { get; set; } = BusinessInvitationStatus.Pending;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? AcceptedAt { get; set; }

    public Business Business { get; set; } = null!;
    public StaffMember? StaffMember { get; set; }
}

