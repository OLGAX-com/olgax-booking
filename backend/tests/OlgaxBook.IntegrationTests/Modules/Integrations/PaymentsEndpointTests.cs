using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.Common.Contracts;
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
public sealed class PaymentsEndpointTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();

    private readonly PostgresTestFixture _fixture;

    public PaymentsEndpointTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task RecordAndListPayments_OwnerAndAdminSucceed_PreservesAppointmentStatusAndCamelCaseMoneyContract()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("pay-owner@olgax.test");
        var (adminClient, adminUserId) = await CreateAuthenticatedUserClientAsync("pay-admin@olgax.test");

        var business = await CreateBusinessAsync(ownerClient, "Colombo Glow Spa", "colombo-glow-spa");
        await AddMembershipAsync(business.Id, adminUserId, BusinessRole.Admin);

        var appointmentId = await SeedAppointmentAsync(
            business.Id,
            totalAmount: 5000m,
            status: AppointmentStatus.Pending);

        // 1. Owner records a 2,000 LKR cash deposit
        var depositResponse = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/payments",
            new
            {
                appointmentId,
                amount = 2000.00m,
                currency = "LKR",
                paymentType = "deposit",
                paymentMethod = "cash",
                paymentStatus = "succeeded",
                notes = "  Front-desk cash deposit  ",
                providerReference = "CASH-001"
            });

        Assert.Equal(HttpStatusCode.Created, depositResponse.StatusCode);
        Assert.NotNull(depositResponse.Headers.Location);

        var rawDepositJson = await depositResponse.Content.ReadAsStringAsync();
        using (var doc = JsonDocument.Parse(rawDepositJson))
        {
            var root = doc.RootElement;
            Assert.Equal("deposit", root.GetProperty("paymentType").GetString());
            Assert.Equal("cash", root.GetProperty("paymentMethod").GetString());
            Assert.Equal("succeeded", root.GetProperty("paymentStatus").GetString());
            Assert.Equal(2000.00m, root.GetProperty("amount").GetProperty("amount").GetDecimal());
            Assert.Equal("LKR", root.GetProperty("amount").GetProperty("currency").GetString());
        }

        var deposit = JsonSerializer.Deserialize<PaymentResponse>(rawDepositJson, ApiJsonOptions);
        Assert.NotNull(deposit);
        Assert.Equal("Front-desk cash deposit", deposit.Notes);
        Assert.Equal("CASH-001", deposit.ProviderReference);
        Assert.NotNull(deposit.PaidAtUtc);

        // 2. Admin records the remaining 3,000 LKR balance via card terminal
        var balanceResponse = await adminClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/payments",
            new RecordPaymentRequest(
                AppointmentId: appointmentId,
                Amount: 3000.00m,
                PaymentType: PaymentType.Balance,
                PaymentMethod: PaymentMethod.CardTerminal,
                PaymentStatus: PaymentTransactionStatus.Succeeded,
                Currency: "LKR",
                ProviderReference: "POS-9988"),
            ApiJsonOptions);

        Assert.Equal(HttpStatusCode.Created, balanceResponse.StatusCode);

        // 3. Appointment.Status MUST remain Pending (never mutated silently by payment recording!)
        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var appointment = await db.Appointments
                .AsNoTracking()
                .SingleAsync(a => a.Id == appointmentId);

            Assert.Equal(AppointmentStatus.Pending, appointment.Status);
        });

        // 4. List & filter payments as Admin
        var allPage = await adminClient.GetFromJsonAsync<PagedResponse<PaymentResponse>>(
            $"/api/v1/businesses/{business.Id}/payments?appointmentId={appointmentId}&sortBy=amount&sortDirection=asc",
            ApiJsonOptions);

        Assert.NotNull(allPage);
        Assert.Equal(2, allPage.TotalCount);
        Assert.Equal([2000m, 3000m], allPage.Items.Select(i => i.Amount.Amount).ToArray());

        var filteredByMethod = await ownerClient.GetFromJsonAsync<PagedResponse<PaymentResponse>>(
            $"/api/v1/businesses/{business.Id}/payments?paymentMethod=cardTerminal&paymentType=balance&paymentStatus=succeeded",
            ApiJsonOptions);

        Assert.NotNull(filteredByMethod);
        var single = Assert.Single(filteredByMethod.Items);
        Assert.Equal(PaymentMethod.CardTerminal, single.PaymentMethod);

        // 5. GetById matches Location
        var fetchedById = await ownerClient.GetFromJsonAsync<PaymentResponse>(
            $"/api/v1/businesses/{business.Id}/payments/{deposit.Id}",
            ApiJsonOptions);
        Assert.NotNull(fetchedById);
        Assert.Equal(deposit.Id, fetchedById.Id);
    }

    [Fact]
    public async Task PaymentsEndpoints_EnforceD2Authorization_RejectingUnauthenticatedNonMemberAndStaff()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("pay-auth-owner@olgax.test");
        var (staffClient, staffUserId) = await CreateAuthenticatedUserClientAsync("pay-auth-staff@olgax.test");
        var (outsiderClient, _) = await CreateAuthenticatedUserClientAsync("pay-auth-outsider@olgax.test");
        using var anonClient = _fixture.Factory.CreateClient();

        var business = await CreateBusinessAsync(ownerClient, "Auth Check Salon", "auth-check-salon");
        await AddMembershipAsync(business.Id, staffUserId, BusinessRole.Staff);
        var appointmentId = await SeedAppointmentAsync(business.Id, totalAmount: 3000m);

        var payload = new RecordPaymentRequest(
            AppointmentId: appointmentId,
            Amount: 1000m,
            PaymentType: PaymentType.Deposit,
            PaymentMethod: PaymentMethod.Cash);

        // Unauthenticated -> 401
        var anonPost = await anonClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/payments",
            payload,
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Unauthorized, anonPost.StatusCode);

        // Non-member -> 403
        var outsiderPost = await outsiderClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/payments",
            payload,
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, outsiderPost.StatusCode);

        // Staff member -> 403 on BOTH POST and GET (per D2 & M4-F04 AC #1)
        var staffPost = await staffClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/payments",
            payload,
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, staffPost.StatusCode);

        var staffGet = await staffClient.GetAsync(
            $"/api/v1/businesses/{business.Id}/payments");
        Assert.Equal(HttpStatusCode.Forbidden, staffGet.StatusCode);
    }

    [Fact]
    public async Task RecordAndGetPayment_CrossBusinessAppointmentOrPayment_Returns404WithoutLeaking()
    {
        var (ownerAClient, _) = await CreateAuthenticatedUserClientAsync("pay-tenanta@olgax.test");
        var (ownerBClient, _) = await CreateAuthenticatedUserClientAsync("pay-tenantb@olgax.test");

        var businessA = await CreateBusinessAsync(ownerAClient, "Tenant A Studio", "tenant-a-studio");
        var businessB = await CreateBusinessAsync(ownerBClient, "Tenant B Studio", "tenant-b-studio");

        var appointmentInB = await SeedAppointmentAsync(businessB.Id, totalAmount: 4000m);

        // Business A attempting to record payment against Business B's AppointmentId -> 404 Not Found
        var crossTenantPost = await ownerAClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessA.Id}/payments",
            new RecordPaymentRequest(
                AppointmentId: appointmentInB,
                Amount: 1000m,
                PaymentType: PaymentType.Deposit,
                PaymentMethod: PaymentMethod.Cash,
                Currency: "LKR"),
            ApiJsonOptions);

        Assert.Equal(HttpStatusCode.NotFound, crossTenantPost.StatusCode);

        // Unknown AppointmentId -> 404 Not Found
        var unknownPost = await ownerAClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessA.Id}/payments",
            new RecordPaymentRequest(
                AppointmentId: Guid.NewGuid(),
                Amount: 1000m,
                PaymentType: PaymentType.Deposit,
                PaymentMethod: PaymentMethod.Cash,
                Currency: "LKR"),
            ApiJsonOptions);

        Assert.Equal(HttpStatusCode.NotFound, unknownPost.StatusCode);

        // Record legitimate payment in Business B, ensure Business A cannot see it via GET list or GET by ID
        var createdInBResp = await ownerBClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessB.Id}/payments",
            new RecordPaymentRequest(
                AppointmentId: appointmentInB,
                Amount: 1500m,
                PaymentType: PaymentType.Deposit,
                PaymentMethod: PaymentMethod.Cash),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, createdInBResp.StatusCode);
        var paymentInB = await createdInBResp.Content.ReadFromJsonAsync<PaymentResponse>(ApiJsonOptions);
        Assert.NotNull(paymentInB);

        var listInA = await ownerAClient.GetFromJsonAsync<PagedResponse<PaymentResponse>>(
            $"/api/v1/businesses/{businessA.Id}/payments",
            ApiJsonOptions);
        Assert.NotNull(listInA);
        Assert.Empty(listInA.Items);

        var getForeignIdInA = await ownerAClient.GetAsync(
            $"/api/v1/businesses/{businessA.Id}/payments/{paymentInB.Id}");
        Assert.Equal(HttpStatusCode.NotFound, getForeignIdInA.StatusCode);
    }

    [Fact]
    public async Task RecordPayment_RejectsNonPositiveAmountCurrencyMismatchAndQ15OverpaymentWith400()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("pay-val@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Validation Salon", "validation-salon");
        var appointmentId = await SeedAppointmentAsync(business.Id, totalAmount: 4000m);

        // 1. Non-positive amount (0 and negative) -> 400 ValidationProblemDetails
        foreach (var badAmount in new[] { 0m, -150m })
        {
            var resp = await ownerClient.PostAsJsonAsync(
                $"/api/v1/businesses/{business.Id}/payments",
                new RecordPaymentRequest(
                    AppointmentId: appointmentId,
                    Amount: badAmount,
                    PaymentType: PaymentType.Deposit,
                    PaymentMethod: PaymentMethod.Cash,
                    Currency: "LKR"),
                ApiJsonOptions);

            Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
            var problem = await resp.Content.ReadFromJsonAsync<ValidationProblemDetails>(ApiJsonOptions);
            Assert.NotNull(problem);
            Assert.True(problem.Errors.ContainsKey("amount"));
        }

        // 2. Currency mismatch ("USD") -> 400 ValidationProblemDetails
        var badCurrencyResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/payments",
            new RecordPaymentRequest(
                AppointmentId: appointmentId,
                Amount: 1000m,
                PaymentType: PaymentType.Deposit,
                PaymentMethod: PaymentMethod.Cash,
                Currency: "USD"),
            ApiJsonOptions);

        Assert.Equal(HttpStatusCode.BadRequest, badCurrencyResp.StatusCode);
        var currencyProblem = await badCurrencyResp.Content.ReadFromJsonAsync<ValidationProblemDetails>(ApiJsonOptions);
        Assert.NotNull(currencyProblem);
        Assert.True(currencyProblem.Errors.ContainsKey("currency"));

        // 3. Q15 reservation: Pending payment of 2,500 reserves capacity; Failed payment of 4,000 does NOT
        var pendingResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/payments",
            new RecordPaymentRequest(
                AppointmentId: appointmentId,
                Amount: 2500m,
                PaymentType: PaymentType.Deposit,
                PaymentMethod: PaymentMethod.BankTransfer,
                PaymentStatus: PaymentTransactionStatus.Pending),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, pendingResp.StatusCode);
        var pendingPayment = await pendingResp.Content.ReadFromJsonAsync<PaymentResponse>(ApiJsonOptions);
        Assert.NotNull(pendingPayment);
        Assert.Null(pendingPayment.PaidAtUtc);

        var failedResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/payments",
            new RecordPaymentRequest(
                AppointmentId: appointmentId,
                Amount: 4000m,
                PaymentType: PaymentType.Full,
                PaymentMethod: PaymentMethod.CardTerminal,
                PaymentStatus: PaymentTransactionStatus.Failed),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, failedResp.StatusCode);

        // Attempting 2,000 more (2,500 pending + 2,000 > 4,000 total) -> 400 Bad Request
        var overPayResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/payments",
            new RecordPaymentRequest(
                AppointmentId: appointmentId,
                Amount: 2000m,
                PaymentType: PaymentType.Balance,
                PaymentMethod: PaymentMethod.Cash,
                PaymentStatus: PaymentTransactionStatus.Succeeded),
            ApiJsonOptions);

        Assert.Equal(HttpStatusCode.BadRequest, overPayResp.StatusCode);

        // Succeeded payment of 1,500 (2,500 + 1,500 == 4,000) succeeds; then a Pending refund does NOT free capacity, whereas a Succeeded refund DOES
        var exactBalanceResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/payments",
            new RecordPaymentRequest(
                AppointmentId: appointmentId,
                Amount: 1500m,
                PaymentType: PaymentType.Balance,
                PaymentMethod: PaymentMethod.Cash,
                PaymentStatus: PaymentTransactionStatus.Succeeded),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, exactBalanceResp.StatusCode);
        var succeededBalance = await exactBalanceResp.Content.ReadFromJsonAsync<PaymentResponse>(ApiJsonOptions);
        Assert.NotNull(succeededBalance);

        // Seed a Pending refund of 500 -> Q15 rule 2 says pending refunds do NOT free payable capacity
        var refundId = Guid.NewGuid();
        await _fixture.ExecuteDbContextAsync(async db =>
        {
            db.Refunds.Add(new Refund
            {
                Id = refundId,
                BusinessId = business.Id,
                PaymentId = succeededBalance.Id,
                Amount = 500m,
                Reason = "Pending refund test",
                Status = RefundStatus.Pending
            });
            await db.SaveChangesAsync();
        });

        var blockedByPendingRefund = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/payments",
            new RecordPaymentRequest(
                AppointmentId: appointmentId,
                Amount: 500m,
                PaymentType: PaymentType.Balance,
                PaymentMethod: PaymentMethod.Cash),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, blockedByPendingRefund.StatusCode);

        // Mark refund Succeeded -> frees 500 payable capacity
        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var refund = await db.Refunds.SingleAsync(r => r.Id == refundId);
            refund.Status = RefundStatus.Succeeded;
            await db.SaveChangesAsync();
        });

        var allowedAfterSucceededRefund = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/payments",
            new RecordPaymentRequest(
                AppointmentId: appointmentId,
                Amount: 500m,
                PaymentType: PaymentType.Balance,
                PaymentMethod: PaymentMethod.Cash),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, allowedAfterSucceededRefund.StatusCode);
    }

    [Fact]
    public async Task RecordPayment_ConcurrentRequestsExceedingTotal_SerializesUnderForUpdateAndPreventsOverpayment()
    {
        var (ownerClient1, ownerUserId) = await CreateAuthenticatedUserClientAsync("pay-race@olgax.test");
        using var ownerClient2 = TestAuthHelper.CreateAuthenticatedClient(_fixture.Factory, ownerUserId, "pay-race@olgax.test");

        var business = await CreateBusinessAsync(ownerClient1, "Concurrency Spa", "concurrency-spa");
        var appointmentId = await SeedAppointmentAsync(business.Id, totalAmount: 5000m);

        var requestA = new RecordPaymentRequest(
            AppointmentId: appointmentId,
            Amount: 3000m,
            PaymentType: PaymentType.Deposit,
            PaymentMethod: PaymentMethod.Cash);

        var requestB = new RecordPaymentRequest(
            AppointmentId: appointmentId,
            Amount: 3000m,
            PaymentType: PaymentType.Deposit,
            PaymentMethod: PaymentMethod.CardTerminal);

        var responses = await Task.WhenAll(
            ownerClient1.PostAsJsonAsync($"/api/v1/businesses/{business.Id}/payments", requestA, ApiJsonOptions),
            ownerClient2.PostAsJsonAsync($"/api/v1/businesses/{business.Id}/payments", requestB, ApiJsonOptions));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.BadRequest);

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var persistedTotal = await db.Payments
                .AsNoTracking()
                .Where(p => p.AppointmentId == appointmentId && p.PaymentStatus == PaymentTransactionStatus.Succeeded)
                .SumAsync(p => p.Amount);

            Assert.Equal(3000m, persistedTotal);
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

    private async Task<Guid> SeedAppointmentAsync(
        Guid businessId,
        decimal totalAmount,
        AppointmentStatus status = AppointmentStatus.Pending)
    {
        return await _fixture.ExecuteDbContextAsync(async db =>
        {
            var now = DateTimeOffset.UtcNow;
            var customerId = Guid.NewGuid();
            var appointmentId = Guid.NewGuid();

            var customer = new BusinessCustomer
            {
                Id = customerId,
                BusinessId = businessId,
                FullName = "Kasun Customer",
                Email = $"cust-{customerId:N}@olgax.test",
                NormalizedEmail = $"cust-{customerId:N}@olgax.test",
                CreatedAt = now,
                UpdatedAt = now
            };

            var appointment = new Appointment
            {
                Id = appointmentId,
                BusinessId = businessId,
                BusinessCustomerId = customerId,
                StartAt = now.AddDays(2),
                EndAt = now.AddDays(2).AddHours(1),
                Status = status,
                CancelledAt = status == AppointmentStatus.Cancelled ? now : null,
                BookingSource = BookingSource.PublicBooking,
                Currency = "LKR",
                TotalAmount = totalAmount,
                CreatedAt = now,
                UpdatedAt = now
            };

            db.AddRange(customer, appointment);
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
