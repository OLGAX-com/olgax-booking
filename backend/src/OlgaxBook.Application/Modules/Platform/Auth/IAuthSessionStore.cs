namespace OlgaxBook.Application.Modules.Platform.Auth;

/// <summary>
/// Persistence abstraction for credential verification, refresh-token session storage,
/// and authenticated user profile lookup.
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

    Task<UserResponse?> GetUserByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
