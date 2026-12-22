using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.DependencyInjection;

using OlgaxBook.API.Controllers.Booking;
using OlgaxBook.Application.BusinessManagement.OperatingHours.Contracts;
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
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.Booking;

/// <summary>
/// Real PostgreSQL 17 integration tests for <c>GET /api/v1/businesses/{businessId}/appointments/{appointmentId}</c>
/// (<c>OLGAXBOOK-40</c> / <c>M2-F06</c>), verifying immutable snapshots, live M4 <c>IPaymentSummaryService</c>
/// composition, <c>D2</c> role scoping, and <c>D8</c> cross-business <c>404</c>.
/// </summary>
[Collection(PostgresTestCollection.Name)]
public sealed class AppointmentDetailEndpointTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();
    private static readonly TimeSpan ColomboOffset = TimeSpan.FromHours(5.5);

    private readonly PostgresTestFixture _fixture;

    public AppointmentDetailEndpointTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task GetAppointmentDetail_PreservesSnapshotsAndIntegratesLiveM4PaymentSummary()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("appt-det-owner@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Detail Sanctuary", "detail-sanctuary");

        var targetDate = GetFutureColomboDate(daysAhead: 3);
        var weekdayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, weekdayKey, "09:00", "17:00");

        var svc1 = await CreateServiceAsync(ownerClient, business.Id, "Signature Cut", 30, 1500m);
        var svc2 = await CreateServiceAsync(ownerClient, business.Id, "Luxury Color", 45, 3500m);
        var staffA = await CreateStaffAsync(ownerClient, business.Id, "Kasun Perera");
        var staffB = await CreateStaffAsync(ownerClient, business.Id, "Nadia Silva");

        await AssignStaffServicesAsync(ownerClient, business.Id, staffA.Id, [svc1.Id]);
        await AssignStaffServicesAsync(ownerClient, business.Id, staffB.Id, [svc2.Id]);
        await SetStaffScheduleAsync(ownerClient, business.Id, staffA.Id, weekdayKey, "09:00", "17:00");
        await SetStaffScheduleAsync(ownerClient, business.Id, staffB.Id, weekdayKey, "09:00", "17:00");

        var booked = await CreatePublicBookingAsync(
            business.Id,
            ColomboToUtc(targetDate, 10, 0),
            [new BookingServiceRequestItem(svc1.Id, staffA.Id), new BookingServiceRequestItem(svc2.Id, staffB.Id)],
            "Sahan Guest",
            "sahan@olgax.test",
            "+94771234567",
            "Allergic to harsh bleach");

        // Edit catalog service AFTER booking -> detail must still return original snapshots (Q6)
        var editSvc1 = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/services/{svc1.Id}",
            new UpdateServiceRequest("Renamed Cut", null, 60, 9999m),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, editSvc1.StatusCode);

        // Initial check: unpaid payment summary, pending appointment lifecycle status
        var initialResp = await ownerClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{booked.AppointmentId}");
        Assert.Equal(HttpStatusCode.OK, initialResp.StatusCode);

        var initialDetail = await initialResp.Content.ReadFromJsonAsync<AppointmentDetailResponse>(ApiJsonOptions);
        Assert.NotNull(initialDetail);
        Assert.Equal(booked.AppointmentId, initialDetail.Id);
        Assert.Equal(business.Id, initialDetail.BusinessId);
        Assert.Equal("Asia/Colombo", initialDetail.BusinessTimeZoneId);
        Assert.Equal(AppointmentStatus.Pending, initialDetail.Status);
        Assert.Equal(BookingSource.PublicBooking, initialDetail.BookingSource);
        Assert.Equal(5000m, initialDetail.TotalAmount.Amount);
        Assert.Equal("LKR", initialDetail.TotalAmount.Currency);
        Assert.Equal("Allergic to harsh bleach", initialDetail.CustomerNotes);
        Assert.Equal("Sahan Guest", initialDetail.Customer.FullName);
        Assert.Equal("sahan@olgax.test", initialDetail.Customer.Email);
        Assert.Equal("+94771234567", initialDetail.Customer.Phone);
        Assert.Equal(2, initialDetail.Services.Count);
        Assert.Equal((1, "Signature Cut", 30, 1500m, "Kasun Perera"),
            (initialDetail.Services[0].SequenceOrder, initialDetail.Services[0].ServiceName, initialDetail.Services[0].DurationMinutes, initialDetail.Services[0].UnitPrice.Amount, initialDetail.Services[0].StaffName));
        Assert.Equal((2, "Luxury Color", 45, 3500m, "Nadia Silva"),
            (initialDetail.Services[1].SequenceOrder, initialDetail.Services[1].ServiceName, initialDetail.Services[1].DurationMinutes, initialDetail.Services[1].UnitPrice.Amount, initialDetail.Services[1].StaffName));

        Assert.Equal(AppointmentPaymentStatus.Unpaid, initialDetail.PaymentSummary.Status);
        Assert.Equal(0m, initialDetail.PaymentSummary.NetPaidAmount.Amount);
        Assert.NotNull(initialDetail.PaymentSummary.RemainingBalance);
        Assert.Equal(5000m, initialDetail.PaymentSummary.RemainingBalance.Amount);

        // Record a cash deposit via M4 POST /payments -> Appointment.Status stays Pending while PaymentSummary becomes PartiallyPaid!
        var payResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/payments",
            new RecordPaymentRequest(
                AppointmentId: booked.AppointmentId,
                Amount: 2000m,
                PaymentType: PaymentType.Deposit,
                PaymentMethod: PaymentMethod.Cash,
                PaymentStatus: PaymentTransactionStatus.Succeeded,
                Currency: "LKR",
                Notes: "Front desk cash deposit",
                ProviderReference: "RCPT-001"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, payResp.StatusCode);

        var afterPayResp = await ownerClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{booked.AppointmentId}");
        Assert.Equal(HttpStatusCode.OK, afterPayResp.StatusCode);

        var afterPayDetail = await afterPayResp.Content.ReadFromJsonAsync<AppointmentDetailResponse>(ApiJsonOptions);
        Assert.NotNull(afterPayDetail);
        Assert.Equal(AppointmentStatus.Pending, afterPayDetail.Status);
        Assert.Equal(AppointmentPaymentStatus.PartiallyPaid, afterPayDetail.PaymentSummary.Status);
        Assert.Equal(2000m, afterPayDetail.PaymentSummary.DepositPaidAmount.Amount);
        Assert.Equal(2000m, afterPayDetail.PaymentSummary.NetPaidAmount.Amount);
        Assert.NotNull(afterPayDetail.PaymentSummary.RemainingBalance);
        Assert.Equal(3000m, afterPayDetail.PaymentSummary.RemainingBalance.Amount);
        var paymentEntry = Assert.Single(afterPayDetail.PaymentSummary.Payments);
        Assert.Equal("RCPT-001", paymentEntry.ProviderReference);
        Assert.Equal(2000m, paymentEntry.Amount.Amount);
    }

    [Fact]
    public async Task GetAppointmentDetail_UnknownOrCrossBusinessId_Returns404NotFound()
    {
        var (ownerAClient, _) = await CreateAuthenticatedUserClientAsync("appt-det-404a@olgax.test");
        var (ownerBClient, _) = await CreateAuthenticatedUserClientAsync("appt-det-404b@olgax.test");

        var businessA = await CreateBusinessAsync(ownerAClient, "Biz A Detail", "biz-a-detail");
        var businessB = await CreateBusinessAsync(ownerBClient, "Biz B Detail", "biz-b-detail");

        var targetDate = GetFutureColomboDate(daysAhead: 3);
        var weekdayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerBClient, businessB.Id, weekdayKey, "09:00", "17:00");
        var svcB = await CreateServiceAsync(ownerBClient, businessB.Id, "Biz B Service", 30, 1000m);
        var staffB = await CreateStaffAsync(ownerBClient, businessB.Id, "Biz B Staff");
        await AssignStaffServicesAsync(ownerBClient, businessB.Id, staffB.Id, [svcB.Id]);
        await SetStaffScheduleAsync(ownerBClient, businessB.Id, staffB.Id, weekdayKey, "09:00", "17:00");

        var bizBAppt = await CreatePublicBookingAsync(
            businessB.Id,
            ColomboToUtc(targetDate, 10, 0),
            [new BookingServiceRequestItem(svcB.Id, staffB.Id)],
            "Guest B",
            "guestb@olgax.test");

        // Unknown appointmentId under Business A -> 404 APPOINTMENT_NOT_FOUND
        var unknownResp = await ownerAClient.GetAsync(
            $"/api/v1/businesses/{businessA.Id}/appointments/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, unknownResp.StatusCode);
        using var unknownDoc = await JsonDocument.ParseAsync(await unknownResp.Content.ReadAsStreamAsync());
        Assert.Equal("APPOINTMENT_NOT_FOUND", unknownDoc.RootElement.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(unknownDoc.RootElement.GetProperty("traceId").GetString()));

        // Business B's appointmentId requested under Business A -> 404 (D8)
        var crossBizResp = await ownerAClient.GetAsync(
            $"/api/v1/businesses/{businessA.Id}/appointments/{bizBAppt.AppointmentId}");
        Assert.Equal(HttpStatusCode.NotFound, crossBizResp.StatusCode);
    }

    [Fact]
    public async Task GetAppointmentDetail_EnforcesRbacAndStaffAssignedOnlyScoping()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("appt-det-rbac-owner@olgax.test");
        var (staffClient, staffUserId) = await CreateAuthenticatedUserClientAsync("appt-det-rbac-staff@olgax.test");
        var (outsiderClient, _) = await CreateAuthenticatedUserClientAsync("appt-det-rbac-outsider@olgax.test");

        var business = await CreateBusinessAsync(ownerClient, "RBAC Detail Studio", "rbac-detail-studio");
        var targetDate = GetFutureColomboDate(daysAhead: 3);
        var weekdayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, business.Id, weekdayKey, "09:00", "17:00");

        var svc = await CreateServiceAsync(ownerClient, business.Id, "Haircut", 30, 1500m);
        var assignedStaff = await CreateStaffAsync(ownerClient, business.Id, "Assigned Staff");
        var otherStaff = await CreateStaffAsync(ownerClient, business.Id, "Other Staff");
        await AssignStaffServicesAsync(ownerClient, business.Id, assignedStaff.Id, [svc.Id]);
        await AssignStaffServicesAsync(ownerClient, business.Id, otherStaff.Id, [svc.Id]);
        await SetStaffScheduleAsync(ownerClient, business.Id, assignedStaff.Id, weekdayKey, "09:00", "17:00");
        await SetStaffScheduleAsync(ownerClient, business.Id, otherStaff.Id, weekdayKey, "09:00", "17:00");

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
            await linking.LinkUserAsync(business.Id, assignedStaff.Id, staffUserId);
        }

        var assignedAppt = await CreatePublicBookingAsync(
            business.Id,
            ColomboToUtc(targetDate, 10, 0),
            [new BookingServiceRequestItem(svc.Id, assignedStaff.Id)],
            "Assigned Guest",
            "assigned@olgax.test");

        var otherAppt = await CreatePublicBookingAsync(
            business.Id,
            ColomboToUtc(targetDate, 11, 0),
            [new BookingServiceRequestItem(svc.Id, otherStaff.Id)],
            "Other Guest",
            "other@olgax.test");

        using var anonClient = _fixture.Factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonClient.GetAsync($"/api/v1/businesses/{business.Id}/appointments/{assignedAppt.AppointmentId}")).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden,
            (await outsiderClient.GetAsync($"/api/v1/businesses/{business.Id}/appointments/{assignedAppt.AppointmentId}")).StatusCode);

        // Staff assigned -> 200 OK (including M4 PaymentSummary)
        var ownResp = await staffClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{assignedAppt.AppointmentId}");
        Assert.Equal(HttpStatusCode.OK, ownResp.StatusCode);
        var ownDetail = await ownResp.Content.ReadFromJsonAsync<AppointmentDetailResponse>(ApiJsonOptions);
        Assert.NotNull(ownDetail);
        Assert.Equal(assignedAppt.AppointmentId, ownDetail.Id);
        Assert.Equal(AppointmentPaymentStatus.Unpaid, ownDetail.PaymentSummary.Status);

        // Staff unassigned (same business) -> 403 Forbidden (matches M4 PaymentSummaryService)
        var unassignedResp = await staffClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/appointments/{otherAppt.AppointmentId}");
        Assert.Equal(HttpStatusCode.Forbidden, unassignedResp.StatusCode);
    }

    private async Task<PublicAppointmentConfirmationResponse> CreatePublicBookingAsync(
        Guid businessId,
        DateTimeOffset startsAtUtc,
        IReadOnlyList<BookingServiceRequestItem> services,
        string customerName,
        string customerEmail,
        string? customerPhone = null,
        string? notes = null)
    {
        using var anonClient = _fixture.Factory.CreateClient();
        var response = await anonClient.PostAsJsonAsync(
            $"/api/v1/public/businesses/{businessId}/appointments",
            new CreatePublicAppointmentRequest(
                StartsAtUtc: startsAtUtc,
                Services: services,
                Customer: new BookingCustomerInput(customerName, customerEmail, customerPhone),
                CustomerNotes: notes),
            ApiJsonOptions);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var confirmation = await response.Content.ReadFromJsonAsync<PublicAppointmentConfirmationResponse>(ApiJsonOptions);
        Assert.NotNull(confirmation);
        return confirmation;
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

    private static async Task SetStaffScheduleAsync(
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
