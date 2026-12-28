using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

using OlgaxBook.API.Controllers.Booking;
using OlgaxBook.Application.BusinessManagement.OperatingHours.Contracts;
using OlgaxBook.Application.Common.Events;
using OlgaxBook.Application.Modules.Booking.Commands;
using OlgaxBook.Application.Modules.Booking.Queries;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Application.Modules.ResourceManagement.Services;
using OlgaxBook.Application.Modules.ResourceManagement.Staff;
using OlgaxBook.Application.Modules.ResourceManagement.StaffSchedules;
using OlgaxBook.Application.Modules.ResourceManagement.StaffServices;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.Booking;

/// <summary>
/// Real PostgreSQL 17 integration tests for appointment status transitions and staff reassignment
/// (<c>OLGAXBOOK-41</c> / <c>M2-F07</c>).
/// </summary>
[Collection(PostgresTestCollection.Name)]
public sealed class AppointmentLifecycleEndpointTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();
    private static readonly TimeSpan ColomboOffset = TimeSpan.FromHours(5.5);

    private readonly PostgresTestFixture _fixture;

    public AppointmentLifecycleEndpointTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task StatusTransitions_ValidLifecycle_UpdatesStatusPreservesSnapshotsAndEmitsAuditEvents()
    {
        var auditSink = new ConcurrentQueue<BusinessAuditEvent>();
        using var factory = _fixture.Factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<IEventHandler<BusinessAuditEvent>>(
                    new CapturingAuditHandler(auditSink));
            });
        });

        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync(factory, "lc-valid@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Lifecycle Spa", "lc-valid-spa");
        var targetDate = GetFutureColomboDate(3);
        var dayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, dayKey, "09:00", "17:00");

        var svc = await CreateServiceAsync(ownerClient, business.Id, "Signature Cut", 30, 1500m);
        var staff = await CreateStaffAsync(ownerClient, business.Id, "Kasun Perera");
        await AssignStaffServicesAsync(ownerClient, business.Id, staff.Id, [svc.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staff.Id, dayKey, "09:00", "17:00");

        var appt1 = await CreateInternalBookingAsync(ownerClient, business.Id, ColomboToUtc(targetDate, 10, 0), svc.Id, staff.Id, "Guest 1");
        var appt2 = await CreateInternalBookingAsync(ownerClient, business.Id, ColomboToUtc(targetDate, 11, 0), svc.Id, staff.Id, "Guest 2");
        var appt3 = await CreateInternalBookingAsync(ownerClient, business.Id, ColomboToUtc(targetDate, 12, 0), svc.Id, staff.Id, "Guest 3");

        // Confirm -> Complete (appt1)
        var confirmResp = await ownerClient.PostAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{appt1.AppointmentId}/confirm", null);
        Assert.Equal(HttpStatusCode.OK, confirmResp.StatusCode);
        var confirmed = await confirmResp.Content.ReadFromJsonAsync<AppointmentDetailResponse>(ApiJsonOptions);
        Assert.NotNull(confirmed);
        Assert.Equal(AppointmentStatus.Confirmed, confirmed.Status);
        Assert.Equal(1500m, confirmed.TotalAmount.Amount);
        Assert.Equal("Signature Cut", confirmed.Services[0].ServiceName);

        var completeResp = await ownerClient.PostAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{appt1.AppointmentId}/complete", null);
        Assert.Equal(HttpStatusCode.OK, completeResp.StatusCode);
        var completed = await completeResp.Content.ReadFromJsonAsync<AppointmentDetailResponse>(ApiJsonOptions);
        Assert.NotNull(completed);
        Assert.Equal(AppointmentStatus.Completed, completed.Status);

        // Pending -> NoShow (appt2)
        var noShowResp = await ownerClient.PostAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{appt2.AppointmentId}/no-show", null);
        Assert.Equal(HttpStatusCode.OK, noShowResp.StatusCode);
        var noShow = await noShowResp.Content.ReadFromJsonAsync<AppointmentDetailResponse>(ApiJsonOptions);
        Assert.NotNull(noShow);
        Assert.Equal(AppointmentStatus.NoShow, noShow.Status);

        // Pending -> Completed directly (appt3)
        var directCompleteResp = await ownerClient.PostAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{appt3.AppointmentId}/complete", null);
        Assert.Equal(HttpStatusCode.OK, directCompleteResp.StatusCode);
        var directCompleted = await directCompleteResp.Content.ReadFromJsonAsync<AppointmentDetailResponse>(ApiJsonOptions);
        Assert.NotNull(directCompleted);
        Assert.Equal(AppointmentStatus.Completed, directCompleted.Status);

        // Audit events emitted post-commit
        var events = auditSink.ToArray();
        Assert.Contains(events, e => e.EntityId == appt1.AppointmentId && e.Action == "appointment.confirmed");
        Assert.Contains(events, e => e.EntityId == appt1.AppointmentId && e.Action == "appointment.completed");
        Assert.Contains(events, e => e.EntityId == appt2.AppointmentId && e.Action == "appointment.no_show");
        Assert.Contains(events, e => e.EntityId == appt3.AppointmentId && e.Action == "appointment.completed");
    }

    [Fact]
    public async Task StatusTransitions_InvalidTransitions_Return409Conflict()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync(_fixture.Factory, "lc-409@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Guard Spa", "lc-guard-spa");
        var targetDate = GetFutureColomboDate(3);
        var dayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, dayKey, "09:00", "17:00");

        var svc = await CreateServiceAsync(ownerClient, business.Id, "Facial", 30, 2000m);
        var staff = await CreateStaffAsync(ownerClient, business.Id, "Nadia Silva");
        await AssignStaffServicesAsync(ownerClient, business.Id, staff.Id, [svc.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staff.Id, dayKey, "09:00", "17:00");

        var appt = await CreateInternalBookingAsync(ownerClient, business.Id, ColomboToUtc(targetDate, 10, 0), svc.Id, staff.Id, "Guest");

        // Force status to Cancelled in DB to test Cancelled -> Completed rejection
        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var entity = await db.Appointments.FindAsync(appt.AppointmentId);
            Assert.NotNull(entity);
            entity.Status = AppointmentStatus.Cancelled;
            entity.CancelledAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
        });

        var cancelledToCompleted = await ownerClient.PostAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{appt.AppointmentId}/complete", null);
        Assert.Equal(HttpStatusCode.Conflict, cancelledToCompleted.StatusCode);
        using (var doc = await JsonDocument.ParseAsync(await cancelledToCompleted.Content.ReadAsStreamAsync()))
        {
            Assert.Equal("INVALID_STATUS_TRANSITION", doc.RootElement.GetProperty("code").GetString());
        }

        // Complete -> Confirm rejected
        var appt2 = await CreateInternalBookingAsync(ownerClient, business.Id, ColomboToUtc(targetDate, 11, 0), svc.Id, staff.Id, "Guest 2");
        Assert.Equal(HttpStatusCode.OK, (await ownerClient.PostAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{appt2.AppointmentId}/complete", null)).StatusCode);

        var completedToConfirm = await ownerClient.PostAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{appt2.AppointmentId}/confirm", null);
        Assert.Equal(HttpStatusCode.Conflict, completedToConfirm.StatusCode);
    }

    [Fact]
    public async Task ReassignStaff_ValidatesEligibilityConflictsAndStatus_AndEmitsAuditEvent()
    {
        var auditSink = new ConcurrentQueue<BusinessAuditEvent>();
        using var factory = _fixture.Factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<IEventHandler<BusinessAuditEvent>>(
                    new CapturingAuditHandler(auditSink));
            });
        });

        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync(factory, "lc-reassign@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Reassign Salon", "lc-reassign-salon");
        var targetDate = GetFutureColomboDate(3);
        var dayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, dayKey, "09:00", "17:00");

        var svc = await CreateServiceAsync(ownerClient, business.Id, "Massage", 60, 4000m);
        var staffA = await CreateStaffAsync(ownerClient, business.Id, "Staff Alpha");
        var staffB = await CreateStaffAsync(ownerClient, business.Id, "Staff Beta");
        var staffBusy = await CreateStaffAsync(ownerClient, business.Id, "Staff Busy");
        var staffIneligible = await CreateStaffAsync(ownerClient, business.Id, "Staff Ineligible");

        await AssignStaffServicesAsync(ownerClient, business.Id, staffA.Id, [svc.Id]);
        await AssignStaffServicesAsync(ownerClient, business.Id, staffB.Id, [svc.Id]);
        await AssignStaffServicesAsync(ownerClient, business.Id, staffBusy.Id, [svc.Id]);
        // staffIneligible is intentionally NOT assigned svc.Id

        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staffA.Id, dayKey, "09:00", "17:00");
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staffB.Id, dayKey, "09:00", "17:00");
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staffBusy.Id, dayKey, "09:00", "17:00");
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staffIneligible.Id, dayKey, "09:00", "17:00");

        var slotStart = ColomboToUtc(targetDate, 10, 0);
        var appt = await CreateInternalBookingAsync(ownerClient, business.Id, slotStart, svc.Id, staffA.Id, "VIP Guest");
        _ = await CreateInternalBookingAsync(ownerClient, business.Id, slotStart, svc.Id, staffBusy.Id, "Other Guest");

        // 1. Ineligible staff -> 400 Bad Request
        var ineligibleResp = await ownerClient.PatchAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{appt.AppointmentId}/staff",
            new UpdateAppointmentStaffRequest([new AppointmentSegmentStaffAssignment(1, staffIneligible.Id)]),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, ineligibleResp.StatusCode);

        // 2. Busy/conflicting staff -> 409 STAFF_UNAVAILABLE
        var conflictResp = await ownerClient.PatchAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{appt.AppointmentId}/staff",
            new UpdateAppointmentStaffRequest([new AppointmentSegmentStaffAssignment(1, staffBusy.Id)]),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, conflictResp.StatusCode);
        using (var doc = await JsonDocument.ParseAsync(await conflictResp.Content.ReadAsStreamAsync()))
        {
            Assert.Equal("STAFF_UNAVAILABLE", doc.RootElement.GetProperty("code").GetString());
        }

        // 3. Valid eligible & free staff -> 200 OK, snapshots preserved, audit event emitted
        var okResp = await ownerClient.PatchAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{appt.AppointmentId}/staff",
            new UpdateAppointmentStaffRequest([new AppointmentSegmentStaffAssignment(1, staffB.Id)]),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, okResp.StatusCode);
        var updated = await okResp.Content.ReadFromJsonAsync<AppointmentDetailResponse>(ApiJsonOptions);
        Assert.NotNull(updated);
        Assert.Equal(staffB.Id, updated.Services[0].StaffMemberId);
        Assert.Equal("Staff Beta", updated.Services[0].StaffName);
        Assert.Equal(4000m, updated.TotalAmount.Amount);
        Assert.Equal("Massage", updated.Services[0].ServiceName);

        Assert.Contains(
            auditSink.ToArray(),
            e => e.EntityId == appt.AppointmentId && e.Action == "appointment.staff_reassigned");

        // 4. Reassigning a Completed appointment -> 409 APPOINTMENT_NOT_MODIFIABLE
        Assert.Equal(HttpStatusCode.OK, (await ownerClient.PostAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{appt.AppointmentId}/complete", null)).StatusCode);

        var completedReassign = await ownerClient.PatchAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{appt.AppointmentId}/staff",
            new UpdateAppointmentStaffRequest([new AppointmentSegmentStaffAssignment(1, staffA.Id)]),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, completedReassign.StatusCode);
        using (var doc = await JsonDocument.ParseAsync(await completedReassign.Content.ReadAsStreamAsync()))
        {
            Assert.Equal("APPOINTMENT_NOT_MODIFIABLE", doc.RootElement.GetProperty("code").GetString());
        }
    }

    [Fact]
    public async Task LifecycleEndpoints_EnforceD2Rbac_StaffOwnOnlyAndOwnerAdminOnlyForReassign()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync(_fixture.Factory, "lc-rbac-owner@olgax.test");
        var (staffClient, staffUserId) = await CreateAuthenticatedUserClientAsync(_fixture.Factory, "lc-rbac-staff@olgax.test");
        var (outsiderClient, _) = await CreateAuthenticatedUserClientAsync(_fixture.Factory, "lc-rbac-outsider@olgax.test");

        var business = await CreateBusinessAsync(ownerClient, "RBAC Salon", "lc-rbac-salon");
        var targetDate = GetFutureColomboDate(3);
        var dayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, dayKey, "09:00", "17:00");

        var svc = await CreateServiceAsync(ownerClient, business.Id, "Cut", 30, 1200m);
        var staffOwn = await CreateStaffAsync(ownerClient, business.Id, "Own Staff");
        var staffOther = await CreateStaffAsync(ownerClient, business.Id, "Colleague Staff");
        await AssignStaffServicesAsync(ownerClient, business.Id, staffOwn.Id, [svc.Id]);
        await AssignStaffServicesAsync(ownerClient, business.Id, staffOther.Id, [svc.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staffOwn.Id, dayKey, "09:00", "17:00");
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staffOther.Id, dayKey, "09:00", "17:00");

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
            await linking.LinkUserAsync(business.Id, staffOwn.Id, staffUserId);
        }

        var ownAppt = await CreateInternalBookingAsync(ownerClient, business.Id, ColomboToUtc(targetDate, 10, 0), svc.Id, staffOwn.Id, "Own Guest");
        var otherAppt = await CreateInternalBookingAsync(ownerClient, business.Id, ColomboToUtc(targetDate, 11, 0), svc.Id, staffOther.Id, "Other Guest");

        // Anonymous -> 401
        using var anonClient = _fixture.Factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.PostAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{ownAppt.AppointmentId}/confirm", null)).StatusCode);

        // Outsider -> 403
        Assert.Equal(HttpStatusCode.Forbidden, (await outsiderClient.PostAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{ownAppt.AppointmentId}/confirm", null)).StatusCode);

        // Staff on colleague's appointment -> 403
        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.PostAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{otherAppt.AppointmentId}/confirm", null)).StatusCode);

        // Staff calling PATCH .../staff -> 403 (AppointmentsManageAll required)
        var staffReassign = await staffClient.PatchAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{ownAppt.AppointmentId}/staff",
            new UpdateAppointmentStaffRequest([new AppointmentSegmentStaffAssignment(1, staffOther.Id)]),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, staffReassign.StatusCode);

        // Staff on own assigned appointment -> 200 OK
        var staffConfirmOwn = await staffClient.PostAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{ownAppt.AppointmentId}/confirm", null);
        Assert.Equal(HttpStatusCode.OK, staffConfirmOwn.StatusCode);
    }

    private sealed class CapturingAuditHandler : IEventHandler<BusinessAuditEvent>
    {
        private readonly ConcurrentQueue<BusinessAuditEvent> _sink;

        public CapturingAuditHandler(ConcurrentQueue<BusinessAuditEvent> sink)
        {
            _sink = sink;
        }

        public Task HandleAsync(BusinessAuditEvent @event, CancellationToken cancellationToken = default)
        {
            _sink.Enqueue(@event);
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

    private static async Task<(HttpClient Client, Guid UserId)> CreateAuthenticatedUserClientAsync(
        Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory,
        string email)
    {
        using var anonClient = factory.CreateClient();

        var registerResponse = await anonClient.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterUserRequest("Test User", email, "Password123"));
        Assert.Equal(HttpStatusCode.Created, registerResponse.StatusCode);

        var user = await registerResponse.Content.ReadFromJsonAsync<UserResponse>(ApiJsonOptions);
        Assert.NotNull(user);

        var authedClient = factory.CreateClient();
        authedClient.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue(
                "Bearer",
                TestAuthHelper.CreateBearerToken(user.Id, user.Email));
        return (authedClient, user.Id);
    }

    private static async Task<BusinessResponse> CreateBusinessAsync(HttpClient client, string name, string slug)
    {
        var response = await client.PostAsJsonAsync(
            "/api/v1/businesses",
            new CreateBusinessRequest(name, slug, "Asia/Colombo", "LKR"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<BusinessResponse>(ApiJsonOptions))!;
    }

    private static async Task ConfigureHoursAsync(HttpClient client, Guid businessId, string weekdayKey, string startTime, string endTime)
    {
        var response = await client.PutAsJsonAsync(
            $"/api/v1/businesses/{businessId}/business-hours",
            new UpdateBusinessOperatingHoursRequest(
                [new UpdateDayOperatingHoursRequest(weekdayKey, [new UpdateOperatingHourPeriodRequest(startTime, endTime)])]),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<ServiceResponse> CreateServiceAsync(HttpClient client, Guid businessId, string name, int durationMinutes, decimal price)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/v1/businesses/{businessId}/services",
            new CreateServiceRequest(name, null, durationMinutes, price),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ServiceResponse>(ApiJsonOptions))!;
    }

    private static async Task<StaffMemberResponse> CreateStaffAsync(HttpClient client, Guid businessId, string fullName)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/v1/businesses/{businessId}/staff",
            new CreateStaffMemberRequest(fullName, null, null, null),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<StaffMemberResponse>(ApiJsonOptions))!;
    }

    private static async Task AssignStaffServicesAsync(HttpClient client, Guid businessId, Guid staffMemberId, IReadOnlyList<Guid> serviceIds)
    {
        var response = await client.PutAsJsonAsync(
            $"/api/v1/businesses/{businessId}/staff/{staffMemberId}/services",
            new ReplaceStaffServicesRequest(serviceIds),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task SetStaffWeekdayScheduleAsync(HttpClient client, Guid businessId, Guid staffMemberId, string weekdayKey, string startTime, string endTime)
    {
        var response = await client.PutAsJsonAsync(
            $"/api/v1/businesses/{businessId}/staff/{staffMemberId}/schedules",
            new UpdateStaffScheduleRequest(
                [new UpdateStaffDayScheduleRequest(weekdayKey, [new UpdateStaffShiftRequest(startTime, endTime)])]),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task<BookingConfirmationResponse> CreateInternalBookingAsync(
        HttpClient client,
        Guid businessId,
        DateTimeOffset startsAtUtc,
        Guid serviceId,
        Guid staffMemberId,
        string customerName)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/v1/businesses/{businessId}/appointments",
            new CreateInternalAppointmentRequest(
                StartsAtUtc: startsAtUtc,
                Services: [new BookingServiceRequestItem(serviceId, staffMemberId)],
                Customer: new BookingCustomerInput(customerName, null)),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<BookingConfirmationResponse>(ApiJsonOptions))!;
    }

    private static JsonSerializerOptions CreateApiJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        return options;
    }
}
