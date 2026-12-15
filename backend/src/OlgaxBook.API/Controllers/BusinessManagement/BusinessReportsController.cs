using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using OlgaxBook.API.Filters;
using OlgaxBook.Application.BusinessManagement.Analytics.Abstractions;
using OlgaxBook.Application.BusinessManagement.Analytics.Contracts;
using OlgaxBook.Application.Common.Authorization;

namespace OlgaxBook.API.Controllers.BusinessManagement;

[ApiController]
[Route("api/v1/businesses/{businessId:guid}/reports")]
[Authorize]
[RequireBusinessPermission(BusinessPermissions.AnalyticsView)]
public sealed class BusinessReportsController : ControllerBase
{
    private readonly IBusinessAnalyticsService _analyticsService;

    public BusinessReportsController(IBusinessAnalyticsService analyticsService)
    {
        _analyticsService = analyticsService;
    }

    /// <summary>
    /// Exports business-scoped appointment summaries for the validated date range as UTF-8 CSV (<c>M5-F08</c>).
    /// </summary>
    [HttpGet("appointments.csv")]
    [Produces("text/csv")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ExportAppointmentsCsv(
        Guid businessId,
        [FromQuery] DateOnly? startDate,
        [FromQuery] DateOnly? endDate,
        CancellationToken cancellationToken)
    {
        var file = await _analyticsService.ExportAppointmentsCsvAsync(
            businessId,
            new AnalyticsDateRangeQuery(startDate, endDate),
            cancellationToken);

        return File(file.ContentBytes, file.ContentType, file.FileName);
    }

    /// <summary>
    /// Exports business-scoped recorded payment summaries for the validated date range as UTF-8 CSV (<c>M5-F08</c>).
    /// </summary>
    [HttpGet("payments.csv")]
    [Produces("text/csv")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ExportPaymentsCsv(
        Guid businessId,
        [FromQuery] DateOnly? startDate,
        [FromQuery] DateOnly? endDate,
        CancellationToken cancellationToken)
    {
        var file = await _analyticsService.ExportPaymentsCsvAsync(
            businessId,
            new AnalyticsDateRangeQuery(startDate, endDate),
            cancellationToken);

        return File(file.ContentBytes, file.ContentType, file.FileName);
    }
}
