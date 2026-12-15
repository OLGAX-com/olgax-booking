using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using OlgaxBook.API.Filters;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Modules.ResourceManagement.Customers;

namespace OlgaxBook.API.Controllers.ResourceManagement;

[ApiController]
[Route("api/v1/businesses/{businessId:guid}/customers")]
[Authorize]
[RequireBusinessPermission(BusinessPermissions.CustomersManage)]
public sealed class CustomersController : ControllerBase
{
    private readonly IBusinessCustomerService _customerService;

    public CustomersController(IBusinessCustomerService customerService)
    {
        _customerService = customerService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResponse<BusinessCustomerResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResponse<BusinessCustomerResponse>>> List(
        Guid businessId,
        [FromQuery] ListCustomersQuery query,
        CancellationToken cancellationToken)
    {
        var page = await _customerService.ListAsync(businessId, query, cancellationToken);
        return Ok(page);
    }

    [HttpGet("{customerId:guid}")]
    [ProducesResponseType(typeof(BusinessCustomerResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BusinessCustomerResponse>> GetById(
        Guid businessId,
        Guid customerId,
        CancellationToken cancellationToken)
    {
        var customer = await _customerService.GetByIdAsync(
            businessId,
            customerId,
            cancellationToken);
        return Ok(customer);
    }

    [HttpPost]
    [ProducesResponseType(typeof(BusinessCustomerResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BusinessCustomerResponse>> Create(
        Guid businessId,
        [FromBody] CreateCustomerRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _customerService.CreateAsync(
            businessId,
            request,
            cancellationToken);

        return Created(
            $"/api/v1/businesses/{businessId}/customers/{created.Id}",
            created);
    }

    [HttpPut("{customerId:guid}")]
    [ProducesResponseType(typeof(BusinessCustomerResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BusinessCustomerResponse>> Update(
        Guid businessId,
        Guid customerId,
        [FromBody] UpdateCustomerRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _customerService.UpdateAsync(
            businessId,
            customerId,
            request,
            cancellationToken);

        return Ok(updated);
    }
}
