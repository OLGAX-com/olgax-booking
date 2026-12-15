using System.Text.Json;
using OlgaxBook.Application.BusinessManagement.OperatingHours.Abstractions;
using OlgaxBook.Domain.Modules.BusinessManagement.Entities;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.BusinessManagement.Services;

/// <summary>
/// Persists non-sensitive business administration audit entries to <c>business_audit_logs</c>.
/// </summary>
public sealed class BusinessAuditLogWriter : IBusinessAuditLogWriter
{
    private readonly OlgaxBookDbContext _dbContext;

    public BusinessAuditLogWriter(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task WriteAsync(
        Guid businessId,
        Guid? actorUserId,
        string action,
        string entityType,
        Guid? entityId,
        object? metadata,
        DateTimeOffset occurredAtUtc,
        CancellationToken cancellationToken = default)
    {
        var metadataJson = metadata is null
            ? null
            : JsonSerializer.Serialize(metadata);

        var entry = new BusinessAuditLog
        {
            Id = Guid.NewGuid(),
            BusinessId = businessId,
            ActorUserId = actorUserId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Metadata = metadataJson,
            OccurredAt = occurredAtUtc,
        };

        await _dbContext.BusinessAuditLogs.AddAsync(entry, cancellationToken);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
