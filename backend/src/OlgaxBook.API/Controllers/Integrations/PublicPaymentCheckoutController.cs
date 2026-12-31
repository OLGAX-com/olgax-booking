using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

using OlgaxBook.API.Configuration;
using OlgaxBook.Application.Modules.Integrations.Checkout;

namespace OlgaxBook.API.Controllers.Integrations;

/// <summary>
/// Public customer payment and deposit checkout session endpoints (<c>T-M4P01-1</c> / <c>M4-F07</c>).
/// Client redirects alone never mark payments <c>Succeeded</c>; settlement occurs strictly via
/// verified inbound provider webhooks.
/// </summary>
[ApiController]
[Route("api/v1/public/businesses/{businessId:guid}/appointments/{appointmentId:guid}/payments/checkout")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitingSettings.PublicPolicyName)]
public sealed class PublicPaymentCheckoutController : ControllerBase
{
    private readonly IOnlineCheckoutService _checkoutService;

    public PublicPaymentCheckoutController(IOnlineCheckoutService checkoutService)
    {
        _checkoutService = checkoutService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PublicCheckoutOverviewResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<PublicCheckoutOverviewResponse>> GetOverview(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken)
    {
        var overview = await _checkoutService.GetCheckoutOverviewAsync(
            businessId,
            appointmentId,
            cancellationToken);

        return Ok(overview);
    }

    [HttpPost]
    [ProducesResponseType(typeof(CheckoutSessionDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(CheckoutSessionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<CheckoutSessionDto>> CreateSession(
        Guid businessId,
        Guid appointmentId,
        [FromBody] CreateCheckoutSessionRequest? request,
        CancellationToken cancellationToken)
    {
        var headerIdempotencyKey = Request.Headers["Idempotency-Key"].FirstOrDefault();

        var session = await _checkoutService.CreateCheckoutSessionAsync(
            businessId,
            appointmentId,
            request!,
            headerIdempotencyKey,
            cancellationToken);

        if (session.IsIdempotentReplay)
        {
            return Ok(session);
        }

        return CreatedAtAction(
            nameof(GetSession),
            new
            {
                businessId,
                appointmentId,
                sessionId = session.SessionId
            },
            session);
    }

    [HttpGet("{sessionId:guid}")]
    [ProducesResponseType(typeof(CheckoutSessionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<CheckoutSessionDto>> GetSession(
        Guid businessId,
        Guid appointmentId,
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        var session = await _checkoutService.GetCheckoutSessionAsync(
            businessId,
            appointmentId,
            sessionId,
            cancellationToken);

        return Ok(session);
    }

    [HttpPost("{sessionId:guid}/complete-sandbox")]
    [ProducesResponseType(typeof(CheckoutSessionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<CheckoutSessionDto>> CompleteSandbox(
        Guid businessId,
        Guid appointmentId,
        Guid sessionId,
        [FromBody] CompleteSandboxCheckoutRequest? request,
        CancellationToken cancellationToken)
    {
        var completed = await _checkoutService.CompleteSandboxSessionAsync(
            businessId,
            appointmentId,
            sessionId,
            request!,
            cancellationToken);

        return Ok(completed);
    }
}
