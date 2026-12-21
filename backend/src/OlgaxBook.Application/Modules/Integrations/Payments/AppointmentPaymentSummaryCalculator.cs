using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Validation;
using OlgaxBook.Domain.Modules.Integrations.Enums;

namespace OlgaxBook.Application.Modules.Integrations.Payments;

/// <summary>
/// Pure deterministic calculator implementing the two-tier payment summary and
/// 7-status <c>Q16</c> precedence rules (<c>D4</c>, <c>D6</c>, <c>D9</c>, <c>Q16</c>).
/// </summary>
public static class AppointmentPaymentSummaryCalculator
{
    public static AppointmentPaymentSummaryResponse Calculate(AppointmentPaymentSummaryData data)
    {
        ArgumentNullException.ThrowIfNull(data);

        return Calculate(
            businessId: data.BusinessId,
            appointmentId: data.AppointmentId,
            totalAmount: data.TotalAmount,
            currency: data.Currency,
            payments: data.Payments,
            refunds: data.Refunds);
    }

    public static AppointmentPaymentSummaryResponse Calculate(
        Guid businessId,
        Guid appointmentId,
        decimal totalAmount,
        string currency,
        IReadOnlyList<PaymentResponse>? payments,
        IReadOnlyList<PaymentRefundSummaryDto>? refunds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(totalAmount);

        var normalizedCurrency = string.IsNullOrWhiteSpace(currency)
            ? CommonValidationRules.MvpCurrencyCode
            : currency.Trim().ToUpperInvariant();

        var safePayments = payments ?? [];
        var safeRefunds = refunds ?? [];

        // Pending, Failed, and Cancelled transactions contribute 0 to settled paid amounts (D4 / M4-F04 AC).
        var grossPaid = safePayments
            .Where(p => p.PaymentStatus == PaymentTransactionStatus.Succeeded)
            .Sum(p => p.Amount.Amount);

        var depositPaid = safePayments
            .Where(p =>
                p.PaymentStatus == PaymentTransactionStatus.Succeeded &&
                p.PaymentType == PaymentType.Deposit)
            .Sum(p => p.Amount.Amount);

        // Only Succeeded refunds reduce net settled totals (D9).
        var refundedSucceeded = safeRefunds
            .Where(r => r.Status == RefundStatus.Succeeded)
            .Sum(r => r.Amount.Amount);

        var netPaid = Math.Max(0m, grossPaid - refundedSucceeded);

        var hasSucceededRefunds = refundedSucceeded > 0m;
        var hasPendingPayment = safePayments.Any(p => p.PaymentStatus == PaymentTransactionStatus.Pending);
        var hasFailedPayment = safePayments.Any(p => p.PaymentStatus == PaymentTransactionStatus.Failed);

        var status = DeriveAggregateStatus(
            totalAmount: totalAmount,
            netSettled: netPaid,
            hasSucceededRefunds: hasSucceededRefunds,
            hasPendingPayment: hasPendingPayment,
            hasFailedPayment: hasFailedPayment);

        // Omit remainingBalance completely when fully refunded (T-M4F04-3 AC & first-vertical-slice-api-contracts.md).
        MoneyResponse? remainingBalance = status == AppointmentPaymentStatus.Refunded
            ? null
            : new MoneyResponse(Math.Max(0m, totalAmount - netPaid), normalizedCurrency);

        return new AppointmentPaymentSummaryResponse(
            AppointmentId: appointmentId,
            BusinessId: businessId,
            Status: status,
            TotalAmount: new MoneyResponse(totalAmount, normalizedCurrency),
            PaidAmount: new MoneyResponse(netPaid, normalizedCurrency),
            GrossPaidAmount: new MoneyResponse(grossPaid, normalizedCurrency),
            DepositPaidAmount: new MoneyResponse(depositPaid, normalizedCurrency),
            RefundedAmount: new MoneyResponse(refundedSucceeded, normalizedCurrency),
            NetPaidAmount: new MoneyResponse(netPaid, normalizedCurrency),
            RemainingBalance: remainingBalance,
            Payments: safePayments,
            Refunds: safeRefunds);
    }

    /// <summary>
    /// Evaluates the approved 7-priority <c>Q16</c> precedence table (<c>physical-database-schema.md</c> §11.3).
    /// </summary>
    public static AppointmentPaymentStatus DeriveAggregateStatus(
        decimal totalAmount,
        decimal netSettled,
        bool hasSucceededRefunds,
        bool hasPendingPayment,
        bool hasFailedPayment)
    {
        // Priority 1: paid (includes zero-amount appointments with no pending/failed payments)
        if ((totalAmount > 0m && netSettled >= totalAmount && !hasSucceededRefunds) ||
            (totalAmount == 0m && !hasPendingPayment && !hasFailedPayment))
        {
            return AppointmentPaymentStatus.Paid;
        }

        // Priority 2: partiallyRefunded (includes partial refund followed by re-payment per Q16 worked example)
        if (hasSucceededRefunds && netSettled > 0m)
        {
            return AppointmentPaymentStatus.PartiallyRefunded;
        }

        // Priority 3: pending (includes full refund followed by a new pending payment in flight per Q16)
        if (netSettled == 0m && hasPendingPayment)
        {
            return AppointmentPaymentStatus.Pending;
        }

        // Priority 4: refunded (all settled funds refunded and no new pending payment in flight)
        if (hasSucceededRefunds && netSettled == 0m && !hasPendingPayment)
        {
            return AppointmentPaymentStatus.Refunded;
        }

        // Priority 5: partiallyPaid (stays partiallyPaid even if a subsequent balance attempt failed per D4)
        if (netSettled > 0m && netSettled < totalAmount && !hasSucceededRefunds)
        {
            return AppointmentPaymentStatus.PartiallyPaid;
        }

        // Priority 6: failed (one or more failed attempts, zero settled funds, and no pending payment)
        if (netSettled == 0m && !hasPendingPayment && hasFailedPayment)
        {
            return AppointmentPaymentStatus.Failed;
        }

        // Priority 7: unpaid (no payment attempts, or only cancelled attempts)
        return AppointmentPaymentStatus.Unpaid;
    }
}
