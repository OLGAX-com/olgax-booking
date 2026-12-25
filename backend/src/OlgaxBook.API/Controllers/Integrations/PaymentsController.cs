using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using OlgaxBook.API.Filters;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Modules.Integrations.Payments;

namespace OlgaxBook.API.Controllers.Integrations;

[ApiController]
[Route("api/v1/businesses/{businessId:guid}/payments")]
[Authorize]
[RequireBusinessPermission(BusinessPermissions.PaymentsRecord)]
public sealed class PaymentsController : ControllerBase
{
    private readonly IPaymentService _paymentService;

    public PaymentsController(IPaymentService paymentService)
    {
        _paymentService = paymentService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResponse<PaymentResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResponse<PaymentResponse>>> List(
        Guid businessId,
        [FromQuery] ListPaymentsQuery query,
        CancellationToken cancellationToken)
    {
        var page = await _paymentService.ListAsync(
            businessId,
            query,
            cancellationToken);

        return Ok(page);
    }

    [HttpGet("{paymentId:guid}")]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PaymentResponse>> GetById(
        Guid businessId,
        Guid paymentId,
        CancellationToken cancellationToken)
    {
        var payment = await _paymentService.GetByIdAsync(
            businessId,
            paymentId,
            cancellationToken);

        return Ok(payment);
    }

    [HttpPost]
    [ProducesResponseType(typeof(PaymentResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PaymentResponse>> Record(
        Guid businessId,
        [FromBody] RecordPaymentRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _paymentService.RecordAsync(
            businessId,
            request,
            cancellationToken);

        return Created(
            $"/api/v1/businesses/{businessId}/payments/{created.Id}",
            created);
    }
}
