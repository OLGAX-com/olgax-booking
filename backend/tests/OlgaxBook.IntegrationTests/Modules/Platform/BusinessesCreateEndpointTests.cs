using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.Platform;

[Collection(PostgresTestCollection.Name)]
public sealed class BusinessesCreateEndpointTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();

    private readonly PostgresTestFixture _fixture;

    public BusinessesCreateEndpointTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task CreateBusiness_WithValidPayload_Returns201WithLocation_AndAtomicallyPersistsBusinessAndOwnerMembership()
    {
        var (authedClient, callerId) = await CreateAuthenticatedUserClientAsync("owner@olgax.test");

        var response = await authedClient.PostAsJsonAsync(
            "/api/v1/businesses",
            new CreateBusinessRequest(
                Name: "  Aakil Physics Academy  ",
                Slug: "Aakil-Physics-Academy",
                TimeZone: "Asia/Colombo",
                Currency: "lkr"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();
        using var payload = JsonDocument.Parse(body);
        var root = payload.RootElement;

        Assert.Equal("owner", root.GetProperty("role").GetString());

        var created = JsonSerializer.Deserialize<BusinessResponse>(body, ApiJsonOptions);
        Assert.NotNull(created);
        Assert.NotEqual(Guid.Empty, created.Id);
        Assert.Equal("Aakil Physics Academy", created.Name);
        Assert.Equal("aakil-physics-academy", created.Slug);
        Assert.Equal("Asia/Colombo", created.TimeZone);
        Assert.Equal("LKR", created.Currency);
        Assert.True(created.IsActive);
        Assert.Equal(BusinessRole.Owner, created.Role);
        Assert.NotEqual(default, created.CreatedAtUtc);

        Assert.NotNull(response.Headers.Location);
        Assert.Equal($"/api/v1/businesses/{created.Id}", response.Headers.Location.OriginalString);

        var storedBusiness = await _fixture.ExecuteDbContextAsync(db =>
            db.Businesses.AsNoTracking().SingleOrDefaultAsync(b => b.Id == created.Id));

        Assert.NotNull(storedBusiness);
        Assert.Equal("Aakil Physics Academy", storedBusiness.Name);
        Assert.Equal("aakil-physics-academy", storedBusiness.Slug);
        Assert.Equal("Asia/Colombo", storedBusiness.TimeZone);
        Assert.Equal("LKR", storedBusiness.Currency);
        Assert.True(storedBusiness.IsActive);

        var storedMembership = await _fixture.ExecuteDbContextAsync(db =>
            db.BusinessMemberships.AsNoTracking()
                .SingleOrDefaultAsync(m => m.BusinessId == created.Id && m.UserId == callerId));

        Assert.NotNull(storedMembership);
        Assert.Equal(BusinessRole.Owner, storedMembership.Role);
        Assert.Equal(BusinessMembershipStatus.Active, storedMembership.Status);
        Assert.Null(storedMembership.RevokedAt);
    }

    [Fact]
    public async Task CreateBusiness_WithSpoofedOwnerUserIdInBody_IgnoresBodyOwnerAndAssignsCallerAsOwner()
    {
        var (callerClient, callerId) = await CreateAuthenticatedUserClientAsync("real-owner@olgax.test");
        var (_, otherUserId) = await CreateAuthenticatedUserClientAsync("other-user@olgax.test");

        var rawJson = JsonSerializer.Serialize(new
        {
            name = "Nimal Salon",
            slug = "nimal-salon",
            timeZone = "Asia/Colombo",
            currency = "LKR",
            ownerUserId = otherUserId
        });

        using var content = new StringContent(rawJson, Encoding.UTF8, "application/json");
        var response = await callerClient.PostAsync("/api/v1/businesses", content);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.Content.ReadFromJsonAsync<BusinessResponse>(ApiJsonOptions);
        Assert.NotNull(created);

        var memberships = await _fixture.ExecuteDbContextAsync(db =>
            db.BusinessMemberships.AsNoTracking()
                .Where(m => m.BusinessId == created.Id)
                .ToListAsync());

        var membership = Assert.Single(memberships);
        Assert.Equal(callerId, membership.UserId);
        Assert.NotEqual(otherUserId, membership.UserId);
        Assert.Equal(BusinessRole.Owner, membership.Role);
        Assert.Equal(BusinessMembershipStatus.Active, membership.Status);
    }

    [Fact]
    public async Task CreateBusiness_WithDuplicateSlug_CaseInsensitive_Returns409ProblemDetailsAndDoesNotCreateDuplicate()
    {
        var (firstClient, _) = await CreateAuthenticatedUserClientAsync("first-owner@olgax.test");
        var (secondClient, secondUserId) = await CreateAuthenticatedUserClientAsync("second-owner@olgax.test");

        var firstResponse = await firstClient.PostAsJsonAsync(
            "/api/v1/businesses",
            new CreateBusinessRequest("Colombo Studio", "colombo-studio", "Asia/Colombo", "LKR"));
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);

        var duplicateResponse = await secondClient.PostAsJsonAsync(
            "/api/v1/businesses",
            new CreateBusinessRequest("Another Studio", "Colombo-Studio", "Asia/Colombo", "LKR"));

        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
        Assert.Equal("application/problem+json", duplicateResponse.Content.Headers.ContentType?.MediaType);

        using var payload = await JsonDocument.ParseAsync(await duplicateResponse.Content.ReadAsStreamAsync());
        var root = payload.RootElement;
        Assert.Equal(409, root.GetProperty("status").GetInt32());
        Assert.Equal("BUSINESS_SLUG_ALREADY_EXISTS", root.GetProperty("code").GetString());

        var businessCount = await _fixture.ExecuteDbContextAsync(db => db.Businesses.CountAsync());
        var secondUserMemberships = await _fixture.ExecuteDbContextAsync(db =>
            db.BusinessMemberships.CountAsync(m => m.UserId == secondUserId));

        Assert.Equal(1, businessCount);
        Assert.Equal(0, secondUserMemberships);
    }

    [Fact]
    public async Task CreateBusiness_WithInvalidPayload_Returns400ValidationProblemDetails()
    {
        var (authedClient, _) = await CreateAuthenticatedUserClientAsync("validation@olgax.test");

        var response = await authedClient.PostAsJsonAsync(
            "/api/v1/businesses",
            new CreateBusinessRequest(" ", "admin", "Mars/Olympus", "USD"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using var payload = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        var root = payload.RootElement;
        Assert.Equal(400, root.GetProperty("status").GetInt32());

        var errors = root.GetProperty("errors");
        Assert.True(errors.TryGetProperty("name", out _));
        Assert.True(errors.TryGetProperty("slug", out _));
        Assert.True(errors.TryGetProperty("timeZone", out _));
        Assert.True(errors.TryGetProperty("currency", out _));
    }

    [Fact]
    public async Task CreateBusiness_ForSuspendedUser_Returns403ProblemDetails()
    {
        var (authedClient, userId) = await CreateAuthenticatedUserClientAsync("suspended-owner@olgax.test");

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var user = await db.Users.SingleAsync(u => u.Id == userId);
            user.IsActive = false;
            await db.SaveChangesAsync();
        });

        var response = await authedClient.PostAsJsonAsync(
            "/api/v1/businesses",
            new CreateBusinessRequest("Blocked Studio", "blocked-studio", "Asia/Colombo", "LKR"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using var payload = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.Equal("ACCOUNT_SUSPENDED", payload.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task CreateBusiness_WithoutAuthentication_Returns401ProblemDetails()
    {
        using var client = _fixture.Factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/businesses",
            new CreateBusinessRequest("Unauth Studio", "unauth-studio", "Asia/Colombo", "LKR"));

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
