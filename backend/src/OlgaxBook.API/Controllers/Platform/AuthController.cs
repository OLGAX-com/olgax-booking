using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

using OlgaxBook.API.Configuration;
using OlgaxBook.Application.Common.Exceptions;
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
    private readonly IRefreshSessionHandler _refreshSessionHandler;
    private readonly ILogoutHandler _logoutHandler;
    private readonly IGetCurrentUserHandler _getCurrentUserHandler;
    private readonly IEmailVerificationService _emailVerificationService;
    private readonly IHostEnvironment _hostEnvironment;

    public AuthController(
        IRegisterUserHandler registerUserHandler,
        ILoginHandler loginHandler,
        IRefreshSessionHandler refreshSessionHandler,
        ILogoutHandler logoutHandler,
        IGetCurrentUserHandler getCurrentUserHandler,
        IEmailVerificationService emailVerificationService,
        IHostEnvironment hostEnvironment)
    {
        _registerUserHandler = registerUserHandler;
        _loginHandler = loginHandler;
        _refreshSessionHandler = refreshSessionHandler;
        _logoutHandler = logoutHandler;
        _getCurrentUserHandler = getCurrentUserHandler;
        _emailVerificationService = emailVerificationService;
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

    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<LoginResponse>> Refresh(CancellationToken cancellationToken)
    {
        Request.Cookies.TryGetValue(RefreshTokenCookieName, out var rawRefreshToken);

        try
        {
            var result = await _refreshSessionHandler.HandleAsync(rawRefreshToken, cancellationToken);

            Response.Cookies.Append(
                RefreshTokenCookieName,
                result.RefreshToken,
                BuildRefreshCookieOptions(result.RefreshTokenExpiresAtUtc));

            return Ok(result.Response);
        }
        catch (AppException ex) when (ex is UnauthorizedAppException or ForbiddenException)
        {
            DeleteRefreshCookie();

            var statusCode = ex is ForbiddenException
                ? StatusCodes.Status403Forbidden
                : StatusCodes.Status401Unauthorized;
            var title = ex is ForbiddenException ? "Forbidden" : "Unauthorized";

            var problemDetails = ProblemDetailsFactory.CreateProblemDetails(
                HttpContext,
                statusCode: statusCode,
                title: title,
                detail: ex.Message);

            if (!string.IsNullOrWhiteSpace(ex.ErrorCode))
            {
                problemDetails.Extensions["code"] = ex.ErrorCode;
            }

            return new ObjectResult(problemDetails)
            {
                StatusCode = statusCode,
                ContentTypes = { "application/problem+json" }
            };
        }
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        Request.Cookies.TryGetValue(RefreshTokenCookieName, out var rawRefreshToken);

        await _logoutHandler.HandleAsync(rawRefreshToken, cancellationToken);
        DeleteRefreshCookie();

        return NoContent();
    }

    [HttpPost("verify-email")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(EmailVerificationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<EmailVerificationResponse>> VerifyEmail(
        [FromBody] VerifyEmailRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _emailVerificationService.VerifyAsync(request, cancellationToken);
        return Ok(result);
    }

    [HttpPost("resend-verification")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ResendVerificationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<ResendVerificationResponse>> ResendVerification(
        [FromBody] ResendVerificationRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _emailVerificationService.ResendAsync(request, cancellationToken);
        return Ok(result);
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

    private void DeleteRefreshCookie()
        => Response.Cookies.Delete(
            RefreshTokenCookieName,
            BuildRefreshCookieOptions(expiresAtUtc: null));

    private CookieOptions BuildRefreshCookieOptions(DateTimeOffset? expiresAtUtc)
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
