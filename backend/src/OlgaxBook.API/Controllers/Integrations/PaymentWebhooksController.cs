using System.Text;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

using OlgaxBook.API.Configuration;
using OlgaxBook.Application.Modules.Integrations.Checkout;

namespace OlgaxBook.API.Controllers.Integrations;

/// <summary>
/// Inbound payment provider webhook receiver (<c>T-M4P01-1</c> / <c>M4-F08</c>).
/// Verifies HMAC-SHA256 signatures over the raw UTF-8 payload, persists <c>webhook_events</c>,
/// and idempotently settles or fails <c>payments</c> rows without duplicate records.
/// </summary>
[ApiController]
[Route("api/v1/webhooks/payments")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitingSettings.PublicPolicyName)]
public sealed class PaymentWebhooksController : ControllerBase
{
    public const string PrimarySignatureHeader = "X-Olgax-Signature";
    public const string AlternateSignatureHeader = "X-Webhook-Signature";

    private readonly IOnlineCheckoutService _checkoutService;

    public PaymentWebhooksController(IOnlineCheckoutService checkoutService)
    {
        _checkoutService = checkoutService;
    }

    [HttpPost("{provider}")]
    [ProducesResponseType(typeof(WebhookProcessResultResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<WebhookProcessResultResponse>> HandleWebhook(
        string provider,
        CancellationToken cancellationToken)
    {
        string rawPayload;
        using (var reader = new StreamReader(
                   Request.Body,
                   Encoding.UTF8,
                   detectEncodingFromByteOrderMarks: false,
                   leaveOpen: true))
        {
            rawPayload = await reader.ReadToEndAsync(cancellationToken);
        }

        var signatureHeader =
            Request.Headers[PrimarySignatureHeader].FirstOrDefault()
            ?? Request.Headers[AlternateSignatureHeader].FirstOrDefault();

        var result = await _checkoutService.ProcessWebhookAsync(
            provider,
            rawPayload,
            signatureHeader,
            cancellationToken);

        return Ok(result);
    }
}
