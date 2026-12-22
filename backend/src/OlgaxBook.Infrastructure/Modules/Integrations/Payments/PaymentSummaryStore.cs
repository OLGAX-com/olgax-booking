using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Modules.Integrations.Payments;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.Modules.Integrations.Payments;

/// <summary>
/// Read-only EF Core store for <see cref="IPaymentSummaryStore"/> (<c>M4-F04</c> / <c>T-M4F04-3</c>).
/// Strictly scoped by <c>BusinessId</c> (<c>D8</c>) and executes separate queries to avoid multi-collection cartesian explosion.
/// </summary>
public sealed class PaymentSummaryStore : IPaymentSummaryStore
{
    private readonly OlgaxBookDbContext _dbContext;

    public PaymentSummaryStore(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<AppointmentPaymentSummaryData?> GetAppointmentPaymentDataAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default)
    {
        var appointment = await _dbContext.Appointments
            .AsNoTracking()
            .Where(a =>
                a.BusinessId == businessId &&
                a.Id == appointmentId &&
                a.Business.IsActive)
            .Select(a => new
            {
                a.Id,
                a.BusinessId,
                a.TotalAmount,
                a.Currency,
                AssignedStaffIds = a.AppointmentServices
                    .Where(s => s.BusinessId == businessId)
                    .Select(s => s.StaffMemberId)
                    .ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (appointment is null)
        {
            return null;
        }

        var currency = appointment.Currency.Trim().ToUpperInvariant();

        var paymentEntities = await _dbContext.Payments
            .AsNoTracking()
            .Where(p => p.BusinessId == businessId && p.AppointmentId == appointmentId)
            .OrderBy(p => p.CreatedAt)
            .ThenBy(p => p.Id)
            .ToListAsync(cancellationToken);

        var payments = paymentEntities
            .Select(p => new PaymentResponse(
                Id: p.Id,
                BusinessId: p.BusinessId,
                AppointmentId: p.AppointmentId,
                Amount: new MoneyResponse(p.Amount, p.Currency.Trim().ToUpperInvariant()),
                PaymentType: p.PaymentType,
                PaymentMethod: p.PaymentMethod,
                PaymentStatus: p.PaymentStatus,
                Notes: p.Notes,
                PaymentProvider: p.PaymentProvider,
                ProviderReference: p.ProviderReference,
                PaidAtUtc: p.PaidAt,
                CreatedAtUtc: p.CreatedAt,
                UpdatedAtUtc: p.UpdatedAt))
            .ToArray();

        var refundEntities = await _dbContext.Refunds
            .AsNoTracking()
            .Where(r =>
                r.BusinessId == businessId &&
                r.Payment.BusinessId == businessId &&
                r.Payment.AppointmentId == appointmentId)
            .OrderBy(r => r.CreatedAt)
            .ThenBy(r => r.Id)
            .ToListAsync(cancellationToken);

        var refunds = refundEntities
            .Select(r => new PaymentRefundSummaryDto(
                Id: r.Id,
                PaymentId: r.PaymentId,
                Amount: new MoneyResponse(r.Amount, currency),
                Status: r.Status,
                Reason: r.Reason,
                CreatedAtUtc: r.CreatedAt,
                UpdatedAtUtc: r.UpdatedAt))
            .ToArray();

        return new AppointmentPaymentSummaryData(
            AppointmentId: appointment.Id,
            BusinessId: appointment.BusinessId,
            TotalAmount: appointment.TotalAmount,
            Currency: currency,
            AssignedStaffMemberIds: appointment.AssignedStaffIds.Distinct().ToArray(),
            Payments: payments,
            Refunds: refunds);
    }

    public async Task<Guid?> GetLinkedStaffMemberIdAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.StaffMembers
            .AsNoTracking()
            .Where(sm => sm.BusinessId == businessId && sm.IsActive && sm.UserId == userId)
            .Select(sm => (Guid?)sm.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
