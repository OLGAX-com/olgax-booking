using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Domain.Modules.Integrations.Enums;

namespace OlgaxBook.Application.Modules.Integrations.Payments;

/// <summary>
/// API response representation of a business-scoped payment transaction (<c>M4-F04</c> / <c>T-M4F04-1</c>).
/// Uses canonical <c>D6</c> <see cref="MoneyResponse"/> and <c>D4</c> <c>camelCase</c> enum values.
/// </summary>
public sealed record PaymentResponse(
    Guid Id,
    Guid BusinessId,
    Guid AppointmentId,
    MoneyResponse Amount,
    PaymentType PaymentType,
    PaymentMethod PaymentMethod,
    PaymentTransactionStatus PaymentStatus,
    string? Notes,
    string? PaymentProvider,
    string? ProviderReference,
    DateTimeOffset? PaidAtUtc,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

/// <summary>
/// Request payload for recording a manual/offline payment transaction
/// (<c>POST /api/v1/businesses/{businessId}/payments</c>).
/// </summary>
public sealed record RecordPaymentRequest(
    Guid AppointmentId,
    decimal Amount,
    PaymentType? PaymentType,
    PaymentMethod? PaymentMethod,
    PaymentTransactionStatus? PaymentStatus = PaymentTransactionStatus.Succeeded,
    string? Currency = null,
    string? Notes = null,
    string? ProviderReference = null);

/// <summary>
/// Query parameters for paginated, filterable, and sortable payment listing
/// (<c>GET /api/v1/businesses/{businessId}/payments</c>).
/// </summary>
public sealed record ListPaymentsQuery : PagedSortQuery
{
    public Guid? AppointmentId { get; init; }

    public string? PaymentStatus { get; init; }

    public string? PaymentType { get; init; }

    public string? PaymentMethod { get; init; }

    public string? Search { get; init; }

    public DateOnly? StartDate { get; init; }

    public DateOnly? EndDate { get; init; }
}

/// <summary>
/// Snapshot of the target appointment row locked via <c>SELECT ... FOR UPDATE</c> during payment creation (<c>Q15</c>).
/// </summary>
public sealed record LockedAppointmentPaymentTarget(
    Guid AppointmentId,
    Guid BusinessId,
    decimal TotalAmount,
    string Currency);

/// <summary>
/// Settled and pending-reserved monetary totals for an appointment (<c>Q15</c>).
/// </summary>
public sealed record ReservedPaymentTotals(
    decimal GrossSucceeded,
    decimal RefundedSucceeded,
    decimal PendingReserved);

/// <summary>
/// Validated payment creation command passed to <see cref="IPaymentStore"/>.
/// </summary>
public sealed record PaymentToPersist(
    Guid BusinessId,
    Guid AppointmentId,
    decimal Amount,
    string Currency,
    PaymentType PaymentType,
    PaymentMethod PaymentMethod,
    PaymentTransactionStatus PaymentStatus,
    string? Notes,
    string? ProviderReference,
    DateTimeOffset? PaidAtUtc);

/// <summary>
/// Validated filter and pagination parameters passed to <see cref="IPaymentStore.ListAsync"/>.
/// </summary>
public sealed record PaymentListFilter(
    Guid BusinessId,
    Guid? AppointmentId,
    PaymentTransactionStatus? PaymentStatus,
    PaymentType? PaymentType,
    PaymentMethod? PaymentMethod,
    PagedSortQuery Paging,
    string? Search = null,
    DateTimeOffset? CreatedFromUtcInclusive = null,
    DateTimeOffset? CreatedToUtcExclusive = null);
