using System.Collections.Concurrent;

using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;
using OlgaxBook.Application.BusinessManagement.Settings.Contracts;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Events;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Modules.Integrations.Reminders;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Integrations.Enums;

namespace OlgaxBook.UnitTests.Modules.Integrations;

/// <summary>
/// Unit tests for <see cref="ReminderService"/> and reminder event handlers (<c>M4-F02</c> / <c>T-M4F02-1</c>),
/// covering UTC <c>ScheduledAt</c> calculation from <c>M5-F04</c> lead-time settings, reschedule/cancel
/// synchronization, <c>Pending</c>/<c>Confirmed</c> dispatch eligibility, SMTP failure handling, and
/// concurrent idempotent single-send protection.
/// </summary>
public sealed class ReminderServiceTests
{
    private static readonly DateTimeOffset BaseNowUtc =
        new(2026, 12, 29, 8, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(24)]
    [InlineData(6)]
    public async Task AppointmentCreated_QueuesScheduledReminderInUtcUsingM5F04LeadHours(int leadHours)
    {
        var clock = new FakeTimeProvider(BaseNowUtc);
        var store = new FakeReminderStore();
        var sender = new FakeEmailSender();
        var settings = new FakeSettingsReader(emailEnabled: true, sendReminderEmail: true, reminderLeadHours: leadHours);
        var service = new ReminderService(store, settings, sender, clock);
        var createdHandler = new AppointmentCreatedReminderHandler(service);

        var businessId = Guid.NewGuid();
        var appointmentId = Guid.NewGuid();
        var startAtUtc = BaseNowUtc.AddHours(48);
        store.UpsertAppointment(CreateSnapshot(businessId, appointmentId, startAtUtc, AppointmentStatus.Pending));

        await createdHandler.HandleAsync(new AppointmentCreatedEvent(businessId, appointmentId, BaseNowUtc));

        var reminder = Assert.Single(store.AllReminders);
        Assert.Equal(NotificationStatus.Scheduled, reminder.Status);
        Assert.Equal(startAtUtc.AddHours(-leadHours), reminder.ScheduledAtUtc);
        Assert.Equal(TimeSpan.Zero, reminder.ScheduledAtUtc.Offset);
        Assert.Equal("guest@olgax.test", reminder.Recipient);
        Assert.Null(reminder.SentAtUtc);
    }

    [Fact]
    public async Task AppointmentCreated_WhenTogglesDisabledOrWalkInHasNoEmailOrStartInPast_SkipsCleanly()
    {
        var clock = new FakeTimeProvider(BaseNowUtc);
        var store = new FakeReminderStore();
        var sender = new FakeEmailSender();
        var businessId = Guid.NewGuid();

        // 1. Master EmailEnabled = false
        var appt1 = Guid.NewGuid();
        store.UpsertAppointment(CreateSnapshot(businessId, appt1, BaseNowUtc.AddHours(30), AppointmentStatus.Confirmed));
        await new ReminderService(
                store,
                new FakeSettingsReader(emailEnabled: false, sendReminderEmail: true, reminderLeadHours: 24),
                sender,
                clock)
            .ScheduleOrUpdateReminderAsync(businessId, appt1);

        // 2. SendReminderEmail = false
        var appt2 = Guid.NewGuid();
        store.UpsertAppointment(CreateSnapshot(businessId, appt2, BaseNowUtc.AddHours(30), AppointmentStatus.Confirmed));
        await new ReminderService(
                store,
                new FakeSettingsReader(emailEnabled: true, sendReminderEmail: false, reminderLeadHours: 24),
                sender,
                clock)
            .ScheduleOrUpdateReminderAsync(businessId, appt2);

        // 3. Walk-in customer without email
        var appt3 = Guid.NewGuid();
        store.UpsertAppointment(CreateSnapshot(
            businessId,
            appt3,
            BaseNowUtc.AddHours(30),
            AppointmentStatus.Pending,
            customerEmail: null));
        await new ReminderService(
                store,
                new FakeSettingsReader(emailEnabled: true, sendReminderEmail: true, reminderLeadHours: 24),
                sender,
                clock)
            .ScheduleOrUpdateReminderAsync(businessId, appt3);

        // 4. Appointment StartAtUtc already in the past
        var appt4 = Guid.NewGuid();
        store.UpsertAppointment(CreateSnapshot(businessId, appt4, BaseNowUtc.AddMinutes(-5), AppointmentStatus.Confirmed));
        await new ReminderService(
                store,
                new FakeSettingsReader(emailEnabled: true, sendReminderEmail: true, reminderLeadHours: 24),
                sender,
                clock)
            .ScheduleOrUpdateReminderAsync(businessId, appt4);

        Assert.Empty(store.AllReminders);
    }

    [Fact]
    public async Task AppointmentRescheduled_UpdatesUnsentReminderInPlace_AndReplacesAlreadySentReminder()
    {
        var clock = new FakeTimeProvider(BaseNowUtc);
        var store = new FakeReminderStore();
        var sender = new FakeEmailSender();
        var settings = new FakeSettingsReader(emailEnabled: true, sendReminderEmail: true, reminderLeadHours: 24);
        var service = new ReminderService(store, settings, sender, clock);
        var createdHandler = new AppointmentCreatedReminderHandler(service);
        var rescheduledHandler = new AppointmentRescheduledReminderHandler(service);

        var businessId = Guid.NewGuid();
        var appointmentId = Guid.NewGuid();
        var initialStartUtc = BaseNowUtc.AddHours(36);
        store.UpsertAppointment(CreateSnapshot(businessId, appointmentId, initialStartUtc, AppointmentStatus.Confirmed));

        await createdHandler.HandleAsync(new AppointmentCreatedEvent(businessId, appointmentId, BaseNowUtc));
        var originalReminder = Assert.Single(store.AllReminders);
        Assert.Equal(initialStartUtc.AddHours(-24), originalReminder.ScheduledAtUtc);

        // 1. Reschedule before reminder is sent -> updates existing Scheduled row in place (no duplicate row)
        var rescheduledStartUtc = BaseNowUtc.AddHours(72);
        store.UpsertAppointment(CreateSnapshot(businessId, appointmentId, rescheduledStartUtc, AppointmentStatus.Confirmed));

        await rescheduledHandler.HandleAsync(new AppointmentRescheduledEvent(
            businessId,
            appointmentId,
            initialStartUtc,
            rescheduledStartUtc,
            BaseNowUtc.AddMinutes(10)));

        var updatedReminder = Assert.Single(store.AllReminders);
        Assert.Equal(originalReminder.Id, updatedReminder.Id);
        Assert.Equal(NotificationStatus.Scheduled, updatedReminder.Status);
        Assert.Equal(rescheduledStartUtc.AddHours(-24), updatedReminder.ScheduledAtUtc);

        // 2. Dispatch the reminder when due (at +48h), then reschedule again to +96h -> queues a new Scheduled reminder
        clock.SetUtcNow(BaseNowUtc.AddHours(49));
        var dispatch = await service.DispatchDueRemindersAsync();
        Assert.Equal(1, dispatch.SentCount);
        Assert.Single(sender.SentMessages);

        var secondRescheduleStartUtc = BaseNowUtc.AddHours(120);
        store.UpsertAppointment(CreateSnapshot(businessId, appointmentId, secondRescheduleStartUtc, AppointmentStatus.Confirmed));
        await rescheduledHandler.HandleAsync(new AppointmentRescheduledEvent(
            businessId,
            appointmentId,
            rescheduledStartUtc,
            secondRescheduleStartUtc,
            clock.GetUtcNow()));

        Assert.Equal(2, store.AllReminders.Count);
        Assert.Single(store.AllReminders, r => r.Status == NotificationStatus.Sent);
        var replacement = Assert.Single(store.AllReminders, r => r.Status == NotificationStatus.Scheduled);
        Assert.Equal(secondRescheduleStartUtc.AddHours(-24), replacement.ScheduledAtUtc);
    }

    [Fact]
    public async Task AppointmentCancelled_CancelsPendingScheduledReminders_AndNeverSendsEmail()
    {
        var clock = new FakeTimeProvider(BaseNowUtc);
        var store = new FakeReminderStore();
        var sender = new FakeEmailSender();
        var settings = new FakeSettingsReader(emailEnabled: true, sendReminderEmail: true, reminderLeadHours: 24);
        var service = new ReminderService(store, settings, sender, clock);

        var businessId = Guid.NewGuid();
        var appointmentId = Guid.NewGuid();
        var startAtUtc = BaseNowUtc.AddHours(30);
        store.UpsertAppointment(CreateSnapshot(businessId, appointmentId, startAtUtc, AppointmentStatus.Confirmed));

        await new AppointmentCreatedReminderHandler(service)
            .HandleAsync(new AppointmentCreatedEvent(businessId, appointmentId, BaseNowUtc));

        Assert.Single(store.AllReminders, r => r.Status == NotificationStatus.Scheduled);

        // Even if EmailEnabled is later disabled, cancelling the appointment still cancels the scheduled reminder
        settings.EmailEnabled = false;
        store.UpsertAppointment(CreateSnapshot(businessId, appointmentId, startAtUtc, AppointmentStatus.Cancelled));

        await new AppointmentCancelledReminderHandler(service)
            .HandleAsync(new AppointmentCancelledEvent(businessId, appointmentId, "Customer cancelled", BaseNowUtc.AddHours(1)));

        var cancelledReminder = Assert.Single(store.AllReminders);
        Assert.Equal(NotificationStatus.Cancelled, cancelledReminder.Status);

        // Advance clock past due window and run dispatcher -> 0 emails sent
        settings.EmailEnabled = true;
        clock.SetUtcNow(BaseNowUtc.AddHours(10));
        var summary = await service.DispatchDueRemindersAsync();
        Assert.Equal(0, summary.SentCount);
        Assert.Empty(sender.SentMessages);
    }

    [Fact]
    public async Task DispatchDueReminders_SendsOnceOnlyIfAppointmentStillPendingOrConfirmed_AndCancelsOtherStatuses()
    {
        var clock = new FakeTimeProvider(BaseNowUtc);
        var store = new FakeReminderStore();
        var sender = new FakeEmailSender();
        var settings = new FakeSettingsReader(emailEnabled: true, sendReminderEmail: true, reminderLeadHours: 24);
        var service = new ReminderService(store, settings, sender, clock);

        var businessId = Guid.NewGuid();
        var dueStartUtc = new DateTimeOffset(2026, 12, 30, 4, 0, 0, TimeSpan.Zero); // 09:30 AM in Asia/Colombo; ScheduledAt = Dec 29 04:00 UTC (<= BaseNowUtc 08:00 UTC)
        var futureStartUtc = BaseNowUtc.AddHours(48); // ScheduledAt = BaseNowUtc + 24h (not due yet)

        var pendingAppt = Guid.NewGuid();
        var confirmedAppt = Guid.NewGuid();
        var cancelledAppt = Guid.NewGuid();
        var completedAppt = Guid.NewGuid();
        var noShowAppt = Guid.NewGuid();
        var notYetDueAppt = Guid.NewGuid();

        foreach (var id in new[] { pendingAppt, confirmedAppt, cancelledAppt, completedAppt, noShowAppt })
        {
            store.UpsertAppointment(CreateSnapshot(
                businessId,
                id,
                dueStartUtc,
                AppointmentStatus.Pending,
                customerEmail: $"user-{id:N}@olgax.test",
                timeZoneId: "Asia/Colombo"));
            await service.ScheduleOrUpdateReminderAsync(businessId, id);
        }

        store.UpsertAppointment(CreateSnapshot(
            businessId,
            notYetDueAppt,
            futureStartUtc,
            AppointmentStatus.Confirmed,
            customerEmail: "future@olgax.test"));
        await service.ScheduleOrUpdateReminderAsync(businessId, notYetDueAppt);

        // Transition appointment statuses before the background sweep executes
        store.UpsertAppointment(CreateSnapshot(businessId, confirmedAppt, dueStartUtc, AppointmentStatus.Confirmed, customerEmail: $"user-{confirmedAppt:N}@olgax.test", timeZoneId: "Asia/Colombo"));
        store.UpsertAppointment(CreateSnapshot(businessId, cancelledAppt, dueStartUtc, AppointmentStatus.Cancelled, customerEmail: $"user-{cancelledAppt:N}@olgax.test", timeZoneId: "Asia/Colombo"));
        store.UpsertAppointment(CreateSnapshot(businessId, completedAppt, dueStartUtc, AppointmentStatus.Completed, customerEmail: $"user-{completedAppt:N}@olgax.test", timeZoneId: "Asia/Colombo"));
        store.UpsertAppointment(CreateSnapshot(businessId, noShowAppt, dueStartUtc, AppointmentStatus.NoShow, customerEmail: $"user-{noShowAppt:N}@olgax.test", timeZoneId: "Asia/Colombo"));

        // 1. First sweep: sends ONLY Pending & Confirmed (2 sent), cancels Cancelled/Completed/NoShow (3 cancelled), leaves future reminder Scheduled
        var firstSweep = await service.DispatchDueRemindersAsync();
        Assert.Equal(5, firstSweep.CandidatesFound);
        Assert.Equal(2, firstSweep.SentCount);
        Assert.Equal(3, firstSweep.CancelledCount);
        Assert.Equal(0, firstSweep.FailedCount);

        Assert.Equal(2, sender.SentMessages.Count);
        Assert.All(sender.SentMessages, msg =>
        {
            Assert.Equal("Appointment reminder", msg.Subject);
            Assert.Contains("09:30", msg.HtmlBody, StringComparison.Ordinal); // 04:00 UTC -> 09:30 Asia/Colombo
        });

        Assert.Equal(NotificationStatus.Sent, store.GetSingleForAppointment(pendingAppt).Status);
        Assert.NotNull(store.GetSingleForAppointment(pendingAppt).SentAtUtc);
        Assert.Equal(NotificationStatus.Sent, store.GetSingleForAppointment(confirmedAppt).Status);
        Assert.Equal(NotificationStatus.Cancelled, store.GetSingleForAppointment(cancelledAppt).Status);
        Assert.Equal(NotificationStatus.Cancelled, store.GetSingleForAppointment(completedAppt).Status);
        Assert.Equal(NotificationStatus.Cancelled, store.GetSingleForAppointment(noShowAppt).Status);
        Assert.Equal(NotificationStatus.Scheduled, store.GetSingleForAppointment(notYetDueAppt).Status);

        // 2. Second sweep at same timestamp -> idempotent (0 candidates, 0 sent)
        var secondSweep = await service.DispatchDueRemindersAsync();
        Assert.Equal(0, secondSweep.CandidatesFound);
        Assert.Equal(0, secondSweep.SentCount);
        Assert.Equal(2, sender.SentMessages.Count);
    }

    [Fact]
    public async Task DispatchDueReminders_ConcurrentSweeps_AtomicClaimGuaranteesSingleSend()
    {
        var clock = new FakeTimeProvider(BaseNowUtc);
        var store = new FakeReminderStore();
        var sender = new FakeEmailSender { SimulatedDelayMs = 25 };
        var settings = new FakeSettingsReader(emailEnabled: true, sendReminderEmail: true, reminderLeadHours: 24);
        var service = new ReminderService(store, settings, sender, clock);

        var businessId = Guid.NewGuid();
        var appointmentId = Guid.NewGuid();
        store.UpsertAppointment(CreateSnapshot(
            businessId,
            appointmentId,
            BaseNowUtc.AddHours(12), // ScheduledAt = BaseNowUtc - 12h (immediately due)
            AppointmentStatus.Confirmed));

        await service.ScheduleOrUpdateReminderAsync(businessId, appointmentId);

        var concurrentSweeps = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(_ => service.DispatchDueRemindersAsync()));

        Assert.Equal(1, concurrentSweeps.Sum(s => s.SentCount));
        Assert.Single(sender.SentMessages);
        Assert.Equal(NotificationStatus.Sent, store.GetSingleForAppointment(appointmentId).Status);
    }

    [Fact]
    public async Task DispatchDueReminders_WhenSmtpFailsForOneReminder_MarksFailedAndProcessesRemainingBatch()
    {
        var clock = new FakeTimeProvider(BaseNowUtc);
        var store = new FakeReminderStore();
        var sender = new FakeEmailSender { FailRecipient = "fail@olgax.test" };
        var settings = new FakeSettingsReader(emailEnabled: true, sendReminderEmail: true, reminderLeadHours: 24);
        var service = new ReminderService(store, settings, sender, clock);

        var businessId = Guid.NewGuid();
        var failingAppt = Guid.NewGuid();
        var healthyAppt = Guid.NewGuid();

        store.UpsertAppointment(CreateSnapshot(
            businessId,
            failingAppt,
            BaseNowUtc.AddHours(6),
            AppointmentStatus.Confirmed,
            customerEmail: "fail@olgax.test"));
        store.UpsertAppointment(CreateSnapshot(
            businessId,
            healthyAppt,
            BaseNowUtc.AddHours(8),
            AppointmentStatus.Confirmed,
            customerEmail: "ok@olgax.test"));

        await service.ScheduleOrUpdateReminderAsync(businessId, failingAppt);
        await service.ScheduleOrUpdateReminderAsync(businessId, healthyAppt);

        var summary = await service.DispatchDueRemindersAsync();
        Assert.Equal(2, summary.CandidatesFound);
        Assert.Equal(1, summary.FailedCount);
        Assert.Equal(1, summary.SentCount);

        var failedRow = store.GetSingleForAppointment(failingAppt);
        Assert.Equal(NotificationStatus.Failed, failedRow.Status);
        Assert.Null(failedRow.SentAtUtc);

        var sentRow = store.GetSingleForAppointment(healthyAppt);
        Assert.Equal(NotificationStatus.Sent, sentRow.Status);
        Assert.NotNull(sentRow.SentAtUtc);
    }

    private static AppointmentReminderSnapshot CreateSnapshot(
        Guid businessId,
        Guid appointmentId,
        DateTimeOffset startAtUtc,
        AppointmentStatus status,
        string? customerEmail = "guest@olgax.test",
        string timeZoneId = "UTC") =>
        new(
            AppointmentId: appointmentId,
            BusinessId: businessId,
            BusinessCustomerId: Guid.NewGuid(),
            BusinessName: "Colombo Wellness Spa",
            BusinessTimeZoneId: timeZoneId,
            IsBusinessActive: true,
            AppointmentStatus: status,
            StartAtUtc: startAtUtc,
            EndAtUtc: startAtUtc.AddMinutes(45),
            CustomerFullName: "Nimal Perera",
            CustomerEmail: customerEmail,
            ServiceNames: ["Deep Tissue Massage"]);

    private sealed class FakeTimeProvider(DateTimeOffset initialUtcNow) : TimeProvider
    {
        private DateTimeOffset _utcNow = initialUtcNow.ToUniversalTime();

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void SetUtcNow(DateTimeOffset nextUtcNow) => _utcNow = nextUtcNow.ToUniversalTime();
    }

    private sealed class FakeSettingsReader(
        bool emailEnabled,
        bool sendReminderEmail,
        int reminderLeadHours) : IBusinessSettingsReader
    {
        public bool EmailEnabled { get; set; } = emailEnabled;

        public bool SendReminderEmail { get; set; } = sendReminderEmail;

        public int ReminderLeadHours { get; set; } = reminderLeadHours;

        public Task<EffectiveBusinessSettings> GetEffectiveSettingsAsync(
            Guid businessId,
            CancellationToken cancellationToken = default)
        {
            var effective = new EffectiveBusinessSettings(
                new BookingPoliciesDto(
                    PublicBookingEnabled: true,
                    MinLeadTimeMinutes: 0,
                    MaxAdvanceDays: 365,
                    SlotIntervalMinutes: 30,
                    CancellationNoticeHours: 24,
                    RequireDeposit: false),
                new NotificationPoliciesDto(
                    EmailEnabled: EmailEnabled,
                    SendConfirmationEmail: true,
                    SendReminderEmail: SendReminderEmail,
                    ReminderLeadHours: ReminderLeadHours));

            return Task.FromResult(effective);
        }
    }

    private sealed class FakeEmailSender : IEmailSender
    {
        public ConcurrentQueue<EmailMessage> SentMessages { get; } = new();

        public string? FailRecipient { get; set; }

        public int SimulatedDelayMs { get; set; }

        public async Task SendAsync(
            EmailMessage message,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (SimulatedDelayMs > 0)
            {
                await Task.Delay(SimulatedDelayMs, cancellationToken);
            }

            if (FailRecipient is not null &&
                string.Equals(message.To, FailRecipient, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Simulated SMTP error.");
            }

            SentMessages.Enqueue(message);
        }
    }

    internal sealed class InMemoryReminderRow
    {
        public Guid Id { get; init; }

        public Guid BusinessId { get; init; }

        public Guid AppointmentId { get; init; }

        public Guid BusinessCustomerId { get; set; }

        public string Recipient { get; set; } = string.Empty;

        public NotificationStatus Status { get; set; }

        public DateTimeOffset ScheduledAtUtc { get; set; }

        public DateTimeOffset? SentAtUtc { get; set; }

        public DateTimeOffset CreatedAtUtc { get; init; }
    }

    private sealed class FakeReminderStore : IReminderStore
    {
        private readonly Lock _sync = new();
        private readonly Dictionary<(Guid BusinessId, Guid AppointmentId), AppointmentReminderSnapshot> _appointments = [];
        private readonly List<InMemoryReminderRow> _reminders = [];

        public IReadOnlyList<InMemoryReminderRow> AllReminders
        {
            get
            {
                lock (_sync)
                {
                    return _reminders.ToList();
                }
            }
        }

        public InMemoryReminderRow GetSingleForAppointment(Guid appointmentId)
        {
            lock (_sync)
            {
                return Assert.Single(_reminders, r => r.AppointmentId == appointmentId);
            }
        }

        public void UpsertAppointment(AppointmentReminderSnapshot snapshot)
        {
            lock (_sync)
            {
                _appointments[(snapshot.BusinessId, snapshot.AppointmentId)] = snapshot;
            }
        }

        public Task<AppointmentReminderSnapshot?> GetAppointmentSnapshotAsync(
            Guid businessId,
            Guid appointmentId,
            CancellationToken cancellationToken = default)
        {
            lock (_sync)
            {
                _appointments.TryGetValue((businessId, appointmentId), out var snapshot);
                return Task.FromResult(snapshot);
            }
        }

        public Task<IReadOnlyList<ScheduledReminderRecord>> GetScheduledRemindersForAppointmentAsync(
            Guid businessId,
            Guid appointmentId,
            CancellationToken cancellationToken = default)
        {
            lock (_sync)
            {
                IReadOnlyList<ScheduledReminderRecord> records = _reminders
                    .Where(r =>
                        r.BusinessId == businessId &&
                        r.AppointmentId == appointmentId &&
                        r.Status == NotificationStatus.Scheduled)
                    .OrderBy(r => r.CreatedAtUtc)
                    .Select(r => new ScheduledReminderRecord(
                        r.Id,
                        r.BusinessId,
                        r.AppointmentId,
                        r.Recipient,
                        r.ScheduledAtUtc))
                    .ToList();
                return Task.FromResult(records);
            }
        }

        public Task CreateScheduledReminderAsync(
            Guid businessId,
            Guid appointmentId,
            Guid businessCustomerId,
            string recipient,
            DateTimeOffset scheduledAtUtc,
            DateTimeOffset createdAtUtc,
            CancellationToken cancellationToken = default)
        {
            lock (_sync)
            {
                _reminders.Add(new InMemoryReminderRow
                {
                    Id = Guid.NewGuid(),
                    BusinessId = businessId,
                    AppointmentId = appointmentId,
                    BusinessCustomerId = businessCustomerId,
                    Recipient = recipient,
                    Status = NotificationStatus.Scheduled,
                    ScheduledAtUtc = scheduledAtUtc,
                    CreatedAtUtc = createdAtUtc
                });
                return Task.CompletedTask;
            }
        }

        public Task UpdateScheduledReminderAsync(
            Guid notificationId,
            Guid businessCustomerId,
            string recipient,
            DateTimeOffset scheduledAtUtc,
            CancellationToken cancellationToken = default)
        {
            lock (_sync)
            {
                var row = _reminders.FirstOrDefault(r =>
                    r.Id == notificationId && r.Status == NotificationStatus.Scheduled);
                if (row is not null)
                {
                    row.BusinessCustomerId = businessCustomerId;
                    row.Recipient = recipient;
                    row.ScheduledAtUtc = scheduledAtUtc;
                }

                return Task.CompletedTask;
            }
        }

        public Task<int> CancelScheduledRemindersAsync(
            Guid businessId,
            Guid appointmentId,
            IReadOnlyCollection<Guid>? specificNotificationIds = null,
            CancellationToken cancellationToken = default)
        {
            lock (_sync)
            {
                var targets = _reminders.Where(r =>
                    r.BusinessId == businessId &&
                    r.AppointmentId == appointmentId &&
                    r.Status == NotificationStatus.Scheduled &&
                    (specificNotificationIds is null || specificNotificationIds.Contains(r.Id)))
                    .ToList();

                foreach (var target in targets)
                {
                    target.Status = NotificationStatus.Cancelled;
                }

                return Task.FromResult(targets.Count);
            }
        }

        public Task<IReadOnlyList<Guid>> GetDueScheduledReminderIdsAsync(
            DateTimeOffset dueAsOfUtc,
            int maxCount,
            CancellationToken cancellationToken = default)
        {
            lock (_sync)
            {
                IReadOnlyList<Guid> ids = _reminders
                    .Where(r => r.Status == NotificationStatus.Scheduled && r.ScheduledAtUtc <= dueAsOfUtc)
                    .OrderBy(r => r.ScheduledAtUtc)
                    .ThenBy(r => r.Id)
                    .Take(maxCount)
                    .Select(r => r.Id)
                    .ToList();
                return Task.FromResult(ids);
            }
        }

        public Task<bool> TryClaimScheduledReminderAsync(
            Guid notificationId,
            CancellationToken cancellationToken = default)
        {
            lock (_sync)
            {
                var row = _reminders.FirstOrDefault(r => r.Id == notificationId);
                if (row is null || row.Status != NotificationStatus.Scheduled)
                {
                    return Task.FromResult(false);
                }

                row.Status = NotificationStatus.Pending;
                return Task.FromResult(true);
            }
        }

        public Task<DueReminderContext?> GetClaimedReminderContextAsync(
            Guid notificationId,
            CancellationToken cancellationToken = default)
        {
            lock (_sync)
            {
                var row = _reminders.FirstOrDefault(r => r.Id == notificationId);
                if (row is null)
                {
                    return Task.FromResult<DueReminderContext?>(null);
                }

                _appointments.TryGetValue((row.BusinessId, row.AppointmentId), out var appointment);
                return Task.FromResult<DueReminderContext?>(new DueReminderContext(
                    NotificationId: row.Id,
                    BusinessId: row.BusinessId,
                    AppointmentId: row.AppointmentId,
                    StoredRecipient: row.Recipient,
                    ScheduledAtUtc: row.ScheduledAtUtc,
                    Appointment: appointment));
            }
        }

        public Task MarkReminderSentAsync(
            Guid notificationId,
            DateTimeOffset sentAtUtc,
            CancellationToken cancellationToken = default)
        {
            lock (_sync)
            {
                var row = _reminders.FirstOrDefault(r => r.Id == notificationId);
                if (row is not null)
                {
                    row.Status = NotificationStatus.Sent;
                    row.SentAtUtc = sentAtUtc;
                }

                return Task.CompletedTask;
            }
        }

        public Task MarkReminderFailedAsync(
            Guid notificationId,
            CancellationToken cancellationToken = default)
        {
            lock (_sync)
            {
                var row = _reminders.FirstOrDefault(r => r.Id == notificationId);
                if (row is not null)
                {
                    row.Status = NotificationStatus.Failed;
                    row.SentAtUtc = null;
                }

                return Task.CompletedTask;
            }
        }

        public Task MarkReminderCancelledAsync(
            Guid notificationId,
            CancellationToken cancellationToken = default)
        {
            lock (_sync)
            {
                var row = _reminders.FirstOrDefault(r => r.Id == notificationId);
                if (row is not null)
                {
                    row.Status = NotificationStatus.Cancelled;
                    row.SentAtUtc = null;
                }

                return Task.CompletedTask;
            }
        }
    }
}
