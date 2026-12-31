using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.Options;

using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Modules.Integrations.Checkout;

namespace OlgaxBook.Infrastructure.Modules.Integrations.Checkout;

/// <summary>
/// HMAC-SHA256 verified online payment gateway adapter supporting Sri Lankan <c>LKR</c>
/// deposit, balance, and full pre-payment checkout sessions (<c>T-M4P01-1</c>).
/// </summary>
public sealed class OlgaxPayGatewayAdapter : IPaymentGatewayAdapter
{
    private static readonly JsonSerializerOptions WebhookJsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly PaymentGatewaySettings _settings;

    public OlgaxPayGatewayAdapter(IOptions<PaymentGatewaySettings> options)
    {
        _settings = options.Value;
    }

    public string ProviderKey => NormalizeProviderKey(_settings.Provider);

    public string ProviderDisplayName =>
        string.IsNullOrWhiteSpace(_settings.DisplayName)
            ? "Olgax Pay Gateway (LKR)"
            : _settings.DisplayName.Trim();

    public bool IsSandboxMode => _settings.SandboxMode;

    public int DepositRatePercent => Math.Clamp(_settings.DepositRatePercent, 1, 99);

    public bool CanHandleProvider(string provider)
    {
        if (string.IsNullOrWhiteSpace(provider))
        {
            return false;
        }

        return string.Equals(
            NormalizeProviderKey(provider),
            ProviderKey,
            StringComparison.Ordinal);
    }

    public GatewaySessionCreated CreateCheckoutSession(GatewaySessionCreateRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var provider = ProviderKey;
        var providerSessionId = $"cs_{request.SessionId:N}";
        var expiryMinutes = Math.Clamp(_settings.SessionExpiryMinutes, 5, 1440);
        var expiresAtUtc = request.NowUtc.ToUniversalTime().AddMinutes(expiryMinutes);

        var clientToken = CreateClientSessionToken(request.SessionId, providerSessionId);
        var sessionTokenHash = ComputeSha256Hex(clientToken);

        var baseUrl = string.IsNullOrWhiteSpace(_settings.FrontendBaseUrl)
            ? "http://localhost:5173"
            : _settings.FrontendBaseUrl.Trim().TrimEnd('/');

        var checkoutUrl =
            $"{baseUrl}/book/{request.BusinessId}/appointments/{request.AppointmentId}/checkout?sessionId={request.SessionId}";

        return new GatewaySessionCreated(
            Provider: provider,
            ProviderDisplayName: ProviderDisplayName,
            ProviderSessionId: providerSessionId,
            CheckoutUrl: checkoutUrl,
            ClientToken: clientToken,
            SessionTokenHash: sessionTokenHash,
            ExpiresAtUtc: expiresAtUtc);
    }

    public string CreateClientSessionToken(Guid sessionId, string providerSessionId)
    {
        // Domain-separated HMAC key so client capability tokens can never forge webhook signatures.
        var clientSecretBytes = Encoding.UTF8.GetBytes($"client-session-capability:{GetWebhookSecret()}");
        var messageBytes = Encoding.UTF8.GetBytes($"{ProviderKey}:{sessionId:N}:{providerSessionId}");
        var mac = HMACSHA256.HashData(clientSecretBytes, messageBytes);
        return Convert.ToHexStringLower(mac);
    }

    public bool VerifyClientSessionToken(string? clientToken, string expectedTokenHash)
    {
        if (string.IsNullOrWhiteSpace(clientToken) || string.IsNullOrWhiteSpace(expectedTokenHash))
        {
            return false;
        }

        var actualHash = ComputeSha256Hex(clientToken.Trim());
        var actualBytes = Encoding.UTF8.GetBytes(actualHash);
        var expectedBytes = Encoding.UTF8.GetBytes(expectedTokenHash.Trim().ToLowerInvariant());

        return CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes);
    }

    public VerifiedGatewayWebhookEvent VerifyAndParseWebhook(
        string provider,
        string rawPayload,
        string? signatureHeader)
    {
        if (!CanHandleProvider(provider))
        {
            throw new NotFoundException(
                "Payment webhook provider was not found.",
                OnlineCheckoutService.WebhookProviderNotFoundCode);
        }

        if (string.IsNullOrWhiteSpace(rawPayload))
        {
            throw new UnauthorizedAppException(
                "Webhook payload body is required for signature verification.",
                OnlineCheckoutService.InvalidWebhookSignatureCode);
        }

        var extractedSignature = ExtractHexSignature(signatureHeader);
        if (string.IsNullOrEmpty(extractedSignature))
        {
            throw new UnauthorizedAppException(
                "Missing or malformed payment webhook signature header.",
                OnlineCheckoutService.InvalidWebhookSignatureCode);
        }

        var expectedHex = ComputeWebhookHmacHex(rawPayload);
        var actualBytes = Encoding.UTF8.GetBytes(extractedSignature.ToLowerInvariant());
        var expectedBytes = Encoding.UTF8.GetBytes(expectedHex);

        if (!CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes))
        {
            throw new UnauthorizedAppException(
                "Payment webhook HMAC signature verification failed.",
                OnlineCheckoutService.InvalidWebhookSignatureCode);
        }

        WebhookWireEnvelope? envelope;
        try
        {
            envelope = JsonSerializer.Deserialize<WebhookWireEnvelope>(rawPayload, WebhookJsonOptions);
        }
        catch (JsonException ex)
        {
            throw AppValidationException.ForField(
                "payload",
                $"Invalid payment webhook JSON payload: {ex.Message}");
        }

        if (envelope is null ||
            string.IsNullOrWhiteSpace(envelope.EventId) ||
            string.IsNullOrWhiteSpace(envelope.EventType) ||
            string.IsNullOrWhiteSpace(envelope.ProviderSessionId) ||
            envelope.BusinessId == Guid.Empty ||
            envelope.AppointmentId == Guid.Empty ||
            envelope.Amount <= 0m ||
            string.IsNullOrWhiteSpace(envelope.Currency))
        {
            throw AppValidationException.ForField(
                "payload",
                "Webhook payload is missing required fields (eventId, eventType, providerSessionId, businessId, appointmentId, amount, currency).");
        }

        var normalizedEventType = envelope.EventType.Trim().ToLowerInvariant();
        var outcome = normalizedEventType switch
        {
            "checkout.session.succeeded" or "payment.succeeded" => GatewayWebhookOutcome.Succeeded,
            "checkout.session.failed" or "payment.failed" => GatewayWebhookOutcome.Failed,
            "checkout.session.expired" or "payment.cancelled" => GatewayWebhookOutcome.Expired,
            _ => throw AppValidationException.ForField(
                "eventType",
                $"Unsupported payment webhook eventType '{envelope.EventType}'.")
        };

        var occurredAtUtc = (envelope.OccurredAtUtc ?? DateTimeOffset.UtcNow).ToUniversalTime();

        return new VerifiedGatewayWebhookEvent(
            Provider: ProviderKey,
            ProviderEventId: envelope.EventId.Trim(),
            EventType: normalizedEventType,
            Outcome: outcome,
            ProviderSessionId: envelope.ProviderSessionId.Trim(),
            BusinessId: envelope.BusinessId,
            AppointmentId: envelope.AppointmentId,
            Amount: envelope.Amount,
            Currency: envelope.Currency.Trim().ToUpperInvariant(),
            OccurredAtUtc: occurredAtUtc);
    }

    public SignedGatewayWebhookPayload CreateSignedWebhookPayload(
        string providerEventId,
        GatewayWebhookOutcome outcome,
        string providerSessionId,
        Guid businessId,
        Guid appointmentId,
        decimal amount,
        string currency,
        DateTimeOffset occurredAtUtc)
    {
        var eventType = outcome switch
        {
            GatewayWebhookOutcome.Succeeded => "checkout.session.succeeded",
            GatewayWebhookOutcome.Failed => "checkout.session.failed",
            GatewayWebhookOutcome.Expired => "checkout.session.expired",
            _ => "checkout.session.failed"
        };

        var envelope = new WebhookWireEnvelope(
            EventId: providerEventId.Trim(),
            EventType: eventType,
            ProviderSessionId: providerSessionId.Trim(),
            BusinessId: businessId,
            AppointmentId: appointmentId,
            Amount: amount,
            Currency: currency.Trim().ToUpperInvariant(),
            OccurredAtUtc: occurredAtUtc.ToUniversalTime());

        var rawPayload = JsonSerializer.Serialize(envelope, WebhookJsonOptions);
        var hmacHex = ComputeWebhookHmacHex(rawPayload);

        return new SignedGatewayWebhookPayload(
            Provider: ProviderKey,
            RawPayload: rawPayload,
            SignatureHeader: $"sha256={hmacHex}");
    }

    public string ComputeWebhookSignatureHeader(string rawPayload)
        => $"sha256={ComputeWebhookHmacHex(rawPayload)}";

    private string ComputeWebhookHmacHex(string rawPayload)
    {
        var secretBytes = Encoding.UTF8.GetBytes(GetWebhookSecret());
        var payloadBytes = Encoding.UTF8.GetBytes(rawPayload);
        var mac = HMACSHA256.HashData(secretBytes, payloadBytes);
        return Convert.ToHexStringLower(mac);
    }

    private string GetWebhookSecret()
    {
        return string.IsNullOrWhiteSpace(_settings.WebhookSecret)
            ? "olgax-pay-dev-webhook-hmac-secret-min-32-bytes"
            : _settings.WebhookSecret.Trim();
    }

    private static string ComputeSha256Hex(string input)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexStringLower(hash);
    }

    private static string? ExtractHexSignature(string? signatureHeader)
    {
        if (string.IsNullOrWhiteSpace(signatureHeader))
        {
            return null;
        }

        var trimmed = signatureHeader.Trim();
        if (trimmed.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase))
        {
            trimmed = trimmed["sha256=".Length..].Trim();
        }

        return trimmed.Length == 64 ? trimmed : null;
    }

    private static string NormalizeProviderKey(string? provider)
    {
        return string.IsNullOrWhiteSpace(provider)
            ? "olgax_pay"
            : provider.Trim().ToLowerInvariant().Replace('-', '_');
    }

    private sealed record WebhookWireEnvelope(
        string EventId,
        string EventType,
        string ProviderSessionId,
        Guid BusinessId,
        Guid AppointmentId,
        decimal Amount,
        string Currency,
        DateTimeOffset? OccurredAtUtc);
}
