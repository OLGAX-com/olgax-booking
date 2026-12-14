using OlgaxBook.Domain.Modules.BusinessManagement.Entities;

namespace OlgaxBook.Application.BusinessManagement.Settings.Abstractions;

/// <summary>
/// Minimal business display and status projection needed by operational settings (<c>M5-F04</c>).
/// </summary>
public sealed record BusinessSettingsMetadata(
    Guid Id,
    string Name,
    string TimeZone,
    bool IsActive);

/// <summary>
/// Persistence repository for <see cref="BusinessSetting"/> records.
/// Every operation must be strictly scoped to the specified <c>BusinessId</c>.
/// </summary>
public interface IBusinessSettingRepository
{
    Task<BusinessSettingsMetadata?> GetBusinessMetadataAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BusinessSetting>> GetByBusinessIdAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Upserts whitelisted key-value pairs for <paramref name="businessId"/> and
    /// returns the list of keys whose stored values were created or changed.
    /// </summary>
    Task<IReadOnlyList<string>> UpsertRangeAsync(
        Guid businessId,
        IReadOnlyDictionary<string, string> valuesByKey,
        DateTimeOffset updatedAtUtc,
        CancellationToken cancellationToken = default);
}
