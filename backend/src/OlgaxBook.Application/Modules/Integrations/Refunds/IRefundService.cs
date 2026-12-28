namespace OlgaxBook.Application.Modules.Integrations.Refunds;

/// <summary>
/// Application use-case contract for manual refund recording (<c>M4-F06</c> / <c>T-M4F06-1</c>).
/// </summary>
public interface IRefundService
{
    Task<RefundResponse> RecordRefundAsync(
        Guid businessId,
        Guid paymentId,
        CreateRefundRequest request,
        CancellationToken cancellationToken = default);
}
