using Microsoft.EntityFrameworkCore;

using OlgaxBook.Application.Modules.Integrations.Reminders;
using OlgaxBook.Domain.Modules.Integrations.Entities;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Infrastructure.Persistence;

namespace OlgaxBook.Infrastructure.Modules.Integrations.Reminders;

/// <summary>
/// EF Core persistence store for scheduled appointment reminders (<c>M4-F02</c> / <c>T-M4F02-1</c>),
/// leveraging <c>ix_notifications_status_scheduled_at</c> for due polling and atomic conditional
/// updates (<c>Scheduled → Pending</c>) for idempotent single-send protection.
/// </summary>
public sealed class ReminderStore : IReminderStore
{
    private readonly OlgaxBookDbContext _dbContext;

    public ReminderStore(OlgaxBookDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<AppointmentReminderSnapshot?> GetAppointmentSnapshotAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default)
    {
        var row = await _dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.BusinessId == businessId && a.Id == appointmentId)
            .Select(a => new
            {
                a.Id,
                a.BusinessId,
                a.BusinessCustomerId,
                BusinessName = a.Business.Name,
                BusinessTimeZone = a.Business.TimeZone,
                IsBusinessActive = a.Business.IsActive,
                a.Status,
                a.StartAt,
                a.EndAt,
                CustomerFullName = a.BusinessCustomer.FullName,
                CustomerEmail = a.BusinessCustomer.Email,
                ServiceNames = a.AppointmentServices
                    .OrderBy(s => s.SequenceOrder)
                    .Select(s => s.ServiceNameSnapshot)
                    .ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            return null;
        }

        var cleanServiceNames = row.ServiceNames
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .ToArray();

        return new AppointmentReminderSnapshot(
            AppointmentId: row.Id,
            BusinessId: row.BusinessId,
            BusinessCustomerId: row.BusinessCustomerId,
            BusinessName: row.BusinessName,
            BusinessTimeZoneId: row.BusinessTimeZone,
            IsBusinessActive: row.IsBusinessActive,
            AppointmentStatus: row.Status,
            StartAtUtc: row.StartAt,
            EndAtUtc: row.EndAt,
            CustomerFullName: row.CustomerFullName,
            CustomerEmail: row.CustomerEmail,
            ServiceNames: cleanServiceNames);
    }

    public async Task<IReadOnlyList<ScheduledReminderRecord>> GetScheduledRemindersForAppointmentAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Notifications
            .AsNoTracking()
            .Where(n =>
                n.BusinessId == businessId &&
                n.AppointmentId == appointmentId &&
                n.NotificationType == NotificationType.AppointmentReminder &&
                n.Status == NotificationStatus.Scheduled)
            .OrderBy(n => n.CreatedAt)
            .ThenBy(n => n.Id)
            .Select(n => new ScheduledReminderRecord(
                n.Id,
                n.BusinessId,
                n.AppointmentId!.Value,
                n.Recipient,
                n.ScheduledAt ?? n.CreatedAt))
            .ToListAsync(cancellationToken);
    }

    public async Task CreateScheduledReminderAsync(
        Guid businessId,
        Guid appointmentId,
        Guid businessCustomerId,
        string recipient,
        DateTimeOffset scheduledAtUtc,
        DateTimeOffset createdAtUtc,
        CancellationToken cancellationToken = default)
    {
        var notification = new Notification
        {
            Id = Guid.NewGuid(),
            BusinessId = businessId,
            AppointmentId = appointmentId,
            BusinessCustomerId = businessCustomerId,
            Channel = NotificationChannel.Email,
            NotificationType = NotificationType.AppointmentReminder,
            Status = NotificationStatus.Scheduled,
            Recipient = recipient.Trim(),
            ScheduledAt = scheduledAtUtc.ToUniversalTime(),
            SentAt = null,
            CreatedAt = createdAtUtc.ToUniversalTime()
        };

        _dbContext.Notifications.Add(notification);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateScheduledReminderAsync(
        Guid notificationId,
        Guid businessCustomerId,
        string recipient,
        DateTimeOffset scheduledAtUtc,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.Notifications
            .FirstOrDefaultAsync(
                n => n.Id == notificationId && n.Status == NotificationStatus.Scheduled,
                cancellationToken);

        if (entity is null)
        {
            return;
        }

        entity.BusinessCustomerId = businessCustomerId;
        entity.Recipient = recipient.Trim();
        entity.ScheduledAt = scheduledAtUtc.ToUniversalTime();

        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> CancelScheduledRemindersAsync(
        Guid businessId,
        Guid appointmentId,
        IReadOnlyCollection<Guid>? specificNotificationIds = null,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Notification> query = _dbContext.Notifications
            .Where(n =>
                n.BusinessId == businessId &&
                n.AppointmentId == appointmentId &&
                n.NotificationType == NotificationType.AppointmentReminder &&
                n.Status == NotificationStatus.Scheduled);

        if (specificNotificationIds is { Count: > 0 })
        {
            query = query.Where(n => specificNotificationIds.Contains(n.Id));
        }

        var items = await query.ToListAsync(cancellationToken);
        if (items.Count == 0)
        {
            return 0;
        }

        foreach (var item in items)
        {
            item.Status = NotificationStatus.Cancelled;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return items.Count;
    }

    public async Task<IReadOnlyList<Guid>> GetDueScheduledReminderIdsAsync(
        DateTimeOffset dueAsOfUtc,
        int maxCount,
        CancellationToken cancellationToken = default)
    {
        var normalizedUtc = dueAsOfUtc.ToUniversalTime();

        return await _dbContext.Notifications
            .AsNoTracking()
            .Where(n =>
                n.Status == NotificationStatus.Scheduled &&
                n.NotificationType == NotificationType.AppointmentReminder &&
                n.ScheduledAt != null &&
                n.ScheduledAt <= normalizedUtc)
            .OrderBy(n => n.ScheduledAt)
            .ThenBy(n => n.Id)
            .Take(maxCount)
            .Select(n => n.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> TryClaimScheduledReminderAsync(
        Guid notificationId,
        CancellationToken cancellationToken = default)
    {
        var affected = await _dbContext.Notifications
            .Where(n =>
                n.Id == notificationId &&
                n.NotificationType == NotificationType.AppointmentReminder &&
                n.Status == NotificationStatus.Scheduled)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(n => n.Status, NotificationStatus.Pending),
                cancellationToken);

        return affected == 1;
    }

    public async Task<DueReminderContext?> GetClaimedReminderContextAsync(
        Guid notificationId,
        CancellationToken cancellationToken = default)
    {
        var notification = await _dbContext.Notifications
            .AsNoTracking()
            .Where(n => n.Id == notificationId)
            .Select(n => new
            {
                n.Id,
                n.BusinessId,
                n.AppointmentId,
                n.Recipient,
                ScheduledAt = n.ScheduledAt ?? n.CreatedAt
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (notification is null)
        {
            return null;
        }

        AppointmentReminderSnapshot? appointment = null;
        if (notification.AppointmentId.HasValue)
        {
            appointment = await GetAppointmentSnapshotAsync(
                notification.BusinessId,
                notification.AppointmentId.Value,
                cancellationToken);
        }

        return new DueReminderContext(
            NotificationId: notification.Id,
            BusinessId: notification.BusinessId,
            AppointmentId: notification.AppointmentId,
            StoredRecipient: notification.Recipient,
            ScheduledAtUtc: notification.ScheduledAt,
            Appointment: appointment);
    }

    public async Task MarkReminderSentAsync(
        Guid notificationId,
        DateTimeOffset sentAtUtc,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.Notifications
            .FirstOrDefaultAsync(n => n.Id == notificationId, cancellationToken);

        if (entity is null)
        {
            return;
        }

        entity.Status = NotificationStatus.Sent;
        entity.SentAt = sentAtUtc.ToUniversalTime();
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkReminderFailedAsync(
        Guid notificationId,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.Notifications
            .FirstOrDefaultAsync(n => n.Id == notificationId, cancellationToken);

        if (entity is null)
        {
            return;
        }

        entity.Status = NotificationStatus.Failed;
        entity.SentAt = null;
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkReminderCancelledAsync(
        Guid notificationId,
        CancellationToken cancellationToken = default)
    {
        var entity = await _dbContext.Notifications
            .FirstOrDefaultAsync(n => n.Id == notificationId, cancellationToken);

        if (entity is null)
        {
            return;
        }

        entity.Status = NotificationStatus.Cancelled;
        entity.SentAt = null;
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}
