namespace OlgaxBook.Application.Modules.Integrations.Reminders;

/// <summary>
/// Application service contract for queueing, updating, cancelling, and dispatching
/// scheduled appointment reminders (<c>M4-F02</c> / <c>T-M4F02-1</c>).
/// </summary>
public interface IReminderService
{
    Task ScheduleOrUpdateReminderAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default);

    Task CancelScheduledRemindersAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default);

    Task<ReminderDispatchSummary> DispatchDueRemindersAsync(
        int batchSize = 50,
        DateTimeOffset? referenceUtcNow = null,
        CancellationToken cancellationToken = default);
}
