using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.Platform;

[Collection(PostgresTestCollection.Name)]
public sealed class AuthRegisterEndpointTests : IAsyncLifetime
{
    private readonly PostgresTestFixture _fixture;

    public AuthRegisterEndpointTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Register_WithValidPayload_Returns201_ExcludesPasswordHash_AndStoresHashedPassword()
    {
        using var client = _fixture.Factory.CreateClient();
        const string rawPassword = "Password123";

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterUserRequest(
                FullName: "  Nimal Perera  ",
                Email: "Nimal@Olgax.Test",
                Password: rawPassword));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var rawBody = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("passwordHash", rawBody, StringComparison.OrdinalIgnoreCase);

        var user = JsonSerializer.Deserialize<UserResponse>(
            rawBody,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.NotNull(user);
        Assert.NotEqual(Guid.Empty, user.Id);
        Assert.Equal("Nimal Perera", user.FullName);
        Assert.Equal("nimal@olgax.test", user.Email);
        Assert.True(user.IsActive);
        Assert.NotEqual(default, user.CreatedAtUtc);

        var storedUser = await _fixture.ExecuteDbContextAsync(db =>
            db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == user.Id));

        Assert.NotNull(storedUser);
        Assert.False(string.IsNullOrWhiteSpace(storedUser.PasswordHash));
        Assert.NotEqual(rawPassword, storedUser.PasswordHash);
    }

    [Fact]
    public async Task Register_WithDuplicateEmail_CaseInsensitive_Returns409ProblemDetails()
    {
        using var client = _fixture.Factory.CreateClient();

        var firstResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterUserRequest("First User", "owner@olgax.test", "Password123"));
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);

        var duplicateResponse = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterUserRequest("Second User", "Owner@Olgax.Test", "Password456"));

        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
        Assert.Equal("application/problem+json", duplicateResponse.Content.Headers.ContentType?.MediaType);

        using var payload = await JsonDocument.ParseAsync(await duplicateResponse.Content.ReadAsStreamAsync());
        var root = payload.RootElement;

        Assert.Equal(409, root.GetProperty("status").GetInt32());
        Assert.Equal("EMAIL_ALREADY_EXISTS", root.GetProperty("code").GetString());
        Assert.True(
            root.TryGetProperty("traceId", out var traceId)
            && !string.IsNullOrWhiteSpace(traceId.GetString()));
    }

    [Fact]
    public async Task Register_WithInvalidPayload_Returns400ValidationProblemDetails()
    {
        using var client = _fixture.Factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterUserRequest(" ", "invalid-email", "weak"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using var payload = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var root = payload.RootElement;

        Assert.Equal(400, root.GetProperty("status").GetInt32());
        var errors = root.GetProperty("errors");
        Assert.True(errors.TryGetProperty("fullName", out _));
        Assert.True(errors.TryGetProperty("email", out _));
        Assert.True(errors.TryGetProperty("password", out _));
    }
}
