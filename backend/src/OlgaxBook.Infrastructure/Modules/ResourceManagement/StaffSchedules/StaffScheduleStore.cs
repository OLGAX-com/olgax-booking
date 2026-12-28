using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.Modules.ResourceManagement.StaffSchedules;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.Modules.ResourceManagement.StaffSchedules;

/// <summary>
/// EF Core persistence store for tenant-scoped <see cref="StaffSchedule"/> recurring shifts (<c>M3-F05</c>).
/// Stores local clock times (<c>TimeOnly</c> / PostgreSQL <c>TIME</c>) without UTC offset drift.
/// </summary>
public sealed class StaffScheduleStore : IStaffScheduleStore
{
    private readonly OlgaxBookDbContext _dbContext;

    public StaffScheduleStore(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<StaffScheduleOwnershipInfo?> GetOwnershipInfoAsync(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.StaffMembers
            .AsNoTracking()
            .Where(staff => staff.BusinessId == businessId && staff.Id == staffMemberId)
            .Select(staff => new StaffScheduleOwnershipInfo(
                staff.Id,
                staff.UserId,
                staff.Business.TimeZone))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<StoredStaffShift>> GetShiftsAsync(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.StaffSchedules
            .AsNoTracking()
            .Where(schedule =>
                schedule.BusinessId == businessId
                && schedule.StaffMemberId == staffMemberId)
            .OrderBy(schedule => schedule.DayOfWeek)
            .ThenBy(schedule => schedule.StartTime)
            .ThenBy(schedule => schedule.EffectiveFrom)
            .ThenBy(schedule => schedule.Id)
            .Select(schedule => new StoredStaffShift(
                schedule.Id,
                schedule.DayOfWeek,
                schedule.StartTime,
                schedule.EndTime,
                schedule.EffectiveFrom,
                schedule.EffectiveTo))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<StoredStaffShift>?> ReplaceScheduleAsync(
        Guid businessId,
        Guid staffMemberId,
        IReadOnlyList<ParsedStaffShift> shifts,
        CancellationToken cancellationToken = default)
    {
        var staffExists = await _dbContext.StaffMembers
            .AsNoTracking()
            .AnyAsync(staff => staff.BusinessId == businessId && staff.Id == staffMemberId, cancellationToken);

        if (!staffExists)
        {
            return null;
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        var lockedStaffIds = await _dbContext.Database
            .SqlQuery<Guid>($"""
                SELECT id AS "Value"
                FROM staff_members
                WHERE business_id = {businessId} AND id = {staffMemberId}
                FOR UPDATE
                """)
            .ToListAsync(cancellationToken);

        if (lockedStaffIds.Count == 0)
        {
            return null;
        }

        var existing = await _dbContext.StaffSchedules
            .Where(schedule =>
                schedule.BusinessId == businessId
                && schedule.StaffMemberId == staffMemberId)
            .ToListAsync(cancellationToken);

        if (existing.Count > 0)
        {
            _dbContext.StaffSchedules.RemoveRange(existing);
        }

        if (shifts.Count > 0)
        {
            var newEntities = shifts.Select(shift => new StaffSchedule
            {
                Id = Guid.NewGuid(),
                BusinessId = businessId,
                StaffMemberId = staffMemberId,
                DayOfWeek = shift.DayOfWeek,
                StartTime = shift.StartTime,
                EndTime = shift.EndTime,
                EffectiveFrom = shift.EffectiveFrom,
                EffectiveTo = shift.EffectiveTo
            });

            await _dbContext.StaffSchedules.AddRangeAsync(newEntities, cancellationToken);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return await GetShiftsAsync(businessId, staffMemberId, cancellationToken);
    }
}
