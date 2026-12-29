using System.Net;

using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Email;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Common.Sorting;
using OlgaxBook.Application.Common.Validation;
using OlgaxBook.Domain.Modules.Integrations.Entities;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.Application.Modules.Integrations.Notifications;

/// <summary>
/// Implements business-scoped notification history listing and manual resend for <c>Failed</c>
/// notifications (<c>M4-F03</c> / <c>T-M4F03-1</c>), enforcing <c>D2</c> role &amp; assigned-staff scoping,
/// <c>D8</c> tenant isolation, and <c>Q19</c> (<c>failed → pending → sent | failed</c>, <c>409</c> otherwise)
/// while never exposing raw SMTP/provider error stack traces.
/// </summary>
public sealed class NotificationService : INotificationService
{
    public const int MaxSearchLength = 256;
    public const string BusinessNotFoundCode = "BUSINESS_NOT_FOUND";
    public const string NotificationNotFoundCode = "NOTIFICATION_NOT_FOUND";
    public const string NotificationNotResendableCode = "NOTIFICATION_NOT_RESENDABLE";

    private const string DefaultFrontendBaseUrl = "http://localhost:5173";
    private const string BusinessNotFoundMessage = "Business was not found.";
    private const string NotificationNotFoundMessage = "Notification was not found.";
    private const string StaffScopeForbiddenMessage =
        "Staff members may only access notifications for their assigned appointments.";

    /// <summary>
    /// Whitelisted sortable columns for <c>GET /api/v1/businesses/{businessId}/notifications</c>
    /// with deterministic <c>Id</c> tie-breaker (<c>SF-05</c>).
    /// </summary>
    public static readonly SortWhitelist<Notification> NotificationSortWhitelist =
        SortWhitelist.For<Notification>()
            .Add("createdAtUtc", notification => notification.CreatedAt)
            .Add("createdAt", notification => notification.CreatedAt)
            .Add("scheduledAtUtc", notification => notification.ScheduledAt)
            .Add("scheduledAt", notification => notification.ScheduledAt)
            .Add("sentAtUtc", notification => notification.SentAt)
            .Add("sentAt", notification => notification.SentAt)
            .WithDefault("createdAtUtc", SortDirection.Desc)
            .WithTieBreaker(notification => notification.Id, SortDirection.Asc)
            .Build();

    private readonly INotificationStore _store;
    private readonly IBusinessAuthorizationService _authorizationService;
    private readonly ICurrentUser _currentUser;
    private readonly IEmailSender _emailSender;
    private readonly string _frontendBaseUrl;

    public NotificationService(
        INotificationStore store,
        IBusinessAuthorizationService authorizationService,
        ICurrentUser currentUser,
        IEmailSender emailSender,
        string? frontendBaseUrl = null)
    {
        _store = store;
        _authorizationService = authorizationService;
        _currentUser = currentUser;
        _emailSender = emailSender;
        _frontendBaseUrl = string.IsNullOrWhiteSpace(frontendBaseUrl)
            ? DefaultFrontendBaseUrl
            : frontendBaseUrl.Trim().TrimEnd('/');
    }

    public async Task<PagedResponse<NotificationResponse>> ListAsync(
        Guid businessId,
        ListNotificationsQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var membership = await _authorizationService.AuthorizeAsync(
            businessId,
            BusinessPermissions.BusinessAccess,
            cancellationToken);

        var (parsedStatus, parsedType, normalizedSearch) = ValidateListQuery(query);

        if (!await _store.BusinessExistsAsync(businessId, cancellationToken))
        {
            throw new NotFoundException(BusinessNotFoundMessage, BusinessNotFoundCode);
        }

        var requireAssignedStaffScope = membership.Role == BusinessRole.Staff;
        Guid? linkedStaffMemberId = null;

        if (requireAssignedStaffScope)
        {
            var actorUserId = _currentUser.UserId ?? membership.UserId;
            linkedStaffMemberId = await _store.GetLinkedStaffMemberIdAsync(
                businessId,
                actorUserId,
                cancellationToken);

            if (!linkedStaffMemberId.HasValue)
            {
                return PagedResponse<NotificationResponse>.Create([], query, 0);
            }
        }

        var filter = new NotificationListFilter(
            BusinessId: businessId,
            Status: parsedStatus,
            NotificationType: parsedType,
            AppointmentId: query.AppointmentId,
            RecipientSearch: normalizedSearch,
            RequireAssignedStaffScope: requireAssignedStaffScope,
            RestrictToAssignedStaffMemberId: linkedStaffMemberId,
            Paging: query);

        return await _store.ListAsync(filter, cancellationToken);
    }

    public async Task<NotificationResponse> ResendAsync(
        Guid businessId,
        Guid notificationId,
        CancellationToken cancellationToken = default)
    {
        var membership = await _authorizationService.AuthorizeAsync(
            businessId,
            BusinessPermissions.BusinessAccess,
            cancellationToken);

        if (notificationId == Guid.Empty)
        {
            throw new NotFoundException(NotificationNotFoundMessage, NotificationNotFoundCode);
        }

        var context = await _store.GetResendContextAsync(
            businessId,
            notificationId,
            cancellationToken);

        if (context is null)
        {
            throw new NotFoundException(NotificationNotFoundMessage, NotificationNotFoundCode);
        }

        if (membership.Role == BusinessRole.Staff)
        {
            var actorUserId = _currentUser.UserId ?? membership.UserId;
            var linkedStaffId = await _store.GetLinkedStaffMemberIdAsync(
                businessId,
                actorUserId,
                cancellationToken);

            var isAssignedToCaller =
                linkedStaffId.HasValue &&
                context.Appointment is not null &&
                context.Appointment.AssignedStaffMemberIds.Contains(linkedStaffId.Value);

            if (!isAssignedToCaller)
            {
                throw new ForbiddenException(StaffScopeForbiddenMessage);
            }
        }

        // Q19 / M4-F03 AC #3: Only Failed notifications are eligible for manual resend (409 otherwise).
        if (context.Status != NotificationStatus.Failed)
        {
            throw new ConflictException(
                $"Only failed notifications can be resent. Current status is '{FormatCamelCase(context.Status)}'.",
                NotificationNotResendableCode);
        }

        // Q19: Retain the existing notifications row and reset failed -> pending atomically.
        var claimed = await _store.TryBeginResendAsync(
            businessId,
            notificationId,
            cancellationToken);

        if (!claimed)
        {
            throw new ConflictException(
                "Notification is no longer in a failed state or is already being resent.",
                NotificationNotResendableCode);
        }

        var email = BuildEmailForResend(context);

        try
        {
            await _emailSender.SendAsync(email, cancellationToken);

            return await _store.CompleteResendAsync(
                businessId,
                notificationId,
                NotificationStatus.Sent,
                DateTimeOffset.UtcNow,
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            // Never expose raw provider stack traces or SMTP secrets; restore Failed status safely.
            return await _store.CompleteResendAsync(
                businessId,
                notificationId,
                NotificationStatus.Failed,
                sentAtUtc: null,
                cancellationToken: cancellationToken);
        }
    }

    private EmailMessage BuildEmailForResend(NotificationResendContext context)
    {
        var recipient = context.Recipient.Trim();

        if (context.NotificationType == NotificationType.MemberInvitation)
        {
            var invitationUrl = context.Invitation is not null
                ? $"{_frontendBaseUrl}/invitations/accept?invitationId={context.Invitation.InvitationId}"
                : $"{_frontendBaseUrl}/invitations/accept";
            var roleName = context.Invitation?.Role.ToString() ?? "Staff";
            var expiresAt = context.Invitation?.ExpiresAtUtc ?? DateTimeOffset.UtcNow.AddDays(7);

            return AppointmentEmailTemplates.MemberInvitation(
                to: recipient,
                businessName: context.BusinessName,
                role: roleName,
                invitationUrl: invitationUrl,
                expiresAt: expiresAt);
        }

        if (context.Appointment is not null)
        {
            var serviceName = context.Appointment.ServiceNames.Count > 0
                ? string.Join(", ", context.Appointment.ServiceNames)
                : "Appointment";

            return context.NotificationType switch
            {
                NotificationType.AppointmentConfirmation => AppointmentEmailTemplates.Confirmation(
                    recipient,
                    context.Appointment.CustomerFullName,
                    context.BusinessName,
                    serviceName,
                    context.Appointment.StartAtUtc,
                    context.Appointment.EndAtUtc,
                    context.BusinessTimeZoneId),

                NotificationType.AppointmentRescheduled => AppointmentEmailTemplates.Rescheduled(
                    recipient,
                    context.Appointment.CustomerFullName,
                    context.BusinessName,
                    serviceName,
                    context.Appointment.StartAtUtc,
                    context.Appointment.EndAtUtc,
                    context.BusinessTimeZoneId),

                NotificationType.AppointmentCancelled => AppointmentEmailTemplates.Cancellation(
                    recipient,
                    context.Appointment.CustomerFullName,
                    context.BusinessName,
                    serviceName,
                    context.Appointment.StartAtUtc,
                    context.Appointment.EndAtUtc,
                    context.BusinessTimeZoneId),

                NotificationType.AppointmentReminder => BuildReminderEmail(
                    recipient,
                    context.Appointment.CustomerFullName,
                    context.BusinessName,
                    serviceName,
                    context.Appointment.StartAtUtc,
                    context.Appointment.EndAtUtc,
                    context.BusinessTimeZoneId),

                _ => BuildFallbackNotificationEmail(
                    recipient,
                    context.Appointment.CustomerFullName,
                    context.BusinessName,
                    context.NotificationType)
            };
        }

        return BuildFallbackNotificationEmail(
            recipient,
            context.FallbackCustomerName ?? "Customer",
            context.BusinessName,
            context.NotificationType);
    }

    private static EmailMessage BuildReminderEmail(
        string to,
        string customerName,
        string businessName,
        string serviceName,
        DateTimeOffset startAt,
        DateTimeOffset endAt,
        string timeZoneId)
    {
        TimeZoneInfo timeZone;
        try
        {
            timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch
        {
            timeZone = TimeZoneInfo.Utc;
        }

        var localStart = TimeZoneInfo.ConvertTime(startAt, timeZone);
        var localEnd = TimeZoneInfo.ConvertTime(endAt, timeZone);

        var html = $"""
            <!DOCTYPE html>
            <html>
            <body style="font-family: Arial, sans-serif; color: #333;">
                <h2>Upcoming appointment reminder</h2>
                <p>Hello {WebUtility.HtmlEncode(customerName)},</p>
                <p>This is a friendly reminder about your scheduled appointment.</p>
                <h3>Appointment details</h3>
                <p><strong>Business:</strong> {WebUtility.HtmlEncode(businessName)}</p>
                <p><strong>Service:</strong> {WebUtility.HtmlEncode(serviceName)}</p>
                <p><strong>Date:</strong> {localStart:dddd, dd MMMM yyyy}</p>
                <p><strong>Start:</strong> {localStart:hh:mm tt}</p>
                <p><strong>End:</strong> {localEnd:hh:mm tt}</p>
                <p><strong>Time zone:</strong> {WebUtility.HtmlEncode(timeZoneId)}</p>
                <p>Thank you for choosing {WebUtility.HtmlEncode(businessName)}.</p>
                <hr />
                <small>Olgax Book</small>
            </body>
            </html>
            """;

        return new EmailMessage(
            To: to,
            Subject: "Appointment reminder",
            HtmlBody: html);
    }

    private static EmailMessage BuildFallbackNotificationEmail(
        string to,
        string customerName,
        string businessName,
        NotificationType notificationType)
    {
        var (subject, heading, body) = notificationType switch
        {
            NotificationType.AppointmentConfirmation => (
                "Appointment confirmed",
                "Your appointment has been confirmed.",
                "We look forward to seeing you."),
            NotificationType.AppointmentRescheduled => (
                "Appointment rescheduled",
                "Your appointment has been rescheduled.",
                "Please check your updated booking details."),
            NotificationType.AppointmentCancelled => (
                "Appointment cancelled",
                "Your appointment has been cancelled.",
                "Please contact the business if you have questions."),
            NotificationType.AppointmentReminder => (
                "Appointment reminder",
                "Upcoming appointment reminder.",
                "This is a friendly reminder about your scheduled appointment."),
            _ => (
                $"Notification from {businessName}",
                "Workspace notification",
                "Please contact the business if you need assistance.")
        };

        var html = $"""
            <!DOCTYPE html>
            <html>
            <body style="font-family: Arial, sans-serif; color: #333;">
                <h2>{WebUtility.HtmlEncode(heading)}</h2>
                <p>Hello {WebUtility.HtmlEncode(customerName)},</p>
                <p>{WebUtility.HtmlEncode(body)}</p>
                <p><strong>Business:</strong> {WebUtility.HtmlEncode(businessName)}</p>
                <hr />
                <small>Olgax Book</small>
            </body>
            </html>
            """;

        return new EmailMessage(To: to, Subject: subject, HtmlBody: html);
    }

    private static (
        NotificationStatus? Status,
        NotificationType? NotificationType,
        string? Search) ValidateListQuery(ListNotificationsQuery query)
    {
        var errors = new ValidationErrorBuilder();
        errors.ValidatePagination(query);
        NotificationSortWhitelist.Validate(query.SortBy, query.SortDirection, errors);

        if (query.AppointmentId.HasValue && query.AppointmentId.Value == Guid.Empty)
        {
            errors.Add("appointmentId", "appointmentId cannot be an empty GUID.");
        }

        NotificationStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            if (TryParseEnum(query.Status, out NotificationStatus status))
            {
                parsedStatus = status;
            }
            else
            {
                errors.Add(
                    "status",
                    "Invalid status filter. Allowed values are: pending, scheduled, sent, failed, cancelled.");
            }
        }

        NotificationType? parsedType = null;
        if (!string.IsNullOrWhiteSpace(query.NotificationType))
        {
            if (TryParseEnum(query.NotificationType, out NotificationType type))
            {
                parsedType = type;
            }
            else
            {
                errors.Add(
                    "notificationType",
                    "Invalid notificationType filter. Allowed values are: appointmentConfirmation, appointmentRescheduled, appointmentCancelled, appointmentReminder, memberInvitation.");
            }
        }

        string? normalizedSearch = null;
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            normalizedSearch = query.Search.Trim();
            if (normalizedSearch.Length > MaxSearchLength)
            {
                errors.Add("search", $"Search query must not exceed {MaxSearchLength} characters.");
            }
        }

        errors.ThrowIfHasErrors();

        return (parsedStatus, parsedType, normalizedSearch);
    }

    private static bool TryParseEnum<TEnum>(string rawValue, out TEnum parsed)
        where TEnum : struct, Enum
    {
        var trimmed = rawValue.Trim();
        if (int.TryParse(trimmed, out _))
        {
            parsed = default;
            return false;
        }

        var normalized = trimmed.Replace("_", string.Empty, StringComparison.Ordinal);
        return Enum.TryParse(normalized, ignoreCase: true, out parsed) && Enum.IsDefined(parsed);
    }

    private static string FormatCamelCase<TEnum>(TEnum value)
        where TEnum : struct, Enum
    {
        var name = value.ToString();
        return string.IsNullOrEmpty(name)
            ? string.Empty
            : char.ToLowerInvariant(name[0]) + name[1..];
    }
}
