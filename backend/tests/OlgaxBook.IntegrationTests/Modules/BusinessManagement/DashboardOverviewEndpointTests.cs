using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using OlgaxBook.Application.BusinessManagement.Dashboard.Contracts;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Domain.Modules.Booking.Entities;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Integrations.Entities;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.BusinessManagement;

[Collection(PostgresTestCollection.Name)]
public sealed class DashboardOverviewEndpointTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();

    private readonly PostgresTestFixture _fixture;

    public DashboardOverviewEndpointTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task GetOverview_EmptyWorkspace_ReturnsZeroCountsAndBusinessTimeZone()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("dash-empty@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Fresh Studio", "fresh-studio");

        var response = await ownerClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/dashboard/overview?date=2026-12-15");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var overview = await response.Content.ReadFromJsonAsync<BusinessDashboardOverviewResponse>(ApiJsonOptions);
        Assert.NotNull(overview);
        Assert.Equal(business.Id, overview.BusinessId);
        Assert.Equal("Fresh Studio", overview.BusinessName);
        Assert.Equal("Asia/Colombo", overview.BusinessTimeZone);
        Assert.Equal("2026-12-15", overview.Date);
        Assert.Equal("Owner", overview.ViewerRole);
        Assert.Equal(0, overview.TodayAppointmentCount);
        Assert.Empty(overview.UpcomingAppointments);

        Assert.NotNull(overview.ActiveCounts);
        Assert.Equal(0, overview.ActiveCounts.Services);
        Assert.Equal(0, overview.ActiveCounts.StaffMembers);
        Assert.Equal(0, overview.ActiveCounts.Customers);

        Assert.NotNull(overview.SettledRevenue);
        Assert.Equal(0m, overview.SettledRevenue.Today.Amount);
        Assert.Equal("LKR", overview.SettledRevenue.Today.Currency);
        Assert.NotNull(overview.SetupProgress);
    }

    [Fact]
    public async Task GetOverview_WithSeededAppointmentsPaymentsAndRefunds_TranslatesAndAggregatesOnPostgres()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("dash-full@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Luxe Spa", "luxe-spa");

        // Asia/Colombo is UTC+05:30 -> 2026-12-15 04:30 UTC is 10:00 AM local time on 2026-12-15
        var targetDate = "2026-12-15";
        var apptStartUtc = new DateTimeOffset(2026, 12, 15, 4, 30, 0, TimeSpan.Zero);
        var apptEndUtc = apptStartUtc.AddMinutes(45);

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var serviceId = Guid.NewGuid();
            db.Services.Add(new Service
            {
                Id = serviceId,
                BusinessId = business.Id,
                Name = "Haircut & Blowdry",
                DurationMinutes = 45,
                Price = 2500m,
                IsActive = true
            });

            var staffId = Guid.NewGuid();
            db.StaffMembers.Add(new StaffMember
            {
                Id = staffId,
                BusinessId = business.Id,
                FullName = "Nadia Silva",
                IsActive = true
            });

            var customerId = Guid.NewGuid();
            db.BusinessCustomers.Add(new BusinessCustomer
            {
                Id = customerId,
                BusinessId = business.Id,
                FullName = "Amal Perera",
                Email = "amal@olgax.test",
                NormalizedEmail = "amal@olgax.test"
            });

            var appointmentId = Guid.NewGuid();
            db.Appointments.Add(new Appointment
            {
                Id = appointmentId,
                BusinessId = business.Id,
                BusinessCustomerId = customerId,
                StartAt = apptStartUtc,
                EndAt = apptEndUtc,
                Status = AppointmentStatus.Confirmed,
                BookingSource = BookingSource.PublicBooking,
                Currency = "LKR",
                TotalAmount = 2500m
            });

            db.AppointmentServices.Add(new AppointmentService
            {
                Id = Guid.NewGuid(),
                BusinessId = business.Id,
                AppointmentId = appointmentId,
                ServiceId = serviceId,
                StaffMemberId = staffId,
                SequenceOrder = 1,
                ServiceNameSnapshot = "Haircut & Blowdry",
                DurationMinutesSnapshot = 45,
                UnitPriceSnapshot = 2500m,
                StartAt = apptStartUtc,
                EndAt = apptEndUtc
            });

            var paymentId = Guid.NewGuid();
            db.Payments.Add(new Payment
            {
                Id = paymentId,
                BusinessId = business.Id,
                AppointmentId = appointmentId,
                Amount = 2500m,
                Currency = "LKR",
                PaymentType = PaymentType.Full,
                PaymentStatus = PaymentTransactionStatus.Succeeded,
                PaymentMethod = PaymentMethod.Cash,
                PaidAt = apptStartUtc
            });

            db.Refunds.Add(new Refund
            {
                Id = Guid.NewGuid(),
                BusinessId = business.Id,
                PaymentId = paymentId,
                Amount = 500m,
                Reason = "Partial discount",
                Status = RefundStatus.Succeeded
            });

            await db.SaveChangesAsync();
        });

        var response = await ownerClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/dashboard/overview?date={targetDate}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var overview = await response.Content.ReadFromJsonAsync<BusinessDashboardOverviewResponse>(ApiJsonOptions);
        Assert.NotNull(overview);
        Assert.Equal(1, overview.TodayAppointmentCount);
        Assert.Equal(1, overview.StatusBreakdown.Confirmed);

        Assert.NotNull(overview.ActiveCounts);
        Assert.Equal(1, overview.ActiveCounts.Services);
        Assert.Equal(1, overview.ActiveCounts.StaffMembers);
        Assert.Equal(1, overview.ActiveCounts.Customers);

        Assert.NotNull(overview.SettledRevenue);
        Assert.Equal(2500m, overview.SettledRevenue.Today.Amount);
        Assert.Equal("LKR", overview.SettledRevenue.Today.Currency);

        var upcoming = Assert.Single(overview.UpcomingAppointments);
        Assert.Equal("Amal Perera", upcoming.CustomerName);
        Assert.Equal("partiallyRefunded", upcoming.PaymentStatus);
        var line = Assert.Single(upcoming.Services);
        Assert.Equal("Haircut & Blowdry", line.ServiceName);
        Assert.Equal("Nadia Silva", line.StaffName);
    }

    [Fact]
    public async Task GetOverview_EnforcesStaffScopingOutsider403AndUnauthenticated401()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("dash-rbac-owner@olgax.test");
        var (staffClient, staffUserId) = await CreateAuthenticatedUserClientAsync("dash-rbac-staff@olgax.test");
        var (outsiderClient, _) = await CreateAuthenticatedUserClientAsync("dash-rbac-outsider@olgax.test");

        var business = await CreateBusinessAsync(ownerClient, "Clinic One", "clinic-one");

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

        // Staff gets 200 OK with null business-wide metrics (D2)
        var staffResp = await staffClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/dashboard/overview?date=2026-12-15");
        Assert.Equal(HttpStatusCode.OK, staffResp.StatusCode);
        var staffOverview = await staffResp.Content.ReadFromJsonAsync<BusinessDashboardOverviewResponse>(ApiJsonOptions);
        Assert.NotNull(staffOverview);
        Assert.Equal("Staff", staffOverview.ViewerRole);
        Assert.Null(staffOverview.ActiveCounts);
        Assert.Null(staffOverview.SettledRevenue);
        Assert.Null(staffOverview.SetupProgress);
        Assert.Null(staffOverview.RecentActivity);

        // Outsider -> 403
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await outsiderClient.GetAsync($"/api/v1/businesses/{business.Id}/dashboard/overview")).StatusCode);

        // Unauthenticated -> 401
        using var anonClient = _fixture.Factory.CreateClient();
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonClient.GetAsync($"/api/v1/businesses/{business.Id}/dashboard/overview")).StatusCode);
    }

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

    private static JsonSerializerOptions CreateApiJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        return options;
    }
}
