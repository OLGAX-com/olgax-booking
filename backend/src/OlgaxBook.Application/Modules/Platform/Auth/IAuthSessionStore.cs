namespace OlgaxBook.Application.Modules.Platform.Auth;

/// <summary>
/// Snapshot of a persisted refresh-token record used during token rotation and revocation.
/// </summary>
public sealed record StoredRefreshToken(
    Guid Id,
    Guid UserId,
    Guid TokenFamilyId,
    DateTimeOffset ExpiresAtUtc,
    DateTimeOffset? RevokedAtUtc,
    Guid? ReplacedByTokenId);

/// <summary>
/// Persistence abstraction for credential verification, refresh-token session storage,
/// rotation/revocation, and authenticated user profile lookup.
/// </summary>
public interface IAuthSessionStore
{
    /// <summary>
    /// Verifies email and password hash. Returns <see langword="null"/> when the account
    /// does not exist or the password does not match (never leaks which failed).
    /// </summary>
    Task<UserResponse?> VerifyCredentialsAsync(
        string normalizedEmail,
        string password,
        CancellationToken cancellationToken = default);

    Task StoreRefreshTokenAsync(
        Guid userId,
        Guid tokenFamilyId,
        string tokenHash,
        DateTimeOffset expiresAtUtc,
        CancellationToken cancellationToken = default);

    Task<StoredRefreshToken?> GetRefreshTokenByHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default);

    Task<bool> RotateRefreshTokenAsync(
        Guid currentTokenId,
        Guid userId,
        Guid tokenFamilyId,
        string newTokenHash,
        DateTimeOffset newExpiresAtUtc,
        DateTimeOffset rotatedAtUtc,
        CancellationToken cancellationToken = default);

    Task RevokeTokenFamilyAsync(
        Guid tokenFamilyId,
        DateTimeOffset revokedAtUtc,
        CancellationToken cancellationToken = default);

    Task<UserResponse?> GetUserByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
