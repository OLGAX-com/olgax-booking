using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

using OlgaxBook.API.Configuration;
using OlgaxBook.Application.Modules.Platform.Auth;

namespace OlgaxBook.API.Services;

/// <summary>
/// Issues short-lived HMAC-SHA256 JWT Bearer access tokens using the validated
/// <see cref="JwtSettings"/> configuration.
/// </summary>
public sealed class JwtAccessTokenGenerator : IAccessTokenGenerator
{
    private readonly JwtSettings _settings;
    private readonly SigningCredentials _signingCredentials;

    public JwtAccessTokenGenerator(IOptions<JwtSettings> options)
    {
        _settings = options.Value;
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.SigningKey));
        _signingCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
    }

    public int RefreshTokenLifetimeDays => _settings.RefreshTokenDays;

    public GeneratedAccessToken GenerateAccessToken(Guid userId, string email)
    {
        var utcNow = DateTime.UtcNow;
        var expiresAtUtc = utcNow.AddMinutes(_settings.AccessTokenMinutes);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, email),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var token = new JwtSecurityToken(
            issuer: _settings.Issuer,
            audience: _settings.Audience,
            claims: claims,
            notBefore: utcNow,
            expires: expiresAtUtc,
            signingCredentials: _signingCredentials);

        var encodedToken = new JwtSecurityTokenHandler().WriteToken(token);
        return new GeneratedAccessToken(encodedToken, new DateTimeOffset(expiresAtUtc, TimeSpan.Zero));
    }
}
