using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.Modules.Booking.Commands;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.Modules.Booking.Commands;

/// <summary>
/// EF Core persistence store for transactional, row-locked appointment lifecycle transitions
/// and staff reassignment (<c>M2-F07</c> / <c>OLGAXBOOK-41</c>).
/// </summary>
public sealed class AppointmentLifecycleStore : IAppointmentLifecycleStore
{
    private readonly OlgaxBookDbContext _dbContext;

    public AppointmentLifecycleStore(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> action,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
        var result = await action(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public async Task<LockedAppointmentState?> LockAppointmentForUpdateAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default)
    {
        var lockedIds = await _dbContext.Database
            .SqlQuery<Guid>($"""
                SELECT id AS "Value"
                FROM appointments
                WHERE business_id = {businessId} AND id = {appointmentId}
                FOR UPDATE
                """)
            .ToListAsync(cancellationToken);

        if (lockedIds.Count == 0)
        {
            return null;
        }

        var row = await _dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.BusinessId == businessId && a.Id == appointmentId)
            .Select(a => new
            {
                a.Id,
                a.BusinessId,
                a.Business.TimeZone,
                a.Status,
                Segments = a.AppointmentServices
                    .OrderBy(s => s.SequenceOrder)
                    .Select(s => new LockedAppointmentSegment(
                        s.Id,
                        s.ServiceId,
                        s.SequenceOrder,
                        s.StaffMemberId,
                        s.StartAt,
                        s.EndAt))
                    .ToList()
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return null;
        }

        return new LockedAppointmentState(
            AppointmentId: row.Id,
            BusinessId: row.BusinessId,
            BusinessTimeZoneId: row.TimeZone,
            Status: row.Status,
            Segments: row.Segments);
    }

    public async Task<Guid?> GetLinkedStaffMemberIdAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var staffId = await _dbContext.StaffMembers
            .AsNoTracking()
            .Where(s => s.BusinessId == businessId && s.UserId == userId && s.IsActive)
            .Select(s => (Guid?)s.Id)
            .SingleOrDefaultAsync(cancellationToken);

        return staffId;
    }

    public async Task UpdateStatusAsync(
        Guid businessId,
        Guid appointmentId,
        AppointmentStatus newStatus,
        DateTimeOffset updatedAtUtc,
        CancellationToken cancellationToken = default)
    {
        var appointment = await _dbContext.Appointments
            .SingleAsync(
                a => a.BusinessId == businessId && a.Id == appointmentId,
                cancellationToken);

        appointment.Status = newStatus;
        appointment.UpdatedAt = updatedAtUtc;

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<StaffEligibilityCheckResult> LockAndValidateStaffEligibilityAsync(
        Guid businessId,
        IReadOnlyCollection<Guid> staffMemberIds,
        IReadOnlyCollection<Guid> serviceIds,
        CancellationToken cancellationToken = default)
    {
        var sortedStaffIds = staffMemberIds
            .Distinct()
            .OrderBy(id => id)
            .ToArray();

        if (sortedStaffIds.Length == 0)
        {
            return new StaffEligibilityCheckResult(
                new HashSet<Guid>(),
                new Dictionary<Guid, IReadOnlySet<Guid>>());
        }

        var lockedActiveIds = await _dbContext.Database
            .SqlQuery<Guid>($"""
                SELECT id AS "Value"
                FROM staff_members
                WHERE business_id = {businessId}
                  AND id = ANY({sortedStaffIds})
                  AND is_active = true
                ORDER BY id ASC
                FOR UPDATE
                """)
            .ToListAsync(cancellationToken);

        var activeSet = lockedActiveIds.ToHashSet();
        var eligibleByService = new Dictionary<Guid, IReadOnlySet<Guid>>();

        if (activeSet.Count > 0 && serviceIds.Count > 0)
        {
            var serviceIdArray = serviceIds.Distinct().ToArray();

            var assignments = await _dbContext.StaffServices
                .AsNoTracking()
                .Where(ss =>
                    ss.BusinessId == businessId
                    && serviceIdArray.Contains(ss.ServiceId)
                    && activeSet.Contains(ss.StaffMemberId))
                .Select(ss => new { ss.ServiceId, ss.StaffMemberId })
                .ToListAsync(cancellationToken);

            foreach (var group in assignments.GroupBy(a => a.ServiceId))
            {
                eligibleByService[group.Key] = group
                    .Select(a => a.StaffMemberId)
                    .ToHashSet();
            }
        }

        return new StaffEligibilityCheckResult(activeSet, eligibleByService);
    }

    public async Task UpdateSegmentStaffAssignmentsAsync(
        Guid businessId,
        Guid appointmentId,
        IReadOnlyDictionary<int, Guid> staffBySequenceOrder,
        DateTimeOffset updatedAtUtc,
        CancellationToken cancellationToken = default)
    {
        var appointment = await _dbContext.Appointments
            .Include(a => a.AppointmentServices)
            .SingleAsync(
                a => a.BusinessId == businessId && a.Id == appointmentId,
                cancellationToken);

        foreach (var segment in appointment.AppointmentServices)
        {
            if (staffBySequenceOrder.TryGetValue(segment.SequenceOrder, out var newStaffMemberId))
            {
                segment.StaffMemberId = newStaffMemberId;
            }
        }

        appointment.UpdatedAt = updatedAtUtc;

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task CancelAppointmentAsync(
        Guid businessId,
        Guid appointmentId,
        string? cancellationReason,
        DateTimeOffset cancelledAtUtc,
        CancellationToken cancellationToken = default)
    {
        var appointment = await _dbContext.Appointments
            .SingleAsync(
                a => a.BusinessId == businessId && a.Id == appointmentId,
                cancellationToken);

        appointment.Status = AppointmentStatus.Cancelled;
        appointment.CancelledAt = cancelledAtUtc;
        appointment.CancellationReason = cancellationReason;
        appointment.UpdatedAt = cancelledAtUtc;

        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
