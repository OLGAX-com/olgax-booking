using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OlgaxBook.API.Filters;
using OlgaxBook.Application.BusinessManagement.OperatingHours.Abstractions;
using OlgaxBook.Application.BusinessManagement.OperatingHours.Contracts;
using OlgaxBook.Application.Common.Authorization;

namespace OlgaxBook.API.Controllers.BusinessManagement;

[ApiController]
[Route("api/v1/businesses/{businessId:guid}/holidays")]
[Authorize]
public sealed class BusinessHolidaysController : ControllerBase
{
    private readonly IBusinessHolidaysService _holidaysService;

    public BusinessHolidaysController(IBusinessHolidaysService holidaysService)
    {
        _holidaysService = holidaysService;
    }

    /// <summary>
    /// Lists full-day closure holidays configured for the business (<c>M5-F05</c> / <c>D3</c>).
    /// </summary>
    [HttpGet]
    [RequireBusinessPermission(BusinessPermissions.BusinessAccess)]
    [ProducesResponseType(typeof(IReadOnlyList<BusinessHolidayItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<BusinessHolidayItemDto>>> List(
        Guid businessId,
        CancellationToken cancellationToken)
    {
        var holidays = await _holidaysService.GetHolidaysAsync(businessId, cancellationToken);
        return Ok(holidays);
    }

    /// <summary>
    /// Adds a full-day closure holiday for the business (<c>M5-F05</c> / <c>D3</c>),
    /// rejecting duplicate <c>(BusinessId, Date)</c> entries with <c>409 Conflict</c>.
    /// </summary>
    [HttpPost]
    [RequireBusinessPermission(BusinessPermissions.BusinessManage)]
    [ProducesResponseType(typeof(BusinessHolidayItemDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BusinessHolidayItemDto>> Create(
        Guid businessId,
        [FromBody] CreateBusinessHolidayRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _holidaysService.CreateHolidayAsync(
            businessId,
            request,
            cancellationToken);

        return Created(
            $"/api/v1/businesses/{businessId}/holidays/{created.Id}",
            created);
    }

    /// <summary>
    /// Removes a configured full-day closure holiday (<c>M5-F05</c>).
    /// </summary>
    [HttpDelete("{holidayId:guid}")]
    [RequireBusinessPermission(BusinessPermissions.BusinessManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(
        Guid businessId,
        Guid holidayId,
        CancellationToken cancellationToken)
    {
        await _holidaysService.DeleteHolidayAsync(businessId, holidayId, cancellationToken);
        return NoContent();
    }
}
