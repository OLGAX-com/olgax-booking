using OlgaxBook.Domain.Common;
using OlgaxBook.Domain.Modules.Booking.Entities;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Domain.Modules.Platform.Entities;

namespace OlgaxBook.Domain.Modules.Integrations.Entities;

public class PaymentCheckoutSession : AuditableEntity
{
    public Guid BusinessId { get; set; }
    public Guid AppointmentId { get; set; }
    public Guid PaymentId { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string ProviderSessionId { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public PaymentType PaymentType { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = string.Empty;
    public PaymentCheckoutSessionStatus Status { get; set; }
    public string CheckoutUrl { get; set; } = string.Empty;
    public string SessionTokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }

    public Business Business { get; set; } = null!;
    public Appointment Appointment { get; set; } = null!;
    public Payment Payment { get; set; } = null!;
}
