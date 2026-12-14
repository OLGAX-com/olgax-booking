using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;
using OlgaxBook.Application.BusinessManagement.Settings.Contracts;

namespace OlgaxBook.API.Controllers.BusinessManagement;

[ApiController]
[Route("api/v1/businesses/{businessId:guid}/settings")]
public sealed class BusinessSettingsController : ControllerBase
{
    private readonly IBusinessSettingsService _settingsService;

    public BusinessSettingsController(IBusinessSettingsService settingsService)
    {
        _settingsService = settingsService;
    }

    /// <summary>
    /// Retrieves effective booking and notification operational settings for the business (<c>M5-F04</c>).
    /// Restricted to <c>Owner</c> and <c>Admin</c> members once <c>SF-02</c>/<c>SF-03</c> are connected.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(BusinessSettingsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(
        Guid businessId,
        CancellationToken cancellationToken)
    {
        var result = await _settingsService.GetSettingsAsync(
            businessId,
            cancellationToken);

        return ToActionResult(result);
    }

    /// <summary>
    /// Updates whitelisted booking and notification operational settings for the business (<c>M5-F04</c>).
    /// Restricted to <c>Owner</c> and <c>Admin</c> members once <c>SF-02</c>/<c>SF-03</c> are connected.
    /// </summary>
    [HttpPut]
    [ProducesResponseType(typeof(BusinessSettingsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Put(
        Guid businessId,
        [FromBody] UpdateBusinessSettingsRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _settingsService.UpdateSettingsAsync(
            businessId,
            request,
            cancellationToken);

        return ToActionResult(result);
    }

    private IActionResult ToActionResult(BusinessSettingsOperationResult result)
    {
        return result.Outcome switch
        {
            BusinessSettingsOutcome.Success => Ok(result.Response),
            BusinessSettingsOutcome.ValidationFailed => BuildValidationProblem(result),
            BusinessSettingsOutcome.NotAuthenticated => BuildProblem(
                StatusCodes.Status401Unauthorized,
                "Unauthorized",
                result.ErrorDetail ?? "Authentication is required to access this resource."),
            BusinessSettingsOutcome.Forbidden => BuildProblem(
                StatusCodes.Status403Forbidden,
                "Forbidden",
                result.ErrorDetail ?? "You do not have permission to manage settings for this business."),
            BusinessSettingsOutcome.NotFound => BuildProblem(
                StatusCodes.Status404NotFound,
                "Not Found",
                result.ErrorDetail ?? "The requested business could not be found."),
            _ => BuildProblem(
                StatusCodes.Status500InternalServerError,
                "Internal Server Error",
                "An unexpected error occurred while processing business settings."),
        };
    }

    private IActionResult BuildValidationProblem(BusinessSettingsOperationResult result)
    {
        if (result.ValidationErrors is not null)
        {
            foreach (var (field, messages) in result.ValidationErrors)
            {
                foreach (var message in messages)
                {
                    ModelState.AddModelError(field, message);
                }
            }
        }

        return ValidationProblem(
            detail: result.ErrorDetail ?? "Please correct the highlighted fields and try again.",
            instance: HttpContext.Request.Path,
            statusCode: StatusCodes.Status400BadRequest,
            title: "One or more validation errors occurred.",
            type: "https://httpstatuses.com/400",
            modelStateDictionary: ModelState);
    }

    private ObjectResult BuildProblem(int statusCode, string title, string detail)
    {
        var problem = new ProblemDetails
        {
            Type = $"https://httpstatuses.com/{statusCode}",
            Title = title,
            Status = statusCode,
            Detail = detail,
            Instance = HttpContext.Request.Path,
        };

        problem.Extensions["traceId"] =
            Activity.Current?.Id ?? HttpContext.TraceIdentifier;

        return new ObjectResult(problem) { StatusCode = statusCode };
    }
}
