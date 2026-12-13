using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

using OlgaxBook.API.Configuration;
using OlgaxBook.Application.Modules.Platform.Auth;

namespace OlgaxBook.API.Controllers.Platform;

[ApiController]
[Route("api/v1/auth")]
[EnableRateLimiting(RateLimitingSettings.AuthPolicyName)]
public sealed class AuthController : ControllerBase
{
    private readonly IRegisterUserHandler _registerUserHandler;

    public AuthController(IRegisterUserHandler registerUserHandler)
    {
        _registerUserHandler = registerUserHandler;
    }

    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<UserResponse>> Register(
        [FromBody] RegisterUserRequest request,
        CancellationToken cancellationToken)
    {
        var user = await _registerUserHandler.HandleAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, user);
    }
}
