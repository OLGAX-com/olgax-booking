using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using OlgaxBook.API.Filters;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Modules.Booking.Queries;
using OlgaxBook.Application.Modules.ResourceManagement.Customers;

namespace OlgaxBook.API.Controllers.ResourceManagement;

[ApiController]
[Route("api/v1/businesses/{businessId:guid}/customers/{customerId:guid}/appointments")]
[Authorize]
[RequireBusinessPermission(BusinessPermissions.AppointmentsAccess)]
public sealed class CustomerAppointmentsController(ICustomerAppointmentHistoryService history) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PagedResponse<AppointmentListItemResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResponse<AppointmentListItemResponse>>> List(
        [FromRoute] Guid businessId,
        [FromRoute] Guid customerId,
        [FromQuery] CustomerAppointmentHistoryQuery query,
        CancellationToken cancellationToken)
    {
        return Ok(await history.ListAsync(businessId, customerId, query, cancellationToken));
    }
}
