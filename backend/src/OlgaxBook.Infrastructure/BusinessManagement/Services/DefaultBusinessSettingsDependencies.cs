using Microsoft.Extensions.Logging;
using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;

namespace OlgaxBook.Infrastructure.BusinessManagement.Services;

/// <summary>
/// TEMPORARY fallback implementation for <see cref="IBusinessSettingsAccessService"/>.
/// <para>
/// This adapter exists ONLY because Module 1 (<c>Business</c>, <c>BusinessMembership</c>)
/// and shared foundation tasks <c>SF-02</c> (<c>ICurrentUser</c>) and <c>SF-03</c>
/// (business membership &amp; <c>Owner</c>/<c>Admin</c> policy authorization) have not yet
/// been merged to this branch.
/// </para>
/// <para>
/// Replace this registration with live <c>SF-02</c>/<c>SF-03</c> authorization and Module 1
/// business lookup before staging or production deployment.
/// </para>
/// </summary>
public sealed class TemporaryBusinessSettingsAccessService : IBusinessSettingsAccessService
{
    private readonly ILogger<TemporaryBusinessSettingsAccessService> _logger;

    public TemporaryBusinessSettingsAccessService(
        ILogger<TemporaryBusinessSettingsAccessService> logger)
    {
        _logger = logger;
    }

    public Task<BusinessSettingsAccessResult> AuthorizeManageSettingsAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        _logger.LogDebug(
            "Using temporary M5-F04 access fallback for BusinessId {BusinessId} until SF-02/SF-03/M1 are merged.",
            businessId);

        return Task.FromResult(
            new BusinessSettingsAccessResult(
                BusinessSettingsAccessStatus.Allowed,
                ActorUserId: null,
                BusinessName: "Workspace",
                BusinessTimeZone: "Asia/Colombo"));
    }
}

/// <summary>
/// TEMPORARY fallback implementation for <see cref="IBusinessSettingsAuditPublisher"/>.
/// <para>
/// Logs non-sensitive changed setting keys until <c>SF-06</c> (in-process event dispatcher)
/// and <c>M5-F06</c> (<c>BusinessAuditLog</c> persistence) are merged.
/// </para>
/// </summary>
public sealed class TemporaryBusinessSettingsAuditPublisher : IBusinessSettingsAuditPublisher
{
    private readonly ILogger<TemporaryBusinessSettingsAuditPublisher> _logger;

    public TemporaryBusinessSettingsAuditPublisher(
        ILogger<TemporaryBusinessSettingsAuditPublisher> logger)
    {
        _logger = logger;
    }

    public Task PublishSettingsUpdatedAsync(
        Guid businessId,
        Guid? actorUserId,
        IReadOnlyCollection<string> changedKeys,
        DateTimeOffset occurredAtUtc,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation(
            "Audit event [BusinessSettingsUpdated] BusinessId={BusinessId} ActorUserId={ActorUserId} ChangedKeys={ChangedKeys} OccurredAtUtc={OccurredAtUtc}",
            businessId,
            actorUserId,
            string.Join(",", changedKeys),
            occurredAtUtc);

        return Task.CompletedTask;
    }
}
