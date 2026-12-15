using Microsoft.EntityFrameworkCore;
using OlgaxBook.Application.BusinessManagement.Dashboard.Abstractions;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.BusinessManagement.Repositories;

/// <summary>
/// Read-only EF Core query repository for Module 5 Business Overview Dashboard (<c>M5-F01</c>).
/// Strictly scoped by <c>BusinessId</c>.
/// </summary>
public sealed class DashboardOverviewRepository : IDashboardOverviewRepository
{
    private readonly OlgaxBookDbContext _dbContext;

    public DashboardOverviewRepository(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<DashboardBusinessInfo?> GetBusinessInfoAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Businesses
            .AsNoTracking()
            .Where(b => b.Id == businessId)
            .Select(b => new DashboardBusinessInfo(
                b.Id,
                b.Name,
                b.TimeZone,
                b.Currency,
                b.IsActive))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<DashboardViewerInfo> GetViewerInfoAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var fullName = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.FullName)
            .SingleOrDefaultAsync(cancellationToken);

        var staffMemberId = await _dbContext.StaffMembers
            .AsNoTracking()
            .Where(s => s.BusinessId == businessId && s.UserId == userId && s.IsActive)
            .Select(s => (Guid?)s.Id)
            .FirstOrDefaultAsync(cancellationToken);

        var trimmedFullName = string.IsNullOrWhiteSpace(fullName) ? "Team Member" : fullName.Trim();
        var displayName = trimmedFullName.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];

        return new DashboardViewerInfo(displayName, trimmedFullName, staffMemberId);
    }

    public async Task<IReadOnlyList<DashboardAppointmentData>> GetAppointmentsInRangeAsync(
        Guid businessId,
        DateTimeOffset fromUtcInclusive,
        DateTimeOffset toUtcExclusive,
        Guid? staffMemberIdFilter,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Appointments
            .AsNoTracking()
            .Where(a =>
                a.BusinessId == businessId &&
                a.StartAt >= fromUtcInclusive &&
                a.StartAt < toUtcExclusive);

        if (staffMemberIdFilter.HasValue)
        {
            var staffId = staffMemberIdFilter.Value;
            query = query.Where(a => a.AppointmentServices.Any(s => s.StaffMemberId == staffId));
        }

        return await ProjectAppointments(query)
            .OrderBy(a => a.StartAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<DashboardAppointmentData>> GetUpcomingAppointmentsAsync(
        Guid businessId,
        DateTimeOffset fromUtcInclusive,
        Guid? staffMemberIdFilter,
        int limit,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Appointments
            .AsNoTracking()
            .Where(a =>
                a.BusinessId == businessId &&
                a.StartAt >= fromUtcInclusive &&
                a.Status != AppointmentStatus.Cancelled &&
                a.Status != AppointmentStatus.NoShow);

        if (staffMemberIdFilter.HasValue)
        {
            var staffId = staffMemberIdFilter.Value;
            query = query.Where(a => a.AppointmentServices.Any(s => s.StaffMemberId == staffId));
        }

        return await ProjectAppointments(query)
            .OrderBy(a => a.StartAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<decimal> GetSettledRevenueAsync(
        Guid businessId,
        DateTimeOffset fromUtcInclusive,
        DateTimeOffset toUtcExclusive,
        CancellationToken cancellationToken = default)
    {
        var succeeded = await _dbContext.Payments
            .AsNoTracking()
            .Where(p =>
                p.BusinessId == businessId &&
                p.PaymentStatus == PaymentTransactionStatus.Succeeded &&
                (p.PaidAt ?? p.CreatedAt) >= fromUtcInclusive &&
                (p.PaidAt ?? p.CreatedAt) < toUtcExclusive)
            .Select(p => p.Amount)
            .ToListAsync(cancellationToken);

        return succeeded.Sum();
    }

    public async Task<DashboardSetupStateData> GetSetupStateAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        var servicesCount = await _dbContext.Services
            .AsNoTracking()
            .CountAsync(s => s.BusinessId == businessId && s.IsActive, cancellationToken);

        var staffCount = await _dbContext.StaffMembers
            .AsNoTracking()
            .CountAsync(s => s.BusinessId == businessId && s.IsActive, cancellationToken);

        var customersCount = await _dbContext.BusinessCustomers
            .AsNoTracking()
            .CountAsync(c => c.BusinessId == businessId, cancellationToken);

        var hasOperatingHours = await _dbContext.BusinessOperatingHours
            .AsNoTracking()
            .AnyAsync(h => h.BusinessId == businessId, cancellationToken);

        var hasCustomSettings = await _dbContext.BusinessSettings
            .AsNoTracking()
            .AnyAsync(s => s.BusinessId == businessId, cancellationToken);

        return new DashboardSetupStateData(
            servicesCount,
            staffCount,
            customersCount,
            hasOperatingHours,
            hasCustomSettings);
    }

    public async Task<IReadOnlyList<DashboardRecentAuditData>> GetRecentAuditLogsAsync(
        Guid businessId,
        int limit,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.BusinessAuditLogs
            .AsNoTracking()
            .Where(log => log.BusinessId == businessId)
            .OrderByDescending(log => log.OccurredAt)
            .ThenBy(log => log.Id)
            .Take(limit)
            .Select(log => new DashboardRecentAuditData(
                log.Id,
                log.Action,
                log.EntityType,
                log.OccurredAt))
            .ToListAsync(cancellationToken);
    }

    private static IQueryable<DashboardAppointmentData> ProjectAppointments(
        IQueryable<OlgaxBook.Domain.Modules.Booking.Entities.Appointment> query)
    {
        return query.Select(a => new DashboardAppointmentData(
            a.Id,
            a.BusinessCustomer.FullName,
            a.BusinessCustomer.UserId == null,
            a.StartAt,
            a.EndAt,
            a.Status,
            a.TotalAmount,
            a.Currency,
            a.AppointmentServices
                .OrderBy(line => line.SequenceOrder)
                .Select(line => new DashboardAppointmentServiceData(
                    line.ServiceNameSnapshot,
                    line.StaffMember.FullName))
                .ToList(),
            a.Payments
                .Select(p => new DashboardPaymentData(
                    p.Amount,
                    p.PaymentStatus,
                    p.Refunds
                        .Where(r => r.Status == RefundStatus.Succeeded)
                        .Sum(r => (decimal?)r.Amount) ?? 0m))
                .ToList()));
    }
}
