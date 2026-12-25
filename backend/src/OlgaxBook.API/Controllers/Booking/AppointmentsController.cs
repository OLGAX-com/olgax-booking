using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using OlgaxBook.API.Filters;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Modules.Booking.Queries;

namespace OlgaxBook.API.Controllers.Booking;

[ApiController]
[Route("api/v1/businesses/{businessId:guid}/appointments")]
[Authorize]
[RequireBusinessPermission(BusinessPermissions.AppointmentsAccess)]
public sealed class AppointmentsController : ControllerBase
{
    private readonly IAppointmentQueryService _appointmentQueryService;

    public AppointmentsController(IAppointmentQueryService appointmentQueryService)
    {
        _appointmentQueryService = appointmentQueryService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResponse<AppointmentListItemResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResponse<AppointmentListItemResponse>>> List(
        Guid businessId,
        [FromQuery] ListAppointmentsQuery query,
        CancellationToken cancellationToken)
    {
        var page = await _appointmentQueryService.ListAsync(
            businessId,
            query,
            cancellationToken);

        return Ok(page);
    }

    [HttpGet("{appointmentId:guid}")]
    [ProducesResponseType(typeof(AppointmentDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AppointmentDetailResponse>> GetById(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken)
    {
        var detail = await _appointmentQueryService.GetByIdAsync(
            businessId,
            appointmentId,
            cancellationToken);

        return Ok(detail);
    }
}
