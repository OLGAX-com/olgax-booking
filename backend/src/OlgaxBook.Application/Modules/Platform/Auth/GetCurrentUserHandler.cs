using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;

namespace OlgaxBook.Application.Modules.Platform.Auth;

public interface IGetCurrentUserHandler
{
    Task<UserResponse> HandleAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Returns the authenticated caller's <see cref="UserResponse"/> strictly from
/// <see cref="ICurrentUser"/> claims, rejecting inactive/suspended users (403).
/// </summary>
public sealed class GetCurrentUserHandler : IGetCurrentUserHandler
{
    private const string AccountSuspendedMessage = "Your account is suspended or inactive.";
    private const string AccountSuspendedCode = "ACCOUNT_SUSPENDED";

    private readonly ICurrentUser _currentUser;
    private readonly IAuthSessionStore _sessionStore;

    public GetCurrentUserHandler(
        ICurrentUser currentUser,
        IAuthSessionStore sessionStore)
    {
        _currentUser = currentUser;
        _sessionStore = sessionStore;
    }

    public async Task<UserResponse> HandleAsync(CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
        {
            throw new UnauthorizedAppException();
        }

        var user = await _sessionStore.GetUserByIdAsync(
            _currentUser.UserId.Value,
            cancellationToken);

        if (user is null)
        {
            throw new UnauthorizedAppException();
        }

        if (!user.IsActive)
        {
            throw new ForbiddenException(AccountSuspendedMessage, AccountSuspendedCode);
        }

        return user;
    }
}
