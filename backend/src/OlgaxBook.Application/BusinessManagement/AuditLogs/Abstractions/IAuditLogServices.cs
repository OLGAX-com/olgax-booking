using OlgaxBook.Application.BusinessManagement.AuditLogs.Contracts;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.Application.BusinessManagement.AuditLogs.Abstractions;

/// <summary>
/// Joined persistence projection of a <c>BusinessAuditLog</c> row with actor display name and membership role.
/// </summary>
public sealed record AuditLogRecord(
    Guid Id,
    Guid? ActorUserId,
    string? ActorFullName,
    BusinessRole? ActorRole,
    string Action,
    string EntityType,
    Guid? EntityId,
    string? Metadata,
    DateTimeOffset OccurredAtUtc);

public interface IAuditLogRepository
{
    Task<(IReadOnlyList<AuditLogRecord> Items, int TotalCount)> GetPagedAsync(
        Guid businessId,
        IReadOnlyCollection<string>? entityTypes,
        DateTimeOffset? fromUtcInclusive,
        DateTimeOffset? toUtcExclusive,
        string? actorSearch,
        int skip,
        int take,
        PagedSortQuery? sorting = null,
        CancellationToken cancellationToken = default);
}

public interface IAuditLogService
{
    Task<PagedResponse<BusinessAuditLogItemDto>> GetAuditLogsAsync(
        Guid businessId,
        AuditLogQueryRequest query,
        CancellationToken cancellationToken = default);
}
