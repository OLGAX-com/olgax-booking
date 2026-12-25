using System.Globalization;

using OlgaxBook.Application.BusinessManagement.OperatingHours.Services;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Common.Validation;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.Application.Modules.ResourceManagement.StaffSchedules;

/// <summary>
/// Enforces local-time interval/overlap validation, <c>Staff</c> view-own scoping (<c>D2</c>),
/// and atomic recurring schedule replacement (<c>M3-F05</c>).
/// </summary>
public sealed class StaffScheduleService : IStaffScheduleService
{
    private const string StaffNotFoundMessage = "Staff member was not found.";
    private const string StaffNotFoundCode = "STAFF_MEMBER_NOT_FOUND";

    private static readonly Dictionary<string, (DayOfWeek Day, string Key, string Label)> WeekdayByKey =
        OperatingHoursValidator.CanonicalWeekdays.ToDictionary(
            item => item.Key,
            item => item,
            StringComparer.OrdinalIgnoreCase);

    private readonly IStaffScheduleStore _store;
    private readonly IBusinessAuthorizationService _authorizationService;
    private readonly ICurrentUser _currentUser;

    public StaffScheduleService(
        IStaffScheduleStore store,
        IBusinessAuthorizationService authorizationService,
        ICurrentUser currentUser)
    {
        _store = store;
        _authorizationService = authorizationService;
        _currentUser = currentUser;
    }

    public async Task<StaffScheduleResponse> GetScheduleAsync(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken = default)
    {
        var membership = await _authorizationService.AuthorizeAsync(
            businessId,
            BusinessPermissions.BusinessAccess,
            cancellationToken);

        var ownership = await _store.GetOwnershipInfoAsync(
            businessId,
            staffMemberId,
            cancellationToken);

        if (ownership is null)
        {
            throw new NotFoundException(StaffNotFoundMessage, StaffNotFoundCode);
        }

        if (membership.Role == BusinessRole.Staff)
        {
            var currentUserId = _currentUser.UserId ?? membership.UserId;
            if (!ownership.LinkedUserId.HasValue || ownership.LinkedUserId.Value != currentUserId)
            {
                throw new ForbiddenException("Staff members can only view their own schedule.");
            }
        }

        var shifts = await _store.GetShiftsAsync(businessId, staffMemberId, cancellationToken);
        return BuildResponse(staffMemberId, ownership.BusinessTimeZone, shifts);
    }

    public async Task<StaffScheduleResponse> ReplaceScheduleAsync(
        Guid businessId,
        Guid staffMemberId,
        UpdateStaffScheduleRequest request,
        CancellationToken cancellationToken = default)
    {
        var parsedShifts = ValidateAndParse(request);

        var ownership = await _store.GetOwnershipInfoAsync(
            businessId,
            staffMemberId,
            cancellationToken);

        if (ownership is null)
        {
            throw new NotFoundException(StaffNotFoundMessage, StaffNotFoundCode);
        }

        var saved = await _store.ReplaceScheduleAsync(
            businessId,
            staffMemberId,
            parsedShifts,
            cancellationToken);

        if (saved is null)
        {
            throw new NotFoundException(StaffNotFoundMessage, StaffNotFoundCode);
        }

        return BuildResponse(staffMemberId, ownership.BusinessTimeZone, saved);
    }

    public static IReadOnlyList<ParsedStaffShift> ValidateAndParse(UpdateStaffScheduleRequest? request)
    {
        var errors = new ValidationErrorBuilder();

        if (request is null)
        {
            errors.Add("request", "Request body is required.");
            errors.ThrowIfHasErrors("Please provide a valid recurring weekly schedule.");
            return [];
        }

        if (request.Days is null)
        {
            errors.Add("days", "Weekly days collection is required.");
            errors.ThrowIfHasErrors("Please provide a valid recurring weekly schedule.");
            return [];
        }

        var seenDays = new HashSet<DayOfWeek>();
        var parsedShifts = new List<ParsedStaffShift>();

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

            var shifts = dayEntry.Shifts ?? Array.Empty<UpdateStaffShiftRequest>();
            var dayParsed = new List<ParsedStaffShift>(shifts.Count);
            var hasShiftError = false;

            foreach (var shift in shifts)
            {
                if (shift is null
                    || !TryParseTime(shift.StartTime, out var startTime)
                    || !TryParseTime(shift.EndTime, out var endTime))
                {
                    errors.Add(
                        dayMeta.Key,
                        $"{dayMeta.Label}: Shift start and end times must use HH:mm format.");
                    hasShiftError = true;
                    break;
                }

                if (endTime <= startTime)
                {
                    errors.Add(
                        dayMeta.Key,
                        $"{dayMeta.Label}: Shift end time must be later than start time.");
                    hasShiftError = true;
                    break;
                }

                if (shift.EffectiveFrom.HasValue
                    && shift.EffectiveTo.HasValue
                    && shift.EffectiveFrom.Value > shift.EffectiveTo.Value)
                {
                    errors.Add(
                        dayMeta.Key,
                        $"{dayMeta.Label}: EffectiveFrom date cannot be after EffectiveTo date.");
                    hasShiftError = true;
                    break;
                }

                dayParsed.Add(new ParsedStaffShift(
                    dayMeta.Day,
                    startTime,
                    endTime,
                    shift.EffectiveFrom,
                    shift.EffectiveTo));
            }

            if (hasShiftError || dayParsed.Count == 0)
            {
                continue;
            }

            dayParsed.Sort((left, right) => left.StartTime.CompareTo(right.StartTime));

            if (HasOverlappingShifts(dayParsed))
            {
                errors.Add(
                    dayMeta.Key,
                    $"{dayMeta.Label}: Shifts on the same weekday cannot overlap.");
                continue;
            }

            parsedShifts.AddRange(dayParsed);
        }

        errors.ThrowIfHasErrors("Please fix the highlighted staff schedule errors.");
        return parsedShifts;
    }

    private static bool HasOverlappingShifts(IReadOnlyList<ParsedStaffShift> sortedShifts)
    {
        for (var i = 0; i < sortedShifts.Count; i++)
        {
            for (var j = i + 1; j < sortedShifts.Count; j++)
            {
                var a = sortedShifts[i];
                var b = sortedShifts[j];

                var timesOverlap = a.StartTime < b.EndTime && b.StartTime < a.EndTime;
                if (!timesOverlap)
                {
                    continue;
                }

                var datesOverlap =
                    (a.EffectiveFrom ?? DateOnly.MinValue) <= (b.EffectiveTo ?? DateOnly.MaxValue)
                    && (b.EffectiveFrom ?? DateOnly.MinValue) <= (a.EffectiveTo ?? DateOnly.MaxValue);

                if (datesOverlap)
                {
                    return true;
                }
            }
        }

        return false;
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

    private static StaffScheduleResponse BuildResponse(
        Guid staffMemberId,
        string businessTimeZone,
        IReadOnlyList<StoredStaffShift> shifts)
    {
        var byDay = shifts
            .GroupBy(s => s.DayOfWeek)
            .ToDictionary(g => g.Key, g => g.ToList());

        var days = OperatingHoursValidator.CanonicalWeekdays
            .Select(dayMeta =>
            {
                var dayShifts = byDay.TryGetValue(dayMeta.Day, out var list)
                    ? list
                        .OrderBy(s => s.StartTime)
                        .ThenBy(s => s.EffectiveFrom)
                        .ThenBy(s => s.Id)
                        .Select(s => new StaffShiftDto(
                            s.Id,
                            s.StartTime.ToString("HH:mm", CultureInfo.InvariantCulture),
                            s.EndTime.ToString("HH:mm", CultureInfo.InvariantCulture),
                            s.EffectiveFrom,
                            s.EffectiveTo))
                        .ToList()
                    : [];

                return new StaffDayScheduleDto(dayMeta.Key, dayShifts);
            })
            .ToList();

        return new StaffScheduleResponse(staffMemberId, businessTimeZone, days);
    }
}
