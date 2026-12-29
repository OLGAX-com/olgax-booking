using OlgaxBook.Application.Modules.Booking.Queries;
using OlgaxBook.Domain.Modules.Booking.Enums;

namespace OlgaxBook.Application.Modules.Booking.Commands;

/// <summary>
/// Pure domain state-transition matrix for appointment lifecycle management (<c>M2-F07</c> / <c>M2-F09</c> / <c>D4</c>).
/// </summary>
public static class AppointmentStatusTransitions
{
    public static bool CanTransition(AppointmentStatus from, AppointmentStatus to) => to switch
    {
        AppointmentStatus.Confirmed => from == AppointmentStatus.Pending,
        AppointmentStatus.Completed => from is AppointmentStatus.Pending or AppointmentStatus.Confirmed,
        AppointmentStatus.NoShow => from is AppointmentStatus.Pending or AppointmentStatus.Confirmed,
        AppointmentStatus.Cancelled => from is AppointmentStatus.Pending or AppointmentStatus.Confirmed,
        _ => false
    };

    public static bool CanReassignStaff(AppointmentStatus status)
        => status is AppointmentStatus.Pending or AppointmentStatus.Confirmed;
}

/// <summary>
/// Target staff reassignment for a single sequential appointment service segment (<c>M2-F07</c>).
/// </summary>
public sealed record AppointmentSegmentStaffAssignment(
    int SequenceOrder,
    Guid StaffMemberId);

/// <summary>
/// Request payload for <c>PATCH /api/v1/businesses/{businessId}/appointments/{appointmentId}/staff</c>.
/// </summary>
public sealed record UpdateAppointmentStaffRequest(
    IReadOnlyList<AppointmentSegmentStaffAssignment> Assignments);

/// <summary>
/// Optional request payload for <c>POST /api/v1/businesses/{businessId}/appointments/{appointmentId}/cancel</c> (<c>M2-F09</c>).
/// </summary>
public sealed record CancelAppointmentRequest(
    string? CancellationReason = null);

/// <summary>
/// Locked segment projection loaded during transactional lifecycle mutations.
/// </summary>
public sealed record LockedAppointmentSegment(
    Guid Id,
    Guid ServiceId,
    int SequenceOrder,
    Guid StaffMemberId,
    DateTimeOffset StartAt,
    DateTimeOffset EndAt);

/// <summary>
/// Locked appointment projection loaded during transactional lifecycle mutations.
/// </summary>
public sealed record LockedAppointmentState(
    Guid AppointmentId,
    Guid BusinessId,
    string BusinessTimeZoneId,
    AppointmentStatus Status,
    IReadOnlyList<LockedAppointmentSegment> Segments);

/// <summary>
/// Active and service-eligible staff sets validated under <c>FOR UPDATE</c> row locks.
/// </summary>
public sealed record StaffEligibilityCheckResult(
    IReadOnlySet<Guid> ActiveStaffIds,
    IReadOnlyDictionary<Guid, IReadOnlySet<Guid>> EligibleStaffByService);

/// <summary>
/// Application service orchestrating appointment lifecycle transitions and staff reassignment (<c>M2-F07</c>).
/// </summary>
public interface IAppointmentLifecycleService
{
    Task<AppointmentDetailResponse> ConfirmAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default);

    Task<AppointmentDetailResponse> CompleteAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default);

    Task<AppointmentDetailResponse> MarkNoShowAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default);

    Task<AppointmentDetailResponse> ReassignStaffAsync(
        Guid businessId,
        Guid appointmentId,
        UpdateAppointmentStaffRequest request,
        CancellationToken cancellationToken = default);

    Task<AppointmentDetailResponse> CancelAsync(
        Guid businessId,
        Guid appointmentId,
        CancelAppointmentRequest? request = null,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Persistence port for transactional, row-locked appointment lifecycle updates (<c>M2-F07</c>).
/// </summary>
public interface IAppointmentLifecycleStore
{
    Task<TResult> ExecuteInTransactionAsync<TResult>(
        Func<CancellationToken, Task<TResult>> action,
        CancellationToken cancellationToken = default);

    Task<LockedAppointmentState?> LockAppointmentForUpdateAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default);

    Task<Guid?> GetLinkedStaffMemberIdAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task UpdateStatusAsync(
        Guid businessId,
        Guid appointmentId,
        AppointmentStatus newStatus,
        DateTimeOffset updatedAtUtc,
        CancellationToken cancellationToken = default);

    Task<StaffEligibilityCheckResult> LockAndValidateStaffEligibilityAsync(
        Guid businessId,
        IReadOnlyCollection<Guid> staffMemberIds,
        IReadOnlyCollection<Guid> serviceIds,
        CancellationToken cancellationToken = default);

    Task UpdateSegmentStaffAssignmentsAsync(
        Guid businessId,
        Guid appointmentId,
        IReadOnlyDictionary<int, Guid> staffBySequenceOrder,
        DateTimeOffset updatedAtUtc,
        CancellationToken cancellationToken = default);

    Task CancelAppointmentAsync(
        Guid businessId,
        Guid appointmentId,
        string? cancellationReason,
        DateTimeOffset cancelledAtUtc,
        CancellationToken cancellationToken = default);
}
