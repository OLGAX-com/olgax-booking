using System.Text.Json;
using System.Text.Json.Serialization;

using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Modules.Integrations.Payments;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.UnitTests.Modules.Integrations;

public sealed class PaymentSummaryServiceTests
{
    private static readonly Guid BusinessId = Guid.NewGuid();
    private static readonly Guid AppointmentId = Guid.NewGuid();

    [Fact]
    public void Calculate_WithNoPaymentsOrOnlyCancelled_ReturnsUnpaidAndFullRemainingBalance()
    {
        var emptySummary = AppointmentPaymentSummaryCalculator.Calculate(
            BusinessId,
            AppointmentId,
            totalAmount: 5000m,
            currency: "LKR",
            payments: [],
            refunds: []);

        Assert.Equal(AppointmentPaymentStatus.Unpaid, emptySummary.Status);
        Assert.Equal(0m, emptySummary.PaidAmount.Amount);
        Assert.Equal(0m, emptySummary.GrossPaidAmount.Amount);
        Assert.Equal(0m, emptySummary.DepositPaidAmount.Amount);
        Assert.Equal(0m, emptySummary.RefundedAmount.Amount);
        Assert.Equal(0m, emptySummary.NetPaidAmount.Amount);
        Assert.NotNull(emptySummary.RemainingBalance);
        Assert.Equal(5000m, emptySummary.RemainingBalance.Amount);

        var cancelledOnly = AppointmentPaymentSummaryCalculator.Calculate(
            BusinessId,
            AppointmentId,
            totalAmount: 5000m,
            currency: "LKR",
            payments: [CreatePayment(2500m, PaymentType.Deposit, PaymentTransactionStatus.Cancelled)],
            refunds: []);

        Assert.Equal(AppointmentPaymentStatus.Unpaid, cancelledOnly.Status);
        Assert.Equal(0m, cancelledOnly.PaidAmount.Amount);
        Assert.Equal(5000m, cancelledOnly.RemainingBalance!.Amount);
    }

    [Fact]
    public void Calculate_ZeroAmountAppointment_ReturnsPaidUnlessPendingOrFailedAttemptExists()
    {
        var zeroNoPayments = AppointmentPaymentSummaryCalculator.Calculate(
            BusinessId,
            AppointmentId,
            totalAmount: 0m,
            currency: "LKR",
            payments: [],
            refunds: []);

        Assert.Equal(AppointmentPaymentStatus.Paid, zeroNoPayments.Status);
        Assert.Equal(0m, zeroNoPayments.PaidAmount.Amount);
        Assert.NotNull(zeroNoPayments.RemainingBalance);
        Assert.Equal(0m, zeroNoPayments.RemainingBalance.Amount);

        var zeroWithPending = AppointmentPaymentSummaryCalculator.Calculate(
            BusinessId,
            AppointmentId,
            totalAmount: 0m,
            currency: "LKR",
            payments: [CreatePayment(100m, PaymentType.Full, PaymentTransactionStatus.Pending)],
            refunds: []);

        Assert.Equal(AppointmentPaymentStatus.Pending, zeroWithPending.Status);

        var zeroWithFailed = AppointmentPaymentSummaryCalculator.Calculate(
            BusinessId,
            AppointmentId,
            totalAmount: 0m,
            currency: "LKR",
            payments: [CreatePayment(100m, PaymentType.Full, PaymentTransactionStatus.Failed)],
            refunds: []);

        Assert.Equal(AppointmentPaymentStatus.Failed, zeroWithFailed.Status);
    }

    [Fact]
    public void Calculate_PendingAndFailedPayments_ContributeZeroToPaidAmountAndRespectPrecedence()
    {
        var pendingSummary = AppointmentPaymentSummaryCalculator.Calculate(
            BusinessId,
            AppointmentId,
            totalAmount: 4000m,
            currency: "LKR",
            payments: [CreatePayment(1500m, PaymentType.Deposit, PaymentTransactionStatus.Pending)],
            refunds: []);

        Assert.Equal(AppointmentPaymentStatus.Pending, pendingSummary.Status);
        Assert.Equal(0m, pendingSummary.PaidAmount.Amount);
        Assert.Equal(0m, pendingSummary.GrossPaidAmount.Amount);
        Assert.Equal(4000m, pendingSummary.RemainingBalance!.Amount);

        var failedSummary = AppointmentPaymentSummaryCalculator.Calculate(
            BusinessId,
            AppointmentId,
            totalAmount: 4000m,
            currency: "LKR",
            payments: [CreatePayment(4000m, PaymentType.Full, PaymentTransactionStatus.Failed)],
            refunds: []);

        Assert.Equal(AppointmentPaymentStatus.Failed, failedSummary.Status);
        Assert.Equal(0m, failedSummary.PaidAmount.Amount);
        Assert.Equal(4000m, failedSummary.RemainingBalance!.Amount);

        // When both failed and pending attempts exist with 0 settled, Q16 Priority 3 (pending) wins over Priority 6 (failed).
        var failedThenPending = AppointmentPaymentSummaryCalculator.Calculate(
            BusinessId,
            AppointmentId,
            totalAmount: 4000m,
            currency: "LKR",
            payments:
            [
                CreatePayment(4000m, PaymentType.Full, PaymentTransactionStatus.Failed),
                CreatePayment(2000m, PaymentType.Deposit, PaymentTransactionStatus.Pending)
            ],
            refunds: []);

        Assert.Equal(AppointmentPaymentStatus.Pending, failedThenPending.Status);
        Assert.Equal(0m, failedThenPending.PaidAmount.Amount);
        Assert.Equal(4000m, failedThenPending.RemainingBalance!.Amount);
    }

    [Fact]
    public void Calculate_SucceededDeposit_ReturnsPartiallyPaidAndNeverRevertsToFailedOnLaterAttempt()
    {
        var deposit = CreatePayment(2000m, PaymentType.Deposit, PaymentTransactionStatus.Succeeded);

        var depositOnly = AppointmentPaymentSummaryCalculator.Calculate(
            BusinessId,
            AppointmentId,
            totalAmount: 5000m,
            currency: "LKR",
            payments: [deposit],
            refunds: []);

        Assert.Equal(AppointmentPaymentStatus.PartiallyPaid, depositOnly.Status);
        Assert.Equal(2000m, depositOnly.DepositPaidAmount.Amount);
        Assert.Equal(2000m, depositOnly.PaidAmount.Amount);
        Assert.Equal(3000m, depositOnly.RemainingBalance!.Amount);

        // Per D4: later failed (or pending) balance attempt must NOT revert aggregate status to failed!
        var depositPlusFailedBalance = AppointmentPaymentSummaryCalculator.Calculate(
            BusinessId,
            AppointmentId,
            totalAmount: 5000m,
            currency: "LKR",
            payments:
            [
                deposit,
                CreatePayment(3000m, PaymentType.Balance, PaymentTransactionStatus.Failed)
            ],
            refunds: []);

        Assert.Equal(AppointmentPaymentStatus.PartiallyPaid, depositPlusFailedBalance.Status);
        Assert.Equal(2000m, depositPlusFailedBalance.PaidAmount.Amount);
        Assert.Equal(3000m, depositPlusFailedBalance.RemainingBalance!.Amount);
    }

    [Fact]
    public void Calculate_DepositPlusBalanceEqualingTotal_ReturnsPaidWithZeroRemainingBalance()
    {
        var summary = AppointmentPaymentSummaryCalculator.Calculate(
            BusinessId,
            AppointmentId,
            totalAmount: 5000m,
            currency: "LKR",
            payments:
            [
                CreatePayment(2000m, PaymentType.Deposit, PaymentTransactionStatus.Succeeded),
                CreatePayment(3000m, PaymentType.Balance, PaymentTransactionStatus.Succeeded)
            ],
            refunds: []);

        Assert.Equal(AppointmentPaymentStatus.Paid, summary.Status);
        Assert.Equal(2000m, summary.DepositPaidAmount.Amount);
        Assert.Equal(5000m, summary.GrossPaidAmount.Amount);
        Assert.Equal(5000m, summary.PaidAmount.Amount);
        Assert.NotNull(summary.RemainingBalance);
        Assert.Equal(0m, summary.RemainingBalance.Amount);
    }

    [Fact]
    public void Calculate_RefundLifecycle_ImplementsD9AndQ16PartiallyRefundedRefundedAndRepaymentEdgeCases()
    {
        var fullPayment = CreatePayment(5000m, PaymentType.Full, PaymentTransactionStatus.Succeeded);

        // 1. Pending and Failed refunds do NOT reduce netPaidAmount or alter Paid status (D9)
        var withNonSucceededRefunds = AppointmentPaymentSummaryCalculator.Calculate(
            BusinessId,
            AppointmentId,
            totalAmount: 5000m,
            currency: "LKR",
            payments: [fullPayment],
            refunds:
            [
                CreateRefund(fullPayment.Id, 1000m, RefundStatus.Pending),
                CreateRefund(fullPayment.Id, 1000m, RefundStatus.Failed)
            ]);

        Assert.Equal(AppointmentPaymentStatus.Paid, withNonSucceededRefunds.Status);
        Assert.Equal(0m, withNonSucceededRefunds.RefundedAmount.Amount);
        Assert.Equal(5000m, withNonSucceededRefunds.NetPaidAmount.Amount);
        Assert.Equal(0m, withNonSucceededRefunds.RemainingBalance!.Amount);

        // 2. Partial succeeded refund -> PartiallyRefunded with accurate remainingBalance
        var partialRefund = CreateRefund(fullPayment.Id, 2000m, RefundStatus.Succeeded);
        var partiallyRefunded = AppointmentPaymentSummaryCalculator.Calculate(
            BusinessId,
            AppointmentId,
            totalAmount: 5000m,
            currency: "LKR",
            payments: [fullPayment],
            refunds: [partialRefund]);

        Assert.Equal(AppointmentPaymentStatus.PartiallyRefunded, partiallyRefunded.Status);
        Assert.Equal(5000m, partiallyRefunded.GrossPaidAmount.Amount);
        Assert.Equal(2000m, partiallyRefunded.RefundedAmount.Amount);
        Assert.Equal(3000m, partiallyRefunded.NetPaidAmount.Amount);
        Assert.Equal(3000m, partiallyRefunded.PaidAmount.Amount);
        Assert.Equal(2000m, partiallyRefunded.RemainingBalance!.Amount);

        // 3. Q16 worked edge case: re-payment of 2000 after 2000 partial refund keeps PartiallyRefunded with 0 remainingBalance
        var repaidAfterPartialRefund = AppointmentPaymentSummaryCalculator.Calculate(
            BusinessId,
            AppointmentId,
            totalAmount: 5000m,
            currency: "LKR",
            payments: [fullPayment, CreatePayment(2000m, PaymentType.Balance, PaymentTransactionStatus.Succeeded)],
            refunds: [partialRefund]);

        Assert.Equal(AppointmentPaymentStatus.PartiallyRefunded, repaidAfterPartialRefund.Status);
        Assert.Equal(7000m, repaidAfterPartialRefund.GrossPaidAmount.Amount);
        Assert.Equal(2000m, repaidAfterPartialRefund.RefundedAmount.Amount);
        Assert.Equal(5000m, repaidAfterPartialRefund.NetPaidAmount.Amount);
        Assert.Equal(0m, repaidAfterPartialRefund.RemainingBalance!.Amount);

        // 4. Full succeeded refund -> Refunded and RemainingBalance omitted (null)
        var fullRefund = CreateRefund(fullPayment.Id, 5000m, RefundStatus.Succeeded);
        var fullyRefunded = AppointmentPaymentSummaryCalculator.Calculate(
            BusinessId,
            AppointmentId,
            totalAmount: 5000m,
            currency: "LKR",
            payments: [fullPayment],
            refunds: [fullRefund]);

        Assert.Equal(AppointmentPaymentStatus.Refunded, fullyRefunded.Status);
        Assert.Equal(5000m, fullyRefunded.GrossPaidAmount.Amount);
        Assert.Equal(5000m, fullyRefunded.RefundedAmount.Amount);
        Assert.Equal(0m, fullyRefunded.NetPaidAmount.Amount);
        Assert.Equal(0m, fullyRefunded.PaidAmount.Amount);
        Assert.Null(fullyRefunded.RemainingBalance);

        // 5. Q16 Priority 3 edge case: full refund + new pending payment in flight -> Pending (not Refunded)
        var fullRefundPlusNewPending = AppointmentPaymentSummaryCalculator.Calculate(
            BusinessId,
            AppointmentId,
            totalAmount: 5000m,
            currency: "LKR",
            payments: [fullPayment, CreatePayment(2500m, PaymentType.Deposit, PaymentTransactionStatus.Pending)],
            refunds: [fullRefund]);

        Assert.Equal(AppointmentPaymentStatus.Pending, fullRefundPlusNewPending.Status);
        Assert.NotNull(fullRefundPlusNewPending.RemainingBalance);
        Assert.Equal(5000m, fullRefundPlusNewPending.RemainingBalance.Amount);
    }

    [Fact]
    public async Task GetAuthorizedSummaryAsync_EnforcesD2StaffAssignmentAndD8CrossTenantNotFound()
    {
        var staffUserId = Guid.NewGuid();
        var assignedStaffId = Guid.NewGuid();
        var otherStaffId = Guid.NewGuid();

        var data = new AppointmentPaymentSummaryData(
            AppointmentId: AppointmentId,
            BusinessId: BusinessId,
            TotalAmount: 3000m,
            Currency: "LKR",
            AssignedStaffMemberIds: [assignedStaffId],
            Payments: [],
            Refunds: []);

        // 1. Assigned Staff -> succeeds
        var assignedService = new PaymentSummaryService(
            new FakePaymentSummaryStore(data, assignedStaffId),
            new FakeAuthorizationService(BusinessRole.Staff, staffUserId),
            new FakeCurrentUser(staffUserId));

        var summary = await assignedService.GetAuthorizedSummaryAsync(BusinessId, AppointmentId);
        Assert.Equal(AppointmentPaymentStatus.Unpaid, summary.Status);

        // 2. Unassigned Staff -> throws ForbiddenException (403)
        var unassignedService = new PaymentSummaryService(
            new FakePaymentSummaryStore(data, otherStaffId),
            new FakeAuthorizationService(BusinessRole.Staff, staffUserId),
            new FakeCurrentUser(staffUserId));

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            unassignedService.GetAuthorizedSummaryAsync(BusinessId, AppointmentId));

        // 3. Missing / cross-business appointment -> throws NotFoundException (404)
        var missingService = new PaymentSummaryService(
            new FakePaymentSummaryStore(null, assignedStaffId),
            new FakeAuthorizationService(BusinessRole.Owner, staffUserId),
            new FakeCurrentUser(staffUserId));

        await Assert.ThrowsAsync<NotFoundException>(() =>
            missingService.GetAuthorizedSummaryAsync(BusinessId, Guid.NewGuid()));
    }

    [Fact]
    public void JsonSerialization_UsesCamelCaseEnumsAndOmitsRemainingBalanceWhenFullyRefunded()
    {
        var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        jsonOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));

        var fullPayment = CreatePayment(5000m, PaymentType.Full, PaymentTransactionStatus.Succeeded);
        var fullRefund = CreateRefund(fullPayment.Id, 5000m, RefundStatus.Succeeded);

        var refundedSummary = AppointmentPaymentSummaryCalculator.Calculate(
            BusinessId,
            AppointmentId,
            totalAmount: 5000m,
            currency: "LKR",
            payments: [fullPayment],
            refunds: [fullRefund]);

        var refundedJson = JsonSerializer.Serialize(refundedSummary, jsonOptions);
        using (var doc = JsonDocument.Parse(refundedJson))
        {
            Assert.Equal("refunded", doc.RootElement.GetProperty("status").GetString());
            Assert.False(doc.RootElement.TryGetProperty("remainingBalance", out _));
        }

        var depositSummary = AppointmentPaymentSummaryCalculator.Calculate(
            BusinessId,
            AppointmentId,
            totalAmount: 5000m,
            currency: "LKR",
            payments: [CreatePayment(2000m, PaymentType.Deposit, PaymentTransactionStatus.Succeeded)],
            refunds: []);

        var depositJson = JsonSerializer.Serialize(depositSummary, jsonOptions);
        using (var doc = JsonDocument.Parse(depositJson))
        {
            Assert.Equal("partiallyPaid", doc.RootElement.GetProperty("status").GetString());
            Assert.Equal(3000m, doc.RootElement.GetProperty("remainingBalance").GetProperty("amount").GetDecimal());
        }
    }

    private static PaymentResponse CreatePayment(
        decimal amount,
        PaymentType type,
        PaymentTransactionStatus status)
    {
        var now = DateTimeOffset.UtcNow;
        return new PaymentResponse(
            Id: Guid.NewGuid(),
            BusinessId: BusinessId,
            AppointmentId: AppointmentId,
            Amount: new MoneyResponse(amount, "LKR"),
            PaymentType: type,
            PaymentMethod: PaymentMethod.Cash,
            PaymentStatus: status,
            Notes: null,
            PaymentProvider: null,
            ProviderReference: null,
            PaidAtUtc: status == PaymentTransactionStatus.Succeeded ? now : null,
            CreatedAtUtc: now,
            UpdatedAtUtc: now);
    }

    private static PaymentRefundSummaryDto CreateRefund(
        Guid paymentId,
        decimal amount,
        RefundStatus status)
    {
        var now = DateTimeOffset.UtcNow;
        return new PaymentRefundSummaryDto(
            Id: Guid.NewGuid(),
            PaymentId: paymentId,
            Amount: new MoneyResponse(amount, "LKR"),
            Status: status,
            Reason: "Test refund",
            CreatedAtUtc: now,
            UpdatedAtUtc: now);
    }

    private sealed class FakePaymentSummaryStore(
        AppointmentPaymentSummaryData? data,
        Guid? linkedStaffId) : IPaymentSummaryStore
    {
        public Task<AppointmentPaymentSummaryData?> GetAppointmentPaymentDataAsync(
            Guid businessId,
            Guid appointmentId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(data);

        public Task<Guid?> GetLinkedStaffMemberIdAsync(
            Guid businessId,
            Guid userId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(linkedStaffId);
    }

    private sealed class FakeAuthorizationService(
        BusinessRole role,
        Guid userId) : IBusinessAuthorizationService
    {
        public Task<ActiveBusinessMembership> AuthorizeAsync(
            Guid businessId,
            string permission,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new ActiveBusinessMembership(businessId, userId, role));

        public Task<ActiveBusinessMembership> RequireActiveMembershipAsync(
            Guid businessId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new ActiveBusinessMembership(businessId, userId, role));

        public void EnsureResourceBelongsToBusiness(
            Guid expectedBusinessId,
            Guid? resourceBusinessId,
            string resourceName = "resource")
        {
        }
    }

    private sealed class FakeCurrentUser(Guid userId) : ICurrentUser
    {
        public Guid? UserId => userId;

        public string? Email => "staff@olgax.test";

        public bool IsAuthenticated => true;
    }
}
