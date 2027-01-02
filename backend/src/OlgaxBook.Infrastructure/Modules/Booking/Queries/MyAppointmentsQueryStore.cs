using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Modules.Booking.Queries;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.Modules.Booking.Queries;

/// <summary>
/// Queries appointments belonging to the signed-in customer user across active businesses.
/// </summary>
public sealed class MyAppointmentsQueryStore : IMyAppointmentsQueryStore
{
    private readonly OlgaxBookDbContext _dbContext;
    private readonly TimeProvider _timeProvider;

    public MyAppointmentsQueryStore(
        OlgaxBookDbContext dbContext,
        TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _timeProvider = timeProvider;
    }

    public async Task<PagedResponse<MyAppointmentItemResponse>> ListForUserAsync(
        Guid userId,
        MyAppointmentsScope scope,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = _timeProvider.GetUtcNow();

        var baseQuery = _dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.BusinessCustomer.UserId == userId && a.Business.IsActive);

        IOrderedQueryable<Domain.Modules.Booking.Entities.Appointment> orderedQuery;
        switch (scope)
        {
            case MyAppointmentsScope.Upcoming:
                baseQuery = baseQuery.Where(a =>
                    a.StartAt >= nowUtc &&
                    a.Status != AppointmentStatus.Cancelled &&
                    a.Status != AppointmentStatus.NoShow);
                orderedQuery = baseQuery.OrderBy(a => a.StartAt).ThenBy(a => a.Id);
                break;

            case MyAppointmentsScope.Past:
                baseQuery = baseQuery.Where(a =>
                    a.StartAt < nowUtc ||
                    a.Status == AppointmentStatus.Cancelled ||
                    a.Status == AppointmentStatus.NoShow);
                orderedQuery = baseQuery.OrderByDescending(a => a.StartAt).ThenByDescending(a => a.Id);
                break;

            default:
                orderedQuery = baseQuery.OrderByDescending(a => a.StartAt).ThenByDescending(a => a.Id);
                break;
        }

        var totalCount = await baseQuery.CountAsync(cancellationToken);
        if (totalCount == 0)
        {
            return PagedResponse<MyAppointmentItemResponse>.Empty(page, pageSize);
        }

        var skip = (int)Math.Min((long)(page - 1) * pageSize, int.MaxValue);

        var rows = await orderedQuery
            .Skip(skip)
            .Take(pageSize)
            .Select(a => new
            {
                a.Id,
                a.BusinessId,
                BusinessName = a.Business.Name,
                BusinessSlug = a.Business.Slug,
                BusinessTimeZoneId = a.Business.TimeZone,
                a.StartAt,
                a.EndAt,
                a.Status,
                a.Currency,
                a.TotalAmount,
                a.CustomerNotes,
                Services = a.AppointmentServices
                    .OrderBy(s => s.SequenceOrder)
                    .Select(s => new MyAppointmentServiceItemResponse(
                        s.ServiceNameSnapshot,
                        s.DurationMinutesSnapshot,
                        s.StaffMember.FullName))
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(r => new MyAppointmentItemResponse(
                AppointmentId: r.Id,
                BusinessId: r.BusinessId,
                BusinessName: r.BusinessName,
                BusinessSlug: r.BusinessSlug,
                BusinessTimeZoneId: r.BusinessTimeZoneId,
                StartsAtUtc: r.StartAt,
                EndsAtUtc: r.EndAt,
                Status: r.Status,
                TotalAmount: new MoneyResponse(r.TotalAmount, r.Currency),
                CustomerNotes: r.CustomerNotes,
                Services: r.Services))
            .ToList();

        return new PagedResponse<MyAppointmentItemResponse>(items, page, pageSize, totalCount);
    }
}
