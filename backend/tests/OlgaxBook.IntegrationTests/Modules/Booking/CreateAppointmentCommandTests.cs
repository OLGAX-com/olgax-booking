using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using OlgaxBook.Application.BusinessManagement.OperatingHours.Contracts;
using OlgaxBook.Application.BusinessManagement.Settings.Contracts;
using OlgaxBook.Application.Common.Events;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Modules.Booking.Commands;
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
public sealed class CreateAppointmentCommandTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();
    private static readonly TimeSpan ColomboOffset = TimeSpan.FromHours(5.5);

    private readonly PostgresTestFixture _fixture;

    public CreateAppointmentCommandTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task HandleAsync_TwoServiceSequentialBooking_PersistsImmutableSnapshotsAndEmitsEventAfterCommit()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("cmd-snap@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Snapshot Studio", "snapshot-studio");

        var targetDate = GetFutureColomboDate(daysAhead: 3);
        var weekdayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();

        await ConfigureHoursAsync(ownerClient, business.Id, weekdayKey, "09:00", "14:00");

        var svc1 = await CreateServiceAsync(ownerClient, business.Id, "Signature Cut", 30, 1500m);
        var svc2 = await CreateServiceAsync(ownerClient, business.Id, "Luxury Color", 45, 3500m);

        var staffA = await CreateStaffAsync(ownerClient, business.Id, "Kasun Perera", null, null);
        var staffB = await CreateStaffAsync(ownerClient, business.Id, "Nadia Silva", null, null);

        await AssignStaffServicesAsync(ownerClient, business.Id, staffA.Id, [svc1.Id]);
        await AssignStaffServicesAsync(ownerClient, business.Id, staffB.Id, [svc2.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staffA.Id, weekdayKey, "09:00", "14:00");
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staffB.Id, weekdayKey, "09:00", "14:00");

        var capturedEvents = new List<AppointmentCreatedEvent>();
        using var eventFactory = _fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.AddSingleton(capturedEvents);
                services.AddScoped<IEventHandler<AppointmentCreatedEvent>, RecordingAppointmentCreatedHandler>();
            }));

        BookingConfirmationResponse confirmation;
        using (var scope = eventFactory.Services.CreateScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<ICreateAppointmentHandler>();
            confirmation = await handler.HandleAsync(new CreateAppointmentCommand(
                BusinessId: business.Id,
                StartsAtUtc: ColomboToUtc(targetDate, 10, 0),
                Services:
                [
                    new BookingServiceRequestItem(svc1.Id, staffA.Id),
                    new BookingServiceRequestItem(svc2.Id, null) // "Any available" -> Staff B
                ],
                Customer: new BookingCustomerInput("Sahan Jayawardena", "sahan@olgax.test", "+94771234567"),
                BookingSource: BookingSource.PublicBooking,
                CustomerNotes: "  Please prepare herbal dye  "));
        }

        // Verify confirmation DTO & post-commit SF-06 event
        Assert.Equal(ColomboToUtc(targetDate, 10, 0), confirmation.StartsAtUtc);
        Assert.Equal(ColomboToUtc(targetDate, 11, 15), confirmation.EndsAtUtc);
        Assert.Equal(AppointmentStatus.Pending, confirmation.Status);
        Assert.Equal(BookingSource.PublicBooking, confirmation.BookingSource);
        Assert.Equal(5000m, confirmation.TotalAmount.Amount);
        Assert.Equal("LKR", confirmation.TotalAmount.Currency);
        Assert.Equal("Please prepare herbal dye", confirmation.CustomerNotes);

        Assert.Equal(2, confirmation.Services.Count);
        Assert.Equal((1, "Signature Cut", 30, 1500m, staffA.Id, "Kasun Perera"),
            (confirmation.Services[0].SequenceOrder, confirmation.Services[0].ServiceName, confirmation.Services[0].DurationMinutes, confirmation.Services[0].UnitPrice.Amount, confirmation.Services[0].StaffMemberId, confirmation.Services[0].StaffName));
        Assert.Equal((2, "Luxury Color", 45, 3500m, staffB.Id, "Nadia Silva"),
            (confirmation.Services[1].SequenceOrder, confirmation.Services[1].ServiceName, confirmation.Services[1].DurationMinutes, confirmation.Services[1].UnitPrice.Amount, confirmation.Services[1].StaffMemberId, confirmation.Services[1].StaffName));

        var emittedEvent = Assert.Single(capturedEvents);
        Assert.Equal(business.Id, emittedEvent.BusinessId);
        Assert.Equal(confirmation.AppointmentId, emittedEvent.AppointmentId);

        // Mutate catalog services AFTER booking -> historical appointment snapshots MUST NOT change (Q6)
        var editSvc1 = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/services/{svc1.Id}",
            new UpdateServiceRequest("Renamed Cut", null, 60, 9999m),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, editSvc1.StatusCode);

        var editSvc2 = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/services/{svc2.Id}",
            new UpdateServiceRequest("Renamed Color", null, 90, 8888m),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, editSvc2.StatusCode);

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var persisted = await db.Appointments
                .Include(a => a.AppointmentServices)
                .SingleAsync(a => a.Id == confirmation.AppointmentId);

            Assert.Equal(5000m, persisted.TotalAmount);
            Assert.Equal("LKR", persisted.Currency);
            Assert.Equal(BookingSource.PublicBooking, persisted.BookingSource);

            var lines = persisted.AppointmentServices.OrderBy(s => s.SequenceOrder).ToList();
            Assert.Equal(2, lines.Count);
            Assert.Equal(("Signature Cut", 30, 1500m, staffA.Id),
                (lines[0].ServiceNameSnapshot, lines[0].DurationMinutesSnapshot, lines[0].UnitPriceSnapshot, lines[0].StaffMemberId));
            Assert.Equal(("Luxury Color", 45, 3500m, staffB.Id),
                (lines[1].ServiceNameSnapshot, lines[1].DurationMinutesSnapshot, lines[1].UnitPriceSnapshot, lines[1].StaffMemberId));
        });
    }

    [Fact]
    public async Task HandleAsync_CustomerDeduplicationAndEmailRequired_EnforcesD7Rules()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("cmd-cust@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Customer Dedup Salon", "cust-dedup-salon");

        var targetDate = GetFutureColomboDate(daysAhead: 4);
        var weekdayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, weekdayKey, "09:00", "14:00");

        var svc = await CreateServiceAsync(ownerClient, business.Id, "Beard Trim", 30, 1000m);
        var staff = await CreateStaffAsync(ownerClient, business.Id, "Amal Barber", null, null);
        await AssignStaffServicesAsync(ownerClient, business.Id, staff.Id, [svc.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staff.Id, weekdayKey, "09:00", "14:00");

        // 1. Public booking without email -> throws AppValidationException (D7)
        using (var scope = _fixture.Factory.Services.CreateScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<ICreateAppointmentHandler>();
            var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
                handler.HandleAsync(new CreateAppointmentCommand(
                    business.Id,
                    ColomboToUtc(targetDate, 9, 0),
                    [new BookingServiceRequestItem(svc.Id, staff.Id)],
                    new BookingCustomerInput("No Email Guest", null, "0771111111"),
                    BookingSource.PublicBooking)));

            Assert.True(ex.Errors.ContainsKey("email"));
        }

        // 2. First public booking creates customer
        BookingConfirmationResponse firstBooking;
        using (var scope = _fixture.Factory.Services.CreateScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<ICreateAppointmentHandler>();
            firstBooking = await handler.HandleAsync(new CreateAppointmentCommand(
                business.Id,
                ColomboToUtc(targetDate, 9, 0),
                [new BookingServiceRequestItem(svc.Id, staff.Id)],
                new BookingCustomerInput("Original Name", " Repeat@Example.COM ", "+94771112222"),
                BookingSource.PublicBooking));
        }

        // 3. Second public booking with different case/whitespace email and different name reuses existing customer WITHOUT overwriting
        BookingConfirmationResponse secondBooking;
        using (var scope = _fixture.Factory.Services.CreateScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<ICreateAppointmentHandler>();
            secondBooking = await handler.HandleAsync(new CreateAppointmentCommand(
                business.Id,
                ColomboToUtc(targetDate, 10, 0),
                [new BookingServiceRequestItem(svc.Id, staff.Id)],
                new BookingCustomerInput("Changed Attempt", "repeat@example.com", "+94779999999"),
                BookingSource.PublicBooking));
        }

        Assert.Equal(firstBooking.Customer.Id, secondBooking.Customer.Id);
        Assert.Equal("Original Name", secondBooking.Customer.FullName);
        Assert.Equal("+94771112222", secondBooking.Customer.Phone);
    }

    [Fact]
    public async Task HandleAsync_UnavailableSlotOrPublicDisabled_ThrowsConflictAndDoesNotEmitEvent()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("cmd-conflict@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Conflict Studio", "conflict-studio");

        var targetDate = GetFutureColomboDate(daysAhead: 5);
        var weekdayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, weekdayKey, "09:00", "12:00");

        var svc = await CreateServiceAsync(ownerClient, business.Id, "Facial", 30, 2000m);
        var staff = await CreateStaffAsync(ownerClient, business.Id, "Dilani", null, null);
        await AssignStaffServicesAsync(ownerClient, business.Id, staff.Id, [svc.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staff.Id, weekdayKey, "09:00", "12:00");

        var capturedEvents = new List<AppointmentCreatedEvent>();
        using var eventFactory = _fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.AddSingleton(capturedEvents);
                services.AddScoped<IEventHandler<AppointmentCreatedEvent>, RecordingAppointmentCreatedHandler>();
            }));

        // Book 10:00 - 10:30 successfully (1 event emitted)
        using (var scope = eventFactory.Services.CreateScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<ICreateAppointmentHandler>();
            await handler.HandleAsync(new CreateAppointmentCommand(
                business.Id,
                ColomboToUtc(targetDate, 10, 0),
                [new BookingServiceRequestItem(svc.Id, staff.Id)],
                new BookingCustomerInput("First Guest", "first@olgax.test"),
                BookingSource.PublicBooking));
        }

        Assert.Single(capturedEvents);

        // Attempt booking same 10:00 slot -> throws ConflictException and does NOT emit a second event
        using (var scope = eventFactory.Services.CreateScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<ICreateAppointmentHandler>();
            await Assert.ThrowsAsync<ConflictException>(() =>
                handler.HandleAsync(new CreateAppointmentCommand(
                    business.Id,
                    ColomboToUtc(targetDate, 10, 0),
                    [new BookingServiceRequestItem(svc.Id, staff.Id)],
                    new BookingCustomerInput("Second Guest", "second@olgax.test"),
                    BookingSource.PublicBooking)));
        }

        Assert.Single(capturedEvents);

        // Disable public booking -> throws ConflictException for PublicBooking at free 11:00 slot
        var settingsResp = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/settings",
            new UpdateBusinessSettingsRequest(
                new BookingPoliciesDto(false, 60, 90, 30, 24, false),
                new NotificationPoliciesDto(true, true, true, 24)),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, settingsResp.StatusCode);

        using (var scope = eventFactory.Services.CreateScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<ICreateAppointmentHandler>();
            await Assert.ThrowsAsync<ConflictException>(() =>
                handler.HandleAsync(new CreateAppointmentCommand(
                    business.Id,
                    ColomboToUtc(targetDate, 11, 0),
                    [new BookingServiceRequestItem(svc.Id, staff.Id)],
                    new BookingCustomerInput("Third Guest", "third@olgax.test"),
                    BookingSource.PublicBooking)));
        }

        Assert.Single(capturedEvents);
    }

    private sealed class RecordingAppointmentCreatedHandler(List<AppointmentCreatedEvent> events)
        : IEventHandler<AppointmentCreatedEvent>
    {
        public Task HandleAsync(AppointmentCreatedEvent @event, CancellationToken cancellationToken = default)
        {
            events.Add(@event);
            return Task.CompletedTask;
        }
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
