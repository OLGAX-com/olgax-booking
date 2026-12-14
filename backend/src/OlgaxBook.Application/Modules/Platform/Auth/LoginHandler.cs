using System.Security.Cryptography;
using System.Text;

using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Validation;

namespace OlgaxBook.Application.Modules.Platform.Auth;

public interface ILoginHandler
{
    Task<LoginResult> HandleAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Verifies user credentials, rejects inactive/suspended accounts (403), issues a
/// short-lived JWT access token, and persists a SHA-256 hashed refresh token per D1.
/// </summary>
public sealed class LoginHandler : ILoginHandler
{
    private const string InvalidCredentialsMessage = "Invalid email or password.";
    private const string InvalidCredentialsCode = "INVALID_CREDENTIALS";
    private const string AccountSuspendedMessage = "Your account is suspended or inactive.";
    private const string AccountSuspendedCode = "ACCOUNT_SUSPENDED";

    private readonly IAuthSessionStore _sessionStore;
    private readonly IAccessTokenGenerator _tokenGenerator;

    public LoginHandler(
        IAuthSessionStore sessionStore,
        IAccessTokenGenerator tokenGenerator)
    {
        _sessionStore = sessionStore;
        _tokenGenerator = tokenGenerator;
    }

    public async Task<LoginResult> HandleAsync(
        LoginRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            throw AppValidationException.ForField("request", "Request body is required.");
        }

        var errors = new ValidationErrorBuilder();

        if (string.IsNullOrWhiteSpace(request.Email))
        {
            errors.Add("email", "Email address is required.");
        }

        if (string.IsNullOrWhiteSpace(request.Password))
        {
            errors.Add("password", "Password is required.");
        }

        errors.ThrowIfHasErrors();

        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var user = await _sessionStore.VerifyCredentialsAsync(
            normalizedEmail,
            request.Password,
            cancellationToken);

        if (user is null)
        {
            throw new UnauthorizedAppException(InvalidCredentialsMessage, InvalidCredentialsCode);
        }

        if (!user.IsActive)
        {
            throw new ForbiddenException(AccountSuspendedMessage, AccountSuspendedCode);
        }

        var accessToken = _tokenGenerator.GenerateAccessToken(user.Id, user.Email);
        var rawRefreshToken = GenerateSecureRefreshToken();
        var refreshTokenHash = ComputeSha256Hex(rawRefreshToken);
        var refreshExpiresAtUtc = DateTimeOffset.UtcNow.AddDays(_tokenGenerator.RefreshTokenLifetimeDays);

        await _sessionStore.StoreRefreshTokenAsync(
            user.Id,
            Guid.NewGuid(),
            refreshTokenHash,
            refreshExpiresAtUtc,
            cancellationToken);

        return new LoginResult(
            new LoginResponse(accessToken.Token, accessToken.ExpiresAtUtc, user),
            rawRefreshToken,
            refreshExpiresAtUtc);
    }

    public static string ComputeSha256Hex(string rawToken)
    {
        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexStringLower(hashBytes);
    }

    private static string GenerateSecureRefreshToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(64);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }
}
