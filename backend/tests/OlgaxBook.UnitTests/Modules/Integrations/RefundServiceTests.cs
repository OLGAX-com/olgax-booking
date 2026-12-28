using System.Text.Json;
using System.Text.Json.Serialization;

using OlgaxBook.Application.BusinessManagement.OperatingHours.Abstractions;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Events;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Modules.Integrations.Payments;
using OlgaxBook.Application.Modules.Integrations.Refunds;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.UnitTests.Modules.Integrations;

/// <summary>
/// Unit tests for <see cref="RefundService"/> (<c>M4-F06</c> / <c>T-M4F06-1</c>),
/// verifying <c>D2</c> RBAC, <c>D8</c> tenant isolation, <c>D9</c> refundable cap &amp; status rules,
/// <c>Q11</c> nullable reason normalization, <c>Q16</c> aggregate summary effects, and audit emission.
/// </summary>
public sealed class RefundServiceTests
{
    private static readonly Guid BusinessId = Guid.NewGuid();
    private static readonly Guid AppointmentId = Guid.NewGuid();
    private static readonly Guid PaymentId = Guid.NewGuid();
    private static readonly Guid ActorUserId = Guid.NewGuid();

    [Fact]
    public async Task RecordRefundAsync_StaffCaller_ThrowsForbiddenExceptionPerD2()
    {
        var harness = CreateHarness(role: BusinessRole.Staff);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            harness.Service.RecordRefundAsync(
                BusinessId,
                PaymentId,
                new CreateRefundRequest(Amount: 500m, Reason: "Customer request")));

        Assert.Empty(harness.AuditWriter.Entries);
        Assert.Empty(harness.EventPublisher.AuditEvents);
    }

    [Fact]
    public async Task RecordRefundAsync_NonMemberCaller_ThrowsForbiddenExceptionPerD8()
    {
        var harness = CreateHarness(role: null);

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            harness.Service.RecordRefundAsync(
                BusinessId,
                PaymentId,
                new CreateRefundRequest(Amount: 500m)));
    }

    [Theory]
    [InlineData(BusinessRole.Owner)]
    [InlineData(BusinessRole.Admin)]
    public async Task RecordRefundAsync_OwnerAndAdminPermitted_PersistsRefundAndEmitsAuditLogAndEvent(
        BusinessRole permittedRole)
    {
        var harness = CreateHarness(
            role: permittedRole,
            lockedPayment: CreateLockedPayment(capturedAmount: 5000m, status: PaymentTransactionStatus.Succeeded));

        var created = await harness.Service.RecordRefundAsync(
            BusinessId,
            PaymentId,
            new CreateRefundRequest(
                Amount: 1500.50m,
                Status: null, // defaults to Succeeded
                Reason: "  Partial courtesy refund  "));

        Assert.Equal(BusinessId, created.BusinessId);
        Assert.Equal(PaymentId, created.PaymentId);
        Assert.Equal(AppointmentId, created.AppointmentId);
        Assert.Equal(1500.50m, created.Amount.Amount);
        Assert.Equal("LKR", created.Amount.Currency);
        Assert.Equal(RefundStatus.Succeeded, created.Status);
        Assert.Equal("Partial courtesy refund", created.Reason);

        var writtenLog = Assert.Single(harness.AuditWriter.Entries);
        Assert.Equal(BusinessId, writtenLog.BusinessId);
        Assert.Equal(ActorUserId, writtenLog.ActorUserId);
        Assert.Equal("Refunded", writtenLog.Action);
        Assert.Equal("Refund", writtenLog.EntityType);
        Assert.Equal(created.Id, writtenLog.EntityId);

        var publishedEvent = Assert.Single(harness.EventPublisher.AuditEvents);
        Assert.Equal(BusinessId, publishedEvent.BusinessId);
        Assert.Equal(ActorUserId, publishedEvent.ActorUserId);
        Assert.Equal("Refunded", publishedEvent.Action);
        Assert.Equal("Refund", publishedEvent.EntityType);
        Assert.Equal(created.Id, publishedEvent.EntityId);
        Assert.NotNull(publishedEvent.MetadataJson);
        Assert.Contains("\"status\":\"succeeded\"", publishedEvent.MetadataJson, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-0.01)]
    [InlineData(-2500)]
    [InlineData(100.123)]
    public async Task RecordRefundAsync_WithInvalidAmount_ThrowsValidationException(decimal invalidAmount)
    {
        var harness = CreateHarness(role: BusinessRole.Owner);

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            harness.Service.RecordRefundAsync(
                BusinessId,
                PaymentId,
                new CreateRefundRequest(Amount: invalidAmount)));

        Assert.True(ex.Errors.ContainsKey("amount"));
    }

    [Fact]
    public async Task RecordRefundAsync_WithReasonExceedingMaxLength_ThrowsValidationException()
    {
        var harness = CreateHarness(role: BusinessRole.Admin);
        var tooLongReason = new string('R', RefundService.MaxReasonLength + 1);

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            harness.Service.RecordRefundAsync(
                BusinessId,
                PaymentId,
                new CreateRefundRequest(Amount: 500m, Reason: tooLongReason)));

        Assert.True(ex.Errors.ContainsKey("reason"));
    }

    [Fact]
    public async Task RecordRefundAsync_WithWhitespaceReason_NormalizesReasonToNullPerQ11()
    {
        var harness = CreateHarness(
            role: BusinessRole.Owner,
            lockedPayment: CreateLockedPayment(capturedAmount: 2000m, status: PaymentTransactionStatus.Succeeded));

        var created = await harness.Service.RecordRefundAsync(
            BusinessId,
            PaymentId,
            new CreateRefundRequest(Amount: 500m, Reason: "   \t  "));

        Assert.Null(created.Reason);
    }

    [Fact]
    public async Task RecordRefundAsync_WhenPaymentMissingOrCrossBusiness_ThrowsNotFoundExceptionPerD8()
    {
        var harness = CreateHarness(role: BusinessRole.Owner, lockedPayment: null);

        var ex = await Assert.ThrowsAsync<NotFoundException>(() =>
            harness.Service.RecordRefundAsync(
                BusinessId,
                Guid.NewGuid(),
                new CreateRefundRequest(Amount: 500m)));

        Assert.Equal(RefundService.PaymentNotFoundCode, ex.ErrorCode);
    }

    [Theory]
    [InlineData(PaymentTransactionStatus.Pending)]
    [InlineData(PaymentTransactionStatus.Failed)]
    [InlineData(PaymentTransactionStatus.Cancelled)]
    public async Task RecordRefundAsync_RefundingNonSucceededPayment_ThrowsConflictException409(
        PaymentTransactionStatus nonRefundableStatus)
    {
        var harness = CreateHarness(
            role: BusinessRole.Owner,
            lockedPayment: CreateLockedPayment(capturedAmount: 3000m, status: nonRefundableStatus));

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            harness.Service.RecordRefundAsync(
                BusinessId,
                PaymentId,
                new CreateRefundRequest(Amount: 1000m)));

        Assert.Equal(RefundService.PaymentNotRefundableCode, ex.ErrorCode);
        Assert.Empty(harness.AuditWriter.Entries);
        Assert.Empty(harness.EventPublisher.AuditEvents);
    }

    [Fact]
    public async Task RecordRefundAsync_EnforcesD9PendingPlusSucceededCap_AndIgnoresFailedRefunds()
    {
        // Payment captured = 5,000 LKR
        var harness = CreateHarness(
            role: BusinessRole.Admin,
            lockedPayment: CreateLockedPayment(capturedAmount: 5000m, status: PaymentTransactionStatus.Succeeded));

        // 1. Failed refund of 4,000 LKR does NOT reserve refundable balance (D9)
        var failedRefund = await harness.Service.RecordRefundAsync(
            BusinessId,
            PaymentId,
            new CreateRefundRequest(Amount: 4000m, Status: RefundStatus.Failed, Reason: "Gateway timeout"));
        Assert.Equal(RefundStatus.Failed, failedRefund.Status);

        // 2. Pending refund of 2,000 LKR DOES reserve refundable balance (remaining cap = 3,000)
        var pendingRefund = await harness.Service.RecordRefundAsync(
            BusinessId,
            PaymentId,
            new CreateRefundRequest(Amount: 2000m, Status: RefundStatus.Pending, Reason: "Bank processing"));
        Assert.Equal(RefundStatus.Pending, pendingRefund.Status);

        // 3. Succeeded partial refund of 1,500 LKR DOES reserve & reduce captured total (remaining cap = 1,500)
        var succeededPartial = await harness.Service.RecordRefundAsync(
            BusinessId,
            PaymentId,
            new CreateRefundRequest(Amount: 1500m, Status: RefundStatus.Succeeded));
        Assert.Equal(RefundStatus.Succeeded, succeededPartial.Status);

        // 4. Attempting 1,500.01 LKR (2,000 pending + 1,500 succeeded + 1,500.01 > 5,000) -> 400 Validation error on "amount"
        var overRefundEx = await Assert.ThrowsAsync<AppValidationException>(() =>
            harness.Service.RecordRefundAsync(
                BusinessId,
                PaymentId,
                new CreateRefundRequest(Amount: 1500.01m, Status: RefundStatus.Succeeded)));
        Assert.True(overRefundEx.Errors.ContainsKey("amount"));

        // 5. Exact remaining 1,500.00 LKR succeeds (2,000 pending + 3,000 succeeded == 5,000)
        var exactCapRefund = await harness.Service.RecordRefundAsync(
            BusinessId,
            PaymentId,
            new CreateRefundRequest(Amount: 1500m, Status: RefundStatus.Succeeded));
        Assert.Equal(1500m, exactCapRefund.Amount.Amount);
        Assert.Equal(4, harness.Store.PersistedRefunds.Count);
    }

    [Fact]
    public async Task FullSucceededRefund_SetsAggregateSummaryToRefundedAndOmitsRemainingBalanceInJson()
    {
        var harness = CreateHarness(
            role: BusinessRole.Owner,
            lockedPayment: CreateLockedPayment(capturedAmount: 5000m, status: PaymentTransactionStatus.Succeeded));

        var partial1 = await harness.Service.RecordRefundAsync(
            BusinessId,
            PaymentId,
            new CreateRefundRequest(Amount: 2000m, Status: RefundStatus.Succeeded, Reason: "First partial"));

        var pendingAttempt = await harness.Service.RecordRefundAsync(
            BusinessId,
            PaymentId,
            new CreateRefundRequest(Amount: 1000m, Status: RefundStatus.Failed, Reason: "Declined refund attempt"));

        var now = DateTimeOffset.UtcNow;
        var payment = new PaymentResponse(
            Id: PaymentId,
            BusinessId: BusinessId,
            AppointmentId: AppointmentId,
            Amount: new MoneyResponse(5000m, "LKR"),
            PaymentType: PaymentType.Full,
            PaymentMethod: PaymentMethod.CardTerminal,
            PaymentStatus: PaymentTransactionStatus.Succeeded,
            Notes: null,
            PaymentProvider: null,
            ProviderReference: null,
            PaidAtUtc: now,
            CreatedAtUtc: now,
            UpdatedAtUtc: now);

        // After 2,000 Succeeded + 1,000 Failed -> partiallyRefunded, netPaid = 3,000, remainingBalance = 2,000
        var partialSummary = AppointmentPaymentSummaryCalculator.Calculate(
            BusinessId,
            AppointmentId,
            totalAmount: 5000m,
            currency: "LKR",
            payments: [payment],
            refunds: [ToSummaryDto(partial1), ToSummaryDto(pendingAttempt)]);

        Assert.Equal(AppointmentPaymentStatus.PartiallyRefunded, partialSummary.Status);
        Assert.Equal(2000m, partialSummary.RefundedAmount.Amount);
        Assert.Equal(3000m, partialSummary.NetPaidAmount.Amount);
        Assert.NotNull(partialSummary.RemainingBalance);
        Assert.Equal(2000m, partialSummary.RemainingBalance!.Amount);

        // Refund remaining 3,000 -> aggregate status = refunded & remainingBalance omitted from JSON
        var partial2 = await harness.Service.RecordRefundAsync(
            BusinessId,
            PaymentId,
            new CreateRefundRequest(Amount: 3000m, Status: RefundStatus.Succeeded, Reason: "Final refund"));

        var fullRefundSummary = AppointmentPaymentSummaryCalculator.Calculate(
            BusinessId,
            AppointmentId,
            totalAmount: 5000m,
            currency: "LKR",
            payments: [payment],
            refunds: [ToSummaryDto(partial1), ToSummaryDto(pendingAttempt), ToSummaryDto(partial2)]);

        Assert.Equal(AppointmentPaymentStatus.Refunded, fullRefundSummary.Status);
        Assert.Equal(5000m, fullRefundSummary.RefundedAmount.Amount);
        Assert.Equal(0m, fullRefundSummary.NetPaidAmount.Amount);
        Assert.Null(fullRefundSummary.RemainingBalance);

        var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        jsonOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        using var jsonDoc = JsonDocument.Parse(JsonSerializer.Serialize(fullRefundSummary, jsonOptions));
        Assert.Equal("refunded", jsonDoc.RootElement.GetProperty("status").GetString());
        Assert.False(jsonDoc.RootElement.TryGetProperty("remainingBalance", out _));
    }

    private static PaymentRefundSummaryDto ToSummaryDto(RefundResponse refund) =>
        new(
            Id: refund.Id,
            PaymentId: refund.PaymentId,
            Amount: refund.Amount,
            Status: refund.Status,
            Reason: refund.Reason,
            CreatedAtUtc: refund.CreatedAtUtc,
            UpdatedAtUtc: refund.UpdatedAtUtc);

    private static LockedPaymentRefundTarget CreateLockedPayment(
        decimal capturedAmount,
        PaymentTransactionStatus status) =>
        new(
            PaymentId: PaymentId,
            BusinessId: BusinessId,
            AppointmentId: AppointmentId,
            CapturedAmount: capturedAmount,
            Currency: "LKR",
            PaymentStatus: status);

    private static TestHarness CreateHarness(
        BusinessRole? role,
        LockedPaymentRefundTarget? lockedPayment = null)
    {
        var currentUser = new FakeCurrentUser(ActorUserId);
        var membershipReader = new FakeMembershipReader(role);
        var authorizationService = new BusinessAuthorizationService(currentUser, membershipReader);
        var store = new FakeRefundStore { LockedPayment = lockedPayment };
        var auditWriter = new FakeAuditLogWriter();
        var eventPublisher = new FakeEventPublisher();

        var service = new RefundService(
            store,
            authorizationService,
            currentUser,
            auditWriter,
            eventPublisher);

        return new TestHarness(service, store, auditWriter, eventPublisher);
    }

    private sealed record TestHarness(
        RefundService Service,
        FakeRefundStore Store,
        FakeAuditLogWriter AuditWriter,
        FakeEventPublisher EventPublisher);

    private sealed class FakeRefundStore : IRefundStore
    {
        public LockedPaymentRefundTarget? LockedPayment { get; set; }

        public List<RefundResponse> PersistedRefunds { get; } = [];

        public Task<TResult> ExecuteInTransactionAsync<TResult>(
            Func<CancellationToken, Task<TResult>> action,
            CancellationToken cancellationToken = default)
            => action(cancellationToken);

        public Task<LockedPaymentRefundTarget?> LockPaymentForRefundAsync(
            Guid businessId,
            Guid paymentId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(
                LockedPayment is not null &&
                LockedPayment.BusinessId == businessId &&
                LockedPayment.PaymentId == paymentId
                    ? LockedPayment
                    : null);

        public Task<ReservedRefundTotals> GetReservedRefundTotalsAsync(
            Guid businessId,
            Guid paymentId,
            CancellationToken cancellationToken = default)
        {
            var succeeded = PersistedRefunds
                .Where(r => r.BusinessId == businessId && r.PaymentId == paymentId && r.Status == RefundStatus.Succeeded)
                .Sum(r => r.Amount.Amount);

            var pending = PersistedRefunds
                .Where(r => r.BusinessId == businessId && r.PaymentId == paymentId && r.Status == RefundStatus.Pending)
                .Sum(r => r.Amount.Amount);

            return Task.FromResult(new ReservedRefundTotals(succeeded, pending));
        }

        public Task<RefundResponse> PersistRefundAsync(
            RefundToPersist refund,
            CancellationToken cancellationToken = default)
        {
            var now = DateTimeOffset.UtcNow;
            var created = new RefundResponse(
                Id: Guid.NewGuid(),
                BusinessId: refund.BusinessId,
                PaymentId: refund.PaymentId,
                AppointmentId: refund.AppointmentId,
                Amount: new MoneyResponse(refund.Amount, refund.Currency),
                Status: refund.Status,
                Reason: refund.Reason,
                CreatedAtUtc: now,
                UpdatedAtUtc: now);

            PersistedRefunds.Add(created);
            return Task.FromResult(created);
        }
    }

    private sealed class FakeCurrentUser(Guid userId) : ICurrentUser
    {
        public Guid? UserId => userId;

        public string? Email => "member@olgax.test";

        public bool IsAuthenticated => true;
    }

    private sealed class FakeMembershipReader(BusinessRole? role) : IBusinessMembershipReader
    {
        public Task<ActiveBusinessMembership?> GetActiveMembershipAsync(
            Guid userId,
            Guid businessId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(
                role.HasValue
                    ? new ActiveBusinessMembership(businessId, userId, role.Value)
                    : null);
    }

    private sealed record WrittenAuditEntry(
        Guid BusinessId,
        Guid? ActorUserId,
        string Action,
        string EntityType,
        Guid? EntityId,
        object? Metadata,
        DateTimeOffset OccurredAtUtc);

    private sealed class FakeAuditLogWriter : IBusinessAuditLogWriter
    {
        public List<WrittenAuditEntry> Entries { get; } = [];

        public Task WriteAsync(
            Guid businessId,
            Guid? actorUserId,
            string action,
            string entityType,
            Guid? entityId,
            object? metadata,
            DateTimeOffset occurredAtUtc,
            CancellationToken cancellationToken = default)
        {
            Entries.Add(new WrittenAuditEntry(
                businessId,
                actorUserId,
                action,
                entityType,
                entityId,
                metadata,
                occurredAtUtc));
            return Task.CompletedTask;
        }
    }

    private sealed class FakeEventPublisher : IEventPublisher
    {
        public List<BusinessAuditEvent> AuditEvents { get; } = [];

        public Task PublishAsync<TEvent>(
            TEvent @event,
            CancellationToken cancellationToken = default)
            where TEvent : IApplicationEvent
        {
            if (@event is BusinessAuditEvent auditEvent)
            {
                AuditEvents.Add(auditEvent);
            }

            return Task.CompletedTask;
        }
    }
}
