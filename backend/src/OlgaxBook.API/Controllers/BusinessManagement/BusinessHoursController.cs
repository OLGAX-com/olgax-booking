using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OlgaxBook.API.Filters;
using OlgaxBook.Application.BusinessManagement.OperatingHours.Abstractions;
using OlgaxBook.Application.BusinessManagement.OperatingHours.Contracts;
using OlgaxBook.Application.Common.Authorization;

namespace OlgaxBook.API.Controllers.BusinessManagement;

[ApiController]
[Route("api/v1/businesses/{businessId:guid}/business-hours")]
[Authorize]
public sealed class BusinessHoursController : ControllerBase
{
    private readonly IOperatingHoursService _operatingHoursService;

    public BusinessHoursController(IOperatingHoursService operatingHoursService)
    {
        _operatingHoursService = operatingHoursService;
    }

    /// <summary>
    /// Retrieves weekly operating hours for the business (<c>M5-F05</c> / <c>D3</c>).
    /// Accessible to workspace members (<c>Owner</c>, <c>Admin</c>, <c>Staff</c>).
    /// </summary>
    [HttpGet]
    [RequireBusinessPermission(BusinessPermissions.BusinessAccess)]
    [ProducesResponseType(typeof(BusinessOperatingHoursResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BusinessOperatingHoursResponse>> Get(
        Guid businessId,
        CancellationToken cancellationToken)
    {
        var response = await _operatingHoursService.GetOperatingHoursAsync(
            businessId,
            cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Replaces weekly operating hours for the business (<c>M5-F05</c> / <c>D3</c>),
    /// enforcing <c>StartTime &lt; EndTime</c> and non-overlapping periods per weekday.
    /// Restricted to <c>Owner</c> and <c>Admin</c> members (<c>D2</c>).
    /// </summary>
    [HttpPut]
    [RequireBusinessPermission(BusinessPermissions.BusinessManage)]
    [ProducesResponseType(typeof(BusinessOperatingHoursResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BusinessOperatingHoursResponse>> Put(
        Guid businessId,
        [FromBody] UpdateBusinessOperatingHoursRequest request,
        CancellationToken cancellationToken)
    {
        var response = await _operatingHoursService.UpdateOperatingHoursAsync(
            businessId,
            request,
            cancellationToken);

        return Ok(response);
    }
}
