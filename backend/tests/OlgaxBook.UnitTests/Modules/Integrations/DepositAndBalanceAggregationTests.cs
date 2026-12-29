using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Modules.Integrations.Payments;
using OlgaxBook.Domain.Modules.Integrations.Enums;

namespace OlgaxBook.UnitTests.Modules.Integrations;

/// <summary>
/// Unit tests for <c>M4-F05</c> (<c>T-M4F05-1</c> / <c>OLGAXBOOK-62</c>):
/// multi-entry <c>Deposit</c> + <c>Balance</c> aggregation, <c>unpaid → partiallyPaid → paid</c>
/// transitions, and <c>Q15</c> / <c>D9</c> overpayment reservation guards.
/// </summary>
public sealed class DepositAndBalanceAggregationTests
{
    private static readonly Guid BusinessId = Guid.NewGuid();
    private static readonly Guid AppointmentId = Guid.NewGuid();

    [Fact]
    public void MultipleDepositsAndBalances_TransitionUnpaidToPartiallyPaidToPaidWithZeroRemainingBalance()
    {
        var payments = new List<PaymentResponse>();

        // 1. Initial state -> Unpaid (remainingBalance = 5000)
        var initial = AppointmentPaymentSummaryCalculator.Calculate(
            BusinessId,
            AppointmentId,
            totalAmount: 5000m,
            currency: "LKR",
            payments: payments,
            refunds: []);

        Assert.Equal(AppointmentPaymentStatus.Unpaid, initial.Status);
        Assert.Equal(0m, initial.DepositPaidAmount.Amount);
        Assert.Equal(0m, initial.PaidAmount.Amount);
        Assert.Equal(5000m, initial.RemainingBalance!.Amount);

        // 2. First Deposit (1,000) -> Unpaid transitions to PartiallyPaid; deposit is part of TotalAmount
        payments.Add(CreatePayment(1000m, PaymentType.Deposit, PaymentTransactionStatus.Succeeded));
        var afterFirstDeposit = AppointmentPaymentSummaryCalculator.Calculate(
            BusinessId,
            AppointmentId,
            totalAmount: 5000m,
            currency: "LKR",
            payments: payments,
            refunds: []);

        Assert.Equal(AppointmentPaymentStatus.PartiallyPaid, afterFirstDeposit.Status);
        Assert.Equal(5000m, afterFirstDeposit.TotalAmount.Amount);
        Assert.Equal(1000m, afterFirstDeposit.DepositPaidAmount.Amount);
        Assert.Equal(1000m, afterFirstDeposit.PaidAmount.Amount);
        Assert.Equal(4000m, afterFirstDeposit.RemainingBalance!.Amount);

        // 3. Second Deposit (1,500) -> multiple deposits sum into DepositPaidAmount (2,500), remainingBalance = 2,500
        payments.Add(CreatePayment(1500m, PaymentType.Deposit, PaymentTransactionStatus.Succeeded));
        var afterSecondDeposit = AppointmentPaymentSummaryCalculator.Calculate(
            BusinessId,
            AppointmentId,
            totalAmount: 5000m,
            currency: "LKR",
            payments: payments,
            refunds: []);

        Assert.Equal(AppointmentPaymentStatus.PartiallyPaid, afterSecondDeposit.Status);
        Assert.Equal(2500m, afterSecondDeposit.DepositPaidAmount.Amount);
        Assert.Equal(2500m, afterSecondDeposit.GrossPaidAmount.Amount);
        Assert.Equal(2500m, afterSecondDeposit.RemainingBalance!.Amount);

        // 4. First Balance installment (1,500) -> stays PartiallyPaid, DepositPaidAmount stays 2,500, remainingBalance = 1,000
        payments.Add(CreatePayment(1500m, PaymentType.Balance, PaymentTransactionStatus.Succeeded));
        var afterPartialBalance = AppointmentPaymentSummaryCalculator.Calculate(
            BusinessId,
            AppointmentId,
            totalAmount: 5000m,
            currency: "LKR",
            payments: payments,
            refunds: []);

        Assert.Equal(AppointmentPaymentStatus.PartiallyPaid, afterPartialBalance.Status);
        Assert.Equal(2500m, afterPartialBalance.DepositPaidAmount.Amount);
        Assert.Equal(4000m, afterPartialBalance.GrossPaidAmount.Amount);
        Assert.Equal(1000m, afterPartialBalance.RemainingBalance!.Amount);

        // 5. Final Balance installment (1,000) -> PartiallyPaid transitions to Paid with remainingBalance = 0
        payments.Add(CreatePayment(1000m, PaymentType.Balance, PaymentTransactionStatus.Succeeded));
        var settled = AppointmentPaymentSummaryCalculator.Calculate(
            BusinessId,
            AppointmentId,
            totalAmount: 5000m,
            currency: "LKR",
            payments: payments,
            refunds: []);

        Assert.Equal(AppointmentPaymentStatus.Paid, settled.Status);
        Assert.Equal(5000m, settled.TotalAmount.Amount);
        Assert.Equal(2500m, settled.DepositPaidAmount.Amount);
        Assert.Equal(5000m, settled.GrossPaidAmount.Amount);
        Assert.Equal(5000m, settled.PaidAmount.Amount);
        Assert.NotNull(settled.RemainingBalance);
        Assert.Equal(0m, settled.RemainingBalance.Amount);
    }

    [Fact]
    public async Task OverpaymentGuard_EnforcesTotalCapAcrossDepositsBalancesPendingReservationsAndD9Refunds()
    {
        var store = new InMemoryStatefulPaymentStore(
            businessId: BusinessId,
            appointmentId: AppointmentId,
            totalAmount: 5000m,
            currency: "LKR");
        var service = new PaymentService(store);

        // 1. Record Deposit #1 (1,500) + Deposit #2 (1,000) = 2,500 settled
        await service.RecordAsync(
            BusinessId,
            new RecordPaymentRequest(AppointmentId, 1500m, PaymentType.Deposit, PaymentMethod.Cash));
        await service.RecordAsync(
            BusinessId,
            new RecordPaymentRequest(AppointmentId, 1000m, PaymentType.Deposit, PaymentMethod.CardTerminal));

        // 2. Pending Balance (1,500) reserves against TotalAmount -> remaining capacity is 1,000
        await service.RecordAsync(
            BusinessId,
            new RecordPaymentRequest(
                AppointmentId,
                1500m,
                PaymentType.Balance,
                PaymentMethod.BankTransfer,
                PaymentTransactionStatus.Pending));

        // 3. Attempting Balance of 1,000.01 exceeds TotalAmount (2,500 + 1,500 + 1,000.01 > 5,000) -> 400
        var overPayEx = await Assert.ThrowsAsync<AppValidationException>(() =>
            service.RecordAsync(
                BusinessId,
                new RecordPaymentRequest(AppointmentId, 1000.01m, PaymentType.Balance, PaymentMethod.Cash)));
        Assert.True(overPayEx.Errors.ContainsKey("amount"));

        // 4. Exact remaining Balance of 1,000 succeeds -> 5,000 reserved
        await service.RecordAsync(
            BusinessId,
            new RecordPaymentRequest(AppointmentId, 1000m, PaymentType.Balance, PaymentMethod.Cash));

        // 5. Pending / Failed refunds do NOT free capacity (D9 / Q15)
        store.AddRefund(amount: 500m, RefundStatus.Pending);
        store.AddRefund(amount: 500m, RefundStatus.Failed);

        await Assert.ThrowsAsync<AppValidationException>(() =>
            service.RecordAsync(
                BusinessId,
                new RecordPaymentRequest(AppointmentId, 500m, PaymentType.Balance, PaymentMethod.Cash)));

        // 6. Succeeded refund of 500 DOES reduce netSettled and frees 500 capacity (D9)
        store.AddRefund(amount: 500m, RefundStatus.Succeeded);

        var reCollected = await service.RecordAsync(
            BusinessId,
            new RecordPaymentRequest(AppointmentId, 500m, PaymentType.Balance, PaymentMethod.Cash));
        Assert.Equal(500m, reCollected.Amount.Amount);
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

    private sealed class InMemoryStatefulPaymentStore(
        Guid businessId,
        Guid appointmentId,
        decimal totalAmount,
        string currency) : IPaymentStore
    {
        private readonly List<PaymentToPersist> _payments = [];
        private readonly List<(decimal Amount, RefundStatus Status)> _refunds = [];

        public void AddRefund(decimal amount, RefundStatus status)
            => _refunds.Add((amount, status));

        public Task<bool> BusinessExistsAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult(id == businessId);

        public Task<string?> GetBusinessTimeZoneAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult<string?>(id == businessId ? "UTC" : null);

        public Task<TResult> ExecuteInTransactionAsync<TResult>(
            Func<CancellationToken, Task<TResult>> action,
            CancellationToken cancellationToken = default)
            => action(cancellationToken);

        public Task<LockedAppointmentPaymentTarget?> LockAppointmentForPaymentAsync(
            Guid bId,
            Guid aId,
            CancellationToken cancellationToken = default)
        {
            if (bId != businessId || aId != appointmentId)
            {
                return Task.FromResult<LockedAppointmentPaymentTarget?>(null);
            }

            return Task.FromResult<LockedAppointmentPaymentTarget?>(
                new LockedAppointmentPaymentTarget(appointmentId, businessId, totalAmount, currency));
        }

        public Task<ReservedPaymentTotals> GetReservedPaymentTotalsAsync(
            Guid bId,
            Guid aId,
            CancellationToken cancellationToken = default)
        {
            var grossSucceeded = _payments
                .Where(p => p.PaymentStatus == PaymentTransactionStatus.Succeeded)
                .Sum(p => p.Amount);

            var pendingReserved = _payments
                .Where(p => p.PaymentStatus == PaymentTransactionStatus.Pending)
                .Sum(p => p.Amount);

            var refundedSucceeded = _refunds
                .Where(r => r.Status == RefundStatus.Succeeded)
                .Sum(r => r.Amount);

            return Task.FromResult(new ReservedPaymentTotals(
                grossSucceeded,
                refundedSucceeded,
                pendingReserved));
        }

        public Task<PaymentResponse> PersistPaymentAsync(
            PaymentToPersist payment,
            CancellationToken cancellationToken = default)
        {
            _payments.Add(payment);
            var now = DateTimeOffset.UtcNow;
            return Task.FromResult(new PaymentResponse(
                Id: Guid.NewGuid(),
                BusinessId: payment.BusinessId,
                AppointmentId: payment.AppointmentId,
                Amount: new MoneyResponse(payment.Amount, payment.Currency),
                PaymentType: payment.PaymentType,
                PaymentMethod: payment.PaymentMethod,
                PaymentStatus: payment.PaymentStatus,
                Notes: payment.Notes,
                PaymentProvider: null,
                ProviderReference: payment.ProviderReference,
                PaidAtUtc: payment.PaidAtUtc,
                CreatedAtUtc: now,
                UpdatedAtUtc: now));
        }

        public Task<PaymentResponse?> GetByIdAsync(
            Guid bId,
            Guid paymentId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<PaymentResponse?>(null);

        public Task<PagedResponse<PaymentResponse>> ListAsync(
            PaymentListFilter filter,
            CancellationToken cancellationToken = default)
            => Task.FromResult(PagedResponse<PaymentResponse>.Create([], filter.Paging, 0));
    }
}
