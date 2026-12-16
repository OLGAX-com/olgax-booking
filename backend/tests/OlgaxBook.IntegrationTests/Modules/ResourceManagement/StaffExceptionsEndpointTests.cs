using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.DependencyInjection;

using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Application.Modules.ResourceManagement.Staff;
using OlgaxBook.Application.Modules.ResourceManagement.StaffExceptions;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.Domain.Modules.ResourceManagement.Enums;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.ResourceManagement;

[Collection(PostgresTestCollection.Name)]
public sealed class StaffExceptionsEndpointTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();

    private readonly PostgresTestFixture _fixture;

    public StaffExceptionsEndpointTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task CreateListFilterAndDelete_PersistUtcAndRestoreCleanlyAgainstPostgres()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("exc-owner@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Studio Exc", "studio-exc");
        var staff = await CreateStaffAsync(ownerClient, business.Id, "Dinu Stylist");

        // 1. POST Blocked exception with +05:30 offset -> normalized & persisted as UTC
        var offset = TimeSpan.FromHours(5.5);
        var blockedStart = new DateTimeOffset(2026, 12, 24, 9, 0, 0, offset);
        var blockedEnd = new DateTimeOffset(2026, 12, 24, 17, 0, 0, offset);

        var postBlocked = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/staff/{staff.Id}/exceptions",
            new CreateStaffExceptionRequest(
                blockedStart,
                blockedEnd,
                StaffAvailabilityExceptionType.Blocked,
                "  Christmas Eve Leave "),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, postBlocked.StatusCode);
        var blocked = await postBlocked.Content.ReadFromJsonAsync<StaffExceptionResponse>(ApiJsonOptions);
        Assert.NotNull(blocked);
        Assert.Equal(
            $"/api/v1/businesses/{business.Id}/staff/{staff.Id}/exceptions/{blocked.Id}",
            postBlocked.Headers.Location?.OriginalString);
        Assert.Equal(StaffAvailabilityExceptionType.Blocked, blocked.ExceptionType);
        Assert.Equal("Christmas Eve Leave", blocked.Reason);
        Assert.Equal(new DateTimeOffset(2026, 12, 24, 3, 30, 0, TimeSpan.Zero), blocked.StartAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 24, 11, 30, 0, TimeSpan.Zero), blocked.EndAt);

        // 2. POST ExtraAvailability exception in January
        var extraStart = new DateTimeOffset(2027, 1, 10, 10, 0, 0, TimeSpan.Zero);
        var extraEnd = new DateTimeOffset(2027, 1, 10, 14, 0, 0, TimeSpan.Zero);

        var postExtra = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/staff/{staff.Id}/exceptions",
            new CreateStaffExceptionRequest(
                extraStart,
                extraEnd,
                StaffAvailabilityExceptionType.ExtraAvailability,
                "Weekend extra shift"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, postExtra.StatusCode);

        // 3. GET all returns 2 ordered by StartAt
        var listAllResp = await ownerClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/staff/{staff.Id}/exceptions");
        Assert.Equal(HttpStatusCode.OK, listAllResp.StatusCode);
        var allItems = await listAllResp.Content.ReadFromJsonAsync<List<StaffExceptionResponse>>(ApiJsonOptions);
        Assert.NotNull(allItems);
        Assert.Equal(2, allItems.Count);
        Assert.Equal(StaffAvailabilityExceptionType.Blocked, allItems[0].ExceptionType);
        Assert.Equal(StaffAvailabilityExceptionType.ExtraAvailability, allItems[1].ExceptionType);

        // 4. GET filtered with ?from=&to= matches only the December exception
        var from = Uri.EscapeDataString("2026-12-24T00:00:00Z");
        var to = Uri.EscapeDataString("2026-12-25T00:00:00Z");
        var filteredResp = await ownerClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/staff/{staff.Id}/exceptions?from={from}&to={to}");
        Assert.Equal(HttpStatusCode.OK, filteredResp.StatusCode);
        var filtered = await filteredResp.Content.ReadFromJsonAsync<List<StaffExceptionResponse>>(ApiJsonOptions);
        Assert.NotNull(filtered);
        var single = Assert.Single(filtered);
        Assert.Equal(blocked.Id, single.Id);

        // 5. Reject EndAt <= StartAt with 400 ValidationProblemDetails
        var invalidPost = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/staff/{staff.Id}/exceptions",
            new CreateStaffExceptionRequest(blockedEnd, blockedStart, StaffAvailabilityExceptionType.Blocked),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPost.StatusCode);
        Assert.Equal("application/problem+json", invalidPost.Content.Headers.ContentType?.MediaType);
        using var errDoc = JsonDocument.Parse(await invalidPost.Content.ReadAsStringAsync());
        Assert.True(errDoc.RootElement.GetProperty("errors").TryGetProperty("endAt", out _));

        // 6. DELETE blocked exception -> 204 & removed cleanly
        var delResp = await ownerClient.DeleteAsync(
            $"/api/v1/businesses/{business.Id}/staff/{staff.Id}/exceptions/{blocked.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delResp.StatusCode);

        var afterDeleteList = await (await ownerClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/staff/{staff.Id}/exceptions"))
            .Content.ReadFromJsonAsync<List<StaffExceptionResponse>>(ApiJsonOptions);
        Assert.NotNull(afterDeleteList);
        Assert.Single(afterDeleteList);
        Assert.Equal(StaffAvailabilityExceptionType.ExtraAvailability, afterDeleteList[0].ExceptionType);
    }

    [Fact]
    public async Task RbacAndTenantIsolation_EnforcesStaffViewOwn403AndCrossBusiness404()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("exc-rbac-owner@olgax.test");
        var (staffClient, staffUserId) = await CreateAuthenticatedUserClientAsync("exc-rbac-staff@olgax.test");
        var (outsiderClient, _) = await CreateAuthenticatedUserClientAsync("exc-rbac-outsider@olgax.test");

        var businessA = await CreateBusinessAsync(ownerClient, "Exc Alpha", "exc-alpha");
        var businessB = await CreateBusinessAsync(ownerClient, "Exc Beta", "exc-beta");

        var ownStaff = await CreateStaffAsync(ownerClient, businessA.Id, "Linked Staff");
        var otherStaff = await CreateStaffAsync(ownerClient, businessA.Id, "Unlinked Staff");

        var createResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessA.Id}/staff/{ownStaff.Id}/exceptions",
            new CreateStaffExceptionRequest(
                DateTimeOffset.UtcNow.AddDays(1),
                DateTimeOffset.UtcNow.AddDays(1).AddHours(4),
                StaffAvailabilityExceptionType.Blocked,
                "Doctor"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = await createResp.Content.ReadFromJsonAsync<StaffExceptionResponse>(ApiJsonOptions);
        Assert.NotNull(created);

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            db.BusinessMemberships.Add(new BusinessMembership
            {
                Id = Guid.NewGuid(),
                BusinessId = businessA.Id,
                UserId = staffUserId,
                Role = BusinessRole.Staff,
                Status = BusinessMembershipStatus.Active,
                JoinedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        });

        using var scope = _fixture.Factory.Services.CreateScope();
        var linking = scope.ServiceProvider.GetRequiredService<IStaffLinkingService>();
        await linking.LinkUserAsync(businessA.Id, ownStaff.Id, staffUserId);

        using var anonClient = _fixture.Factory.CreateClient();
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonClient.GetAsync($"/api/v1/businesses/{businessA.Id}/staff/{ownStaff.Id}/exceptions")).StatusCode);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await outsiderClient.GetAsync($"/api/v1/businesses/{businessA.Id}/staff/{ownStaff.Id}/exceptions")).StatusCode);

        // Staff -> 200 on OWN exceptions, 403 on OTHER staff's exceptions, 403 on POST/DELETE
        Assert.Equal(
            HttpStatusCode.OK,
            (await staffClient.GetAsync($"/api/v1/businesses/{businessA.Id}/staff/{ownStaff.Id}/exceptions")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await staffClient.GetAsync($"/api/v1/businesses/{businessA.Id}/staff/{otherStaff.Id}/exceptions")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await staffClient.PostAsJsonAsync(
                $"/api/v1/businesses/{businessA.Id}/staff/{ownStaff.Id}/exceptions",
                new CreateStaffExceptionRequest(
                    DateTimeOffset.UtcNow.AddDays(2),
                    DateTimeOffset.UtcNow.AddDays(2).AddHours(2),
                    StaffAvailabilityExceptionType.Blocked),
                ApiJsonOptions)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await staffClient.DeleteAsync(
                $"/api/v1/businesses/{businessA.Id}/staff/{ownStaff.Id}/exceptions/{created.Id}")).StatusCode);

        // Cross-business & wrong-staff -> 404
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await ownerClient.GetAsync($"/api/v1/businesses/{businessB.Id}/staff/{ownStaff.Id}/exceptions")).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await ownerClient.DeleteAsync($"/api/v1/businesses/{businessA.Id}/staff/{otherStaff.Id}/exceptions/{created.Id}")).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await ownerClient.DeleteAsync($"/api/v1/businesses/{businessB.Id}/staff/{ownStaff.Id}/exceptions/{created.Id}")).StatusCode);
    }

    private async Task<(HttpClient Client, Guid UserId)> CreateAuthenticatedUserClientAsync(string email)
    {
        using var anonClient = _fixture.Factory.CreateClient();

        var registerResponse = await anonClient.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterUserRequest("Test User", email, "Password123"));
        Assert.Equal(HttpStatusCode.Created, registerResponse.StatusCode);

        var user = await registerResponse.Content.ReadFromJsonAsync<UserResponse>(ApiJsonOptions);
        Assert.NotNull(user);

        var authedClient = TestAuthHelper.CreateAuthenticatedClient(_fixture.Factory, user.Id, user.Email);
        return (authedClient, user.Id);
    }

    private static async Task<BusinessResponse> CreateBusinessAsync(
        HttpClient client,
        string name,
        string slug)
    {
        var response = await client.PostAsJsonAsync(
            "/api/v1/businesses",
            new CreateBusinessRequest(name, slug, "Asia/Colombo", "LKR"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var business = await response.Content.ReadFromJsonAsync<BusinessResponse>(ApiJsonOptions);
        Assert.NotNull(business);
        return business;
    }

    private static async Task<StaffMemberResponse> CreateStaffAsync(
        HttpClient client,
        Guid businessId,
        string fullName)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/v1/businesses/{businessId}/staff",
            new CreateStaffMemberRequest(fullName, null, null, null));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var staff = await response.Content.ReadFromJsonAsync<StaffMemberResponse>(ApiJsonOptions);
        Assert.NotNull(staff);
        return staff;
    }

    private static JsonSerializerOptions CreateApiJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        return options;
    }
}
