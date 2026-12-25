using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.DependencyInjection;

using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Application.Modules.ResourceManagement.Staff;
using OlgaxBook.Application.Modules.ResourceManagement.StaffSchedules;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.ResourceManagement;

[Collection(PostgresTestCollection.Name)]
public sealed class StaffSchedulesEndpointTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();

    private readonly PostgresTestFixture _fixture;

    public StaffSchedulesEndpointTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task GetAndPut_PersistsLocalTimesWithoutUtcDrift_AndRejectsInvalidOrOverlappingShifts()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("sched-owner@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Colombo Salon", "colombo-sched");
        var staff = await CreateStaffAsync(ownerClient, business.Id, "Dinu Stylist");

        // 1. Default GET returns 7 empty days + Asia/Colombo timezone
        var initialGet = await ownerClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/staff/{staff.Id}/schedules");
        Assert.Equal(HttpStatusCode.OK, initialGet.StatusCode);
        var initial = await initialGet.Content.ReadFromJsonAsync<StaffScheduleResponse>(ApiJsonOptions);
        Assert.NotNull(initial);
        Assert.Equal("Asia/Colombo", initial.BusinessTimeZone);
        Assert.Equal(7, initial.Days.Count);
        Assert.All(initial.Days, d => Assert.Empty(d.Shifts));

        // 2. PUT multi-shift Monday + single-shift Tuesday with effective date bounds
        var validSchedule = new UpdateStaffScheduleRequest(
        [
            new UpdateStaffDayScheduleRequest("monday",
            [
                new UpdateStaffShiftRequest("09:00", "12:30"),
                new UpdateStaffShiftRequest("13:30", "18:00")
            ]),
            new UpdateStaffDayScheduleRequest("tuesday",
            [
                new UpdateStaffShiftRequest(
                    "10:00",
                    "16:00",
                    new DateOnly(2026, 12, 1),
                    new DateOnly(2027, 3, 31))
            ]),
            new UpdateStaffDayScheduleRequest("sunday", [])
        ]);

        var putResp = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/staff/{staff.Id}/schedules",
            validSchedule);
        Assert.Equal(HttpStatusCode.OK, putResp.StatusCode);

        // Verify local clock strings round-trip identically from PostgreSQL (no +05:30 UTC drift)
        var afterGet = await ownerClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/staff/{staff.Id}/schedules");
        Assert.Equal(HttpStatusCode.OK, afterGet.StatusCode);
        var saved = await afterGet.Content.ReadFromJsonAsync<StaffScheduleResponse>(ApiJsonOptions);
        Assert.NotNull(saved);

        var monday = Assert.Single(saved.Days, d => d.DayOfWeek == "monday");
        Assert.Equal(2, monday.Shifts.Count);
        Assert.Equal("09:00", monday.Shifts[0].StartTime);
        Assert.Equal("12:30", monday.Shifts[0].EndTime);
        Assert.Equal("13:30", monday.Shifts[1].StartTime);
        Assert.Equal("18:00", monday.Shifts[1].EndTime);

        var tuesday = Assert.Single(saved.Days, d => d.DayOfWeek == "tuesday");
        var tuesShift = Assert.Single(tuesday.Shifts);
        Assert.Equal("10:00", tuesShift.StartTime);
        Assert.Equal("16:00", tuesShift.EndTime);
        Assert.Equal(new DateOnly(2026, 12, 1), tuesShift.EffectiveFrom);
        Assert.Equal(new DateOnly(2027, 3, 31), tuesShift.EffectiveTo);

        // 3. Reject EndTime <= StartTime and overlapping shifts with 400 ValidationProblemDetails
        var invalidSchedule = new UpdateStaffScheduleRequest(
        [
            new UpdateStaffDayScheduleRequest("monday",
            [
                new UpdateStaffShiftRequest("18:00", "09:00")
            ]),
            new UpdateStaffDayScheduleRequest("tuesday",
            [
                new UpdateStaffShiftRequest("09:00", "14:00"),
                new UpdateStaffShiftRequest("13:00", "17:00")
            ])
        ]);

        var invalidPut = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/staff/{staff.Id}/schedules",
            invalidSchedule);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPut.StatusCode);
        Assert.Equal("application/problem+json", invalidPut.Content.Headers.ContentType?.MediaType);
        using var doc = JsonDocument.Parse(await invalidPut.Content.ReadAsStringAsync());
        var errors = doc.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("monday", out _));
        Assert.True(errors.TryGetProperty("tuesday", out _));
    }

    [Fact]
    public async Task RbacAndViewOwnScoping_EnforcesStaffOwnOnly403AndCrossBusiness404()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("sched-rbac-owner@olgax.test");
        var (staffClient, staffUserId) = await CreateAuthenticatedUserClientAsync("sched-rbac-staff@olgax.test");
        var (outsiderClient, _) = await CreateAuthenticatedUserClientAsync("sched-rbac-outsider@olgax.test");

        var businessA = await CreateBusinessAsync(ownerClient, "Sched Alpha", "sched-alpha");
        var businessB = await CreateBusinessAsync(ownerClient, "Sched Beta", "sched-beta");

        var ownStaff = await CreateStaffAsync(ownerClient, businessA.Id, "Linked Staff");
        var otherStaff = await CreateStaffAsync(ownerClient, businessA.Id, "Unlinked Staff");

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
            (await anonClient.GetAsync($"/api/v1/businesses/{businessA.Id}/staff/{ownStaff.Id}/schedules")).StatusCode);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await outsiderClient.GetAsync($"/api/v1/businesses/{businessA.Id}/staff/{ownStaff.Id}/schedules")).StatusCode);

        // Staff -> 200 on OWN linked schedule, 403 on OTHER staff's schedule, 403 on PUT
        Assert.Equal(
            HttpStatusCode.OK,
            (await staffClient.GetAsync($"/api/v1/businesses/{businessA.Id}/staff/{ownStaff.Id}/schedules")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await staffClient.GetAsync($"/api/v1/businesses/{businessA.Id}/staff/{otherStaff.Id}/schedules")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await staffClient.PutAsJsonAsync(
                $"/api/v1/businesses/{businessA.Id}/staff/{ownStaff.Id}/schedules",
                new UpdateStaffScheduleRequest([]))).StatusCode);

        // Cross-business staffMemberId -> 404
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await ownerClient.GetAsync($"/api/v1/businesses/{businessB.Id}/staff/{ownStaff.Id}/schedules")).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await ownerClient.PutAsJsonAsync(
                $"/api/v1/businesses/{businessB.Id}/staff/{ownStaff.Id}/schedules",
                new UpdateStaffScheduleRequest([]))).StatusCode);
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
