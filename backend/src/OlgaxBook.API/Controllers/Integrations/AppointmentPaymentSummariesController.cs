using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using OlgaxBook.API.Filters;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Modules.Integrations.Payments;

namespace OlgaxBook.API.Controllers.Integrations;

[ApiController]
[Route("api/v1/businesses/{businessId:guid}/appointments/{appointmentId:guid}/payment-summary")]
[Authorize]
[RequireBusinessPermission(BusinessPermissions.AppointmentsAccess)]
public sealed class AppointmentPaymentSummariesController : ControllerBase
{
    private readonly IPaymentSummaryService _paymentSummaryService;

    public AppointmentPaymentSummariesController(IPaymentSummaryService paymentSummaryService)
    {
        _paymentSummaryService = paymentSummaryService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(AppointmentPaymentSummaryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AppointmentPaymentSummaryResponse>> GetPaymentSummary(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken)
    {
        var summary = await _paymentSummaryService.GetAuthorizedSummaryAsync(
            businessId,
            appointmentId,
            cancellationToken);

        return Ok(summary);
    }
}
