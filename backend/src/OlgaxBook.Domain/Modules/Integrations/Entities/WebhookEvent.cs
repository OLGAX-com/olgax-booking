using OlgaxBook.Domain.Common;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Domain.Modules.Platform.Entities;

namespace OlgaxBook.Domain.Modules.Integrations.Entities;

public class WebhookEvent : BaseEntity
{
    public Guid? BusinessId { get; set; }
    public Guid? PaymentId { get; set; }
    public string Provider { get; set; } = string.Empty;
    public string ProviderEventId { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string Payload { get; set; } = "{}";
    public WebhookProcessingStatus ProcessingStatus { get; set; }
    public string? FailureReason { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }

    public Business? Business { get; set; }
    public Payment? Payment { get; set; }
}
