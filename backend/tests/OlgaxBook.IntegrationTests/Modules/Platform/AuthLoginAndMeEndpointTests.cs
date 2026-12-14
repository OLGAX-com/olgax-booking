using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.Platform;

[Collection(PostgresTestCollection.Name)]
public sealed class AuthLoginAndMeEndpointTests : IAsyncLifetime
{
    private readonly PostgresTestFixture _fixture;

    public AuthLoginAndMeEndpointTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Login_WithValidCredentials_ReturnsJwt_SetsHttpOnlyCookie_StoresHashedRefreshToken_AndMeSucceeds()
    {
        using var client = _fixture.Factory.CreateClient();

        var registerResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterUserRequest("Nimal Perera", "nimal@olgax.test", "Password123"));
        Assert.Equal(HttpStatusCode.Created, registerResponse.StatusCode);

        var loginResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest("  NIMAL@olgax.test ", "Password123"));

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var rawBody = await loginResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("passwordHash", rawBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("refreshToken", rawBody, StringComparison.OrdinalIgnoreCase);

        var loginPayload = JsonSerializer.Deserialize<LoginResponse>(
            rawBody,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.NotNull(loginPayload);
        Assert.False(string.IsNullOrWhiteSpace(loginPayload.AccessToken));
        Assert.True(loginPayload.ExpiresAtUtc > DateTimeOffset.UtcNow);
        Assert.Equal("nimal@olgax.test", loginPayload.User.Email);

        Assert.True(loginResponse.Headers.TryGetValues("Set-Cookie", out var setCookies));
        var refreshCookieHeader = Assert.Single(
            setCookies,
            header => header.StartsWith("olgax_refresh_token=", StringComparison.Ordinal));
        Assert.Contains("httponly", refreshCookieHeader, StringComparison.OrdinalIgnoreCase);

        var rawCookieValue = refreshCookieHeader
            .Split(';')[0]
            .Substring("olgax_refresh_token=".Length);

        var storedToken = await _fixture.ExecuteDbContextAsync(db =>
            db.RefreshTokens.AsNoTracking().SingleOrDefaultAsync(t => t.UserId == loginPayload.User.Id));

        Assert.NotNull(storedToken);
        Assert.Null(storedToken.RevokedAt);
        Assert.NotEqual(rawCookieValue, storedToken.TokenHash);
        Assert.Equal(LoginHandler.ComputeSha256Hex(rawCookieValue), storedToken.TokenHash);

        using var authedClient = _fixture.Factory.CreateClient();
        authedClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", loginPayload.AccessToken);

        var meResponse = await authedClient.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);

        var me = await meResponse.Content.ReadFromJsonAsync<UserResponse>();
        Assert.NotNull(me);
        Assert.Equal(loginPayload.User.Id, me.Id);
        Assert.Equal("Nimal Perera", me.FullName);
        Assert.Equal("nimal@olgax.test", me.Email);
    }

    [Fact]
    public async Task Login_WithUnknownEmailOrWrongPassword_ReturnsGeneric401()
    {
        using var client = _fixture.Factory.CreateClient();

        await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterUserRequest("Nimal Perera", "nimal@olgax.test", "Password123"));

        var wrongPasswordResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest("nimal@olgax.test", "WrongPassword1"));

        var unknownEmailResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest("missing@olgax.test", "WrongPassword1"));

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPasswordResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmailResponse.StatusCode);

        using var doc1 = await JsonDocument.ParseAsync(await wrongPasswordResponse.Content.ReadAsStreamAsync());
        using var doc2 = await JsonDocument.ParseAsync(await unknownEmailResponse.Content.ReadAsStreamAsync());

        Assert.Equal("INVALID_CREDENTIALS", doc1.RootElement.GetProperty("code").GetString());
        Assert.Equal("INVALID_CREDENTIALS", doc2.RootElement.GetProperty("code").GetString());
        Assert.Equal(
            doc1.RootElement.GetProperty("detail").GetString(),
            doc2.RootElement.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Login_AndMe_ForSuspendedUser_Return403Forbidden()
    {
        using var client = _fixture.Factory.CreateClient();

        await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterUserRequest("Suspended User", "suspended@olgax.test", "Password123"));

        // Issue a valid JWT while active, then suspend the account in PostgreSQL
        var initialLogin = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest("suspended@olgax.test", "Password123"));
        var loginPayload = await initialLogin.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(loginPayload);

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.SingleAsync(u => u.Id == loginPayload.User.Id);
            user.IsActive = false;
            await db.SaveChangesAsync();
        });

        var suspendedLoginResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest("suspended@olgax.test", "Password123"));
        Assert.Equal(HttpStatusCode.Forbidden, suspendedLoginResponse.StatusCode);

        using var authedClient = _fixture.Factory.CreateClient();
        authedClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", loginPayload.AccessToken);

        var suspendedMeResponse = await authedClient.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.Forbidden, suspendedMeResponse.StatusCode);
    }

    [Fact]
    public async Task Me_WithoutToken_Returns401ProblemDetails()
    {
        using var client = _fixture.Factory.CreateClient();

        var response = await client.GetAsync("/api/v1/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
