using OlgaxBook.Application.Common.Events;

namespace OlgaxBook.Application.Modules.Integrations.Reminders;

/// <summary>
/// Queues a scheduled UTC appointment reminder when a booking is created (<c>M4-F02</c> / <c>SF-06</c>).
/// </summary>
public sealed class AppointmentCreatedReminderHandler : IEventHandler<AppointmentCreatedEvent>
{
    private readonly IReminderService _reminderService;

    public AppointmentCreatedReminderHandler(IReminderService reminderService)
    {
        _reminderService = reminderService;
    }

    public Task HandleAsync(
        AppointmentCreatedEvent @event,
        CancellationToken cancellationToken = default)
        => _reminderService.ScheduleOrUpdateReminderAsync(
            @event.BusinessId,
            @event.AppointmentId,
            cancellationToken);
}

/// <summary>
/// Updates or replaces an appointment's scheduled UTC reminder when rescheduled (<c>M4-F02</c> / <c>SF-06</c>).
/// </summary>
public sealed class AppointmentRescheduledReminderHandler : IEventHandler<AppointmentRescheduledEvent>
{
    private readonly IReminderService _reminderService;

    public AppointmentRescheduledReminderHandler(IReminderService reminderService)
    {
        _reminderService = reminderService;
    }

    public Task HandleAsync(
        AppointmentRescheduledEvent @event,
        CancellationToken cancellationToken = default)
        => _reminderService.ScheduleOrUpdateReminderAsync(
            @event.BusinessId,
            @event.AppointmentId,
            cancellationToken);
}

/// <summary>
/// Suppresses unsent scheduled reminders when an appointment is cancelled (<c>M4-F02</c> / <c>SF-06</c>).
/// </summary>
public sealed class AppointmentCancelledReminderHandler : IEventHandler<AppointmentCancelledEvent>
{
    private readonly IReminderService _reminderService;

    public AppointmentCancelledReminderHandler(IReminderService reminderService)
    {
        _reminderService = reminderService;
    }

    public Task HandleAsync(
        AppointmentCancelledEvent @event,
        CancellationToken cancellationToken = default)
        => _reminderService.CancelScheduledRemindersAsync(
            @event.BusinessId,
            @event.AppointmentId,
            cancellationToken);
}
