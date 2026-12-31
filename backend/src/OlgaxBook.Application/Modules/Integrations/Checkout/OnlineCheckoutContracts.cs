using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Integrations.Enums;

namespace OlgaxBook.Application.Modules.Integrations.Checkout;

public sealed record CheckoutServiceItemDto(
    int SequenceOrder,
    string ServiceName,
    string StaffName,
    int DurationMinutes,
    MoneyResponse UnitPrice);

public sealed record CheckoutPaymentOptionDto(
    PaymentType PaymentType,
    string Label,
    string Description,
    MoneyResponse Amount,
    MoneyResponse RemainingAfterPayment,
    bool IsRecommended);

public sealed record CheckoutSessionDto(
    Guid SessionId,
    Guid PaymentId,
    Guid BusinessId,
    Guid AppointmentId,
    string Provider,
    string ProviderDisplayName,
    string ProviderSessionId,
    PaymentType PaymentType,
    PaymentTransactionStatus PaymentStatus,
    PaymentCheckoutSessionStatus SessionStatus,
    MoneyResponse Amount,
    string CheckoutUrl,
    string? ClientToken,
    DateTimeOffset ExpiresAtUtc,
    DateTimeOffset? CompletedAtUtc,
    DateTimeOffset CreatedAtUtc,
    bool IsIdempotentReplay);

public sealed record PublicCheckoutTransactionDto(
    Guid PaymentId,
    MoneyResponse Amount,
    PaymentType PaymentType,
    PaymentMethod PaymentMethod,
    PaymentTransactionStatus PaymentStatus,
    string? PaymentProvider,
    string? ProviderReference,
    DateTimeOffset? PaidAtUtc,
    DateTimeOffset CreatedAtUtc);

public sealed record PublicCheckoutOverviewResponse(
    Guid BusinessId,
    string BusinessName,
    string BusinessTimeZoneId,
    Guid AppointmentId,
    AppointmentStatus AppointmentStatus,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    string CustomerName,
    IReadOnlyList<CheckoutServiceItemDto> Services,
    bool RequiresDeposit,
    int DepositRatePercent,
    AppointmentPaymentStatus PaymentStatus,
    MoneyResponse TotalAmount,
    MoneyResponse RequiredDepositAmount,
    MoneyResponse PaidAmount,
    MoneyResponse DepositPaidAmount,
    MoneyResponse PendingAmount,
    MoneyResponse RefundedAmount,
    MoneyResponse? RemainingBalance,
    bool IsCheckoutEligible,
    string? IneligibleReason,
    IReadOnlyList<CheckoutPaymentOptionDto> PaymentOptions,
    string GatewayProvider,
    string GatewayDisplayName,
    bool SandboxMode,
    CheckoutSessionDto? ActiveSession,
    IReadOnlyList<PublicCheckoutTransactionDto> RecentTransactions);

public sealed record CreateCheckoutSessionRequest(
    PaymentType? PaymentType,
    string? IdempotencyKey = null,
    string? ReturnUrl = null);

public sealed record CompleteSandboxCheckoutRequest(
    string? Outcome,
    string? ClientToken,
    string? CardLast4 = null);

public sealed record WebhookProcessResultResponse(
    Guid? WebhookEventId,
    string Provider,
    string ProviderEventId,
    string EventType,
    Guid? BusinessId,
    Guid? AppointmentId,
    Guid? PaymentId,
    PaymentTransactionStatus? PaymentStatus,
    bool IsDuplicateReplay);

public enum GatewayWebhookOutcome
{
    Succeeded,
    Failed,
    Expired
}

public sealed record GatewaySessionCreateRequest(
    Guid SessionId,
    Guid BusinessId,
    Guid AppointmentId,
    PaymentType PaymentType,
    decimal Amount,
    string Currency,
    string CustomerName,
    string BusinessName,
    string? ReturnUrl,
    DateTimeOffset NowUtc);

public sealed record GatewaySessionCreated(
    string Provider,
    string ProviderDisplayName,
    string ProviderSessionId,
    string CheckoutUrl,
    string ClientToken,
    string SessionTokenHash,
    DateTimeOffset ExpiresAtUtc);

public sealed record VerifiedGatewayWebhookEvent(
    string Provider,
    string ProviderEventId,
    string EventType,
    GatewayWebhookOutcome Outcome,
    string ProviderSessionId,
    Guid BusinessId,
    Guid AppointmentId,
    decimal Amount,
    string Currency,
    DateTimeOffset OccurredAtUtc);

public sealed record SignedGatewayWebhookPayload(
    string Provider,
    string RawPayload,
    string SignatureHeader);
