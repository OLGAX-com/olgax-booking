using OlgaxBook.Application.BusinessManagement.OperatingHours.Contracts;

namespace OlgaxBook.Application.BusinessManagement.OperatingHours.Abstractions;

/// <summary>
/// Effective opening/closing interval for a business weekday (<c>StartTime &lt; EndTime</c>).
/// </summary>
public sealed record EffectiveTimeRange(TimeOnly StartTime, TimeOnly EndTime);

/// <summary>
/// Effective business schedule for a specific calendar <see cref="Date"/> in <c>Business.TimeZone</c>,
/// applying full-day <c>BusinessHoliday</c> overrides over recurring weekly hours (<c>D3</c> / <c>M2-F02</c>).
/// </summary>
public sealed record EffectiveDateSchedule(
    DateOnly Date,
    bool IsHoliday,
    string? HolidayName,
    IReadOnlyList<EffectiveTimeRange> Periods);

/// <summary>
/// Cross-module Application read contract for operating hours and holidays (<c>M5-F05</c> / Task 67),
/// consumed by Module 2 (<c>M2-F02</c>) availability queries.
/// </summary>
public interface IOperatingHoursReader
{
    Task<IReadOnlyDictionary<DayOfWeek, IReadOnlyList<EffectiveTimeRange>>> GetWeeklyHoursAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);

    Task<bool> IsHolidayAsync(
        Guid businessId,
        DateOnly date,
        CancellationToken cancellationToken = default);

    Task<EffectiveDateSchedule> GetEffectiveScheduleForDateAsync(
        Guid businessId,
        DateOnly date,
        CancellationToken cancellationToken = default);
}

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
