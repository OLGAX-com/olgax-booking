using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using OlgaxBook.API.Filters;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Modules.Booking.Availability;

namespace OlgaxBook.API.Controllers.Booking;

[ApiController]
[Route("api/v1/businesses/{businessId:guid}/availability")]
[Authorize]
public sealed class AvailabilityController : ControllerBase
{
    private readonly IAvailabilityQueryService _availabilityQueryService;

    public AvailabilityController(IAvailabilityQueryService availabilityQueryService)
    {
        _availabilityQueryService = availabilityQueryService;
    }

    [HttpPost("query")]
    [RequireBusinessPermission(BusinessPermissions.BusinessAccess)]
    [ProducesResponseType(typeof(AvailabilityResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AvailabilityResponse>> Query(
        Guid businessId,
        [FromBody] QueryAvailabilityRequest request,
        CancellationToken cancellationToken)
    {
        var response = await _availabilityQueryService.QueryInternalAsync(
            businessId,
            request,
            cancellationToken);
        return Ok(response);
    }
}
