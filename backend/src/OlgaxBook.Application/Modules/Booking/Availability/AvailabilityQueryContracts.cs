namespace OlgaxBook.Application.Modules.Booking.Availability;

/// <summary>
/// Single ordered service item inside an availability query (<c>D5</c> / <c>M2-F02</c>).
/// </summary>
public sealed record QueryAvailabilityServiceItem(
    Guid ServiceId,
    Guid? StaffMemberId = null);

/// <summary>
/// Request payload for <c>POST /api/v1/public/businesses/{businessId}/availability/query</c>
/// and <c>POST /api/v1/businesses/{businessId}/availability/query</c>.
/// </summary>
public sealed record QueryAvailabilityRequest(
    DateOnly Date,
    IReadOnlyList<QueryAvailabilityServiceItem> Services,
    Guid? ExcludeAppointmentId = null);

/// <summary>
/// Concrete staff allocation and UTC window for one service step in an available slot.
/// </summary>
public sealed record AvailabilityServiceSegmentDto(
    Guid ServiceId,
    int SequenceOrder,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    Guid AvailableStaffMemberId);

/// <summary>
/// Candidate bookable time slot covering all requested services sequentially.
/// </summary>
public sealed record AvailabilitySlotDto(
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    IReadOnlyList<AvailabilityServiceSegmentDto> ServiceSegments);

/// <summary>
/// Response DTO returned by both public and internal availability query endpoints (<c>D5</c>).
/// </summary>
public sealed record AvailabilityResponse(
    DateOnly Date,
    string BusinessTimeZoneId,
    int TotalDurationMinutes,
    IReadOnlyList<AvailabilitySlotDto> Slots);
