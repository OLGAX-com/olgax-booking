using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using OlgaxBook.API.Controllers.Booking;
using OlgaxBook.Application.BusinessManagement.OperatingHours.Contracts;
using OlgaxBook.Application.BusinessManagement.Settings.Contracts;
using OlgaxBook.Application.Modules.Booking.Availability;
using OlgaxBook.Application.Modules.Booking.Commands;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Application.Modules.ResourceManagement.Customers;
using OlgaxBook.Application.Modules.ResourceManagement.Services;
using OlgaxBook.Application.Modules.ResourceManagement.Staff;
using OlgaxBook.Application.Modules.ResourceManagement.StaffSchedules;
using OlgaxBook.Application.Modules.ResourceManagement.StaffServices;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.Infrastructure.Persistence;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.Booking;

/// <summary>
/// Real PostgreSQL 17 integration tests for <c>POST /api/v1/businesses/{businessId}/appointments</c>
/// (<c>OLGAXBOOK-37</c> / <c>M2-F04</c>).
/// </summary>
[Collection(PostgresTestCollection.Name)]
public sealed class InternalAppointmentsEndpointTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();
    private static readonly TimeSpan ColomboOffset = TimeSpan.FromHours(5.5);

    private readonly PostgresTestFixture _fixture;

    public InternalAppointmentsEndpointTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task CreateInternalAppointment_WalkInWithoutEmail_Returns201WithInternalSourceAndPersistsSnapshots()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("int-walkin@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Walk-In Studio", "walk-in-studio");

        var targetDate = GetFutureColomboDate(daysAhead: 3);
        var weekdayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, weekdayKey, "09:00", "17:00");

        var svc = await CreateServiceAsync(ownerClient, business.Id, "Quick Trim", 30, 1200m);
        var staff = await CreateStaffAsync(ownerClient, business.Id, "Kasun Perera");
        await AssignStaffServicesAsync(ownerClient, business.Id, staff.Id, [svc.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staff.Id, weekdayKey, "09:00", "17:00");

        var startsAtUtc = ColomboToUtc(targetDate, 10, 0);

        var response = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments",
            new CreateInternalAppointmentRequest(
                StartsAtUtc: startsAtUtc,
                Services: [new BookingServiceRequestItem(svc.Id, StaffMemberId: null)],
                Customer: new BookingCustomerInput(
                    FullName: "  Walk-In Guest  ",
                    Email: null,
                    Phone: "+94771234567"),
                CustomerNotes: "  Reception desk booking  "),
            ApiJsonOptions);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var confirmation = await response.Content.ReadFromJsonAsync<BookingConfirmationResponse>(ApiJsonOptions);
        Assert.NotNull(confirmation);
        Assert.Equal(
            $"/api/v1/businesses/{business.Id}/appointments/{confirmation.AppointmentId}",
            response.Headers.Location?.ToString());

        Assert.Equal(startsAtUtc, confirmation.StartsAtUtc);
        Assert.Equal(ColomboToUtc(targetDate, 10, 30), confirmation.EndsAtUtc);
        Assert.Equal("Asia/Colombo", confirmation.BusinessTimeZoneId);
        Assert.Equal(AppointmentStatus.Pending, confirmation.Status);
        Assert.Equal(BookingSource.InternalStaff, confirmation.BookingSource);
        Assert.Equal(1200m, confirmation.TotalAmount.Amount);
        Assert.Equal("LKR", confirmation.TotalAmount.Currency);
        Assert.Equal("Walk-In Guest", confirmation.Customer.FullName);
        Assert.Null(confirmation.Customer.Email);
        Assert.Equal("+94771234567", confirmation.Customer.Phone);
        Assert.Equal("Reception desk booking", confirmation.CustomerNotes);

        var segment = Assert.Single(confirmation.Services);
        Assert.Equal(staff.Id, segment.StaffMemberId);
        Assert.Equal("Quick Trim", segment.ServiceName);
        Assert.Equal(30, segment.DurationMinutes);
        Assert.Equal(1200m, segment.UnitPrice.Amount);

        using var scope = _fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OlgaxBookDbContext>();
        var saved = await db.Appointments
            .AsNoTracking()
            .Include(a => a.BusinessCustomer)
            .Include(a => a.AppointmentServices)
            .SingleAsync(a => a.Id == confirmation.AppointmentId);

        Assert.Equal(BookingSource.InternalStaff, saved.BookingSource);
        Assert.Null(saved.BusinessCustomer.Email);
        Assert.Equal(staff.Id, Assert.Single(saved.AppointmentServices).StaffMemberId);
    }

    [Fact]
    public async Task CreateInternalAppointment_WithExistingCustomerId_ReusesCustomerWithoutDuplicating()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("int-custid@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Returning Salon", "returning-salon");

        var targetDate = GetFutureColomboDate(daysAhead: 3);
        var weekdayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, weekdayKey, "09:00", "17:00");

        var svc = await CreateServiceAsync(ownerClient, business.Id, "Haircut", 30, 1800m);
        var staff = await CreateStaffAsync(ownerClient, business.Id, "Nadia Silva");
        await AssignStaffServicesAsync(ownerClient, business.Id, staff.Id, [svc.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staff.Id, weekdayKey, "09:00", "17:00");

        var createCustomerResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/customers",
            new CreateCustomerRequest("Regular Walk-In", null, "+94775550000", "No email on file"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, createCustomerResp.StatusCode);
        var existingCustomer = await createCustomerResp.Content.ReadFromJsonAsync<BusinessCustomerResponse>(ApiJsonOptions);
        Assert.NotNull(existingCustomer);

        var response = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments",
            new CreateInternalAppointmentRequest(
                StartsAtUtc: ColomboToUtc(targetDate, 11, 0),
                Services: [new BookingServiceRequestItem(svc.Id, staff.Id)],
                CustomerId: existingCustomer.Id),
            ApiJsonOptions);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var confirmation = await response.Content.ReadFromJsonAsync<BookingConfirmationResponse>(ApiJsonOptions);
        Assert.NotNull(confirmation);
        Assert.Equal(existingCustomer.Id, confirmation.Customer.Id);
        Assert.Equal("Regular Walk-In", confirmation.Customer.FullName);
        Assert.Null(confirmation.Customer.Email);
        Assert.Equal("+94775550000", confirmation.Customer.Phone);

        using var scope = _fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OlgaxBookDbContext>();
        Assert.Equal(1, await db.BusinessCustomers.CountAsync(c => c.BusinessId == business.Id));
    }

    [Fact]
    public async Task CreateInternalAppointment_ExistingEmailCustomer_DeduplicatesWithoutOverwritingProfile()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("int-dedup@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Dedup Studio", "dedup-studio");

        var targetDate = GetFutureColomboDate(daysAhead: 3);
        var weekdayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, weekdayKey, "09:00", "17:00");

        var svc = await CreateServiceAsync(ownerClient, business.Id, "Facial", 45, 2500m);
        var staff = await CreateStaffAsync(ownerClient, business.Id, "Amaya Perera");
        await AssignStaffServicesAsync(ownerClient, business.Id, staff.Id, [svc.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staff.Id, weekdayKey, "09:00", "17:00");

        var createCustomerResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/customers",
            new CreateCustomerRequest("Original Name", "vip@olgax.test", "+94770000111", null),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, createCustomerResp.StatusCode);
        var existingCustomer = await createCustomerResp.Content.ReadFromJsonAsync<BusinessCustomerResponse>(ApiJsonOptions);
        Assert.NotNull(existingCustomer);

        var response = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments",
            new CreateInternalAppointmentRequest(
                StartsAtUtc: ColomboToUtc(targetDate, 10, 0),
                Services: [new BookingServiceRequestItem(svc.Id, staff.Id)],
                Customer: new BookingCustomerInput("New Typed Name", "  VIP@OLGAX.TEST  ", "+94779999888")),
            ApiJsonOptions);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var confirmation = await response.Content.ReadFromJsonAsync<BookingConfirmationResponse>(ApiJsonOptions);
        Assert.NotNull(confirmation);
        Assert.Equal(existingCustomer.Id, confirmation.Customer.Id);
        Assert.Equal("Original Name", confirmation.Customer.FullName);
        Assert.Equal("+94770000111", confirmation.Customer.Phone);
        Assert.Equal("vip@olgax.test", confirmation.Customer.Email);

        using var scope = _fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OlgaxBookDbContext>();
        Assert.Equal(1, await db.BusinessCustomers.CountAsync(c => c.BusinessId == business.Id));
    }

    [Fact]
    public async Task CreateInternalAppointment_WhenPublicBookingDisabled_StillSucceeds()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("int-puboff@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Private Only Spa", "private-only-spa");

        var targetDate = GetFutureColomboDate(daysAhead: 3);
        var weekdayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, weekdayKey, "09:00", "17:00");

        var svc = await CreateServiceAsync(ownerClient, business.Id, "Private Session", 30, 3000m);
        var staff = await CreateStaffAsync(ownerClient, business.Id, "Sahan Jay");
        await AssignStaffServicesAsync(ownerClient, business.Id, staff.Id, [svc.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staff.Id, weekdayKey, "09:00", "17:00");

        var disableResp = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/settings",
            new UpdateBusinessSettingsRequest(
                new BookingPoliciesDto(false, 60, 90, 30, 24, false),
                new NotificationPoliciesDto(true, true, true, 24)),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, disableResp.StatusCode);

        var response = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments",
            new CreateInternalAppointmentRequest(
                StartsAtUtc: ColomboToUtc(targetDate, 10, 0),
                Services: [new BookingServiceRequestItem(svc.Id, staff.Id)],
                Customer: new BookingCustomerInput("Phone Guest", null, "+94772223333")),
            ApiJsonOptions);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var confirmation = await response.Content.ReadFromJsonAsync<BookingConfirmationResponse>(ApiJsonOptions);
        Assert.NotNull(confirmation);
        Assert.Equal(BookingSource.InternalStaff, confirmation.BookingSource);
    }

    [Fact]
    public async Task CreateInternalAppointment_MultiServiceWithPreferredAndAnyStaff_AssignsSequentialWindowsAndRejectsDoubleBookingWith409()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("int-multi@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Multi Service Spa", "multi-service-spa");

        var targetDate = GetFutureColomboDate(daysAhead: 3);
        var weekdayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, weekdayKey, "09:00", "17:00");

        var svc1 = await CreateServiceAsync(ownerClient, business.Id, "Cleanse", 30, 1500m);
        var svc2 = await CreateServiceAsync(ownerClient, business.Id, "Massage", 45, 3500m);

        var staffA = await CreateStaffAsync(ownerClient, business.Id, "Staff Alpha");
        var staffB = await CreateStaffAsync(ownerClient, business.Id, "Staff Beta");

        await AssignStaffServicesAsync(ownerClient, business.Id, staffA.Id, [svc1.Id]);
        await AssignStaffServicesAsync(ownerClient, business.Id, staffB.Id, [svc2.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staffA.Id, weekdayKey, "09:00", "17:00");
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staffB.Id, weekdayKey, "09:00", "17:00");

        var startsAtUtc = ColomboToUtc(targetDate, 10, 0);

        var firstResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments",
            new CreateInternalAppointmentRequest(
                StartsAtUtc: startsAtUtc,
                Services:
                [
                    new BookingServiceRequestItem(svc1.Id, staffA.Id),
                    new BookingServiceRequestItem(svc2.Id, StaffMemberId: null)
                ],
                Customer: new BookingCustomerInput("Guest One", null)),
            ApiJsonOptions);

        Assert.Equal(HttpStatusCode.Created, firstResp.StatusCode);
        var first = await firstResp.Content.ReadFromJsonAsync<BookingConfirmationResponse>(ApiJsonOptions);
        Assert.NotNull(first);
        Assert.Equal(2, first.Services.Count);
        Assert.Equal((1, staffA.Id, ColomboToUtc(targetDate, 10, 0), ColomboToUtc(targetDate, 10, 30)),
            (first.Services[0].SequenceOrder, first.Services[0].StaffMemberId, first.Services[0].StartsAtUtc, first.Services[0].EndsAtUtc));
        Assert.Equal((2, staffB.Id, ColomboToUtc(targetDate, 10, 30), ColomboToUtc(targetDate, 11, 15)),
            (first.Services[1].SequenceOrder, first.Services[1].StaffMemberId, first.Services[1].StartsAtUtc, first.Services[1].EndsAtUtc));
        Assert.Equal(5000m, first.TotalAmount.Amount);

        // Second booking for the same slot & staff must be rejected with 409 SLOT_UNAVAILABLE.
        var conflictResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments",
            new CreateInternalAppointmentRequest(
                StartsAtUtc: startsAtUtc,
                Services: [new BookingServiceRequestItem(svc1.Id, staffA.Id)],
                Customer: new BookingCustomerInput("Guest Two", null)),
            ApiJsonOptions);

        Assert.Equal(HttpStatusCode.Conflict, conflictResp.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await conflictResp.Content.ReadAsStreamAsync());
        Assert.Equal("SLOT_UNAVAILABLE", doc.RootElement.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(doc.RootElement.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task CreateInternalAppointment_InvalidPayloads_Returns400()
    {
        var (ownerAClient, _) = await CreateAuthenticatedUserClientAsync("int-400-a@olgax.test");
        var (ownerBClient, _) = await CreateAuthenticatedUserClientAsync("int-400-b@olgax.test");

        var businessA = await CreateBusinessAsync(ownerAClient, "Business A", "int-400-biz-a");
        var businessB = await CreateBusinessAsync(ownerBClient, "Business B", "int-400-biz-b");

        var targetDate = GetFutureColomboDate(daysAhead: 3);
        var weekdayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerAClient, businessA.Id, weekdayKey, "09:00", "17:00");
        var svcA = await CreateServiceAsync(ownerAClient, businessA.Id, "Cut A", 30, 1000m);
        var staffA = await CreateStaffAsync(ownerAClient, businessA.Id, "Staff A");
        await AssignStaffServicesAsync(ownerAClient, businessA.Id, staffA.Id, [svcA.Id]);
        await SetStaffWeekdayScheduleAsync(ownerAClient, businessA.Id, staffA.Id, weekdayKey, "09:00", "17:00");

        var customerBResp = await ownerBClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessB.Id}/customers",
            new CreateCustomerRequest("Other Biz Customer", "other@olgax.test", null, null),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, customerBResp.StatusCode);
        var customerB = await customerBResp.Content.ReadFromJsonAsync<BusinessCustomerResponse>(ApiJsonOptions);
        Assert.NotNull(customerB);

        var startsAtUtc = ColomboToUtc(targetDate, 10, 0);

        // (a) Both customerId and customer supplied
        var bothResp = await ownerAClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessA.Id}/appointments",
            new CreateInternalAppointmentRequest(
                StartsAtUtc: startsAtUtc,
                Services: [new BookingServiceRequestItem(svcA.Id, staffA.Id)],
                CustomerId: Guid.NewGuid(),
                Customer: new BookingCustomerInput("Walk-In", null)),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, bothResp.StatusCode);

        // (b) Neither customerId nor customer supplied
        var neitherResp = await ownerAClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessA.Id}/appointments",
            new CreateInternalAppointmentRequest(
                StartsAtUtc: startsAtUtc,
                Services: [new BookingServiceRequestItem(svcA.Id, staffA.Id)],
                CustomerId: null,
                Customer: null),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, neitherResp.StatusCode);

        // (c) Cross-business customerId
        var crossBizResp = await ownerAClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessA.Id}/appointments",
            new CreateInternalAppointmentRequest(
                StartsAtUtc: startsAtUtc,
                Services: [new BookingServiceRequestItem(svcA.Id, staffA.Id)],
                CustomerId: customerB.Id),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, crossBizResp.StatusCode);

        // (d) Empty services
        var emptyServicesResp = await ownerAClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessA.Id}/appointments",
            new CreateInternalAppointmentRequest(
                StartsAtUtc: startsAtUtc,
                Services: Array.Empty<BookingServiceRequestItem>(),
                Customer: new BookingCustomerInput("Walk-In", null)),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, emptyServicesResp.StatusCode);
    }

    [Fact]
    public async Task CreateInternalAppointment_AuthorizationRules_EnforcesAuthAndAllowsStaffRole()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("int-auth-owner@olgax.test");
        var (staffClient, staffUserId) = await CreateAuthenticatedUserClientAsync("int-auth-staff@olgax.test");
        var (outsiderClient, _) = await CreateAuthenticatedUserClientAsync("int-auth-outsider@olgax.test");

        var business = await CreateBusinessAsync(ownerClient, "Auth Check Salon", "auth-check-salon");

        var targetDate = GetFutureColomboDate(daysAhead: 3);
        var weekdayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, weekdayKey, "09:00", "17:00");
        var svc = await CreateServiceAsync(ownerClient, business.Id, "Trim", 30, 1000m);
        var staff = await CreateStaffAsync(ownerClient, business.Id, "Linked Staff");
        await AssignStaffServicesAsync(ownerClient, business.Id, staff.Id, [svc.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staff.Id, weekdayKey, "09:00", "17:00");

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            db.BusinessMemberships.Add(new BusinessMembership
            {
                Id = Guid.NewGuid(),
                BusinessId = business.Id,
                UserId = staffUserId,
                Role = BusinessRole.Staff,
                Status = BusinessMembershipStatus.Active,
                JoinedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        });

        using (var scope = _fixture.Factory.Services.CreateScope())
        {
            var linking = scope.ServiceProvider.GetRequiredService<IStaffLinkingService>();
            await linking.LinkUserAsync(business.Id, staff.Id, staffUserId);
        }

        var payload = new CreateInternalAppointmentRequest(
            StartsAtUtc: ColomboToUtc(targetDate, 10, 0),
            Services: [new BookingServiceRequestItem(svc.Id, staff.Id)],
            Customer: new BookingCustomerInput("Staff Walk-In", null));

        // Unauthenticated -> 401
        using var anonClient = _fixture.Factory.CreateClient();
        var anonResp = await anonClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments",
            payload,
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Unauthorized, anonResp.StatusCode);

        // Non-member -> 403
        var outsiderResp = await outsiderClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments",
            payload,
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, outsiderResp.StatusCode);

        // Active Staff member with AppointmentsManage -> 201 Created
        var staffResp = await staffClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments",
            payload,
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, staffResp.StatusCode);

        var confirmation = await staffResp.Content.ReadFromJsonAsync<BookingConfirmationResponse>(ApiJsonOptions);
        Assert.NotNull(confirmation);
        Assert.Equal(BookingSource.InternalStaff, confirmation.BookingSource);
    }

    [Fact]
    public async Task InternalAvailabilityAndBooking_BypassPublicMinLeadTime_WhilePublicEnforcesIt()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("int-leadtime@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Walk-In LeadTime Spa", "walkin-leadtime-spa");

        var targetDate = GetFutureColomboDate(daysAhead: 1);
        var weekdayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, weekdayKey, "09:00", "17:00");

        var svc = await CreateServiceAsync(ownerClient, business.Id, "Express Cut", 30, 1500m);
        var staff = await CreateStaffAsync(ownerClient, business.Id, "Kasun Perera");
        await AssignStaffServicesAsync(ownerClient, business.Id, staff.Id, [svc.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staff.Id, weekdayKey, "09:00", "17:00");

        // Set public MinLeadTimeMinutes = 2880 (48 hours) so tomorrow's slots sit inside public lead time.
        var settingsResp = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/settings",
            new UpdateBusinessSettingsRequest(
                new BookingPoliciesDto(true, 2880, 90, 30, 24, false),
                new NotificationPoliciesDto(true, true, true, 24)),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, settingsResp.StatusCode);

        var queryPayload = new QueryAvailabilityRequest(
            targetDate,
            [new QueryAvailabilityServiceItem(svc.Id, staff.Id)]);

        // Public availability must enforce MinLeadTimeMinutes -> 0 slots tomorrow.
        using var anonClient = _fixture.Factory.CreateClient();
        var publicAvailResp = await anonClient.PostAsJsonAsync(
            $"/api/v1/public/businesses/{business.Id}/availability/query",
            queryPayload,
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, publicAvailResp.StatusCode);
        var publicAvail = await publicAvailResp.Content.ReadFromJsonAsync<AvailabilityResponse>(ApiJsonOptions);
        Assert.NotNull(publicAvail);
        Assert.Empty(publicAvail.Slots);

        // Internal availability must bypass MinLeadTimeMinutes -> slots available tomorrow.
        var internalAvailResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/availability/query",
            queryPayload,
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, internalAvailResp.StatusCode);
        var internalAvail = await internalAvailResp.Content.ReadFromJsonAsync<AvailabilityResponse>(ApiJsonOptions);
        Assert.NotNull(internalAvail);
        Assert.NotEmpty(internalAvail.Slots);

        // Internal booking succeeds for the returned slot -> 201 Created.
        var bookResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments",
            new CreateInternalAppointmentRequest(
                StartsAtUtc: internalAvail.Slots[0].StartsAtUtc,
                Services: [new BookingServiceRequestItem(svc.Id, staff.Id)],
                Customer: new BookingCustomerInput("Walk-In Now", null)),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, bookResp.StatusCode);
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
