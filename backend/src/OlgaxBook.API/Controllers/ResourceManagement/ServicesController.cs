using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using OlgaxBook.API.Filters;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Modules.ResourceManagement.Services;

namespace OlgaxBook.API.Controllers.ResourceManagement;

[ApiController]
[Route("api/v1/businesses/{businessId:guid}/services")]
[Authorize]
public sealed class ServicesController : ControllerBase
{
    private readonly IServiceCatalogService _serviceCatalog;

    public ServicesController(IServiceCatalogService serviceCatalog)
    {
        _serviceCatalog = serviceCatalog;
    }

    [HttpGet]
    [RequireBusinessPermission(BusinessPermissions.BusinessAccess)]
    [ProducesResponseType(typeof(PagedResponse<ServiceResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResponse<ServiceResponse>>> List(
        Guid businessId,
        [FromQuery] ListServicesQuery query,
        CancellationToken cancellationToken)
    {
        var page = await _serviceCatalog.ListAsync(businessId, query, cancellationToken);
        return Ok(page);
    }

    [HttpGet("{serviceId:guid}")]
    [RequireBusinessPermission(BusinessPermissions.BusinessAccess)]
    [ProducesResponseType(typeof(ServiceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ServiceResponse>> GetById(
        Guid businessId,
        Guid serviceId,
        CancellationToken cancellationToken)
    {
        var service = await _serviceCatalog.GetByIdAsync(businessId, serviceId, cancellationToken);
        return Ok(service);
    }

    [HttpPost]
    [RequireBusinessPermission(BusinessPermissions.CatalogManage)]
    [ProducesResponseType(typeof(ServiceResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ServiceResponse>> Create(
        Guid businessId,
        [FromBody] CreateServiceRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _serviceCatalog.CreateAsync(businessId, request, cancellationToken);
        return Created(
            $"/api/v1/businesses/{businessId}/services/{created.Id}",
            created);
    }

    [HttpPut("{serviceId:guid}")]
    [RequireBusinessPermission(BusinessPermissions.CatalogManage)]
    [ProducesResponseType(typeof(ServiceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ServiceResponse>> Update(
        Guid businessId,
        Guid serviceId,
        [FromBody] UpdateServiceRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _serviceCatalog.UpdateAsync(
            businessId,
            serviceId,
            request,
            cancellationToken);
        return Ok(updated);
    }

    [HttpPatch("{serviceId:guid}/status")]
    [RequireBusinessPermission(BusinessPermissions.CatalogManage)]
    [ProducesResponseType(typeof(ServiceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ServiceResponse>> UpdateStatus(
        Guid businessId,
        Guid serviceId,
        [FromBody] UpdateServiceStatusRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _serviceCatalog.UpdateStatusAsync(
            businessId,
            serviceId,
            request,
            cancellationToken);
        return Ok(updated);
    }

    [HttpDelete("{serviceId:guid}")]
    [RequireBusinessPermission(BusinessPermissions.CatalogManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(
        Guid businessId,
        Guid serviceId,
        CancellationToken cancellationToken)
    {
        await _serviceCatalog.DeleteAsync(businessId, serviceId, cancellationToken);
        return NoContent();
    }
}
