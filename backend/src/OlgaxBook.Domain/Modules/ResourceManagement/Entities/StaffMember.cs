using OlgaxBook.Domain.Common;
using OlgaxBook.Domain.Modules.Platform.Entities;

namespace OlgaxBook.Domain.Modules.ResourceManagement.Entities;

public class StaffMember : AuditableEntity
{
    public Guid BusinessId { get; set; }
    public Guid? UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? JobTitle { get; set; }
    public bool IsActive { get; set; } = true;

    public Business Business { get; set; } = null!;
    public ICollection<StaffService> StaffServices { get; set; } = new List<StaffService>();
    public ICollection<StaffSchedule> StaffSchedules { get; set; } = new List<StaffSchedule>();
    public ICollection<StaffAvailabilityException> AvailabilityExceptions { get; set; } = new List<StaffAvailabilityException>();
}

