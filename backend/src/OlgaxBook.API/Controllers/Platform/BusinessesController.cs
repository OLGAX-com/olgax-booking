using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using OlgaxBook.Application.Modules.Platform.Businesses;

namespace OlgaxBook.API.Controllers.Platform;

[ApiController]
[Route("api/v1/businesses")]
[Authorize]
public sealed class BusinessesController : ControllerBase
{
    private readonly ICreateBusinessHandler _createBusinessHandler;
    private readonly IGetAccessibleBusinessesHandler _getAccessibleBusinessesHandler;

    public BusinessesController(
        ICreateBusinessHandler createBusinessHandler,
        IGetAccessibleBusinessesHandler getAccessibleBusinessesHandler)
    {
        _createBusinessHandler = createBusinessHandler;
        _getAccessibleBusinessesHandler = getAccessibleBusinessesHandler;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<BusinessResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<BusinessResponse>>> List(
        CancellationToken cancellationToken)
    {
        var businesses = await _getAccessibleBusinessesHandler.HandleAsync(cancellationToken);
        return Ok(businesses);
    }

    [HttpPost]
    [ProducesResponseType(typeof(BusinessResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BusinessResponse>> Create(
        [FromBody] CreateBusinessRequest request,
        CancellationToken cancellationToken)
    {
        var business = await _createBusinessHandler.HandleAsync(request, cancellationToken);
        return Created($"/api/v1/businesses/{business.Id}", business);
    }
}
