using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;
using OlgaxBook.Application.Common.Email;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Domain.Modules.Booking.Enums;

namespace OlgaxBook.Application.Modules.Integrations.Reminders;

/// <summary>
/// Implements <c>M4-F02</c> (<c>T-M4F02-1</c>) scheduled appointment reminder queueing,
/// reschedule/cancel synchronization, and idempotent due-reminder email dispatch.
/// </summary>
public sealed class ReminderService : IReminderService
{
    public const int DefaultBatchSize = 50;
    public const int MaxBatchSize = 500;
    private const int MaxRecipientEmailLength = 256;

    private readonly IReminderStore _store;
    private readonly IBusinessSettingsReader _settingsReader;
    private readonly IEmailSender _emailSender;
    private readonly TimeProvider _timeProvider;

    public ReminderService(
        IReminderStore store,
        IBusinessSettingsReader settingsReader,
        IEmailSender emailSender,
        TimeProvider? timeProvider = null)
    {
        _store = store;
        _settingsReader = settingsReader;
        _emailSender = emailSender;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task ScheduleOrUpdateReminderAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default)
    {
        if (businessId == Guid.Empty || appointmentId == Guid.Empty)
        {
            return;
        }

        var nowUtc = _timeProvider.GetUtcNow().ToUniversalTime();
        var settings = await _settingsReader.GetEffectiveSettingsAsync(businessId, cancellationToken);
        var policies = settings.NotificationPolicies;

        var snapshot = await _store.GetAppointmentSnapshotAsync(
            businessId,
            appointmentId,
            cancellationToken);

        var existingScheduled = await _store.GetScheduledRemindersForAppointmentAsync(
            businessId,
            appointmentId,
            cancellationToken);

        var recipient = snapshot?.CustomerEmail?.Trim();
        var isEligible =
            snapshot is not null &&
            snapshot.IsBusinessActive &&
            IsActiveReminderAppointmentStatus(snapshot.AppointmentStatus) &&
            snapshot.StartAtUtc.ToUniversalTime() > nowUtc &&
            policies.EmailEnabled &&
            policies.SendReminderEmail &&
            !string.IsNullOrWhiteSpace(recipient) &&
            recipient.Length <= MaxRecipientEmailLength;

        if (!isEligible)
        {
            if (existingScheduled.Count > 0)
            {
                await _store.CancelScheduledRemindersAsync(
                    businessId,
                    appointmentId,
                    cancellationToken: cancellationToken);
            }

            return;
        }

        var leadHours = Math.Max(0, policies.ReminderLeadHours);
        var scheduledAtUtc = snapshot!.StartAtUtc.ToUniversalTime().AddHours(-leadHours);

        if (existingScheduled.Count == 0)
        {
            await _store.CreateScheduledReminderAsync(
                businessId: businessId,
                appointmentId: appointmentId,
                businessCustomerId: snapshot.BusinessCustomerId,
                recipient: recipient!,
                scheduledAtUtc: scheduledAtUtc,
                createdAtUtc: nowUtc,
                cancellationToken: cancellationToken);

            return;
        }

        var primary = existingScheduled[0];
        await _store.UpdateScheduledReminderAsync(
            notificationId: primary.Id,
            businessCustomerId: snapshot.BusinessCustomerId,
            recipient: recipient!,
            scheduledAtUtc: scheduledAtUtc,
            cancellationToken: cancellationToken);

        if (existingScheduled.Count > 1)
        {
            var duplicateIds = existingScheduled
                .Skip(1)
                .Select(item => item.Id)
                .ToArray();

            await _store.CancelScheduledRemindersAsync(
                businessId,
                appointmentId,
                specificNotificationIds: duplicateIds,
                cancellationToken: cancellationToken);
        }
    }

    public async Task CancelScheduledRemindersAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default)
    {
        if (businessId == Guid.Empty || appointmentId == Guid.Empty)
        {
            return;
        }

        await _store.CancelScheduledRemindersAsync(
            businessId,
            appointmentId,
            cancellationToken: cancellationToken);
    }

    public async Task<ReminderDispatchSummary> DispatchDueRemindersAsync(
        int batchSize = DefaultBatchSize,
        DateTimeOffset? referenceUtcNow = null,
        CancellationToken cancellationToken = default)
    {
        var dueAsOfUtc = (referenceUtcNow ?? _timeProvider.GetUtcNow()).ToUniversalTime();
        var clampedBatchSize = Math.Clamp(
            batchSize <= 0 ? DefaultBatchSize : batchSize,
            1,
            MaxBatchSize);

        var dueIds = await _store.GetDueScheduledReminderIdsAsync(
            dueAsOfUtc,
            clampedBatchSize,
            cancellationToken);

        if (dueIds.Count == 0)
        {
            return new ReminderDispatchSummary(0, 0, 0, 0, 0);
        }

        var settingsCache = new Dictionary<Guid, EffectiveBusinessSettings>();
        var sentCount = 0;
        var cancelledCount = 0;
        var failedCount = 0;
        var skippedClaimCount = 0;

        foreach (var notificationId in dueIds)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var claimed = await _store.TryClaimScheduledReminderAsync(
                notificationId,
                cancellationToken);

            if (!claimed)
            {
                skippedClaimCount++;
                continue;
            }

            var context = await _store.GetClaimedReminderContextAsync(
                notificationId,
                cancellationToken);

            var appointment = context?.Appointment;
            if (context is null ||
                appointment is null ||
                !appointment.IsBusinessActive ||
                !IsActiveReminderAppointmentStatus(appointment.AppointmentStatus))
            {
                await _store.MarkReminderCancelledAsync(notificationId, cancellationToken);
                cancelledCount++;
                continue;
            }

            if (!settingsCache.TryGetValue(context.BusinessId, out var settings))
            {
                settings = await _settingsReader.GetEffectiveSettingsAsync(
                    context.BusinessId,
                    cancellationToken);
                settingsCache[context.BusinessId] = settings;
            }

            if (!settings.NotificationPolicies.EmailEnabled ||
                !settings.NotificationPolicies.SendReminderEmail)
            {
                await _store.MarkReminderCancelledAsync(notificationId, cancellationToken);
                cancelledCount++;
                continue;
            }

            var recipient = !string.IsNullOrWhiteSpace(appointment.CustomerEmail)
                ? appointment.CustomerEmail.Trim()
                : context.StoredRecipient.Trim();

            if (string.IsNullOrWhiteSpace(recipient) || recipient.Length > MaxRecipientEmailLength)
            {
                await _store.MarkReminderCancelledAsync(notificationId, cancellationToken);
                cancelledCount++;
                continue;
            }

            var serviceName = appointment.ServiceNames.Count > 0
                ? string.Join(", ", appointment.ServiceNames)
                : "Appointment";

            try
            {
                var email = AppointmentEmailTemplates.Reminder(
                    to: recipient,
                    customerName: appointment.CustomerFullName,
                    businessName: appointment.BusinessName,
                    serviceName: serviceName,
                    startAt: appointment.StartAtUtc,
                    endAt: appointment.EndAtUtc,
                    timeZoneId: appointment.BusinessTimeZoneId);

                await _emailSender.SendAsync(email, cancellationToken);

                var sentAtUtc = _timeProvider.GetUtcNow().ToUniversalTime();
                await _store.MarkReminderSentAsync(notificationId, sentAtUtc, cancellationToken);
                sentCount++;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                await _store.MarkReminderFailedAsync(notificationId, cancellationToken);
                failedCount++;
            }
        }

        return new ReminderDispatchSummary(
            CandidatesFound: dueIds.Count,
            SentCount: sentCount,
            CancelledCount: cancelledCount,
            FailedCount: failedCount,
            SkippedClaimCount: skippedClaimCount);
    }

    private static bool IsActiveReminderAppointmentStatus(AppointmentStatus status)
        => status is AppointmentStatus.Pending or AppointmentStatus.Confirmed;
}
