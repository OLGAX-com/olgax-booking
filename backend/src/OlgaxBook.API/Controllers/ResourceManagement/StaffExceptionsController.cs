using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using OlgaxBook.API.Filters;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Modules.ResourceManagement.StaffExceptions;

namespace OlgaxBook.API.Controllers.ResourceManagement;

[ApiController]
[Route("api/v1/businesses/{businessId:guid}/staff/{staffMemberId:guid}/exceptions")]
[Authorize]
public sealed class StaffExceptionsController : ControllerBase
{
    private readonly IStaffExceptionService _exceptionService;

    public StaffExceptionsController(IStaffExceptionService exceptionService)
    {
        _exceptionService = exceptionService;
    }

    [HttpGet]
    [RequireBusinessPermission(BusinessPermissions.BusinessAccess)]
    [ProducesResponseType(typeof(IReadOnlyList<StaffExceptionResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<StaffExceptionResponse>>> List(
        Guid businessId,
        Guid staffMemberId,
        [FromQuery] ListStaffExceptionsQuery query,
        CancellationToken cancellationToken)
    {
        var exceptions = await _exceptionService.ListAsync(
            businessId,
            staffMemberId,
            query,
            cancellationToken);
        return Ok(exceptions);
    }

    [HttpPost]
    [RequireBusinessPermission(BusinessPermissions.CatalogManage)]
    [ProducesResponseType(typeof(StaffExceptionResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StaffExceptionResponse>> Create(
        Guid businessId,
        Guid staffMemberId,
        [FromBody] CreateStaffExceptionRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _exceptionService.CreateAsync(
            businessId,
            staffMemberId,
            request,
            cancellationToken);

        return Created(
            $"/api/v1/businesses/{businessId}/staff/{staffMemberId}/exceptions/{created.Id}",
            created);
    }

    [HttpDelete("{exceptionId:guid}")]
    [RequireBusinessPermission(BusinessPermissions.CatalogManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(
        Guid businessId,
        Guid staffMemberId,
        Guid exceptionId,
        CancellationToken cancellationToken)
    {
        await _exceptionService.DeleteAsync(
            businessId,
            staffMemberId,
            exceptionId,
            cancellationToken);
        return NoContent();
    }
}
