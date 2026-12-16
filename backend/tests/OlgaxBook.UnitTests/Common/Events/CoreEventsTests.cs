using OlgaxBook.Application.Common.Events;

namespace OlgaxBook.UnitTests.Common.Events;

public sealed class CoreEventsTests
{
    [Fact]
    public void CoreEvents_ImplementIApplicationEventAndPreservePayloads()
    {
        var occurredAtUtc = new DateTimeOffset(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);
        var businessId = Guid.NewGuid();
        var appointmentId = Guid.NewGuid();
        var invitationId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var entityId = Guid.NewGuid();

        IApplicationEvent created = new AppointmentCreatedEvent(
            businessId,
            appointmentId,
            occurredAtUtc);

        IApplicationEvent rescheduled = new AppointmentRescheduledEvent(
            businessId,
            appointmentId,
            occurredAtUtc.AddDays(1),
            occurredAtUtc.AddDays(2),
            occurredAtUtc);

        IApplicationEvent cancelled = new AppointmentCancelledEvent(
            businessId,
            appointmentId,
            "Customer requested cancellation",
            occurredAtUtc);

        IApplicationEvent invited = new BusinessInvitationCreatedEvent(
            businessId,
            invitationId,
            "stylist@olgax.test",
            occurredAtUtc);

        IApplicationEvent audited = new BusinessAuditEvent(
            businessId,
            actorId,
            "Updated",
            "BusinessSetting",
            entityId,
            "{\"key\":\"slotIntervalMinutes\"}",
            occurredAtUtc);

        Assert.Equal(occurredAtUtc, created.OccurredAtUtc);
        Assert.Equal(occurredAtUtc, rescheduled.OccurredAtUtc);
        Assert.Equal(occurredAtUtc, cancelled.OccurredAtUtc);
        Assert.Equal(occurredAtUtc, invited.OccurredAtUtc);
        Assert.Equal(occurredAtUtc, audited.OccurredAtUtc);
    }
}
