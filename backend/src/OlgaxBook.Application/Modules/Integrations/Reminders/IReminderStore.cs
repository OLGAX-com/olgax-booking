namespace OlgaxBook.Application.Modules.Integrations.Reminders;

/// <summary>
/// Persistence contract for scheduled appointment reminder queueing, lifecycle updates,
/// and atomic idempotent claiming (<c>M4-F02</c> / <c>T-M4F02-1</c>, <c>Q19</c>, <c>Q20</c>).
/// </summary>
public interface IReminderStore
{
    Task<AppointmentReminderSnapshot?> GetAppointmentSnapshotAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ScheduledReminderRecord>> GetScheduledRemindersForAppointmentAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default);

    Task CreateScheduledReminderAsync(
        Guid businessId,
        Guid appointmentId,
        Guid businessCustomerId,
        string recipient,
        DateTimeOffset scheduledAtUtc,
        DateTimeOffset createdAtUtc,
        CancellationToken cancellationToken = default);

    Task UpdateScheduledReminderAsync(
        Guid notificationId,
        Guid businessCustomerId,
        string recipient,
        DateTimeOffset scheduledAtUtc,
        CancellationToken cancellationToken = default);

    Task<int> CancelScheduledRemindersAsync(
        Guid businessId,
        Guid appointmentId,
        IReadOnlyCollection<Guid>? specificNotificationIds = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> GetDueScheduledReminderIdsAsync(
        DateTimeOffset dueAsOfUtc,
        int maxCount,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomically claims a <c>Scheduled</c> reminder (<c>Scheduled → Pending</c>) so concurrent
    /// worker sweeps never dispatch the same reminder twice.
    /// </summary>
    Task<bool> TryClaimScheduledReminderAsync(
        Guid notificationId,
        CancellationToken cancellationToken = default);

    Task<DueReminderContext?> GetClaimedReminderContextAsync(
        Guid notificationId,
        CancellationToken cancellationToken = default);

    Task MarkReminderSentAsync(
        Guid notificationId,
        DateTimeOffset sentAtUtc,
        CancellationToken cancellationToken = default);

    Task MarkReminderFailedAsync(
        Guid notificationId,
        CancellationToken cancellationToken = default);

    Task MarkReminderCancelledAsync(
        Guid notificationId,
        CancellationToken cancellationToken = default);
}
