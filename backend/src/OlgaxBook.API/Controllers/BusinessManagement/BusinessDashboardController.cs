using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OlgaxBook.API.Filters;
using OlgaxBook.Application.BusinessManagement.Dashboard.Abstractions;
using OlgaxBook.Application.BusinessManagement.Dashboard.Contracts;
using OlgaxBook.Application.Common.Authorization;

namespace OlgaxBook.API.Controllers.BusinessManagement;

[ApiController]
[Route("api/v1/businesses/{businessId:guid}/dashboard")]
[Authorize]
public sealed class BusinessDashboardController : ControllerBase
{
    private readonly IDashboardOverviewService _dashboardService;

    public BusinessDashboardController(IDashboardOverviewService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    /// <summary>
    /// Returns the business overview dashboard (<c>M5-F01</c> / Task 71) evaluated in <c>Business.TimeZone</c>
    /// and scoped by <c>D2</c> role permissions (<c>Owner</c>/<c>Admin</c> full vs <c>Staff</c> own schedule).
    /// </summary>
    [HttpGet("overview")]
    [RequireBusinessPermission(BusinessPermissions.BusinessAccess)]
    [ProducesResponseType(typeof(BusinessDashboardOverviewResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BusinessDashboardOverviewResponse>> GetOverview(
        Guid businessId,
        [FromQuery] DateOnly? date,
        CancellationToken cancellationToken)
    {
        var overview = await _dashboardService.GetOverviewAsync(
            businessId,
            date,
            cancellationToken);

        return Ok(overview);
    }
}
