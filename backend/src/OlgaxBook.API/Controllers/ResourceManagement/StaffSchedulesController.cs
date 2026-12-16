using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using OlgaxBook.API.Filters;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Modules.ResourceManagement.StaffSchedules;

namespace OlgaxBook.API.Controllers.ResourceManagement;

[ApiController]
[Route("api/v1/businesses/{businessId:guid}/staff/{staffMemberId:guid}/schedules")]
[Authorize]
public sealed class StaffSchedulesController : ControllerBase
{
    private readonly IStaffScheduleService _scheduleService;

    public StaffSchedulesController(IStaffScheduleService scheduleService)
    {
        _scheduleService = scheduleService;
    }

    [HttpGet]
    [RequireBusinessPermission(BusinessPermissions.BusinessAccess)]
    [ProducesResponseType(typeof(StaffScheduleResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StaffScheduleResponse>> GetSchedule(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken)
    {
        var schedule = await _scheduleService.GetScheduleAsync(
            businessId,
            staffMemberId,
            cancellationToken);
        return Ok(schedule);
    }

    [HttpPut]
    [RequireBusinessPermission(BusinessPermissions.CatalogManage)]
    [ProducesResponseType(typeof(StaffScheduleResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StaffScheduleResponse>> ReplaceSchedule(
        Guid businessId,
        Guid staffMemberId,
        [FromBody] UpdateStaffScheduleRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _scheduleService.ReplaceScheduleAsync(
            businessId,
            staffMemberId,
            request,
            cancellationToken);
        return Ok(updated);
    }
}
