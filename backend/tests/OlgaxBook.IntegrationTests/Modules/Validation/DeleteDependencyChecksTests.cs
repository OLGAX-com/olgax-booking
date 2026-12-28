using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using OlgaxBook.API.Controllers.Booking;
using OlgaxBook.Application.BusinessManagement.OperatingHours.Contracts;
using OlgaxBook.Application.Modules.Booking.Commands;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Application.Modules.ResourceManagement.Services;
using OlgaxBook.Application.Modules.ResourceManagement.Staff;
using OlgaxBook.Application.Modules.ResourceManagement.StaffExceptions;
using OlgaxBook.Application.Modules.ResourceManagement.StaffSchedules;
using OlgaxBook.Application.Modules.ResourceManagement.StaffServices;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.Domain.Modules.ResourceManagement.Enums;
using OlgaxBook.Infrastructure.Persistence;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.Validation;

/// <summary>
/// Real PostgreSQL 17 integration tests verifying Option A delete dependency protection:
/// active (<c>Pending</c>/<c>Confirmed</c>) bookings reject deletion with <c>409 Conflict</c>,
/// historical/relational references soft-deactivate (<c>204</c>), unreferenced rows hard-delete (<c>204</c>),
/// and concurrent booking-vs-delete never leaks <c>500</c> or orphans foreign keys.
/// </summary>
[Collection(PostgresTestCollection.Name)]
public sealed class DeleteDependencyChecksTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();
    private static readonly TimeSpan ColomboOffset = TimeSpan.FromHours(5.5);

    private readonly PostgresTestFixture _fixture;

    public DeleteDependencyChecksTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task DeleteService_RejectsActiveAppointmentWith409_SoftDeactivatesHistorical_HardDeletesUnreferenced()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("del-svc@olgax.test");
        var biz = await CreateBusinessAsync(ownerClient, "Delete Svc Salon", "del-svc-salon");
        var targetDate = GetFutureColomboDate(3);
        var dayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, biz.Id, dayKey, "09:00", "17:00");

        var staff = await CreateStaffAsync(ownerClient, biz.Id, "Kasun");
        var activeSvc = await CreateServiceAsync(ownerClient, biz.Id, "Active Cut", 30, 1500m);
        var histSvc = await CreateServiceAsync(ownerClient, biz.Id, "Historical Cut", 30, 1800m);
        var unrefSvc = await CreateServiceAsync(ownerClient, biz.Id, "Unused Cut", 30, 1000m);

        await AssignStaffServicesAsync(ownerClient, biz.Id, staff.Id, [activeSvc.Id, histSvc.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, biz.Id, staff.Id, dayKey, "09:00", "17:00");

        var activeAppt = await CreateInternalBookingAsync(ownerClient, biz.Id, ColomboToUtc(targetDate, 10, 0), activeSvc.Id, staff.Id, "Guest Active");
        var histAppt = await CreateInternalBookingAsync(ownerClient, biz.Id, ColomboToUtc(targetDate, 11, 0), histSvc.Id, staff.Id, "Guest Done");

        // Mark historical appointment Completed so only historical reference remains.
        Assert.Equal(HttpStatusCode.OK, (await ownerClient.PostAsync(
            $"/api/v1/businesses/{biz.Id}/appointments/{histAppt.AppointmentId}/complete", null)).StatusCode);

        // 1. Service with Pending appointment -> 409 SERVICE_HAS_ACTIVE_APPOINTMENTS
        var pendingDelResp = await ownerClient.DeleteAsync($"/api/v1/businesses/{biz.Id}/services/{activeSvc.Id}");
        Assert.Equal(HttpStatusCode.Conflict, pendingDelResp.StatusCode);
        using (var doc = await JsonDocument.ParseAsync(await pendingDelResp.Content.ReadAsStreamAsync()))
        {
            Assert.Equal("SERVICE_HAS_ACTIVE_APPOINTMENTS", doc.RootElement.GetProperty("code").GetString());
        }

        // 2. Service with Confirmed appointment -> 409 SERVICE_HAS_ACTIVE_APPOINTMENTS
        Assert.Equal(HttpStatusCode.OK, (await ownerClient.PostAsync(
            $"/api/v1/businesses/{biz.Id}/appointments/{activeAppt.AppointmentId}/confirm", null)).StatusCode);
        var confirmedDelResp = await ownerClient.DeleteAsync($"/api/v1/businesses/{biz.Id}/services/{activeSvc.Id}");
        Assert.Equal(HttpStatusCode.Conflict, confirmedDelResp.StatusCode);

        // 3. Service with only Completed appointment -> 204 Soft-deactivate, snapshot preserved
        var histDelResp = await ownerClient.DeleteAsync($"/api/v1/businesses/{biz.Id}/services/{histSvc.Id}");
        Assert.Equal(HttpStatusCode.NoContent, histDelResp.StatusCode);

        // 4. Unreferenced service -> 204 Hard-delete
        var unrefDelResp = await ownerClient.DeleteAsync($"/api/v1/businesses/{biz.Id}/services/{unrefSvc.Id}");
        Assert.Equal(HttpStatusCode.NoContent, unrefDelResp.StatusCode);

        using var scope = _fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OlgaxBookDbContext>();

        Assert.True((await db.Services.AsNoTracking().SingleAsync(s => s.Id == activeSvc.Id)).IsActive);
        Assert.False((await db.Services.AsNoTracking().SingleAsync(s => s.Id == histSvc.Id)).IsActive);
        Assert.Null(await db.Services.AsNoTracking().SingleOrDefaultAsync(s => s.Id == unrefSvc.Id));

        var snapshot = await db.AppointmentServices.AsNoTracking().SingleAsync(a => a.AppointmentId == histAppt.AppointmentId);
        Assert.Equal("Historical Cut", snapshot.ServiceNameSnapshot);
        Assert.Equal(1800m, snapshot.UnitPriceSnapshot);
    }

    [Fact]
    public async Task DeleteStaff_RejectsActiveAppointmentWith409_SoftDeactivatesHistoricalAndInvitation_HardDeletesUnreferenced()
    {
        var (ownerClient, ownerUserId) = await CreateAuthenticatedUserClientAsync("del-stf@olgax.test");
        var biz = await CreateBusinessAsync(ownerClient, "Delete Staff Salon", "del-stf-salon");
        var targetDate = GetFutureColomboDate(3);
        var dayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, biz.Id, dayKey, "09:00", "17:00");

        var svc = await CreateServiceAsync(ownerClient, biz.Id, "Standard Cut", 30, 1500m);
        var activeStaff = await CreateStaffAsync(ownerClient, biz.Id, "Active Staff");
        var histStaff = await CreateStaffAsync(ownerClient, biz.Id, "Historical Staff");
        var invitedStaff = await CreateStaffAsync(ownerClient, biz.Id, "Invited Staff");
        var unrefStaff = await CreateStaffAsync(ownerClient, biz.Id, "Unused Staff");

        await AssignStaffServicesAsync(ownerClient, biz.Id, activeStaff.Id, [svc.Id]);
        await AssignStaffServicesAsync(ownerClient, biz.Id, histStaff.Id, [svc.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, biz.Id, activeStaff.Id, dayKey, "09:00", "17:00");
        await SetStaffWeekdayScheduleAsync(ownerClient, biz.Id, histStaff.Id, dayKey, "09:00", "17:00");

        var activeAppt = await CreateInternalBookingAsync(ownerClient, biz.Id, ColomboToUtc(targetDate, 10, 0), svc.Id, activeStaff.Id, "Guest A");
        var histAppt = await CreateInternalBookingAsync(ownerClient, biz.Id, ColomboToUtc(targetDate, 11, 0), svc.Id, histStaff.Id, "Guest B");

        Assert.Equal(HttpStatusCode.OK, (await ownerClient.PostAsync(
            $"/api/v1/businesses/{biz.Id}/appointments/{histAppt.AppointmentId}/complete", null)).StatusCode);

        // Seed a BusinessInvitation referencing invitedStaff (Restrict FK fk_business_invitations_staff_member)
        await _fixture.ExecuteDbContextAsync(async db =>
        {
            db.BusinessInvitations.Add(new BusinessInvitation
            {
                Id = Guid.NewGuid(),
                BusinessId = biz.Id,
                StaffMemberId = invitedStaff.Id,
                InvitedByUserId = ownerUserId,
                Email = "invitee@olgax.test",
                NormalizedEmail = "invitee@olgax.test",
                Role = BusinessRole.Staff,
                Status = BusinessInvitationStatus.Pending,
                TokenHash = Convert.ToHexString(Guid.NewGuid().ToByteArray()).ToLowerInvariant(),
                CreatedAt = DateTimeOffset.UtcNow,
                ExpiresAt = DateTimeOffset.UtcNow.AddDays(7)
            });
            await db.SaveChangesAsync();
        });

        // 1. Pending appointment -> 409 STAFF_HAS_ACTIVE_APPOINTMENTS
        var activeDelResp = await ownerClient.DeleteAsync($"/api/v1/businesses/{biz.Id}/staff/{activeStaff.Id}");
        Assert.Equal(HttpStatusCode.Conflict, activeDelResp.StatusCode);
        using (var doc = await JsonDocument.ParseAsync(await activeDelResp.Content.ReadAsStreamAsync()))
        {
            Assert.Equal("STAFF_HAS_ACTIVE_APPOINTMENTS", doc.RootElement.GetProperty("code").GetString());
        }

        // 2. Confirmed appointment -> 409
        Assert.Equal(HttpStatusCode.OK, (await ownerClient.PostAsync(
            $"/api/v1/businesses/{biz.Id}/appointments/{activeAppt.AppointmentId}/confirm", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await ownerClient.DeleteAsync($"/api/v1/businesses/{biz.Id}/staff/{activeStaff.Id}")).StatusCode);

        // 3. Historical Completed appointment -> 204 soft-deactivated
        Assert.Equal(HttpStatusCode.NoContent, (await ownerClient.DeleteAsync($"/api/v1/businesses/{biz.Id}/staff/{histStaff.Id}")).StatusCode);

        // 4. Referenced by BusinessInvitation -> 204 soft-deactivated (no 500 FK violation)
        Assert.Equal(HttpStatusCode.NoContent, (await ownerClient.DeleteAsync($"/api/v1/businesses/{biz.Id}/staff/{invitedStaff.Id}")).StatusCode);

        // 5. Unreferenced staff -> 204 hard-deleted
        Assert.Equal(HttpStatusCode.NoContent, (await ownerClient.DeleteAsync($"/api/v1/businesses/{biz.Id}/staff/{unrefStaff.Id}")).StatusCode);

        using var scope = _fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OlgaxBookDbContext>();

        Assert.True((await db.StaffMembers.AsNoTracking().SingleAsync(s => s.Id == activeStaff.Id)).IsActive);
        Assert.False((await db.StaffMembers.AsNoTracking().SingleAsync(s => s.Id == histStaff.Id)).IsActive);
        Assert.False((await db.StaffMembers.AsNoTracking().SingleAsync(s => s.Id == invitedStaff.Id)).IsActive);
        Assert.Null(await db.StaffMembers.AsNoTracking().SingleOrDefaultAsync(s => s.Id == unrefStaff.Id));
    }

    [Fact]
    public async Task DeleteStaffException_BlocksExtraAvailabilityWithActiveBooking409_AllowsBlockedExceptionDelete204()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("del-exc@olgax.test");
        var biz = await CreateBusinessAsync(ownerClient, "Delete Exc Salon", "del-exc-salon");
        var targetDate = GetFutureColomboDate(4);
        var dayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, biz.Id, dayKey, "09:00", "20:00");

        var svc = await CreateServiceAsync(ownerClient, biz.Id, "Evening Trim", 30, 1500m);
        var staff = await CreateStaffAsync(ownerClient, biz.Id, "Evening Staff");
        await AssignStaffServicesAsync(ownerClient, biz.Id, staff.Id, [svc.Id]);
        // Regular shift only covers 09:00 - 15:00
        await SetStaffWeekdayScheduleAsync(ownerClient, biz.Id, staff.Id, dayKey, "09:00", "15:00");

        // ExtraAvailability 16:00 - 19:00
        var extraResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{biz.Id}/staff/{staff.Id}/exceptions",
            new CreateStaffExceptionRequest(
                ColomboToUtc(targetDate, 16, 0),
                ColomboToUtc(targetDate, 19, 0),
                StaffAvailabilityExceptionType.ExtraAvailability,
                "Extended shift"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, extraResp.StatusCode);
        var extra = (await extraResp.Content.ReadFromJsonAsync<StaffExceptionResponse>(ApiJsonOptions))!;

        // Blocked 10:00 - 11:00
        var blockedResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{biz.Id}/staff/{staff.Id}/exceptions",
            new CreateStaffExceptionRequest(
                ColomboToUtc(targetDate, 10, 0),
                ColomboToUtc(targetDate, 11, 0),
                StaffAvailabilityExceptionType.Blocked,
                "Meeting"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, blockedResp.StatusCode);
        var blocked = (await blockedResp.Content.ReadFromJsonAsync<StaffExceptionResponse>(ApiJsonOptions))!;

        // Book active appointment inside ExtraAvailability window (17:00 - 17:30)
        _ = await CreateInternalBookingAsync(ownerClient, biz.Id, ColomboToUtc(targetDate, 17, 0), svc.Id, staff.Id, "Evening Guest");

        // Deleting ExtraAvailability while active appointment overlaps -> 409 STAFF_EXCEPTION_HAS_ACTIVE_APPOINTMENTS
        var delExtraResp = await ownerClient.DeleteAsync($"/api/v1/businesses/{biz.Id}/staff/{staff.Id}/exceptions/{extra.Id}");
        Assert.Equal(HttpStatusCode.Conflict, delExtraResp.StatusCode);
        using (var doc = await JsonDocument.ParseAsync(await delExtraResp.Content.ReadAsStreamAsync()))
        {
            Assert.Equal("STAFF_EXCEPTION_HAS_ACTIVE_APPOINTMENTS", doc.RootElement.GetProperty("code").GetString());
        }

        // Deleting Blocked exception -> 204 Allowed
        var delBlockedResp = await ownerClient.DeleteAsync($"/api/v1/businesses/{biz.Id}/staff/{staff.Id}/exceptions/{blocked.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delBlockedResp.StatusCode);
    }

    [Fact]
    public async Task DeleteService_ConcurrentBookingDuringDeletion_NeverLeaks500OrOrphansForeignKey()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("del-race@olgax.test");
        var biz = await CreateBusinessAsync(ownerClient, "Race Del Salon", "del-race-salon");
        var targetDate = GetFutureColomboDate(3);
        var dayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, biz.Id, dayKey, "09:00", "17:00");

        var staff = await CreateStaffAsync(ownerClient, biz.Id, "Race Staff");
        var svc = await CreateServiceAsync(ownerClient, biz.Id, "Race Cut", 30, 1500m);
        await AssignStaffServicesAsync(ownerClient, biz.Id, staff.Id, [svc.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, biz.Id, staff.Id, dayKey, "09:00", "17:00");

        var ready1 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ready2 = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var deleteTask = Task.Run(async () =>
        {
            ready1.TrySetResult();
            await gate.Task;
            return await ownerClient.DeleteAsync($"/api/v1/businesses/{biz.Id}/services/{svc.Id}");
        });

        var bookTask = Task.Run(async () =>
        {
            ready2.TrySetResult();
            await gate.Task;
            return await ownerClient.PostAsJsonAsync(
                $"/api/v1/businesses/{biz.Id}/appointments",
                new CreateInternalAppointmentRequest(
                    StartsAtUtc: ColomboToUtc(targetDate, 10, 0),
                    Services: [new BookingServiceRequestItem(svc.Id, staff.Id)],
                    Customer: new BookingCustomerInput("Concurrent Guest", null)),
                ApiJsonOptions);
        });

        await Task.WhenAll(ready1.Task, ready2.Task);
        gate.TrySetResult();

        var responses = await Task.WhenAll(deleteTask, bookTask);
        var deleteStatus = responses[0].StatusCode;
        var bookStatus = responses[1].StatusCode;

        Assert.NotEqual(HttpStatusCode.InternalServerError, deleteStatus);
        Assert.NotEqual(HttpStatusCode.InternalServerError, bookStatus);
        Assert.Contains(deleteStatus, new[] { HttpStatusCode.NoContent, HttpStatusCode.Conflict });

        using var scope = _fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OlgaxBookDbContext>();
        // Service is either soft-deactivated or active, never orphaned when an appointment exists.
        var svcRow = await db.Services.AsNoTracking().SingleOrDefaultAsync(s => s.Id == svc.Id);
        Assert.NotNull(svcRow);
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
