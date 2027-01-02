using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.EntityFrameworkCore;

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
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.Platform;

/// <summary>
/// End-to-end Phase D security and isolation tests verifying:
/// 1. Owner/Admin vs. Staff/Customer RBAC enforcement across management endpoints.
/// 2. Registered customer public booking auto-links <c>BusinessCustomer.UserId</c>, while guest leaves it <see langword="null"/>.
/// 3. <c>GET /api/v1/me/appointments</c> strictly isolates appointments per user across multiple businesses.
/// 4. Public business slug resolution returns public-safe data for active businesses and 404 for unknown/inactive ones.
/// </summary>
[Collection(PostgresTestCollection.Name)]
public sealed class RoleAndCustomerSecurityIntegrationTests(PostgresTestFixture fixture) : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();
    private static readonly TimeSpan ColomboOffset = TimeSpan.FromHours(5.5);

    public Task InitializeAsync() => fixture.ResetDatabaseAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task ManagementEndpoints_AllowOwnerAndAdmin_AndDenyStaffAndCustomerWith403()
    {
        var (ownerClient, _) = await CreateUserClientAsync("sec-owner@olgax.test", "Owner User");
        var (adminClient, adminUserId) = await CreateUserClientAsync("sec-admin@olgax.test", "Admin User");
        var (staffClient, staffUserId) = await CreateUserClientAsync("sec-staff@olgax.test", "Staff User");
        var (customerClient, _) = await CreateUserClientAsync("sec-customer@olgax.test", "Customer User");

        var business = await CreateBusinessAsync(ownerClient, "Security Salon", "security-salon");
        await AddMembershipAsync(business.Id, adminUserId, BusinessRole.Admin);
        await AddMembershipAsync(business.Id, staffUserId, BusinessRole.Staff);

        string[] ownerAdminGetRoutes =
        [
            $"/api/v1/businesses/{business.Id}/members",
            $"/api/v1/businesses/{business.Id}/customers",
            $"/api/v1/businesses/{business.Id}/payments",
            $"/api/v1/businesses/{business.Id}/analytics/overview",
            $"/api/v1/businesses/{business.Id}/settings",
            $"/api/v1/businesses/{business.Id}/audit-logs"
        ];

        foreach (var route in ownerAdminGetRoutes)
        {
            Assert.Equal(HttpStatusCode.OK, (await ownerClient.GetAsync(route)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync(route)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await staffClient.GetAsync(route)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await customerClient.GetAsync(route)).StatusCode);
        }

        // Catalog management mutations: Owner & Admin -> 201 Created; Staff & Customer -> 403 Forbidden
        Assert.Equal(
            HttpStatusCode.Created,
            (await ownerClient.PostAsJsonAsync(
                $"/api/v1/businesses/{business.Id}/services",
                new CreateServiceRequest("Owner Service", null, 30, 1500m),
                ApiJsonOptions)).StatusCode);

        Assert.Equal(
            HttpStatusCode.Created,
            (await adminClient.PostAsJsonAsync(
                $"/api/v1/businesses/{business.Id}/services",
                new CreateServiceRequest("Admin Service", null, 45, 2000m),
                ApiJsonOptions)).StatusCode);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await staffClient.PostAsJsonAsync(
                $"/api/v1/businesses/{business.Id}/services",
                new CreateServiceRequest("Staff Blocked Service", null, 30, 1000m),
                ApiJsonOptions)).StatusCode);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await customerClient.PostAsJsonAsync(
                $"/api/v1/businesses/{business.Id}/services",
                new CreateServiceRequest("Customer Blocked Service", null, 30, 1000m),
                ApiJsonOptions)).StatusCode);

        Assert.Equal(
            HttpStatusCode.Created,
            (await ownerClient.PostAsJsonAsync(
                $"/api/v1/businesses/{business.Id}/staff",
                new CreateStaffMemberRequest("Owner Staff", null, null, null),
                ApiJsonOptions)).StatusCode);

        Assert.Equal(
            HttpStatusCode.Created,
            (await adminClient.PostAsJsonAsync(
                $"/api/v1/businesses/{business.Id}/staff",
                new CreateStaffMemberRequest("Admin Staff", null, null, null),
                ApiJsonOptions)).StatusCode);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await staffClient.PostAsJsonAsync(
                $"/api/v1/businesses/{business.Id}/staff",
                new CreateStaffMemberRequest("Staff Blocked Member", null, null, null),
                ApiJsonOptions)).StatusCode);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await customerClient.PostAsJsonAsync(
                $"/api/v1/businesses/{business.Id}/staff",
                new CreateStaffMemberRequest("Customer Blocked Member", null, null, null),
                ApiJsonOptions)).StatusCode);

        // Staff-accessible workspace routes: Staff -> 200 OK; Customer (non-member) -> 403 Forbidden
        string[] staffAccessibleRoutes =
        [
            $"/api/v1/businesses/{business.Id}/dashboard/overview",
            $"/api/v1/businesses/{business.Id}/appointments",
            $"/api/v1/businesses/{business.Id}/notifications"
        ];

        foreach (var route in staffAccessibleRoutes)
        {
            Assert.Equal(HttpStatusCode.OK, (await staffClient.GetAsync(route)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await customerClient.GetAsync(route)).StatusCode);
        }

        // OwnersManage-only endpoint: Admin, Staff, and Customer -> 403 Forbidden
        var statusPath = $"/api/v1/businesses/{business.Id}/status";
        foreach (var restrictedClient in new[] { adminClient, staffClient, customerClient })
        {
            var resp = await restrictedClient.PatchAsJsonAsync(statusPath, new UpdateBusinessStatusRequest(true), ApiJsonOptions);
            Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
        }
    }

    [Fact]
    public async Task PublicBooking_RegisteredCustomerLinksUserId_WhileGuestLeavesUserIdNull()
    {
        var (ownerClient, _) = await CreateUserClientAsync("link-owner@olgax.test", "Owner");
        var business = await CreateBusinessAsync(ownerClient, "Link Studio", "link-studio");
        var (serviceId, staffId, date) = await SeedBookableSlotDayAsync(ownerClient, business.Id);

        // 1. Anonymous guest booking -> BusinessCustomer.UserId remains null
        using var anonClient = fixture.Factory.CreateClient();
        var guestResp = await anonClient.PostAsJsonAsync(
            $"/api/v1/public/businesses/{business.Id}/appointments",
            new CreatePublicAppointmentRequest(
                ColomboToUtc(date, 10, 0),
                [new BookingServiceRequestItem(serviceId, staffId)],
                new BookingCustomerInput("Guest Visitor", "guest-only@olgax.test", "+94771000001")),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, guestResp.StatusCode);

        // 2. Registered authenticated customer booking with matching email -> BusinessCustomer.UserId is auto-linked
        var (customerClient, customerUserId) = await CreateUserClientAsync("registered-cust@olgax.test", "Registered Customer");
        var customerResp = await customerClient.PostAsJsonAsync(
            $"/api/v1/public/businesses/{business.Id}/appointments",
            new CreatePublicAppointmentRequest(
                ColomboToUtc(date, 11, 0),
                [new BookingServiceRequestItem(serviceId, staffId)],
                new BookingCustomerInput("Registered Customer", "registered-cust@olgax.test", "+94771000002")),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, customerResp.StatusCode);
        var customerBooking = await customerResp.Content.ReadFromJsonAsync<PublicAppointmentConfirmationResponse>(ApiJsonOptions);
        Assert.NotNull(customerBooking);

        await fixture.ExecuteDbContextAsync(async db =>
        {
            var guestRow = await db.BusinessCustomers
                .SingleAsync(c => c.BusinessId == business.Id && c.NormalizedEmail == "guest-only@olgax.test");
            Assert.Null(guestRow.UserId);

            var linkedRow = await db.BusinessCustomers
                .SingleAsync(c => c.BusinessId == business.Id && c.NormalizedEmail == "registered-cust@olgax.test");
            Assert.Equal(customerUserId, linkedRow.UserId);
        });

        var myBookings = await customerClient.GetFromJsonAsync<PagedResponse<MyAppointmentItemResponse>>(
            "/api/v1/me/appointments",
            ApiJsonOptions);
        Assert.NotNull(myBookings);
        var onlyItem = Assert.Single(myBookings.Items);
        Assert.Equal(customerBooking.AppointmentId, onlyItem.AppointmentId);
    }

    [Fact]
    public async Task MyAppointments_AcrossMultipleBusinesses_StrictlyIsolatesPerUser()
    {
        var (ownerAClient, _) = await CreateUserClientAsync("iso-ownera@olgax.test", "Owner A");
        var (ownerBClient, _) = await CreateUserClientAsync("iso-ownerb@olgax.test", "Owner B");

        var bizA = await CreateBusinessAsync(ownerAClient, "Alpha Salon", "alpha-salon");
        var bizB = await CreateBusinessAsync(ownerBClient, "Beta Spa", "beta-spa");

        var (svcA, staffA, dateA) = await SeedBookableSlotDayAsync(ownerAClient, bizA.Id);
        var (svcB, staffB, dateB) = await SeedBookableSlotDayAsync(ownerBClient, bizB.Id);

        var (cust1Client, _) = await CreateUserClientAsync("iso-cust1@olgax.test", "Customer One");
        var (cust2Client, _) = await CreateUserClientAsync("iso-cust2@olgax.test", "Customer Two");

        // Customer 1 books at Business A and Business B
        var c1BizAResp = await cust1Client.PostAsJsonAsync(
            $"/api/v1/public/businesses/{bizA.Id}/appointments",
            new CreatePublicAppointmentRequest(
                ColomboToUtc(dateA, 10, 0),
                [new BookingServiceRequestItem(svcA, staffA)],
                new BookingCustomerInput("Customer One", "iso-cust1@olgax.test", null)),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, c1BizAResp.StatusCode);
        var c1BizA = (await c1BizAResp.Content.ReadFromJsonAsync<PublicAppointmentConfirmationResponse>(ApiJsonOptions))!;

        var c1BizBResp = await cust1Client.PostAsJsonAsync(
            $"/api/v1/public/businesses/{bizB.Id}/appointments",
            new CreatePublicAppointmentRequest(
                ColomboToUtc(dateB, 10, 0),
                [new BookingServiceRequestItem(svcB, staffB)],
                new BookingCustomerInput("Customer One", "iso-cust1@olgax.test", null)),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, c1BizBResp.StatusCode);
        var c1BizB = (await c1BizBResp.Content.ReadFromJsonAsync<PublicAppointmentConfirmationResponse>(ApiJsonOptions))!;

        // Customer 2 books at Business A
        var c2BizAResp = await cust2Client.PostAsJsonAsync(
            $"/api/v1/public/businesses/{bizA.Id}/appointments",
            new CreatePublicAppointmentRequest(
                ColomboToUtc(dateA, 11, 0),
                [new BookingServiceRequestItem(svcA, staffA)],
                new BookingCustomerInput("Customer Two", "iso-cust2@olgax.test", null)),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, c2BizAResp.StatusCode);
        var c2BizA = (await c2BizAResp.Content.ReadFromJsonAsync<PublicAppointmentConfirmationResponse>(ApiJsonOptions))!;

        // Anonymous caller -> 401 Unauthorized
        using var anonClient = fixture.Factory.CreateClient();
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonClient.GetAsync("/api/v1/me/appointments")).StatusCode);

        // Customer 1 sees strictly their 2 appointments across Business A and B
        var cust1Page = await cust1Client.GetFromJsonAsync<PagedResponse<MyAppointmentItemResponse>>(
            "/api/v1/me/appointments",
            ApiJsonOptions);
        Assert.NotNull(cust1Page);
        Assert.Equal(2, cust1Page.TotalCount);
        Assert.Equal(
            new HashSet<Guid> { c1BizA.AppointmentId, c1BizB.AppointmentId },
            cust1Page.Items.Select(i => i.AppointmentId).ToHashSet());
        Assert.Contains(cust1Page.Items, i => i.BusinessName == "Alpha Salon" && i.BusinessSlug == "alpha-salon");
        Assert.Contains(cust1Page.Items, i => i.BusinessName == "Beta Spa" && i.BusinessSlug == "beta-spa");

        // Customer 2 sees strictly their 1 appointment at Business A
        var cust2Page = await cust2Client.GetFromJsonAsync<PagedResponse<MyAppointmentItemResponse>>(
            "/api/v1/me/appointments",
            ApiJsonOptions);
        Assert.NotNull(cust2Page);
        var onlyCust2 = Assert.Single(cust2Page.Items);
        Assert.Equal(c2BizA.AppointmentId, onlyCust2.AppointmentId);
        Assert.Equal("alpha-salon", onlyCust2.BusinessSlug);
    }

    [Fact]
    public async Task PublicBusinessSlugResolution_ReturnsActivePublicSafeSummary_And404ForInactiveOrUnknown()
    {
        var (ownerClient, _) = await CreateUserClientAsync("slug-sec-owner@olgax.test", "Owner");
        var business = await CreateBusinessAsync(ownerClient, "Colombo Glow", "colombo-glow");

        using var anonClient = fixture.Factory.CreateClient();

        // Active business via mixed-case slug -> 200 OK with strictly public-safe fields
        var activeResp = await anonClient.GetAsync("/api/v1/public/businesses/by-slug/Colombo-Glow");
        Assert.Equal(HttpStatusCode.OK, activeResp.StatusCode);

        using (var doc = JsonDocument.Parse(await activeResp.Content.ReadAsStringAsync()))
        {
            var root = doc.RootElement;
            var propNames = root.EnumerateObject()
                .Select(p => p.Name)
                .OrderBy(n => n, StringComparer.Ordinal)
                .ToArray();

            Assert.Equal(
                new[] { "currency", "id", "name", "publicBookingEnabled", "slug", "timeZone" },
                propNames);
            Assert.Equal(business.Id, root.GetProperty("id").GetGuid());
            Assert.Equal("Colombo Glow", root.GetProperty("name").GetString());
            Assert.Equal("colombo-glow", root.GetProperty("slug").GetString());
            Assert.True(root.GetProperty("publicBookingEnabled").GetBoolean());
        }

        // Unknown slug -> 404 Not Found with business_not_found
        var unknownResp = await anonClient.GetAsync("/api/v1/public/businesses/by-slug/no-such-business");
        Assert.Equal(HttpStatusCode.NotFound, unknownResp.StatusCode);
        using (var doc = JsonDocument.Parse(await unknownResp.Content.ReadAsStringAsync()))
        {
            Assert.Equal(
                GetPublicBusinessHandler.BusinessNotFoundCode,
                doc.RootElement.GetProperty("code").GetString());
        }

        // Deactivate business via Owner endpoint -> both slug and id return 404 Not Found
        var deactivateResp = await ownerClient.PatchAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/status",
            new UpdateBusinessStatusRequest(false),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, deactivateResp.StatusCode);

        foreach (var path in new[]
                 {
                     "/api/v1/public/businesses/by-slug/colombo-glow",
                     $"/api/v1/public/businesses/{business.Id}"
                 })
        {
            var inactiveResp = await anonClient.GetAsync(path);
            Assert.Equal(HttpStatusCode.NotFound, inactiveResp.StatusCode);
            using var doc = JsonDocument.Parse(await inactiveResp.Content.ReadAsStringAsync());
            Assert.Equal(
                GetPublicBusinessHandler.BusinessNotFoundCode,
                doc.RootElement.GetProperty("code").GetString());
        }
    }

    private async Task<(HttpClient Client, Guid UserId)> CreateUserClientAsync(string email, string fullName)
    {
        using var anon = fixture.Factory.CreateClient();
        var reg = await anon.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterUserRequest(fullName, email, "Password123"));
        reg.EnsureSuccessStatusCode();
        var user = (await reg.Content.ReadFromJsonAsync<UserResponse>(ApiJsonOptions))!;
        var client = TestAuthHelper.CreateAuthenticatedClient(fixture.Factory, user.Id, user.Email);
        return (client, user.Id);
    }

    private static async Task<BusinessResponse> CreateBusinessAsync(HttpClient client, string name, string slug)
    {
        var resp = await client.PostAsJsonAsync(
            "/api/v1/businesses",
            new CreateBusinessRequest(name, slug, "Asia/Colombo", "LKR"),
            ApiJsonOptions);
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<BusinessResponse>(ApiJsonOptions))!;
    }

    private async Task AddMembershipAsync(Guid businessId, Guid userId, BusinessRole role)
    {
        await fixture.ExecuteDbContextAsync(async db =>
        {
            var now = DateTimeOffset.UtcNow;
            db.BusinessMemberships.Add(new BusinessMembership
            {
                Id = Guid.NewGuid(),
                BusinessId = businessId,
                UserId = userId,
                Role = role,
                Status = BusinessMembershipStatus.Active,
                JoinedAt = now,
                CreatedAt = now,
                UpdatedAt = now
            });
            await db.SaveChangesAsync();
        });
    }

    private static async Task<(Guid ServiceId, Guid StaffId, DateOnly Date)> SeedBookableSlotDayAsync(
        HttpClient ownerClient,
        Guid businessId)
    {
        var date = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(ColomboOffset).DateTime).AddDays(3);
        var weekdayKey = date.DayOfWeek.ToString().ToLowerInvariant();

        var hoursResp = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{businessId}/business-hours",
            new UpdateBusinessOperatingHoursRequest(
                [new UpdateDayOperatingHoursRequest(weekdayKey, [new UpdateOperatingHourPeriodRequest("09:00", "17:00")])]),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, hoursResp.StatusCode);

        var serviceResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessId}/services",
            new CreateServiceRequest("Standard Session", null, 45, 3000m),
            ApiJsonOptions);
        serviceResp.EnsureSuccessStatusCode();
        var service = (await serviceResp.Content.ReadFromJsonAsync<ServiceResponse>(ApiJsonOptions))!;

        var staffResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessId}/staff",
            new CreateStaffMemberRequest("Specialist One", null, null, null),
            ApiJsonOptions);
        staffResp.EnsureSuccessStatusCode();
        var staff = (await staffResp.Content.ReadFromJsonAsync<StaffMemberResponse>(ApiJsonOptions))!;

        var assignResp = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{businessId}/staff/{staff.Id}/services",
            new ReplaceStaffServicesRequest([service.Id]),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, assignResp.StatusCode);

        var schedResp = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{businessId}/staff/{staff.Id}/schedules",
            new UpdateStaffScheduleRequest(
                [new UpdateStaffDayScheduleRequest(weekdayKey, [new UpdateStaffShiftRequest("09:00", "17:00")])]),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, schedResp.StatusCode);

        return (service.Id, staff.Id, date);
    }

    private static DateTimeOffset ColomboToUtc(DateOnly date, int hour, int minute)
        => new DateTimeOffset(date.Year, date.Month, date.Day, hour, minute, 0, ColomboOffset).ToUniversalTime();

    private static JsonSerializerOptions CreateApiJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        return options;
    }
}
