using System.Text.Json.Serialization;

using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Domain.Modules.Integrations.Enums;

namespace OlgaxBook.Application.Modules.Integrations.Payments;

/// <summary>
/// Summary of a refund entry attached to a payment in <see cref="AppointmentPaymentSummaryResponse"/> (<c>D9</c>).
/// </summary>
public sealed record PaymentRefundSummaryDto(
    Guid Id,
    Guid PaymentId,
    MoneyResponse Amount,
    RefundStatus Status,
    string? Reason,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

/// <summary>
/// Two-tier appointment payment summary (<c>M4-F04</c> / <c>T-M4F04-3</c>, <c>D4</c>, <c>D6</c>, <c>D9</c>, <c>Q16</c>).
/// <see cref="RemainingBalance"/> is omitted from JSON when <see cref="Status"/> is <see cref="AppointmentPaymentStatus.Refunded"/>.
/// </summary>
public sealed record AppointmentPaymentSummaryResponse(
    Guid AppointmentId,
    Guid BusinessId,
    AppointmentPaymentStatus Status,
    MoneyResponse TotalAmount,
    MoneyResponse PaidAmount,
    MoneyResponse GrossPaidAmount,
    MoneyResponse DepositPaidAmount,
    MoneyResponse RefundedAmount,
    MoneyResponse NetPaidAmount,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    MoneyResponse? RemainingBalance,
    IReadOnlyList<PaymentResponse> Payments,
    IReadOnlyList<PaymentRefundSummaryDto> Refunds);

/// <summary>
/// Persistence projection loaded by <see cref="IPaymentSummaryStore"/> for deriving an appointment's payment summary.
/// </summary>
public sealed record AppointmentPaymentSummaryData(
    Guid AppointmentId,
    Guid BusinessId,
    decimal TotalAmount,
    string Currency,
    IReadOnlyList<Guid> AssignedStaffMemberIds,
    IReadOnlyList<PaymentResponse> Payments,
    IReadOnlyList<PaymentRefundSummaryDto> Refunds);
