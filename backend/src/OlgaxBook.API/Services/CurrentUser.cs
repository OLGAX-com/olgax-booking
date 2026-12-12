using System.Security.Claims;

using OlgaxBook.Application.Common.Interfaces;

namespace OlgaxBook.API.Services;

public sealed class CurrentUser : ICurrentUser
{
    private const string SubjectClaimType = "sub";
    private const string EmailClaimType = "email";

    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUser(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ClaimsPrincipal? Principal => _httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated =>
        Principal?.Identity?.IsAuthenticated == true;

    public Guid? UserId
    {
        get
        {
            if (!IsAuthenticated)
            {
                return null;
            }

            var rawUserId =
                Principal?.FindFirstValue(SubjectClaimType)
                ?? Principal?.FindFirstValue(ClaimTypes.NameIdentifier);

            return Guid.TryParse(rawUserId, out var userId) ? userId : null;
        }
    }

    public string? Email
    {
        get
        {
            if (!IsAuthenticated)
            {
                return null;
            }

            return Principal?.FindFirstValue(EmailClaimType)
                ?? Principal?.FindFirstValue(ClaimTypes.Email);
        }
    }
}
