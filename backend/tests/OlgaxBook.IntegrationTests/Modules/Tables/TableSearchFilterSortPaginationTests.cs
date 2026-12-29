using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.EntityFrameworkCore;

using OlgaxBook.API.Controllers.Booking;
using OlgaxBook.Application.BusinessManagement.AuditLogs.Contracts;
using OlgaxBook.Application.BusinessManagement.OperatingHours.Contracts;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Modules.Booking.Commands;
using OlgaxBook.Application.Modules.Booking.Queries;
using OlgaxBook.Application.Modules.Integrations.Payments;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Application.Modules.ResourceManagement.Customers;
using OlgaxBook.Application.Modules.ResourceManagement.Services;
using OlgaxBook.Application.Modules.ResourceManagement.Staff;
using OlgaxBook.Application.Modules.ResourceManagement.StaffSchedules;
using OlgaxBook.Application.Modules.ResourceManagement.StaffServices;
using OlgaxBook.Domain.Modules.BusinessManagement.Entities;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.Tables;

/// <summary>
/// PostgreSQL 17 integration tests verifying Task 4 table search, wildcard escaping,
/// filtering, dynamic whitelisted sorting, pagination bounds/counts, out-of-range pages,
/// and cross-business tenant isolation across paged endpoints.
/// </summary>
[Collection(PostgresTestCollection.Name)]
public sealed class TableSearchFilterSortPaginationTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();
    private static readonly TimeSpan ColomboOffset = TimeSpan.FromHours(5.5);

    private readonly PostgresTestFixture _fixture;

    public TableSearchFilterSortPaginationTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Payments_SupportsSearchWithWildcardEscaping_DateRange_Sorting_Pagination_AndTenantIsolation()
    {
        var (ownerAClient, _) = await CreateAuthenticatedUserClientAsync("tbl-pay-a@olgax.test");
        var (ownerBClient, _) = await CreateAuthenticatedUserClientAsync("tbl-pay-b@olgax.test");
        var bizA = await CreateBusinessAsync(ownerAClient, "Pay Salon A", "pay-salon-a");
        var bizB = await CreateBusinessAsync(ownerBClient, "Pay Salon B", "pay-salon-b");

        var targetDate = GetFutureColomboDate(4);
        var dayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerAClient, bizA.Id, dayKey, "09:00", "17:00");
        await ConfigureHoursAsync(ownerBClient, bizB.Id, dayKey, "09:00", "17:00");

        var svcA = await CreateServiceAsync(ownerAClient, bizA.Id, "Deluxe Cut", 30, 5000m);
        var staffA = await CreateStaffAsync(ownerAClient, bizA.Id, "Nimal");
        await AssignStaffServicesAsync(ownerAClient, bizA.Id, staffA.Id, [svcA.Id]);
        await SetStaffWeekdayScheduleAsync(ownerAClient, bizA.Id, staffA.Id, dayKey, "09:00", "17:00");

        var svcB = await CreateServiceAsync(ownerBClient, bizB.Id, "Other Cut", 30, 5000m);
        var staffB = await CreateStaffAsync(ownerBClient, bizB.Id, "Kamal");
        await AssignStaffServicesAsync(ownerBClient, bizB.Id, staffB.Id, [svcB.Id]);
        await SetStaffWeekdayScheduleAsync(ownerBClient, bizB.Id, staffB.Id, dayKey, "09:00", "17:00");

        var appt1 = await CreateInternalBookingAsync(
            ownerAClient, bizA.Id, ColomboToUtc(targetDate, 9, 0), svcA.Id, staffA.Id,
            "Amara Silva", "amara@example.test");
        var appt2 = await CreateInternalBookingAsync(
            ownerAClient, bizA.Id, ColomboToUtc(targetDate, 10, 0), svcA.Id, staffA.Id,
            "Bimal Perera", "bimal@example.test");
        var apptB = await CreateInternalBookingAsync(
            ownerBClient, bizB.Id, ColomboToUtc(targetDate, 9, 0), svcB.Id, staffB.Id,
            "Amara TenantB", "amarab@example.test");

        var pay1 = await RecordPaymentAsync(
            ownerAClient, bizA.Id, appt1.AppointmentId, 1500m,
            PaymentType.Deposit, PaymentMethod.Cash, PaymentTransactionStatus.Succeeded,
            "Paid 50% upfront", "REF_ALPHA_01");
        var pay2 = await RecordPaymentAsync(
            ownerAClient, bizA.Id, appt2.AppointmentId, 3000m,
            PaymentType.Balance, PaymentMethod.CardTerminal, PaymentTransactionStatus.Pending,
            "Waiting for bank approval", "REF-BETA-02");
        await RecordPaymentAsync(
            ownerBClient, bizB.Id, apptB.AppointmentId, 2000m,
            PaymentType.Deposit, PaymentMethod.Cash, PaymentTransactionStatus.Succeeded,
            "Paid 50% tenant B", "REF_ALPHA_B");

        // Backdate pay1 to 10 days ago to test date-range filtering
        var tenDaysAgo = DateTimeOffset.UtcNow.AddDays(-10);
        await _fixture.ExecuteDbContextAsync(async db =>
        {
            await db.Payments
                .Where(p => p.Id == pay1.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.CreatedAt, tenDaysAgo));
        });

        // 1. Search by notes (case-insensitive)
        var byNotes = await GetPagedAsync<PaymentResponse>(
            ownerAClient, $"/api/v1/businesses/{bizA.Id}/payments?search=bank%20approval");
        Assert.Equal(1, byNotes.TotalCount);
        Assert.Equal(pay2.Id, byNotes.Items[0].Id);

        // 2. Search by customer name (case-insensitive) + tenant isolation
        var byCustomer = await GetPagedAsync<PaymentResponse>(
            ownerAClient, $"/api/v1/businesses/{bizA.Id}/payments?search=amara");
        Assert.Equal(1, byCustomer.TotalCount);
        Assert.Equal(pay1.Id, byCustomer.Items[0].Id);

        // 3. Literal % wildcard escaping (must match only "50%", not every payment)
        var byPercent = await GetPagedAsync<PaymentResponse>(
            ownerAClient, $"/api/v1/businesses/{bizA.Id}/payments?search={Uri.EscapeDataString("50%")}");
        Assert.Equal(1, byPercent.TotalCount);
        Assert.Equal(pay1.Id, byPercent.Items[0].Id);

        // 4. Literal _ wildcard escaping (must match "REF_ALPHA_01", not "REF-BETA-02")
        var byUnderscore = await GetPagedAsync<PaymentResponse>(
            ownerAClient, $"/api/v1/businesses/{bizA.Id}/payments?search={Uri.EscapeDataString("REF_ALPHA_")}");
        Assert.Equal(1, byUnderscore.TotalCount);
        Assert.Equal(pay1.Id, byUnderscore.Items[0].Id);

        // 5. Date range filter (only recent payment created today)
        var colomboToday = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(ColomboOffset).DateTime);
        var recentOnly = await GetPagedAsync<PaymentResponse>(
            ownerAClient,
            $"/api/v1/businesses/{bizA.Id}/payments?startDate={colomboToday:yyyy-MM-dd}&endDate={colomboToday:yyyy-MM-dd}");
        Assert.Equal(1, recentOnly.TotalCount);
        Assert.Equal(pay2.Id, recentOnly.Items[0].Id);

        // 6. Invalid date range -> 400
        var badRangeResp = await ownerAClient.GetAsync(
            $"/api/v1/businesses/{bizA.Id}/payments?startDate=2026-12-20&endDate=2026-12-10");
        Assert.Equal(HttpStatusCode.BadRequest, badRangeResp.StatusCode);

        // 7. Sort asc/desc by amount + pagination
        var ascPage1 = await GetPagedAsync<PaymentResponse>(
            ownerAClient, $"/api/v1/businesses/{bizA.Id}/payments?sortBy=amount&sortDirection=asc&page=1&pageSize=1");
        Assert.Equal(2, ascPage1.TotalCount);
        Assert.Equal(2, ascPage1.TotalPages);
        Assert.Single(ascPage1.Items);
        Assert.Equal(pay1.Id, ascPage1.Items[0].Id);

        var ascPage2 = await GetPagedAsync<PaymentResponse>(
            ownerAClient, $"/api/v1/businesses/{bizA.Id}/payments?sortBy=amount&sortDirection=asc&page=2&pageSize=1");
        Assert.Equal(pay2.Id, ascPage2.Items[0].Id);

        // 8. Out-of-range page returns empty items with accurate totals
        var outOfRange = await GetPagedAsync<PaymentResponse>(
            ownerAClient, $"/api/v1/businesses/{bizA.Id}/payments?page=99&pageSize=10");
        Assert.Empty(outOfRange.Items);
        Assert.Equal(2, outOfRange.TotalCount);
        Assert.Equal(1, outOfRange.TotalPages);

        // 9. Combined status + method + search filter
        var combined = await GetPagedAsync<PaymentResponse>(
            ownerAClient,
            $"/api/v1/businesses/{bizA.Id}/payments?paymentStatus=pending&paymentMethod=cardTerminal&search=bimal");
        Assert.Equal(1, combined.TotalCount);
        Assert.Equal(pay2.Id, combined.Items[0].Id);

        // 10. Invalid pagination / sortBy -> 400
        Assert.Equal(HttpStatusCode.BadRequest,
            (await ownerAClient.GetAsync($"/api/v1/businesses/{bizA.Id}/payments?sortBy=invalidField")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await ownerAClient.GetAsync($"/api/v1/businesses/{bizA.Id}/payments?page=0")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await ownerAClient.GetAsync($"/api/v1/businesses/{bizA.Id}/payments?pageSize=101")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await ownerAClient.GetAsync($"/api/v1/businesses/{bizA.Id}/payments?search={new string('x', 201)}")).StatusCode);
    }

    [Fact]
    public async Task AuditLogs_SupportsDynamicSorting_ILikeActorWithEscaping_AndTenantIsolation()
    {
        var (ownerAClient, ownerAId) = await CreateAuthenticatedUserClientAsync("tbl-aud-a@olgax.test", "Alice_Owner");
        var (ownerBClient, ownerBId) = await CreateAuthenticatedUserClientAsync("tbl-aud-b@olgax.test", "Bob Owner");
        var bizA = await CreateBusinessAsync(ownerAClient, "Audit Salon A", "audit-salon-a");
        var bizB = await CreateBusinessAsync(ownerBClient, "Audit Salon B", "audit-salon-b");

        var baseTime = DateTimeOffset.UtcNow.AddHours(-3);
        await _fixture.ExecuteDbContextAsync(async db =>
        {
            db.BusinessAuditLogs.AddRange(
                new BusinessAuditLog
                {
                    Id = Guid.NewGuid(),
                    BusinessId = bizA.Id,
                    ActorUserId = ownerAId,
                    Action = "Updated",
                    EntityType = "Service",
                    OccurredAt = baseTime.AddMinutes(10),
                },
                new BusinessAuditLog
                {
                    Id = Guid.NewGuid(),
                    BusinessId = bizA.Id,
                    ActorUserId = null,
                    Action = "Created",
                    EntityType = "BusinessHoliday",
                    OccurredAt = baseTime.AddMinutes(20),
                },
                new BusinessAuditLog
                {
                    Id = Guid.NewGuid(),
                    BusinessId = bizA.Id,
                    ActorUserId = ownerAId,
                    Action = "Cancelled",
                    EntityType = "Appointment",
                    OccurredAt = baseTime.AddMinutes(30),
                },
                new BusinessAuditLog
                {
                    Id = Guid.NewGuid(),
                    BusinessId = bizB.Id,
                    ActorUserId = ownerBId,
                    Action = "Created",
                    EntityType = "Service",
                    OccurredAt = baseTime.AddMinutes(40),
                });
            await db.SaveChangesAsync();
        });

        // 1. Sort by entityType ASC
        var byEntityAsc = await GetPagedAsync<BusinessAuditLogItemDto>(
            ownerAClient, $"/api/v1/businesses/{bizA.Id}/audit-logs?sortBy=entityType&sortDirection=asc");
        Assert.True(byEntityAsc.TotalCount >= 3);
        var entityNames = byEntityAsc.Items.Select(x => x.EntityType).ToList();
        var sortedEntityNames = entityNames.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        Assert.Equal(sortedEntityNames, entityNames);

        // 2. Sort by action DESC
        var byActionDesc = await GetPagedAsync<BusinessAuditLogItemDto>(
            ownerAClient, $"/api/v1/businesses/{bizA.Id}/audit-logs?sortBy=action&sortDirection=desc");
        var actions = byActionDesc.Items.Select(x => x.Action).ToList();
        var sortedActions = actions.OrderByDescending(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        Assert.Equal(sortedActions, actions);

        // 3. Actor search with literal _ escaping matches "Alice_Owner"
        var byUnderscore = await GetPagedAsync<BusinessAuditLogItemDto>(
            ownerAClient, $"/api/v1/businesses/{bizA.Id}/audit-logs?actor={Uri.EscapeDataString("alice_")}");
        Assert.All(byUnderscore.Items, item => Assert.Equal("Alice_Owner", item.ActorDisplayName));
        Assert.Equal(2, byUnderscore.Items.Count);

        // 4. Actor search for "sys" matches System log entries
        var bySystem = await GetPagedAsync<BusinessAuditLogItemDto>(
            ownerAClient, $"/api/v1/businesses/{bizA.Id}/audit-logs?actor=sys");
        Assert.Single(bySystem.Items);
        Assert.Equal("System", bySystem.Items[0].ActorDisplayName);

        // 5. Invalid sortBy / actor > 200 -> 400
        Assert.Equal(HttpStatusCode.BadRequest,
            (await ownerAClient.GetAsync($"/api/v1/businesses/{bizA.Id}/audit-logs?sortBy=badColumn")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await ownerAClient.GetAsync($"/api/v1/businesses/{bizA.Id}/audit-logs?actor={new string('a', 201)}")).StatusCode);

        // 6. Cross-business isolation (Business B never sees Alice_Owner)
        var bizBLogs = await GetPagedAsync<BusinessAuditLogItemDto>(
            ownerBClient, $"/api/v1/businesses/{bizB.Id}/audit-logs?actor=alice");
        Assert.Equal(0, bizBLogs.TotalCount);
        Assert.Empty(bizBLogs.Items);
    }

    [Fact]
    public async Task Services_Staff_Customers_Appointments_EscapeWildcards_ValidateSearchLength_AndShortCircuitOutOfRangePages()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("tbl-res@olgax.test");
        var biz = await CreateBusinessAsync(ownerClient, "Wildcard Salon", "wildcard-salon");

        var targetDate = GetFutureColomboDate(5);
        var dayKey = targetDate.DayOfWeek.ToString().ToLowerInvariant();
        await ConfigureHoursAsync(ownerClient, biz.Id, dayKey, "09:00", "17:00");

        var svc1 = await CreateServiceAsync(ownerClient, biz.Id, "100% Organic Spa", 60, 4000m);
        await CreateServiceAsync(ownerClient, biz.Id, "Classic Trim", 30, 1500m);

        var staff1 = await CreateStaffAsync(ownerClient, biz.Id, "Staff_One");
        await CreateStaffAsync(ownerClient, biz.Id, "StaffTwo");

        await AssignStaffServicesAsync(ownerClient, biz.Id, staff1.Id, [svc1.Id]);
        await SetStaffWeekdayScheduleAsync(ownerClient, biz.Id, staff1.Id, dayKey, "09:00", "17:00");

        await CreateCustomerAsync(ownerClient, biz.Id, "Cust_VIP", "vip@example.test");
        await CreateCustomerAsync(ownerClient, biz.Id, "CustRegular", "reg@example.test");

        await CreateInternalBookingAsync(
            ownerClient, biz.Id, ColomboToUtc(targetDate, 10, 0), svc1.Id, staff1.Id, "Booked Guest");

        // Wildcard escaping across Services, Staff, Customers
        var svcSearch = await GetPagedAsync<ServiceResponse>(
            ownerClient, $"/api/v1/businesses/{biz.Id}/services?search={Uri.EscapeDataString("100%")}");
        Assert.Equal(1, svcSearch.TotalCount);
        Assert.Equal(svc1.Id, svcSearch.Items[0].Id);

        var staffSearch = await GetPagedAsync<StaffMemberResponse>(
            ownerClient, $"/api/v1/businesses/{biz.Id}/staff?search={Uri.EscapeDataString("Staff_")}");
        Assert.Equal(1, staffSearch.TotalCount);
        Assert.Equal(staff1.Id, staffSearch.Items[0].Id);

        var custSearch = await GetPagedAsync<BusinessCustomerResponse>(
            ownerClient, $"/api/v1/businesses/{biz.Id}/customers?search={Uri.EscapeDataString("Cust_")}");
        Assert.Equal(1, custSearch.TotalCount);

        // Search length > 200 -> 400 across all 3 endpoints
        var tooLong = new string('z', 201);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await ownerClient.GetAsync($"/api/v1/businesses/{biz.Id}/services?search={tooLong}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await ownerClient.GetAsync($"/api/v1/businesses/{biz.Id}/staff?search={tooLong}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await ownerClient.GetAsync($"/api/v1/businesses/{biz.Id}/customers?search={tooLong}")).StatusCode);

        // Out-of-range page on Appointments returns empty items with accurate counts
        var apptOutOfRange = await GetPagedAsync<AppointmentListItemResponse>(
            ownerClient, $"/api/v1/businesses/{biz.Id}/appointments?page=50&pageSize=10");
        Assert.Empty(apptOutOfRange.Items);
        Assert.Equal(1, apptOutOfRange.TotalCount);
        Assert.Equal(1, apptOutOfRange.TotalPages);
    }

    private static DateOnly GetFutureColomboDate(int daysAhead)
    {
        var colomboNow = DateTimeOffset.UtcNow.ToOffset(ColomboOffset);
        return DateOnly.FromDateTime(colomboNow.DateTime).AddDays(daysAhead);
    }

    private static DateTimeOffset ColomboToUtc(DateOnly date, int hour, int minute)
        => new DateTimeOffset(date.Year, date.Month, date.Day, hour, minute, 0, ColomboOffset)
            .ToUniversalTime();

    private async Task<(HttpClient Client, Guid UserId)> CreateAuthenticatedUserClientAsync(
        string email,
        string fullName = "Test User")
    {
        using var anonClient = _fixture.Factory.CreateClient();

        var registerResponse = await anonClient.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterUserRequest(fullName, email, "Password123"));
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

    private static async Task CreateCustomerAsync(HttpClient client, Guid businessId, string fullName, string email)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/v1/businesses/{businessId}/customers",
            new CreateCustomerRequest(fullName, email, null, null),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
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

    private static async Task<PaymentResponse> RecordPaymentAsync(
        HttpClient client,
        Guid businessId,
        Guid appointmentId,
        decimal amount,
        PaymentType paymentType,
        PaymentMethod paymentMethod,
        PaymentTransactionStatus paymentStatus,
        string? notes,
        string? providerReference)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/v1/businesses/{businessId}/payments",
            new RecordPaymentRequest(
                AppointmentId: appointmentId,
                Amount: amount,
                PaymentType: paymentType,
                PaymentMethod: paymentMethod,
                PaymentStatus: paymentStatus,
                Notes: notes,
                ProviderReference: providerReference),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PaymentResponse>(ApiJsonOptions))!;
    }

    private static async Task<PagedResponse<T>> GetPagedAsync<T>(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PagedResponse<T>>(ApiJsonOptions))!;
    }

    private static JsonSerializerOptions CreateApiJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        return options;
    }
}
