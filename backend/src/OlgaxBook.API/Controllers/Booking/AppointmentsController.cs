using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

using OlgaxBook.API.Filters;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Modules.Booking.Commands;
using OlgaxBook.Application.Modules.Booking.Queries;
using OlgaxBook.Domain.Modules.Booking.Enums;

namespace OlgaxBook.API.Controllers.Booking;

/// <summary>
/// Request payload for creating an internal staff/walk-in booking (<c>M2-F04</c> / <c>OLGAXBOOK-37</c>).
/// Supply either <see cref="CustomerId"/> (existing business customer) or <see cref="Customer"/> (new/walk-in; email optional).
/// </summary>
public sealed record CreateInternalAppointmentRequest(
    DateTimeOffset StartsAtUtc,
    IReadOnlyList<BookingServiceRequestItem> Services,
    Guid? CustomerId = null,
    BookingCustomerInput? Customer = null,
    string? CustomerNotes = null);

[ApiController]
[Route("api/v1/businesses/{businessId:guid}/appointments")]
[Authorize]
[RequireBusinessPermission(BusinessPermissions.AppointmentsAccess)]
public sealed class AppointmentsController : ControllerBase
{
    private readonly IAppointmentQueryService _appointmentQueryService;
    private readonly ICreateAppointmentHandler _createAppointmentHandler;
    private readonly IAppointmentLifecycleService _appointmentLifecycleService;

    public AppointmentsController(
        IAppointmentQueryService appointmentQueryService,
        ICreateAppointmentHandler createAppointmentHandler,
        IAppointmentLifecycleService appointmentLifecycleService)
    {
        _appointmentQueryService = appointmentQueryService;
        _createAppointmentHandler = createAppointmentHandler;
        _appointmentLifecycleService = appointmentLifecycleService;
    }

    [HttpPost]
    [RequireBusinessPermission(BusinessPermissions.AppointmentsManage)]
    [ProducesResponseType(typeof(BookingConfirmationResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BookingConfirmationResponse>> Create(
        Guid businessId,
        [FromBody] CreateInternalAppointmentRequest request,
        CancellationToken cancellationToken)
    {
        var command = new CreateAppointmentCommand(
            BusinessId: businessId,
            StartsAtUtc: request.StartsAtUtc,
            Services: request.Services,
            Customer: request.Customer,
            BookingSource: BookingSource.InternalStaff,
            CustomerNotes: request.CustomerNotes,
            CustomerId: request.CustomerId);

        var confirmation = await _createAppointmentHandler.HandleAsync(command, cancellationToken);

        return Created(
            $"/api/v1/businesses/{businessId}/appointments/{confirmation.AppointmentId}",
            confirmation);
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

    [HttpPost("{appointmentId:guid}/confirm")]
    [RequireBusinessPermission(BusinessPermissions.AppointmentsManage)]
    [ProducesResponseType(typeof(AppointmentDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppointmentDetailResponse>> Confirm(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken)
    {
        var updated = await _appointmentLifecycleService.ConfirmAsync(
            businessId,
            appointmentId,
            cancellationToken);

        return Ok(updated);
    }

    [HttpPost("{appointmentId:guid}/complete")]
    [RequireBusinessPermission(BusinessPermissions.AppointmentsManage)]
    [ProducesResponseType(typeof(AppointmentDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppointmentDetailResponse>> Complete(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken)
    {
        var updated = await _appointmentLifecycleService.CompleteAsync(
            businessId,
            appointmentId,
            cancellationToken);

        return Ok(updated);
    }

    [HttpPost("{appointmentId:guid}/no-show")]
    [RequireBusinessPermission(BusinessPermissions.AppointmentsManage)]
    [ProducesResponseType(typeof(AppointmentDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppointmentDetailResponse>> MarkNoShow(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken)
    {
        var updated = await _appointmentLifecycleService.MarkNoShowAsync(
            businessId,
            appointmentId,
            cancellationToken);

        return Ok(updated);
    }

    [HttpPost("{appointmentId:guid}/cancel")]
    [RequireBusinessPermission(BusinessPermissions.AppointmentsManage)]
    [ProducesResponseType(typeof(AppointmentDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppointmentDetailResponse>> Cancel(
        Guid businessId,
        Guid appointmentId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CancelAppointmentRequest? request,
        CancellationToken cancellationToken)
    {
        var updated = await _appointmentLifecycleService.CancelAsync(
            businessId,
            appointmentId,
            request,
            cancellationToken);

        return Ok(updated);
    }

    [HttpPost("{appointmentId:guid}/reschedule")]
    [RequireBusinessPermission(BusinessPermissions.AppointmentsManage)]
    [ProducesResponseType(typeof(AppointmentDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppointmentDetailResponse>> Reschedule(
        Guid businessId,
        Guid appointmentId,
        [FromBody] RescheduleAppointmentRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _appointmentLifecycleService.RescheduleAsync(
            businessId,
            appointmentId,
            request,
            cancellationToken);

        return Ok(updated);
    }

    [HttpPatch("{appointmentId:guid}/staff")]
    [RequireBusinessPermission(BusinessPermissions.AppointmentsManageAll)]
    [ProducesResponseType(typeof(AppointmentDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppointmentDetailResponse>> ReassignStaff(
        Guid businessId,
        Guid appointmentId,
        [FromBody] UpdateAppointmentStaffRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _appointmentLifecycleService.ReassignStaffAsync(
            businessId,
            appointmentId,
            request,
            cancellationToken);

        return Ok(updated);
    }
}
