using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.Modules.ResourceManagement.StaffExceptions;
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
        var staffExists = await _dbContext.StaffMembers
            .AsNoTracking()
            .AnyAsync(staff => staff.BusinessId == businessId && staff.Id == staffMemberId, cancellationToken);

        if (!staffExists)
        {
            return null;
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
        await _dbContext.SaveChangesAsync(cancellationToken);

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

        _dbContext.StaffAvailabilityExceptions.Remove(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }
}
