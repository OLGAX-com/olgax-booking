using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

using OlgaxBook.API.Configuration;
using OlgaxBook.Application.Modules.Platform.Auth;

namespace OlgaxBook.API.Controllers.Platform;

[ApiController]
[Authorize]
[Route("api/v1/users/me")]
public sealed class UsersController(IGetCurrentUserHandler currentUser, ProfileHandler profile) : ControllerBase
{
    [HttpGet]
    public Task<UserResponse> Get(CancellationToken ct) => currentUser.HandleAsync(ct);

    [HttpPut]
    public Task<UserResponse> Update(UpdateProfileRequest request, CancellationToken ct)
        => profile.UpdateAsync(request, ct);

    [HttpPost("change-password")]
    [EnableRateLimiting(RateLimitingSettings.AuthPolicyName)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        await profile.ChangePasswordAsync(request, ct);
        Response.Cookies.Delete(AuthController.RefreshTokenCookieName, new CookieOptions { Path = "/api/v1/auth" });
        return NoContent();
    }
}
