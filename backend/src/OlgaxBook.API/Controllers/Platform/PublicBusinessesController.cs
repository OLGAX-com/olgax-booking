using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

using OlgaxBook.API.Configuration;
using OlgaxBook.Application.Modules.Platform.Businesses;

namespace OlgaxBook.API.Controllers.Platform;

[ApiController]
[Route("api/v1/public/businesses")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitingSettings.PublicPolicyName)]
public sealed class PublicBusinessesController : ControllerBase
{
    private readonly IGetPublicBusinessHandler _handler;

    public PublicBusinessesController(IGetPublicBusinessHandler handler)
    {
        _handler = handler;
    }

    [HttpGet("by-slug/{slug}")]
    [ProducesResponseType(typeof(PublicBusinessSummaryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PublicBusinessSummaryResponse>> GetBySlug(
        string slug,
        CancellationToken cancellationToken)
    {
        var summary = await _handler.GetBySlugAsync(slug, cancellationToken);
        return Ok(summary);
    }

    [HttpGet("{businessId:guid}")]
    [ProducesResponseType(typeof(PublicBusinessSummaryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PublicBusinessSummaryResponse>> GetById(
        Guid businessId,
        CancellationToken cancellationToken)
    {
        var summary = await _handler.GetByIdAsync(businessId, cancellationToken);
        return Ok(summary);
    }
}
