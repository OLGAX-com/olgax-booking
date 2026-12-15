using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using OlgaxBook.API.Filters;
using OlgaxBook.Application.BusinessManagement.Analytics.Abstractions;
using OlgaxBook.Application.BusinessManagement.Analytics.Contracts;
using OlgaxBook.Application.Common.Authorization;

namespace OlgaxBook.API.Controllers.BusinessManagement;

[ApiController]
[Route("api/v1/businesses/{businessId:guid}/analytics")]
[Authorize]
[RequireBusinessPermission(BusinessPermissions.AnalyticsView)]
public sealed class BusinessAnalyticsController : ControllerBase
{
    private readonly IBusinessAnalyticsService _analyticsService;

    public BusinessAnalyticsController(IBusinessAnalyticsService analyticsService)
    {
        _analyticsService = analyticsService;
    }

    /// <summary>
    /// Returns consolidated booking statistics, status distribution, and booking source
    /// breakdowns (<c>D04</c>). Restricted to <c>Owner</c> and <c>Admin</c> members (<c>D2</c>).
    /// </summary>
    [HttpGet("overview")]
    [ProducesResponseType(typeof(AnalyticsOverviewResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AnalyticsOverviewResponse>> GetOverview(
        Guid businessId,
        [FromQuery] DateOnly? startDate,
        [FromQuery] DateOnly? endDate,
        CancellationToken cancellationToken)
    {
        var result = await _analyticsService.GetOverviewAsync(
            businessId,
            new AnalyticsDateRangeQuery(startDate, endDate),
            cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Returns revenue and recorded payment breakdown grouped strictly by currency (<c>M5-F02</c>).
    /// Restricted to <c>Owner</c> and <c>Admin</c> members (<c>D2</c>).
    /// </summary>
    [HttpGet("revenue")]
    [ProducesResponseType(typeof(RevenueAnalyticsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RevenueAnalyticsResponse>> GetRevenue(
        Guid businessId,
        [FromQuery] DateOnly? startDate,
        [FromQuery] DateOnly? endDate,
        CancellationToken cancellationToken)
    {
        var result = await _analyticsService.GetRevenueAnalyticsAsync(
            businessId,
            new AnalyticsDateRangeQuery(startDate, endDate),
            cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Returns service performance breakdown from booking-time snapshots (<c>M5-F03</c>).
    /// Restricted to <c>Owner</c> and <c>Admin</c> members (<c>D2</c>).
    /// </summary>
    [HttpGet("services")]
    [ProducesResponseType(typeof(ServicePerformanceAnalyticsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ServicePerformanceAnalyticsResponse>> GetServices(
        Guid businessId,
        [FromQuery] DateOnly? startDate,
        [FromQuery] DateOnly? endDate,
        CancellationToken cancellationToken)
    {
        var result = await _analyticsService.GetServicePerformanceAsync(
            businessId,
            new AnalyticsDateRangeQuery(startDate, endDate),
            cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Returns staff performance breakdown across assigned service lines (<c>M5-F03</c>).
    /// Restricted to <c>Owner</c> and <c>Admin</c> members (<c>D2</c>).
    /// </summary>
    [HttpGet("staff")]
    [ProducesResponseType(typeof(StaffPerformanceAnalyticsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StaffPerformanceAnalyticsResponse>> GetStaff(
        Guid businessId,
        [FromQuery] DateOnly? startDate,
        [FromQuery] DateOnly? endDate,
        CancellationToken cancellationToken)
    {
        var result = await _analyticsService.GetStaffPerformanceAsync(
            businessId,
            new AnalyticsDateRangeQuery(startDate, endDate),
            cancellationToken);

        return Ok(result);
    }

    /// <summary>
    /// Returns daily, weekly, or monthly appointment volume and settled revenue trends (<c>M5-F07</c>).
    /// Restricted to <c>Owner</c> and <c>Admin</c> members (<c>D2</c>).
    /// </summary>
    [HttpGet("trends")]
    [ProducesResponseType(typeof(AnalyticsTrendsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AnalyticsTrendsResponse>> GetTrends(
        Guid businessId,
        [FromQuery] DateOnly? startDate,
        [FromQuery] DateOnly? endDate,
        [FromQuery] string? granularity,
        CancellationToken cancellationToken)
    {
        var result = await _analyticsService.GetTrendsAsync(
            businessId,
            new AnalyticsTrendsQuery(startDate, endDate, granularity),
            cancellationToken);

        return Ok(result);
    }
}
