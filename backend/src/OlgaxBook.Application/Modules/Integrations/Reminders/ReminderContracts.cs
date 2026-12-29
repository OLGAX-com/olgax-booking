using OlgaxBook.Domain.Modules.Booking.Enums;

namespace OlgaxBook.Application.Modules.Integrations.Reminders;

/// <summary>
/// Read projection of an appointment, its business workspace, customer email, and ordered service snapshots
/// used for scheduling and dispatching appointment reminders (<c>M4-F02</c> / <c>T-M4F02-1</c>).
/// </summary>
public sealed record AppointmentReminderSnapshot(
    Guid AppointmentId,
    Guid BusinessId,
    Guid BusinessCustomerId,
    string BusinessName,
    string BusinessTimeZoneId,
    bool IsBusinessActive,
    AppointmentStatus AppointmentStatus,
    DateTimeOffset StartAtUtc,
    DateTimeOffset EndAtUtc,
    string CustomerFullName,
    string? CustomerEmail,
    IReadOnlyList<string> ServiceNames);

/// <summary>
/// Summary of an existing <c>Scheduled</c> reminder notification row for an appointment.
/// </summary>
public sealed record ScheduledReminderRecord(
    Guid Id,
    Guid BusinessId,
    Guid AppointmentId,
    string Recipient,
    DateTimeOffset ScheduledAtUtc);

/// <summary>
/// Claimed reminder notification and its live linked appointment snapshot loaded during due-reminder dispatch.
/// </summary>
public sealed record DueReminderContext(
    Guid NotificationId,
    Guid BusinessId,
    Guid? AppointmentId,
    string StoredRecipient,
    DateTimeOffset ScheduledAtUtc,
    AppointmentReminderSnapshot? Appointment);

/// <summary>
/// Outcome metrics of a single due-reminder dispatch sweep (<c>M4-F02</c>).
/// </summary>
public sealed record ReminderDispatchSummary(
    int CandidatesFound,
    int SentCount,
    int CancelledCount,
    int FailedCount,
    int SkippedClaimCount);
