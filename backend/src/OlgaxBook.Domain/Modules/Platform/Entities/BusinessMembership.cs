using OlgaxBook.Domain.Common;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.Domain.Modules.Platform.Entities;

public class BusinessMembership : AuditableEntity
{
    public Guid BusinessId { get; set; }
    public Guid UserId { get; set; }
    public BusinessRole Role { get; set; }
    public BusinessMembershipStatus Status { get; set; } = BusinessMembershipStatus.Active;
    public DateTimeOffset JoinedAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }

    public Business Business { get; set; } = null!;
}

