using System.Globalization;
using OlgaxBook.Application.BusinessManagement.OperatingHours.Contracts;
using OlgaxBook.Application.Common.Validation;

namespace OlgaxBook.Application.BusinessManagement.OperatingHours.Services;

/// <summary>
/// Parsed operating-hour interval validated under <c>D3</c> rules.
/// </summary>
public sealed record ParsedOperatingHourPeriod(
    DayOfWeek DayOfWeek,
    TimeOnly StartTime,
    TimeOnly EndTime);

/// <summary>
/// Validates weekly business operating hours and full-day holidays under <c>D3</c>
/// (<c>StartTime &lt; EndTime</c>, non-overlapping periods per weekday, valid <c>DateOnly</c> holidays).
/// </summary>
public sealed class OperatingHoursValidator
{
    public const int MaxHolidayNameLength = 200;

    public static readonly IReadOnlyList<(DayOfWeek Day, string Key, string Label)> CanonicalWeekdays =
    [
        (DayOfWeek.Monday, "monday", "Monday"),
        (DayOfWeek.Tuesday, "tuesday", "Tuesday"),
        (DayOfWeek.Wednesday, "wednesday", "Wednesday"),
        (DayOfWeek.Thursday, "thursday", "Thursday"),
        (DayOfWeek.Friday, "friday", "Friday"),
        (DayOfWeek.Saturday, "saturday", "Saturday"),
        (DayOfWeek.Sunday, "sunday", "Sunday"),
    ];

    private static readonly Dictionary<string, (DayOfWeek Day, string Key, string Label)> WeekdayByKey =
        CanonicalWeekdays.ToDictionary(
            item => item.Key,
            item => item,
            StringComparer.OrdinalIgnoreCase);

    public static string ToDayKey(DayOfWeek dayOfWeek)
    {
        return dayOfWeek switch
        {
            DayOfWeek.Monday => "monday",
            DayOfWeek.Tuesday => "tuesday",
            DayOfWeek.Wednesday => "wednesday",
            DayOfWeek.Thursday => "thursday",
            DayOfWeek.Friday => "friday",
            DayOfWeek.Saturday => "saturday",
            DayOfWeek.Sunday => "sunday",
            _ => throw new ArgumentOutOfRangeException(nameof(dayOfWeek), dayOfWeek, "Unsupported day of week."),
        };
    }

    public IReadOnlyList<ParsedOperatingHourPeriod> ValidateAndParse(
        UpdateBusinessOperatingHoursRequest? request)
    {
        var errors = new ValidationErrorBuilder();

        if (request is null)
        {
            errors.Add("request", "Request body is required.");
            errors.ThrowIfHasErrors("Please provide a valid weekly operating hours schedule.");
            return [];
        }

        if (request.Days is null)
        {
            errors.Add("days", "Weekly days collection is required.");
            errors.ThrowIfHasErrors("Please provide a valid weekly operating hours schedule.");
            return [];
        }

        var seenDays = new HashSet<DayOfWeek>();
        var parsedPeriods = new List<ParsedOperatingHourPeriod>();

        foreach (var dayEntry in request.Days)
        {
            if (dayEntry is null || string.IsNullOrWhiteSpace(dayEntry.DayOfWeek))
            {
                errors.Add("days", "Each day entry must specify a valid weekday.");
                continue;
            }

            if (!WeekdayByKey.TryGetValue(dayEntry.DayOfWeek.Trim(), out var dayMeta))
            {
                errors.Add("days", $"Unsupported weekday '{dayEntry.DayOfWeek}'.");
                continue;
            }

            if (!seenDays.Add(dayMeta.Day))
            {
                errors.Add(dayMeta.Key, $"{dayMeta.Label}: Duplicate weekday entry is not allowed.");
                continue;
            }

            var periods = dayEntry.Periods ?? Array.Empty<UpdateOperatingHourPeriodRequest>();
            var dayParsed = new List<ParsedOperatingHourPeriod>(periods.Count);
            var hasFormatOrOrderError = false;

            foreach (var period in periods)
            {
                if (period is null ||
                    !TryParseTime(period.StartTime, out var startTime) ||
                    !TryParseTime(period.EndTime, out var endTime))
                {
                    errors.Add(
                        dayMeta.Key,
                        $"{dayMeta.Label}: Opening and closing times must use HH:mm format.");
                    hasFormatOrOrderError = true;
                    break;
                }

                if (startTime >= endTime)
                {
                    errors.Add(
                        dayMeta.Key,
                        $"{dayMeta.Label}: Closing time must be later than opening time.");
                    hasFormatOrOrderError = true;
                    break;
                }

                dayParsed.Add(new ParsedOperatingHourPeriod(dayMeta.Day, startTime, endTime));
            }

            if (hasFormatOrOrderError || dayParsed.Count == 0)
            {
                continue;
            }

            dayParsed.Sort((left, right) => left.StartTime.CompareTo(right.StartTime));

            var hasOverlap = false;
            for (var i = 1; i < dayParsed.Count; i++)
            {
                if (dayParsed[i].StartTime < dayParsed[i - 1].EndTime)
                {
                    hasOverlap = true;
                    break;
                }
            }

            if (hasOverlap)
            {
                errors.Add(
                    dayMeta.Key,
                    $"{dayMeta.Label}: Time periods on the same day cannot overlap.");
                continue;
            }

            parsedPeriods.AddRange(dayParsed);
        }

        errors.ThrowIfHasErrors("Please fix the highlighted operating hours errors.");
        return parsedPeriods;
    }

    public string? ValidateAndNormalizeHoliday(CreateBusinessHolidayRequest? request)
    {
        var errors = new ValidationErrorBuilder();

        if (request is null)
        {
            errors.Add("request", "Request body is required.");
            errors.ThrowIfHasErrors("Please provide a valid holiday date.");
            return null;
        }

        if (request.Date == default)
        {
            errors.Add("date", "A valid holiday date (YYYY-MM-DD) is required.");
        }

        var normalizedName = string.IsNullOrWhiteSpace(request.Name)
            ? null
            : request.Name.Trim();

        if (normalizedName is not null && normalizedName.Length > MaxHolidayNameLength)
        {
            errors.Add(
                "name",
                $"Holiday name cannot exceed {MaxHolidayNameLength} characters.");
        }

        errors.ThrowIfHasErrors("Please correct the holiday details and try again.");
        return normalizedName;
    }

    private static bool TryParseTime(string? raw, out TimeOnly time)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            time = default;
            return false;
        }

        return TimeOnly.TryParseExact(
            raw.Trim(),
            "HH:mm",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out time);
    }
}
