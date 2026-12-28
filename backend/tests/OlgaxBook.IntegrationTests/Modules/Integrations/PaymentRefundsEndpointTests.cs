using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using OlgaxBook.Application.BusinessManagement.AuditLogs.Contracts;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Events;
using OlgaxBook.Application.Modules.Integrations.Payments;
using OlgaxBook.Application.Modules.Integrations.Refunds;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Domain.Modules.Booking.Entities;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.Integrations;

/// <summary>
/// Real PostgreSQL HTTP integration tests for <c>POST /api/v1/businesses/{businessId}/payments/{paymentId}/refund</c>
/// (<c>M4-F06</c> / <c>T-M4F06-1</c>), covering <c>D2</c> RBAC, <c>D8</c> tenant isolation,
/// <c>D9</c> row-locked refundable cap &amp; multi-partial history, aggregate <c>refunded</c> status
/// omitting <c>remainingBalance</c>, and <c>M5-F06</c> + <c>SF-06</c> audit emission.
/// </summary>
[Collection(PostgresTestCollection.Name)]
public sealed class PaymentRefundsEndpointTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();

    private readonly PostgresTestFixture _fixture;

    public PaymentRefundsEndpointTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task RecordRefund_OwnerAndAdminMultiPartialToFullRefund_SetsAggregateRefundedOmitsRemainingBalanceAndEmitsAudit()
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

        var (ownerClient, ownerUserId) = await CreateAuthenticatedUserClientAsync(factory, "ref-owner@olgax.test");
        var (adminClient, adminUserId) = await CreateAuthenticatedUserClientAsync(factory, "ref-admin@olgax.test");

        var business = await CreateBusinessAsync(ownerClient, "Colombo Refund Studio", "colombo-refund-studio");
        await AddMembershipAsync(business.Id, adminUserId, BusinessRole.Admin);

        var appointmentId = await SeedAppointmentAsync(
            business.Id,
            totalAmount: 5000m,
            status: AppointmentStatus.Confirmed);

        var payment = await RecordPaymentAsync(
            ownerClient,
            business.Id,
            new RecordPaymentRequest(
                AppointmentId: appointmentId,
                Amount: 5000m,
                PaymentType: PaymentType.Full,
                PaymentMethod: PaymentMethod.CardTerminal,
                PaymentStatus: PaymentTransactionStatus.Succeeded,
                Currency: "LKR"));

        var refundUrl = $"/api/v1/businesses/{business.Id}/payments/{payment.Id}/refund";
        var summaryUrl = $"/api/v1/businesses/{business.Id}/appointments/{appointmentId}/payment-summary";

        // 1. Owner records partial refund #1 (2,000 LKR, status omitted -> defaults to succeeded)
        var partialResp = await ownerClient.PostAsJsonAsync(
            refundUrl,
            new { amount = 2000.00m, reason = "  Service downgrade adjustment  " });

        Assert.Equal(HttpStatusCode.Created, partialResp.StatusCode);
        var rawPartialJson = await partialResp.Content.ReadAsStringAsync();
        using (var doc = JsonDocument.Parse(rawPartialJson))
        {
            Assert.Equal("succeeded", doc.RootElement.GetProperty("status").GetString());
            Assert.Equal(2000.00m, doc.RootElement.GetProperty("amount").GetProperty("amount").GetDecimal());
            Assert.Equal("LKR", doc.RootElement.GetProperty("amount").GetProperty("currency").GetString());
        }

        var partialRefund = JsonSerializer.Deserialize<RefundResponse>(rawPartialJson, ApiJsonOptions);
        Assert.NotNull(partialRefund);
        Assert.Equal("Service downgrade adjustment", partialRefund.Reason);

        var afterPartialSummary = await ownerClient.GetFromJsonAsync<AppointmentPaymentSummaryResponse>(
            summaryUrl,
            ApiJsonOptions);
        Assert.NotNull(afterPartialSummary);
        Assert.Equal(AppointmentPaymentStatus.PartiallyRefunded, afterPartialSummary.Status);
        Assert.Equal(2000m, afterPartialSummary.RefundedAmount.Amount);
        Assert.Equal(3000m, afterPartialSummary.NetPaidAmount.Amount);
        Assert.NotNull(afterPartialSummary.RemainingBalance);
        Assert.Equal(2000m, afterPartialSummary.RemainingBalance!.Amount);

        // 2. Admin records remaining refund #2 (3,000 LKR, nullable reason omitted)
        var finalResp = await adminClient.PostAsJsonAsync(
            refundUrl,
            new CreateRefundRequest(Amount: 3000.00m, Status: RefundStatus.Succeeded, Reason: null),
            ApiJsonOptions);

        Assert.Equal(HttpStatusCode.Created, finalResp.StatusCode);
        var finalRefund = await finalResp.Content.ReadFromJsonAsync<RefundResponse>(ApiJsonOptions);
        Assert.NotNull(finalRefund);
        Assert.Null(finalRefund.Reason);

        // 3. Full refund sets aggregate status = "refunded" and OMITS remainingBalance in JSON
        var rawFullRefundSummaryJson = await ownerClient.GetStringAsync(summaryUrl);
        using (var doc = JsonDocument.Parse(rawFullRefundSummaryJson))
        {
            Assert.Equal("refunded", doc.RootElement.GetProperty("status").GetString());
            Assert.Equal(5000m, doc.RootElement.GetProperty("refundedAmount").GetProperty("amount").GetDecimal());
            Assert.Equal(0m, doc.RootElement.GetProperty("netPaidAmount").GetProperty("amount").GetDecimal());
            Assert.False(
                doc.RootElement.TryGetProperty("remainingBalance", out _),
                "remainingBalance must be omitted from JSON when fully refunded.");
            Assert.Equal(2, doc.RootElement.GetProperty("refunds").GetArrayLength());
        }

        // 4. Appointment.Status and parent Payment.PaymentStatus remain untouched
        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var appointment = await db.Appointments.AsNoTracking().SingleAsync(a => a.Id == appointmentId);
            Assert.Equal(AppointmentStatus.Confirmed, appointment.Status);

            var persistedPayment = await db.Payments.AsNoTracking().SingleAsync(p => p.Id == payment.Id);
            Assert.Equal(PaymentTransactionStatus.Succeeded, persistedPayment.PaymentStatus);

            var persistedRefunds = await db.Refunds
                .AsNoTracking()
                .Where(r => r.PaymentId == payment.Id)
                .ToListAsync();
            Assert.Equal(2, persistedRefunds.Count);
        });

        // 5. Both SF-06 BusinessAuditEvent and M5-F06 BusinessAuditLog entries are recorded
        var emittedEvents = auditSink.ToArray();
        Assert.Contains(emittedEvents, e =>
            e.BusinessId == business.Id &&
            e.ActorUserId == ownerUserId &&
            e.Action == "Refunded" &&
            e.EntityType == "Refund" &&
            e.EntityId == partialRefund.Id);
        Assert.Contains(emittedEvents, e =>
            e.BusinessId == business.Id &&
            e.ActorUserId == adminUserId &&
            e.Action == "Refunded" &&
            e.EntityType == "Refund" &&
            e.EntityId == finalRefund.Id);

        var auditLogsPage = await ownerClient.GetFromJsonAsync<PagedResponse<BusinessAuditLogItemDto>>(
            $"/api/v1/businesses/{business.Id}/audit-logs?entityType=Refund",
            ApiJsonOptions);
        Assert.NotNull(auditLogsPage);
        Assert.Equal(2, auditLogsPage.TotalCount);
        Assert.All(auditLogsPage.Items, item =>
        {
            Assert.Equal("Refunded", item.Action);
            Assert.Equal("Refund", item.EntityType);
        });
    }

    [Fact]
    public async Task RecordRefund_EnforcesD2RbacAndD8CrossBusinessIsolation()
    {
        var (ownerAClient, _) = await CreateAuthenticatedUserClientAsync(_fixture.Factory, "ref-rbac-ownera@olgax.test");
        var (ownerBClient, _) = await CreateAuthenticatedUserClientAsync(_fixture.Factory, "ref-rbac-ownerb@olgax.test");
        var (staffClient, staffUserId) = await CreateAuthenticatedUserClientAsync(_fixture.Factory, "ref-rbac-staff@olgax.test");
        using var anonClient = _fixture.Factory.CreateClient();

        var businessA = await CreateBusinessAsync(ownerAClient, "Refund Biz A", "refund-biz-a");
        var businessB = await CreateBusinessAsync(ownerBClient, "Refund Biz B", "refund-biz-b");
        await AddMembershipAsync(businessA.Id, staffUserId, BusinessRole.Staff);

        var apptA = await SeedAppointmentAsync(businessA.Id, totalAmount: 3000m);
        var paymentA = await RecordPaymentAsync(
            ownerAClient,
            businessA.Id,
            new RecordPaymentRequest(apptA, 3000m, PaymentType.Full, PaymentMethod.Cash));

        var apptB = await SeedAppointmentAsync(businessB.Id, totalAmount: 4000m);
        var paymentB = await RecordPaymentAsync(
            ownerBClient,
            businessB.Id,
            new RecordPaymentRequest(apptB, 4000m, PaymentType.Full, PaymentMethod.Cash));

        var payload = new CreateRefundRequest(Amount: 500m, Reason: "RBAC probe");

        // 1. Anonymous -> 401 Unauthorized
        var anonResp = await anonClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessA.Id}/payments/{paymentA.Id}/refund",
            payload,
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Unauthorized, anonResp.StatusCode);

        // 2. Non-member (Owner of Business B calling Business A) -> 403 Forbidden
        var outsiderResp = await ownerBClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessA.Id}/payments/{paymentA.Id}/refund",
            payload,
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, outsiderResp.StatusCode);

        // 3. Staff member of Business A -> 403 Forbidden (D2: Staff cannot process refunds)
        var staffResp = await staffClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessA.Id}/payments/{paymentA.Id}/refund",
            payload,
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Forbidden, staffResp.StatusCode);

        // 4. Cross-business PaymentId (Owner A targeting Payment B under Business A route) -> 404 Not Found (D8)
        var crossTenantResp = await ownerAClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessA.Id}/payments/{paymentB.Id}/refund",
            payload,
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.NotFound, crossTenantResp.StatusCode);

        // 5. Unknown PaymentId -> 404 Not Found
        var unknownResp = await ownerAClient.PostAsJsonAsync(
            $"/api/v1/businesses/{businessA.Id}/payments/{Guid.NewGuid()}/refund",
            payload,
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.NotFound, unknownResp.StatusCode);
    }

    [Fact]
    public async Task RecordRefund_RejectsPendingOrFailedPaymentsWith409_AndValidatesD9RefundableCapWith400()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync(_fixture.Factory, "ref-policy@olgax.test");
        var business = await CreateBusinessAsync(ownerClient, "Policy Spa", "refund-policy-spa");
        var appointmentId = await SeedAppointmentAsync(business.Id, totalAmount: 6000m);

        var pendingPayment = await RecordPaymentAsync(
            ownerClient,
            business.Id,
            new RecordPaymentRequest(
                appointmentId,
                2000m,
                PaymentType.Deposit,
                PaymentMethod.BankTransfer,
                PaymentTransactionStatus.Pending));

        var failedPayment = await RecordPaymentAsync(
            ownerClient,
            business.Id,
            new RecordPaymentRequest(
                appointmentId,
                2000m,
                PaymentType.Deposit,
                PaymentMethod.CardTerminal,
                PaymentTransactionStatus.Failed));

        var succeededPayment = await RecordPaymentAsync(
            ownerClient,
            business.Id,
            new RecordPaymentRequest(
                appointmentId,
                4000m,
                PaymentType.Balance,
                PaymentMethod.Cash,
                PaymentTransactionStatus.Succeeded));

        // 1. Refunding Pending payment -> 409 Conflict (PAYMENT_NOT_REFUNDABLE)
        var pendingRefundResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/payments/{pendingPayment.Id}/refund",
            new CreateRefundRequest(Amount: 500m),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, pendingRefundResp.StatusCode);
        using (var doc = JsonDocument.Parse(await pendingRefundResp.Content.ReadAsStringAsync()))
        {
            Assert.Equal(RefundService.PaymentNotRefundableCode, doc.RootElement.GetProperty("code").GetString());
        }

        // 2. Refunding Failed payment -> 409 Conflict (PAYMENT_NOT_REFUNDABLE)
        var failedRefundResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/payments/{failedPayment.Id}/refund",
            new CreateRefundRequest(Amount: 500m),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Conflict, failedRefundResp.StatusCode);

        // 3. Non-positive refund amount -> 400 Bad Request
        foreach (var badAmount in new[] { 0m, -100m })
        {
            var badResp = await ownerClient.PostAsJsonAsync(
                $"/api/v1/businesses/{business.Id}/payments/{succeededPayment.Id}/refund",
                new CreateRefundRequest(Amount: badAmount),
                ApiJsonOptions);
            Assert.Equal(HttpStatusCode.BadRequest, badResp.StatusCode);
            var problem = await badResp.Content.ReadFromJsonAsync<ValidationProblemDetails>(ApiJsonOptions);
            Assert.NotNull(problem);
            Assert.True(problem.Errors.ContainsKey("amount"));
        }

        // 4. D9: Failed refund (3,500) does NOT reserve balance; Pending refund (2,500) DOES reserve balance
        var failedAttemptResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/payments/{succeededPayment.Id}/refund",
            new CreateRefundRequest(Amount: 3500m, Status: RefundStatus.Failed, Reason: "Terminal offline"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, failedAttemptResp.StatusCode);

        var pendingAttemptResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/payments/{succeededPayment.Id}/refund",
            new CreateRefundRequest(Amount: 2500m, Status: RefundStatus.Pending, Reason: "Bank transfer queued"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, pendingAttemptResp.StatusCode);

        // Pending (2,500) + Failed (3,500) do NOT reduce netPaidAmount yet (netPaid stays 4,000)
        var summaryBeforeSucceededRefund = await ownerClient.GetFromJsonAsync<AppointmentPaymentSummaryResponse>(
            $"/api/v1/businesses/{business.Id}/appointments/{appointmentId}/payment-summary",
            ApiJsonOptions);
        Assert.NotNull(summaryBeforeSucceededRefund);
        Assert.Equal(4000m, summaryBeforeSucceededRefund.NetPaidAmount.Amount);
        Assert.Equal(0m, summaryBeforeSucceededRefund.RefundedAmount.Amount);

        // Attempting 2,000 more (2,500 pending + 2,000 > 4,000 captured) -> 400 Bad Request
        var exceedCapResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/payments/{succeededPayment.Id}/refund",
            new CreateRefundRequest(Amount: 2000m, Status: RefundStatus.Succeeded),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, exceedCapResp.StatusCode);

        // Exact remaining refundable cap 1,500 (2,500 pending + 1,500 succeeded == 4,000) -> 201 Created
        var validCapResp = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/payments/{succeededPayment.Id}/refund",
            new CreateRefundRequest(Amount: 1500m, Status: RefundStatus.Succeeded),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, validCapResp.StatusCode);
    }

    [Fact]
    public async Task RecordRefund_ConcurrentRequestsExceedingCapturedPayment_SerializesUnderForUpdateAndPreventsOverRefund()
    {
        var (ownerClient1, ownerUserId) = await CreateAuthenticatedUserClientAsync(_fixture.Factory, "ref-race@olgax.test");
        using var ownerClient2 = TestAuthHelper.CreateAuthenticatedClient(_fixture.Factory, ownerUserId, "ref-race@olgax.test");

        var business = await CreateBusinessAsync(ownerClient1, "Refund Race Studio", "refund-race-studio");
        var appointmentId = await SeedAppointmentAsync(business.Id, totalAmount: 4000m);
        var payment = await RecordPaymentAsync(
            ownerClient1,
            business.Id,
            new RecordPaymentRequest(appointmentId, 4000m, PaymentType.Full, PaymentMethod.Cash));

        var refundUrl = $"/api/v1/businesses/{business.Id}/payments/{payment.Id}/refund";
        var requestA = new CreateRefundRequest(Amount: 2500m, Status: RefundStatus.Succeeded, Reason: "Concurrent A");
        var requestB = new CreateRefundRequest(Amount: 2500m, Status: RefundStatus.Succeeded, Reason: "Concurrent B");

        var responses = await Task.WhenAll(
            ownerClient1.PostAsJsonAsync(refundUrl, requestA, ApiJsonOptions),
            ownerClient2.PostAsJsonAsync(refundUrl, requestB, ApiJsonOptions));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.BadRequest);

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var persistedRefundTotal = await db.Refunds
                .AsNoTracking()
                .Where(r => r.PaymentId == payment.Id && r.Status == RefundStatus.Succeeded)
                .SumAsync(r => r.Amount);

            Assert.Equal(2500m, persistedRefundTotal);
        });
    }

    private sealed class CapturingAuditHandler(ConcurrentQueue<BusinessAuditEvent> sink)
        : IEventHandler<BusinessAuditEvent>
    {
        public Task HandleAsync(BusinessAuditEvent @event, CancellationToken cancellationToken = default)
        {
            sink.Enqueue(@event);
            return Task.CompletedTask;
        }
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
                FullName = "Refund Customer",
                Email = $"refund-{customerId:N}@olgax.test",
                NormalizedEmail = $"refund-{customerId:N}@olgax.test",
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
