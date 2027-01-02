using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Modules.Booking.Queries;

namespace OlgaxBook.API.Controllers.Booking;

[ApiController]
[Route("api/v1/me/appointments")]
[Authorize]
public sealed class MyAppointmentsController : ControllerBase
{
    private readonly IGetMyAppointmentsHandler _handler;

    public MyAppointmentsController(IGetMyAppointmentsHandler handler)
    {
        _handler = handler;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResponse<MyAppointmentItemResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<PagedResponse<MyAppointmentItemResponse>>> List(
        [FromQuery] string? scope = null,
        [FromQuery] int page = PaginationQuery.DefaultPage,
        [FromQuery] int pageSize = GetMyAppointmentsHandler.DefaultPageSize,
        CancellationToken cancellationToken = default)
    {
        var result = await _handler.HandleAsync(
            new ListMyAppointmentsQuery(scope, page, pageSize),
            cancellationToken);
        return Ok(result);
    }
}
