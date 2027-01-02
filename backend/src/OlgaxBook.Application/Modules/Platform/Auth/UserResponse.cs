namespace OlgaxBook.Application.Modules.Platform.Auth;

/// <summary>
/// Safe user representation returned by registration and identity endpoints.
/// Intentionally omits PasswordHash and internal Identity security stamps.
/// </summary>
public sealed record UserResponse(
    Guid Id,
    string FullName,
    string Email,
    bool IsActive,
    DateTimeOffset CreatedAtUtc,
    bool EmailConfirmed = false);
