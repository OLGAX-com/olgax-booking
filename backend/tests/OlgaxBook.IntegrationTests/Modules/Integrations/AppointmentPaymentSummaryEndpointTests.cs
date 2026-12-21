using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.Modules.Integrations.Payments;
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

namespace OlgaxBook.IntegrationTests.Modules.Integrations;

[Collection(PostgresTestCollection.Name)]
public sealed class AppointmentPaymentSummaryEndpointTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();

    private readonly PostgresTestFixture _fixture;

    public AppointmentPaymentSummaryEndpointTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task GetPaymentSummary_TransitionsAcrossTwoTierLifecycleAndOmitsRemainingBalanceWhenRefunded()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("sum-owner@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Summary Studio", "summary-studio");
        var (appointmentId, _) = await SeedAppointmentWithStaffAsync(business.Id, totalAmount: 5000m);

        var summaryUrl = $"/api/v1/businesses/{business.Id}/appointments/{appointmentId}/payment-summary";

        // 1. Initial state -> unpaid, paidAmount = 0, remainingBalance = 5000
        var unpaid = await ownerClient.GetFromJsonAsync<AppointmentPaymentSummaryResponse>(summaryUrl, ApiJsonOptions);
        Assert.NotNull(unpaid);
        Assert.Equal(AppointmentPaymentStatus.Unpaid, unpaid.Status);
        Assert.Equal(0m, unpaid.PaidAmount.Amount);
        Assert.Equal(5000m, unpaid.RemainingBalance!.Amount);

        // 2. Record failed attempt (5000) -> status = failed, paidAmount = 0, remainingBalance = 5000
        await RecordPaymentAsync(
            ownerClient,
            business.Id,
            new RecordPaymentRequest(
                appointmentId,
                5000m,
                PaymentType.Full,
                PaymentMethod.CardTerminal,
                PaymentTransactionStatus.Failed));

        var failed = await ownerClient.GetFromJsonAsync<AppointmentPaymentSummaryResponse>(summaryUrl, ApiJsonOptions);
        Assert.NotNull(failed);
        Assert.Equal(AppointmentPaymentStatus.Failed, failed.Status);
        Assert.Equal(0m, failed.PaidAmount.Amount);
        Assert.Equal(5000m, failed.RemainingBalance!.Amount);

        // 3. Record succeeded cash deposit (2000) -> status = partiallyPaid, depositPaidAmount = 2000, remainingBalance = 3000
        var deposit = await RecordPaymentAsync(
            ownerClient,
            business.Id,
            new RecordPaymentRequest(
                appointmentId,
                2000m,
                PaymentType.Deposit,
                PaymentMethod.Cash,
                PaymentTransactionStatus.Succeeded));

        var partiallyPaid = await ownerClient.GetFromJsonAsync<AppointmentPaymentSummaryResponse>(summaryUrl, ApiJsonOptions);
        Assert.NotNull(partiallyPaid);
        Assert.Equal(AppointmentPaymentStatus.PartiallyPaid, partiallyPaid.Status);
        Assert.Equal(2000m, partiallyPaid.DepositPaidAmount.Amount);
        Assert.Equal(2000m, partiallyPaid.PaidAmount.Amount);
        Assert.Equal(3000m, partiallyPaid.RemainingBalance!.Amount);

        // 4. Record pending balance (3000) -> pending contributes 0 to paidAmount; status remains partiallyPaid
        await RecordPaymentAsync(
            ownerClient,
            business.Id,
            new RecordPaymentRequest(
                appointmentId,
                3000m,
                PaymentType.Balance,
                PaymentMethod.BankTransfer,
                PaymentTransactionStatus.Pending));

        var stillPartiallyPaid = await ownerClient.GetFromJsonAsync<AppointmentPaymentSummaryResponse>(summaryUrl, ApiJsonOptions);
        Assert.NotNull(stillPartiallyPaid);
        Assert.Equal(AppointmentPaymentStatus.PartiallyPaid, stillPartiallyPaid.Status);
        Assert.Equal(2000m, stillPartiallyPaid.PaidAmount.Amount);
        Assert.Equal(3000m, stillPartiallyPaid.RemainingBalance!.Amount);

        // Mark pending payment cancelled and record succeeded balance (3000) -> status = paid, remainingBalance = 0
        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var pending = await db.Payments.SingleAsync(p =>
                p.AppointmentId == appointmentId &&
                p.PaymentStatus == PaymentTransactionStatus.Pending);
            pending.PaymentStatus = PaymentTransactionStatus.Cancelled;
            await db.SaveChangesAsync();
        });

        var balance = await RecordPaymentAsync(
            ownerClient,
            business.Id,
            new RecordPaymentRequest(
                appointmentId,
                3000m,
                PaymentType.Balance,
                PaymentMethod.Cash,
                PaymentTransactionStatus.Succeeded));

        var paid = await ownerClient.GetFromJsonAsync<AppointmentPaymentSummaryResponse>(summaryUrl, ApiJsonOptions);
        Assert.NotNull(paid);
        Assert.Equal(AppointmentPaymentStatus.Paid, paid.Status);
        Assert.Equal(5000m, paid.PaidAmount.Amount);
        Assert.Equal(0m, paid.RemainingBalance!.Amount);

        // 5. Partial succeeded refund (1500) -> partiallyRefunded, netPaidAmount = 3500, remainingBalance = 1500
        await SeedRefundAsync(business.Id, deposit.Id, 1500m, RefundStatus.Succeeded);

        var rawPartialRefundJson = await ownerClient.GetStringAsync(summaryUrl);
        using (var doc = JsonDocument.Parse(rawPartialRefundJson))
        {
            Assert.Equal("partiallyRefunded", doc.RootElement.GetProperty("status").GetString());
            Assert.Equal(1500m, doc.RootElement.GetProperty("remainingBalance").GetProperty("amount").GetDecimal());
        }

        // 6. Refund remaining 3500 (500 on deposit + 3000 on balance) -> status = refunded and remainingBalance OMITTED in JSON
        await SeedRefundAsync(business.Id, deposit.Id, 500m, RefundStatus.Succeeded);
        await SeedRefundAsync(business.Id, balance.Id, 3000m, RefundStatus.Succeeded);

        var rawFullRefundJson = await ownerClient.GetStringAsync(summaryUrl);
        using (var doc = JsonDocument.Parse(rawFullRefundJson))
        {
            Assert.Equal("refunded", doc.RootElement.GetProperty("status").GetString());
            Assert.Equal(0m, doc.RootElement.GetProperty("paidAmount").GetProperty("amount").GetDecimal());
            Assert.Equal(5000m, doc.RootElement.GetProperty("refundedAmount").GetProperty("amount").GetDecimal());
            Assert.False(
                doc.RootElement.TryGetProperty("remainingBalance", out _),
                "remainingBalance must be omitted from JSON when fully refunded.");
        }
    }

    [Fact]
    public async Task GetPaymentSummary_EnforcesD2AssignedStaffAccessOutsider403AndCrossTenant404()
    {
        var (ownerAClient, _) = await CreateAuthenticatedUserClientAsync("sum-ownera@olgax.test");
        var (ownerBClient, _) = await CreateAuthenticatedUserClientAsync("sum-ownerb@olgax.test");
        var (assignedStaffClient, assignedStaffUserId) = await CreateAuthenticatedUserClientAsync("sum-staff1@olgax.test");
        var (unassignedStaffClient, unassignedStaffUserId) = await CreateAuthenticatedUserClientAsync("sum-staff2@olgax.test");
        using var anonClient = _fixture.Factory.CreateClient();

        var businessA = await CreateBusinessAsync(ownerAClient, "Summary A", "summary-a");
        var businessB = await CreateBusinessAsync(ownerBClient, "Summary B", "summary-b");

        await AddMembershipAsync(businessA.Id, assignedStaffUserId, BusinessRole.Staff);
        await AddMembershipAsync(businessA.Id, unassignedStaffUserId, BusinessRole.Staff);

        var (appointmentInA, _) = await SeedAppointmentWithStaffAsync(
            businessA.Id,
            totalAmount: 3500m,
            linkedStaffUserId: assignedStaffUserId);

        await SeedUnassignedStaffProfileAsync(businessA.Id, unassignedStaffUserId);
        var (appointmentInB, _) = await SeedAppointmentWithStaffAsync(businessB.Id, totalAmount: 2000m);

        var urlInA = $"/api/v1/businesses/{businessA.Id}/appointments/{appointmentInA}/payment-summary";

        // 1. Unauthenticated -> 401
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonClient.GetAsync(urlInA)).StatusCode);

        // 2. Non-member -> 403
        Assert.Equal(HttpStatusCode.Forbidden, (await ownerBClient.GetAsync(urlInA)).StatusCode);

        // 3. Assigned Staff -> 200 OK (read-only payment summary permitted for assigned appointments per D2 / M4-F04)
        var assignedResp = await assignedStaffClient.GetAsync(urlInA);
        Assert.Equal(HttpStatusCode.OK, assignedResp.StatusCode);

        // 4. Unassigned Staff in same business -> 403 Forbidden
        var unassignedResp = await unassignedStaffClient.GetAsync(urlInA);
        Assert.Equal(HttpStatusCode.Forbidden, unassignedResp.StatusCode);

        // 5. Cross-business AppointmentId -> 404 Not Found (D8)
        var crossTenantResp = await ownerAClient.GetAsync(
            $"/api/v1/businesses/{businessA.Id}/appointments/{appointmentInB}/payment-summary");
        Assert.Equal(HttpStatusCode.NotFound, crossTenantResp.StatusCode);
    }

    private static async Task<PaymentResponse> RecordPaymentAsync(
        HttpClient client,
        Guid businessId,
        RecordPaymentRequest request)
    {
        var response = await client.PostAsJsonAsync(
            $"/api/v1/businesses/{businessId}/payments",
            request,
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var payment = await response.Content.ReadFromJsonAsync<PaymentResponse>(ApiJsonOptions);
        Assert.NotNull(payment);
        return payment;
    }

    private async Task SeedRefundAsync(
        Guid businessId,
        Guid paymentId,
        decimal amount,
        RefundStatus status)
    {
        await _fixture.ExecuteDbContextAsync(async db =>
        {
            db.Refunds.Add(new Refund
            {
                Id = Guid.NewGuid(),
                BusinessId = businessId,
                PaymentId = paymentId,
                Amount = amount,
                Reason = "Integration test refund",
                Status = status
            });
            await db.SaveChangesAsync();
        });
    }

    private async Task AddMembershipAsync(Guid businessId, Guid userId, BusinessRole role)
    {
        await _fixture.ExecuteDbContextAsync(async db =>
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

    private async Task SeedUnassignedStaffProfileAsync(Guid businessId, Guid userId)
    {
        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var now = DateTimeOffset.UtcNow;
            db.StaffMembers.Add(new StaffMember
            {
                Id = Guid.NewGuid(),
                BusinessId = businessId,
                UserId = userId,
                FullName = "Unassigned Specialist",
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            });
            await db.SaveChangesAsync();
        });
    }

    private async Task<(Guid AppointmentId, Guid StaffMemberId)> SeedAppointmentWithStaffAsync(
        Guid businessId,
        decimal totalAmount,
        Guid? linkedStaffUserId = null)
    {
        return await _fixture.ExecuteDbContextAsync(async db =>
        {
            var now = DateTimeOffset.UtcNow;
            var customerId = Guid.NewGuid();
            var serviceId = Guid.NewGuid();
            var staffId = Guid.NewGuid();
            var appointmentId = Guid.NewGuid();
            var startAt = now.AddDays(2);
            var endAt = startAt.AddMinutes(45);

            var customer = new BusinessCustomer
            {
                Id = customerId,
                BusinessId = businessId,
                FullName = "Nimal Guest",
                Email = $"guest-{customerId:N}@olgax.test",
                NormalizedEmail = $"guest-{customerId:N}@olgax.test",
                CreatedAt = now,
                UpdatedAt = now
            };

            var service = new Service
            {
                Id = serviceId,
                BusinessId = businessId,
                Name = "Consultation",
                DurationMinutes = 45,
                Price = totalAmount,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            };

            var staff = new StaffMember
            {
                Id = staffId,
                BusinessId = businessId,
                UserId = linkedStaffUserId,
                FullName = "Assigned Specialist",
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            };

            var appointment = new Appointment
            {
                Id = appointmentId,
                BusinessId = businessId,
                BusinessCustomerId = customerId,
                StartAt = startAt,
                EndAt = endAt,
                Status = AppointmentStatus.Pending,
                BookingSource = BookingSource.PublicBooking,
                Currency = "LKR",
                TotalAmount = totalAmount,
                CreatedAt = now,
                UpdatedAt = now
            };

            var appointmentService = new AppointmentService
            {
                Id = Guid.NewGuid(),
                BusinessId = businessId,
                AppointmentId = appointmentId,
                ServiceId = serviceId,
                StaffMemberId = staffId,
                SequenceOrder = 1,
                ServiceNameSnapshot = service.Name,
                DurationMinutesSnapshot = 45,
                UnitPriceSnapshot = totalAmount,
                StartAt = startAt,
                EndAt = endAt
            };

            db.AddRange(customer, service, staff, appointment, appointmentService);
            await db.SaveChangesAsync();

            return (appointmentId, staffId);
        });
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
