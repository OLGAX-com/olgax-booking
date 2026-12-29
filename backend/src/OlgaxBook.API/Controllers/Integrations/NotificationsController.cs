using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using OlgaxBook.API.Filters;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Modules.Integrations.Notifications;

namespace OlgaxBook.API.Controllers.Integrations;

[ApiController]
[Route("api/v1/businesses/{businessId:guid}/notifications")]
[Authorize]
[RequireBusinessPermission(BusinessPermissions.BusinessAccess)]
public sealed class NotificationsController : ControllerBase
{
    private readonly INotificationService _notificationService;

    public NotificationsController(INotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResponse<NotificationResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagedResponse<NotificationResponse>>> List(
        Guid businessId,
        [FromQuery] ListNotificationsQuery query,
        CancellationToken cancellationToken)
    {
        var page = await _notificationService.ListAsync(
            businessId,
            query,
            cancellationToken);

        return Ok(page);
    }

    [HttpPost("{notificationId:guid}/resend")]
    [ProducesResponseType(typeof(NotificationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<NotificationResponse>> Resend(
        Guid businessId,
        Guid notificationId,
        CancellationToken cancellationToken)
    {
        var updated = await _notificationService.ResendAsync(
            businessId,
            notificationId,
            cancellationToken);

        return Ok(updated);
    }
}
