using Microsoft.EntityFrameworkCore;
using Npgsql;
using OlgaxBook.Application.BusinessManagement.OperatingHours.Abstractions;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Domain.Modules.BusinessManagement.Entities;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.BusinessManagement.Repositories;

/// <summary>
/// EF Core repository for <see cref="BusinessOperatingHours"/> and <see cref="BusinessHoliday"/>.
/// Strictly scoped by <c>BusinessId</c>.
/// </summary>
public sealed class OperatingHoursRepository : IOperatingHoursRepository
{
    private readonly OlgaxBookDbContext _dbContext;

    public OperatingHoursRepository(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<BusinessOperatingHours>> GetOperatingHoursAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.BusinessOperatingHours
            .AsNoTracking()
            .Where(item => item.BusinessId == businessId)
            .OrderBy(item => item.DayOfWeek)
            .ThenBy(item => item.StartTime)
            .ToListAsync(cancellationToken);
    }

    public async Task ReplaceOperatingHoursAsync(
        Guid businessId,
        IReadOnlyList<BusinessOperatingHours> entries,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        await _dbContext.Database
            .SqlQuery<Guid>($"""
                SELECT id AS "Value"
                FROM businesses
                WHERE id = {businessId}
                FOR UPDATE
                """)
            .ToListAsync(cancellationToken);

        var existing = await _dbContext.BusinessOperatingHours
            .Where(item => item.BusinessId == businessId)
            .ToListAsync(cancellationToken);

        if (existing.Count > 0)
        {
            _dbContext.BusinessOperatingHours.RemoveRange(existing);
        }

        if (entries.Count > 0)
        {
            await _dbContext.BusinessOperatingHours.AddRangeAsync(entries, cancellationToken);
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<BusinessHoliday>> GetHolidaysAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.BusinessHolidays
            .AsNoTracking()
            .Where(item => item.BusinessId == businessId)
            .OrderBy(item => item.Date)
            .ToListAsync(cancellationToken);
    }

    public async Task<BusinessHoliday?> GetHolidayByIdAsync(
        Guid businessId,
        Guid holidayId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.BusinessHolidays
            .SingleOrDefaultAsync(
                item => item.BusinessId == businessId && item.Id == holidayId,
                cancellationToken);
    }

    public async Task<bool> HasHolidayOnDateAsync(
        Guid businessId,
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.BusinessHolidays
            .AsNoTracking()
            .AnyAsync(
                item => item.BusinessId == businessId && item.Date == date,
                cancellationToken);
    }

    public async Task AddHolidayAsync(
        BusinessHoliday holiday,
        CancellationToken cancellationToken = default)
    {
        await _dbContext.BusinessHolidays.AddAsync(holiday, cancellationToken);

        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ConflictException(
                "A holiday already exists for this date.",
                ex,
                "duplicate_holiday_date");
        }
    }

    public async Task RemoveHolidayAsync(
        BusinessHoliday holiday,
        CancellationToken cancellationToken = default)
    {
        _dbContext.BusinessHolidays.Remove(holiday);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
