using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OlgaxBook.API.Filters;
using OlgaxBook.Application.BusinessManagement.AuditLogs.Abstractions;
using OlgaxBook.Application.BusinessManagement.AuditLogs.Contracts;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Contracts;

namespace OlgaxBook.API.Controllers.BusinessManagement;

[ApiController]
[Route("api/v1/businesses/{businessId:guid}/audit-logs")]
[Authorize]
[RequireBusinessPermission(BusinessPermissions.BusinessManage)]
public sealed class BusinessAuditLogsController : ControllerBase
{
    private readonly IAuditLogService _auditLogService;

    public BusinessAuditLogsController(IAuditLogService auditLogService)
    {
        _auditLogService = auditLogService;
    }

    /// <summary>
    /// Returns a read-only, paginated, filterable stream of business audit logs (<c>M5-F06</c>).
    /// Restricted strictly to <c>Owner</c> and <c>Admin</c> roles (<c>D2</c>).
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResponse<BusinessAuditLogItemDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResponse<BusinessAuditLogItemDto>>> List(
        Guid businessId,
        [FromQuery] AuditLogQueryRequest query,
        CancellationToken cancellationToken)
    {
        var response = await _auditLogService.GetAuditLogsAsync(
            businessId,
            query,
            cancellationToken);

        return Ok(response);
    }
}
