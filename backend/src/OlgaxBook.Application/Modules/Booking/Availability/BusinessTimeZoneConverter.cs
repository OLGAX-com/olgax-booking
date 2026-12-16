using OlgaxBook.Application.Common.Exceptions;

namespace OlgaxBook.Application.Modules.Booking.Availability;

/// <summary>
/// Converts business-local calendar dates (<see cref="DateOnly"/>) and local clock times
/// (<see cref="TimeOnly"/>) in <c>Business.TimeZone</c> to UTC intervals safely across
/// UTC-midnight boundaries and Daylight Saving Time (DST) transitions (<c>D3</c> / <c>M2-F02</c>).
/// </summary>
public static class BusinessTimeZoneConverter
{
    private const int MaxSpringForwardSearchMinutes = 180;

    /// <summary>
    /// Resolves an IANA/system timezone identifier or throws <see cref="AppValidationException"/>.
    /// </summary>
    public static TimeZoneInfo ResolveTimeZone(string businessTimeZoneId)
    {
        if (string.IsNullOrWhiteSpace(businessTimeZoneId) ||
            !TimeZoneInfo.TryFindSystemTimeZoneById(businessTimeZoneId.Trim(), out var timeZone))
        {
            throw AppValidationException.ForField(
                "timeZone",
                "Business timezone identifier is invalid.");
        }

        return timeZone;
    }

    /// <summary>
    /// Returns the exact UTC half-open bounds <c>[local 00:00, next local 00:00)</c> for a
    /// business-local calendar date. Produces 23h on spring-forward days and 25h on fall-back days.
    /// </summary>
    public static UtcTimeInterval GetLocalDayBoundsUtc(DateOnly date, string businessTimeZoneId)
    {
        var timeZone = ResolveTimeZone(businessTimeZoneId);
        return GetLocalDayBoundsUtc(date, timeZone);
    }

    /// <summary>
    /// Returns the exact UTC half-open bounds <c>[local 00:00, next local 00:00)</c> for a
    /// business-local calendar date in <paramref name="timeZone"/>.
    /// </summary>
    public static UtcTimeInterval GetLocalDayBoundsUtc(DateOnly date, TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);

        var startUtc = ConvertLocalDateTimeToUtc(
            date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified),
            timeZone,
            preferEarlierInstant: true);

        var endUtc = ConvertLocalDateTimeToUtc(
            date.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified),
            timeZone,
            preferEarlierInstant: true);

        return new UtcTimeInterval(startUtc, endUtc);
    }

    /// <summary>
    /// Converts a same-day business-local range (<paramref name="startTime"/> to <paramref name="endTime"/>)
    /// into a UTC interval. Returns <c>null</c> if <paramref name="endTime"/> is not after
    /// <paramref name="startTime"/> or if the entire range collapses inside a DST spring-forward gap.
    /// </summary>
    public static UtcTimeInterval? ConvertLocalRangeToUtc(
        DateOnly date,
        TimeOnly startTime,
        TimeOnly endTime,
        TimeZoneInfo timeZone)
    {
        ArgumentNullException.ThrowIfNull(timeZone);

        if (endTime <= startTime)
        {
            return null;
        }

        var localStart = date.ToDateTime(startTime, DateTimeKind.Unspecified);
        var localEnd = date.ToDateTime(endTime, DateTimeKind.Unspecified);

        // On DST fall-back days, prefer the earlier (daylight) offset for StartTime and
        // the later (standard) offset for EndTime so continuous wall-clock shifts are preserved.
        var startUtc = ConvertLocalDateTimeToUtc(localStart, timeZone, preferEarlierInstant: true);
        var endUtc = ConvertLocalDateTimeToUtc(localEnd, timeZone, preferEarlierInstant: false);

        return UtcTimeInterval.TryCreate(startUtc, endUtc);
    }

    /// <summary>
    /// Converts an unspecified local <see cref="DateTime"/> in <paramref name="timeZone"/> to UTC,
    /// handling DST spring-forward (non-existent) and fall-back (ambiguous) local times safely.
    /// </summary>
    public static DateTimeOffset ConvertLocalDateTimeToUtc(
        DateTime localDateTime,
        TimeZoneInfo timeZone,
        bool preferEarlierInstant)
    {
        ArgumentNullException.ThrowIfNull(timeZone);

        var unspecified = DateTime.SpecifyKind(localDateTime, DateTimeKind.Unspecified);

        if (timeZone.IsInvalidTime(unspecified))
        {
            var adjusted = AdvancePastInvalidTime(unspecified, timeZone);
            var adjustedOffset = timeZone.GetUtcOffset(adjusted);
            return new DateTimeOffset(adjusted, adjustedOffset).ToUniversalTime();
        }

        if (timeZone.IsAmbiguousTime(unspecified))
        {
            var offsets = timeZone.GetAmbiguousTimeOffsets(unspecified);
            // Larger UTC offset (e.g. -04:00 vs -05:00) corresponds to the earlier UTC instant.
            var chosenOffset = preferEarlierInstant ? offsets.Max() : offsets.Min();
            return new DateTimeOffset(unspecified, chosenOffset).ToUniversalTime();
        }

        var offset = timeZone.GetUtcOffset(unspecified);
        return new DateTimeOffset(unspecified, offset).ToUniversalTime();
    }

    private static DateTime AdvancePastInvalidTime(DateTime invalidLocalDateTime, TimeZoneInfo timeZone)
    {
        var candidate = invalidLocalDateTime;
        for (var minute = 1; minute <= MaxSpringForwardSearchMinutes; minute++)
        {
            candidate = invalidLocalDateTime.AddMinutes(minute);
            if (!timeZone.IsInvalidTime(candidate))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException(
            $"Unable to resolve DST gap for '{invalidLocalDateTime:O}' in timezone '{timeZone.Id}'.");
    }
}
