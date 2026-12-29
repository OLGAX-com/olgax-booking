using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Modules.Integrations.Notifications;
using OlgaxBook.Domain.Modules.Integrations.Entities;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.Modules.Integrations.Notifications;

/// <summary>
/// EF Core persistence store for <see cref="INotificationStore"/> (<c>M4-F03</c> / <c>T-M4F03-1</c>),
/// strictly scoped by <c>BusinessId</c> (<c>D8</c>) and implementing atomic <c>Q19</c>
/// <c>failed → pending → sent | failed</c> resend transitions on the existing <c>notifications</c> row.
/// </summary>
public sealed class NotificationStore : INotificationStore
{
    private readonly OlgaxBookDbContext _dbContext;
    private readonly ILogger<NotificationStore> _logger;

    public NotificationStore(
        OlgaxBookDbContext dbContext,
        ILogger<NotificationStore> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<bool> BusinessExistsAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Businesses
            .AsNoTracking()
            .AnyAsync(b => b.Id == businessId && b.IsActive, cancellationToken);
    }

    public async Task<Guid?> GetLinkedStaffMemberIdAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.StaffMembers
            .AsNoTracking()
            .Where(sm => sm.BusinessId == businessId && sm.IsActive && sm.UserId == userId)
            .Select(sm => (Guid?)sm.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<PagedResponse<NotificationResponse>> ListAsync(
        NotificationListFilter filter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);

        IQueryable<Notification> query = _dbContext.Notifications
            .AsNoTracking()
            .Where(n => n.BusinessId == filter.BusinessId);

        if (filter.RequireAssignedStaffScope)
        {
            if (!filter.RestrictToAssignedStaffMemberId.HasValue)
            {
                return PagedResponse<NotificationResponse>.Create([], filter.Paging, 0);
            }

            var staffId = filter.RestrictToAssignedStaffMemberId.Value;
            query = query.Where(n =>
                n.AppointmentId != null &&
                n.Appointment != null &&
                n.Appointment.AppointmentServices.Any(s =>
                    s.BusinessId == filter.BusinessId &&
                    s.StaffMemberId == staffId));
        }

        if (filter.Status.HasValue)
        {
            var status = filter.Status.Value;
            query = query.Where(n => n.Status == status);
        }

        if (filter.NotificationType.HasValue)
        {
            var type = filter.NotificationType.Value;
            query = query.Where(n => n.NotificationType == type);
        }

        if (filter.AppointmentId.HasValue)
        {
            var appointmentId = filter.AppointmentId.Value;
            query = query.Where(n => n.AppointmentId == appointmentId);
        }

        if (!string.IsNullOrWhiteSpace(filter.RecipientSearch))
        {
            var term = filter.RecipientSearch.Trim().ToLowerInvariant();
            query = query.Where(n => n.Recipient.ToLower().Contains(term));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        if (totalCount == 0)
        {
            return PagedResponse<NotificationResponse>.Create([], filter.Paging, 0);
        }

        var ordered = NotificationService.NotificationSortWhitelist.Apply(query, filter.Paging);

        var entities = await ordered
            .Skip(filter.Paging.Skip)
            .Take(filter.Paging.Take)
            .ToListAsync(cancellationToken);

        var items = entities.Select(MapToResponse).ToArray();

        return PagedResponse<NotificationResponse>.Create(items, filter.Paging, totalCount);
    }

    public async Task<NotificationResendContext?> GetResendContextAsync(
        Guid businessId,
        Guid notificationId,
        CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.Notifications
            .AsNoTracking()
            .Where(n =>
                n.BusinessId == businessId &&
                n.Id == notificationId &&
                n.Business.IsActive)
            .Select(n => new
            {
                n.Id,
                n.BusinessId,
                n.AppointmentId,
                n.BusinessCustomerId,
                n.Channel,
                n.NotificationType,
                n.Status,
                n.Recipient,
                n.ScheduledAt,
                n.SentAt,
                n.CreatedAt,
                BusinessName = n.Business.Name,
                BusinessTimeZone = n.Business.TimeZone,
                CustomerFullName = n.BusinessCustomer != null ? n.BusinessCustomer.FullName : null
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return null;
        }

        NotificationAppointmentContext? appointmentContext = null;
        if (row.AppointmentId.HasValue)
        {
            var appointmentId = row.AppointmentId.Value;
            var appt = await _dbContext.Appointments
                .AsNoTracking()
                .Where(a => a.BusinessId == businessId && a.Id == appointmentId)
                .Select(a => new
                {
                    a.Id,
                    CustomerName = a.BusinessCustomer.FullName,
                    a.StartAt,
                    a.EndAt,
                    Segments = a.AppointmentServices
                        .Where(s => s.BusinessId == businessId)
                        .OrderBy(s => s.SequenceOrder)
                        .Select(s => new
                        {
                            s.ServiceNameSnapshot,
                            s.StaffMemberId
                        })
                        .ToList()
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (appt is not null)
            {
                var serviceNames = appt.Segments
                    .Select(s => s.ServiceNameSnapshot)
                    .Where(name => !string.IsNullOrWhiteSpace(name))
                    .ToArray();

                var assignedStaffIds = appt.Segments
                    .Select(s => s.StaffMemberId)
                    .Distinct()
                    .ToArray();

                appointmentContext = new NotificationAppointmentContext(
                    AppointmentId: appt.Id,
                    CustomerFullName: appt.CustomerName,
                    StartAtUtc: appt.StartAt,
                    EndAtUtc: appt.EndAt,
                    ServiceNames: serviceNames,
                    AssignedStaffMemberIds: assignedStaffIds);
            }
        }

        NotificationInvitationContext? invitationContext = null;
        if (row.NotificationType == NotificationType.MemberInvitation)
        {
            var normalizedRecipient = row.Recipient.Trim().ToLowerInvariant();
            var invitation = await _dbContext.BusinessInvitations
                .AsNoTracking()
                .Where(i =>
                    i.BusinessId == businessId &&
                    i.NormalizedEmail == normalizedRecipient)
                .OrderByDescending(i => i.CreatedAt)
                .Select(i => new
                {
                    i.Id,
                    i.Role,
                    i.ExpiresAt
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (invitation is not null)
            {
                invitationContext = new NotificationInvitationContext(
                    InvitationId: invitation.Id,
                    Role: invitation.Role,
                    ExpiresAtUtc: invitation.ExpiresAt);
            }
        }

        return new NotificationResendContext(
            Id: row.Id,
            BusinessId: row.BusinessId,
            AppointmentId: row.AppointmentId,
            BusinessCustomerId: row.BusinessCustomerId,
            Channel: row.Channel,
            NotificationType: row.NotificationType,
            Status: row.Status,
            Recipient: row.Recipient,
            ScheduledAtUtc: row.ScheduledAt,
            SentAtUtc: row.SentAt,
            CreatedAtUtc: row.CreatedAt,
            BusinessName: row.BusinessName,
            BusinessTimeZoneId: row.BusinessTimeZone,
            Appointment: appointmentContext,
            Invitation: invitationContext,
            FallbackCustomerName: row.CustomerFullName);
    }

    public async Task<bool> TryBeginResendAsync(
        Guid businessId,
        Guid notificationId,
        CancellationToken cancellationToken = default)
    {
        var affected = await _dbContext.Notifications
            .Where(n =>
                n.BusinessId == businessId &&
                n.Id == notificationId &&
                n.Status == NotificationStatus.Failed)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(n => n.Status, NotificationStatus.Pending)
                    .SetProperty(n => n.SentAt, (DateTimeOffset?)null),
                cancellationToken);

        return affected == 1;
    }

    public async Task<NotificationResponse> CompleteResendAsync(
        Guid businessId,
        Guid notificationId,
        NotificationStatus finalStatus,
        DateTimeOffset? sentAtUtc,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.Notifications
            .SingleAsync(
                n => n.BusinessId == businessId && n.Id == notificationId,
                cancellationToken);

        entity.Status = finalStatus;
        entity.SentAt = finalStatus == NotificationStatus.Sent
            ? sentAtUtc?.ToUniversalTime()
            : null;

        await _dbContext.SaveChangesAsync(cancellationToken);

        if (finalStatus == NotificationStatus.Failed)
        {
            _logger.LogWarning(
                "Manual resend attempt failed for notification {NotificationId} in business {BusinessId}.",
                notificationId,
                businessId);
        }

        return MapToResponse(entity);
    }

    private static NotificationResponse MapToResponse(Notification entity)
    {
        return new NotificationResponse(
            Id: entity.Id,
            BusinessId: entity.BusinessId,
            AppointmentId: entity.AppointmentId,
            BusinessCustomerId: entity.BusinessCustomerId,
            Channel: entity.Channel,
            NotificationType: entity.NotificationType,
            Status: entity.Status,
            Recipient: entity.Recipient,
            ScheduledAtUtc: entity.ScheduledAt,
            SentAtUtc: entity.SentAt,
            CreatedAtUtc: entity.CreatedAt,
            CanResend: entity.Status == NotificationStatus.Failed);
    }
}
