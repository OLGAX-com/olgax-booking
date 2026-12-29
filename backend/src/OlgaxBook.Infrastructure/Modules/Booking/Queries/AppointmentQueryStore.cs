using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Modules.Booking.Queries;
using OlgaxBook.Domain.Modules.Booking.Entities;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.Modules.Booking.Queries;

/// <summary>
/// Read-only EF Core store for <see cref="IAppointmentQueryStore"/> (<c>M2-F05</c> / <c>OLGAXBOOK-38</c>).
/// Strictly scoped by <c>BusinessId</c> on every query and avoids cartesian explosion by batch-loading segments.
/// </summary>
public sealed class AppointmentQueryStore : IAppointmentQueryStore
{
    private readonly OlgaxBookDbContext _dbContext;

    public AppointmentQueryStore(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<string?> GetActiveBusinessTimeZoneAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Businesses
            .AsNoTracking()
            .Where(b => b.Id == businessId && b.IsActive)
            .Select(b => b.TimeZone)
            .FirstOrDefaultAsync(cancellationToken);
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

    public async Task<PagedResponse<AppointmentListItemResponse>> ListAsync(
        AppointmentListFilter filter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);

        IQueryable<Appointment> baseQuery = _dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.BusinessId == filter.BusinessId);

        if (filter.Status.HasValue)
        {
            var status = filter.Status.Value;
            baseQuery = baseQuery.Where(a => a.Status == status);
        }

        if (filter.StartsAtFromUtc.HasValue)
        {
            var fromUtc = filter.StartsAtFromUtc.Value;
            baseQuery = baseQuery.Where(a => a.StartAt >= fromUtc);
        }

        if (filter.StartsAtBeforeUtc.HasValue)
        {
            var beforeUtc = filter.StartsAtBeforeUtc.Value;
            baseQuery = baseQuery.Where(a => a.StartAt < beforeUtc);
        }

        if (filter.CustomerId.HasValue)
        {
            var customerId = filter.CustomerId.Value;
            baseQuery = baseQuery.Where(a => a.BusinessCustomerId == customerId);
        }

        if (filter.StaffMemberId.HasValue)
        {
            var staffId = filter.StaffMemberId.Value;
            baseQuery = baseQuery.Where(a =>
                a.AppointmentServices.Any(s =>
                    s.BusinessId == filter.BusinessId &&
                    s.StaffMemberId == staffId));
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var pattern = PostgreSqlLikePattern.Contains(filter.Search);
            baseQuery = baseQuery.Where(a =>
                EF.Functions.ILike(a.BusinessCustomer.FullName, pattern, PostgreSqlLikePattern.EscapeCharacter) ||
                (a.BusinessCustomer.Email != null && EF.Functions.ILike(a.BusinessCustomer.Email, pattern, PostgreSqlLikePattern.EscapeCharacter)) ||
                (a.BusinessCustomer.Phone != null && EF.Functions.ILike(a.BusinessCustomer.Phone, pattern, PostgreSqlLikePattern.EscapeCharacter)) ||
                a.AppointmentServices.Any(s =>
                    s.BusinessId == filter.BusinessId &&
                    EF.Functions.ILike(s.ServiceNameSnapshot, pattern, PostgreSqlLikePattern.EscapeCharacter)));
        }

        var totalCount = await baseQuery.CountAsync(cancellationToken);
        if (totalCount == 0)
        {
            return PagedResponse<AppointmentListItemResponse>.Create(
                Array.Empty<AppointmentListItemResponse>(),
                filter.Paging,
                0);
        }

        var sortedQuery = AppointmentQueryService.AppointmentSortWhitelist.Apply(baseQuery, filter.Paging);

        var pageRows = await sortedQuery
            .Skip(filter.Paging.Skip)
            .Take(filter.Paging.Take)
            .Select(a => new
            {
                a.Id,
                a.StartAt,
                a.EndAt,
                a.Status,
                a.BookingSource,
                a.Currency,
                a.TotalAmount,
                a.CustomerNotes,
                a.CreatedAt,
                CustomerId = a.BusinessCustomer.Id,
                CustomerFullName = a.BusinessCustomer.FullName,
                CustomerEmail = a.BusinessCustomer.Email,
                CustomerPhone = a.BusinessCustomer.Phone
            })
            .ToListAsync(cancellationToken);

        if (pageRows.Count == 0)
        {
            return PagedResponse<AppointmentListItemResponse>.Create(
                Array.Empty<AppointmentListItemResponse>(),
                filter.Paging,
                totalCount);
        }

        var pageIds = pageRows.Select(r => r.Id).ToArray();

        var segmentRows = await _dbContext.AppointmentServices
            .AsNoTracking()
            .Where(seg => seg.BusinessId == filter.BusinessId && pageIds.Contains(seg.AppointmentId))
            .OrderBy(seg => seg.SequenceOrder)
            .Select(seg => new
            {
                seg.AppointmentId,
                seg.ServiceId,
                seg.SequenceOrder,
                seg.ServiceNameSnapshot,
                seg.DurationMinutesSnapshot,
                seg.UnitPriceSnapshot,
                seg.StaffMemberId,
                StaffName = seg.StaffMember.FullName,
                seg.StartAt,
                seg.EndAt
            })
            .ToListAsync(cancellationToken);

        var segmentsByAppointmentId = segmentRows
            .GroupBy(s => s.AppointmentId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(s => s.SequenceOrder).ToList());

        var items = pageRows
            .Select(row =>
            {
                var segments = segmentsByAppointmentId.TryGetValue(row.Id, out var rawSegments)
                    ? rawSegments
                        .Select(seg => new AppointmentServiceSummaryDto(
                            ServiceId: seg.ServiceId,
                            SequenceOrder: seg.SequenceOrder,
                            ServiceName: seg.ServiceNameSnapshot,
                            DurationMinutes: seg.DurationMinutesSnapshot,
                            UnitPrice: new MoneyResponse(seg.UnitPriceSnapshot, row.Currency),
                            StaffMemberId: seg.StaffMemberId,
                            StaffName: seg.StaffName,
                            StartsAtUtc: seg.StartAt,
                            EndsAtUtc: seg.EndAt))
                        .ToArray()
                    : Array.Empty<AppointmentServiceSummaryDto>();

                return new AppointmentListItemResponse(
                    Id: row.Id,
                    StartsAtUtc: row.StartAt,
                    EndsAtUtc: row.EndAt,
                    BusinessTimeZoneId: filter.BusinessTimeZoneId,
                    Status: row.Status,
                    BookingSource: row.BookingSource,
                    TotalAmount: new MoneyResponse(row.TotalAmount, row.Currency),
                    Customer: new AppointmentCustomerSummaryDto(
                        Id: row.CustomerId,
                        FullName: row.CustomerFullName,
                        Email: row.CustomerEmail,
                        Phone: row.CustomerPhone),
                    Services: segments,
                    CustomerNotes: row.CustomerNotes,
                    CreatedAtUtc: row.CreatedAt);
            })
            .ToList();

        return PagedResponse<AppointmentListItemResponse>.Create(
            items,
            filter.Paging,
            totalCount);
    }

    public async Task<AppointmentDetailData?> GetDetailAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.BusinessId == businessId && a.Id == appointmentId && a.Business.IsActive)
            .Select(a => new
            {
                a.Id,
                a.BusinessId,
                a.StartAt,
                a.EndAt,
                BusinessTimeZoneId = a.Business.TimeZone,
                a.Status,
                a.BookingSource,
                a.Currency,
                a.TotalAmount,
                a.CustomerNotes,
                a.CancellationReason,
                a.CancelledAt,
                a.CreatedAt,
                a.UpdatedAt,
                CustomerId = a.BusinessCustomer.Id,
                CustomerFullName = a.BusinessCustomer.FullName,
                CustomerEmail = a.BusinessCustomer.Email,
                CustomerPhone = a.BusinessCustomer.Phone
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return null;
        }

        var segments = await _dbContext.AppointmentServices
            .AsNoTracking()
            .Where(seg => seg.BusinessId == businessId && seg.AppointmentId == appointmentId)
            .OrderBy(seg => seg.SequenceOrder)
            .Select(seg => new
            {
                seg.ServiceId,
                seg.SequenceOrder,
                seg.ServiceNameSnapshot,
                seg.DurationMinutesSnapshot,
                seg.UnitPriceSnapshot,
                seg.StaffMemberId,
                StaffName = seg.StaffMember.FullName,
                seg.StartAt,
                seg.EndAt
            })
            .ToListAsync(cancellationToken);

        var serviceDtos = segments
            .Select(seg => new AppointmentServiceSummaryDto(
                ServiceId: seg.ServiceId,
                SequenceOrder: seg.SequenceOrder,
                ServiceName: seg.ServiceNameSnapshot,
                DurationMinutes: seg.DurationMinutesSnapshot,
                UnitPrice: new MoneyResponse(seg.UnitPriceSnapshot, row.Currency),
                StaffMemberId: seg.StaffMemberId,
                StaffName: seg.StaffName,
                StartsAtUtc: seg.StartAt,
                EndsAtUtc: seg.EndAt))
            .ToArray();

        return new AppointmentDetailData(
            Id: row.Id,
            BusinessId: row.BusinessId,
            StartsAtUtc: row.StartAt,
            EndsAtUtc: row.EndAt,
            BusinessTimeZoneId: row.BusinessTimeZoneId,
            Status: row.Status,
            BookingSource: row.BookingSource,
            TotalAmount: new MoneyResponse(row.TotalAmount, row.Currency),
            Customer: new AppointmentCustomerSummaryDto(
                Id: row.CustomerId,
                FullName: row.CustomerFullName,
                Email: row.CustomerEmail,
                Phone: row.CustomerPhone),
            Services: serviceDtos,
            CustomerNotes: row.CustomerNotes,
            CancellationReason: row.CancellationReason,
            CancelledAtUtc: row.CancelledAt,
            CreatedAtUtc: row.CreatedAt,
            UpdatedAtUtc: row.UpdatedAt);
    }
}
