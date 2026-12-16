using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using OlgaxBook.Application.BusinessManagement.OperatingHours.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Modules.Booking.Commands;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Application.Modules.ResourceManagement.Services;
using OlgaxBook.Application.Modules.ResourceManagement.Staff;
using OlgaxBook.Application.Modules.ResourceManagement.StaffSchedules;
using OlgaxBook.Application.Modules.ResourceManagement.StaffServices;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Infrastructure.Persistence;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.Booking;

/// <summary>
/// Parallel PostgreSQL 17 integration tests verifying <c>OLGAXBOOK-35</c> (<c>D5</c> / §12):
/// deterministic sorted row locks (<c>businesses FOR SHARE</c> -&gt; <c>services FOR SHARE</c> -&gt;
/// candidate <c>staff_members FOR UPDATE</c>), post-lock revalidation, single-slot and "Any available"
/// race prevention, and reverse-order deadlock freedom.
/// </summary>
[Collection(PostgresTestCollection.Name)]
public sealed class BookingConcurrencyTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();
    private static readonly TimeSpan ColomboOffset = TimeSpan.FromHours(5.5);

    private readonly PostgresTestFixture _fixture;

    public BookingConcurrencyTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task HandleAsync_TwoConcurrentBookingsForSameStaffAndSlot_ExactlyOneSucceedsAndOneThrowsConflict()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("conc-same@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Concurrency Studio", "concurrency-studio");

        var targetDate = GetFutureColomboDate(daysAhead: 3);
        var weekdayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, weekdayKey, "09:00", "14:00");

        var service = await CreateServiceAsync(ownerClient, business.Id, "Precision Cut", 30, 1500m);
        var staffA = await CreateStaffAsync(ownerClient, business.Id, "Kasun Perera");
        await AssignStaffServicesAsync(ownerClient, business.Id, staffA.Id, [service.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staffA.Id, weekdayKey, "09:00", "14:00");

        var slotStartUtc = ColomboToUtc(targetDate, 10, 0);

        var outcomes = await RunConcurrentlyAsync(
            sp => ExecuteBookingAsync(sp, new CreateAppointmentCommand(
                BusinessId: business.Id,
                StartsAtUtc: slotStartUtc,
                Services: [new BookingServiceRequestItem(service.Id, staffA.Id)],
                Customer: new BookingCustomerInput("Guest One", "guest1@olgax.test", "+94770000001"),
                BookingSource: BookingSource.PublicBooking)),
            sp => ExecuteBookingAsync(sp, new CreateAppointmentCommand(
                BusinessId: business.Id,
                StartsAtUtc: slotStartUtc,
                Services: [new BookingServiceRequestItem(service.Id, staffA.Id)],
                Customer: new BookingCustomerInput("Guest Two", "guest2@olgax.test", "+94770000002"),
                BookingSource: BookingSource.PublicBooking)));

        var successes = outcomes.Where(o => o.Confirmation is not null).ToList();
        var failures = outcomes.Where(o => o.Exception is not null).ToList();

        Assert.Single(successes);
        Assert.Single(failures);

        var conflict = Assert.IsType<ConflictException>(failures[0].Exception);
        Assert.Equal("SLOT_UNAVAILABLE", conflict.ErrorCode);
        Assert.Equal(staffA.Id, successes[0].Confirmation!.Services[0].StaffMemberId);

        using var verifyScope = _fixture.Factory.Services.CreateScope();
        var db = verifyScope.ServiceProvider.GetRequiredService<OlgaxBookDbContext>();

        var persistedAppointments = await db.Appointments
            .AsNoTracking()
            .Where(a => a.BusinessId == business.Id)
            .ToListAsync();
        var persistedSegments = await db.AppointmentServices
            .AsNoTracking()
            .Where(s => s.BusinessId == business.Id)
            .ToListAsync();

        Assert.Single(persistedAppointments);
        Assert.Single(persistedSegments);
        Assert.Equal(successes[0].Confirmation!.AppointmentId, persistedAppointments[0].Id);
        Assert.Equal(staffA.Id, persistedSegments[0].StaffMemberId);
    }

    [Fact]
    public async Task HandleAsync_TwoConcurrentAnyAvailableBookingsWithOneEligibleStaff_ExactlyOneSucceedsAndOneThrowsConflict()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("conc-any1@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Any One Salon", "any-one-salon");

        var targetDate = GetFutureColomboDate(daysAhead: 3);
        var weekdayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, weekdayKey, "09:00", "14:00");

        var service = await CreateServiceAsync(ownerClient, business.Id, "Signature Facial", 45, 3200m);
        var staffA = await CreateStaffAsync(ownerClient, business.Id, "Nadia Silva");
        await AssignStaffServicesAsync(ownerClient, business.Id, staffA.Id, [service.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staffA.Id, weekdayKey, "09:00", "14:00");

        var slotStartUtc = ColomboToUtc(targetDate, 10, 0);

        var outcomes = await RunConcurrentlyAsync(
            sp => ExecuteBookingAsync(sp, new CreateAppointmentCommand(
                BusinessId: business.Id,
                StartsAtUtc: slotStartUtc,
                Services: [new BookingServiceRequestItem(service.Id, StaffMemberId: null)],
                Customer: new BookingCustomerInput("Any One A", "any1a@olgax.test"),
                BookingSource: BookingSource.PublicBooking)),
            sp => ExecuteBookingAsync(sp, new CreateAppointmentCommand(
                BusinessId: business.Id,
                StartsAtUtc: slotStartUtc,
                Services: [new BookingServiceRequestItem(service.Id, StaffMemberId: null)],
                Customer: new BookingCustomerInput("Any One B", "any1b@olgax.test"),
                BookingSource: BookingSource.PublicBooking)));

        var successes = outcomes.Where(o => o.Confirmation is not null).ToList();
        var failures = outcomes.Where(o => o.Exception is not null).ToList();

        Assert.Single(successes);
        Assert.Single(failures);

        var conflict = Assert.IsType<ConflictException>(failures[0].Exception);
        Assert.Equal("SLOT_UNAVAILABLE", conflict.ErrorCode);
        Assert.Equal(staffA.Id, successes[0].Confirmation!.Services[0].StaffMemberId);

        using var verifyScope = _fixture.Factory.Services.CreateScope();
        var db = verifyScope.ServiceProvider.GetRequiredService<OlgaxBookDbContext>();
        Assert.Equal(1, await db.Appointments.CountAsync(a => a.BusinessId == business.Id));
        Assert.Equal(1, await db.AppointmentServices.CountAsync(s => s.BusinessId == business.Id));
    }

    [Fact]
    public async Task HandleAsync_TwoConcurrentAnyAvailableBookingsWithTwoEligibleStaff_BothSucceedWithDistinctStaff()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("conc-any2@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Any Two Salon", "any-two-salon");

        var targetDate = GetFutureColomboDate(daysAhead: 3);
        var weekdayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, weekdayKey, "09:00", "14:00");

        var service = await CreateServiceAsync(ownerClient, business.Id, "Classic Trim", 30, 1800m);
        var staffA = await CreateStaffAsync(ownerClient, business.Id, "Specialist Alpha");
        var staffB = await CreateStaffAsync(ownerClient, business.Id, "Specialist Beta");

        await AssignStaffServicesAsync(ownerClient, business.Id, staffA.Id, [service.Id]);
        await AssignStaffServicesAsync(ownerClient, business.Id, staffB.Id, [service.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staffA.Id, weekdayKey, "09:00", "14:00");
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staffB.Id, weekdayKey, "09:00", "14:00");

        var slotStartUtc = ColomboToUtc(targetDate, 10, 0);

        var outcomes = await RunConcurrentlyAsync(
            sp => ExecuteBookingAsync(sp, new CreateAppointmentCommand(
                BusinessId: business.Id,
                StartsAtUtc: slotStartUtc,
                Services: [new BookingServiceRequestItem(service.Id, StaffMemberId: null)],
                Customer: new BookingCustomerInput("Any Two A", "any2a@olgax.test"),
                BookingSource: BookingSource.PublicBooking)),
            sp => ExecuteBookingAsync(sp, new CreateAppointmentCommand(
                BusinessId: business.Id,
                StartsAtUtc: slotStartUtc,
                Services: [new BookingServiceRequestItem(service.Id, StaffMemberId: null)],
                Customer: new BookingCustomerInput("Any Two B", "any2b@olgax.test"),
                BookingSource: BookingSource.PublicBooking)));

        Assert.All(outcomes, o =>
        {
            Assert.Null(o.Exception);
            Assert.NotNull(o.Confirmation);
        });

        var assignedStaffIds = outcomes
            .Select(o => o.Confirmation!.Services[0].StaffMemberId)
            .ToHashSet();

        Assert.Equal(2, assignedStaffIds.Count);
        Assert.Contains(staffA.Id, assignedStaffIds);
        Assert.Contains(staffB.Id, assignedStaffIds);

        using var verifyScope = _fixture.Factory.Services.CreateScope();
        var db = verifyScope.ServiceProvider.GetRequiredService<OlgaxBookDbContext>();
        var segments = await db.AppointmentServices
            .AsNoTracking()
            .Where(s => s.BusinessId == business.Id)
            .ToListAsync();

        Assert.Equal(2, segments.Count);
        Assert.Equal(2, segments.Select(s => s.StaffMemberId).Distinct().Count());
    }

    [Fact]
    public async Task HandleAsync_ConcurrentReverseOrderMultiStaffBookings_NoDeadlockAndConsistentOutcome()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("conc-deadlock@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Deadlock Free Studio", "deadlock-free-studio");

        var targetDate = GetFutureColomboDate(daysAhead: 4);
        var weekdayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, weekdayKey, "09:00", "16:00");

        var svc1 = await CreateServiceAsync(ownerClient, business.Id, "Wash & Prep", 30, 1200m);
        var svc2 = await CreateServiceAsync(ownerClient, business.Id, "Color & Finish", 30, 2500m);

        var staffA = await CreateStaffAsync(ownerClient, business.Id, "Staff Alpha");
        var staffB = await CreateStaffAsync(ownerClient, business.Id, "Staff Beta");

        await AssignStaffServicesAsync(ownerClient, business.Id, staffA.Id, [svc1.Id, svc2.Id]);
        await AssignStaffServicesAsync(ownerClient, business.Id, staffB.Id, [svc1.Id, svc2.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staffA.Id, weekdayKey, "09:00", "16:00");
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staffB.Id, weekdayKey, "09:00", "16:00");

        // Four concurrent 2-service bookings touching the same two staff_members rows in opposite payload orders.
        // Sorted ORDER BY id ASC FOR UPDATE ensures zero PostgreSQL deadlocks (40P01).
        var outcomes = await RunConcurrentlyAsync(
            sp => ExecuteBookingAsync(sp, new CreateAppointmentCommand(
                BusinessId: business.Id,
                StartsAtUtc: ColomboToUtc(targetDate, 10, 0),
                Services:
                [
                    new BookingServiceRequestItem(svc1.Id, staffA.Id),
                    new BookingServiceRequestItem(svc2.Id, staffB.Id)
                ],
                Customer: new BookingCustomerInput("Order AB 1", "order-ab-1@olgax.test"),
                BookingSource: BookingSource.PublicBooking)),
            sp => ExecuteBookingAsync(sp, new CreateAppointmentCommand(
                BusinessId: business.Id,
                StartsAtUtc: ColomboToUtc(targetDate, 11, 0),
                Services:
                [
                    new BookingServiceRequestItem(svc1.Id, staffB.Id),
                    new BookingServiceRequestItem(svc2.Id, staffA.Id)
                ],
                Customer: new BookingCustomerInput("Order BA 1", "order-ba-1@olgax.test"),
                BookingSource: BookingSource.PublicBooking)),
            sp => ExecuteBookingAsync(sp, new CreateAppointmentCommand(
                BusinessId: business.Id,
                StartsAtUtc: ColomboToUtc(targetDate, 12, 0),
                Services:
                [
                    new BookingServiceRequestItem(svc1.Id, staffA.Id),
                    new BookingServiceRequestItem(svc2.Id, staffB.Id)
                ],
                Customer: new BookingCustomerInput("Order AB 2", "order-ab-2@olgax.test"),
                BookingSource: BookingSource.PublicBooking)),
            sp => ExecuteBookingAsync(sp, new CreateAppointmentCommand(
                BusinessId: business.Id,
                StartsAtUtc: ColomboToUtc(targetDate, 13, 0),
                Services:
                [
                    new BookingServiceRequestItem(svc1.Id, staffB.Id),
                    new BookingServiceRequestItem(svc2.Id, staffA.Id)
                ],
                Customer: new BookingCustomerInput("Order BA 2", "order-ba-2@olgax.test"),
                BookingSource: BookingSource.PublicBooking)));

        Assert.All(outcomes, o =>
        {
            Assert.Null(o.Exception);
            Assert.NotNull(o.Confirmation);
        });

        using var verifyScope = _fixture.Factory.Services.CreateScope();
        var db = verifyScope.ServiceProvider.GetRequiredService<OlgaxBookDbContext>();
        Assert.Equal(4, await db.Appointments.CountAsync(a => a.BusinessId == business.Id));
        Assert.Equal(8, await db.AppointmentServices.CountAsync(s => s.BusinessId == business.Id));
    }

    private sealed record ConcurrentBookingOutcome(
        BookingConfirmationResponse? Confirmation,
        Exception? Exception);

    private static async Task<ConcurrentBookingOutcome> ExecuteBookingAsync(
        IServiceProvider serviceProvider,
        CreateAppointmentCommand command)
    {
        var handler = serviceProvider.GetRequiredService<ICreateAppointmentHandler>();
        var confirmation = await handler.HandleAsync(command);
        return new ConcurrentBookingOutcome(confirmation, null);
    }

    private async Task<IReadOnlyList<ConcurrentBookingOutcome>> RunConcurrentlyAsync(
        params Func<IServiceProvider, Task<ConcurrentBookingOutcome>>[] operations)
    {
        var readySignals = operations
            .Select(_ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously))
            .ToArray();
        var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var tasks = operations
            .Select((operation, index) => Task.Run(async () =>
            {
                using var scope = _fixture.Factory.Services.CreateScope();
                readySignals[index].TrySetResult();
                await startGate.Task;

                try
                {
                    return await operation(scope.ServiceProvider);
                }
                catch (Exception ex)
                {
                    return new ConcurrentBookingOutcome(null, ex);
                }
            }))
            .ToArray();

        await Task.WhenAll(readySignals.Select(r => r.Task));
        startGate.TrySetResult();

        return await Task.WhenAll(tasks);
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
