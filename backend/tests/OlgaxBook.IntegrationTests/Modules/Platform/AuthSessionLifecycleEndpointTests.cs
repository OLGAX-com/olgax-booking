using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.Platform;

[Collection(PostgresTestCollection.Name)]
public sealed class AuthSessionLifecycleEndpointTests : IAsyncLifetime
{
    private readonly PostgresTestFixture _fixture;

    public AuthSessionLifecycleEndpointTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Refresh_WithValidCookie_RotatesRefreshTokenAtomicallyAndIssuesUsableJwt()
    {
        using var client = CreateNoCookieClient();
        var (loginPayload, originalRefreshCookie) = await RegisterAndLoginAsync(client, "refresh-user@olgax.test");

        using var refreshRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        refreshRequest.Headers.Add("Cookie", $"olgax_refresh_token={originalRefreshCookie}");

        var refreshResponse = await client.SendAsync(refreshRequest);
        Assert.Equal(HttpStatusCode.OK, refreshResponse.StatusCode);

        var refreshed = await refreshResponse.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(refreshed);
        Assert.False(string.IsNullOrWhiteSpace(refreshed.AccessToken));
        Assert.Equal(loginPayload.User.Id, refreshed.User.Id);

        var rotatedCookie = ExtractRefreshTokenCookie(refreshResponse);
        Assert.False(string.IsNullOrWhiteSpace(rotatedCookie));
        Assert.NotEqual(originalRefreshCookie, rotatedCookie);

        // New JWT works on protected /me endpoint
        using var authedClient = _fixture.Factory.CreateClient();
        authedClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", refreshed.AccessToken);
        var meResponse = await authedClient.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);

        // Verify PostgreSQL rotation linkage and TokenFamilyId preservation
        var originalHash = LoginHandler.ComputeSha256Hex(originalRefreshCookie);
        var rotatedHash = LoginHandler.ComputeSha256Hex(rotatedCookie);

        var tokens = await _fixture.ExecuteDbContextAsync(db =>
            db.RefreshTokens.AsNoTracking()
                .Where(t => t.UserId == loginPayload.User.Id)
                .ToListAsync());

        Assert.Equal(2, tokens.Count);
        var oldRow = Assert.Single(tokens, t => t.TokenHash == originalHash);
        var newRow = Assert.Single(tokens, t => t.TokenHash == rotatedHash);

        Assert.Equal(oldRow.TokenFamilyId, newRow.TokenFamilyId);
        Assert.NotNull(oldRow.RevokedAt);
        Assert.Equal(newRow.Id, oldRow.ReplacedByTokenId);
        Assert.Null(newRow.RevokedAt);
        Assert.Null(newRow.ReplacedByTokenId);
    }

    [Fact]
    public async Task Refresh_WhenReplayingAlreadyRotatedToken_RevokesEntireFamilyAndRejectsBothTokens()
    {
        using var client = CreateNoCookieClient();
        var (loginPayload, token1) = await RegisterAndLoginAsync(client, "replay-user@olgax.test");

        // Rotate token1 -> token2
        using var firstRefresh = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        firstRefresh.Headers.Add("Cookie", $"olgax_refresh_token={token1}");
        var firstRefreshResponse = await client.SendAsync(firstRefresh);
        Assert.Equal(HttpStatusCode.OK, firstRefreshResponse.StatusCode);
        var token2 = ExtractRefreshTokenCookie(firstRefreshResponse);

        // Attacker or stale client replays token1
        using var replayRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        replayRequest.Headers.Add("Cookie", $"olgax_refresh_token={token1}");
        var replayResponse = await client.SendAsync(replayRequest);

        Assert.Equal(HttpStatusCode.Unauthorized, replayResponse.StatusCode);
        Assert.Equal("application/problem+json", replayResponse.Content.Headers.ContentType?.MediaType);
        using (var payload = await JsonDocument.ParseAsync(await replayResponse.Content.ReadAsStreamAsync()))
        {
            Assert.Equal("REFRESH_TOKEN_REUSED", payload.RootElement.GetProperty("code").GetString());
        }

        // Verify all tokens in the family are now revoked in PostgreSQL
        var unrevokedCount = await _fixture.ExecuteDbContextAsync(db =>
            db.RefreshTokens.CountAsync(t => t.UserId == loginPayload.User.Id && t.RevokedAt == null));
        Assert.Equal(0, unrevokedCount);

        // Even the newer token2 must now be rejected with 401
        using var secondClientRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        secondClientRequest.Headers.Add("Cookie", $"olgax_refresh_token={token2}");
        var compromisedFamilyResponse = await client.SendAsync(secondClientRequest);
        Assert.Equal(HttpStatusCode.Unauthorized, compromisedFamilyResponse.StatusCode);
    }

    [Fact]
    public async Task Logout_RevokesSessionClearsCookie_AndSubsequentRefreshAndProtectedCallsReturn401()
    {
        using var client = CreateNoCookieClient();
        var (loginPayload, refreshCookie) = await RegisterAndLoginAsync(client, "logout-user@olgax.test");

        using var logoutRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout");
        logoutRequest.Headers.Add("Cookie", $"olgax_refresh_token={refreshCookie}");

        var logoutResponse = await client.SendAsync(logoutRequest);
        Assert.Equal(HttpStatusCode.NoContent, logoutResponse.StatusCode);

        Assert.True(logoutResponse.Headers.TryGetValues("Set-Cookie", out var setCookies));
        var clearedCookieHeader = Assert.Single(
            setCookies,
            h => h.StartsWith("olgax_refresh_token=", StringComparison.Ordinal));
        Assert.Contains("httponly", clearedCookieHeader, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("expires=Thu, 01 Jan 1970", clearedCookieHeader, StringComparison.OrdinalIgnoreCase);

        var unrevokedCount = await _fixture.ExecuteDbContextAsync(db =>
            db.RefreshTokens.CountAsync(t => t.UserId == loginPayload.User.Id && t.RevokedAt == null));
        Assert.Equal(0, unrevokedCount);

        // Attempting to refresh after logout fails with 401
        using var postLogoutRefresh = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        postLogoutRefresh.Headers.Add("Cookie", $"olgax_refresh_token={refreshCookie}");
        var postLogoutRefreshResponse = await client.SendAsync(postLogoutRefresh);
        Assert.Equal(HttpStatusCode.Unauthorized, postLogoutRefreshResponse.StatusCode);

        // Subsequent protected request without an access token returns 401
        var unauthMeResponse = await client.GetAsync("/api/v1/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthMeResponse.StatusCode);
    }

    [Fact]
    public async Task Refresh_WithMissingOrExpiredCookie_Returns401ProblemDetails()
    {
        using var client = CreateNoCookieClient();

        // Missing cookie
        var missingResponse = await client.PostAsync("/api/v1/auth/refresh", content: null);
        Assert.Equal(HttpStatusCode.Unauthorized, missingResponse.StatusCode);

        // Expired token in PostgreSQL
        var (loginPayload, refreshCookie) = await RegisterAndLoginAsync(client, "expired-user@olgax.test");
        var pastCreatedAt = DateTimeOffset.UtcNow.AddDays(-10);
        var pastExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-5);
        await _fixture.ExecuteDbContextAsync(db =>
            db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE refresh_tokens SET created_at = {pastCreatedAt}, expires_at = {pastExpiresAt} WHERE user_id = {loginPayload.User.Id}"));

        using var expiredRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        expiredRequest.Headers.Add("Cookie", $"olgax_refresh_token={refreshCookie}");
        var expiredResponse = await client.SendAsync(expiredRequest);

        Assert.Equal(HttpStatusCode.Unauthorized, expiredResponse.StatusCode);
        using var payload = await JsonDocument.ParseAsync(await expiredResponse.Content.ReadAsStreamAsync());
        Assert.Equal("REFRESH_TOKEN_EXPIRED", payload.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Refresh_ForSuspendedUser_Returns403RevokesSessionAndClearsCookie()
    {
        using var client = CreateNoCookieClient();
        var (loginPayload, refreshCookie) = await RegisterAndLoginAsync(client, "suspended-refresh@olgax.test");

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.SingleAsync(u => u.Id == loginPayload.User.Id);
            user.IsActive = false;
            await db.SaveChangesAsync();
        });

        using var refreshRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        refreshRequest.Headers.Add("Cookie", $"olgax_refresh_token={refreshCookie}");

        var response = await client.SendAsync(refreshRequest);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        using var payload = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal("ACCOUNT_SUSPENDED", payload.RootElement.GetProperty("code").GetString());

        Assert.True(response.Headers.TryGetValues("Set-Cookie", out var setCookies));
        Assert.Contains(
            setCookies,
            h => h.StartsWith("olgax_refresh_token=", StringComparison.Ordinal)
                && h.Contains("expires=Thu, 01 Jan 1970", StringComparison.OrdinalIgnoreCase));

        var unrevokedCount = await _fixture.ExecuteDbContextAsync(db =>
            db.RefreshTokens.CountAsync(t => t.UserId == loginPayload.User.Id && t.RevokedAt == null));
        Assert.Equal(0, unrevokedCount);
    }

    private HttpClient CreateNoCookieClient()
        => _fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            HandleCookies = false
        });

    private static async Task<(LoginResponse Payload, string RefreshCookie)> RegisterAndLoginAsync(
        HttpClient client,
        string email)
    {
        var registerResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterUserRequest("Nimal Perera", email, "Password123"));
        Assert.Equal(HttpStatusCode.Created, registerResponse.StatusCode);

        var loginResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest(email, "Password123"));
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var payload = await loginResponse.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(payload);

        var refreshCookie = ExtractRefreshTokenCookie(loginResponse);
        Assert.False(string.IsNullOrWhiteSpace(refreshCookie));

        return (payload, refreshCookie);
    }

    private static string ExtractRefreshTokenCookie(HttpResponseMessage response)
    {
        Assert.True(response.Headers.TryGetValues("Set-Cookie", out var setCookies));
        var header = Assert.Single(
            setCookies,
            value => value.StartsWith("olgax_refresh_token=", StringComparison.Ordinal));

        return header.Split(';')[0].Substring("olgax_refresh_token=".Length);
    }
}
