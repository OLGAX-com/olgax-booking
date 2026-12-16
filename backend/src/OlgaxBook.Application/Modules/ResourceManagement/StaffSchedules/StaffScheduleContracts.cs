namespace OlgaxBook.Application.Modules.ResourceManagement.StaffSchedules;

/// <summary>
/// Recurring weekly shift persisted with local clock times (<c>HH:mm</c>) interpreted
/// in <c>Business.TimeZone</c> (<c>M3-F05</c>).
/// </summary>
public sealed record StaffShiftDto(
    Guid Id,
    string StartTime,
    string EndTime,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo);

/// <summary>
/// Weekly recurring shifts grouped for a single weekday (<c>monday</c>.. <c>sunday</c>).
/// </summary>
public sealed record StaffDayScheduleDto(
    string DayOfWeek,
    IReadOnlyList<StaffShiftDto> Shifts);

/// <summary>
/// Response contract for <c>GET/PUT /api/v1/businesses/{businessId}/staff/{staffMemberId}/schedules</c>.
/// </summary>
public sealed record StaffScheduleResponse(
    Guid StaffMemberId,
    string BusinessTimeZone,
    IReadOnlyList<StaffDayScheduleDto> Days);

/// <summary>
/// Input shift interval (<c>HH:mm</c>, <c>StartTime &lt; EndTime</c>) for replacing staff schedules.
/// </summary>
public sealed record UpdateStaffShiftRequest(
    string StartTime,
    string EndTime,
    DateOnly? EffectiveFrom = null,
    DateOnly? EffectiveTo = null);

/// <summary>
/// Input weekday shift group in <see cref="UpdateStaffScheduleRequest"/>.
/// </summary>
public sealed record UpdateStaffDayScheduleRequest(
    string DayOfWeek,
    IReadOnlyList<UpdateStaffShiftRequest> Shifts);

/// <summary>
/// Request payload for <c>PUT /api/v1/businesses/{businessId}/staff/{staffMemberId}/schedules</c>.
/// </summary>
public sealed record UpdateStaffScheduleRequest(
    IReadOnlyList<UpdateStaffDayScheduleRequest> Days);

/// <summary>
/// Validated recurring shift ready for persistence as local <see cref="TimeOnly"/>.
/// </summary>
public sealed record ParsedStaffShift(
    DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo);

/// <summary>
/// Staff ownership and timezone metadata needed for view-own enforcement and response shaping.
/// </summary>
public sealed record StaffScheduleOwnershipInfo(
    Guid StaffMemberId,
    Guid? LinkedUserId,
    string BusinessTimeZone);

/// <summary>
/// Stored shift read back from PostgreSQL.
/// </summary>
public sealed record StoredStaffShift(
    Guid Id,
    DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo);
