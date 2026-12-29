using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.Application.Modules.Integrations.Notifications;

/// <summary>
/// API response DTO for a business-scoped notification log entry (<c>M4-F03</c> / <c>T-M4F03-1</c>).
/// Intentionally omits raw SMTP/provider error stack traces and credentials.
/// </summary>
public sealed record NotificationResponse(
    Guid Id,
    Guid BusinessId,
    Guid? AppointmentId,
    Guid? BusinessCustomerId,
    NotificationChannel Channel,
    NotificationType NotificationType,
    NotificationStatus Status,
    string Recipient,
    DateTimeOffset? ScheduledAtUtc,
    DateTimeOffset? SentAtUtc,
    DateTimeOffset CreatedAtUtc,
    bool CanResend);

/// <summary>
/// Query parameters for paginated, filterable, and sortable notification history listing
/// (<c>GET /api/v1/businesses/{businessId}/notifications</c>).
/// </summary>
public sealed record ListNotificationsQuery : PagedSortQuery
{
    public string? Status { get; init; }

    public string? NotificationType { get; init; }

    public Guid? AppointmentId { get; init; }

    public string? Search { get; init; }
}

/// <summary>
/// Validated notification listing filter passed to <see cref="INotificationStore.ListAsync"/>.
/// When <see cref="RestrictToAssignedStaffMemberId"/> is set (or <see cref="RequireAssignedStaffScope"/> is <c>true</c>),
/// results are restricted strictly to appointments assigned to that staff member (<c>D2</c>).
/// </summary>
public sealed record NotificationListFilter(
    Guid BusinessId,
    NotificationStatus? Status,
    NotificationType? NotificationType,
    Guid? AppointmentId,
    string? RecipientSearch,
    bool RequireAssignedStaffScope,
    Guid? RestrictToAssignedStaffMemberId,
    PagedSortQuery Paging);

/// <summary>
/// Read projection loaded when evaluating and executing a manual notification resend (<c>M4-F03</c>, <c>Q19</c>).
/// </summary>
public sealed record NotificationResendContext(
    Guid Id,
    Guid BusinessId,
    Guid? AppointmentId,
    Guid? BusinessCustomerId,
    NotificationChannel Channel,
    NotificationType NotificationType,
    NotificationStatus Status,
    string Recipient,
    DateTimeOffset? ScheduledAtUtc,
    DateTimeOffset? SentAtUtc,
    DateTimeOffset CreatedAtUtc,
    string BusinessName,
    string BusinessTimeZoneId,
    NotificationAppointmentContext? Appointment,
    NotificationInvitationContext? Invitation,
    string? FallbackCustomerName);

/// <summary>
/// Linked appointment details used to re-render transactional or reminder emails on manual resend.
/// </summary>
public sealed record NotificationAppointmentContext(
    Guid AppointmentId,
    string CustomerFullName,
    DateTimeOffset StartAtUtc,
    DateTimeOffset EndAtUtc,
    IReadOnlyList<string> ServiceNames,
    IReadOnlyList<Guid> AssignedStaffMemberIds);

/// <summary>
/// Linked workspace invitation details used to re-render <c>MemberInvitation</c> emails on manual resend.
/// </summary>
public sealed record NotificationInvitationContext(
    Guid InvitationId,
    BusinessRole Role,
    DateTimeOffset ExpiresAtUtc);
