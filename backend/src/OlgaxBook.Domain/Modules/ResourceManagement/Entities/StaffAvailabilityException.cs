using OlgaxBook.Domain.Common;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.ResourceManagement.Enums;

namespace OlgaxBook.Domain.Modules.ResourceManagement.Entities;

public class StaffAvailabilityException : AuditableEntity
{
    public Guid BusinessId { get; set; }
    public Guid StaffMemberId { get; set; }
    public DateTimeOffset StartAt { get; set; }
    public DateTimeOffset EndAt { get; set; }
    public StaffAvailabilityExceptionType ExceptionType { get; set; }
    public string? Reason { get; set; }

    public Business Business { get; set; } = null!;
    public StaffMember StaffMember { get; set; } = null!;
}

