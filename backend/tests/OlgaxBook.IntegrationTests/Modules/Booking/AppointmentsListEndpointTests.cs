using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.DependencyInjection;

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
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.Booking;

/// <summary>
/// Real PostgreSQL 17 integration tests for <c>GET /api/v1/businesses/{businessId}/appointments</c>
/// (<c>OLGAXBOOK-38</c> / <c>M2-F05</c>).
/// </summary>
[Collection(PostgresTestCollection.Name)]
public sealed class AppointmentsListEndpointTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();
    private static readonly TimeSpan ColomboOffset = TimeSpan.FromHours(5.5);

    private readonly PostgresTestFixture _fixture;

    public AppointmentsListEndpointTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task ListAppointments_PaginationSortingTieBreakerAndSnapshotPreservation_WorksEndToEnd()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("appt-list-owner@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "List Salon", "list-salon");

        var date1 = GetFutureColomboDate(daysAhead: 3);
        var date2 = GetFutureColomboDate(daysAhead: 4);
        var day1Key = date1.DayOfWeek.ToString().ToLowerInvariant();
        var day2Key = date2.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursForDaysAsync(ownerClient, business.Id, [(day1Key, "09:00", "17:00"), (day2Key, "09:00", "17:00")]);

        var svc1 = await CreateServiceAsync(ownerClient, business.Id, "Herbal Cleanse", 30, 1500m);
        var svc2 = await CreateServiceAsync(ownerClient, business.Id, "Deep Tissue Ritual", 45, 3500m);

        var staffA = await CreateStaffAsync(ownerClient, business.Id, "Kasun Perera");
        var staffB = await CreateStaffAsync(ownerClient, business.Id, "Nadia Silva");

        await AssignStaffServicesAsync(ownerClient, business.Id, staffA.Id, [svc1.Id, svc2.Id]);
        await AssignStaffServicesAsync(ownerClient, business.Id, staffB.Id, [svc1.Id]);
        await SetStaffScheduleForDaysAsync(ownerClient, business.Id, staffA.Id, [(day1Key, "09:00", "17:00"), (day2Key, "09:00", "17:00")]);
        await SetStaffScheduleForDaysAsync(ownerClient, business.Id, staffB.Id, [(day1Key, "09:00", "17:00"), (day2Key, "09:00", "17:00")]);

        // Appt 1 & Appt 2 share the exact same StartsAtUtc on different staff to verify deterministic Id ASC tie-breaker.
        var appt1 = await CreatePublicBookingAsync(
            business.Id,
            ColomboToUtc(date1, 10, 0),
            [new BookingServiceRequestItem(svc1.Id, staffA.Id), new BookingServiceRequestItem(svc2.Id, staffA.Id)],
            "Alice Customer",
            "alice@olgax.test",
            "+94770000011",
            "First booking");

        var appt2 = await CreatePublicBookingAsync(
            business.Id,
            ColomboToUtc(date1, 10, 0),
            [new BookingServiceRequestItem(svc1.Id, staffB.Id)],
            "Bob Customer",
            "bob@olgax.test");

        var appt3 = await CreatePublicBookingAsync(
            business.Id,
            ColomboToUtc(date2, 14, 0),
            [new BookingServiceRequestItem(svc1.Id, staffA.Id)],
            "Cara Customer",
            "cara@olgax.test");

        // Edit catalog name & price AFTER booking -> list endpoint must preserve booking-time snapshots (Q6).
        var updateSvc1 = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/services/{svc1.Id}",
            new UpdateServiceRequest("Renamed Catalog Service", null, 90, 9999m),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, updateSvc1.StatusCode);

        // Page 1 (pageSize=2, default startsAtUtc asc + Id asc)
        var page1Resp = await ownerClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/appointments?page=1&pageSize=2");
        Assert.Equal(HttpStatusCode.OK, page1Resp.StatusCode);

        var page1 = await page1Resp.Content.ReadFromJsonAsync<PagedResponse<AppointmentListItemResponse>>(ApiJsonOptions);
        Assert.NotNull(page1);
        Assert.Equal(1, page1.Page);
        Assert.Equal(2, page1.PageSize);
        Assert.Equal(3, page1.TotalCount);
        Assert.Equal(2, page1.TotalPages);
        Assert.Equal(2, page1.Items.Count);

        var expectedSameStartOrder = new[] { appt1.AppointmentId, appt2.AppointmentId }
            .OrderBy(id => id)
            .ToArray();
        Assert.Equal(expectedSameStartOrder, page1.Items.Select(i => i.Id).ToArray());

        var multiServiceItem = page1.Items.Single(i => i.Id == appt1.AppointmentId);
        Assert.Equal("Asia/Colombo", multiServiceItem.BusinessTimeZoneId);
        Assert.Equal(AppointmentStatus.Pending, multiServiceItem.Status);
        Assert.Equal(BookingSource.PublicBooking, multiServiceItem.BookingSource);
        Assert.Equal(5000m, multiServiceItem.TotalAmount.Amount);
        Assert.Equal("LKR", multiServiceItem.TotalAmount.Currency);
        Assert.Equal("Alice Customer", multiServiceItem.Customer.FullName);
        Assert.Equal("First booking", multiServiceItem.CustomerNotes);
        Assert.Equal(2, multiServiceItem.Services.Count);
        Assert.Equal((1, "Herbal Cleanse", 30, 1500m, "Kasun Perera"),
            (multiServiceItem.Services[0].SequenceOrder, multiServiceItem.Services[0].ServiceName, multiServiceItem.Services[0].DurationMinutes, multiServiceItem.Services[0].UnitPrice.Amount, multiServiceItem.Services[0].StaffName));
        Assert.Equal((2, "Deep Tissue Ritual", 45, 3500m, "Kasun Perera"),
            (multiServiceItem.Services[1].SequenceOrder, multiServiceItem.Services[1].ServiceName, multiServiceItem.Services[1].DurationMinutes, multiServiceItem.Services[1].UnitPrice.Amount, multiServiceItem.Services[1].StaffName));

        // Page 2 -> remaining appointment only (no duplicates across pages)
        var page2Resp = await ownerClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/appointments?page=2&pageSize=2");
        Assert.Equal(HttpStatusCode.OK, page2Resp.StatusCode);

        var page2 = await page2Resp.Content.ReadFromJsonAsync<PagedResponse<AppointmentListItemResponse>>(ApiJsonOptions);
        Assert.NotNull(page2);
        var page2Item = Assert.Single(page2.Items);
        Assert.Equal(appt3.AppointmentId, page2Item.Id);
        Assert.Equal("Herbal Cleanse", page2Item.Services[0].ServiceName);
        Assert.Equal(1500m, page2Item.Services[0].UnitPrice.Amount);

        // Descending startsAtUtc sort puts appt3 first while tie-breaker stays deterministic.
        var descResp = await ownerClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/appointments?sortBy=startsAtUtc&sortDirection=desc");
        Assert.Equal(HttpStatusCode.OK, descResp.StatusCode);
        var descPage = await descResp.Content.ReadFromJsonAsync<PagedResponse<AppointmentListItemResponse>>(ApiJsonOptions);
        Assert.NotNull(descPage);
        Assert.Equal(appt3.AppointmentId, descPage.Items[0].Id);
        Assert.Equal(expectedSameStartOrder, descPage.Items.Skip(1).Select(i => i.Id).ToArray());

        // Sort by createdAtUtc ascending is also whitelisted
        var createdSortResp = await ownerClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/appointments?sortBy=createdAtUtc&sortDirection=asc");
        Assert.Equal(HttpStatusCode.OK, createdSortResp.StatusCode);
        var createdPage = await createdSortResp.Content.ReadFromJsonAsync<PagedResponse<AppointmentListItemResponse>>(ApiJsonOptions);
        Assert.NotNull(createdPage);
        Assert.Equal(3, createdPage.Items.Count);
    }

    [Fact]
    public async Task ListAppointments_FiltersByStatusDateRangeStaffCustomerAndSearch_ReturnExactMatches()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("appt-filter-owner@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Filter Studio", "filter-studio");

        var date1 = GetFutureColomboDate(daysAhead: 3);
        var date2 = GetFutureColomboDate(daysAhead: 5);
        var day1Key = date1.DayOfWeek.ToString().ToLowerInvariant();
        var day2Key = date2.DayOfWeek.ToString().ToLowerInvariant();
        // Configure hours from 00:00 so we can book at 00:30 Asia/Colombo (= previous UTC day 19:00Z!) to prove D3 timezone bounds.
        await ConfigureHoursForDaysAsync(ownerClient, business.Id, [(day1Key, "00:00", "17:00"), (day2Key, "00:00", "17:00")]);

        var svcCut = await CreateServiceAsync(ownerClient, business.Id, "Ayurvedic Glow", 30, 1200m);
        var svcSpa = await CreateServiceAsync(ownerClient, business.Id, "Scalp Therapy", 30, 2200m);

        var staffA = await CreateStaffAsync(ownerClient, business.Id, "Staff Alpha");
        var staffB = await CreateStaffAsync(ownerClient, business.Id, "Staff Beta");

        await AssignStaffServicesAsync(ownerClient, business.Id, staffA.Id, [svcCut.Id, svcSpa.Id]);
        await AssignStaffServicesAsync(ownerClient, business.Id, staffB.Id, [svcCut.Id, svcSpa.Id]);
        await SetStaffScheduleForDaysAsync(ownerClient, business.Id, staffA.Id, [(day1Key, "00:00", "17:00"), (day2Key, "00:00", "17:00")]);
        await SetStaffScheduleForDaysAsync(ownerClient, business.Id, staffB.Id, [(day1Key, "00:00", "17:00"), (day2Key, "00:00", "17:00")]);

        // 00:30 Colombo on date1 == 19:00Z on (date1 - 1 day) UTC
        var midnightBoundaryAppt = await CreatePublicBookingAsync(
            business.Id,
            ColomboToUtc(date1, 0, 30),
            [new BookingServiceRequestItem(svcCut.Id, staffA.Id)],
            "Dilshan Fernando",
            "dilshan@olgax.test",
            "+94775551234");

        var confirmedAppt = await CreatePublicBookingAsync(
            business.Id,
            ColomboToUtc(date2, 11, 0),
            [new BookingServiceRequestItem(svcSpa.Id, staffB.Id)],
            "Meera Jayawardena",
            "meera.vip@olgax.test",
            "+94778889999");

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var entity = await db.Appointments.FindAsync(confirmedAppt.AppointmentId);
            Assert.NotNull(entity);
            entity.Status = AppointmentStatus.Confirmed;
            await db.SaveChangesAsync();
        });

        // 1. Status filter
        var statusPage = await GetListAsync(ownerClient, $"/api/v1/businesses/{business.Id}/appointments?status=confirmed");
        Assert.Single(statusPage.Items);
        Assert.Equal(confirmedAppt.AppointmentId, statusPage.Items[0].Id);

        // 2. Date range filter strictly in Asia/Colombo (includes 00:30 Colombo / 19:00Z previous UTC day!)
        var date1Iso = date1.ToString("yyyy-MM-dd");
        var datePage = await GetListAsync(ownerClient, $"/api/v1/businesses/{business.Id}/appointments?startDate={date1Iso}&endDate={date1Iso}");
        var dateItem = Assert.Single(datePage.Items);
        Assert.Equal(midnightBoundaryAppt.AppointmentId, dateItem.Id);

        // 3. Staff filter
        var staffPage = await GetListAsync(ownerClient, $"/api/v1/businesses/{business.Id}/appointments?staffMemberId={staffB.Id}");
        Assert.Single(staffPage.Items);
        Assert.Equal(confirmedAppt.AppointmentId, staffPage.Items[0].Id);

        // 4. Customer filter
        var targetCustomerId = dateItem.Customer.Id;
        var customerPage = await GetListAsync(ownerClient, $"/api/v1/businesses/{business.Id}/appointments?customerId={targetCustomerId}");
        Assert.Single(customerPage.Items);
        Assert.Equal(midnightBoundaryAppt.AppointmentId, customerPage.Items[0].Id);

        // 5. Search by customer name, email, phone, and service snapshot name (case-insensitive)
        var searchByName = await GetListAsync(ownerClient, $"/api/v1/businesses/{business.Id}/appointments?search=meera");
        Assert.Single(searchByName.Items);
        Assert.Equal(confirmedAppt.AppointmentId, searchByName.Items[0].Id);

        var searchByPhone = await GetListAsync(ownerClient, $"/api/v1/businesses/{business.Id}/appointments?search=5551234");
        Assert.Single(searchByPhone.Items);
        Assert.Equal(midnightBoundaryAppt.AppointmentId, searchByPhone.Items[0].Id);

        var searchByService = await GetListAsync(ownerClient, $"/api/v1/businesses/{business.Id}/appointments?search=scalp");
        Assert.Single(searchByService.Items);
        Assert.Equal(confirmedAppt.AppointmentId, searchByService.Items[0].Id);
    }

    [Theory]
    [InlineData("startDate=2026-12-20&endDate=2026-12-18")]
    [InlineData("sortBy=totalAmount")]
    [InlineData("sortDirection=sideways")]
    [InlineData("status=in_progress")]
    [InlineData("pageSize=101")]
    [InlineData("page=0")]
    public async Task ListAppointments_InvalidQueryParameters_Return400ValidationProblemDetails(string queryString)
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync($"appt-400-{Guid.NewGuid():N}@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Validation Studio", $"val-{Guid.NewGuid():N}"[..20]);

        var response = await ownerClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/appointments?{queryString}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.True(doc.RootElement.TryGetProperty("traceId", out _));
        Assert.True(doc.RootElement.TryGetProperty("errors", out _));
    }

    [Fact]
    public async Task ListAppointments_EnforcesRbacStaffOwnScopingAndCrossBusinessIsolation()
    {
        var (ownerAClient, _) = await CreateAuthenticatedUserClientAsync("appt-rbac-ownerA@olgax.test");
        var (ownerBClient, _) = await CreateAuthenticatedUserClientAsync("appt-rbac-ownerB@olgax.test");
        var (staffClient, staffUserId) = await CreateAuthenticatedUserClientAsync("appt-rbac-staff@olgax.test");
        var (outsiderClient, _) = await CreateAuthenticatedUserClientAsync("appt-rbac-outsider@olgax.test");

        var businessA = await CreateBusinessAsync(ownerAClient, "Business A", "biz-a-appts");
        var businessB = await CreateBusinessAsync(ownerBClient, "Business B", "biz-b-appts");

        var targetDate = GetFutureColomboDate(daysAhead: 3);
        var weekdayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursForDaysAsync(ownerAClient, businessA.Id, [(weekdayKey, "09:00", "17:00")]);
        await ConfigureHoursForDaysAsync(ownerBClient, businessB.Id, [(weekdayKey, "09:00", "17:00")]);

        var svcA = await CreateServiceAsync(ownerAClient, businessA.Id, "Service A", 30, 1000m);
        var svcB = await CreateServiceAsync(ownerBClient, businessB.Id, "Service B", 30, 2000m);

        var staffA1 = await CreateStaffAsync(ownerAClient, businessA.Id, "Linked Specialist");
        var staffA2 = await CreateStaffAsync(ownerAClient, businessA.Id, "Colleague Specialist");
        var staffB1 = await CreateStaffAsync(ownerBClient, businessB.Id, "Other Biz Specialist");

        await AssignStaffServicesAsync(ownerAClient, businessA.Id, staffA1.Id, [svcA.Id]);
        await AssignStaffServicesAsync(ownerAClient, businessA.Id, staffA2.Id, [svcA.Id]);
        await AssignStaffServicesAsync(ownerBClient, businessB.Id, staffB1.Id, [svcB.Id]);

        await SetStaffScheduleForDaysAsync(ownerAClient, businessA.Id, staffA1.Id, [(weekdayKey, "09:00", "17:00")]);
        await SetStaffScheduleForDaysAsync(ownerAClient, businessA.Id, staffA2.Id, [(weekdayKey, "09:00", "17:00")]);
        await SetStaffScheduleForDaysAsync(ownerBClient, businessB.Id, staffB1.Id, [(weekdayKey, "09:00", "17:00")]);

        // Give staffUser active Staff membership + link to staffA1 in businessA
        await _fixture.ExecuteDbContextAsync(async db =>
        {
            db.BusinessMemberships.Add(new BusinessMembership
            {
                Id = Guid.NewGuid(),
                BusinessId = businessA.Id,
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
            await linking.LinkUserAsync(businessA.Id, staffA1.Id, staffUserId);
        }

        var apptOwnStaff = await CreatePublicBookingAsync(
            businessA.Id,
            ColomboToUtc(targetDate, 10, 0),
            [new BookingServiceRequestItem(svcA.Id, staffA1.Id)],
            "Guest Own",
            "guest-own@olgax.test");

        var apptOtherStaff = await CreatePublicBookingAsync(
            businessA.Id,
            ColomboToUtc(targetDate, 11, 0),
            [new BookingServiceRequestItem(svcA.Id, staffA2.Id)],
            "Guest Colleague",
            "guest-colleague@olgax.test");

        var apptOtherBiz = await CreatePublicBookingAsync(
            businessB.Id,
            ColomboToUtc(targetDate, 10, 0),
            [new BookingServiceRequestItem(svcB.Id, staffB1.Id)],
            "Guest Biz B",
            "guest-bizb@olgax.test");

        // Unauthenticated -> 401
        using var anonClient = _fixture.Factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonClient.GetAsync($"/api/v1/businesses/{businessA.Id}/appointments")).StatusCode);

        // Outsider & Business B owner -> 403 on Business A
        Assert.Equal(HttpStatusCode.Forbidden,
            (await outsiderClient.GetAsync($"/api/v1/businesses/{businessA.Id}/appointments")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await ownerBClient.GetAsync($"/api/v1/businesses/{businessA.Id}/appointments")).StatusCode);

        // Linked Staff -> sees ONLY own assigned appointment in Business A
        var staffOwnPage = await GetListAsync(staffClient, $"/api/v1/businesses/{businessA.Id}/appointments");
        var onlyItem = Assert.Single(staffOwnPage.Items);
        Assert.Equal(apptOwnStaff.AppointmentId, onlyItem.Id);
        Assert.NotEqual(apptOtherStaff.AppointmentId, onlyItem.Id);

        // Linked Staff filtering explicitly by colleague's staffMemberId -> Option A: 200 OK empty page (zero leakage)
        var staffProbeOther = await GetListAsync(
            staffClient,
            $"/api/v1/businesses/{businessA.Id}/appointments?staffMemberId={staffA2.Id}");
        Assert.Empty(staffProbeOther.Items);
        Assert.Equal(0, staffProbeOther.TotalCount);

        // Owner A -> sees both Business A appointments, never Business B's appointment
        var ownerAPage = await GetListAsync(ownerAClient, $"/api/v1/businesses/{businessA.Id}/appointments");
        Assert.Equal(2, ownerAPage.TotalCount);
        Assert.DoesNotContain(ownerAPage.Items, i => i.Id == apptOtherBiz.AppointmentId);
    }

    private static async Task<PagedResponse<AppointmentListItemResponse>> GetListAsync(
        HttpClient client,
        string path)
    {
        var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadFromJsonAsync<PagedResponse<AppointmentListItemResponse>>(ApiJsonOptions);
        Assert.NotNull(page);
        return page;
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

    private static async Task ConfigureHoursForDaysAsync(
        HttpClient client,
        Guid businessId,
        IReadOnlyList<(string DayKey, string StartTime, string EndTime)> days)
    {
        var entries = days
            .GroupBy(d => d.DayKey, StringComparer.OrdinalIgnoreCase)
            .Select(g => new UpdateDayOperatingHoursRequest(
                g.Key,
                g.Select(x => new UpdateOperatingHourPeriodRequest(x.StartTime, x.EndTime)).ToArray()))
            .ToArray();

        var response = await client.PutAsJsonAsync(
            $"/api/v1/businesses/{businessId}/business-hours",
            new UpdateBusinessOperatingHoursRequest(entries),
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

    private static async Task SetStaffScheduleForDaysAsync(
        HttpClient client,
        Guid businessId,
        Guid staffMemberId,
        IReadOnlyList<(string DayKey, string StartTime, string EndTime)> days)
    {
        var entries = days
            .GroupBy(d => d.DayKey, StringComparer.OrdinalIgnoreCase)
            .Select(g => new UpdateStaffDayScheduleRequest(
                g.Key,
                g.Select(x => new UpdateStaffShiftRequest(x.StartTime, x.EndTime)).ToArray()))
            .ToArray();

        var response = await client.PutAsJsonAsync(
            $"/api/v1/businesses/{businessId}/staff/{staffMemberId}/schedules",
            new UpdateStaffScheduleRequest(entries),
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
