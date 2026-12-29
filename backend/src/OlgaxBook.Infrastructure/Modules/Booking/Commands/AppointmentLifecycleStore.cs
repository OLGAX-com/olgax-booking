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
                a.StartAt,
                Segments = a.AppointmentServices
                    .OrderBy(s => s.SequenceOrder)
                    .Select(s => new LockedAppointmentSegment(
                        s.Id,
                        s.ServiceId,
                        s.SequenceOrder,
                        s.StaffMemberId,
                        s.StartAt,
                        s.EndAt,
                        s.DurationMinutesSnapshot))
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
            StartAtUtc: row.StartAt,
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

    public async Task<RescheduleLockInputs?> GetRescheduleLockInputsAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.BusinessId == businessId && a.Id == appointmentId)
            .Select(a => new
            {
                ServiceIds = a.AppointmentServices.Select(s => s.ServiceId).ToList(),
                StaffIds = a.AppointmentServices.Select(s => s.StaffMemberId).ToList()
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return null;
        }

        return new RescheduleLockInputs(
            ServiceIds: row.ServiceIds.Distinct().ToArray(),
            ExistingStaffIds: row.StaffIds.Distinct().ToArray());
    }

    public async Task<RescheduleLockResult> AcquireRescheduleLocksAsync(
        Guid businessId,
        Guid appointmentId,
        IReadOnlyCollection<Guid> serviceIds,
        IReadOnlyCollection<Guid> staffMemberIds,
        CancellationToken cancellationToken = default)
    {
        // Canonical §12 / D5 lock order:
        // 1. businesses (FOR SHARE)
        var businessLocked = await _dbContext.Database
            .SqlQuery<Guid>($"""
                SELECT id AS "Value"
                FROM businesses
                WHERE id = {businessId} AND is_active = true
                FOR SHARE
                """)
            .ToListAsync(cancellationToken);

        if (businessLocked.Count == 0)
        {
            return new RescheduleLockResult(
                BusinessActive: false,
                Appointment: null,
                StaffEligibility: new StaffEligibilityCheckResult(
                    new HashSet<Guid>(),
                    new Dictionary<Guid, IReadOnlySet<Guid>>()));
        }

        // 2. services (FOR SHARE, id ASC)
        var sortedServiceIds = serviceIds
            .Distinct()
            .OrderBy(id => id)
            .ToArray();

        if (sortedServiceIds.Length > 0)
        {
            await _dbContext.Database
                .SqlQuery<Guid>($"""
                    SELECT id AS "Value"
                    FROM services
                    WHERE business_id = {businessId}
                      AND id = ANY({sortedServiceIds})
                    ORDER BY id ASC
                    FOR SHARE
                    """)
                .ToListAsync(cancellationToken);
        }

        // 3. union of existing + candidate staff_members (FOR UPDATE, id ASC)
        var staffEligibility = await LockAndValidateStaffEligibilityAsync(
            businessId,
            staffMemberIds,
            sortedServiceIds,
            cancellationToken);

        // 4. target appointment (FOR UPDATE)
        var lockedAppointment = await LockAppointmentForUpdateAsync(
            businessId,
            appointmentId,
            cancellationToken);

        return new RescheduleLockResult(
            BusinessActive: true,
            Appointment: lockedAppointment,
            StaffEligibility: staffEligibility);
    }

    public async Task UpdateRescheduledScheduleAsync(
        Guid businessId,
        Guid appointmentId,
        DateTimeOffset newStartAtUtc,
        DateTimeOffset newEndAtUtc,
        IReadOnlyList<RescheduledSegmentWindow> segments,
        DateTimeOffset updatedAtUtc,
        CancellationToken cancellationToken = default)
    {
        var appointment = await _dbContext.Appointments
            .Include(a => a.AppointmentServices)
            .SingleAsync(
                a => a.BusinessId == businessId && a.Id == appointmentId,
                cancellationToken);

        var windowsBySeq = segments.ToDictionary(s => s.SequenceOrder);

        appointment.StartAt = newStartAtUtc;
        appointment.EndAt = newEndAtUtc;
        appointment.UpdatedAt = updatedAtUtc;

        foreach (var entitySegment in appointment.AppointmentServices)
        {
            if (windowsBySeq.TryGetValue(entitySegment.SequenceOrder, out var updated))
            {
                entitySegment.StartAt = updated.StartAtUtc;
                entitySegment.EndAt = updated.EndAtUtc;
                entitySegment.StaffMemberId = updated.StaffMemberId;
            }
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
