using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using OlgaxBook.API.Filters;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Modules.ResourceManagement.StaffServices;

namespace OlgaxBook.API.Controllers.ResourceManagement;

[ApiController]
[Route("api/v1/businesses/{businessId:guid}/staff/{staffMemberId:guid}/services")]
[Authorize]
public sealed class StaffServicesController : ControllerBase
{
    private readonly IStaffServiceAssignmentService _assignmentService;

    public StaffServicesController(IStaffServiceAssignmentService assignmentService)
    {
        _assignmentService = assignmentService;
    }

    [HttpGet]
    [RequireBusinessPermission(BusinessPermissions.BusinessAccess)]
    [ProducesResponseType(typeof(StaffServicesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StaffServicesResponse>> GetAssignedServices(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken)
    {
        var response = await _assignmentService.GetAssignedServicesAsync(
            businessId,
            staffMemberId,
            cancellationToken);
        return Ok(response);
    }

    [HttpPut]
    [RequireBusinessPermission(BusinessPermissions.CatalogManage)]
    [ProducesResponseType(typeof(StaffServicesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StaffServicesResponse>> ReplaceAssignedServices(
        Guid businessId,
        Guid staffMemberId,
        [FromBody] ReplaceStaffServicesRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _assignmentService.ReplaceAssignedServicesAsync(
            businessId,
            staffMemberId,
            request,
            cancellationToken);
        return Ok(updated);
    }
}
