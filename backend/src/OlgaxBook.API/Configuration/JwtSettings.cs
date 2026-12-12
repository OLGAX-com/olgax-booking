using System.Text;

namespace OlgaxBook.API.Configuration;

public sealed class JwtSettings
{
    public const string SectionName = "Jwt";
    public const int MinimumSigningKeyBytes = 32;

    public string Issuer { get; init; } = "OlgaxBook.API";
    public string Audience { get; init; } = "OlgaxBook.Web";
    public string SigningKey { get; init; } = string.Empty;
    public int AccessTokenMinutes { get; init; } = 15;
    public int RefreshTokenDays { get; init; } = 7;

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Issuer))
        {
            throw new InvalidOperationException(
                "Jwt:Issuer must be configured and non-empty.");
        }

        if (string.IsNullOrWhiteSpace(Audience))
        {
            throw new InvalidOperationException(
                "Jwt:Audience must be configured and non-empty.");
        }

        if (string.IsNullOrWhiteSpace(SigningKey))
        {
            throw new InvalidOperationException(
                "Jwt:SigningKey is missing. Configure it via 'dotnet user-secrets set \"Jwt:SigningKey\" \"<32+ byte secret>\"' in Development or the 'Jwt__SigningKey' environment variable.");
        }

        if (Encoding.UTF8.GetByteCount(SigningKey) < MinimumSigningKeyBytes)
        {
            throw new InvalidOperationException(
                $"Jwt:SigningKey must be at least {MinimumSigningKeyBytes} bytes (256 bits) for HMAC-SHA256 signing.");
        }

        if (AccessTokenMinutes < 1)
        {
            throw new InvalidOperationException(
                "Jwt:AccessTokenMinutes must be at least 1.");
        }

        if (RefreshTokenDays < 1)
        {
            throw new InvalidOperationException(
                "Jwt:RefreshTokenDays must be at least 1.");
        }
    }
}
