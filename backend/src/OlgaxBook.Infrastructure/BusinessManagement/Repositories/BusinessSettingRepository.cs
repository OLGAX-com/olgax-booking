using Microsoft.EntityFrameworkCore;
using Npgsql;
using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Domain.Modules.BusinessManagement.Entities;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.BusinessManagement.Repositories;

/// <summary>
/// EF Core repository for <see cref="BusinessSetting"/> records.
/// All queries and writes are strictly scoped by <c>BusinessId</c>.
/// </summary>
public sealed class BusinessSettingRepository : IBusinessSettingRepository
{
    private readonly OlgaxBookDbContext _dbContext;

    public BusinessSettingRepository(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<BusinessSettingsMetadata?> GetBusinessMetadataAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Businesses
            .AsNoTracking()
            .Where(business => business.Id == businessId)
            .Select(business => new BusinessSettingsMetadata(
                business.Id,
                business.Name,
                business.TimeZone,
                business.IsActive))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<BusinessSetting>> GetByBusinessIdAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.BusinessSettings
            .AsNoTracking()
            .Where(setting => setting.BusinessId == businessId)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>> UpsertRangeAsync(
        Guid businessId,
        IReadOnlyDictionary<string, string> valuesByKey,
        DateTimeOffset updatedAtUtc,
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

        var existing = await _dbContext.BusinessSettings
            .Where(setting => setting.BusinessId == businessId)
            .ToListAsync(cancellationToken);

        var existingByKey = existing.ToDictionary(
            setting => setting.SettingKey,
            StringComparer.Ordinal);

        var changedKeys = new List<string>();

        foreach (var (key, value) in valuesByKey)
        {
            if (existingByKey.TryGetValue(key, out var existingSetting))
            {
                if (!string.Equals(existingSetting.SettingValue.Trim(), value, StringComparison.Ordinal))
                {
                    existingSetting.SettingValue = value;
                    existingSetting.UpdatedAt = updatedAtUtc;
                    changedKeys.Add(key);
                }
            }
            else
            {
                var created = new BusinessSetting
                {
                    Id = Guid.NewGuid(),
                    BusinessId = businessId,
                    SettingKey = key,
                    SettingValue = value,
                    UpdatedAt = updatedAtUtc,
                };

                await _dbContext.BusinessSettings.AddAsync(created, cancellationToken);
                changedKeys.Add(key);
            }
        }

        if (changedKeys.Count > 0)
        {
            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex)
                when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                throw new ConflictException(
                    "Business settings were updated concurrently. Please retry.",
                    ex,
                    "SETTINGS_CONFLICT");
            }
        }

        await transaction.CommitAsync(cancellationToken);
        return changedKeys;
    }
}
