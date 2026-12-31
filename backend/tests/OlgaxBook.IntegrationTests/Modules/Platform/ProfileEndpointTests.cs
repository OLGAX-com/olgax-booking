using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.Platform;

[Collection(PostgresTestCollection.Name)]
public sealed class ProfileEndpointTests(PostgresTestFixture fixture) : IAsyncLifetime
{
    private const string Me = "/api/v1/users/me";
    private const string Change = Me + "/change-password";
    private const string Login = "/api/v1/auth/login";

    public Task InitializeAsync() => fixture.ResetDatabaseAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private static async Task<UserResponse> SignInAsync(HttpClient client, string email)
    {
        (await client.PostAsJsonAsync("/api/v1/auth/register",
            new RegisterUserRequest("Original", email, "Password123"))).EnsureSuccessStatusCode();
        var result = await client.PostAsJsonAsync(Login, new LoginRequest(email, "Password123"));
        var session = await result.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(session);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        return session.User;
    }

    [Fact]
    public async Task Profile_RequiresAuth_AndOnlyRenamesCaller()
    {
        using var client = fixture.Factory.CreateClient();
        using var other = fixture.Factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Me)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PutAsJsonAsync(Me, new { fullName = "Name" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync(Change, new { })).StatusCode);
        var first = await SignInAsync(client, "first@example.test");
        var second = await SignInAsync(other, "second@example.test");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync(Me, new { fullName = "  " })).StatusCode);
        var update = await client.PutAsJsonAsync(Me, new { userId = second.Id, email = second.Email, fullName = "  New Name  " });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal(first with { FullName = "New Name" }, await client.GetFromJsonAsync<UserResponse>(Me));
        Assert.Equal(second, await other.GetFromJsonAsync<UserResponse>(Me));
    }

    [Fact]
    public async Task ChangePassword_ValidatesCurrentPassword_AndRevokesRefreshSessions()
    {
        using var client = fixture.Factory.CreateClient();
        var user = await SignInAsync(client, "profile@example.test");
        var request = new ChangePasswordRequest("Password123", "Changed456");
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync(Change, request with { CurrentPassword = "Incorrect123" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync(Change, request with { NewPassword = "weak" })).StatusCode);
        using var otherSession = fixture.Factory.CreateClient();
        (await otherSession.PostAsJsonAsync(Login, new LoginRequest(user.Email, request.CurrentPassword))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync(Change, request)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await otherSession.PostAsync("/api/v1/auth/refresh", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync(Login, new LoginRequest(user.Email, request.CurrentPassword))).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await client.PostAsJsonAsync(Login, new LoginRequest(user.Email, request.NewPassword))).StatusCode);
    }
}
