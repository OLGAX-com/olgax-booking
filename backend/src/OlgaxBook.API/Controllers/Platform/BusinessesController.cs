using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using OlgaxBook.API.Filters;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Modules.Platform.Businesses;

namespace OlgaxBook.API.Controllers.Platform;

[ApiController]
[Route("api/v1/businesses")]
[Authorize]
public sealed class BusinessesController : ControllerBase
{
    private readonly ICreateBusinessHandler _createBusinessHandler;
    private readonly IGetAccessibleBusinessesHandler _getAccessibleBusinessesHandler;
    private readonly IGetBusinessProfileHandler _getBusinessProfileHandler;
    private readonly IUpdateBusinessProfileHandler _updateBusinessProfileHandler;
    private readonly IUpdateBusinessStatusHandler _updateBusinessStatusHandler;

    public BusinessesController(
        ICreateBusinessHandler createBusinessHandler,
        IGetAccessibleBusinessesHandler getAccessibleBusinessesHandler,
        IGetBusinessProfileHandler getBusinessProfileHandler,
        IUpdateBusinessProfileHandler updateBusinessProfileHandler,
        IUpdateBusinessStatusHandler updateBusinessStatusHandler)
    {
        _createBusinessHandler = createBusinessHandler;
        _getAccessibleBusinessesHandler = getAccessibleBusinessesHandler;
        _getBusinessProfileHandler = getBusinessProfileHandler;
        _updateBusinessProfileHandler = updateBusinessProfileHandler;
        _updateBusinessStatusHandler = updateBusinessStatusHandler;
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

    [HttpGet("{businessId:guid}")]
    [RequireBusinessPermission(BusinessPermissions.BusinessAccess)]
    [ProducesResponseType(typeof(BusinessProfileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BusinessProfileResponse>> GetProfile(
        Guid businessId,
        CancellationToken cancellationToken)
    {
        var profile = await _getBusinessProfileHandler.HandleAsync(businessId, cancellationToken);
        return Ok(profile);
    }

    [HttpPut("{businessId:guid}")]
    [RequireBusinessPermission(BusinessPermissions.BusinessManage)]
    [ProducesResponseType(typeof(BusinessProfileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BusinessProfileResponse>> UpdateProfile(
        Guid businessId,
        [FromBody] UpdateBusinessProfileRequest request,
        CancellationToken cancellationToken)
    {
        var profile = await _updateBusinessProfileHandler.HandleAsync(
            businessId,
            request,
            cancellationToken);
        return Ok(profile);
    }

    [HttpPatch("{businessId:guid}/status")]
    [RequireBusinessPermission(BusinessPermissions.OwnersManage)]
    [ProducesResponseType(typeof(BusinessProfileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BusinessProfileResponse>> UpdateStatus(
        Guid businessId,
        [FromBody] UpdateBusinessStatusRequest request,
        CancellationToken cancellationToken)
    {
        var profile = await _updateBusinessStatusHandler.HandleAsync(
            businessId,
            request,
            cancellationToken);
        return Ok(profile);
    }

    [HttpDelete("{businessId:guid}")]
    [RequireBusinessPermission(BusinessPermissions.OwnersManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(
        Guid businessId,
        CancellationToken cancellationToken)
    {
        await _updateBusinessStatusHandler.HandleAsync(
            businessId,
            new UpdateBusinessStatusRequest(false),
            cancellationToken);
        return NoContent();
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
