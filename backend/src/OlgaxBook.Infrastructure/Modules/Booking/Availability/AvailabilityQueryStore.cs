using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.Modules.Booking.Availability;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.Modules.Booking.Availability;

/// <summary>
/// Entity Framework Core implementation of <see cref="IAvailabilityQueryStore"/> (<c>M2-F02</c> / Task 32).
/// Uses read-only <see cref="EntityFrameworkQueryableExtensions.AsNoTracking{TEntity}"/> queries
/// strictly scoped by <c>businessId</c>.
/// </summary>
public sealed class AvailabilityQueryStore : IAvailabilityQueryStore
{
    private readonly OlgaxBookDbContext _dbContext;

    public AvailabilityQueryStore(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<AvailabilityBusinessInfo?> GetActiveBusinessAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Businesses
            .AsNoTracking()
            .Where(b => b.Id == businessId && b.IsActive)
            .Select(b => new AvailabilityBusinessInfo(b.Id, b.TimeZone))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, AvailabilityServiceInfo>> GetActiveServicesAsync(
        Guid businessId,
        IReadOnlyCollection<Guid> serviceIds,
        CancellationToken cancellationToken = default)
    {
        if (serviceIds.Count == 0)
        {
            return new Dictionary<Guid, AvailabilityServiceInfo>();
        }

        var distinctIds = serviceIds.Distinct().ToArray();
        var services = await _dbContext.Services
            .AsNoTracking()
            .Where(s => s.BusinessId == businessId && s.IsActive && distinctIds.Contains(s.Id))
            .Select(s => new AvailabilityServiceInfo(s.Id, s.DurationMinutes))
            .ToListAsync(cancellationToken);

        return services.ToDictionary(s => s.ServiceId);
    }

    public async Task<AvailabilityStaffContext> LoadStaffAvailabilityContextAsync(
        Guid businessId,
        IReadOnlyCollection<Guid> serviceIds,
        IReadOnlyCollection<Guid> explicitStaffIds,
        DayOfWeek dayOfWeek,
        UtcTimeInterval dayBoundsUtc,
        CancellationToken cancellationToken = default)
    {
        var distinctServiceIds = serviceIds.Distinct().ToArray();
        var distinctExplicitStaffIds = explicitStaffIds.Distinct().ToArray();

        // 1. Load eligible active staff per service (tenant-scoped on both StaffService and StaffMember).
        var assignmentRows = distinctServiceIds.Length > 0
            ? await _dbContext.StaffServices
                .AsNoTracking()
                .Where(ss =>
                    ss.BusinessId == businessId &&
                    distinctServiceIds.Contains(ss.ServiceId) &&
                    ss.StaffMember.BusinessId == businessId &&
                    ss.StaffMember.IsActive)
                .Select(ss => new { ss.ServiceId, ss.StaffMemberId })
                .ToListAsync(cancellationToken)
            : [];

        var eligibleStaffByService = assignmentRows
            .GroupBy(row => row.ServiceId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<Guid>)group
                    .Select(r => r.StaffMemberId)
                    .Distinct()
                    .OrderBy(id => id)
                    .ToList());

        // 2. Confirm active status for any explicitly requested staff IDs.
        var activeStaffIds = new HashSet<Guid>(
            assignmentRows.Select(r => r.StaffMemberId));

        if (distinctExplicitStaffIds.Length > 0)
        {
            var missingExplicitCheck = distinctExplicitStaffIds
                .Where(id => !activeStaffIds.Contains(id))
                .ToArray();

            if (missingExplicitCheck.Length > 0)
            {
                var foundExplicit = await _dbContext.StaffMembers
                    .AsNoTracking()
                    .Where(sm =>
                        sm.BusinessId == businessId &&
                        sm.IsActive &&
                        missingExplicitCheck.Contains(sm.Id))
                    .Select(sm => sm.Id)
                    .ToListAsync(cancellationToken);

                foreach (var staffId in foundExplicit)
                {
                    activeStaffIds.Add(staffId);
                }
            }
        }

        var candidateStaffIds = assignmentRows
            .Select(r => r.StaffMemberId)
            .Concat(distinctExplicitStaffIds.Where(activeStaffIds.Contains))
            .Distinct()
            .ToArray();

        if (candidateStaffIds.Length == 0)
        {
            return new AvailabilityStaffContext(
                EligibleStaffByService: eligibleStaffByService,
                ActiveStaffIds: activeStaffIds,
                SchedulesByStaff: new Dictionary<Guid, IReadOnlyList<StaffScheduleWindow>>(),
                ExceptionsByStaff: new Dictionary<Guid, IReadOnlyList<StaffExceptionWindow>>(),
                BookedSegmentsByStaff: new Dictionary<Guid, IReadOnlyList<BookedSegmentWindow>>());
        }

        // 3. Load recurring schedules for target weekday.
        var scheduleRows = await _dbContext.StaffSchedules
            .AsNoTracking()
            .Where(s =>
                s.BusinessId == businessId &&
                candidateStaffIds.Contains(s.StaffMemberId) &&
                s.DayOfWeek == dayOfWeek)
            .Select(s => new
            {
                s.StaffMemberId,
                s.DayOfWeek,
                s.StartTime,
                s.EndTime,
                s.EffectiveFrom,
                s.EffectiveTo
            })
            .ToListAsync(cancellationToken);

        var schedulesByStaff = scheduleRows
            .GroupBy(r => r.StaffMemberId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<StaffScheduleWindow>)g
                    .Select(r => new StaffScheduleWindow(
                        r.DayOfWeek,
                        r.StartTime,
                        r.EndTime,
                        r.EffectiveFrom,
                        r.EffectiveTo))
                    .ToList());

        // 4. Load overlapping exceptions across the exact local-day UTC bounds.
        var exceptionRows = await _dbContext.StaffAvailabilityExceptions
            .AsNoTracking()
            .Where(ex =>
                ex.BusinessId == businessId &&
                candidateStaffIds.Contains(ex.StaffMemberId) &&
                ex.StartAt < dayBoundsUtc.EndAtUtc &&
                ex.EndAt > dayBoundsUtc.StartAtUtc)
            .Select(ex => new
            {
                ex.StaffMemberId,
                ex.StartAt,
                ex.EndAt,
                ex.ExceptionType
            })
            .ToListAsync(cancellationToken);

        var exceptionsByStaff = exceptionRows
            .GroupBy(r => r.StaffMemberId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<StaffExceptionWindow>)g
                    .Select(r => new StaffExceptionWindow(
                        r.StartAt,
                        r.EndAt,
                        r.ExceptionType))
                    .ToList());

        // 5. Load overlapping appointment segments across the exact local-day UTC bounds.
        var bookingRows = await _dbContext.AppointmentServices
            .AsNoTracking()
            .Where(seg =>
                seg.BusinessId == businessId &&
                candidateStaffIds.Contains(seg.StaffMemberId) &&
                seg.StartAt < dayBoundsUtc.EndAtUtc &&
                seg.EndAt > dayBoundsUtc.StartAtUtc)
            .Select(seg => new
            {
                seg.StaffMemberId,
                seg.AppointmentId,
                seg.StartAt,
                seg.EndAt,
                AppointmentStatus = seg.Appointment.Status
            })
            .ToListAsync(cancellationToken);

        var bookedSegmentsByStaff = bookingRows
            .GroupBy(r => r.StaffMemberId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<BookedSegmentWindow>)g
                    .Select(r => new BookedSegmentWindow(
                        r.AppointmentId,
                        r.StartAt,
                        r.EndAt,
                        r.AppointmentStatus))
                    .ToList());

        return new AvailabilityStaffContext(
            EligibleStaffByService: eligibleStaffByService,
            ActiveStaffIds: activeStaffIds,
            SchedulesByStaff: schedulesByStaff,
            ExceptionsByStaff: exceptionsByStaff,
            BookedSegmentsByStaff: bookedSegmentsByStaff);
    }
}
