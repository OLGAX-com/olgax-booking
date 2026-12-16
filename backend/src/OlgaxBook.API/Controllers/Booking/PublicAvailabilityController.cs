using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

using OlgaxBook.API.Configuration;
using OlgaxBook.Application.Modules.Booking.Availability;

namespace OlgaxBook.API.Controllers.Booking;

[ApiController]
[Route("api/v1/public/businesses/{businessId:guid}/availability")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitingSettings.PublicPolicyName)]
public sealed class PublicAvailabilityController : ControllerBase
{
    private readonly IAvailabilityQueryService _availabilityQueryService;

    public PublicAvailabilityController(IAvailabilityQueryService availabilityQueryService)
    {
        _availabilityQueryService = availabilityQueryService;
    }

    [HttpPost("query")]
    [ProducesResponseType(typeof(AvailabilityResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AvailabilityResponse>> Query(
        Guid businessId,
        [FromBody] QueryAvailabilityRequest request,
        CancellationToken cancellationToken)
    {
        var response = await _availabilityQueryService.QueryPublicAsync(
            businessId,
            request,
            cancellationToken);
        return Ok(response);
    }
}
