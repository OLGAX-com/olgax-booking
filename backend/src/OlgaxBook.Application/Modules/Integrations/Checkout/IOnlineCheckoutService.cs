namespace OlgaxBook.Application.Modules.Integrations.Checkout;

/// <summary>
/// Application service orchestrating customer deposit/full LKR checkout calculations,
/// verified gateway checkout session creation, and idempotent HMAC-verified webhook reconciliation
/// (<c>T-M4P01-1</c> / <c>M4-F07</c> / <c>M4-F08</c>).
/// </summary>
public interface IOnlineCheckoutService
{
    Task<PublicCheckoutOverviewResponse> GetCheckoutOverviewAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default);

    Task<CheckoutSessionDto> CreateCheckoutSessionAsync(
        Guid businessId,
        Guid appointmentId,
        CreateCheckoutSessionRequest request,
        string? headerIdempotencyKey = null,
        CancellationToken cancellationToken = default);

    Task<CheckoutSessionDto> GetCheckoutSessionAsync(
        Guid businessId,
        Guid appointmentId,
        Guid sessionId,
        CancellationToken cancellationToken = default);

    Task<WebhookProcessResultResponse> ProcessWebhookAsync(
        string provider,
        string rawPayload,
        string? signatureHeader,
        CancellationToken cancellationToken = default);

    Task<CheckoutSessionDto> CompleteSandboxSessionAsync(
        Guid businessId,
        Guid appointmentId,
        Guid sessionId,
        CompleteSandboxCheckoutRequest request,
        CancellationToken cancellationToken = default);
}
