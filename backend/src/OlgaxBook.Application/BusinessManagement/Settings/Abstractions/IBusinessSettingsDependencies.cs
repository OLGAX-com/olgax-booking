namespace OlgaxBook.Application.BusinessManagement.Settings.Abstractions;

public enum BusinessSettingsAccessStatus
{
    Allowed,
    NotAuthenticated,
    Forbidden,
    NotFound,
}

public sealed record BusinessSettingsAccessResult(
    BusinessSettingsAccessStatus Status,
    Guid? ActorUserId = null,
    string? BusinessName = null,
    string? BusinessTimeZone = null,
    string? ErrorDetail = null);

/// <summary>
/// Module-boundary port for verifying <c>Owner</c>/<c>Admin</c> business membership (<c>D2</c>/<c>D8</c>)
/// and resolving <c>Business</c> display metadata (<c>Name</c>, <c>TimeZone</c>) owned by Module 1.
/// </summary>
public interface IBusinessSettingsAccessService
{
    Task<BusinessSettingsAccessResult> AuthorizeManageSettingsAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Module-boundary port for emitting <c>BusinessAuditLog</c> events (<c>SF-06</c> / <c>M5-F06</c>)
/// when operational settings change, without storing secrets in audit metadata.
/// </summary>
public interface IBusinessSettingsAuditPublisher
{
    Task PublishSettingsUpdatedAsync(
        Guid businessId,
        Guid? actorUserId,
        IReadOnlyCollection<string> changedKeys,
        DateTimeOffset occurredAtUtc,
        CancellationToken cancellationToken = default);
}
