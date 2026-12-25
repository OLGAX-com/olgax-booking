using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.ResourceManagement.Enums;

namespace OlgaxBook.Application.Modules.Booking.Availability;

/// <summary>
/// Implements <see cref="IStaffFreeIntervalResolver"/> (<c>M2-F02</c> / Task 30):
/// converts local business operating hours and recurring staff shifts into UTC in <c>Business.TimeZone</c>,
/// enforces full-day holidays (<c>D3</c>), clamps <c>ExtraAvailability</c> to open business hours (<c>Q18</c>),
/// subtracts <c>Blocked</c> leave overrides, and subtracts blocking appointment segments.
/// </summary>
public sealed class StaffFreeIntervalResolver : IStaffFreeIntervalResolver
{
    public UtcTimeInterval GetBusinessDayBoundsUtc(DateOnly date, string businessTimeZoneId)
        => BusinessTimeZoneConverter.GetLocalDayBoundsUtc(date, businessTimeZoneId);

    public IReadOnlyList<UtcTimeInterval> ResolveFreeIntervals(StaffFreeIntervalRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.BusinessOperatingSchedule);
        ArgumentNullException.ThrowIfNull(request.StaffSchedules);
        ArgumentNullException.ThrowIfNull(request.StaffExceptions);
        ArgumentNullException.ThrowIfNull(request.BookedSegments);

        if (request.BusinessOperatingSchedule.Date != request.Date)
        {
            throw AppValidationException.ForField(
                "date",
                "Operating hours schedule date must match the requested availability date.");
        }

        var timeZone = BusinessTimeZoneConverter.ResolveTimeZone(request.BusinessTimeZoneId);

        // Full-day business holidays and closed weekdays yield zero bookable intervals (D3 / Q18).
        if (request.BusinessOperatingSchedule.IsHoliday ||
            request.BusinessOperatingSchedule.Periods.Count == 0)
        {
            return [];
        }

        var businessOpenIntervals = ConvertOperatingPeriodsToUtc(
            request.Date,
            request.BusinessOperatingSchedule.Periods,
            timeZone);

        if (businessOpenIntervals.Count == 0)
        {
            return [];
        }

        var recurringShiftIntervals = ConvertRecurringShiftsToUtc(
            request.Date,
            request.StaffSchedules,
            timeZone);

        // Recurring shifts are only bookable inside open business operating hours.
        var workingIntervals = UtcTimeInterval.Intersect(
            recurringShiftIntervals,
            businessOpenIntervals);

        // ExtraAvailability extends working time on non-holiday open days, still bounded by BusinessOperatingHours (Q18).
        var extraAvailabilityIntervals = ExtractValidExceptions(
            request.StaffExceptions,
            StaffAvailabilityExceptionType.ExtraAvailability);

        if (extraAvailabilityIntervals.Count > 0)
        {
            var boundedExtra = UtcTimeInterval.Intersect(
                extraAvailabilityIntervals,
                businessOpenIntervals);

            workingIntervals = UtcTimeInterval.Union(workingIntervals, boundedExtra);
        }

        if (workingIntervals.Count == 0)
        {
            return [];
        }

        // Blocked exceptions (leave/time-off) override both recurring shifts and extra availability.
        var blockedIntervals = ExtractValidExceptions(
            request.StaffExceptions,
            StaffAvailabilityExceptionType.Blocked);

        if (blockedIntervals.Count > 0)
        {
            workingIntervals = UtcTimeInterval.Subtract(workingIntervals, blockedIntervals);
        }

        if (workingIntervals.Count == 0)
        {
            return [];
        }

        // Subtract active bookings (Pending, Confirmed, Completed), ignoring Cancelled/NoShow and optional excluded appointment.
        var blockingBookingIntervals = ExtractBlockingBookings(
            request.BookedSegments,
            request.ExcludeAppointmentId);

        if (blockingBookingIntervals.Count > 0)
        {
            workingIntervals = UtcTimeInterval.Subtract(workingIntervals, blockingBookingIntervals);
        }

        return workingIntervals;
    }

    private static IReadOnlyList<UtcTimeInterval> ConvertOperatingPeriodsToUtc(
        DateOnly date,
        IReadOnlyList<OlgaxBook.Application.BusinessManagement.OperatingHours.Abstractions.EffectiveTimeRange> periods,
        TimeZoneInfo timeZone)
    {
        var converted = new List<UtcTimeInterval>(periods.Count);
        foreach (var period in periods)
        {
            var utcInterval = BusinessTimeZoneConverter.ConvertLocalRangeToUtc(
                date,
                period.StartTime,
                period.EndTime,
                timeZone);

            if (utcInterval.HasValue)
            {
                converted.Add(utcInterval.Value);
            }
        }

        return UtcTimeInterval.NormalizeAndMerge(converted);
    }

    private static IReadOnlyList<UtcTimeInterval> ConvertRecurringShiftsToUtc(
        DateOnly date,
        IReadOnlyList<StaffScheduleWindow> schedules,
        TimeZoneInfo timeZone)
    {
        var converted = new List<UtcTimeInterval>(schedules.Count);
        foreach (var schedule in schedules)
        {
            if (schedule.DayOfWeek != date.DayOfWeek)
            {
                continue;
            }

            if (schedule.EffectiveFrom.HasValue && date < schedule.EffectiveFrom.Value)
            {
                continue;
            }

            if (schedule.EffectiveTo.HasValue && date > schedule.EffectiveTo.Value)
            {
                continue;
            }

            var utcInterval = BusinessTimeZoneConverter.ConvertLocalRangeToUtc(
                date,
                schedule.StartTime,
                schedule.EndTime,
                timeZone);

            if (utcInterval.HasValue)
            {
                converted.Add(utcInterval.Value);
            }
        }

        return UtcTimeInterval.NormalizeAndMerge(converted);
    }

    private static IReadOnlyList<UtcTimeInterval> ExtractValidExceptions(
        IReadOnlyList<StaffExceptionWindow> exceptions,
        StaffAvailabilityExceptionType targetType)
    {
        var matched = new List<UtcTimeInterval>();
        foreach (var exception in exceptions)
        {
            if (exception.ExceptionType != targetType)
            {
                continue;
            }

            var interval = UtcTimeInterval.TryCreate(exception.StartAtUtc, exception.EndAtUtc);
            if (interval.HasValue)
            {
                matched.Add(interval.Value);
            }
        }

        return UtcTimeInterval.NormalizeAndMerge(matched);
    }

    private static IReadOnlyList<UtcTimeInterval> ExtractBlockingBookings(
        IReadOnlyList<BookedSegmentWindow> bookedSegments,
        Guid? excludeAppointmentId)
    {
        var blocking = new List<UtcTimeInterval>();
        foreach (var segment in bookedSegments)
        {
            if (!IsBlockingStatus(segment.AppointmentStatus))
            {
                continue;
            }

            if (excludeAppointmentId.HasValue && segment.AppointmentId == excludeAppointmentId.Value)
            {
                continue;
            }

            var interval = UtcTimeInterval.TryCreate(segment.StartAtUtc, segment.EndAtUtc);
            if (interval.HasValue)
            {
                blocking.Add(interval.Value);
            }
        }

        return UtcTimeInterval.NormalizeAndMerge(blocking);
    }

    private static bool IsBlockingStatus(AppointmentStatus status)
        => status is AppointmentStatus.Pending
            or AppointmentStatus.Confirmed
            or AppointmentStatus.Completed;
}
