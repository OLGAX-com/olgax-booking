using OlgaxBook.Application.BusinessManagement.Settings.Contracts;

namespace OlgaxBook.Application.BusinessManagement.Settings.Abstractions;

/// <summary>
/// Effective typed operational policies resolved from persisted overrides and defaults.
/// Consumed by Module 2 (<c>M2-F02</c>/<c>M2-F03</c>) and Module 4 (<c>M4-F01</c>/<c>M4-F02</c>).
/// </summary>
public sealed record EffectiveBusinessSettings(
    BookingPoliciesDto BookingPolicies,
    NotificationPoliciesDto NotificationPolicies);

/// <summary>
/// Cross-module Application read contract for operational business settings (<c>M5-F04</c>).
/// </summary>
public interface IBusinessSettingsReader
{
    Task<EffectiveBusinessSettings> GetEffectiveSettingsAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Application use-case boundary for managing business operational settings (<c>M5-F04</c>).
/// </summary>
public interface IBusinessSettingsService
{
    Task<BusinessSettingsResponse> GetSettingsAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);

    Task<BusinessSettingsResponse> UpdateSettingsAsync(
        Guid businessId,
        UpdateBusinessSettingsRequest request,
        CancellationToken cancellationToken = default);
}
