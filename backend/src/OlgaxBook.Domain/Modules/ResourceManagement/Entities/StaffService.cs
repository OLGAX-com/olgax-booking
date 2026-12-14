using OlgaxBook.Domain.Modules.Platform.Entities;

namespace OlgaxBook.Domain.Modules.ResourceManagement.Entities;

public class StaffService
{
    public Guid BusinessId { get; set; }
    public Guid StaffMemberId { get; set; }
    public Guid ServiceId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public Business Business { get; set; } = null!;
    public StaffMember StaffMember { get; set; } = null!;
    public Service Service { get; set; } = null!;
}

