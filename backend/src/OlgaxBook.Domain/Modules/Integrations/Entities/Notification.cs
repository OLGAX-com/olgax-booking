using OlgaxBook.Domain.Common;
using OlgaxBook.Domain.Modules.Booking.Entities;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;

namespace OlgaxBook.Domain.Modules.Integrations.Entities;

public class Notification : BaseEntity
{
    public Guid BusinessId { get; set; }
    public Guid? AppointmentId { get; set; }
    public Guid? UserId { get; set; }
    public Guid? BusinessCustomerId { get; set; }
    public NotificationChannel Channel { get; set; } = NotificationChannel.Email;
    public NotificationType NotificationType { get; set; }
    public NotificationStatus Status { get; set; }
    public string Recipient { get; set; } = string.Empty;
    public DateTimeOffset? ScheduledAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public Business Business { get; set; } = null!;
    public Appointment? Appointment { get; set; }
    public BusinessCustomer? BusinessCustomer { get; set; }
}

