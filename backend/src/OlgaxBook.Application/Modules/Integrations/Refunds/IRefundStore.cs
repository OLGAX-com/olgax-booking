namespace OlgaxBook.Application.Modules.Integrations.Refunds;

/// <summary>
/// Persistence abstraction for transactional manual refund recording (<c>M4-F06</c> / <c>D9</c>).
/// </summary>
public interface IRefundStore
{
    Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> action,
        CancellationToken cancellationToken = default);

    Task<LockedPaymentRefundTarget?> LockPaymentForRefundAsync(
        Guid businessId,
        Guid paymentId,
        CancellationToken cancellationToken = default);

    Task<ReservedRefundTotals> GetReservedRefundTotalsAsync(
        Guid businessId,
        Guid paymentId,
        CancellationToken cancellationToken = default);

    Task<RefundResponse> PersistRefundAsync(
        RefundToPersist refund,
        CancellationToken cancellationToken = default);
}
