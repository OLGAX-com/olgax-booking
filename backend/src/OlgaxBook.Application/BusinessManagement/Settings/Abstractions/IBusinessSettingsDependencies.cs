namespace OlgaxBook.Application.BusinessManagement.Settings.Abstractions;

/// <summary>
/// Module-boundary port for recording <c>BusinessAuditLog</c> entries (<c>M5-F06</c>)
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
