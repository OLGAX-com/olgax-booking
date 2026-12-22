using OlgaxBook.Application.Common.Contracts;

namespace OlgaxBook.Application.Modules.Integrations.Payments;

/// <summary>
/// Application service for manual payment recording and transaction listing (<c>M4-F04</c> / <c>T-M4F04-1</c>).
/// </summary>
public interface IPaymentService
{
    Task<PaymentResponse> RecordAsync(
        Guid businessId,
        RecordPaymentRequest request,
        CancellationToken cancellationToken = default);

    Task<PaymentResponse> GetByIdAsync(
        Guid businessId,
        Guid paymentId,
        CancellationToken cancellationToken = default);

    Task<PagedResponse<PaymentResponse>> ListAsync(
        Guid businessId,
        ListPaymentsQuery query,
        CancellationToken cancellationToken = default);
}
