using Microsoft.EntityFrameworkCore;
using OlgaxBook.Application.BusinessManagement.AuditLogs.Abstractions;
using OlgaxBook.Application.BusinessManagement.AuditLogs.Services;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Domain.Modules.BusinessManagement.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.BusinessManagement.Repositories;

/// <summary>
/// EF Core repository for read-only <c>business_audit_logs</c> queries (<c>M5-F06</c>).
/// Keeps <c>CountAsync</c> free of unnecessary joins when <c>actorSearch</c> is empty,
/// uses PostgreSQL <c>ILike</c> with wildcard escaping, and batch-loads actor metadata
/// for the current page to preserve exact sort order.
/// </summary>
public sealed class AuditLogRepository : IAuditLogRepository
{
    private readonly OlgaxBookDbContext _dbContext;

    public AuditLogRepository(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<(IReadOnlyList<AuditLogRecord> Items, int TotalCount)> GetPagedAsync(
        Guid businessId,
        IReadOnlyCollection<string>? entityTypes,
        DateTimeOffset? fromUtcInclusive,
        DateTimeOffset? toUtcExclusive,
        string? actorSearch,
        int skip,
        int take,
        PagedSortQuery? sorting = null,
        CancellationToken cancellationToken = default)
    {
        IQueryable<BusinessAuditLog> baseLogs = _dbContext.BusinessAuditLogs
            .AsNoTracking()
            .Where(log => log.BusinessId == businessId);

        if (entityTypes is { Count: > 0 })
        {
            baseLogs = baseLogs.Where(log => entityTypes.Contains(log.EntityType));
        }

        if (fromUtcInclusive.HasValue)
        {
            var fromUtc = fromUtcInclusive.Value;
            baseLogs = baseLogs.Where(log => log.OccurredAt >= fromUtc);
        }

        if (toUtcExclusive.HasValue)
        {
            var toUtc = toUtcExclusive.Value;
            baseLogs = baseLogs.Where(log => log.OccurredAt < toUtc);
        }

        if (!string.IsNullOrWhiteSpace(actorSearch))
        {
            var trimmed = actorSearch.Trim();
            var pattern = PostgreSqlLikePattern.Contains(trimmed);
            var matchesSystem = "system".Contains(trimmed, StringComparison.OrdinalIgnoreCase);

            baseLogs = baseLogs.Where(log =>
                (log.ActorUserId != null && _dbContext.Users.Any(u =>
                    u.Id == log.ActorUserId &&
                    EF.Functions.ILike(u.FullName, pattern, PostgreSqlLikePattern.EscapeCharacter))) ||
                (matchesSystem && log.ActorUserId == null));
        }

        var totalCount = await baseLogs.CountAsync(cancellationToken);
        if (totalCount == 0)
        {
            return ([], 0);
        }

        var sortedLogs = AuditLogService.AuditLogSortWhitelist.Apply(
            baseLogs,
            sorting ?? new PagedSortQuery());

        var pageRows = await sortedLogs
            .Skip(skip)
            .Take(take)
            .Select(log => new
            {
                log.Id,
                log.ActorUserId,
                log.Action,
                log.EntityType,
                log.EntityId,
                log.Metadata,
                log.OccurredAt,
            })
            .ToListAsync(cancellationToken);

        if (pageRows.Count == 0)
        {
            return ([], totalCount);
        }

        var actorIds = pageRows
            .Where(r => r.ActorUserId.HasValue)
            .Select(r => r.ActorUserId!.Value)
            .Distinct()
            .ToArray();

        Dictionary<Guid, string> actorNames = new();
        Dictionary<Guid, BusinessRole> actorRoles = new();

        if (actorIds.Length > 0)
        {
            actorNames = await _dbContext.Users
                .AsNoTracking()
                .Where(u => actorIds.Contains(u.Id))
                .Select(u => new { u.Id, u.FullName })
                .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);

            actorRoles = await _dbContext.BusinessMemberships
                .AsNoTracking()
                .Where(m => m.BusinessId == businessId && actorIds.Contains(m.UserId))
                .Select(m => new { m.UserId, m.Role })
                .ToDictionaryAsync(m => m.UserId, m => m.Role, cancellationToken);
        }

        var items = pageRows
            .Select(row => new AuditLogRecord(
                row.Id,
                row.ActorUserId,
                row.ActorUserId.HasValue && actorNames.TryGetValue(row.ActorUserId.Value, out var name)
                    ? name
                    : null,
                row.ActorUserId.HasValue && actorRoles.TryGetValue(row.ActorUserId.Value, out var role)
                    ? role
                    : null,
                row.Action,
                row.EntityType,
                row.EntityId,
                row.Metadata,
                row.OccurredAt))
            .ToList();

        return (items, totalCount);
    }
}
