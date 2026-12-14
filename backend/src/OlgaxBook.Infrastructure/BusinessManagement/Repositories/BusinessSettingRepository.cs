using Microsoft.EntityFrameworkCore;
using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;
using OlgaxBook.Domain.BusinessManagement;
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
                if (existingSetting.UpdateValue(value, updatedAtUtc))
                {
                    changedKeys.Add(key);
                }
            }
            else
            {
                var created = BusinessSetting.Create(
                    businessId,
                    key,
                    value,
                    updatedAtUtc);

                await _dbContext.BusinessSettings.AddAsync(created, cancellationToken);
                changedKeys.Add(key);
            }
        }

        if (changedKeys.Count > 0)
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return changedKeys;
    }
}
