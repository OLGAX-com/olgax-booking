using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using OlgaxBook.API.Filters;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Modules.ResourceManagement.Staff;

namespace OlgaxBook.API.Controllers.ResourceManagement;

[ApiController]
[Route("api/v1/businesses/{businessId:guid}/staff")]
[Authorize]
public sealed class StaffController : ControllerBase
{
    private readonly IStaffService _staffService;

    public StaffController(IStaffService staffService)
    {
        _staffService = staffService;
    }

    [HttpGet]
    [RequireBusinessPermission(BusinessPermissions.BusinessAccess)]
    [ProducesResponseType(typeof(PagedResponse<StaffMemberResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResponse<StaffMemberResponse>>> List(
        Guid businessId,
        [FromQuery] ListStaffQuery query,
        CancellationToken cancellationToken)
    {
        var page = await _staffService.ListAsync(businessId, query, cancellationToken);
        return Ok(page);
    }

    [HttpGet("{staffMemberId:guid}")]
    [RequireBusinessPermission(BusinessPermissions.BusinessAccess)]
    [ProducesResponseType(typeof(StaffMemberResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StaffMemberResponse>> GetById(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken)
    {
        var staff = await _staffService.GetByIdAsync(businessId, staffMemberId, cancellationToken);
        return Ok(staff);
    }

    [HttpPost]
    [RequireBusinessPermission(BusinessPermissions.CatalogManage)]
    [ProducesResponseType(typeof(StaffMemberResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StaffMemberResponse>> Create(
        Guid businessId,
        [FromBody] CreateStaffMemberRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _staffService.CreateAsync(businessId, request, cancellationToken);
        return Created(
            $"/api/v1/businesses/{businessId}/staff/{created.Id}",
            created);
    }

    [HttpPut("{staffMemberId:guid}")]
    [RequireBusinessPermission(BusinessPermissions.CatalogManage)]
    [ProducesResponseType(typeof(StaffMemberResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StaffMemberResponse>> Update(
        Guid businessId,
        Guid staffMemberId,
        [FromBody] UpdateStaffMemberRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _staffService.UpdateAsync(
            businessId,
            staffMemberId,
            request,
            cancellationToken);
        return Ok(updated);
    }

    [HttpPatch("{staffMemberId:guid}/status")]
    [RequireBusinessPermission(BusinessPermissions.CatalogManage)]
    [ProducesResponseType(typeof(StaffMemberResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StaffMemberResponse>> UpdateStatus(
        Guid businessId,
        Guid staffMemberId,
        [FromBody] UpdateStaffStatusRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _staffService.UpdateStatusAsync(
            businessId,
            staffMemberId,
            request,
            cancellationToken);
        return Ok(updated);
    }

    [HttpDelete("{staffMemberId:guid}")]
    [RequireBusinessPermission(BusinessPermissions.CatalogManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken)
    {
        await _staffService.DeleteAsync(businessId, staffMemberId, cancellationToken);
        return NoContent();
    }
}
