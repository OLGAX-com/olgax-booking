using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using OlgaxBook.Application.BusinessManagement.Settings.Contracts;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Modules.Integrations.Checkout;
using OlgaxBook.Application.Modules.Integrations.Payments;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Domain.Modules.Booking.Entities;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.Integrations;

/// <summary>
/// Real PostgreSQL 17 HTTP integration tests for <c>T-M4P01-1</c> online customer payment / deposit
/// checkout session endpoints and HMAC-verified idempotent webhook reconciliation.
/// </summary>
[Collection(PostgresTestCollection.Name)]
public sealed class OnlineCheckoutEndpointTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();

    private readonly PostgresTestFixture _fixture;

    public OnlineCheckoutEndpointTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task OnlineCheckoutFlow_CalculatesLkrDeposit_CreatesVerifiedSession_RejectsInvalidWebhook_AndSettlesDepositThenBalanceIdempotently()
    {
        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync("chk-owner@olgax.test");
        using var publicClient = _fixture.Factory.CreateClient();

        var business = await CreateBusinessAsync(ownerClient, "Colombo Online Spa", "colombo-online-spa");

        // Enable RequireDeposit in M5-F04 business settings
        var settingsResp = await ownerClient.PutAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/settings",
            new UpdateBusinessSettingsRequest(
                BookingPolicies: new BookingPoliciesDto(
                    PublicBookingEnabled: true,
                    MinLeadTimeMinutes: 60,
                    MaxAdvanceDays: 60,
                    SlotIntervalMinutes: 30,
                    CancellationNoticeHours: 24,
                    RequireDeposit: true),
                NotificationPolicies: new NotificationPoliciesDto(
                    EmailEnabled: true,
                    SendConfirmationEmail: true,
                    SendReminderEmail: true,
                    ReminderLeadHours: 24)),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, settingsResp.StatusCode);

        var appointmentId = await SeedAppointmentAsync(
            business.Id,
            totalAmount: 5000.00m,
            status: AppointmentStatus.Confirmed);

        var checkoutUrl = $"/api/v1/public/businesses/{business.Id}/appointments/{appointmentId}/payments/checkout";

        // 1. Public overview calculates 30% deposit (1,500.00 LKR) & 5,000.00 LKR total
        var overview = await publicClient.GetFromJsonAsync<PublicCheckoutOverviewResponse>(
            checkoutUrl,
            ApiJsonOptions);
        Assert.NotNull(overview);
        Assert.True(overview.RequiresDeposit);
        Assert.Equal(5000.00m, overview.TotalAmount.Amount);
        Assert.Equal("LKR", overview.TotalAmount.Currency);
        Assert.Equal(1500.00m, overview.RequiredDepositAmount.Amount);
        Assert.Equal("LKR", overview.RequiredDepositAmount.Currency);
        Assert.Equal(AppointmentPaymentStatus.Unpaid, overview.PaymentStatus);
        Assert.Equal(2, overview.PaymentOptions.Count);
        Assert.Contains(overview.PaymentOptions, o => o.PaymentType == PaymentType.Deposit && o.Amount.Amount == 1500.00m && o.IsRecommended);
        Assert.Contains(overview.PaymentOptions, o => o.PaymentType == PaymentType.Full && o.Amount.Amount == 5000.00m);

        // 2. Create verified gateway deposit checkout session with Idempotency-Key -> 201 Created (Pending)
        using var createReq = new HttpRequestMessage(HttpMethod.Post, checkoutUrl)
        {
            Content = JsonContent.Create(new CreateCheckoutSessionRequest(PaymentType.Deposit), options: ApiJsonOptions)
        };
        createReq.Headers.Add("Idempotency-Key", "idem-deposit-001");

        var createResp = await publicClient.SendAsync(createReq);
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var session = await createResp.Content.ReadFromJsonAsync<CheckoutSessionDto>(ApiJsonOptions);
        Assert.NotNull(session);
        Assert.Equal(PaymentType.Deposit, session.PaymentType);
        Assert.Equal(PaymentTransactionStatus.Pending, session.PaymentStatus);
        Assert.Equal(PaymentCheckoutSessionStatus.Open, session.SessionStatus);
        Assert.Equal(1500.00m, session.Amount.Amount);
        Assert.Equal("LKR", session.Amount.Currency);
        Assert.False(session.IsIdempotentReplay);

        // Replaying the exact same Idempotency-Key returns 200 OK without creating a second Payment row
        using var replayReq = new HttpRequestMessage(HttpMethod.Post, checkoutUrl)
        {
            Content = JsonContent.Create(new CreateCheckoutSessionRequest(PaymentType.Deposit), options: ApiJsonOptions)
        };
        replayReq.Headers.Add("Idempotency-Key", "idem-deposit-001");

        var replayResp = await publicClient.SendAsync(replayReq);
        Assert.Equal(HttpStatusCode.OK, replayResp.StatusCode);
        var replayedSession = await replayResp.Content.ReadFromJsonAsync<CheckoutSessionDto>(ApiJsonOptions);
        Assert.NotNull(replayedSession);
        Assert.True(replayedSession.IsIdempotentReplay);
        Assert.Equal(session.SessionId, replayedSession.SessionId);
        Assert.Equal(session.PaymentId, replayedSession.PaymentId);

        // Client GET polling alone never marks payment Succeeded before webhook verification
        var polledBeforeWebhook = await publicClient.GetFromJsonAsync<CheckoutSessionDto>(
            $"{checkoutUrl}/{session.SessionId}",
            ApiJsonOptions);
        Assert.NotNull(polledBeforeWebhook);
        Assert.Equal(PaymentTransactionStatus.Pending, polledBeforeWebhook.PaymentStatus);

        // 3. Unsigned or tampered webhook signature -> 401 Unauthorized
        IPaymentGatewayAdapter adapter;
        using (var scope = _fixture.Factory.Services.CreateScope())
        {
            adapter = scope.ServiceProvider.GetRequiredService<IPaymentGatewayAdapter>();
        }

        var signedWebhook = adapter.CreateSignedWebhookPayload(
            providerEventId: "evt_lkr_deposit_001",
            outcome: GatewayWebhookOutcome.Succeeded,
            providerSessionId: session.ProviderSessionId,
            businessId: business.Id,
            appointmentId: appointmentId,
            amount: 1500.00m,
            currency: "LKR",
            occurredAtUtc: DateTimeOffset.UtcNow);

        using (var invalidSigReq = new HttpRequestMessage(
                   HttpMethod.Post,
                   $"/api/v1/webhooks/payments/{signedWebhook.Provider}")
               {
                   Content = new StringContent(signedWebhook.RawPayload, Encoding.UTF8, "application/json")
               })
        {
            invalidSigReq.Headers.Add("X-Olgax-Signature", "sha256=0000000000000000000000000000000000000000000000000000000000000000");
            var invalidSigResp = await publicClient.SendAsync(invalidSigReq);
            Assert.Equal(HttpStatusCode.Unauthorized, invalidSigResp.StatusCode);
        }

        // 4. Valid HMAC-SHA256 webhook settles Pending -> Succeeded, and duplicate replay is idempotent
        for (var delivery = 1; delivery <= 2; delivery++)
        {
            using var webhookReq = new HttpRequestMessage(
                HttpMethod.Post,
                $"/api/v1/webhooks/payments/{signedWebhook.Provider}")
            {
                Content = new StringContent(signedWebhook.RawPayload, Encoding.UTF8, "application/json")
            };
            webhookReq.Headers.Add("X-Olgax-Signature", signedWebhook.SignatureHeader);

            var webhookResp = await publicClient.SendAsync(webhookReq);
            Assert.Equal(HttpStatusCode.OK, webhookResp.StatusCode);

            var webhookBody = await webhookResp.Content.ReadFromJsonAsync<WebhookProcessResultResponse>(ApiJsonOptions);
            Assert.NotNull(webhookBody);
            Assert.Equal(delivery == 2, webhookBody.IsDuplicateReplay);
            Assert.Equal(PaymentTransactionStatus.Succeeded, webhookBody.PaymentStatus);
        }

        // Aggregate summary is now partiallyPaid (1,500 paid, 3,500 remaining) and Appointment.Status is untouched
        var afterDepositSummary = await ownerClient.GetFromJsonAsync<AppointmentPaymentSummaryResponse>(
            $"/api/v1/businesses/{business.Id}/appointments/{appointmentId}/payment-summary",
            ApiJsonOptions);
        Assert.NotNull(afterDepositSummary);
        Assert.Equal(AppointmentPaymentStatus.PartiallyPaid, afterDepositSummary.Status);
        Assert.Equal(1500.00m, afterDepositSummary.PaidAmount.Amount);
        Assert.Equal(1500.00m, afterDepositSummary.DepositPaidAmount.Amount);
        Assert.NotNull(afterDepositSummary.RemainingBalance);
        Assert.Equal(3500.00m, afterDepositSummary.RemainingBalance!.Amount);

        // 5. Customer settles remaining 3,500.00 LKR balance via online checkout + sandbox webhook completion
        var balanceOverview = await publicClient.GetFromJsonAsync<PublicCheckoutOverviewResponse>(
            checkoutUrl,
            ApiJsonOptions);
        Assert.NotNull(balanceOverview);
        var balanceOption = Assert.Single(balanceOverview.PaymentOptions);
        Assert.Equal(PaymentType.Balance, balanceOption.PaymentType);
        Assert.Equal(3500.00m, balanceOption.Amount.Amount);

        var balanceCreateResp = await publicClient.PostAsJsonAsync(
            checkoutUrl,
            new CreateCheckoutSessionRequest(PaymentType.Balance, IdempotencyKey: "idem-balance-002"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, balanceCreateResp.StatusCode);
        var balanceSession = await balanceCreateResp.Content.ReadFromJsonAsync<CheckoutSessionDto>(ApiJsonOptions);
        Assert.NotNull(balanceSession);
        Assert.NotNull(balanceSession.ClientToken);

        var sandboxCompleteResp = await publicClient.PostAsJsonAsync(
            $"{checkoutUrl}/{balanceSession.SessionId}/complete-sandbox",
            new CompleteSandboxCheckoutRequest("succeeded", balanceSession.ClientToken, "4242"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, sandboxCompleteResp.StatusCode);
        var completedBalance = await sandboxCompleteResp.Content.ReadFromJsonAsync<CheckoutSessionDto>(ApiJsonOptions);
        Assert.NotNull(completedBalance);
        Assert.Equal(PaymentTransactionStatus.Succeeded, completedBalance.PaymentStatus);

        // Workspace payments list filters onlineGateway payments cleanly
        var onlinePaymentsList = await ownerClient.GetFromJsonAsync<PagedResponse<PaymentResponse>>(
            $"/api/v1/businesses/{business.Id}/payments?paymentMethod=onlineGateway",
            ApiJsonOptions);
        Assert.NotNull(onlinePaymentsList);
        Assert.Equal(2, onlinePaymentsList.TotalCount);
        Assert.All(onlinePaymentsList.Items, item => Assert.Equal(PaymentMethod.OnlineGateway, item.PaymentMethod));

        // Manual payment endpoint still rejects onlineGateway method with 400
        var manualOnlineAttempt = await ownerClient.PostAsJsonAsync(
            $"/api/v1/businesses/{business.Id}/payments",
            new RecordPaymentRequest(appointmentId, 100m, PaymentType.Balance, PaymentMethod.OnlineGateway),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.BadRequest, manualOnlineAttempt.StatusCode);

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var appt = await db.Appointments.AsNoTracking().SingleAsync(a => a.Id == appointmentId);
            Assert.Equal(AppointmentStatus.Confirmed, appt.Status);

            var webhookCount = await db.WebhookEvents.CountAsync(w => w.BusinessId == business.Id);
            Assert.Equal(2, webhookCount);
        });
    }

    [Fact]
    public async Task OnlineCheckout_EnforcesCrossBusiness404_FailedAttemptRetry_AndConcurrentWebhookIdempotency()
    {
        var (ownerAClient, _) = await CreateAuthenticatedUserClientAsync("chk-race-a@olgax.test");
        var (ownerBClient, _) = await CreateAuthenticatedUserClientAsync("chk-race-b@olgax.test");
        using var publicClient = _fixture.Factory.CreateClient();

        var businessA = await CreateBusinessAsync(ownerAClient, "Checkout Biz A", "checkout-biz-a");
        var businessB = await CreateBusinessAsync(ownerBClient, "Checkout Biz B", "checkout-biz-b");

        var appointmentA = await SeedAppointmentAsync(businessA.Id, totalAmount: 4000.00m);

        // 1. Cross-business appointment route -> 404 Not Found (D8)
        var crossGet = await publicClient.GetAsync(
            $"/api/v1/public/businesses/{businessB.Id}/appointments/{appointmentA}/payments/checkout");
        Assert.Equal(HttpStatusCode.NotFound, crossGet.StatusCode);

        var crossPost = await publicClient.PostAsJsonAsync(
            $"/api/v1/public/businesses/{businessB.Id}/appointments/{appointmentA}/payments/checkout",
            new CreateCheckoutSessionRequest(PaymentType.Full),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.NotFound, crossPost.StatusCode);

        // 2. Failed card attempt marks payment Failed and releases Q15 reservation for full retry
        var checkoutUrlA = $"/api/v1/public/businesses/{businessA.Id}/appointments/{appointmentA}/payments/checkout";
        var attempt1Resp = await publicClient.PostAsJsonAsync(
            checkoutUrlA,
            new CreateCheckoutSessionRequest(PaymentType.Full, IdempotencyKey: "idem-fail-1"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, attempt1Resp.StatusCode);
        var attempt1 = await attempt1Resp.Content.ReadFromJsonAsync<CheckoutSessionDto>(ApiJsonOptions);
        Assert.NotNull(attempt1);

        var declinedResp = await publicClient.PostAsJsonAsync(
            $"{checkoutUrlA}/{attempt1.SessionId}/complete-sandbox",
            new CompleteSandboxCheckoutRequest("failed", attempt1.ClientToken, "0002"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.OK, declinedResp.StatusCode);
        var declined = await declinedResp.Content.ReadFromJsonAsync<CheckoutSessionDto>(ApiJsonOptions);
        Assert.NotNull(declined);
        Assert.Equal(PaymentTransactionStatus.Failed, declined.PaymentStatus);

        // Retry full 4,000.00 LKR checkout succeeds because failed attempt contributes 0 to Q15 reservation
        var retryResp = await publicClient.PostAsJsonAsync(
            checkoutUrlA,
            new CreateCheckoutSessionRequest(PaymentType.Full, IdempotencyKey: "idem-retry-2"),
            ApiJsonOptions);
        Assert.Equal(HttpStatusCode.Created, retryResp.StatusCode);
        var retrySession = await retryResp.Content.ReadFromJsonAsync<CheckoutSessionDto>(ApiJsonOptions);
        Assert.NotNull(retrySession);

        // 3. Concurrent identical webhook deliveries settle payment once with zero duplicate rows or 500s
        IPaymentGatewayAdapter adapter;
        using (var scope = _fixture.Factory.Services.CreateScope())
        {
            adapter = scope.ServiceProvider.GetRequiredService<IPaymentGatewayAdapter>();
        }

        var concurrentWebhook = adapter.CreateSignedWebhookPayload(
            providerEventId: "evt_concurrent_race_001",
            outcome: GatewayWebhookOutcome.Succeeded,
            providerSessionId: retrySession.ProviderSessionId,
            businessId: businessA.Id,
            appointmentId: appointmentA,
            amount: 4000.00m,
            currency: "LKR",
            occurredAtUtc: DateTimeOffset.UtcNow);

        var tasks = Enumerable.Range(0, 4).Select(async _ =>
        {
            using var client = _fixture.Factory.CreateClient();
            using var req = new HttpRequestMessage(
                HttpMethod.Post,
                $"/api/v1/webhooks/payments/{concurrentWebhook.Provider}")
            {
                Content = new StringContent(concurrentWebhook.RawPayload, Encoding.UTF8, "application/json")
            };
            req.Headers.Add("X-Olgax-Signature", concurrentWebhook.SignatureHeader);
            return await client.SendAsync(req);
        });

        var responses = await Task.WhenAll(tasks);
        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));

        var bodies = new List<WebhookProcessResultResponse>();
        foreach (var resp in responses)
        {
            var body = await resp.Content.ReadFromJsonAsync<WebhookProcessResultResponse>(ApiJsonOptions);
            Assert.NotNull(body);
            bodies.Add(body!);
        }

        Assert.Single(bodies, b => !b.IsDuplicateReplay);
        Assert.Equal(3, bodies.Count(b => b.IsDuplicateReplay));

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var succeededTotal = await db.Payments
                .AsNoTracking()
                .Where(p => p.AppointmentId == appointmentA && p.PaymentStatus == PaymentTransactionStatus.Succeeded)
                .SumAsync(p => p.Amount);
            Assert.Equal(4000.00m, succeededTotal);

            var persistedRaceEvents = await db.WebhookEvents
                .AsNoTracking()
                .CountAsync(w => w.ProviderEventId == "evt_concurrent_race_001");
            Assert.Equal(1, persistedRaceEvents);
        });
    }

    private async Task<Guid> SeedAppointmentAsync(
        Guid businessId,
        decimal totalAmount,
        AppointmentStatus status = AppointmentStatus.Confirmed)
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
                FullName = "Amara Jayasinghe",
                Email = $"amara-{customerId:N}@olgax.test",
                NormalizedEmail = $"amara-{customerId:N}@olgax.test",
                CreatedAt = now,
                UpdatedAt = now
            };

            var service = new Service
            {
                Id = serviceId,
                BusinessId = businessId,
                Name = $"Signature Spa Package {serviceId:N}",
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
                FullName = $"Therapist {staffId:N}",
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
                Status = status,
                CancelledAt = status == AppointmentStatus.Cancelled ? now : null,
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
                DurationMinutesSnapshot = 60,
                UnitPriceSnapshot = totalAmount,
                StartAt = startAt,
                EndAt = endAt
            };

            db.AddRange(customer, service, staff, appointment, appointmentService);
            await db.SaveChangesAsync();
            return appointmentId;
        });
    }

    private Task<(HttpClient Client, Guid UserId)> CreateAuthenticatedUserClientAsync(
        string email)
        => CreateAuthenticatedUserClientAsync(_fixture.Factory, email);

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
