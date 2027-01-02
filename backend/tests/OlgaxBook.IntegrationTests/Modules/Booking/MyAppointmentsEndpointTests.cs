using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.EntityFrameworkCore;

using OlgaxBook.API.Controllers.Booking;
using OlgaxBook.Application.BusinessManagement.OperatingHours.Contracts;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Modules.Booking.Commands;
using OlgaxBook.Application.Modules.Booking.Queries;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Application.Modules.ResourceManagement.Services;
using OlgaxBook.Application.Modules.ResourceManagement.Staff;
using OlgaxBook.Application.Modules.ResourceManagement.StaffSchedules;
using OlgaxBook.Application.Modules.ResourceManagement.StaffServices;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.Booking;

[Collection(PostgresTestCollection.Name)]
public sealed class MyAppointmentsEndpointTests(PostgresTestFixture fixture) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();
    private static readonly TimeSpan ColomboOffset = TimeSpan.FromHours(5.5);

    public Task InitializeAsync() => fixture.ResetDatabaseAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task List_Unauthenticated_Returns401Unauthorized()
    {
        using var anon = fixture.Factory.CreateClient();
        var response = await anon.GetAsync("/api/v1/me/appointments");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AuthenticatedPublicBooking_AutoLinksMatchingEmail_AndIsolatesFromOtherEmailsAndUsers()
    {
        var (ownerClient, _) = await CreateUserClientAsync("myappt-owner@olgax.test", "Owner");
        var business = await CreateBusinessAsync(ownerClient, "Bloom Studio", "bloom-studio");

        var (customerClient, customerUserId) = await CreateUserClientAsync("alice@olgax.test", "Alice Silva");
        var (otherUserClient, _) = await CreateUserClientAsync("bob@olgax.test", "Bob Perera");

        var date = GetFutureColomboDate(3);
        var weekday = date.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, weekday, "09:00", "17:00");

        var service = await CreateServiceAsync(ownerClient, business.Id, "Haircut", 45, 2500m);
        var staff = await CreateStaffAsync(ownerClient, business.Id, "Kasun");
        await AssignStaffServicesAsync(ownerClient, business.Id, staff.Id, [service.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staff.Id, weekday, "09:00", "17:00");

        // 1. Alice books anonymously first -> creates unlinked BusinessCustomer with Original Guest name
        using var anonClient = fixture.Factory.CreateClient();
        var firstResp = await anonClient.PostAsJsonAsync(
            $"/api/v1/public/businesses/{business.Id}/appointments",
            new CreatePublicAppointmentRequest(
                ColomboToUtc(date, 10, 0),
                [new BookingServiceRequestItem(service.Id, staff.Id)],
                new BookingCustomerInput("Alice Original", "alice@olgax.test", "+94771112222")),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, firstResp.StatusCode);
        var firstBooked = await firstResp.Content.ReadFromJsonAsync<PublicAppointmentConfirmationResponse>(ApiJsonOptions);
        Assert.NotNull(firstBooked);

        // Before Alice signs in and books again, her portal is empty (customer row not linked yet)
        var beforeLink = await customerClient.GetFromJsonAsync<PagedResponse<MyAppointmentItemResponse>>(
            "/api/v1/me/appointments",
            ApiJsonOptions);
        Assert.NotNull(beforeLink);
        Assert.Equal(0, beforeLink.TotalCount);

        // 2. Alice signs in and books again with her own email -> auto-links existing customer without overwriting FullName
        var secondResp = await customerClient.PostAsJsonAsync(
            $"/api/v1/public/businesses/{business.Id}/appointments",
            new CreatePublicAppointmentRequest(
                ColomboToUtc(date, 11, 0),
                [new BookingServiceRequestItem(service.Id, staff.Id)],
                new BookingCustomerInput("Alice New", "ALICE@OLGAX.TEST", "+94779999999"),
                "Morning preferred"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, secondResp.StatusCode);

        // Verify DB preserved FullName/Phone and attached UserId
        await fixture.ExecuteDbContextAsync(async db =>
        {
            var customerRow = await db.BusinessCustomers
                .SingleAsync(c => c.BusinessId == business.Id && c.NormalizedEmail == "alice@olgax.test");
            Assert.Equal(customerUserId, customerRow.UserId);
            Assert.Equal("Alice Original", customerRow.FullName);
            Assert.Equal("+94771112222", customerRow.Phone);
        });

        // 3. Alice books on behalf of a friend (different email) -> must NOT hijack friend's row or violate unique index
        var friendResp = await customerClient.PostAsJsonAsync(
            $"/api/v1/public/businesses/{business.Id}/appointments",
            new CreatePublicAppointmentRequest(
                ColomboToUtc(date, 12, 0),
                [new BookingServiceRequestItem(service.Id, staff.Id)],
                new BookingCustomerInput("Friend Guest", "friend@olgax.test", null)),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, friendResp.StatusCode);

        await fixture.ExecuteDbContextAsync(async db =>
        {
            var friendRow = await db.BusinessCustomers
                .SingleAsync(c => c.BusinessId == business.Id && c.NormalizedEmail == "friend@olgax.test");
            Assert.Null(friendRow.UserId);
        });

        // Mark first appointment Cancelled so we can verify upcoming vs past scopes
        await fixture.ExecuteDbContextAsync(async db =>
        {
            var appt = await db.Appointments.SingleAsync(a => a.Id == firstBooked.AppointmentId);
            appt.Status = AppointmentStatus.Cancelled;
            appt.CancelledAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
        });

        // All returns both of Alice's appointments (and NOT friend's)
        var allPage = await customerClient.GetFromJsonAsync<PagedResponse<MyAppointmentItemResponse>>(
            "/api/v1/me/appointments?scope=all",
            ApiJsonOptions);
        Assert.NotNull(allPage);
        Assert.Equal(2, allPage.TotalCount);
        Assert.All(allPage.Items, item =>
        {
            Assert.Equal("Bloom Studio", item.BusinessName);
            Assert.Equal("bloom-studio", item.BusinessSlug);
        });

        // Upcoming excludes cancelled
        var upcomingPage = await customerClient.GetFromJsonAsync<PagedResponse<MyAppointmentItemResponse>>(
            "/api/v1/me/appointments?scope=upcoming",
            ApiJsonOptions);
        Assert.NotNull(upcomingPage);
        var upcomingItem = Assert.Single(upcomingPage.Items);
        Assert.Equal("Morning preferred", upcomingItem.CustomerNotes);

        // Past includes cancelled
        var pastPage = await customerClient.GetFromJsonAsync<PagedResponse<MyAppointmentItemResponse>>(
            "/api/v1/me/appointments?scope=past",
            ApiJsonOptions);
        Assert.NotNull(pastPage);
        var pastItem = Assert.Single(pastPage.Items);
        Assert.Equal(firstBooked.AppointmentId, pastItem.AppointmentId);

        // Cross-user isolation: Bob sees zero appointments
        var bobPage = await otherUserClient.GetFromJsonAsync<PagedResponse<MyAppointmentItemResponse>>(
            "/api/v1/me/appointments",
            ApiJsonOptions);
        Assert.NotNull(bobPage);
        Assert.Equal(0, bobPage.TotalCount);
    }

    private async Task<(HttpClient Client, Guid UserId)> CreateUserClientAsync(string email, string fullName)
    {
        using var anon = fixture.Factory.CreateClient();
        var reg = await anon.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterUserRequest(fullName, email, "Password123"));
        reg.EnsureSuccessStatusCode();
        var user = (await reg.Content.ReadFromJsonAsync<UserResponse>(ApiJsonOptions))!;
        var client = TestAuthHelper.CreateAuthenticatedClient(fixture.Factory, user.Id, user.Email);
        return (client, user.Id);
    }

    private static async Task<BusinessResponse> CreateBusinessAsync(HttpClient client, string name, string slug)
    {
        var resp = await client.PostAsJsonAsync(
            "/api/v1/businesses",
            new CreateBusinessRequest(name, slug, "Asia/Colombo", "LKR"),
            ApiJsonOptions);
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<BusinessResponse>(ApiJsonOptions))!;
    }

    private static async Task ConfigureHoursAsync(
        HttpClient client,
        Guid businessId,
        string weekdayKey,
        string openTime,
        string closeTime)
    {
        var resp = await client.PutAsJsonAsync(
            $"/api/v1/businesses/{businessId}/business-hours",
            new UpdateBusinessOperatingHoursRequest(
                [new UpdateDayOperatingHoursRequest(weekdayKey, [new UpdateOperatingHourPeriodRequest(openTime, closeTime)])]),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
    }

    private static async Task<ServiceResponse> CreateServiceAsync(
        HttpClient client,
        Guid businessId,
        string name,
        int durationMinutes,
        decimal price)
    {
        var resp = await client.PostAsJsonAsync(
            $"/api/v1/businesses/{businessId}/services",
            new CreateServiceRequest(name, null, durationMinutes, price),
            ApiJsonOptions);
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<ServiceResponse>(ApiJsonOptions))!;
    }

    private static async Task<StaffMemberResponse> CreateStaffAsync(
        HttpClient client,
        Guid businessId,
        string fullName)
    {
        var resp = await client.PostAsJsonAsync(
            $"/api/v1/businesses/{businessId}/staff",
            new CreateStaffMemberRequest(fullName, null, null, null),
            ApiJsonOptions);
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<StaffMemberResponse>(ApiJsonOptions))!;
    }

    private static async Task AssignStaffServicesAsync(
        HttpClient client,
        Guid businessId,
        Guid staffId,
        IReadOnlyList<Guid> serviceIds)
    {
        var resp = await client.PutAsJsonAsync(
            $"/api/v1/businesses/{businessId}/staff/{staffId}/services",
            new ReplaceStaffServicesRequest(serviceIds),
            ApiJsonOptions);
        resp.EnsureSuccessStatusCode();
    }

    private static async Task SetStaffWeekdayScheduleAsync(
        HttpClient client,
        Guid businessId,
        Guid staffId,
        string weekdayKey,
        string startTime,
        string endTime)
    {
        var resp = await client.PutAsJsonAsync(
            $"/api/v1/businesses/{businessId}/staff/{staffId}/schedules",
            new UpdateStaffScheduleRequest(
                [new UpdateStaffDayScheduleRequest(weekdayKey, [new UpdateStaffShiftRequest(startTime, endTime)])]),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
    }

    private static DateOnly GetFutureColomboDate(int daysAhead)
    {
        var colomboNow = DateTimeOffset.UtcNow.ToOffset(ColomboOffset);
        return DateOnly.FromDateTime(colomboNow.DateTime).AddDays(daysAhead);
    }

    private static DateTimeOffset ColomboToUtc(DateOnly date, int hour, int minute)
        => new DateTimeOffset(date.Year, date.Month, date.Day, hour, minute, 0, ColomboOffset).ToUniversalTime();

    private static JsonSerializerOptions CreateApiJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        return options;
    }
}
