using Microsoft.EntityFrameworkCore;

using Npgsql;

using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Modules.ResourceManagement.StaffExceptions;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;
using OlgaxBook.Domain.Modules.ResourceManagement.Enums;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.Modules.ResourceManagement.StaffExceptions;

/// <summary>
/// EF Core persistence store for tenant-scoped <see cref="StaffAvailabilityException"/> overrides (<c>M3-F06</c>).
/// </summary>
public sealed class StaffExceptionStore : IStaffExceptionStore
{
    private readonly OlgaxBookDbContext _dbContext;

    public StaffExceptionStore(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<StaffExceptionOwnershipInfo?> GetOwnershipInfoAsync(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.StaffMembers
            .AsNoTracking()
            .Where(staff => staff.BusinessId == businessId && staff.Id == staffMemberId)
            .Select(staff => new StaffExceptionOwnershipInfo(staff.Id, staff.UserId))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<StaffExceptionResponse>> ListAsync(
        Guid businessId,
        Guid staffMemberId,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.StaffAvailabilityExceptions
            .AsNoTracking()
            .Where(exception =>
                exception.BusinessId == businessId
                && exception.StaffMemberId == staffMemberId);

        if (fromUtc.HasValue)
        {
            var bound = fromUtc.Value;
            query = query.Where(exception => exception.EndAt > bound);
        }

        if (toUtc.HasValue)
        {
            var bound = toUtc.Value;
            query = query.Where(exception => exception.StartAt < bound);
        }

        return await query
            .OrderBy(exception => exception.StartAt)
            .ThenBy(exception => exception.Id)
            .Select(exception => new StaffExceptionResponse(
                exception.Id,
                exception.BusinessId,
                exception.StaffMemberId,
                exception.StartAt,
                exception.EndAt,
                exception.ExceptionType,
                exception.Reason,
                exception.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task<StaffExceptionResponse?> CreateAsync(
        Guid businessId,
        Guid staffMemberId,
        DateTimeOffset startAtUtc,
        DateTimeOffset endAtUtc,
        StaffAvailabilityExceptionType exceptionType,
        string? reason,
        CancellationToken cancellationToken = default)
    {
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

        var overlapsSameType = await _dbContext.StaffAvailabilityExceptions
            .AsNoTracking()
            .AnyAsync(
                exception =>
                    exception.BusinessId == businessId
                    && exception.StaffMemberId == staffMemberId
                    && exception.ExceptionType == exceptionType
                    && exception.StartAt < endAtUtc
                    && startAtUtc < exception.EndAt,
                cancellationToken);

        if (overlapsSameType)
        {
            throw new ConflictException(
                "An availability exception of this type already overlaps the requested time window.",
                "STAFF_EXCEPTION_OVERLAP");
        }

        var entity = new StaffAvailabilityException
        {
            Id = Guid.NewGuid(),
            BusinessId = businessId,
            StaffMemberId = staffMemberId,
            StartAt = startAtUtc,
            EndAt = endAtUtc,
            ExceptionType = exceptionType,
            Reason = reason
        };

        _dbContext.StaffAvailabilityExceptions.Add(entity);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ConflictException(
                "An availability exception of this type already overlaps the requested time window.",
                ex,
                "STAFF_EXCEPTION_OVERLAP");
        }

        await transaction.CommitAsync(cancellationToken);

        return new StaffExceptionResponse(
            entity.Id,
            entity.BusinessId,
            entity.StaffMemberId,
            entity.StartAt,
            entity.EndAt,
            entity.ExceptionType,
            entity.Reason,
            entity.CreatedAt);
    }

    public async Task<bool> DeleteAsync(
        Guid businessId,
        Guid staffMemberId,
        Guid exceptionId,
        CancellationToken cancellationToken = default)
    {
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
            return false;
        }

        var entity = await _dbContext.StaffAvailabilityExceptions
            .SingleOrDefaultAsync(
                exception =>
                    exception.BusinessId == businessId
                    && exception.StaffMemberId == staffMemberId
                    && exception.Id == exceptionId,
                cancellationToken);

        if (entity is null)
        {
            return false;
        }

        if (entity.ExceptionType == StaffAvailabilityExceptionType.ExtraAvailability)
        {
            var hasActiveOverlappingBooking = await _dbContext.AppointmentServices
                .AsNoTracking()
                .AnyAsync(
                    seg => seg.BusinessId == businessId
                        && seg.StaffMemberId == staffMemberId
                        && (seg.Appointment.Status == AppointmentStatus.Pending
                            || seg.Appointment.Status == AppointmentStatus.Confirmed)
                        && seg.StartAt < entity.EndAt
                        && entity.StartAt < seg.EndAt,
                    cancellationToken);

            if (hasActiveOverlappingBooking)
            {
                throw new ConflictException(
                    "Cannot delete this extra availability exception because active appointments are scheduled during this window.",
                    "STAFF_EXCEPTION_HAS_ACTIVE_APPOINTMENTS");
            }
        }

        _dbContext.StaffAvailabilityExceptions.Remove(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }
}
