namespace OlgaxBook.Application.Modules.Booking.Availability;

/// <summary>
/// Minimal active business metadata required for availability queries.
/// </summary>
public sealed record AvailabilityBusinessInfo(
    Guid BusinessId,
    string TimeZoneId);

/// <summary>
/// Minimal active service catalog metadata required for sequential duration calculation.
/// </summary>
public sealed record AvailabilityServiceInfo(
    Guid ServiceId,
    int DurationMinutes);

/// <summary>
/// Preloaded business-scoped staff eligibility, recurring shifts, exceptions, and existing bookings.
/// </summary>
public sealed record AvailabilityStaffContext(
    IReadOnlyDictionary<Guid, IReadOnlyList<Guid>> EligibleStaffByService,
    IReadOnlySet<Guid> ActiveStaffIds,
    IReadOnlyDictionary<Guid, IReadOnlyList<StaffScheduleWindow>> SchedulesByStaff,
    IReadOnlyDictionary<Guid, IReadOnlyList<StaffExceptionWindow>> ExceptionsByStaff,
    IReadOnlyDictionary<Guid, IReadOnlyList<BookedSegmentWindow>> BookedSegmentsByStaff);

/// <summary>
/// Persistence abstraction for loading tenant-scoped scheduling inputs for availability queries (<c>M2-F02</c>).
/// </summary>
public interface IAvailabilityQueryStore
{
    Task<AvailabilityBusinessInfo?> GetActiveBusinessAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, AvailabilityServiceInfo>> GetActiveServicesAsync(
        Guid businessId,
        IReadOnlyCollection<Guid> serviceIds,
        CancellationToken cancellationToken = default);

    Task<AvailabilityStaffContext> LoadStaffAvailabilityContextAsync(
        Guid businessId,
        IReadOnlyCollection<Guid> serviceIds,
        IReadOnlyCollection<Guid> explicitStaffIds,
        DayOfWeek dayOfWeek,
        UtcTimeInterval dayBoundsUtc,
        CancellationToken cancellationToken = default);
}
