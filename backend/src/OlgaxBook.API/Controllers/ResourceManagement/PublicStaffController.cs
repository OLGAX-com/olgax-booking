using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

using OlgaxBook.API.Configuration;
using OlgaxBook.Application.Modules.ResourceManagement.Staff;

namespace OlgaxBook.API.Controllers.ResourceManagement;

[ApiController]
[Route("api/v1/public/businesses/{businessId:guid}/staff")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitingSettings.PublicPolicyName)]
public sealed class PublicStaffController : ControllerBase
{
    private readonly IStaffService _staffService;

    public PublicStaffController(IStaffService staffService)
    {
        _staffService = staffService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<PublicStaffMemberResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<PublicStaffMemberResponse>>> ListActive(
        Guid businessId,
        [FromQuery] Guid? serviceId,
        CancellationToken cancellationToken)
    {
        var staff = await _staffService.ListPublicActiveAsync(
            businessId,
            serviceId,
            cancellationToken);
        return Ok(staff);
    }
}
