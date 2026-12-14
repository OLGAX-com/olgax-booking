namespace OlgaxBook.Application.Modules.Platform.Auth;

public sealed record GeneratedAccessToken(
    string Token,
    DateTimeOffset ExpiresAtUtc);

/// <summary>
/// Signs short-lived JWT Bearer access tokens for authenticated Olgax Book users (D1).
/// </summary>
public interface IAccessTokenGenerator
{
    int RefreshTokenLifetimeDays { get; }

    GeneratedAccessToken GenerateAccessToken(Guid userId, string email);
}
