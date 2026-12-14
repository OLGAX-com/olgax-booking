namespace OlgaxBook.Application.Modules.Platform.Auth;

public interface ILogoutHandler
{
    Task HandleAsync(
        string? rawRefreshToken,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Revokes the persisted refresh-token session family associated with an incoming
/// refresh cookie (if present and recognized). Idempotent so repeated logouts succeed cleanly.
/// </summary>
public sealed class LogoutHandler : ILogoutHandler
{
    private readonly IAuthSessionStore _sessionStore;

    public LogoutHandler(IAuthSessionStore sessionStore)
    {
        _sessionStore = sessionStore;
    }

    public async Task HandleAsync(
        string? rawRefreshToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            return;
        }

        var tokenHash = LoginHandler.ComputeSha256Hex(rawRefreshToken.Trim());
        var storedToken = await _sessionStore.GetRefreshTokenByHashAsync(tokenHash, cancellationToken);

        if (storedToken is null)
        {
            return;
        }

        await _sessionStore.RevokeTokenFamilyAsync(
            storedToken.TokenFamilyId,
            DateTimeOffset.UtcNow,
            cancellationToken);
    }
}
