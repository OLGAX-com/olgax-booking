namespace OlgaxBook.Application.Modules.Booking.Availability;

/// <summary>
/// Application use case powering public and internal sequential availability queries (<c>M2-F02</c> / Task 32).
/// </summary>
public interface IAvailabilityQueryService
{
    /// <summary>
    /// Computes public availability for an active business, enforcing <c>PublicBookingEnabled</c>
    /// and ignoring <see cref="QueryAvailabilityRequest.ExcludeAppointmentId"/>.
    /// </summary>
    Task<AvailabilityResponse> QueryPublicAsync(
        Guid businessId,
        QueryAvailabilityRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Computes internal availability for authorized workspace members, supporting
    /// <see cref="QueryAvailabilityRequest.ExcludeAppointmentId"/> for reschedule workflows.
    /// </summary>
    Task<AvailabilityResponse> QueryInternalAsync(
        Guid businessId,
        QueryAvailabilityRequest request,
        CancellationToken cancellationToken = default);
}
