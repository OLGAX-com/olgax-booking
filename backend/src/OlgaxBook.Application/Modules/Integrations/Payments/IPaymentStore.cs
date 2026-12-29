using OlgaxBook.Application.Common.Contracts;

namespace OlgaxBook.Application.Modules.Integrations.Payments;

/// <summary>
/// Persistence abstraction for recording and querying business-scoped payments (<c>M4-F04</c> / <c>Q15</c>).
/// </summary>
public interface IPaymentStore
{
    Task<bool> BusinessExistsAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);

    Task<string?> GetBusinessTimeZoneAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);

    Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> action,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Acquires a PostgreSQL <c>SELECT ... FOR UPDATE</c> lock on the parent appointment row
    /// strictly scoped to <paramref name="businessId"/> (<c>Q15</c>, <c>D8</c>).
    /// Returns <c>null</c> if the appointment does not exist within <paramref name="businessId"/>.
    /// </summary>
    Task<LockedAppointmentPaymentTarget?> LockAppointmentForPaymentAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Computes <c>gross_succeeded</c>, <c>refunded_succeeded</c>, and <c>pending_reserved</c>
    /// for the locked appointment (<c>Q15</c>).
    /// </summary>
    Task<ReservedPaymentTotals> GetReservedPaymentTotalsAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default);

    Task<PaymentResponse> PersistPaymentAsync(
        PaymentToPersist payment,
        CancellationToken cancellationToken = default);

    Task<PaymentResponse?> GetByIdAsync(
        Guid businessId,
        Guid paymentId,
        CancellationToken cancellationToken = default);

    Task<PagedResponse<PaymentResponse>> ListAsync(
        PaymentListFilter filter,
        CancellationToken cancellationToken = default);
}
