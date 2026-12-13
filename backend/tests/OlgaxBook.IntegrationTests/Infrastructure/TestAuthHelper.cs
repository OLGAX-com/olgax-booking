using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;

using Microsoft.IdentityModel.Tokens;

namespace OlgaxBook.IntegrationTests.Infrastructure;

/// <summary>
/// Generates signed JWT Bearer tokens and authenticated <see cref="HttpClient"/> instances
/// matching <see cref="ApiTestFactory"/>'s JWT validation settings.
/// </summary>
public static class TestAuthHelper
{
    /// <summary>
    /// Creates an HMAC-SHA256 JWT containing standard <c>sub</c> and <c>email</c> claims
    /// recognized by <c>OlgaxBook.API</c>'s <c>JwtBearer</c> middleware and <c>CurrentUser</c>.
    /// </summary>
    public static string CreateBearerToken(
        Guid userId,
        string email,
        TimeSpan? lifetime = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);

        var signingKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(ApiTestFactory.TestSigningKey));
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);

        var now = DateTime.UtcNow;
        var expires = now.Add(lifetime ?? TimeSpan.FromMinutes(15));

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, email)
        };

        var token = new JwtSecurityToken(
            issuer: ApiTestFactory.TestIssuer,
            audience: ApiTestFactory.TestAudience,
            claims: claims,
            notBefore: now,
            expires: expires,
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    /// <summary>
    /// Creates an <see cref="HttpClient"/> configured with a signed Bearer token for
    /// the specified user identity.
    /// </summary>
    public static HttpClient CreateAuthenticatedClient(
        ApiTestFactory factory,
        Guid userId,
        string email)
    {
        ArgumentNullException.ThrowIfNull(factory);

        var client = factory.CreateClient();
        var token = CreateBearerToken(userId, email);
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        return client;
    }
}

/// <summary>
/// Represents an authenticated test actor for multi-tenant authorization integration tests.
/// </summary>
public sealed record TestActor(Guid UserId, string Email, string RoleLabel)
{
    public HttpClient CreateClient(ApiTestFactory factory)
        => TestAuthHelper.CreateAuthenticatedClient(factory, UserId, Email);
}

/// <summary>
/// Reusable two-business actor and tenant ID set for verifying D2 roles and D8
/// cross-business isolation in integration tests.
/// </summary>
public sealed record MultiBusinessTestScenario(
    Guid BusinessAId,
    Guid BusinessBId,
    TestActor OwnerA,
    TestActor AdminA,
    TestActor StaffA,
    TestActor OwnerB,
    TestActor Outsider)
{
    public static MultiBusinessTestScenario Create() => new(
        BusinessAId: Guid.NewGuid(),
        BusinessBId: Guid.NewGuid(),
        OwnerA: new TestActor(Guid.NewGuid(), "owner-a@olgax.test", "Owner"),
        AdminA: new TestActor(Guid.NewGuid(), "admin-a@olgax.test", "Admin"),
        StaffA: new TestActor(Guid.NewGuid(), "staff-a@olgax.test", "Staff"),
        OwnerB: new TestActor(Guid.NewGuid(), "owner-b@olgax.test", "Owner"),
        Outsider: new TestActor(Guid.NewGuid(), "outsider@olgax.test", "None"));
}
