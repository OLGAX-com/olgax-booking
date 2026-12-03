using OlgaxBook.Domain.Common;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Domain.Modules.Platform.Entities;

namespace OlgaxBook.Domain.Modules.Integrations.Entities;

public class Refund : AuditableEntity
{
    public Guid BusinessId { get; set; }
    public Guid PaymentId { get; set; }
    public decimal Amount { get; set; }
    public string? Reason { get; set; }
    public RefundStatus Status { get; set; }

    public Business Business { get; set; } = null!;
    public Payment Payment { get; set; } = null!;
}

