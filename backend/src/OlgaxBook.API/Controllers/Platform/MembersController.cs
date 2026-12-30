using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.API.Controllers.Platform;

[ApiController]
[Authorize]
[Route("api/v1/businesses/{businessId:guid}/members")]
public sealed class MembersController(IBusinessMembers members) : ControllerBase
{
    [HttpGet]
    public Task<PagedResponse<BusinessMemberResponse>> List(
        Guid businessId, [FromQuery] PaginationQuery query, CancellationToken ct)
        => members.ListAsync(businessId, query, ct);

    [HttpPatch("{membershipId:guid}")]
    public Task<BusinessMemberResponse> Update(
        Guid businessId, Guid membershipId, [FromBody] UpdateMemberRequest request, CancellationToken ct)
        => members.UpdateAsync(businessId, membershipId, request, ct);

    [HttpDelete("{membershipId:guid}")]
    public async Task<IActionResult> Revoke(Guid businessId, Guid membershipId, CancellationToken ct)
    {
        await members.UpdateAsync(businessId, membershipId,
            new UpdateMemberRequest(Status: BusinessMembershipStatus.Revoked), ct);
        return NoContent();
    }
}
