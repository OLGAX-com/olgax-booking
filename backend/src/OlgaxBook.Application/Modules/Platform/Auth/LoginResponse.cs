namespace OlgaxBook.Application.Modules.Platform.Auth;

/// <summary>
/// JSON response returned on successful login. Contains the short-lived JWT Bearer
/// access token (stored in frontend memory) and safe user profile. Refresh tokens are
/// never returned in JSON and are delivered solely via HttpOnly cookie per D1.
/// </summary>
public sealed record LoginResponse(
    string AccessToken,
    DateTimeOffset ExpiresAtUtc,
    UserResponse User);

/// <summary>
/// Internal application result carrying both the JSON <see cref="LoginResponse"/> and
/// the opaque refresh token metadata so the API controller can set the HttpOnly cookie.
/// </summary>
public sealed record LoginResult(
    LoginResponse Response,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAtUtc);
