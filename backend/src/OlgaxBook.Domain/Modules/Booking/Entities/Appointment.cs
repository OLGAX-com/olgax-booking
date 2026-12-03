using OlgaxBook.Domain.Common;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Integrations.Entities;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;

namespace OlgaxBook.Domain.Modules.Booking.Entities;

public class Appointment : AuditableEntity
{
    public Guid BusinessId { get; set; }
    public Guid BusinessCustomerId { get; set; }
    public DateTimeOffset StartAt { get; set; }
    public DateTimeOffset EndAt { get; set; }
    public AppointmentStatus Status { get; set; } = AppointmentStatus.Pending;
    public BookingSource BookingSource { get; set; }
    public string Currency { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public string? CustomerNotes { get; set; }
    public string? CancellationReason { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }

    public Business Business { get; set; } = null!;
    public BusinessCustomer BusinessCustomer { get; set; } = null!;
    public ICollection<AppointmentService> AppointmentServices { get; set; } = new List<AppointmentService>();
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
}

