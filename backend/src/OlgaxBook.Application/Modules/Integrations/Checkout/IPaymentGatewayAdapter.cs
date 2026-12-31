namespace OlgaxBook.Application.Modules.Integrations.Checkout;

/// <summary>
/// Adapter abstraction for external/hosted online payment gateways (<c>T-M4P01-1</c> / <c>M4-F07</c> / <c>M4-F08</c>).
/// Encapsulates verified checkout session creation, client capability token generation, and HMAC-SHA256
/// inbound webhook signature verification.
/// </summary>
public interface IPaymentGatewayAdapter
{
    string ProviderKey { get; }

    string ProviderDisplayName { get; }

    bool IsSandboxMode { get; }

    int DepositRatePercent { get; }

    bool CanHandleProvider(string provider);

    GatewaySessionCreated CreateCheckoutSession(GatewaySessionCreateRequest request);

    string CreateClientSessionToken(Guid sessionId, string providerSessionId);

    bool VerifyClientSessionToken(string? clientToken, string expectedTokenHash);

    VerifiedGatewayWebhookEvent VerifyAndParseWebhook(
        string provider,
        string rawPayload,
        string? signatureHeader);

    SignedGatewayWebhookPayload CreateSignedWebhookPayload(
        string providerEventId,
        GatewayWebhookOutcome outcome,
        string providerSessionId,
        Guid businessId,
        Guid appointmentId,
        decimal amount,
        string currency,
        DateTimeOffset occurredAtUtc);
}
