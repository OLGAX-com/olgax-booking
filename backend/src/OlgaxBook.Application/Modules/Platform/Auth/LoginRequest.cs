namespace OlgaxBook.Application.Modules.Platform.Auth;

/// <summary>
/// Public credential login payload.
/// </summary>
public sealed record LoginRequest(
    string Email,
    string Password);
