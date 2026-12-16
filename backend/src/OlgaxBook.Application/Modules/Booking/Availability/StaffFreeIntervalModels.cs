using OlgaxBook.Application.BusinessManagement.OperatingHours.Abstractions;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.ResourceManagement.Enums;

namespace OlgaxBook.Application.Modules.Booking.Availability;

/// <summary>
/// Recurring staff shift definition in <c>Business.TimeZone</c> (<c>M3-F05</c>).
/// </summary>
public sealed record StaffScheduleWindow(
    DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime,
    DateOnly? EffectiveFrom,
    DateOnly? EffectiveTo);

/// <summary>
/// Staff availability exception window in UTC (<c>M3-F06</c> / <c>Q18</c>).
/// </summary>
public sealed record StaffExceptionWindow(
    DateTimeOffset StartAtUtc,
    DateTimeOffset EndAtUtc,
    StaffAvailabilityExceptionType ExceptionType);

/// <summary>
/// Persisted appointment service segment for a staff member (<c>M2-F03</c>).
/// </summary>
public sealed record BookedSegmentWindow(
    Guid AppointmentId,
    DateTimeOffset StartAtUtc,
    DateTimeOffset EndAtUtc,
    AppointmentStatus AppointmentStatus);

/// <summary>
/// Input snapshot for resolving a staff member's UTC free intervals on a single business-local date.
/// </summary>
public sealed record StaffFreeIntervalRequest(
    DateOnly Date,
    string BusinessTimeZoneId,
    EffectiveDateSchedule BusinessOperatingSchedule,
    IReadOnlyList<StaffScheduleWindow> StaffSchedules,
    IReadOnlyList<StaffExceptionWindow> StaffExceptions,
    IReadOnlyList<BookedSegmentWindow> BookedSegments,
    Guid? ExcludeAppointmentId = null);

/// <summary>
/// Computes a staff member's bookable UTC intervals on a business-local calendar date (<c>M2-F02</c> / Task 30).
/// </summary>
public interface IStaffFreeIntervalResolver
{
    /// <summary>
    /// Returns normalized, sorted, non-overlapping UTC intervals where the staff member is free on the requested date.
    /// </summary>
    IReadOnlyList<UtcTimeInterval> ResolveFreeIntervals(StaffFreeIntervalRequest request);

    /// <summary>
    /// Returns the exact UTC day bounds <c>[local 00:00, next local 00:00)</c> for querying overlapping exceptions and bookings.
    /// </summary>
    UtcTimeInterval GetBusinessDayBoundsUtc(DateOnly date, string businessTimeZoneId);
}
