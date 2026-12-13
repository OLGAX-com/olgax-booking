namespace OlgaxBook.Application.Modules.Platform.Auth;

/// <summary>
/// Public registration payload for creating a global Olgax Book user account.
/// </summary>
public sealed record RegisterUserRequest(
    string FullName,
    string Email,
    string Password);
