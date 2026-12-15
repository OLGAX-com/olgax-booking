using OlgaxBook.Application.BusinessManagement.OperatingHours.Contracts;

namespace OlgaxBook.Application.BusinessManagement.OperatingHours.Abstractions;

public interface IOperatingHoursService
{
    Task<BusinessOperatingHoursResponse> GetOperatingHoursAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);

    Task<BusinessOperatingHoursResponse> UpdateOperatingHoursAsync(
        Guid businessId,
        UpdateBusinessOperatingHoursRequest request,
        CancellationToken cancellationToken = default);
}

public interface IBusinessHolidaysService
{
    Task<IReadOnlyList<BusinessHolidayItemDto>> GetHolidaysAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);

    Task<BusinessHolidayItemDto> CreateHolidayAsync(
        Guid businessId,
        CreateBusinessHolidayRequest request,
        CancellationToken cancellationToken = default);

    Task DeleteHolidayAsync(
        Guid businessId,
        Guid holidayId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Writes non-sensitive administration audit events into <c>business_audit_logs</c>.
/// </summary>
public interface IBusinessAuditLogWriter
{
    Task WriteAsync(
        Guid businessId,
        Guid? actorUserId,
        string action,
        string entityType,
        Guid? entityId,
        object? metadata,
        DateTimeOffset occurredAtUtc,
        CancellationToken cancellationToken = default);
}
