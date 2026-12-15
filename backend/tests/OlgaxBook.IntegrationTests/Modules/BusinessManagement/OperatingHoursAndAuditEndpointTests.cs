using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.DependencyInjection;

using OlgaxBook.Application.BusinessManagement.AuditLogs.Contracts;
using OlgaxBook.Application.BusinessManagement.OperatingHours.Abstractions;
using OlgaxBook.Application.BusinessManagement.OperatingHours.Contracts;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.BusinessManagement;

[Collection(PostgresTestCollection.Name)]
public sealed class OperatingHoursAndAuditEndpointTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();

    private readonly PostgresTestFixture _fixture;

    public OperatingHoursAndAuditEndpointTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task OperatingHours_GetPutReaderAndValidation_WorkEndToEndAgainstPostgres()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("hours-owner@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Colombo Salon", "colombo-salon");

        // 1. Default GET returns 7 days with empty periods
        var initialGet = await ownerClient.GetAsync($"/api/v1/businesses/{business.Id}/business-hours");
        Assert.Equal(HttpStatusCode.OK, initialGet.StatusCode);
        var initialHours = await initialGet.Content.ReadFromJsonAsync<BusinessOperatingHoursResponse>(ApiJsonOptions);
        Assert.NotNull(initialHours);
        Assert.Equal(7, initialHours.Days.Count);
        Assert.All(initialHours.Days, day => Assert.Empty(day.Periods));

        // 2. PUT replaces schedule with multiple non-overlapping periods on Monday & closed Sunday
        var validSchedule = new UpdateBusinessOperatingHoursRequest(
        [
            new UpdateDayOperatingHoursRequest("monday",
            [
                new UpdateOperatingHourPeriodRequest("09:00", "12:30"),
                new UpdateOperatingHourPeriodRequest("13:30", "18:00")
            ]),
            new UpdateDayOperatingHoursRequest("tuesday",
            [
                new UpdateOperatingHourPeriodRequest("09:00", "17:00")
            ]),
            new UpdateDayOperatingHoursRequest("sunday", [])
        ]);

        var putResponse = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/business-hours",
            validSchedule);
        Assert.Equal(HttpStatusCode.OK, putResponse.StatusCode);
        var saved = await putResponse.Content.ReadFromJsonAsync<BusinessOperatingHoursResponse>(ApiJsonOptions);
        Assert.NotNull(saved);

        var monday = Assert.Single(saved.Days, d => d.DayOfWeek == "monday");
        Assert.Equal(2, monday.Periods.Count);
        Assert.Equal("09:00", monday.Periods[0].StartTime);
        Assert.Equal("12:30", monday.Periods[0].EndTime);
        Assert.Equal("13:30", monday.Periods[1].StartTime);
        Assert.Equal("18:00", monday.Periods[1].EndTime);

        // 3. Rejects CloseTime <= OpenTime and overlapping periods (400 ValidationProblemDetails)
        var invalidSchedule = new UpdateBusinessOperatingHoursRequest(
        [
            new UpdateDayOperatingHoursRequest("monday",
            [
                new UpdateOperatingHourPeriodRequest("17:00", "09:00")
            ]),
            new UpdateDayOperatingHoursRequest("tuesday",
            [
                new UpdateOperatingHourPeriodRequest("09:00", "13:00"),
                new UpdateOperatingHourPeriodRequest("12:00", "17:00")
            ])
        ]);

        var invalidPut = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/business-hours",
            invalidSchedule);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPut.StatusCode);
        Assert.Equal("application/problem+json", invalidPut.Content.Headers.ContentType?.MediaType);
        using var errorJson = JsonDocument.Parse(await invalidPut.Content.ReadAsStringAsync());
        var errors = errorJson.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("monday", out _));
        Assert.True(errors.TryGetProperty("tuesday", out _));

        // 4. Cross-module IOperatingHoursReader returns weekly hours and applies full-day holiday override
        var holidayDate = new DateOnly(2026, 12, 21); // Monday
        var addHoliday = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/holidays",
            new CreateBusinessHolidayRequest(holidayDate, "Founders Day"));
        Assert.Equal(HttpStatusCode.Created, addHoliday.StatusCode);

        using var scope = _fixture.Factory.Services.CreateScope();
        var reader = scope.ServiceProvider.GetRequiredService<IOperatingHoursReader>();

        var normalMonday = await reader.GetEffectiveScheduleForDateAsync(business.Id, new DateOnly(2026, 12, 14));
        Assert.False(normalMonday.IsHoliday);
        Assert.Equal(2, normalMonday.Periods.Count);
        Assert.Equal(new TimeOnly(9, 0), normalMonday.Periods[0].StartTime);

        var holidayMonday = await reader.GetEffectiveScheduleForDateAsync(business.Id, holidayDate);
        Assert.True(holidayMonday.IsHoliday);
        Assert.Equal("Founders Day", holidayMonday.HolidayName);
        Assert.Empty(holidayMonday.Periods);
    }

    [Fact]
    public async Task Holidays_CrudDuplicateConflictAndAuditLogs_WorkEndToEndAgainstPostgres()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("holiday-owner@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Kandy Spa", "kandy-spa");

        var date = new DateOnly(2026, 12, 25);

        // Create holiday -> 201 Created
        var createResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/holidays",
            new CreateBusinessHolidayRequest(date, "Christmas Day"));
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = await createResp.Content.ReadFromJsonAsync<BusinessHolidayItemDto>(ApiJsonOptions);
        Assert.NotNull(created);
        Assert.Equal(date, created.Date);
        Assert.Equal("Christmas Day", created.Name);

        // Duplicate date in same business -> 409 Conflict
        var dupResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/holidays",
            new CreateBusinessHolidayRequest(date, "Duplicate Holiday"));
        Assert.Equal(HttpStatusCode.Conflict, dupResp.StatusCode);

        // List holidays -> contains created item
        var listResp = await ownerClient.GetAsync($"/api/v1/businesses/{business.Id}/holidays");
        Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
        var holidays = await listResp.Content.ReadFromJsonAsync<List<BusinessHolidayItemDto>>(ApiJsonOptions);
        Assert.NotNull(holidays);
        Assert.Single(holidays);
        Assert.Equal(created.Id, holidays[0].Id);

        // Delete holiday -> 204 No Content
        var deleteResp = await ownerClient.DeleteAsync($"/api/v1/businesses/{business.Id}/holidays/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResp.StatusCode);

        // Audit logs endpoint records the create & remove events
        var auditResp = await ownerClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/audit-logs?entityType=BusinessHoliday");
        Assert.Equal(HttpStatusCode.OK, auditResp.StatusCode);
        var auditPage = await auditResp.Content.ReadFromJsonAsync<PagedResponse<BusinessAuditLogItemDto>>(ApiJsonOptions);
        Assert.NotNull(auditPage);
        Assert.Equal(2, auditPage.TotalCount);
        Assert.All(auditPage.Items, item => Assert.Equal("BusinessHoliday", item.EntityType));
    }

    [Fact]
    public async Task OperatingHoursAndHolidays_EnforceRbacAndCrossBusinessIsolation()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("hours-rbac-owner@olgax.test");
        var (staffClient, staffUserId) = await CreateAuthenticatedUserClientAsync("hours-rbac-staff@olgax.test");
        var (outsiderClient, _) = await CreateAuthenticatedUserClientAsync("hours-rbac-outsider@olgax.test");

        var businessA = await CreateBusinessAsync(ownerClient, "Biz Alpha", "biz-alpha");
        var businessB = await CreateBusinessAsync(ownerClient, "Biz Beta", "biz-beta");

        var createInA = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessA.Id}/holidays",
            new CreateBusinessHolidayRequest(new DateOnly(2027, 1, 1), "New Year"));
        var holidayA = await createInA.Content.ReadFromJsonAsync<BusinessHolidayItemDto>(ApiJsonOptions);
        Assert.NotNull(holidayA);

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

        // Unauthenticated -> 401
        using var anonClient = _fixture.Factory.CreateClient();
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonClient.GetAsync($"/api/v1/businesses/{businessA.Id}/business-hours")).StatusCode);

        // Outsider -> 403
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await outsiderClient.GetAsync($"/api/v1/businesses/{businessA.Id}/business-hours")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await outsiderClient.GetAsync($"/api/v1/businesses/{businessA.Id}/holidays")).StatusCode);

        // Staff -> 200 on read, 403 on write & audit-logs
        Assert.Equal(
            HttpStatusCode.OK,
            (await staffClient.GetAsync($"/api/v1/businesses/{businessA.Id}/business-hours")).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await staffClient.GetAsync($"/api/v1/businesses/{businessA.Id}/holidays")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await staffClient.PutAsJsonAsync(
                $"/api/v1/businesses/{businessA.Id}/business-hours",
                new UpdateBusinessOperatingHoursRequest([]))).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await staffClient.PostAsJsonAsync(
                $"/api/v1/businesses/{businessA.Id}/holidays",
                new CreateBusinessHolidayRequest(new DateOnly(2027, 2, 4), "Independence Day"))).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await staffClient.DeleteAsync($"/api/v1/businesses/{businessA.Id}/holidays/{holidayA.Id}")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await staffClient.GetAsync($"/api/v1/businesses/{businessA.Id}/audit-logs")).StatusCode);

        // Cross-business holiday delete -> 404
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await ownerClient.DeleteAsync($"/api/v1/businesses/{businessB.Id}/holidays/{holidayA.Id}")).StatusCode);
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

    private static JsonSerializerOptions CreateApiJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        return options;
    }
}
