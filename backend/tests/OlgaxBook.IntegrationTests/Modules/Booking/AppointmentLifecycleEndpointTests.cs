using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using OlgaxBook.API.Controllers.Booking;
using OlgaxBook.Application.BusinessManagement.AuditLogs.Contracts;
using OlgaxBook.Application.BusinessManagement.OperatingHours.Contracts;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Events;
using OlgaxBook.Application.Modules.Booking.Availability;
using OlgaxBook.Application.Modules.Booking.Commands;
using OlgaxBook.Application.Modules.Booking.Queries;
using OlgaxBook.Application.Modules.Integrations.Payments;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Application.Modules.ResourceManagement.Services;
using OlgaxBook.Application.Modules.ResourceManagement.Staff;
using OlgaxBook.Application.Modules.ResourceManagement.StaffSchedules;
using OlgaxBook.Application.Modules.ResourceManagement.StaffServices;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.Infrastructure.Persistence;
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

        // Staff cancelling another staff's appointment -> 403 Forbidden
        var staffCancelOther = await staffClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{otherAppt.AppointmentId}/cancel",
            new CancelAppointmentRequest("Not my booking"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, staffCancelOther.StatusCode);

        // Staff cancelling own assigned appointment -> 200 OK
        var staffCancelOwn = await staffClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{ownAppt.AppointmentId}/cancel",
            new CancelAppointmentRequest("Customer rescheduled by phone"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, staffCancelOwn.StatusCode);
    }

    [Fact]
    public async Task RescheduleAppointment_SelfExclusionOverlap_IgnoresClientEndTime_ReleasesOldSlot_PreservesPayments_AndEmitsEvents()
    {
        var rescheduledSink = new ConcurrentQueue<AppointmentRescheduledEvent>();
        var auditSink = new ConcurrentQueue<BusinessAuditEvent>();
        using var factory = _fixture.Factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<IEventHandler<AppointmentRescheduledEvent>>(
                    new CapturingRescheduledHandler(rescheduledSink));
                services.AddSingleton<IEventHandler<BusinessAuditEvent>>(
                    new CapturingAuditHandler(auditSink));
            });
        });

        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync(factory, "lc-resch@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Reschedule Spa", "lc-resch-spa");
        var targetDate = GetFutureColomboDate(4);
        var dayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, dayKey, "09:00", "18:00");

        var svc = await CreateServiceAsync(ownerClient, business.Id, "Full Body Massage", 60, 6000m);
        var staff = await CreateStaffAsync(ownerClient, business.Id, "Ruwan Perera");
        await AssignStaffServicesAsync(ownerClient, business.Id, staff.Id, [svc.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staff.Id, dayKey, "09:00", "18:00");

        var originalStartUtc = ColomboToUtc(targetDate, 10, 0);
        var overlapStartUtc = ColomboToUtc(targetDate, 10, 30);
        var movedStartUtc = ColomboToUtc(targetDate, 14, 0);

        var appt = await CreateInternalBookingAsync(
            ownerClient, business.Id, originalStartUtc, svc.Id, staff.Id, "Resch Guest", "resch-guest@olgax.test");

        // Record a payment before rescheduling
        var payResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/payments",
            new RecordPaymentRequest(
                AppointmentId: appt.AppointmentId,
                Amount: 2000m,
                PaymentType: PaymentType.Deposit,
                PaymentMethod: PaymentMethod.CardTerminal,
                PaymentStatus: PaymentTransactionStatus.Succeeded,
                Notes: "Booking deposit"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, payResp.StatusCode);

        // 1. Overlapping self-excluded reschedule (10:00-11:00 -> 10:30-11:30) with bogus client endsAtUtc (should be IGNORED!)
        var bogusEndUtc = overlapStartUtc.AddMinutes(15);
        var overlapResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{appt.AppointmentId}/reschedule",
            new { startsAtUtc = overlapStartUtc, endsAtUtc = bogusEndUtc },
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, overlapResp.StatusCode);
        var overlapped = await overlapResp.Content.ReadFromJsonAsync<AppointmentDetailResponse>(ApiJsonOptions);
        Assert.NotNull(overlapped);
        Assert.Equal(overlapStartUtc, overlapped.StartsAtUtc);
        Assert.Equal(overlapStartUtc.AddMinutes(60), overlapped.EndsAtUtc); // Server recomputed from snapshot duration!
        Assert.Equal(overlapStartUtc, overlapped.Services[0].StartsAtUtc);
        Assert.Equal(overlapStartUtc.AddMinutes(60), overlapped.Services[0].EndsAtUtc);

        // 2. Move further to 14:00-15:00 so old 10:00 slot is completely freed
        var moveResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{appt.AppointmentId}/reschedule",
            new RescheduleAppointmentRequest(movedStartUtc),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, moveResp.StatusCode);
        var moved = await moveResp.Content.ReadFromJsonAsync<AppointmentDetailResponse>(ApiJsonOptions);
        Assert.NotNull(moved);
        Assert.Equal(movedStartUtc, moved.StartsAtUtc);
        Assert.Equal(movedStartUtc.AddMinutes(60), moved.EndsAtUtc);
        Assert.Equal("Full Body Massage", moved.Services[0].ServiceName);
        Assert.Equal(6000m, moved.TotalAmount.Amount);
        Assert.Single(moved.PaymentSummary.Payments);
        Assert.Equal(2000m, moved.PaymentSummary.PaidAmount.Amount);

        // Verify old 10:00 slot reappears and new 14:00 slot is blocked in M2-F02
        var availResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/availability/query",
            new QueryAvailabilityRequest(targetDate, [new QueryAvailabilityServiceItem(svc.Id, staff.Id)]),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, availResp.StatusCode);
        var avail = await availResp.Content.ReadFromJsonAsync<AvailabilityResponse>(ApiJsonOptions);
        Assert.Contains(avail!.Slots, s => s.StartsAtUtc == originalStartUtc);
        Assert.DoesNotContain(avail.Slots, s => s.StartsAtUtc == movedStartUtc);

        // Verify post-commit events + M4 notification row + untouched payment
        Assert.Contains(rescheduledSink.ToArray(), e =>
            e.AppointmentId == appt.AppointmentId &&
            e.PreviousStartAtUtc == overlapStartUtc &&
            e.NewStartAtUtc == movedStartUtc);
        Assert.Contains(auditSink.ToArray(), e => e.EntityId == appt.AppointmentId && e.Action == "appointment.rescheduled");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OlgaxBookDbContext>();
        var notificationRow = await db.Notifications.AsNoTracking()
            .FirstOrDefaultAsync(n => n.AppointmentId == appt.AppointmentId && n.NotificationType == NotificationType.AppointmentRescheduled);
        Assert.NotNull(notificationRow);

        // Verify persisted BusinessAuditLog entries appear in GET /audit-logs?entityType=Appointment
        var auditLogsResp = await ownerClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/audit-logs?entityType=Appointment");
        Assert.Equal(HttpStatusCode.OK, auditLogsResp.StatusCode);
        var auditLogs = await auditLogsResp.Content.ReadFromJsonAsync<PagedResponse<BusinessAuditLogItemDto>>(ApiJsonOptions);
        Assert.NotNull(auditLogs);
        Assert.Contains(auditLogs.Items, item =>
            item.EntityId == appt.AppointmentId &&
            item.Action == "Created" &&
            item.Summary.Contains("Created internal appointment", StringComparison.Ordinal));
        Assert.Contains(auditLogs.Items, item =>
            item.EntityId == appt.AppointmentId &&
            item.Action == "Updated" &&
            item.Summary == "Rescheduled appointment");
    }

    [Fact]
    public async Task RescheduleAppointment_RejectsTerminal409_RejectsConflict409_AndSerializesConcurrentMoves()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync(_fixture.Factory, "lc-resch-conc@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Concurrency Resch Spa", "lc-resch-conc-spa");
        var targetDate = GetFutureColomboDate(4);
        var dayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, dayKey, "09:00", "18:00");

        var svc = await CreateServiceAsync(ownerClient, business.Id, "Precision Cut", 60, 2500m);
        var staff = await CreateStaffAsync(ownerClient, business.Id, "Kamal Silva");
        await AssignStaffServicesAsync(ownerClient, business.Id, staff.Id, [svc.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staff.Id, dayKey, "09:00", "18:00");

        var appt1 = await CreateInternalBookingAsync(ownerClient, business.Id, ColomboToUtc(targetDate, 9, 0), svc.Id, staff.Id, "Guest 1");
        var appt2 = await CreateInternalBookingAsync(ownerClient, business.Id, ColomboToUtc(targetDate, 11, 0), svc.Id, staff.Id, "Guest 2");
        var apptDone = await CreateInternalBookingAsync(ownerClient, business.Id, ColomboToUtc(targetDate, 13, 0), svc.Id, staff.Id, "Guest Done");
        var apptCancelled = await CreateInternalBookingAsync(ownerClient, business.Id, ColomboToUtc(targetDate, 14, 0), svc.Id, staff.Id, "Guest Cancel");

        Assert.Equal(HttpStatusCode.OK, (await ownerClient.PostAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{apptDone.AppointmentId}/complete", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ownerClient.PostAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{apptCancelled.AppointmentId}/cancel", null)).StatusCode);

        // Terminal statuses -> 409 Conflict
        var targetSlotUtc = ColomboToUtc(targetDate, 16, 0);
        Assert.Equal(HttpStatusCode.Conflict, (await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{apptDone.AppointmentId}/reschedule",
            new RescheduleAppointmentRequest(targetSlotUtc), ApiJsonOptions)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{apptCancelled.AppointmentId}/reschedule",
            new RescheduleAppointmentRequest(targetSlotUtc), ApiJsonOptions)).StatusCode);

        // Conflict with another booking -> 409 Conflict
        Assert.Equal(HttpStatusCode.Conflict, (await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{appt1.AppointmentId}/reschedule",
            new RescheduleAppointmentRequest(ColomboToUtc(targetDate, 11, 0)), ApiJsonOptions)).StatusCode);

        // Concurrent double-reschedule into the exact same slot -> strictly 1 x 200 OK, 1 x 409 Conflict
        var move1 = ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{appt1.AppointmentId}/reschedule",
            new RescheduleAppointmentRequest(targetSlotUtc), ApiJsonOptions);
        var move2 = ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{appt2.AppointmentId}/reschedule",
            new RescheduleAppointmentRequest(targetSlotUtc), ApiJsonOptions);
        var responses = await Task.WhenAll(move1, move2);

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task RescheduleAppointment_StaffRole_AllowsOwn_RejectsUnassignedAndReassignmentWith403()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync(_fixture.Factory, "lc-r-owner@olgax.test");
        var (staffClient, staffUserId) = await CreateAuthenticatedUserClientAsync(_fixture.Factory, "lc-r-staff@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Staff Resch Spa", "lc-r-staff-spa");
        var targetDate = GetFutureColomboDate(4);
        var dayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, dayKey, "09:00", "17:00");

        var svc = await CreateServiceAsync(ownerClient, business.Id, "Trim", 30, 1000m);
        var staffOwn = await CreateStaffAsync(ownerClient, business.Id, "Own Stylist");
        var staffOther = await CreateStaffAsync(ownerClient, business.Id, "Other Stylist");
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
        var otherAppt = await CreateInternalBookingAsync(ownerClient, business.Id, ColomboToUtc(targetDate, 10, 0), svc.Id, staffOther.Id, "Other Guest");

        // Unassigned appointment -> 403 Forbidden
        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{otherAppt.AppointmentId}/reschedule",
            new RescheduleAppointmentRequest(ColomboToUtc(targetDate, 12, 0)), ApiJsonOptions)).StatusCode);

        // Staff attempting to reassign to another staff during reschedule -> 403 Forbidden
        Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{ownAppt.AppointmentId}/reschedule",
            new RescheduleAppointmentRequest(
                ColomboToUtc(targetDate, 12, 0),
                [new AppointmentSegmentStaffAssignment(1, staffOther.Id)]),
            ApiJsonOptions)).StatusCode);

        // Staff rescheduling own appointment (same staff) -> 200 OK
        Assert.Equal(HttpStatusCode.OK, (await staffClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{ownAppt.AppointmentId}/reschedule",
            new RescheduleAppointmentRequest(ColomboToUtc(targetDate, 12, 0)), ApiJsonOptions)).StatusCode);
    }

    private sealed class CapturingRescheduledHandler : IEventHandler<AppointmentRescheduledEvent>
    {
        private readonly ConcurrentQueue<AppointmentRescheduledEvent> _sink;

        public CapturingRescheduledHandler(ConcurrentQueue<AppointmentRescheduledEvent> sink)
        {
            _sink = sink;
        }

        public Task HandleAsync(AppointmentRescheduledEvent @event, CancellationToken cancellationToken = default)
        {
            _sink.Enqueue(@event);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task CancelAppointment_ReleasesSlot_PreservesPaymentsAndSnapshots_RejectsTerminal409_AndEmitsEvents()
    {
        var cancelledSink = new ConcurrentQueue<AppointmentCancelledEvent>();
        var auditSink = new ConcurrentQueue<BusinessAuditEvent>();
        using var factory = _fixture.Factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<IEventHandler<AppointmentCancelledEvent>>(
                    new CapturingCancelledHandler(cancelledSink));
                services.AddSingleton<IEventHandler<BusinessAuditEvent>>(
                    new CapturingAuditHandler(auditSink));
            });
        });

        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync(factory, "lc-cancel@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Cancel Spa", "lc-cancel-spa");
        var targetDate = GetFutureColomboDate(3);
        var dayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, dayKey, "09:00", "17:00");

        var svc = await CreateServiceAsync(ownerClient, business.Id, "Deep Tissue", 60, 4000m);
        var staff = await CreateStaffAsync(ownerClient, business.Id, "Nimal Silva");
        await AssignStaffServicesAsync(ownerClient, business.Id, staff.Id, [svc.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, business.Id, staff.Id, dayKey, "09:00", "17:00");

        var targetSlotUtc = ColomboToUtc(targetDate, 10, 0);
        var appt = await CreateInternalBookingAsync(ownerClient, business.Id, targetSlotUtc, svc.Id, staff.Id, "Cancel Guest", "cancel-guest@olgax.test");

        // Record a deposit payment before cancelling
        var paymentResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/payments",
            new RecordPaymentRequest(
                AppointmentId: appt.AppointmentId,
                Amount: 1500m,
                PaymentType: PaymentType.Deposit,
                PaymentMethod: PaymentMethod.Cash,
                PaymentStatus: PaymentTransactionStatus.Succeeded,
                Notes: "Deposit upfront"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, paymentResp.StatusCode);

        // Confirm slot is blocked in M2-F02 availability query BEFORE cancel
        var availBefore = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/availability/query",
            new QueryAvailabilityRequest(targetDate, [new QueryAvailabilityServiceItem(svc.Id, staff.Id)]),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, availBefore.StatusCode);
        var beforeBody = await availBefore.Content.ReadFromJsonAsync<AvailabilityResponse>(ApiJsonOptions);
        Assert.DoesNotContain(beforeBody!.Slots, s => s.StartsAtUtc == targetSlotUtc);

        // Too-long cancellationReason -> 400 Bad Request
        var badResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{appt.AppointmentId}/cancel",
            new CancelAppointmentRequest(new string('x', 1001)),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, badResp.StatusCode);

        // Cancel Confirmed/Pending appointment with reason -> 200 OK
        var cancelResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{appt.AppointmentId}/cancel",
            new CancelAppointmentRequest("  Guest requested cancellation  "),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, cancelResp.StatusCode);
        var cancelled = await cancelResp.Content.ReadFromJsonAsync<AppointmentDetailResponse>(ApiJsonOptions);
        Assert.NotNull(cancelled);
        Assert.Equal(AppointmentStatus.Cancelled, cancelled.Status);
        Assert.Equal("Guest requested cancellation", cancelled.CancellationReason);
        Assert.NotNull(cancelled.CancelledAtUtc);
        Assert.Equal("Deep Tissue", cancelled.Services[0].ServiceName);
        Assert.Equal(4000m, cancelled.TotalAmount.Amount);
        // Payment record untouched
        Assert.Single(cancelled.PaymentSummary.Payments);
        Assert.Equal(1500m, cancelled.PaymentSummary.PaidAmount.Amount);

        // Re-cancelling an already Cancelled appointment -> 409 Conflict
        var secondCancel = await ownerClient.PostAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{appt.AppointmentId}/cancel", null);
        Assert.Equal(HttpStatusCode.Conflict, secondCancel.StatusCode);

        // Cancelling a Completed appointment -> 409 Conflict
        var apptDone = await CreateInternalBookingAsync(ownerClient, business.Id, ColomboToUtc(targetDate, 12, 0), svc.Id, staff.Id, "Done Guest");
        Assert.Equal(HttpStatusCode.OK, (await ownerClient.PostAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{apptDone.AppointmentId}/complete", null)).StatusCode);
        var cancelDone = await ownerClient.PostAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{apptDone.AppointmentId}/cancel", null);
        Assert.Equal(HttpStatusCode.Conflict, cancelDone.StatusCode);

        // Confirm slot REAPPEARS in M2-F02 availability query AFTER cancel
        var availAfter = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/availability/query",
            new QueryAvailabilityRequest(targetDate, [new QueryAvailabilityServiceItem(svc.Id, staff.Id)]),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, availAfter.StatusCode);
        var afterBody = await availAfter.Content.ReadFromJsonAsync<AvailabilityResponse>(ApiJsonOptions);
        Assert.Contains(afterBody!.Slots, s => s.StartsAtUtc == targetSlotUtc);

        // Verify post-commit events + persisted Payment & M4 Notification rows
        Assert.Contains(cancelledSink.ToArray(), e => e.AppointmentId == appt.AppointmentId && e.CancellationReason == "Guest requested cancellation");
        Assert.Contains(auditSink.ToArray(), e => e.EntityId == appt.AppointmentId && e.Action == "appointment.cancelled");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OlgaxBookDbContext>();
        var paymentRow = await db.Payments.AsNoTracking().SingleAsync(p => p.AppointmentId == appt.AppointmentId);
        Assert.Equal(1500m, paymentRow.Amount);
        Assert.Equal(PaymentTransactionStatus.Succeeded, paymentRow.PaymentStatus);

        var notificationRow = await db.Notifications.AsNoTracking()
            .FirstOrDefaultAsync(n => n.AppointmentId == appt.AppointmentId && n.NotificationType == NotificationType.AppointmentCancelled);
        Assert.NotNull(notificationRow);

        var cancelAuditResp = await ownerClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/audit-logs?entityType=Appointment");
        Assert.Equal(HttpStatusCode.OK, cancelAuditResp.StatusCode);
        var cancelAuditLogs = await cancelAuditResp.Content.ReadFromJsonAsync<PagedResponse<BusinessAuditLogItemDto>>(ApiJsonOptions);
        Assert.NotNull(cancelAuditLogs);
        Assert.Contains(cancelAuditLogs.Items, item =>
            item.EntityId == appt.AppointmentId &&
            item.Action == "Cancelled" &&
            item.Summary == "Cancelled appointment");
    }

    private sealed class CapturingCancelledHandler : IEventHandler<AppointmentCancelledEvent>
    {
        private readonly ConcurrentQueue<AppointmentCancelledEvent> _sink;

        public CapturingCancelledHandler(ConcurrentQueue<AppointmentCancelledEvent> sink)
        {
            _sink = sink;
        }

        public Task HandleAsync(AppointmentCancelledEvent @event, CancellationToken cancellationToken = default)
        {
            _sink.Enqueue(@event);
            return Task.CompletedTask;
        }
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
        string customerName,
        string? customerEmail = null)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/v1/businesses/{businessId}/appointments",
            new CreateInternalAppointmentRequest(
                StartsAtUtc: startsAtUtc,
                Services: [new BookingServiceRequestItem(serviceId, staffMemberId)],
                Customer: new BookingCustomerInput(customerName, customerEmail)),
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
