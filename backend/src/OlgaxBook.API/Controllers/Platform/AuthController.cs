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
    public const string RefreshTokenCookieName = "olgax_refresh_token";

    private readonly IRegisterUserHandler _registerUserHandler;
    private readonly ILoginHandler _loginHandler;
    private readonly IGetCurrentUserHandler _getCurrentUserHandler;
    private readonly IHostEnvironment _hostEnvironment;

    public AuthController(
        IRegisterUserHandler registerUserHandler,
        ILoginHandler loginHandler,
        IGetCurrentUserHandler getCurrentUserHandler,
        IHostEnvironment hostEnvironment)
    {
        _registerUserHandler = registerUserHandler;
        _loginHandler = loginHandler;
        _getCurrentUserHandler = getCurrentUserHandler;
        _hostEnvironment = hostEnvironment;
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

    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<LoginResponse>> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _loginHandler.HandleAsync(request, cancellationToken);

        Response.Cookies.Append(
            RefreshTokenCookieName,
            result.RefreshToken,
            BuildRefreshCookieOptions(result.RefreshTokenExpiresAtUtc));

        return Ok(result.Response);
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<UserResponse>> Me(CancellationToken cancellationToken)
    {
        var user = await _getCurrentUserHandler.HandleAsync(cancellationToken);
        return Ok(user);
    }

    private CookieOptions BuildRefreshCookieOptions(DateTimeOffset expiresAtUtc)
    {
        var requireSecureCookie = Request.IsHttps
            || (!_hostEnvironment.IsDevelopment() && !_hostEnvironment.IsEnvironment("Testing"));

        return new CookieOptions
        {
            HttpOnly = true,
            Secure = requireSecureCookie,
            SameSite = SameSiteMode.Lax,
            Path = "/api/v1/auth",
            Expires = expiresAtUtc
        };
    }
}
