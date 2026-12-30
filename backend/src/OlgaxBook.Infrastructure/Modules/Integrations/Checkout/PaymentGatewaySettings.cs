namespace OlgaxBook.Infrastructure.Modules.Integrations.Checkout;

/// <summary>
/// Configuration settings for the online payment gateway adapter (<c>T-M4P01-1</c>).
/// </summary>
public sealed class PaymentGatewaySettings
{
    public const string SectionName = "PaymentGateway";

    public string Provider { get; set; } = "olgax_pay";

    public string DisplayName { get; set; } = "Olgax Pay Gateway (LKR)";

    public string WebhookSecret { get; set; } = "olgax-pay-dev-webhook-hmac-secret-min-32-bytes";

    public string FrontendBaseUrl { get; set; } = "http://localhost:5173";

    public int DepositRatePercent { get; set; } = 30;

    public int SessionExpiryMinutes { get; set; } = 30;

    public bool SandboxMode { get; set; } = true;
}
