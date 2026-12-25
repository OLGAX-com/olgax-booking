using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using OlgaxBook.API.Controllers.Booking;
using OlgaxBook.Application.BusinessManagement.OperatingHours.Contracts;
using OlgaxBook.Application.BusinessManagement.Settings.Contracts;
using OlgaxBook.Application.Modules.Booking.Commands;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Application.Modules.ResourceManagement.Customers;
using OlgaxBook.Application.Modules.ResourceManagement.Services;
using OlgaxBook.Application.Modules.ResourceManagement.Staff;
using OlgaxBook.Application.Modules.ResourceManagement.StaffSchedules;
using OlgaxBook.Application.Modules.ResourceManagement.StaffServices;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Infrastructure.Persistence;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.Booking;

/// <summary>
/// HTTP integration tests for <c>POST /api/v1/public/businesses/{businessId}/appointments</c>
/// (<c>OLGAXBOOK-36</c> / <c>M2-F03</c>) against real PostgreSQL 17.
/// </summary>
[Collection(PostgresTestCollection.Name)]
public sealed class PublicAppointmentsEndpointTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();
    private static readonly TimeSpan ColomboOffset = TimeSpan.FromHours(5.5);

    private readonly PostgresTestFixture _fixture;

    public PublicAppointmentsEndpointTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task CreatePublicAppointment_AnonymousMultiServiceRequest_Returns201WithPublicSafeConfirmationAndPersistsSnapshots()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("pub-book-ok@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Serene Retreat", "serene-retreat");

        var targetDate = GetFutureColomboDate(daysAhead: 3);
        var weekdayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, weekdayKey, "09:00", "14:00");

        var svc1 = await CreateServiceAsync(ownerClient, business.Id, "Herbal Cleanse", 30, 1500m);
        var svc2 = await CreateServiceAsync(ownerClient, business.Id, "Deep Tissue Ritual", 45, 3500m);

        var staffA = await CreateStaffAsync(ownerClient, business.Id, "Kasun Perera");
        var staffB = await CreateStaffAsync(ownerClient, business.Id, "Nadia Silva");

        await AssignStaffServicesAsync(ownerClient, business.Id, staffA.Id, [svc1.Id]);
        await AssignStaffServicesAsync(ownerClient, business.Id, staffB.Id, [svc2.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staffA.Id, weekdayKey, "09:00", "14:00");
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staffB.Id, weekdayKey, "09:00", "14:00");

        // Pre-seed an existing customer profile to ensure D7 reuses without leaking stored PII/Phone on public response.
        var existingCustomerResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/customers",
            new CreateCustomerRequest("Existing VIP", "returning@olgax.test", "+94779999999", null),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, existingCustomerResp.StatusCode);

        using var anonClient = _fixture.Factory.CreateClient();
        var startsAtUtc = ColomboToUtc(targetDate, 10, 0);

        var httpResponse = await anonClient.PostAsJsonAsync(
            $"/api/v1/public/businesses/{business.Id}/appointments",
            new CreatePublicAppointmentRequest(
                StartsAtUtc: startsAtUtc,
                Services:
                [
                    new BookingServiceRequestItem(svc1.Id, staffA.Id),
                    new BookingServiceRequestItem(svc2.Id, StaffMemberId: null)
                ],
                Customer: new BookingCustomerInput(
                    FullName: "  Guest Submitted Name  ",
                    Email: "  RETURNING@OLGAX.TEST  ",
                    Phone: "+94771111111"),
                CustomerNotes: "  Window seat please  "),
            ApiJsonOptions);

        Assert.Equal(HttpStatusCode.Created, httpResponse.StatusCode);

        var rawBody = await httpResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain("+94779999999", rawBody, StringComparison.Ordinal);
        Assert.DoesNotContain("Existing VIP", rawBody, StringComparison.Ordinal);

        var confirmation = JsonSerializer.Deserialize<PublicAppointmentConfirmationResponse>(rawBody, ApiJsonOptions);
        Assert.NotNull(confirmation);
        Assert.Equal(startsAtUtc, confirmation.StartsAtUtc);
        Assert.Equal(ColomboToUtc(targetDate, 11, 15), confirmation.EndsAtUtc);
        Assert.Equal("Asia/Colombo", confirmation.BusinessTimeZoneId);
        Assert.Equal(AppointmentStatus.Pending, confirmation.Status);
        Assert.Equal(5000m, confirmation.TotalAmount.Amount);
        Assert.Equal("LKR", confirmation.TotalAmount.Currency);
        Assert.Equal("Guest Submitted Name", confirmation.Customer.FullName);
        Assert.Equal("returning@olgax.test", confirmation.Customer.Email);
        Assert.Equal("Window seat please", confirmation.CustomerNotes);

        Assert.Equal(2, confirmation.Services.Count);
        Assert.Equal((1, "Herbal Cleanse", 30, 1500m, staffA.Id, "Kasun Perera"),
            (confirmation.Services[0].SequenceOrder, confirmation.Services[0].ServiceName, confirmation.Services[0].DurationMinutes, confirmation.Services[0].UnitPrice.Amount, confirmation.Services[0].StaffMemberId, confirmation.Services[0].StaffName));
        Assert.Equal((2, "Deep Tissue Ritual", 45, 3500m, staffB.Id, "Nadia Silva"),
            (confirmation.Services[1].SequenceOrder, confirmation.Services[1].ServiceName, confirmation.Services[1].DurationMinutes, confirmation.Services[1].UnitPrice.Amount, confirmation.Services[1].StaffMemberId, confirmation.Services[1].StaffName));

        // Verify PostgreSQL state & D7 preservation
        using var scope = _fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OlgaxBookDbContext>();
        var saved = await db.Appointments
            .AsNoTracking()
            .Include(a => a.BusinessCustomer)
            .Include(a => a.AppointmentServices)
            .SingleAsync(a => a.Id == confirmation.AppointmentId);

        Assert.Equal(BookingSource.PublicBooking, saved.BookingSource);
        Assert.Equal(5000m, saved.TotalAmount);
        Assert.Equal("Existing VIP", saved.BusinessCustomer.FullName);
        Assert.Equal("+94779999999", saved.BusinessCustomer.Phone);
        Assert.Equal(2, saved.AppointmentServices.Count);
    }

    [Fact]
    public async Task CreatePublicAppointment_MissingEmailOrEmptyServices_Returns400ValidationProblemDetails()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("pub-book-400@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Validation Spa", "validation-spa");

        var targetDate = GetFutureColomboDate(daysAhead: 3);
        var weekdayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, weekdayKey, "09:00", "14:00");
        var svc = await CreateServiceAsync(ownerClient, business.Id, "Express Trim", 30, 1000m);
        var staff = await CreateStaffAsync(ownerClient, business.Id, "Kasun Perera");
        await AssignStaffServicesAsync(ownerClient, business.Id, staff.Id, [svc.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staff.Id, weekdayKey, "09:00", "14:00");

        using var anonClient = _fixture.Factory.CreateClient();

        // Missing guest email -> 400 ValidationProblemDetails (D7 requires email on public booking)
        var missingEmailResp = await anonClient.PostAsJsonAsync(
            $"/api/v1/public/businesses/{business.Id}/appointments",
            new CreatePublicAppointmentRequest(
                StartsAtUtc: ColomboToUtc(targetDate, 10, 0),
                Services: [new BookingServiceRequestItem(svc.Id, null)],
                Customer: new BookingCustomerInput("No Email Guest", Email: "   ")),
            ApiJsonOptions);

        Assert.Equal(HttpStatusCode.BadRequest, missingEmailResp.StatusCode);
        using var missingEmailDoc = await JsonDocument.ParseAsync(await missingEmailResp.Content.ReadAsStreamAsync());
        Assert.True(missingEmailDoc.RootElement.TryGetProperty("traceId", out _));
        Assert.True(missingEmailDoc.RootElement.TryGetProperty("errors", out _));

        // Empty services -> 400 ValidationProblemDetails
        var emptyServicesResp = await anonClient.PostAsJsonAsync(
            $"/api/v1/public/businesses/{business.Id}/appointments",
            new CreatePublicAppointmentRequest(
                StartsAtUtc: ColomboToUtc(targetDate, 10, 0),
                Services: Array.Empty<BookingServiceRequestItem>(),
                Customer: new BookingCustomerInput("Guest", "guest@olgax.test")),
            ApiJsonOptions);

        Assert.Equal(HttpStatusCode.BadRequest, emptyServicesResp.StatusCode);
        using var emptyServicesDoc = await JsonDocument.ParseAsync(await emptyServicesResp.Content.ReadAsStreamAsync());
        Assert.True(emptyServicesDoc.RootElement.TryGetProperty("traceId", out _));
    }

    [Fact]
    public async Task CreatePublicAppointment_UnknownBusiness_Returns404_AndPublicBookingDisabled_Returns409()
    {
        using var anonClient = _fixture.Factory.CreateClient();

        var notFoundResp = await anonClient.PostAsJsonAsync(
            $"/api/v1/public/businesses/{Guid.NewGuid()}/appointments",
            new CreatePublicAppointmentRequest(
                StartsAtUtc: DateTimeOffset.UtcNow.AddDays(2),
                Services: [new BookingServiceRequestItem(Guid.NewGuid(), null)],
                Customer: new BookingCustomerInput("Guest", "guest@olgax.test")),
            ApiJsonOptions);

        Assert.Equal(HttpStatusCode.NotFound, notFoundResp.StatusCode);

        // Now create business and turn off PublicBookingEnabled -> 409 PUBLIC_BOOKING_DISABLED
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("pub-book-409cfg@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Private Studio", "private-studio");
        var targetDate = GetFutureColomboDate(daysAhead: 3);
        var weekdayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, weekdayKey, "09:00", "14:00");
        var svc = await CreateServiceAsync(ownerClient, business.Id, "VIP Consultation", 30, 2000m);

        var disableResp = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/settings",
            new UpdateBusinessSettingsRequest(
                new BookingPoliciesDto(false, 60, 90, 30, 24, false),
                new NotificationPoliciesDto(true, true, true, 24)),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, disableResp.StatusCode);

        var disabledBookingResp = await anonClient.PostAsJsonAsync(
            $"/api/v1/public/businesses/{business.Id}/appointments",
            new CreatePublicAppointmentRequest(
                StartsAtUtc: ColomboToUtc(targetDate, 10, 0),
                Services: [new BookingServiceRequestItem(svc.Id, null)],
                Customer: new BookingCustomerInput("Guest", "guest@olgax.test")),
            ApiJsonOptions);

        Assert.Equal(HttpStatusCode.Conflict, disabledBookingResp.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await disabledBookingResp.Content.ReadAsStreamAsync());
        Assert.Equal("PUBLIC_BOOKING_DISABLED", doc.RootElement.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(doc.RootElement.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task CreatePublicAppointment_TwoSimultaneousHttpRequestsForSameSlot_YieldsOne201AndOne409ProblemDetails()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("pub-book-race@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Race Check Studio", "race-check-studio");

        var targetDate = GetFutureColomboDate(daysAhead: 3);
        var weekdayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, weekdayKey, "09:00", "14:00");

        var svc = await CreateServiceAsync(ownerClient, business.Id, "Express Cut", 30, 1500m);
        var staff = await CreateStaffAsync(ownerClient, business.Id, "Sahan Perera");
        await AssignStaffServicesAsync(ownerClient, business.Id, staff.Id, [svc.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staff.Id, weekdayKey, "09:00", "14:00");

        var slotStartUtc = ColomboToUtc(targetDate, 10, 0);
        var ready1 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ready2 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<(HttpStatusCode Status, string Body)> SendAsync(
            TaskCompletionSource readySignal,
            string email)
        {
            using var client = _fixture.Factory.CreateClient();
            var payload = new CreatePublicAppointmentRequest(
                StartsAtUtc: slotStartUtc,
                Services: [new BookingServiceRequestItem(svc.Id, staff.Id)],
                Customer: new BookingCustomerInput("Race Guest", email));

            readySignal.TrySetResult();
            await startGate.Task;

            var response = await client.PostAsJsonAsync(
                $"/api/v1/public/businesses/{business.Id}/appointments",
                payload,
                ApiJsonOptions);

            var body = await response.Content.ReadAsStringAsync();
            return (response.StatusCode, body);
        }

        var task1 = Task.Run(() => SendAsync(ready1, "race-http-1@olgax.test"));
        var task2 = Task.Run(() => SendAsync(ready2, "race-http-2@olgax.test"));

        await Task.WhenAll(ready1.Task, ready2.Task);
        startGate.TrySetResult();

        var results = await Task.WhenAll(task1, task2);

        var created = results.Where(r => r.Status == HttpStatusCode.Created).ToList();
        var conflicts = results.Where(r => r.Status == HttpStatusCode.Conflict).ToList();

        Assert.Single(created);
        Assert.Single(conflicts);

        using var conflictDoc = JsonDocument.Parse(conflicts[0].Body);
        Assert.Equal(409, conflictDoc.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("SLOT_UNAVAILABLE", conflictDoc.RootElement.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(conflictDoc.RootElement.GetProperty("traceId").GetString()));

        using var scope = _fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OlgaxBookDbContext>();
        Assert.Equal(1, await db.Appointments.CountAsync(a => a.BusinessId == business.Id));
    }

    private static DateOnly GetFutureColomboDate(int daysAhead)
    {
        var colomboNow = DateTimeOffset.UtcNow.ToOffset(ColomboOffset);
        return DateOnly.FromDateTime(colomboNow.DateTime).AddDays(daysAhead);
    }

    private static DateTimeOffset ColomboToUtc(DateOnly date, int hour, int minute)
        => new DateTimeOffset(date.Year, date.Month, date.Day, hour, minute, 0, ColomboOffset)
            .ToUniversalTime();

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

    private static async Task ConfigureHoursAsync(
        HttpClient client,
        Guid businessId,
        string weekdayKey,
        string startTime,
        string endTime)
    {
        var response = await client.PutAsJsonAsync(
            $"/api/v1/businesses/{businessId}/business-hours",
            new UpdateBusinessOperatingHoursRequest(
                [new UpdateDayOperatingHoursRequest(weekdayKey, [new UpdateOperatingHourPeriodRequest(startTime, endTime)])]),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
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
            new CreateServiceRequest(name, null, durationMinutes, price),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var service = await response.Content.ReadFromJsonAsync<ServiceResponse>(ApiJsonOptions);
        Assert.NotNull(service);
        return service;
    }

    private static async Task<StaffMemberResponse> CreateStaffAsync(
        HttpClient client,
        Guid businessId,
        string fullName)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/v1/businesses/{businessId}/staff",
            new CreateStaffMemberRequest(fullName, null, null, null),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var staff = await response.Content.ReadFromJsonAsync<StaffMemberResponse>(ApiJsonOptions);
        Assert.NotNull(staff);
        return staff;
    }

    private static async Task AssignStaffServicesAsync(
        HttpClient client,
        Guid businessId,
        Guid staffMemberId,
        IReadOnlyList<Guid> serviceIds)
    {
        var response = await client.PutAsJsonAsync(
            $"/api/v1/businesses/{businessId}/staff/{staffMemberId}/services",
            new ReplaceStaffServicesRequest(serviceIds),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task SetStaffWeekdayScheduleAsync(
        HttpClient client,
        Guid businessId,
        Guid staffMemberId,
        string weekdayKey,
        string startTime,
        string endTime)
    {
        var response = await client.PutAsJsonAsync(
            $"/api/v1/businesses/{businessId}/staff/{staffMemberId}/schedules",
            new UpdateStaffScheduleRequest(
                [new UpdateStaffDayScheduleRequest(weekdayKey, [new UpdateStaffShiftRequest(startTime, endTime)])]),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static JsonSerializerOptions CreateApiJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        return options;
    }
}
