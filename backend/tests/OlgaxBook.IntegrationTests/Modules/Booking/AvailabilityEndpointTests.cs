using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using OlgaxBook.Application.BusinessManagement.OperatingHours.Contracts;
using OlgaxBook.Application.BusinessManagement.Settings.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Modules.Booking.Availability;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Application.Modules.ResourceManagement.Customers;
using OlgaxBook.Application.Modules.ResourceManagement.Services;
using OlgaxBook.Application.Modules.ResourceManagement.Staff;
using OlgaxBook.Application.Modules.ResourceManagement.StaffExceptions;
using OlgaxBook.Application.Modules.ResourceManagement.StaffSchedules;
using OlgaxBook.Application.Modules.ResourceManagement.StaffServices;
using OlgaxBook.Domain.Modules.Booking.Entities;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.ResourceManagement.Enums;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.Booking;

[Collection(PostgresTestCollection.Name)]
public sealed class AvailabilityEndpointTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();
    private static readonly TimeSpan ColomboOffset = TimeSpan.FromHours(5.5);

    private readonly PostgresTestFixture _fixture;

    public AvailabilityEndpointTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task PublicQuery_MultiServiceSequentialWithBlockedLeaveAndBooking_ReturnsAccurateSlotsAndZeroPii()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("avail-owner@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Studio Availability", "studio-avail");

        // Target date 3 days from Colombo today so it sits inside default MaxAdvanceDays (90) and past MinLeadTimeMinutes (60).
        var targetDate = GetFutureColomboDate(daysAhead: 3);
        var weekdayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();

        // Business operating hours: 09:00 - 12:00 on target weekday.
        var hoursResp = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/business-hours",
            new UpdateBusinessOperatingHoursRequest(
                [new UpdateDayOperatingHoursRequest(weekdayKey, [new UpdateOperatingHourPeriodRequest("09:00", "12:00")])]),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, hoursResp.StatusCode);

        // Two services: Cut (30m) + Color (45m) = 75m sequential chain
        var svc1 = await CreateServiceAsync(ownerClient, business.Id, "Haircut", 30, 1500m);
        var svc2 = await CreateServiceAsync(ownerClient, business.Id, "Coloring", 45, 3500m);

        // Two staff members with PII on file (must NEVER leak in public availability response!)
        var staffA = await CreateStaffAsync(ownerClient, business.Id, "Kasun Perera", "kasun.secret@olgax.test", "+94770001111");
        var staffB = await CreateStaffAsync(ownerClient, business.Id, "Nadia Silva", "nadia.secret@olgax.test", "+94770002222");

        // Staff A handles svc1; Staff B handles svc2.
        await AssignStaffServicesAsync(ownerClient, business.Id, staffA.Id, [svc1.Id]);
        await AssignStaffServicesAsync(ownerClient, business.Id, staffB.Id, [svc2.Id]);

        // Both work 09:00 - 12:00 on target weekday.
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staffA.Id, weekdayKey, "09:00", "12:00");
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staffB.Id, weekdayKey, "09:00", "12:00");

        // Staff A has Blocked leave 10:00 - 11:00 local.
        var blockResponse = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/staff/{staffA.Id}/exceptions",
            new CreateStaffExceptionRequest(
                ColomboToUtc(targetDate, 10, 0),
                ColomboToUtc(targetDate, 11, 0),
                StaffAvailabilityExceptionType.Blocked,
                "Personal break"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, blockResponse.StatusCode);

        // Staff B has an existing Confirmed appointment 09:00 - 10:15 local.
        var customerResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/customers",
            new CreateCustomerRequest("Secret Guest", "guest.secret@olgax.test", "+94779999999", null),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, customerResp.StatusCode);
        var customer = await customerResp.Content.ReadFromJsonAsync<BusinessCustomerResponse>(ApiJsonOptions);
        Assert.NotNull(customer);

        await SeedConfirmedAppointmentAsync(
            business.Id,
            customer.Id,
            svc2.Id,
            staffB.Id,
            svc2.Name,
            svc2.DurationMinutes,
            svc2.Price.Amount,
            ColomboToUtc(targetDate, 9, 0),
            ColomboToUtc(targetDate, 10, 15));

        // SlotIntervalMinutes = 30 -> candidate starts are 09:00, 09:30, 10:00, 10:30, 11:00, 11:30.
        // - 09:00: S1 (09:00-09:30 A ok), S2 (09:30-10:15 B booked) -> excluded
        // - 09:30: S1 (09:30-10:00 A ok), S2 (10:00-10:45 B booked 10:00-10:15) -> excluded
        // - 10:00, 10:30: A blocked (10:00-11:00) -> excluded
        // - 11:00: S1 (11:00-11:30 A ok), S2 (11:30-12:15 B overflows 12:00) ->Wait: extend hours to 12:30 so 11:00 succeeds!
        hoursResp = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/business-hours",
            new UpdateBusinessOperatingHoursRequest(
                [new UpdateDayOperatingHoursRequest(weekdayKey, [new UpdateOperatingHourPeriodRequest("09:00", "12:30")])]),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, hoursResp.StatusCode);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staffA.Id, weekdayKey, "09:00", "12:30");
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staffB.Id, weekdayKey, "09:00", "12:30");

        // Now with 12:30 closing:
        // - 11:00 -> S1 11:00-11:30 (A), S2 11:30-12:15 (B) -> VALID!
        // - 11:30 -> S1 11:30-12:00 (A), S2 12:00-12:45 (overflows 12:30) -> excluded.
        using var anonClient = _fixture.Factory.CreateClient();
        var queryResponse = await anonClient.PostAsJsonAsync(
            $"/api/v1/public/businesses/{business.Id}/availability/query",
            new QueryAvailabilityRequest(
                Date: targetDate,
                Services:
                [
                    new QueryAvailabilityServiceItem(svc1.Id, staffA.Id),
                    new QueryAvailabilityServiceItem(svc2.Id, null) // Any available -> resolves to Staff B
                ]),
            ApiJsonOptions);

        Assert.Equal(HttpStatusCode.OK, queryResponse.StatusCode);
        var rawBody = await queryResponse.Content.ReadAsStringAsync();

        // Public safety: zero staff/customer PII leaked.
        Assert.DoesNotContain("kasun.secret@olgax.test", rawBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("nadia.secret@olgax.test", rawBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("guest.secret@olgax.test", rawBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("+9477", rawBody, StringComparison.OrdinalIgnoreCase);

        var body = JsonSerializer.Deserialize<AvailabilityResponse>(rawBody, ApiJsonOptions);
        Assert.NotNull(body);
        Assert.Equal(targetDate, body.Date);
        Assert.Equal("Asia/Colombo", body.BusinessTimeZoneId);
        Assert.Equal(75, body.TotalDurationMinutes);

        var onlySlot = Assert.Single(body.Slots);
        Assert.Equal(ColomboToUtc(targetDate, 11, 0), onlySlot.StartsAtUtc);
        Assert.Equal(ColomboToUtc(targetDate, 12, 15), onlySlot.EndsAtUtc);
        Assert.Equal(2, onlySlot.ServiceSegments.Count);
        Assert.Equal((svc1.Id, 1, staffA.Id), (onlySlot.ServiceSegments[0].ServiceId, onlySlot.ServiceSegments[0].SequenceOrder, onlySlot.ServiceSegments[0].AvailableStaffMemberId));
        Assert.Equal((svc2.Id, 2, staffB.Id), (onlySlot.ServiceSegments[1].ServiceId, onlySlot.ServiceSegments[1].SequenceOrder, onlySlot.ServiceSegments[1].AvailableStaffMemberId));
    }

    [Fact]
    public async Task PublicQuery_HolidayAndPublicBookingDisabled_ReturnEmptySlots_WhileInternalStillComputes()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("avail-policy@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Policy Studio", "policy-studio");

        var targetDate = GetFutureColomboDate(daysAhead: 4);
        var weekdayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();

        await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/business-hours",
            new UpdateBusinessOperatingHoursRequest(
                [new UpdateDayOperatingHoursRequest(weekdayKey, [new UpdateOperatingHourPeriodRequest("09:00", "11:00")])]),
            ApiJsonOptions);

        var svc = await CreateServiceAsync(ownerClient, business.Id, "Trim", 30, 1000m);
        var staff = await CreateStaffAsync(ownerClient, business.Id, "Amal Stylist", null, null);
        await AssignStaffServicesAsync(ownerClient, business.Id, staff.Id, [svc.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staff.Id, weekdayKey, "09:00", "11:00");

        // Disable public booking via M5 settings.
        var settingsResp = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/settings",
            new UpdateBusinessSettingsRequest(
                new BookingPoliciesDto(false, 60, 90, 30, 24, false),
                new NotificationPoliciesDto(true, true, true, 24)),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, settingsResp.StatusCode);

        var queryPayload = new QueryAvailabilityRequest(
            targetDate,
            [new QueryAvailabilityServiceItem(svc.Id)]);

        using var anonClient = _fixture.Factory.CreateClient();
        var publicDisabledResp = await anonClient.PostAsJsonAsync(
            $"/api/v1/public/businesses/{business.Id}/availability/query",
            queryPayload,
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, publicDisabledResp.StatusCode);
        var publicDisabledBody = await publicDisabledResp.Content.ReadFromJsonAsync<AvailabilityResponse>(ApiJsonOptions);
        Assert.NotNull(publicDisabledBody);
        Assert.Empty(publicDisabledBody.Slots);

        // Authenticated internal endpoint still returns available slots for staff scheduling.
        var internalResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/availability/query",
            queryPayload,
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, internalResp.StatusCode);
        var internalBody = await internalResp.Content.ReadFromJsonAsync<AvailabilityResponse>(ApiJsonOptions);
        Assert.NotNull(internalBody);
        Assert.NotEmpty(internalBody.Slots);

        // Re-enable public booking, then add a BusinessHoliday on targetDate -> both routes return empty.
        var reenableResp = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/settings",
            new UpdateBusinessSettingsRequest(
                new BookingPoliciesDto(true, 60, 90, 30, 24, false),
                new NotificationPoliciesDto(true, true, true, 24)),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, reenableResp.StatusCode);

        var holidayResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/holidays",
            new CreateBusinessHolidayRequest(targetDate, "Poya Day"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, holidayResp.StatusCode);

        var publicHolidayResp = await anonClient.PostAsJsonAsync(
            $"/api/v1/public/businesses/{business.Id}/availability/query",
            queryPayload,
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, publicHolidayResp.StatusCode);
        var publicHolidayBody = await publicHolidayResp.Content.ReadFromJsonAsync<AvailabilityResponse>(ApiJsonOptions);
        Assert.NotNull(publicHolidayBody);
        Assert.Empty(publicHolidayBody.Slots);
    }

    [Fact]
    public async Task ExcludeAppointmentId_IgnoredOnPublicRoute_AndHonoredOnAuthenticatedRoute()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("avail-excl@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Reschedule Salon", "reschedule-salon");

        var targetDate = GetFutureColomboDate(daysAhead: 5);
        var weekdayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();

        await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/business-hours",
            new UpdateBusinessOperatingHoursRequest(
                [new UpdateDayOperatingHoursRequest(weekdayKey, [new UpdateOperatingHourPeriodRequest("09:00", "10:00")])]),
            ApiJsonOptions);

        var svc = await CreateServiceAsync(ownerClient, business.Id, "Consultation", 60, 2000m);
        var staff = await CreateStaffAsync(ownerClient, business.Id, "Saman Barber", null, null);
        await AssignStaffServicesAsync(ownerClient, business.Id, staff.Id, [svc.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staff.Id, weekdayKey, "09:00", "10:00");

        var custResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/customers",
            new CreateCustomerRequest("Walk In", null, null, null),
            ApiJsonOptions);
        var customer = await custResp.Content.ReadFromJsonAsync<BusinessCustomerResponse>(ApiJsonOptions);
        Assert.NotNull(customer);

        var appointmentId = await SeedConfirmedAppointmentAsync(
            business.Id,
            customer.Id,
            svc.Id,
            staff.Id,
            svc.Name,
            svc.DurationMinutes,
            svc.Price.Amount,
            ColomboToUtc(targetDate, 9, 0),
            ColomboToUtc(targetDate, 10, 0));

        var payloadWithExclude = new QueryAvailabilityRequest(
            targetDate,
            [new QueryAvailabilityServiceItem(svc.Id, staff.Id)],
            ExcludeAppointmentId: appointmentId);

        // Public route MUST ignore ExcludeAppointmentId -> 09:00 stays occupied -> slots empty.
        using var anonClient = _fixture.Factory.CreateClient();
        var publicResp = await anonClient.PostAsJsonAsync(
            $"/api/v1/public/businesses/{business.Id}/availability/query",
            payloadWithExclude,
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, publicResp.StatusCode);
        var publicBody = await publicResp.Content.ReadFromJsonAsync<AvailabilityResponse>(ApiJsonOptions);
        Assert.NotNull(publicBody);
        Assert.Empty(publicBody.Slots);

        // Internal route MUST honor ExcludeAppointmentId -> 09:00 becomes available!
        var internalResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/availability/query",
            payloadWithExclude,
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, internalResp.StatusCode);
        var internalBody = await internalResp.Content.ReadFromJsonAsync<AvailabilityResponse>(ApiJsonOptions);
        Assert.NotNull(internalBody);
        var slot = Assert.Single(internalBody.Slots);
        Assert.Equal(ColomboToUtc(targetDate, 9, 0), slot.StartsAtUtc);
    }

    [Fact]
    public async Task ValidationAndAuthorization_Enforces400_401_403_404_AndCrossBusinessIsolation()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("avail-sec-a@olgax.test");
        var businessA = await CreateBusinessAsync(ownerClient, "Sec Business A", "sec-business-a");
        var svcA = await CreateServiceAsync(ownerClient, businessA.Id, "Service A", 30, 1000m);
        var staffA = await CreateStaffAsync(ownerClient, businessA.Id, "Staff A", null, null);

        var (outsiderClient, _) = await CreateAuthenticatedUserClientAsync("avail-sec-b@olgax.test");
        var businessB = await CreateBusinessAsync(outsiderClient, "Sec Business B", "sec-business-b");
        var svcB = await CreateServiceAsync(outsiderClient, businessB.Id, "Service B", 30, 1000m);

        var targetDate = GetFutureColomboDate(daysAhead: 3);
        using var anonClient = _fixture.Factory.CreateClient();

        // 1. Unknown businessId -> 404
        var notFoundResp = await anonClient.PostAsJsonAsync(
            $"/api/v1/public/businesses/{Guid.NewGuid()}/availability/query",
            new QueryAvailabilityRequest(targetDate, [new QueryAvailabilityServiceItem(svcA.Id)]),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.NotFound, notFoundResp.StatusCode);

        // 2. Empty services list -> 400 ValidationProblemDetails
        var emptyServicesResp = await anonClient.PostAsJsonAsync(
            $"/api/v1/public/businesses/{businessA.Id}/availability/query",
            new QueryAvailabilityRequest(targetDate, []),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, emptyServicesResp.StatusCode);

        // 3. Cross-business serviceId -> 400 ValidationProblemDetails (zero cross-tenant leakage)
        var crossSvcResp = await anonClient.PostAsJsonAsync(
            $"/api/v1/public/businesses/{businessA.Id}/availability/query",
            new QueryAvailabilityRequest(targetDate, [new QueryAvailabilityServiceItem(svcB.Id)]),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, crossSvcResp.StatusCode);

        // 4. Cross-business explicit staffMemberId under businessB using businessA's staff -> 400
        var crossStaffResp = await anonClient.PostAsJsonAsync(
            $"/api/v1/public/businesses/{businessB.Id}/availability/query",
            new QueryAvailabilityRequest(targetDate, [new QueryAvailabilityServiceItem(svcB.Id, staffA.Id)]),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, crossStaffResp.StatusCode);

        // 5. Internal route without auth -> 401
        var unauthInternal = await anonClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessA.Id}/availability/query",
            new QueryAvailabilityRequest(targetDate, [new QueryAvailabilityServiceItem(svcA.Id)]),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthInternal.StatusCode);

        // 6. Internal route by non-member outsider -> 403
        var forbiddenInternal = await outsiderClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessA.Id}/availability/query",
            new QueryAvailabilityRequest(targetDate, [new QueryAvailabilityServiceItem(svcA.Id)]),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenInternal.StatusCode);
    }

    private async Task<Guid> SeedConfirmedAppointmentAsync(
        Guid businessId,
        Guid customerId,
        Guid serviceId,
        Guid staffMemberId,
        string serviceName,
        int durationMinutes,
        decimal unitPrice,
        DateTimeOffset startAtUtc,
        DateTimeOffset endAtUtc)
    {
        var appointmentId = Guid.NewGuid();
        await _fixture.ExecuteDbContextAsync(async db =>
        {
            db.Appointments.Add(new Appointment
            {
                Id = appointmentId,
                BusinessId = businessId,
                BusinessCustomerId = customerId,
                StartAt = startAtUtc,
                EndAt = endAtUtc,
                Status = AppointmentStatus.Confirmed,
                BookingSource = BookingSource.PublicBooking,
                Currency = "LKR",
                TotalAmount = unitPrice
            });

            db.AppointmentServices.Add(new AppointmentService
            {
                Id = Guid.NewGuid(),
                BusinessId = businessId,
                AppointmentId = appointmentId,
                ServiceId = serviceId,
                StaffMemberId = staffMemberId,
                SequenceOrder = 1,
                ServiceNameSnapshot = serviceName,
                DurationMinutesSnapshot = durationMinutes,
                UnitPriceSnapshot = unitPrice,
                StartAt = startAtUtc,
                EndAt = endAtUtc
            });

            await db.SaveChangesAsync();
        });

        return appointmentId;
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
        string fullName,
        string? email,
        string? phone)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/v1/businesses/{businessId}/staff",
            new CreateStaffMemberRequest(fullName, email, phone, null),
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
