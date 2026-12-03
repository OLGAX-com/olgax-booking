using OlgaxBook.Domain.Common;
using OlgaxBook.Domain.Modules.Platform.Entities;

namespace OlgaxBook.Domain.Modules.BusinessManagement.Entities;

public class BusinessAuditLog : BaseEntity
{
    public Guid BusinessId { get; set; }
    public Guid? ActorUserId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public Guid? EntityId { get; set; }
    public string? Metadata { get; set; }
    public DateTimeOffset OccurredAt { get; set; }

    public Business Business { get; set; } = null!;
}

