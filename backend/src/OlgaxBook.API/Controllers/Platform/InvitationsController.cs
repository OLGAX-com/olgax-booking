using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

using OlgaxBook.API.Configuration;
using OlgaxBook.Application.Modules.Platform.Businesses;

namespace OlgaxBook.API.Controllers.Platform;

[ApiController]
[EnableRateLimiting(RateLimitingSettings.AuthPolicyName)]
public sealed class InvitationsController(IInvitationService service) : ControllerBase
{
    [Authorize]
    [HttpPost("api/v1/businesses/{businessId:guid}/members/invitations")]
    public async Task<ActionResult<InvitationResponse>> Invite(
        Guid businessId, InviteMemberRequest request, CancellationToken ct)
        => StatusCode(StatusCodes.Status201Created, await service.InviteAsync(businessId, request, ct));

    [AllowAnonymous]
    [HttpPost("api/v1/invitations/preview")]
    public Task<InvitationPreview> Preview(PreviewInvitationRequest request, CancellationToken ct)
        => service.PreviewAsync(request, ct);

    [AllowAnonymous]
    [HttpPost("api/v1/invitations/accept")]
    public Task<AcceptedInvitation> Accept(AcceptInvitationRequest request, CancellationToken ct)
        => service.AcceptAsync(request, ct);
}
