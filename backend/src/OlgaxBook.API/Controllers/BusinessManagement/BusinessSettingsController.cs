using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OlgaxBook.API.Filters;
using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;
using OlgaxBook.Application.BusinessManagement.Settings.Contracts;
using OlgaxBook.Application.Common.Authorization;

namespace OlgaxBook.API.Controllers.BusinessManagement;

[ApiController]
[Route("api/v1/businesses/{businessId:guid}/settings")]
[Authorize]
[RequireBusinessPermission(BusinessPermissions.BusinessManage)]
public sealed class BusinessSettingsController : ControllerBase
{
    private readonly IBusinessSettingsService _settingsService;

    public BusinessSettingsController(IBusinessSettingsService settingsService)
    {
        _settingsService = settingsService;
    }

    /// <summary>
    /// Retrieves effective booking and notification operational settings for the business (<c>M5-F04</c>).
    /// Restricted to <c>Owner</c> and <c>Admin</c> members (<c>D2</c>).
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(BusinessSettingsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BusinessSettingsResponse>> Get(
        Guid businessId,
        CancellationToken cancellationToken)
    {
        var response = await _settingsService.GetSettingsAsync(
            businessId,
            cancellationToken);

        return Ok(response);
    }

    /// <summary>
    /// Updates whitelisted booking and notification operational settings for the business (<c>M5-F04</c>).
    /// Restricted to <c>Owner</c> and <c>Admin</c> members (<c>D2</c>).
    /// </summary>
    [HttpPut]
    [ProducesResponseType(typeof(BusinessSettingsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BusinessSettingsResponse>> Put(
        Guid businessId,
        [FromBody] UpdateBusinessSettingsRequest request,
        CancellationToken cancellationToken)
    {
        var response = await _settingsService.UpdateSettingsAsync(
            businessId,
            request,
            cancellationToken);

        return Ok(response);
    }
}
