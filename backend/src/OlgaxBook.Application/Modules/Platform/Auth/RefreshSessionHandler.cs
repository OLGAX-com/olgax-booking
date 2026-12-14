using OlgaxBook.Application.Common.Exceptions;

namespace OlgaxBook.Application.Modules.Platform.Auth;

public interface IRefreshSessionHandler
{
    Task<LoginResult> HandleAsync(
        string? rawRefreshToken,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Validates an incoming refresh token cookie, detects token reuse and revokes the entire
/// token family on replay (per architecture decision D1), enforces account active status,
/// and atomically rotates the refresh token while issuing a new 15-minute JWT.
/// </summary>
public sealed class RefreshSessionHandler : IRefreshSessionHandler
{
    private const string InvalidRefreshTokenMessage = "Refresh token is missing or invalid.";
    private const string InvalidRefreshTokenCode = "INVALID_REFRESH_TOKEN";
    private const string ExpiredRefreshTokenMessage = "Refresh token has expired.";
    private const string ExpiredRefreshTokenCode = "REFRESH_TOKEN_EXPIRED";
    private const string ReusedRefreshTokenMessage = "Refresh token has already been used or revoked.";
    private const string ReusedRefreshTokenCode = "REFRESH_TOKEN_REUSED";
    private const string AccountSuspendedMessage = "Your account is suspended or inactive.";
    private const string AccountSuspendedCode = "ACCOUNT_SUSPENDED";

    private readonly IAuthSessionStore _sessionStore;
    private readonly IAccessTokenGenerator _tokenGenerator;

    public RefreshSessionHandler(
        IAuthSessionStore sessionStore,
        IAccessTokenGenerator tokenGenerator)
    {
        _sessionStore = sessionStore;
        _tokenGenerator = tokenGenerator;
    }

    public async Task<LoginResult> HandleAsync(
        string? rawRefreshToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawRefreshToken))
        {
            throw new UnauthorizedAppException(InvalidRefreshTokenMessage, InvalidRefreshTokenCode);
        }

        var tokenHash = LoginHandler.ComputeSha256Hex(rawRefreshToken.Trim());
        var storedToken = await _sessionStore.GetRefreshTokenByHashAsync(tokenHash, cancellationToken);

        if (storedToken is null)
        {
            throw new UnauthorizedAppException(InvalidRefreshTokenMessage, InvalidRefreshTokenCode);
        }

        var utcNow = DateTimeOffset.UtcNow;

        // Reuse detection: presenting a previously rotated or revoked token compromises the whole family.
        if (storedToken.RevokedAtUtc is not null || storedToken.ReplacedByTokenId is not null)
        {
            await _sessionStore.RevokeTokenFamilyAsync(
                storedToken.TokenFamilyId,
                utcNow,
                cancellationToken);

            throw new UnauthorizedAppException(ReusedRefreshTokenMessage, ReusedRefreshTokenCode);
        }

        if (storedToken.ExpiresAtUtc <= utcNow)
        {
            throw new UnauthorizedAppException(ExpiredRefreshTokenMessage, ExpiredRefreshTokenCode);
        }

        var user = await _sessionStore.GetUserByIdAsync(storedToken.UserId, cancellationToken);
        if (user is null)
        {
            await _sessionStore.RevokeTokenFamilyAsync(
                storedToken.TokenFamilyId,
                utcNow,
                cancellationToken);

            throw new UnauthorizedAppException(InvalidRefreshTokenMessage, InvalidRefreshTokenCode);
        }

        if (!user.IsActive)
        {
            await _sessionStore.RevokeTokenFamilyAsync(
                storedToken.TokenFamilyId,
                utcNow,
                cancellationToken);

            throw new ForbiddenException(AccountSuspendedMessage, AccountSuspendedCode);
        }

        var newRawRefreshToken = LoginHandler.GenerateSecureRefreshToken();
        var newTokenHash = LoginHandler.ComputeSha256Hex(newRawRefreshToken);
        var newExpiresAtUtc = utcNow.AddDays(_tokenGenerator.RefreshTokenLifetimeDays);

        var rotated = await _sessionStore.RotateRefreshTokenAsync(
            storedToken.Id,
            user.Id,
            storedToken.TokenFamilyId,
            newTokenHash,
            newExpiresAtUtc,
            utcNow,
            cancellationToken);

        if (!rotated)
        {
            await _sessionStore.RevokeTokenFamilyAsync(
                storedToken.TokenFamilyId,
                utcNow,
                cancellationToken);

            throw new UnauthorizedAppException(ReusedRefreshTokenMessage, ReusedRefreshTokenCode);
        }

        var accessToken = _tokenGenerator.GenerateAccessToken(user.Id, user.Email);

        return new LoginResult(
            new LoginResponse(accessToken.Token, accessToken.ExpiresAtUtc, user),
            newRawRefreshToken,
            newExpiresAtUtc);
    }
}
