namespace OlgaxBook.Application.Modules.Booking.Availability;

/// <summary>
/// A single requested service step within a sequential booking or availability query (<c>D5</c> / <c>M2-F02</c>).
/// </summary>
public sealed record RequestedServiceSegment(
    Guid ServiceId,
    int DurationMinutes,
    Guid? PreferredStaffMemberId,
    IReadOnlyList<Guid> EligibleStaffMemberIds);

/// <summary>
/// Input snapshot for sequential multi-service slot discovery or exact start-time validation.
/// </summary>
public sealed record SequentialAvailabilityRequest(
    DateOnly Date,
    string BusinessTimeZoneId,
    IReadOnlyList<RequestedServiceSegment> Services,
    IReadOnlyDictionary<Guid, IReadOnlyList<UtcTimeInterval>> StaffFreeIntervals,
    int SlotIntervalMinutes,
    int MinLeadTimeMinutes,
    int MaxAdvanceDays,
    DateTimeOffset ReferenceUtcNow);

/// <summary>
/// Concrete staff allocation and UTC window for a single service step (<c>Q4</c>).
/// </summary>
public sealed record MatchedServiceSegment(
    Guid ServiceId,
    int SequenceOrder,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    Guid StaffMemberId);

/// <summary>
/// Candidate bookable time slot covering all requested services sequentially with concrete staff per segment.
/// </summary>
public sealed record AvailableBookingSlot(
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    IReadOnlyList<MatchedServiceSegment> Segments);

/// <summary>
/// Matches single-service and sequential multi-service booking chains against resolved per-staff free intervals
/// (<c>M2-F02</c> / Task 31 &amp; <c>D5</c>).
/// </summary>
public interface ISequentialAvailabilityMatcher
{
    /// <summary>
    /// Discovers all valid sequential booking start times on <c>request.Date</c> stepped by
    /// <c>request.SlotIntervalMinutes</c> and bounded by <c>MinLeadTimeMinutes</c> / <c>MaxAdvanceDays</c>.
    /// </summary>
    IReadOnlyList<AvailableBookingSlot> FindAvailableSlots(SequentialAvailabilityRequest request);

    /// <summary>
    /// Validates and resolves concrete staff assignments for an exact requested start timestamp in UTC
    /// (used both for slot validation and post-lock booking verification in <c>M2-F03</c>).
    /// </summary>
    AvailableBookingSlot? TryMatchSlotAt(
        SequentialAvailabilityRequest request,
        DateTimeOffset requestedStartAtUtc);
}
