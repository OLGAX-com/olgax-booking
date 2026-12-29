using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Modules.Integrations.Payments;
using OlgaxBook.Domain.Modules.Integrations.Enums;

namespace OlgaxBook.UnitTests.Modules.Integrations;

public sealed class PaymentServiceTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-0.01)]
    [InlineData(-500)]
    public async Task RecordAsync_WithNonPositiveAmount_ThrowsValidationException(decimal invalidAmount)
    {
        var store = new FakePaymentStore();
        var service = new PaymentService(store);

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            service.RecordAsync(
                Guid.NewGuid(),
                new RecordPaymentRequest(
                    AppointmentId: Guid.NewGuid(),
                    Amount: invalidAmount,
                    PaymentType: PaymentType.Deposit,
                    PaymentMethod: PaymentMethod.Cash)));

        Assert.True(ex.Errors.ContainsKey("amount"));
    }

    [Fact]
    public async Task RecordAsync_WithMoreThanTwoDecimalPlaces_ThrowsValidationException()
    {
        var store = new FakePaymentStore();
        var service = new PaymentService(store);

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            service.RecordAsync(
                Guid.NewGuid(),
                new RecordPaymentRequest(
                    AppointmentId: Guid.NewGuid(),
                    Amount: 125.555m,
                    PaymentType: PaymentType.Full,
                    PaymentMethod: PaymentMethod.CardTerminal)));

        Assert.True(ex.Errors.ContainsKey("amount"));
    }

    [Fact]
    public async Task RecordAsync_WhenMissingPaymentTypeOrMethod_ThrowsValidationException()
    {
        var store = new FakePaymentStore();
        var service = new PaymentService(store);

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            service.RecordAsync(
                Guid.NewGuid(),
                new RecordPaymentRequest(
                    AppointmentId: Guid.NewGuid(),
                    Amount: 1000m,
                    PaymentType: null,
                    PaymentMethod: null)));

        Assert.True(ex.Errors.ContainsKey("paymentType"));
        Assert.True(ex.Errors.ContainsKey("paymentMethod"));
    }

    [Fact]
    public async Task RecordAsync_WhenAppointmentMissingOrCrossBusiness_ThrowsNotFoundException()
    {
        var store = new FakePaymentStore { LockedTarget = null };
        var service = new PaymentService(store);

        var ex = await Assert.ThrowsAsync<NotFoundException>(() =>
            service.RecordAsync(
                Guid.NewGuid(),
                new RecordPaymentRequest(
                    AppointmentId: Guid.NewGuid(),
                    Amount: 1000m,
                    PaymentType: PaymentType.Full,
                    PaymentMethod: PaymentMethod.Cash,
                    Currency: "USD"))); // Even with mismatched currency, cross-tenant ID must return 404 without leaking

        Assert.Equal("APPOINTMENT_NOT_FOUND", ex.ErrorCode);
    }

    [Theory]
    [InlineData("USD")]
    [InlineData("EUR")]
    [InlineData("   ")]
    [InlineData("LK")]
    public async Task RecordAsync_WithMismatchedOrUnsupportedCurrency_ThrowsValidationException(string badCurrency)
    {
        var businessId = Guid.NewGuid();
        var appointmentId = Guid.NewGuid();
        var store = new FakePaymentStore
        {
            LockedTarget = new LockedAppointmentPaymentTarget(appointmentId, businessId, 5000m, "LKR")
        };
        var service = new PaymentService(store);

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            service.RecordAsync(
                businessId,
                new RecordPaymentRequest(
                    AppointmentId: appointmentId,
                    Amount: 1500m,
                    PaymentType: PaymentType.Deposit,
                    PaymentMethod: PaymentMethod.Cash,
                    Currency: badCurrency)));

        Assert.True(ex.Errors.ContainsKey("currency"));
    }

    [Fact]
    public async Task RecordAsync_EnforcesQ15OverpaymentReservationAndRefundRules()
    {
        var businessId = Guid.NewGuid();
        var appointmentId = Guid.NewGuid();

        // Total = 5000, GrossSucceeded = 3000, RefundedSucceeded = 1000 -> netSettled = 2000; PendingReserved = 1500 -> remaining = 1500
        var store = new FakePaymentStore
        {
            LockedTarget = new LockedAppointmentPaymentTarget(appointmentId, businessId, 5000m, "LKR"),
            Totals = new ReservedPaymentTotals(
                GrossSucceeded: 3000m,
                RefundedSucceeded: 1000m,
                PendingReserved: 1500m)
        };
        var service = new PaymentService(store);

        // 1. Exceeding remaining 1500 -> throws 400 validation error
        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            service.RecordAsync(
                businessId,
                new RecordPaymentRequest(
                    AppointmentId: appointmentId,
                    Amount: 1500.01m,
                    PaymentType: PaymentType.Balance,
                    PaymentMethod: PaymentMethod.BankTransfer,
                    PaymentStatus: PaymentTransactionStatus.Succeeded,
                    Currency: " lkr ")));

        Assert.True(ex.Errors.ContainsKey("amount"));

        // 2. Failed attempt for 5000 is allowed (Q15 rule 3: failed attempts contribute 0 to reservation) and sets PaidAtUtc = null
        var failedPayment = await service.RecordAsync(
            businessId,
            new RecordPaymentRequest(
                AppointmentId: appointmentId,
                Amount: 5000m,
                PaymentType: PaymentType.Full,
                PaymentMethod: PaymentMethod.CardTerminal,
                PaymentStatus: PaymentTransactionStatus.Failed,
                Currency: "LKR"));

        Assert.Equal(PaymentTransactionStatus.Failed, failedPayment.PaymentStatus);
        Assert.Null(failedPayment.PaidAtUtc);

        // 3. Exact remaining 1500 succeeded payment succeeds and stamps PaidAtUtc
        var succeededPayment = await service.RecordAsync(
            businessId,
            new RecordPaymentRequest(
                AppointmentId: appointmentId,
                Amount: 1500m,
                PaymentType: PaymentType.Balance,
                PaymentMethod: PaymentMethod.Cash,
                PaymentStatus: PaymentTransactionStatus.Succeeded,
                Currency: "lkr",
                Notes: "  Final cash balance  ",
                ProviderReference: "  RCPT-42  "));

        Assert.Equal(1500m, succeededPayment.Amount.Amount);
        Assert.Equal("LKR", succeededPayment.Amount.Currency);
        Assert.Equal("Final cash balance", succeededPayment.Notes);
        Assert.Equal("RCPT-42", succeededPayment.ProviderReference);
        Assert.NotNull(succeededPayment.PaidAtUtc);
    }

    [Fact]
    public async Task ListAsync_WithInvalidFiltersOrSort_ThrowsValidationException()
    {
        var store = new FakePaymentStore { BusinessExists = true };
        var service = new PaymentService(store);

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            service.ListAsync(
                Guid.NewGuid(),
                new ListPaymentsQuery
                {
                    Page = 0,
                    PageSize = 500,
                    SortBy = "secretColumn",
                    PaymentStatus = "invalidStatus",
                    PaymentType = "999",
                    PaymentMethod = "crypto"
                }));

        Assert.True(ex.Errors.ContainsKey("page"));
        Assert.True(ex.Errors.ContainsKey("pageSize"));
        Assert.True(ex.Errors.ContainsKey("sortBy"));
        Assert.True(ex.Errors.ContainsKey("paymentStatus"));
        Assert.True(ex.Errors.ContainsKey("paymentType"));
        Assert.True(ex.Errors.ContainsKey("paymentMethod"));
    }

    private sealed class FakePaymentStore : IPaymentStore
    {
        public bool BusinessExists { get; set; } = true;

        public LockedAppointmentPaymentTarget? LockedTarget { get; set; }

        public ReservedPaymentTotals Totals { get; set; } = new(0m, 0m, 0m);

        public Task<bool> BusinessExistsAsync(Guid businessId, CancellationToken cancellationToken = default)
            => Task.FromResult(BusinessExists);

        public Task<string?> GetBusinessTimeZoneAsync(Guid businessId, CancellationToken cancellationToken = default)
            => Task.FromResult<string?>(BusinessExists ? "UTC" : null);

        public Task<TResult> ExecuteInTransactionAsync<TResult>(
            Func<CancellationToken, Task<TResult>> action,
            CancellationToken cancellationToken = default)
            => action(cancellationToken);

        public Task<LockedAppointmentPaymentTarget?> LockAppointmentForPaymentAsync(
            Guid businessId,
            Guid appointmentId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(LockedTarget);

        public Task<ReservedPaymentTotals> GetReservedPaymentTotalsAsync(
            Guid businessId,
            Guid appointmentId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Totals);

        public Task<PaymentResponse> PersistPaymentAsync(
            PaymentToPersist payment,
            CancellationToken cancellationToken = default)
        {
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
            Guid businessId,
            Guid paymentId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<PaymentResponse?>(null);

        public Task<PagedResponse<PaymentResponse>> ListAsync(
            PaymentListFilter filter,
            CancellationToken cancellationToken = default)
            => Task.FromResult(PagedResponse<PaymentResponse>.Create([], filter.Paging, 0));
    }
}
