using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using OlgaxBook.Application.Common.Interfaces;

namespace OlgaxBook.IntegrationTests.Infrastructure;

/// <summary>
/// Test-only protected endpoint registered exclusively inside <see cref="ApiTestFactory"/>
/// to verify JWT authentication middleware, <see cref="ICurrentUser"/> claim extraction,
/// and RFC 9457 401 ProblemDetails responses without modifying production API routes.
/// </summary>
[ApiController]
[Authorize]
[Route("_test/auth-probe")]
public sealed class AuthProbeController : ControllerBase
{
    private readonly ICurrentUser _currentUser;

    public AuthProbeController(ICurrentUser currentUser)
    {
        _currentUser = currentUser;
    }

    [HttpGet]
    public ActionResult<AuthProbeResponse> Get()
    {
        return Ok(new AuthProbeResponse(
            _currentUser.UserId,
            _currentUser.Email,
            _currentUser.IsAuthenticated));
    }
}

public sealed record AuthProbeResponse(
    Guid? UserId,
    string? Email,
    bool IsAuthenticated);
