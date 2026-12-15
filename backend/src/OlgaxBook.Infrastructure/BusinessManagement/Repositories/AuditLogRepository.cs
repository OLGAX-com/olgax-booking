using Microsoft.EntityFrameworkCore;
using OlgaxBook.Application.BusinessManagement.AuditLogs.Abstractions;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.BusinessManagement.Repositories;

/// <summary>
/// EF Core repository for read-only <c>business_audit_logs</c> queries (<c>M5-F06</c>).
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
        CancellationToken cancellationToken = default)
    {
        var query =
            from log in _dbContext.BusinessAuditLogs.AsNoTracking()
            where log.BusinessId == businessId
            join user in _dbContext.Users.AsNoTracking()
                on log.ActorUserId equals user.Id into userGroup
            from user in userGroup.DefaultIfEmpty()
            join membership in _dbContext.BusinessMemberships.AsNoTracking()
                    .Where(m => m.BusinessId == businessId)
                on log.ActorUserId equals membership.UserId into membershipGroup
            from membership in membershipGroup.DefaultIfEmpty()
            select new
            {
                log.Id,
                log.ActorUserId,
                ActorFullName = user != null ? user.FullName : null,
                ActorRole = membership != null ? (BusinessRole?)membership.Role : null,
                log.Action,
                log.EntityType,
                log.EntityId,
                log.Metadata,
                log.OccurredAt,
            };

        if (entityTypes is { Count: > 0 })
        {
            query = query.Where(item => entityTypes.Contains(item.EntityType));
        }

        if (fromUtcInclusive.HasValue)
        {
            query = query.Where(item => item.OccurredAt >= fromUtcInclusive.Value);
        }

        if (toUtcExclusive.HasValue)
        {
            query = query.Where(item => item.OccurredAt < toUtcExclusive.Value);
        }

        if (!string.IsNullOrWhiteSpace(actorSearch))
        {
            var term = actorSearch.ToLowerInvariant();
            query = query.Where(item =>
                (item.ActorFullName != null && item.ActorFullName.ToLower().Contains(term)) ||
                (item.ActorUserId == null && "system".Contains(term)));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(item => item.OccurredAt)
            .ThenBy(item => item.Id)
            .Skip(skip)
            .Take(take)
            .Select(item => new AuditLogRecord(
                item.Id,
                item.ActorUserId,
                item.ActorFullName,
                item.ActorRole,
                item.Action,
                item.EntityType,
                item.EntityId,
                item.Metadata,
                item.OccurredAt))
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }
}
