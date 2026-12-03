using OlgaxBook.Domain.Common;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;

namespace OlgaxBook.Domain.Modules.Booking.Entities;

public class AppointmentService : BaseEntity
{
    public Guid BusinessId { get; set; }
    public Guid AppointmentId { get; set; }
    public Guid ServiceId { get; set; }
    public Guid StaffMemberId { get; set; }
    public int SequenceOrder { get; set; }
    public string ServiceNameSnapshot { get; set; } = string.Empty;
    public int DurationMinutesSnapshot { get; set; }
    public decimal UnitPriceSnapshot { get; set; }
    public DateTimeOffset StartAt { get; set; }
    public DateTimeOffset EndAt { get; set; }

    public Business Business { get; set; } = null!;
    public Appointment Appointment { get; set; } = null!;
    public Service Service { get; set; } = null!;
    public StaffMember StaffMember { get; set; } = null!;
}

