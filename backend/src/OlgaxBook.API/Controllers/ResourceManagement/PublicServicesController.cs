using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

using OlgaxBook.API.Configuration;
using OlgaxBook.Application.Modules.ResourceManagement.Services;

namespace OlgaxBook.API.Controllers.ResourceManagement;

[ApiController]
[Route("api/v1/public/businesses/{businessId:guid}/services")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitingSettings.PublicPolicyName)]
public sealed class PublicServicesController : ControllerBase
{
    private readonly IServiceCatalogService _serviceCatalog;

    public PublicServicesController(IServiceCatalogService serviceCatalog)
    {
        _serviceCatalog = serviceCatalog;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<PublicServiceResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<PublicServiceResponse>>> ListActive(
        Guid businessId,
        CancellationToken cancellationToken)
    {
        var services = await _serviceCatalog.ListPublicActiveAsync(businessId, cancellationToken);
        return Ok(services);
    }
}
