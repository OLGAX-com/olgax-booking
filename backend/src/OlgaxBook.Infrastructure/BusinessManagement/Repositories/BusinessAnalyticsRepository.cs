using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.BusinessManagement.Analytics.Abstractions;
using OlgaxBook.Application.BusinessManagement.Analytics.Contracts;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.BusinessManagement.Repositories;

/// <summary>
/// Read-only EF Core analytics queries strictly scoped by <c>BusinessId</c> (<c>M5-F02</c>, <c>M5-F03</c>, <c>M5-F07</c>, <c>M5-F08</c>).
/// </summary>
public sealed class BusinessAnalyticsRepository : IBusinessAnalyticsRepository
{
    private readonly OlgaxBookDbContext _dbContext;

    public BusinessAnalyticsRepository(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<AnalyticsBusinessInfo?> GetBusinessInfoAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Businesses
            .AsNoTracking()
            .Where(b => b.Id == businessId)
            .Select(b => new AnalyticsBusinessInfo(
                b.Id,
                b.Name,
                b.TimeZone,
                b.Currency))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AnalyticsAppointmentRow>> GetAppointmentsInRangeAsync(
        Guid businessId,
        DateTimeOffset startUtc,
        DateTimeOffset endExclusiveUtc,
        CancellationToken cancellationToken = default)
    {
        var rawAppointments = await _dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.BusinessId == businessId
                     && a.StartAt >= startUtc
                     && a.StartAt < endExclusiveUtc)
            .OrderBy(a => a.StartAt)
            .Select(a => new
            {
                a.Id,
                a.StartAt,
                a.EndAt,
                a.Status,
                a.BookingSource,
                a.Currency,
                a.TotalAmount,
                CustomerName = a.BusinessCustomer.FullName,
                Services = a.AppointmentServices
                    .OrderBy(s => s.SequenceOrder)
                    .Select(s => s.ServiceNameSnapshot)
                    .ToList(),
                StaffNames = a.AppointmentServices
                    .OrderBy(s => s.SequenceOrder)
                    .Select(s => s.StaffMember.FullName)
                    .ToList(),
                SettledPayments = a.Payments
                    .Where(p => p.PaymentStatus == PaymentTransactionStatus.Succeeded)
                    .Select(p => p.Amount)
                    .Sum(),
                SettledRefunds = a.Payments
                    .SelectMany(p => p.Refunds)
                    .Where(r => r.Status == RefundStatus.Succeeded)
                    .Select(r => r.Amount)
                    .Sum()
            })
            .ToListAsync(cancellationToken);

        return rawAppointments
            .Select(a => new AnalyticsAppointmentRow(
                AppointmentId: a.Id,
                StartAt: a.StartAt,
                EndAt: a.EndAt,
                Status: a.Status,
                BookingSource: a.BookingSource,
                Currency: a.Currency,
                TotalAmount: a.TotalAmount,
                SettledNetAmount: Math.Max(0m, a.SettledPayments - a.SettledRefunds),
                CustomerName: a.CustomerName,
                ServiceSummary: string.Join(" + ", a.Services.Where(s => !string.IsNullOrWhiteSpace(s))),
                StaffSummary: string.Join(", ", a.StaffNames.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase))))
            .ToList();
    }

    public async Task<IReadOnlyList<AnalyticsAppointmentLineRow>> GetAppointmentLinesInRangeAsync(
        Guid businessId,
        DateTimeOffset startUtc,
        DateTimeOffset endExclusiveUtc,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.AppointmentServices
            .AsNoTracking()
            .Where(line => line.BusinessId == businessId
                        && line.Appointment.StartAt >= startUtc
                        && line.Appointment.StartAt < endExclusiveUtc)
            .Select(line => new AnalyticsAppointmentLineRow(
                line.AppointmentId,
                line.ServiceId,
                line.ServiceNameSnapshot,
                line.Service.IsActive,
                line.StaffMemberId,
                line.StaffMember.FullName,
                line.StaffMember.JobTitle,
                line.StaffMember.IsActive,
                line.DurationMinutesSnapshot,
                line.UnitPriceSnapshot,
                line.Appointment.Status))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AnalyticsPaymentRow>> GetPaymentsInRangeAsync(
        Guid businessId,
        DateTimeOffset startUtc,
        DateTimeOffset endExclusiveUtc,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Payments
            .AsNoTracking()
            .Where(p => p.BusinessId == businessId
                     && (p.PaidAt ?? p.CreatedAt) >= startUtc
                     && (p.PaidAt ?? p.CreatedAt) < endExclusiveUtc)
            .OrderByDescending(p => p.PaidAt ?? p.CreatedAt)
            .Select(p => new AnalyticsPaymentRow(
                p.Id,
                p.AppointmentId,
                p.Amount,
                p.Currency,
                p.PaymentType,
                p.PaymentStatus,
                p.PaymentMethod,
                p.PaidAt ?? p.CreatedAt,
                p.Appointment.BusinessCustomer.FullName))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AnalyticsRefundRow>> GetRefundsInRangeAsync(
        Guid businessId,
        DateTimeOffset startUtc,
        DateTimeOffset endExclusiveUtc,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Refunds
            .AsNoTracking()
            .Where(r => r.BusinessId == businessId
                     && r.CreatedAt >= startUtc
                     && r.CreatedAt < endExclusiveUtc)
            .Select(r => new AnalyticsRefundRow(
                r.Id,
                r.PaymentId,
                r.Amount,
                r.Payment.Currency,
                r.Status,
                r.CreatedAt))
            .ToListAsync(cancellationToken);
    }
}
