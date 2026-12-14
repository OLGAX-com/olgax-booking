using System.Text.Json;
using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;
using OlgaxBook.Domain.Modules.BusinessManagement.Entities;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.BusinessManagement.Services;

/// <summary>
/// Persists non-sensitive operational settings audit events into <see cref="BusinessAuditLog"/>
/// (<c>business_audit_logs</c>) whenever whitelisted settings change.
/// </summary>
public sealed class BusinessSettingsAuditPublisher : IBusinessSettingsAuditPublisher
{
    private readonly OlgaxBookDbContext _dbContext;

    public BusinessSettingsAuditPublisher(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task PublishSettingsUpdatedAsync(
        Guid businessId,
        Guid? actorUserId,
        IReadOnlyCollection<string> changedKeys,
        DateTimeOffset occurredAtUtc,
        CancellationToken cancellationToken = default)
    {
        var metadataJson = JsonSerializer.Serialize(new
        {
            changedKeys,
        });

        var entry = new BusinessAuditLog
        {
            Id = Guid.NewGuid(),
            BusinessId = businessId,
            ActorUserId = actorUserId,
            Action = "Updated",
            EntityType = "BusinessSettings",
            EntityId = businessId,
            Metadata = metadataJson,
            OccurredAt = occurredAtUtc,
        };

        await _dbContext.BusinessAuditLogs.AddAsync(entry, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
