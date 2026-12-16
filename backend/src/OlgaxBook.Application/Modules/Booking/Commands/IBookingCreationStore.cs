using OlgaxBook.Domain.Modules.Booking.Enums;

namespace OlgaxBook.Application.Modules.Booking.Commands;

/// <summary>
/// Minimal active business snapshot needed for booking currency and timezone calculations.
/// </summary>
public sealed record BookingBusinessSnapshot(
    Guid BusinessId,
    string TimeZoneId,
    string Currency);

/// <summary>
/// Authoritative catalog service snapshot copied onto <c>appointment_services</c> at booking time (<c>Q6</c>).
/// </summary>
public sealed record BookingServiceSnapshot(
    Guid ServiceId,
    string Name,
    int DurationMinutes,
    decimal Price);

/// <summary>
/// Persisted segment line item passed to <see cref="IBookingCreationStore.PersistAppointmentAsync"/>.
/// </summary>
public sealed record AppointmentSegmentToPersist(
    Guid ServiceId,
    Guid StaffMemberId,
    int SequenceOrder,
    string ServiceNameSnapshot,
    int DurationMinutesSnapshot,
    decimal UnitPriceSnapshot,
    DateTimeOffset StartAtUtc,
    DateTimeOffset EndAtUtc);

/// <summary>
/// Persisted appointment aggregate payload passed to <see cref="IBookingCreationStore.PersistAppointmentAsync"/>.
/// </summary>
public sealed record AppointmentToPersist(
    Guid BusinessId,
    Guid BusinessCustomerId,
    DateTimeOffset StartAtUtc,
    DateTimeOffset EndAtUtc,
    AppointmentStatus Status,
    BookingSource BookingSource,
    string Currency,
    decimal TotalAmount,
    string? CustomerNotes,
    IReadOnlyList<AppointmentSegmentToPersist> Segments);

/// <summary>
/// Persistence and transaction boundary for Module 2 booking commands (<c>M2-F03</c> / Tasks 34 &amp; 35).
/// </summary>
public interface IBookingCreationStore
{
    Task<BookingBusinessSnapshot?> GetActiveBusinessAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, BookingServiceSnapshot>> GetActiveServicesAsync(
        Guid businessId,
        IReadOnlyCollection<Guid> serviceIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string>> GetActiveStaffNamesAsync(
        Guid businessId,
        IReadOnlyCollection<Guid> staffMemberIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Executes booking verification and persistence inside a single database transaction.
    /// Extended in <c>OLGAXBOOK-35</c> to acquire deterministic sorted <c>SELECT ... FOR UPDATE</c> staff locks.
    /// </summary>
    Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> action,
        CancellationToken cancellationToken = default);

    Task<Guid> PersistAppointmentAsync(
        AppointmentToPersist appointment,
        CancellationToken cancellationToken = default);
}
