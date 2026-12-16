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
/// Result of acquiring the canonical §12 / <c>D5</c> booking row locks inside an active transaction:
/// <c>businesses</c> (<c>FOR SHARE</c>) -&gt; <c>services</c> (<c>FOR SHARE</c>, <c>id ASC</c>) -&gt;
/// candidate <c>staff_members</c> (<c>FOR UPDATE</c>, <c>id ASC</c>).
/// </summary>
public sealed record BookingLockResult(
    bool BusinessActive,
    IReadOnlySet<Guid> ActiveServiceIds,
    IReadOnlyList<Guid> LockedStaffMemberIds);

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
    /// Executes booking lock acquisition, verification, and persistence inside a single database transaction.
    /// </summary>
    Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> action,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Acquires canonical §12 / <c>D5</c> row locks inside the active database transaction:
    /// 1) <c>businesses</c> (<c>FOR SHARE</c>),
    /// 2) requested <c>services</c> (<c>FOR SHARE</c>, <c>id ASC</c>),
    /// 3) all candidate <c>staff_members</c> (<c>FOR UPDATE</c>, <c>id ASC</c>).
    /// Must be called inside <see cref="ExecuteInTransactionAsync{TResult}"/>.
    /// </summary>
    Task<BookingLockResult> AcquireBookingLocksAsync(
        Guid businessId,
        IReadOnlyCollection<Guid> serviceIds,
        IReadOnlyCollection<Guid> explicitStaffIds,
        CancellationToken cancellationToken = default);

    Task<Guid> PersistAppointmentAsync(
        AppointmentToPersist appointment,
        CancellationToken cancellationToken = default);
}
