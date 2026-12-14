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

public enum BusinessSettingsOutcome
{
    Success,
    NotAuthenticated,
    Forbidden,
    NotFound,
    ValidationFailed,
}

public sealed record BusinessSettingsOperationResult(
    BusinessSettingsOutcome Outcome,
    BusinessSettingsResponse? Response = null,
    IReadOnlyDictionary<string, string[]>? ValidationErrors = null,
    string? ErrorDetail = null)
{
    public static BusinessSettingsOperationResult Ok(
        BusinessSettingsResponse response) =>
        new(BusinessSettingsOutcome.Success, Response: response);

    public static BusinessSettingsOperationResult Unauthorized(string? detail = null) =>
        new(BusinessSettingsOutcome.NotAuthenticated, ErrorDetail: detail);

    public static BusinessSettingsOperationResult Forbidden(string? detail = null) =>
        new(BusinessSettingsOutcome.Forbidden, ErrorDetail: detail);

    public static BusinessSettingsOperationResult NotFound(string? detail = null) =>
        new(BusinessSettingsOutcome.NotFound, ErrorDetail: detail);

    public static BusinessSettingsOperationResult Invalid(
        IReadOnlyDictionary<string, string[]> errors) =>
        new(
            BusinessSettingsOutcome.ValidationFailed,
            ValidationErrors: errors,
            ErrorDetail: "Please correct the highlighted settings fields and try again.");
}

/// <summary>
/// Application use-case boundary for managing business operational settings (<c>M5-F04</c>).
/// </summary>
public interface IBusinessSettingsService
{
    Task<BusinessSettingsOperationResult> GetSettingsAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);

    Task<BusinessSettingsOperationResult> UpdateSettingsAsync(
        Guid businessId,
        UpdateBusinessSettingsRequest request,
        CancellationToken cancellationToken = default);
}
