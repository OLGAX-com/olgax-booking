using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;
using OlgaxBook.Application.BusinessManagement.Settings.Contracts;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Modules.Integrations.Checkout;
using OlgaxBook.Application.Modules.Integrations.Payments;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Integrations.Enums;

namespace OlgaxBook.UnitTests.Modules.Integrations;

public sealed class OnlineCheckoutServiceTests
{
    private static readonly Guid BusinessId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid AppointmentId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Theory]
    [InlineData(5000.00, 30, 1500.00)]
    [InlineData(3333.33, 30, 1000.00)]
    [InlineData(100.00, 25, 25.00)]
    [InlineData(0.00, 30, 0.00)]
    public void CalculateRequiredDepositAmount_ComputesRoundedLkrDeposit(
        decimal totalAmount,
        int depositRatePercent,
        decimal expectedDeposit)
    {
        var actual = OnlineCheckoutService.CalculateRequiredDepositAmount(
            totalAmount,
            depositRatePercent);

        Assert.Equal(expectedDeposit, actual);
    }

    [Fact]
    public async Task GetCheckoutOverviewAsync_WhenRequireDepositEnabled_CalculatesLkrDepositAndRecommendsDepositOption()
    {
        var harness = new CheckoutTestHarness(requireDeposit: true, totalAmount: 5000m);

        var overview = await harness.Service.GetCheckoutOverviewAsync(BusinessId, AppointmentId);

        Assert.True(overview.RequiresDeposit);
        Assert.Equal(30, overview.DepositRatePercent);
        Assert.Equal(5000m, overview.TotalAmount.Amount);
        Assert.Equal("LKR", overview.TotalAmount.Currency);
        Assert.Equal(1500m, overview.RequiredDepositAmount.Amount);
        Assert.Equal("LKR", overview.RequiredDepositAmount.Currency);
        Assert.Equal(AppointmentPaymentStatus.Unpaid, overview.PaymentStatus);
        Assert.True(overview.IsCheckoutEligible);
        Assert.Equal(2, overview.PaymentOptions.Count);

        var depositOption = Assert.Single(
            overview.PaymentOptions,
            o => o.PaymentType == PaymentType.Deposit);
        Assert.True(depositOption.IsRecommended);
        Assert.Equal(1500m, depositOption.Amount.Amount);
        Assert.Equal(3500m, depositOption.RemainingAfterPayment.Amount);

        var fullOption = Assert.Single(
            overview.PaymentOptions,
            o => o.PaymentType == PaymentType.Full);
        Assert.False(fullOption.IsRecommended);
        Assert.Equal(5000m, fullOption.Amount.Amount);
        Assert.Equal(0m, fullOption.RemainingAfterPayment.Amount);
    }

    [Fact]
    public async Task CreateCheckoutSessionAsync_EnforcesIdempotencyKey_AndRejectsConflictingPaymentTypeOnSameKey()
    {
        var harness = new CheckoutTestHarness(requireDeposit: true, totalAmount: 6000m);

        var first = await harness.Service.CreateCheckoutSessionAsync(
            BusinessId,
            AppointmentId,
            new CreateCheckoutSessionRequest(PaymentType.Deposit),
            headerIdempotencyKey: "idem-key-01");

        Assert.False(first.IsIdempotentReplay);
        Assert.Equal(PaymentType.Deposit, first.PaymentType);
        Assert.Equal(PaymentTransactionStatus.Pending, first.PaymentStatus);
        Assert.Equal(PaymentCheckoutSessionStatus.Open, first.SessionStatus);
        Assert.Equal(1800m, first.Amount.Amount);
        Assert.Equal("LKR", first.Amount.Currency);
        Assert.NotNull(first.ClientToken);

        var replay = await harness.Service.CreateCheckoutSessionAsync(
            BusinessId,
            AppointmentId,
            new CreateCheckoutSessionRequest(PaymentType.Deposit),
            headerIdempotencyKey: "idem-key-01");

        Assert.True(replay.IsIdempotentReplay);
        Assert.Equal(first.SessionId, replay.SessionId);
        Assert.Equal(first.PaymentId, replay.PaymentId);
        Assert.Single(harness.Store.Sessions);

        var conflict = await Assert.ThrowsAsync<ConflictException>(() =>
            harness.Service.CreateCheckoutSessionAsync(
                BusinessId,
                AppointmentId,
                new CreateCheckoutSessionRequest(PaymentType.Full),
                headerIdempotencyKey: "idem-key-01"));

        Assert.Equal(OnlineCheckoutService.IdempotencyKeyConflictCode, conflict.ErrorCode);
    }

    [Fact]
    public async Task ProcessWebhookAsync_RejectsInvalidSignatureWith401_SettlesPendingPayment_AndDeduplicatesWebhookReplay()
    {
        var harness = new CheckoutTestHarness(requireDeposit: true, totalAmount: 4000m);

        var session = await harness.Service.CreateCheckoutSessionAsync(
            BusinessId,
            AppointmentId,
            new CreateCheckoutSessionRequest(PaymentType.Deposit, IdempotencyKey: "idem-wh-1"));

        var signedWebhook = harness.Adapter.CreateSignedWebhookPayload(
            providerEventId: "evt_replay_test_1",
            outcome: GatewayWebhookOutcome.Succeeded,
            providerSessionId: session.ProviderSessionId,
            businessId: BusinessId,
            appointmentId: AppointmentId,
            amount: 1200m,
            currency: "LKR",
            occurredAtUtc: DateTimeOffset.UtcNow);

        var tamperedPayload = signedWebhook.RawPayload.Replace("1200", "4000", StringComparison.Ordinal);
        var unauthorizedEx = await Assert.ThrowsAsync<UnauthorizedAppException>(() =>
            harness.Service.ProcessWebhookAsync(
                signedWebhook.Provider,
                tamperedPayload,
                signedWebhook.SignatureHeader));
        Assert.Equal(OnlineCheckoutService.InvalidWebhookSignatureCode, unauthorizedEx.ErrorCode);

        var firstResult = await harness.Service.ProcessWebhookAsync(
            signedWebhook.Provider,
            signedWebhook.RawPayload,
            signedWebhook.SignatureHeader);

        Assert.False(firstResult.IsDuplicateReplay);
        Assert.Equal(PaymentTransactionStatus.Succeeded, firstResult.PaymentStatus);
        Assert.Single(harness.Store.WebhookEvents);

        var replayResult = await harness.Service.ProcessWebhookAsync(
            signedWebhook.Provider,
            signedWebhook.RawPayload,
            signedWebhook.SignatureHeader);

        Assert.True(replayResult.IsDuplicateReplay);
        Assert.Equal(PaymentTransactionStatus.Succeeded, replayResult.PaymentStatus);
        Assert.Single(harness.Store.WebhookEvents);
    }

    private sealed class CheckoutTestHarness
    {
        public InMemoryOnlineCheckoutStore Store { get; }
        public StubHmacGatewayAdapter Adapter { get; }
        public OnlineCheckoutService Service { get; }

        public CheckoutTestHarness(bool requireDeposit, decimal totalAmount)
        {
            Store = new InMemoryOnlineCheckoutStore(totalAmount);
            Adapter = new StubHmacGatewayAdapter();
            var settingsReader = new StubSettingsReader(requireDeposit);
            Service = new OnlineCheckoutService(Store, settingsReader, Adapter);
        }
    }

    private sealed class StubSettingsReader(bool requireDeposit) : IBusinessSettingsReader
    {
        public Task<EffectiveBusinessSettings> GetEffectiveSettingsAsync(
            Guid businessId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new EffectiveBusinessSettings(
                new BookingPoliciesDto(true, 60, 60, 30, 24, requireDeposit),
                new NotificationPoliciesDto(true, true, true, 24)));
        }
    }

    private sealed class StubHmacGatewayAdapter : IPaymentGatewayAdapter
    {
        private const string Secret = "unit-test-hmac-secret-at-least-32-characters";
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

        public string ProviderKey => "olgax_pay";
        public string ProviderDisplayName => "Olgax Pay Gateway (LKR)";
        public bool IsSandboxMode => true;
        public int DepositRatePercent => 30;

        public bool CanHandleProvider(string provider) =>
            string.Equals(provider?.Trim(), ProviderKey, StringComparison.OrdinalIgnoreCase);

        public GatewaySessionCreated CreateCheckoutSession(GatewaySessionCreateRequest request)
        {
            var providerSessionId = $"cs_{request.SessionId:N}";
            var token = CreateClientSessionToken(request.SessionId, providerSessionId);
            var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

            return new GatewaySessionCreated(
                Provider: ProviderKey,
                ProviderDisplayName: ProviderDisplayName,
                ProviderSessionId: providerSessionId,
                CheckoutUrl: $"http://localhost:5173/book/{request.BusinessId}/appointments/{request.AppointmentId}/checkout?sessionId={request.SessionId}",
                ClientToken: token,
                SessionTokenHash: hash,
                ExpiresAtUtc: request.NowUtc.AddMinutes(30));
        }

        public string CreateClientSessionToken(Guid sessionId, string providerSessionId)
        {
            var mac = HMACSHA256.HashData(
                Encoding.UTF8.GetBytes($"client:{Secret}"),
                Encoding.UTF8.GetBytes($"{sessionId:N}:{providerSessionId}"));
            return Convert.ToHexStringLower(mac);
        }

        public bool VerifyClientSessionToken(string? clientToken, string expectedTokenHash)
        {
            if (string.IsNullOrWhiteSpace(clientToken))
            {
                return false;
            }

            var actualHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(clientToken)));
            return string.Equals(actualHash, expectedTokenHash, StringComparison.OrdinalIgnoreCase);
        }

        public VerifiedGatewayWebhookEvent VerifyAndParseWebhook(
            string provider,
            string rawPayload,
            string? signatureHeader)
        {
            var expected = $"sha256={ComputeHmac(rawPayload)}";
            if (!string.Equals(signatureHeader, expected, StringComparison.OrdinalIgnoreCase))
            {
                throw new UnauthorizedAppException(
                    "Invalid webhook signature.",
                    OnlineCheckoutService.InvalidWebhookSignatureCode);
            }

            var dto = JsonSerializer.Deserialize<WirePayload>(rawPayload, JsonOptions)!;
            var outcome = dto.EventType == "checkout.session.succeeded"
                ? GatewayWebhookOutcome.Succeeded
                : GatewayWebhookOutcome.Failed;

            return new VerifiedGatewayWebhookEvent(
                ProviderKey,
                dto.EventId,
                dto.EventType,
                outcome,
                dto.ProviderSessionId,
                dto.BusinessId,
                dto.AppointmentId,
                dto.Amount,
                dto.Currency,
                dto.OccurredAtUtc);
        }

        public SignedGatewayWebhookPayload CreateSignedWebhookPayload(
            string providerEventId,
            GatewayWebhookOutcome outcome,
            string providerSessionId,
            Guid businessId,
            Guid appointmentId,
            decimal amount,
            string currency,
            DateTimeOffset occurredAtUtc)
        {
            var eventType = outcome == GatewayWebhookOutcome.Succeeded
                ? "checkout.session.succeeded"
                : "checkout.session.failed";

            var raw = JsonSerializer.Serialize(
                new WirePayload(
                    providerEventId,
                    eventType,
                    providerSessionId,
                    businessId,
                    appointmentId,
                    amount,
                    currency,
                    occurredAtUtc),
                JsonOptions);

            return new SignedGatewayWebhookPayload(ProviderKey, raw, $"sha256={ComputeHmac(raw)}");
        }

        private static string ComputeHmac(string raw) =>
            Convert.ToHexStringLower(HMACSHA256.HashData(
                Encoding.UTF8.GetBytes(Secret),
                Encoding.UTF8.GetBytes(raw)));

        private sealed record WirePayload(
            string EventId,
            string EventType,
            string ProviderSessionId,
            Guid BusinessId,
            Guid AppointmentId,
            decimal Amount,
            string Currency,
            DateTimeOffset OccurredAtUtc);
    }

    private sealed class InMemoryOnlineCheckoutStore(decimal totalAmount) : IOnlineCheckoutStore
    {
        public List<StoredCheckoutSessionRecord> Sessions { get; } = [];
        public List<WebhookEventToPersist> WebhookEvents { get; } = [];

        public Task<PublicAppointmentCheckoutContext?> GetPublicCheckoutContextAsync(
            Guid businessId,
            Guid appointmentId,
            CancellationToken cancellationToken = default)
        {
            if (businessId != BusinessId || appointmentId != AppointmentId)
            {
                return Task.FromResult<PublicAppointmentCheckoutContext?>(null);
            }

            var payments = Sessions
                .Select(s => new PaymentResponse(
                    Id: s.PaymentId,
                    BusinessId: s.BusinessId,
                    AppointmentId: s.AppointmentId,
                    Amount: new MoneyResponse(s.Amount, s.Currency),
                    PaymentType: s.PaymentType,
                    PaymentMethod: PaymentMethod.OnlineGateway,
                    PaymentStatus: s.PaymentStatus,
                    Notes: null,
                    PaymentProvider: s.Provider,
                    ProviderReference: s.ProviderSessionId,
                    PaidAtUtc: s.CompletedAtUtc,
                    CreatedAtUtc: s.CreatedAtUtc,
                    UpdatedAtUtc: s.CreatedAtUtc))
                .ToArray();

            var latest = Sessions.LastOrDefault();

            return Task.FromResult<PublicAppointmentCheckoutContext?>(new PublicAppointmentCheckoutContext(
                BusinessId: BusinessId,
                BusinessName: "Colombo Studio",
                BusinessTimeZoneId: "Asia/Colombo",
                AppointmentId: AppointmentId,
                AppointmentStatus: AppointmentStatus.Confirmed,
                StartsAtUtc: DateTimeOffset.UtcNow.AddDays(2),
                EndsAtUtc: DateTimeOffset.UtcNow.AddDays(2).AddHours(1),
                CustomerFullName: "Kasun Perera",
                TotalAmount: totalAmount,
                Currency: "LKR",
                Services:
                [
                    new CheckoutServiceItemDto(
                        1,
                        "Facial Treatment",
                        "Nadia Silva",
                        60,
                        new MoneyResponse(totalAmount, "LKR"))
                ],
                Payments: payments,
                Refunds: [],
                LatestSession: latest));
        }

        public Task<StoredCheckoutSessionRecord?> GetSessionByIdAsync(
            Guid businessId,
            Guid appointmentId,
            Guid sessionId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Sessions.FirstOrDefault(s =>
                s.BusinessId == businessId &&
                s.AppointmentId == appointmentId &&
                s.SessionId == sessionId));
        }

        public Task<StoredCheckoutSessionRecord?> GetSessionByIdempotencyKeyAsync(
            Guid businessId,
            Guid appointmentId,
            string idempotencyKey,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Sessions.FirstOrDefault(s =>
                s.BusinessId == businessId &&
                s.AppointmentId == appointmentId &&
                s.IdempotencyKey == idempotencyKey));
        }

        public Task<StoredCheckoutSessionRecord?> GetSessionByProviderReferenceAsync(
            string provider,
            string providerSessionId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Sessions.FirstOrDefault(s =>
                s.Provider == provider &&
                s.ProviderSessionId == providerSessionId));
        }

        public Task<bool> WebhookEventExistsAsync(
            string provider,
            string providerEventId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(WebhookEvents.Any(w =>
                w.Provider == provider &&
                w.ProviderEventId == providerEventId));
        }

        public Task<TResult> ExecuteInTransactionAsync<TResult>(
            Func<CancellationToken, Task<TResult>> action,
            CancellationToken cancellationToken = default)
            => action(cancellationToken);

        public Task<LockedCheckoutAppointmentTarget?> LockAppointmentForCheckoutAsync(
            Guid businessId,
            Guid appointmentId,
            CancellationToken cancellationToken = default)
        {
            if (businessId != BusinessId || appointmentId != AppointmentId)
            {
                return Task.FromResult<LockedCheckoutAppointmentTarget?>(null);
            }

            return Task.FromResult<LockedCheckoutAppointmentTarget?>(new LockedCheckoutAppointmentTarget(
                AppointmentId: AppointmentId,
                BusinessId: BusinessId,
                BusinessName: "Colombo Studio",
                AppointmentStatus: AppointmentStatus.Confirmed,
                TotalAmount: totalAmount,
                Currency: "LKR",
                CustomerFullName: "Kasun Perera"));
        }

        public Task<LockedPaymentForWebhook?> LockPaymentForWebhookAsync(
            Guid businessId,
            Guid paymentId,
            CancellationToken cancellationToken = default)
        {
            var session = Sessions.FirstOrDefault(s => s.BusinessId == businessId && s.PaymentId == paymentId);
            if (session is null)
            {
                return Task.FromResult<LockedPaymentForWebhook?>(null);
            }

            return Task.FromResult<LockedPaymentForWebhook?>(new LockedPaymentForWebhook(
                PaymentId: session.PaymentId,
                BusinessId: session.BusinessId,
                AppointmentId: session.AppointmentId,
                Amount: session.Amount,
                Currency: session.Currency,
                PaymentType: session.PaymentType,
                PaymentStatus: session.PaymentStatus));
        }

        public Task<int> CancelOpenOnlineSessionsAsync(
            Guid businessId,
            Guid appointmentId,
            CancellationToken cancellationToken = default)
        {
            var count = 0;
            for (var i = 0; i < Sessions.Count; i++)
            {
                var current = Sessions[i];
                if (current.BusinessId == businessId &&
                    current.AppointmentId == appointmentId &&
                    current.SessionStatus == PaymentCheckoutSessionStatus.Open)
                {
                    Sessions[i] = current with
                    {
                        SessionStatus = PaymentCheckoutSessionStatus.Cancelled,
                        PaymentStatus = PaymentTransactionStatus.Cancelled
                    };
                    count++;
                }
            }

            return Task.FromResult(count);
        }

        public Task<ReservedPaymentTotals> GetReservedPaymentTotalsAsync(
            Guid businessId,
            Guid appointmentId,
            CancellationToken cancellationToken = default)
        {
            var succeeded = Sessions
                .Where(s => s.PaymentStatus == PaymentTransactionStatus.Succeeded)
                .Sum(s => s.Amount);
            var pending = Sessions
                .Where(s => s.PaymentStatus == PaymentTransactionStatus.Pending)
                .Sum(s => s.Amount);

            return Task.FromResult(new ReservedPaymentTotals(succeeded, 0m, pending));
        }

        public Task<decimal> GetManualPendingReservedAmountAsync(
            Guid businessId,
            Guid appointmentId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(0m);

        public Task<StoredCheckoutSessionRecord> CreatePendingCheckoutSessionAsync(
            CheckoutSessionToPersist session,
            CancellationToken cancellationToken = default)
        {
            var record = new StoredCheckoutSessionRecord(
                SessionId: session.SessionId,
                PaymentId: Guid.NewGuid(),
                BusinessId: session.BusinessId,
                AppointmentId: session.AppointmentId,
                Provider: session.Provider,
                ProviderSessionId: session.ProviderSessionId,
                IdempotencyKey: session.IdempotencyKey,
                PaymentType: session.PaymentType,
                PaymentStatus: PaymentTransactionStatus.Pending,
                SessionStatus: PaymentCheckoutSessionStatus.Open,
                Amount: session.Amount,
                Currency: session.Currency,
                CheckoutUrl: session.CheckoutUrl,
                SessionTokenHash: session.SessionTokenHash,
                ExpiresAtUtc: session.ExpiresAtUtc,
                CompletedAtUtc: null,
                CreatedAtUtc: DateTimeOffset.UtcNow);

            Sessions.Add(record);
            return Task.FromResult(record);
        }

        public Task ApplyWebhookOutcomeAsync(
            Guid sessionId,
            Guid paymentId,
            PaymentCheckoutSessionStatus nextSessionStatus,
            PaymentTransactionStatus nextPaymentStatus,
            DateTimeOffset? paidAtUtc,
            DateTimeOffset? completedAtUtc,
            CancellationToken cancellationToken = default)
        {
            var index = Sessions.FindIndex(s => s.SessionId == sessionId);
            if (index >= 0)
            {
                Sessions[index] = Sessions[index] with
                {
                    SessionStatus = nextSessionStatus,
                    PaymentStatus = nextPaymentStatus,
                    CompletedAtUtc = completedAtUtc
                };
            }

            return Task.CompletedTask;
        }

        public Task<Guid> PersistWebhookEventAsync(
            WebhookEventToPersist webhookEvent,
            CancellationToken cancellationToken = default)
        {
            WebhookEvents.Add(webhookEvent);
            return Task.FromResult(Guid.NewGuid());
        }
    }
}
