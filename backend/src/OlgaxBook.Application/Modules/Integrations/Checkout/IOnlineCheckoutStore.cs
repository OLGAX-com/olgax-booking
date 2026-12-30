using OlgaxBook.Application.Modules.Integrations.Payments;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Integrations.Enums;

namespace OlgaxBook.Application.Modules.Integrations.Checkout;

public sealed record PublicAppointmentCheckoutContext(
    Guid BusinessId,
    string BusinessName,
    string BusinessTimeZoneId,
    Guid AppointmentId,
    AppointmentStatus AppointmentStatus,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    string CustomerFullName,
    decimal TotalAmount,
    string Currency,
    IReadOnlyList<CheckoutServiceItemDto> Services,
    IReadOnlyList<PaymentResponse> Payments,
    IReadOnlyList<PaymentRefundSummaryDto> Refunds,
    StoredCheckoutSessionRecord? LatestSession);

public sealed record LockedCheckoutAppointmentTarget(
    Guid AppointmentId,
    Guid BusinessId,
    string BusinessName,
    AppointmentStatus AppointmentStatus,
    decimal TotalAmount,
    string Currency,
    string CustomerFullName);

public sealed record StoredCheckoutSessionRecord(
    Guid SessionId,
    Guid PaymentId,
    Guid BusinessId,
    Guid AppointmentId,
    string Provider,
    string ProviderSessionId,
    string IdempotencyKey,
    PaymentType PaymentType,
    PaymentTransactionStatus PaymentStatus,
    PaymentCheckoutSessionStatus SessionStatus,
    decimal Amount,
    string Currency,
    string CheckoutUrl,
    string SessionTokenHash,
    DateTimeOffset ExpiresAtUtc,
    DateTimeOffset? CompletedAtUtc,
    DateTimeOffset CreatedAtUtc);

public sealed record CheckoutSessionToPersist(
    Guid SessionId,
    Guid BusinessId,
    Guid AppointmentId,
    string Provider,
    string ProviderSessionId,
    string IdempotencyKey,
    PaymentType PaymentType,
    decimal Amount,
    string Currency,
    string CheckoutUrl,
    string SessionTokenHash,
    DateTimeOffset ExpiresAtUtc,
    string Notes);

public sealed record LockedPaymentForWebhook(
    Guid PaymentId,
    Guid BusinessId,
    Guid AppointmentId,
    decimal Amount,
    string Currency,
    PaymentType PaymentType,
    PaymentTransactionStatus PaymentStatus);

public sealed record WebhookEventToPersist(
    Guid? BusinessId,
    Guid? PaymentId,
    string Provider,
    string ProviderEventId,
    string EventType,
    string RawPayload,
    WebhookProcessingStatus ProcessingStatus,
    string? FailureReason,
    DateTimeOffset ReceivedAtUtc,
    DateTimeOffset? ProcessedAtUtc);

/// <summary>
/// Raised when concurrent webhook deliveries race on <c>uq_webhook_events_provider_event_id</c>.
/// </summary>
public sealed class DuplicateWebhookEventException : Exception
{
    public DuplicateWebhookEventException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// Persistence abstraction for <c>T-M4P01-1</c> online checkout sessions and idempotent webhook processing.
/// </summary>
public interface IOnlineCheckoutStore
{
    Task<PublicAppointmentCheckoutContext?> GetPublicCheckoutContextAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default);

    Task<StoredCheckoutSessionRecord?> GetSessionByIdAsync(
        Guid businessId,
        Guid appointmentId,
        Guid sessionId,
        CancellationToken cancellationToken = default);

    Task<StoredCheckoutSessionRecord?> GetSessionByIdempotencyKeyAsync(
        Guid businessId,
        Guid appointmentId,
        string idempotencyKey,
        CancellationToken cancellationToken = default);

    Task<StoredCheckoutSessionRecord?> GetSessionByProviderReferenceAsync(
        string provider,
        string providerSessionId,
        CancellationToken cancellationToken = default);

    Task<bool> WebhookEventExistsAsync(
        string provider,
        string providerEventId,
        CancellationToken cancellationToken = default);

    Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> action,
        CancellationToken cancellationToken = default);

    Task<LockedCheckoutAppointmentTarget?> LockAppointmentForCheckoutAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default);

    Task<LockedPaymentForWebhook?> LockPaymentForWebhookAsync(
        Guid businessId,
        Guid paymentId,
        CancellationToken cancellationToken = default);

    Task<int> CancelOpenOnlineSessionsAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default);

    Task<ReservedPaymentTotals> GetReservedPaymentTotalsAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default);

    Task<decimal> GetManualPendingReservedAmountAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default);

    Task<StoredCheckoutSessionRecord> CreatePendingCheckoutSessionAsync(
        CheckoutSessionToPersist session,
        CancellationToken cancellationToken = default);

    Task ApplyWebhookOutcomeAsync(
        Guid sessionId,
        Guid paymentId,
        PaymentCheckoutSessionStatus nextSessionStatus,
        PaymentTransactionStatus nextPaymentStatus,
        DateTimeOffset? paidAtUtc,
        DateTimeOffset? completedAtUtc,
        CancellationToken cancellationToken = default);

    Task<Guid> PersistWebhookEventAsync(
        WebhookEventToPersist webhookEvent,
        CancellationToken cancellationToken = default);
}
