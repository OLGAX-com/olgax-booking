using OlgaxBook.Application.Common.Contracts;

namespace OlgaxBook.Application.BusinessManagement.AuditLogs.Contracts;

/// <summary>
/// Read-only audit log entry returned by <c>GET /api/v1/businesses/{businessId}/audit-logs</c>.
/// </summary>
public sealed record BusinessAuditLogItemDto(
    Guid Id,
    Guid? ActorUserId,
    string ActorDisplayName,
    string? ActorRole,
    string Action,
    string EntityType,
    Guid? EntityId,
    string Summary,
    DateTimeOffset OccurredAtUtc);

/// <summary>
/// Filter, sort, and pagination parameters for <c>GET /api/v1/businesses/{businessId}/audit-logs</c>.
/// </summary>
public sealed record AuditLogQueryRequest : PagedSortQuery
{
    public string? EntityType { get; init; }
    public DateOnly? StartDate { get; init; }
    public DateOnly? EndDate { get; init; }
    public string? Actor { get; init; }
}
