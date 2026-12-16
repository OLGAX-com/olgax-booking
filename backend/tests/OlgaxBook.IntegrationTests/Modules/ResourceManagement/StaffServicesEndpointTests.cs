using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Application.Modules.ResourceManagement.Services;
using OlgaxBook.Application.Modules.ResourceManagement.Staff;
using OlgaxBook.Application.Modules.ResourceManagement.StaffServices;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.ResourceManagement;

[Collection(PostgresTestCollection.Name)]
public sealed class StaffServicesEndpointTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();

    private readonly PostgresTestFixture _fixture;

    public StaffServicesEndpointTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task GetAndPut_ReplacesIdempotentlyWithDeduplication_AndReflectsInPublicStaffFilter()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("ss-owner@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Studio Assign", "studio-assign");

        var staffA = await CreateStaffAsync(ownerClient, business.Id, "Dinu Stylist", "Stylist");
        var staffB = await CreateStaffAsync(ownerClient, business.Id, "Ruwan Therapist", "Therapist");

        var svc1 = await CreateServiceAsync(ownerClient, business.Id, "Haircut", 30, 1500m);
        var svc2 = await CreateServiceAsync(ownerClient, business.Id, "Hair Coloring", 90, 4500m);

        // 1. Initial GET is empty
        var initialGet = await ownerClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/staff/{staffA.Id}/services");
        Assert.Equal(HttpStatusCode.OK, initialGet.StatusCode);
        var initial = await initialGet.Content.ReadFromJsonAsync<StaffServicesResponse>(ApiJsonOptions);
        Assert.NotNull(initial);
        Assert.Equal(staffA.Id, initial.StaffMemberId);
        Assert.Empty(initial.Services);

        // 2. PUT with duplicate svc1 IDs assigns both services idempotently without duplicate rows
        var putFirst = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/staff/{staffA.Id}/services",
            new ReplaceStaffServicesRequest([svc2.Id, svc1.Id, svc2.Id]));
        Assert.Equal(HttpStatusCode.OK, putFirst.StatusCode);
        var assignedFirst = await putFirst.Content.ReadFromJsonAsync<StaffServicesResponse>(ApiJsonOptions);
        Assert.NotNull(assignedFirst);
        Assert.Equal(2, assignedFirst.Services.Count);
        Assert.Equal("Hair Coloring", assignedFirst.Services[0].Name);
        Assert.Equal("Haircut", assignedFirst.Services[1].Name);
        Assert.Equal("LKR", assignedFirst.Services[1].Price.Currency);

        // Repeating the identical PUT is idempotent
        var putRepeat = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/staff/{staffA.Id}/services",
            new ReplaceStaffServicesRequest([svc1.Id, svc2.Id]));
        Assert.Equal(HttpStatusCode.OK, putRepeat.StatusCode);
        var assignedRepeat = await putRepeat.Content.ReadFromJsonAsync<StaffServicesResponse>(ApiJsonOptions);
        Assert.NotNull(assignedRepeat);
        Assert.Equal(2, assignedRepeat.Services.Count);

        // 3. Immediately reflected in M2-F01 GET /api/v1/public/businesses/{businessId}/staff?serviceId=...
        using var anonClient = _fixture.Factory.CreateClient();
        var publicForSvc1 = await anonClient.GetAsync(
            $"/api/v1/public/businesses/{business.Id}/staff?serviceId={svc1.Id}");
        Assert.Equal(HttpStatusCode.OK, publicForSvc1.StatusCode);
        var eligibleForSvc1 = await publicForSvc1.Content.ReadFromJsonAsync<List<PublicStaffMemberResponse>>(ApiJsonOptions);
        Assert.NotNull(eligibleForSvc1);
        var onlyStaffA = Assert.Single(eligibleForSvc1);
        Assert.Equal(staffA.Id, onlyStaffA.Id);
        Assert.NotEqual(staffB.Id, onlyStaffA.Id);

        // 4. Replace with [svc2] only -> svc1 unassigned, immediately reflected on public staff?serviceId=svc1
        var putSubset = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/staff/{staffA.Id}/services",
            new ReplaceStaffServicesRequest([svc2.Id]));
        Assert.Equal(HttpStatusCode.OK, putSubset.StatusCode);
        var subset = await putSubset.Content.ReadFromJsonAsync<StaffServicesResponse>(ApiJsonOptions);
        Assert.NotNull(subset);
        Assert.Single(subset.Services);
        Assert.Equal(svc2.Id, subset.Services[0].ServiceId);

        var publicAfterRemove = await anonClient.GetAsync(
            $"/api/v1/public/businesses/{business.Id}/staff?serviceId={svc1.Id}");
        var eligibleAfterRemove = await publicAfterRemove.Content.ReadFromJsonAsync<List<PublicStaffMemberResponse>>(ApiJsonOptions);
        Assert.NotNull(eligibleAfterRemove);
        Assert.Empty(eligibleAfterRemove);

        // 5. Replace with [] clears remaining assignments
        var putEmpty = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/staff/{staffA.Id}/services",
            new ReplaceStaffServicesRequest([]));
        Assert.Equal(HttpStatusCode.OK, putEmpty.StatusCode);
        var cleared = await putEmpty.Content.ReadFromJsonAsync<StaffServicesResponse>(ApiJsonOptions);
        Assert.NotNull(cleared);
        Assert.Empty(cleared.Services);
    }

    [Fact]
    public async Task Put_WithCrossBusinessServiceId_Returns400AndDoesNotMutateExistingAssignments()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("ss-iso-owner@olgax.test");
        var businessA = await CreateBusinessAsync(ownerClient, "Salon A", "salon-a-ss");
        var businessB = await CreateBusinessAsync(ownerClient, "Salon B", "salon-b-ss");

        var staffA = await CreateStaffAsync(ownerClient, businessA.Id, "Staff A", null);
        var serviceA = await CreateServiceAsync(ownerClient, businessA.Id, "Service A", 30, 1000m);
        var serviceB = await CreateServiceAsync(ownerClient, businessB.Id, "Service B", 45, 2000m);

        // Assign valid serviceA first
        var validPut = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{businessA.Id}/staff/{staffA.Id}/services",
            new ReplaceStaffServicesRequest([serviceA.Id]));
        Assert.Equal(HttpStatusCode.OK, validPut.StatusCode);

        // Attempt to assign serviceB (owned by businessB) -> 400 ValidationProblemDetails
        var crossPut = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{businessA.Id}/staff/{staffA.Id}/services",
            new ReplaceStaffServicesRequest([serviceA.Id, serviceB.Id]));
        Assert.Equal(HttpStatusCode.BadRequest, crossPut.StatusCode);
        Assert.Equal("application/problem+json", crossPut.Content.Headers.ContentType?.MediaType);
        using var doc = JsonDocument.Parse(await crossPut.Content.ReadAsStringAsync());
        Assert.True(doc.RootElement.GetProperty("errors").TryGetProperty("serviceIds", out _));

        // Existing assignment remains unchanged
        var currentGet = await ownerClient.GetAsync(
            $"/api/v1/businesses/{businessA.Id}/staff/{staffA.Id}/services");
        var current = await currentGet.Content.ReadFromJsonAsync<StaffServicesResponse>(ApiJsonOptions);
        Assert.NotNull(current);
        var single = Assert.Single(current.Services);
        Assert.Equal(serviceA.Id, single.ServiceId);
    }

    [Fact]
    public async Task RbacAndTenantIsolation_EnforcesPermissionsAndCrossBusiness404()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("ss-rbac-owner@olgax.test");
        var (staffClient, staffUserId) = await CreateAuthenticatedUserClientAsync("ss-rbac-staff@olgax.test");
        var (outsiderClient, _) = await CreateAuthenticatedUserClientAsync("ss-rbac-outsider@olgax.test");

        var businessA = await CreateBusinessAsync(ownerClient, "RBAC Alpha", "rbac-alpha-ss");
        var businessB = await CreateBusinessAsync(ownerClient, "RBAC Beta", "rbac-beta-ss");
        var staffA = await CreateStaffAsync(ownerClient, businessA.Id, "Alpha Staff", null);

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

        using var anonClient = _fixture.Factory.CreateClient();
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonClient.GetAsync($"/api/v1/businesses/{businessA.Id}/staff/{staffA.Id}/services")).StatusCode);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await outsiderClient.GetAsync($"/api/v1/businesses/{businessA.Id}/staff/{staffA.Id}/services")).StatusCode);

        // Staff -> 200 on GET, 403 on PUT
        Assert.Equal(
            HttpStatusCode.OK,
            (await staffClient.GetAsync($"/api/v1/businesses/{businessA.Id}/staff/{staffA.Id}/services")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await staffClient.PutAsJsonAsync(
                $"/api/v1/businesses/{businessA.Id}/staff/{staffA.Id}/services",
                new ReplaceStaffServicesRequest([]))).StatusCode);

        // Cross-business staffMemberId -> 404
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await ownerClient.GetAsync($"/api/v1/businesses/{businessB.Id}/staff/{staffA.Id}/services")).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await ownerClient.PutAsJsonAsync(
                $"/api/v1/businesses/{businessB.Id}/staff/{staffA.Id}/services",
                new ReplaceStaffServicesRequest([]))).StatusCode);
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
        string fullName,
        string? jobTitle)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/v1/businesses/{businessId}/staff",
            new CreateStaffMemberRequest(fullName, null, null, jobTitle));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var staff = await response.Content.ReadFromJsonAsync<StaffMemberResponse>(ApiJsonOptions);
        Assert.NotNull(staff);
        return staff;
    }

    private static async Task<ServiceResponse> CreateServiceAsync(
        HttpClient client,
        Guid businessId,
        string name,
        int durationMinutes,
        decimal price)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/v1/businesses/{businessId}/services",
            new CreateServiceRequest(name, null, durationMinutes, price));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var service = await response.Content.ReadFromJsonAsync<ServiceResponse>(ApiJsonOptions);
        Assert.NotNull(service);
        return service;
    }

    private static JsonSerializerOptions CreateApiJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        return options;
    }
}
