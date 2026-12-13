namespace OlgaxBook.Application.Modules.Platform.Auth;

/// <summary>
/// Persistence abstraction for registering new global user accounts with salted
/// cryptographic password hashing.
/// </summary>
public interface IUserRegistrationStore
{
    Task<UserResponse> RegisterAsync(
        string fullName,
        string normalizedEmail,
        string password,
        CancellationToken cancellationToken = default);
}
