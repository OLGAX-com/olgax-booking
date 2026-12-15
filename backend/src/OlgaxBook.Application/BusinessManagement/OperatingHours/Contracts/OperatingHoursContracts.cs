namespace OlgaxBook.Application.BusinessManagement.OperatingHours.Contracts;

/// <summary>
/// Single opening/closing interval evaluated in the business's local timezone (<c>D3</c>).
/// </summary>
public sealed record OperatingHourPeriodDto(
    Guid Id,
    string StartTime,
    string EndTime);

/// <summary>
/// Weekly operating periods for a single weekday (<c>Periods</c> is empty when closed).
/// </summary>
public sealed record DayOperatingHoursDto(
    string DayOfWeek,
    IReadOnlyList<OperatingHourPeriodDto> Periods);

/// <summary>
/// Response contract for <c>GET</c> and <c>PUT /api/v1/businesses/{businessId}/business-hours</c>.
/// </summary>
public sealed record BusinessOperatingHoursResponse(
    Guid BusinessId,
    string BusinessTimeZone,
    IReadOnlyList<DayOperatingHoursDto> Days,
    DateTimeOffset? UpdatedAtUtc);

/// <summary>
/// Input interval for updating weekly operating hours (<c>HH:mm</c>, <c>StartTime &lt; EndTime</c>).
/// </summary>
public sealed record UpdateOperatingHourPeriodRequest(
    string StartTime,
    string EndTime);

/// <summary>
/// Input schedule for a single weekday in <see cref="UpdateBusinessOperatingHoursRequest"/>.
/// </summary>
public sealed record UpdateDayOperatingHoursRequest(
    string DayOfWeek,
    IReadOnlyList<UpdateOperatingHourPeriodRequest> Periods);

/// <summary>
/// Request payload for <c>PUT /api/v1/businesses/{businessId}/business-hours</c>.
/// </summary>
public sealed record UpdateBusinessOperatingHoursRequest(
    IReadOnlyList<UpdateDayOperatingHoursRequest> Days);

/// <summary>
/// Full-day business closure holiday (<c>D3</c> / <c>M5-F05</c>).
/// </summary>
public sealed record BusinessHolidayItemDto(
    Guid Id,
    DateOnly Date,
    string? Name);

/// <summary>
/// Request payload for <c>POST /api/v1/businesses/{businessId}/holidays</c>.
/// </summary>
public sealed record CreateBusinessHolidayRequest(
    DateOnly Date,
    string? Name);
