using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Domain.Modules.Integrations.Enums;

namespace OlgaxBook.Application.Modules.Integrations.Refunds;

/// <summary>
/// Request payload for recording a manual full or partial refund against a succeeded payment
/// (<c>POST /api/v1/businesses/{businessId}/payments/{paymentId}/refund</c>, <c>M4-F06</c> / <c>T-M4F06-1</c>).
/// </summary>
public sealed record CreateRefundRequest(
    decimal Amount,
    RefundStatus? Status = RefundStatus.Succeeded,
    string? Reason = null);

/// <summary>
/// API response representation of a dedicated <c>Refund</c> record (<c>M4-F06</c>, <c>D6</c>, <c>D9</c>, <c>Q11</c>).
/// </summary>
public sealed record RefundResponse(
    Guid Id,
    Guid BusinessId,
    Guid PaymentId,
    Guid AppointmentId,
    MoneyResponse Amount,
    RefundStatus Status,
    string? Reason,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

/// <summary>
/// Snapshot of the parent <c>payments</c> row locked via <c>SELECT ... FOR UPDATE</c> during refund creation (<c>D9</c>).
/// </summary>
public sealed record LockedPaymentRefundTarget(
    Guid PaymentId,
    Guid BusinessId,
    Guid AppointmentId,
    decimal CapturedAmount,
    string Currency,
    PaymentTransactionStatus PaymentStatus);

/// <summary>
/// Existing <c>succeeded</c> and <c>pending</c> refund totals against a locked parent payment (<c>D9</c>).
/// <c>failed</c> refunds are excluded because they neither reduce captured totals nor reserve refundable balance.
/// </summary>
public sealed record ReservedRefundTotals(
    decimal SucceededRefunds,
    decimal PendingRefunds);

/// <summary>
/// Validated refund creation command passed to <see cref="IRefundStore.PersistRefundAsync"/>.
/// </summary>
public sealed record RefundToPersist(
    Guid BusinessId,
    Guid PaymentId,
    Guid AppointmentId,
    decimal Amount,
    string Currency,
    RefundStatus Status,
    string? Reason);
