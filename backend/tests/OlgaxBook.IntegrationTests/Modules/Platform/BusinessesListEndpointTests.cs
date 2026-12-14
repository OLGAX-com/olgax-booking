using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.Platform;

[Collection(PostgresTestCollection.Name)]
public sealed class BusinessesListEndpointTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();

    private readonly PostgresTestFixture _fixture;

    public BusinessesListEndpointTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task ListBusinesses_ReturnsOnlyActiveMembershipsForActiveBusinessesOrderedByName()
    {
        var (callerClient, callerId) = await CreateAuthenticatedUserClientAsync("caller@olgax.test");
        var (otherClient, _) = await CreateAuthenticatedUserClientAsync("other@olgax.test");

        // Caller creates two active businesses (intentionally out of alphabetical order)
        var zetaResponse = await callerClient.PostAsJsonAsync(
            "/api/v1/businesses",
            new CreateBusinessRequest("Zeta Salon", "zeta-salon", "Asia/Colombo", "LKR"));
        Assert.Equal(HttpStatusCode.Created, zetaResponse.StatusCode);

        var alphaResponse = await callerClient.PostAsJsonAsync(
            "/api/v1/businesses",
            new CreateBusinessRequest("Alpha Clinic", "alpha-clinic", "Asia/Colombo", "LKR"));
        Assert.Equal(HttpStatusCode.Created, alphaResponse.StatusCode);

        // Other user creates an unrelated business
        var otherBizResponse = await otherClient.PostAsJsonAsync(
            "/api/v1/businesses",
            new CreateBusinessRequest("Beta Studio", "beta-studio", "Asia/Colombo", "LKR"));
        Assert.Equal(HttpStatusCode.Created, otherBizResponse.StatusCode);

        // Seed Revoked membership, Suspended membership, and Inactive business for caller
        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var revokedBiz = new Business
            {
                Id = Guid.NewGuid(),
                Name = "Revoked Workspace",
                Slug = "revoked-workspace",
                TimeZone = "Asia/Colombo",
                Currency = "LKR",
                IsActive = true
            };
            var suspendedBiz = new Business
            {
                Id = Guid.NewGuid(),
                Name = "Suspended Workspace",
                Slug = "suspended-workspace",
                TimeZone = "Asia/Colombo",
                Currency = "LKR",
                IsActive = true
            };
            var inactiveBiz = new Business
            {
                Id = Guid.NewGuid(),
                Name = "Inactive Workspace",
                Slug = "inactive-workspace",
                TimeZone = "Asia/Colombo",
                Currency = "LKR",
                IsActive = false
            };

            db.Businesses.AddRange(revokedBiz, suspendedBiz, inactiveBiz);
            db.BusinessMemberships.AddRange(
                new BusinessMembership
                {
                    Id = Guid.NewGuid(),
                    BusinessId = revokedBiz.Id,
                    UserId = callerId,
                    Role = BusinessRole.Admin,
                    Status = BusinessMembershipStatus.Revoked,
                    JoinedAt = DateTimeOffset.UtcNow.AddDays(-5),
                    RevokedAt = DateTimeOffset.UtcNow.AddDays(-1)
                },
                new BusinessMembership
                {
                    Id = Guid.NewGuid(),
                    BusinessId = suspendedBiz.Id,
                    UserId = callerId,
                    Role = BusinessRole.Staff,
                    Status = BusinessMembershipStatus.Suspended,
                    JoinedAt = DateTimeOffset.UtcNow.AddDays(-5)
                },
                new BusinessMembership
                {
                    Id = Guid.NewGuid(),
                    BusinessId = inactiveBiz.Id,
                    UserId = callerId,
                    Role = BusinessRole.Owner,
                    Status = BusinessMembershipStatus.Active,
                    JoinedAt = DateTimeOffset.UtcNow.AddDays(-5)
                });

            await db.SaveChangesAsync();
        });

        var listResponse = await callerClient.GetAsync("/api/v1/businesses");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);

        var items = await listResponse.Content.ReadFromJsonAsync<List<BusinessResponse>>(ApiJsonOptions);
        Assert.NotNull(items);
        Assert.Equal(2, items.Count);
        Assert.Equal("Alpha Clinic", items[0].Name);
        Assert.Equal(BusinessRole.Owner, items[0].Role);
        Assert.Equal("Zeta Salon", items[1].Name);
        Assert.Equal(BusinessRole.Owner, items[1].Role);
    }

    [Fact]
    public async Task ListBusinesses_ForUserWithNoMemberships_ReturnsEmptyArray()
    {
        var (client, _) = await CreateAuthenticatedUserClientAsync("empty@olgax.test");

        var response = await client.GetAsync("/api/v1/businesses");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var items = await response.Content.ReadFromJsonAsync<List<BusinessResponse>>(ApiJsonOptions);
        Assert.NotNull(items);
        Assert.Empty(items);
    }

    [Fact]
    public async Task ListBusinesses_ForSuspendedUser_Returns403ProblemDetails()
    {
        var (client, userId) = await CreateAuthenticatedUserClientAsync("suspended-list@olgax.test");

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.SingleAsync(u => u.Id == userId);
            user.IsActive = false;
            await db.SaveChangesAsync();
        });

        var response = await client.GetAsync("/api/v1/businesses");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using var payload = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal("ACCOUNT_SUSPENDED", payload.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task ListBusinesses_WithoutAuthentication_Returns401ProblemDetails()
    {
        using var client = _fixture.Factory.CreateClient();

        var response = await client.GetAsync("/api/v1/businesses");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    private async Task<(HttpClient Client, Guid UserId)> CreateAuthenticatedUserClientAsync(string email)
    {
        using var anonClient = _fixture.Factory.CreateClient();

        var registerResponse = await anonClient.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterUserRequest("Owner User", email, "Password123"));
        Assert.Equal(HttpStatusCode.Created, registerResponse.StatusCode);

        var user = await registerResponse.Content.ReadFromJsonAsync<UserResponse>(ApiJsonOptions);
        Assert.NotNull(user);

        var authedClient = TestAuthHelper.CreateAuthenticatedClient(_fixture.Factory, user.Id, user.Email);
        return (authedClient, user.Id);
    }

    private static JsonSerializerOptions CreateApiJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        return options;
    }
}
