using OlgaxBook.Application.Common.Exceptions;

namespace OlgaxBook.Application.Modules.Booking.Availability;

/// <summary>
/// Implements <see cref="ISequentialAvailabilityMatcher"/> (<c>M2-F02</c> / Task 31):
/// anchors candidate start times to the business-local slot grid (<c>SlotIntervalMinutes</c>),
/// enforces lead-time and advance-booking cutoffs in <c>Business.TimeZone</c>, and chains
/// requested services contiguously with deterministic concrete <c>StaffMemberId</c> assignment (<c>D5</c>, <c>Q4</c>).
/// </summary>
public sealed class SequentialAvailabilityMatcher : ISequentialAvailabilityMatcher
{
    public IReadOnlyList<AvailableBookingSlot> FindAvailableSlots(SequentialAvailabilityRequest request)
    {
        var context = ValidateAndBuildContext(request);
        if (!IsDateWithinBookingHorizon(request.Date, context.TodayLocal, request.MaxAdvanceDays))
        {
            return [];
        }

        var firstService = request.Services[0];
        var firstServiceCandidates = GetCandidateStaffForSegment(firstService);
        if (firstServiceCandidates.Count == 0)
        {
            return [];
        }

        var candidateStarts = CollectCandidateStartTimes(
            firstService,
            firstServiceCandidates,
            request.StaffFreeIntervals,
            request.SlotIntervalMinutes,
            context.DayBoundsUtc,
            context.EarliestAllowedStartUtc);

        if (candidateStarts.Count == 0)
        {
            return [];
        }

        var results = new List<AvailableBookingSlot>(candidateStarts.Count);
        foreach (var candidateStart in candidateStarts)
        {
            var matched = TryMatchSegmentsAt(candidateStart, request.Services, request.StaffFreeIntervals);
            if (matched is not null)
            {
                results.Add(matched);
            }
        }

        return results;
    }

    public AvailableBookingSlot? TryMatchSlotAt(
        SequentialAvailabilityRequest request,
        DateTimeOffset requestedStartAtUtc)
    {
        var context = ValidateAndBuildContext(request);
        if (!IsDateWithinBookingHorizon(request.Date, context.TodayLocal, request.MaxAdvanceDays))
        {
            return null;
        }

        var normalizedStartUtc = requestedStartAtUtc.ToUniversalTime();
        if (normalizedStartUtc < context.EarliestAllowedStartUtc ||
            normalizedStartUtc < context.DayBoundsUtc.StartAtUtc ||
            normalizedStartUtc >= context.DayBoundsUtc.EndAtUtc)
        {
            return null;
        }

        return TryMatchSegmentsAt(normalizedStartUtc, request.Services, request.StaffFreeIntervals);
    }

    private static MatcherContext ValidateAndBuildContext(SequentialAvailabilityRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Services);
        ArgumentNullException.ThrowIfNull(request.StaffFreeIntervals);

        var timeZone = BusinessTimeZoneConverter.ResolveTimeZone(request.BusinessTimeZoneId);

        if (request.Services.Count == 0)
        {
            throw AppValidationException.ForField(
                "services",
                "At least one service must be specified to query availability.");
        }

        for (var i = 0; i < request.Services.Count; i++)
        {
            var segment = request.Services[i];
            if (segment is null || segment.EligibleStaffMemberIds is null)
            {
                throw AppValidationException.ForField(
                    "services",
                    "Requested service segment details are required.");
            }

            if (segment.ServiceId == Guid.Empty)
            {
                throw AppValidationException.ForField(
                    "services",
                    "Every requested service must specify a valid service identifier.");
            }

            if (segment.DurationMinutes <= 0)
            {
                throw AppValidationException.ForField(
                    "services",
                    "Service duration must be greater than zero minutes.");
            }
        }

        if (request.SlotIntervalMinutes <= 0)
        {
            throw AppValidationException.ForField(
                "slotIntervalMinutes",
                "Slot interval minutes must be greater than zero.");
        }

        if (request.MinLeadTimeMinutes < 0)
        {
            throw AppValidationException.ForField(
                "minLeadTimeMinutes",
                "Minimum lead time minutes cannot be negative.");
        }

        if (request.MaxAdvanceDays < 0)
        {
            throw AppValidationException.ForField(
                "maxAdvanceDays",
                "Maximum advance days cannot be negative.");
        }

        var utcNow = request.ReferenceUtcNow.ToUniversalTime();
        var localNow = TimeZoneInfo.ConvertTime(utcNow, timeZone);
        var todayLocal = DateOnly.FromDateTime(localNow.DateTime);
        var earliestAllowedStartUtc = utcNow.AddMinutes(request.MinLeadTimeMinutes);
        var dayBoundsUtc = BusinessTimeZoneConverter.GetLocalDayBoundsUtc(request.Date, timeZone);

        return new MatcherContext(todayLocal, earliestAllowedStartUtc, dayBoundsUtc);
    }

    private static bool IsDateWithinBookingHorizon(
        DateOnly requestedDate,
        DateOnly todayLocal,
        int maxAdvanceDays)
        => requestedDate >= todayLocal && requestedDate <= todayLocal.AddDays(maxAdvanceDays);

    private static IReadOnlyList<Guid> GetCandidateStaffForSegment(RequestedServiceSegment segment)
    {
        if (segment.PreferredStaffMemberId.HasValue)
        {
            var preferred = segment.PreferredStaffMemberId.Value;
            return segment.EligibleStaffMemberIds.Contains(preferred)
                ? [preferred]
                : [];
        }

        return segment.EligibleStaffMemberIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .OrderBy(id => id)
            .ToList();
    }

    private static SortedSet<DateTimeOffset> CollectCandidateStartTimes(
        RequestedServiceSegment firstService,
        IReadOnlyList<Guid> candidateStaffIds,
        IReadOnlyDictionary<Guid, IReadOnlyList<UtcTimeInterval>> staffFreeIntervals,
        int slotIntervalMinutes,
        UtcTimeInterval dayBoundsUtc,
        DateTimeOffset earliestAllowedStartUtc)
    {
        var candidateStarts = new SortedSet<DateTimeOffset>();
        var stepTicks = TimeSpan.FromMinutes(slotIntervalMinutes).Ticks;
        var gridOriginTicks = dayBoundsUtc.StartAtUtc.Ticks;

        foreach (var staffId in candidateStaffIds)
        {
            if (!staffFreeIntervals.TryGetValue(staffId, out var intervals) || intervals.Count == 0)
            {
                continue;
            }

            foreach (var interval in intervals)
            {
                var lowerBound = interval.StartAtUtc;
                if (earliestAllowedStartUtc > lowerBound)
                {
                    lowerBound = earliestAllowedStartUtc;
                }
                if (dayBoundsUtc.StartAtUtc > lowerBound)
                {
                    lowerBound = dayBoundsUtc.StartAtUtc;
                }

                var snappedStart = SnapUpToGrid(lowerBound, gridOriginTicks, stepTicks);
                for (var candidate = snappedStart;
                     candidate < dayBoundsUtc.EndAtUtc &&
                     candidate.AddMinutes(firstService.DurationMinutes) <= interval.EndAtUtc;
                     candidate = candidate.AddMinutes(slotIntervalMinutes))
                {
                    candidateStarts.Add(candidate);
                }
            }
        }

        return candidateStarts;
    }

    private static DateTimeOffset SnapUpToGrid(
        DateTimeOffset timestampUtc,
        long gridOriginTicks,
        long stepTicks)
    {
        var offsetTicks = timestampUtc.Ticks - gridOriginTicks;
        var remainder = offsetTicks % stepTicks;
        if (remainder == 0)
        {
            return timestampUtc;
        }

        if (remainder < 0)
        {
            remainder += stepTicks;
        }

        return new DateTimeOffset(timestampUtc.Ticks + (stepTicks - remainder), TimeSpan.Zero);
    }

    private static AvailableBookingSlot? TryMatchSegmentsAt(
        DateTimeOffset startAtUtc,
        IReadOnlyList<RequestedServiceSegment> services,
        IReadOnlyDictionary<Guid, IReadOnlyList<UtcTimeInterval>> staffFreeIntervals)
    {
        var matchedSegments = new List<MatchedServiceSegment>(services.Count);
        var cursor = startAtUtc;
        Guid? previousStaffId = null;

        for (var index = 0; index < services.Count; index++)
        {
            var service = services[index];
            var segmentStart = cursor;
            var segmentEnd = cursor.AddMinutes(service.DurationMinutes);

            var chosenStaffId = ResolveStaffForWindow(
                service,
                segmentStart,
                segmentEnd,
                previousStaffId,
                staffFreeIntervals);

            if (!chosenStaffId.HasValue)
            {
                return null;
            }

            matchedSegments.Add(new MatchedServiceSegment(
                ServiceId: service.ServiceId,
                SequenceOrder: index + 1,
                StartsAtUtc: segmentStart,
                EndsAtUtc: segmentEnd,
                StaffMemberId: chosenStaffId.Value));

            cursor = segmentEnd;
            previousStaffId = chosenStaffId.Value;
        }

        return new AvailableBookingSlot(startAtUtc, cursor, matchedSegments);
    }

    private static Guid? ResolveStaffForWindow(
        RequestedServiceSegment service,
        DateTimeOffset segmentStartUtc,
        DateTimeOffset segmentEndUtc,
        Guid? previousStaffId,
        IReadOnlyDictionary<Guid, IReadOnlyList<UtcTimeInterval>> staffFreeIntervals)
    {
        if (service.PreferredStaffMemberId.HasValue)
        {
            var preferredId = service.PreferredStaffMemberId.Value;
            if (!service.EligibleStaffMemberIds.Contains(preferredId))
            {
                return null;
            }

            return IsStaffFreeForWindow(preferredId, segmentStartUtc, segmentEndUtc, staffFreeIntervals)
                ? preferredId
                : null;
        }

        // Prefer staff continuity across sequential services when the previous staff member
        // is also eligible and free for this next segment.
        if (previousStaffId.HasValue &&
            service.EligibleStaffMemberIds.Contains(previousStaffId.Value) &&
            IsStaffFreeForWindow(previousStaffId.Value, segmentStartUtc, segmentEndUtc, staffFreeIntervals))
        {
            return previousStaffId.Value;
        }

        // Deterministic fallback: pick the lowest StaffMemberId (Guid ascending) among free eligible staff.
        foreach (var candidateId in service.EligibleStaffMemberIds
                     .Where(id => id != Guid.Empty && id != previousStaffId)
                     .Distinct()
                     .OrderBy(id => id))
        {
            if (IsStaffFreeForWindow(candidateId, segmentStartUtc, segmentEndUtc, staffFreeIntervals))
            {
                return candidateId;
            }
        }

        return null;
    }

    private static bool IsStaffFreeForWindow(
        Guid staffMemberId,
        DateTimeOffset windowStartUtc,
        DateTimeOffset windowEndUtc,
        IReadOnlyDictionary<Guid, IReadOnlyList<UtcTimeInterval>> staffFreeIntervals)
    {
        if (!staffFreeIntervals.TryGetValue(staffMemberId, out var freeIntervals))
        {
            return false;
        }

        foreach (var interval in freeIntervals)
        {
            if (interval.StartAtUtc <= windowStartUtc && interval.EndAtUtc >= windowEndUtc)
            {
                return true;
            }
        }

        return false;
    }

    private readonly record struct MatcherContext(
        DateOnly TodayLocal,
        DateTimeOffset EarliestAllowedStartUtc,
        UtcTimeInterval DayBoundsUtc);
}
