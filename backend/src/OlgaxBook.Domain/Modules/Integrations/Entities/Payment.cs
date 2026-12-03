using OlgaxBook.Domain.Common;
using OlgaxBook.Domain.Modules.Booking.Entities;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Domain.Modules.Platform.Entities;

namespace OlgaxBook.Domain.Modules.Integrations.Entities;

public class Payment : AuditableEntity
{
    public Guid BusinessId { get; set; }
    public Guid AppointmentId { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;
    public PaymentType PaymentType { get; set; }
    public PaymentTransactionStatus PaymentStatus { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public string? Notes { get; set; }
    public string? PaymentProvider { get; set; }
    public string? ProviderReference { get; set; }
    public DateTimeOffset? PaidAt { get; set; }

    public Business Business { get; set; } = null!;
    public Appointment Appointment { get; set; } = null!;
    public ICollection<Refund> Refunds { get; set; } = new List<Refund>();
}

