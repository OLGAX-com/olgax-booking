using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.AspNetCore.Mvc;

using OlgaxBook.Application.Modules.Booking.Queries;
using OlgaxBook.Application.Modules.Integrations.Payments;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Domain.Modules.Booking.Entities;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.Integrations;

/// <summary>
/// End-to-end PostgreSQL 17 integration tests for <c>M4-F05</c> (<c>T-M4F05-1</c> / <c>OLGAXBOOK-62</c>),
/// proving multi-deposit and multi-balance recording integrated with <c>M2-F06</c> Appointment Detail
/// (<c>GET /api/v1/businesses/{businessId}/appointments/{appointmentId}</c>).
/// </summary>
[Collection(PostgresTestCollection.Name)]
public sealed class DepositAndBalanceLifecycleTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();

    private readonly PostgresTestFixture _fixture;

    public DepositAndBalanceLifecycleTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task AppointmentDetail_DepositThenBalanceWorkflow_TransitionsUnpaidToPartiallyPaidToPaidAndRejectsOverpayment()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("dep-bal-owner@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Deposit Balance Spa", "deposit-balance-spa");
        var appointmentId = await SeedAppointmentWithSnapshotAsync(business.Id, totalAmount: 6000m);

        var detailUrl = $"/api/v1/businesses/{business.Id}/appointments/{appointmentId}";
        var paymentsUrl = $"/api/v1/businesses/{business.Id}/payments";

        // 1. Initial Appointment Detail -> unpaid, remainingBalance = 6,000
        var initialDetail = await ownerClient.GetFromJsonAsync<AppointmentDetailResponse>(detailUrl, ApiJsonOptions);
        Assert.NotNull(initialDetail);
        Assert.Equal(AppointmentStatus.Pending, initialDetail.Status);
        Assert.Equal(AppointmentPaymentStatus.Unpaid, initialDetail.PaymentSummary.Status);
        Assert.Equal(0m, initialDetail.PaymentSummary.DepositPaidAmount.Amount);
        Assert.Equal(0m, initialDetail.PaymentSummary.NetPaidAmount.Amount);
        Assert.Equal(6000m, initialDetail.PaymentSummary.RemainingBalance!.Amount);

        // 2. Record Deposit #1 (1,500 LKR Cash) -> unpaid transitions to partiallyPaid
        var dep1Resp = await ownerClient.PostAsJsonAsync(
            paymentsUrl,
            new RecordPaymentRequest(
                AppointmentId: appointmentId,
                Amount: 1500m,
                PaymentType: PaymentType.Deposit,
                PaymentMethod: PaymentMethod.Cash,
                PaymentStatus: PaymentTransactionStatus.Succeeded,
                Currency: "LKR",
                Notes: "Initial cash deposit"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, dep1Resp.StatusCode);

        var afterDep1 = await ownerClient.GetFromJsonAsync<AppointmentDetailResponse>(detailUrl, ApiJsonOptions);
        Assert.NotNull(afterDep1);
        Assert.Equal(AppointmentStatus.Pending, afterDep1.Status);
        Assert.Equal(AppointmentPaymentStatus.PartiallyPaid, afterDep1.PaymentSummary.Status);
        Assert.Equal(1500m, afterDep1.PaymentSummary.DepositPaidAmount.Amount);
        Assert.Equal(1500m, afterDep1.PaymentSummary.GrossPaidAmount.Amount);
        Assert.Equal(4500m, afterDep1.PaymentSummary.RemainingBalance!.Amount);

        // 3. Record Deposit #2 (1,000 LKR CardTerminal) -> multiple deposits sum to 2,500 (part of TotalAmount = 6,000)
        var dep2Resp = await ownerClient.PostAsJsonAsync(
            paymentsUrl,
            new RecordPaymentRequest(
                AppointmentId: appointmentId,
                Amount: 1000m,
                PaymentType: PaymentType.Deposit,
                PaymentMethod: PaymentMethod.CardTerminal,
                PaymentStatus: PaymentTransactionStatus.Succeeded,
                Currency: "LKR",
                ProviderReference: "POS-DEP-02"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, dep2Resp.StatusCode);

        var afterDep2 = await ownerClient.GetFromJsonAsync<AppointmentDetailResponse>(detailUrl, ApiJsonOptions);
        Assert.NotNull(afterDep2);
        Assert.Equal(AppointmentPaymentStatus.PartiallyPaid, afterDep2.PaymentSummary.Status);
        Assert.Equal(6000m, afterDep2.TotalAmount.Amount);
        Assert.Equal(2500m, afterDep2.PaymentSummary.DepositPaidAmount.Amount);
        Assert.Equal(2500m, afterDep2.PaymentSummary.GrossPaidAmount.Amount);
        Assert.Equal(3500m, afterDep2.PaymentSummary.RemainingBalance!.Amount);

        // 4. Overpayment attempt (3,500.01 > 3,500 remaining) -> rejected with 400 ValidationProblemDetails
        var overPayResp = await ownerClient.PostAsJsonAsync(
            paymentsUrl,
            new RecordPaymentRequest(
                AppointmentId: appointmentId,
                Amount: 3500.01m,
                PaymentType: PaymentType.Balance,
                PaymentMethod: PaymentMethod.Cash,
                PaymentStatus: PaymentTransactionStatus.Succeeded,
                Currency: "LKR"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, overPayResp.StatusCode);
        var overPayProblem = await overPayResp.Content.ReadFromJsonAsync<ValidationProblemDetails>(ApiJsonOptions);
        Assert.NotNull(overPayProblem);
        Assert.True(overPayProblem.Errors.ContainsKey("amount"));

        // 5. Record Balance #1 (2,000 LKR BankTransfer) -> stays partiallyPaid, remainingBalance = 1,500
        var bal1Resp = await ownerClient.PostAsJsonAsync(
            paymentsUrl,
            new RecordPaymentRequest(
                AppointmentId: appointmentId,
                Amount: 2000m,
                PaymentType: PaymentType.Balance,
                PaymentMethod: PaymentMethod.BankTransfer,
                PaymentStatus: PaymentTransactionStatus.Succeeded,
                Currency: "LKR"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, bal1Resp.StatusCode);

        // 6. Record final Balance #2 (1,500 LKR Cash) -> partiallyPaid transitions to paid with remainingBalance = 0
        var bal2Resp = await ownerClient.PostAsJsonAsync(
            paymentsUrl,
            new RecordPaymentRequest(
                AppointmentId: appointmentId,
                Amount: 1500m,
                PaymentType: PaymentType.Balance,
                PaymentMethod: PaymentMethod.Cash,
                PaymentStatus: PaymentTransactionStatus.Succeeded,
                Currency: "LKR"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, bal2Resp.StatusCode);

        var finalDetail = await ownerClient.GetFromJsonAsync<AppointmentDetailResponse>(detailUrl, ApiJsonOptions);
        Assert.NotNull(finalDetail);
        Assert.Equal(AppointmentStatus.Pending, finalDetail.Status);
        Assert.Equal(AppointmentPaymentStatus.Paid, finalDetail.PaymentSummary.Status);
        Assert.Equal(2500m, finalDetail.PaymentSummary.DepositPaidAmount.Amount);
        Assert.Equal(6000m, finalDetail.PaymentSummary.GrossPaidAmount.Amount);
        Assert.Equal(6000m, finalDetail.PaymentSummary.NetPaidAmount.Amount);
        Assert.NotNull(finalDetail.PaymentSummary.RemainingBalance);
        Assert.Equal(0m, finalDetail.PaymentSummary.RemainingBalance.Amount);
        Assert.Equal(4, finalDetail.PaymentSummary.Payments.Count);

        // 7. Any further payment after full settlement is rejected with 400
        var extraPayResp = await ownerClient.PostAsJsonAsync(
            paymentsUrl,
            new RecordPaymentRequest(
                AppointmentId: appointmentId,
                Amount: 1.00m,
                PaymentType: PaymentType.Balance,
                PaymentMethod: PaymentMethod.Cash),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, extraPayResp.StatusCode);
    }

    private async Task<Guid> SeedAppointmentWithSnapshotAsync(
        Guid businessId,
        decimal totalAmount)
    {
        return await _fixture.ExecuteDbContextAsync(async db =>
        {
            var now = DateTimeOffset.UtcNow;
            var customerId = Guid.NewGuid();
            var serviceId = Guid.NewGuid();
            var staffId = Guid.NewGuid();
            var appointmentId = Guid.NewGuid();
            var startAt = now.AddDays(3);
            var endAt = startAt.AddHours(1);

            var customer = new BusinessCustomer
            {
                Id = customerId,
                BusinessId = businessId,
                FullName = "Dilshan Guest",
                Email = $"dilshan-{customerId:N}@olgax.test",
                NormalizedEmail = $"dilshan-{customerId:N}@olgax.test",
                CreatedAt = now,
                UpdatedAt = now
            };

            var service = new Service
            {
                Id = serviceId,
                BusinessId = businessId,
                Name = "Full Spa Package",
                DurationMinutes = 60,
                Price = totalAmount,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            };

            var staff = new StaffMember
            {
                Id = staffId,
                BusinessId = businessId,
                FullName = "Nadia Therapist",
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

            var segment = new AppointmentService
            {
                Id = Guid.NewGuid(),
                BusinessId = businessId,
                AppointmentId = appointmentId,
                ServiceId = serviceId,
                StaffMemberId = staffId,
                SequenceOrder = 1,
                ServiceNameSnapshot = service.Name,
                DurationMinutesSnapshot = 60,
                UnitPriceSnapshot = totalAmount,
                StartAt = startAt,
                EndAt = endAt
            };

            db.AddRange(customer, service, staff, appointment, segment);
            await db.SaveChangesAsync();

            return appointmentId;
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
