using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using OlgaxBook.API.Filters;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Modules.Integrations.Refunds;

namespace OlgaxBook.API.Controllers.Integrations;

[ApiController]
[Route("api/v1/businesses/{businessId:guid}/payments/{paymentId:guid}/refund")]
[Authorize]
[RequireBusinessPermission(BusinessPermissions.PaymentsRefund)]
public sealed class PaymentRefundsController : ControllerBase
{
    private readonly IRefundService _refundService;

    public PaymentRefundsController(IRefundService refundService)
    {
        _refundService = refundService;
    }

    [HttpPost]
    [ProducesResponseType(typeof(RefundResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RefundResponse>> RecordRefund(
        Guid businessId,
        Guid paymentId,
        [FromBody] CreateRefundRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _refundService.RecordRefundAsync(
            businessId,
            paymentId,
            request,
            cancellationToken);

        return Created(
            $"/api/v1/businesses/{businessId}/payments/{paymentId}",
            created);
    }
}
