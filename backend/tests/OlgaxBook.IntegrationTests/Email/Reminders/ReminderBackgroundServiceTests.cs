using System.Collections.Concurrent;
using System.Diagnostics;

using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using OlgaxBook.Application.BusinessManagement.Settings.Contracts;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Events;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Modules.Integrations.Reminders;
using OlgaxBook.Domain.BusinessManagement;
using OlgaxBook.Domain.Modules.Booking.Entities;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.BusinessManagement.Entities;
using OlgaxBook.Domain.Modules.Integrations.Entities;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Email.Reminders;

/// <summary>
/// Real PostgreSQL 17 and ASP.NET Core <c>ReminderBackgroundService</c> integration tests
/// for scheduled appointment reminder queueing, reschedule/cancel synchronization, and
/// idempotent background dispatch (<c>M4-F02</c> / <c>T-M4F02-1</c>).
/// </summary>
[Collection(PostgresTestCollection.Name)]
public sealed class ReminderBackgroundServiceTests : IAsyncLifetime
{
    private readonly PostgresTestFixture _fixture;

    public ReminderBackgroundServiceTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task EventLifecycle_CreatedQueuesUtcReminder_RescheduledUpdatesScheduledAt_CancelledSuppressesReminder()
    {
        var sender = new CapturingEmailSender();
        using var factory = _fixture.Factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(sender);
            });
        });

        var nowUtc = DateTimeOffset.UtcNow;
        var initialStartUtc = nowUtc.AddHours(36);
        var (businessId, appointmentId) = await SeedAppointmentWithLeadHoursAsync(
            leadHours: 12,
            startAtUtc: initialStartUtc,
            status: AppointmentStatus.Confirmed);

        // 1. AppointmentCreatedEvent queues a Scheduled reminder at StartAtUtc - 12h
        using (var scope = factory.Services.CreateScope())
        {
            var publisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>();
            await publisher.PublishAsync(new AppointmentCreatedEvent(businessId, appointmentId, nowUtc));
        }

        Guid reminderId = Guid.Empty;
        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var reminder = await db.Notifications
                .AsNoTracking()
                .SingleAsync(n =>
                    n.AppointmentId == appointmentId &&
                    n.NotificationType == NotificationType.AppointmentReminder);

            reminderId = reminder.Id;
            Assert.Equal(NotificationStatus.Scheduled, reminder.Status);
            Assert.NotNull(reminder.ScheduledAt);
            Assert.Equal(
                initialStartUtc.AddHours(-12).ToUnixTimeSeconds(),
                reminder.ScheduledAt!.Value.ToUnixTimeSeconds());
        });

        // 2. Reschedule appointment to +60h -> updates existing Scheduled row's ScheduledAt in place
        var rescheduledStartUtc = nowUtc.AddHours(60);
        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var appointment = await db.Appointments.SingleAsync(a => a.Id == appointmentId);
            appointment.StartAt = rescheduledStartUtc;
            appointment.EndAt = rescheduledStartUtc.AddHours(1);
            await db.SaveChangesAsync();
        });

        using (var scope = factory.Services.CreateScope())
        {
            var publisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>();
            await publisher.PublishAsync(new AppointmentRescheduledEvent(
                businessId,
                appointmentId,
                initialStartUtc,
                rescheduledStartUtc,
                nowUtc.AddMinutes(5)));
        }

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var reminder = await db.Notifications
                .AsNoTracking()
                .SingleAsync(n =>
                    n.AppointmentId == appointmentId &&
                    n.NotificationType == NotificationType.AppointmentReminder);

            Assert.Equal(reminderId, reminder.Id);
            Assert.Equal(NotificationStatus.Scheduled, reminder.Status);
            Assert.Equal(
                rescheduledStartUtc.AddHours(-12).ToUnixTimeSeconds(),
                reminder.ScheduledAt!.Value.ToUnixTimeSeconds());
        });

        // 3. Cancel appointment -> marks Scheduled reminder Cancelled; dispatching past due time sends 0 reminder emails
        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var appointment = await db.Appointments.SingleAsync(a => a.Id == appointmentId);
            appointment.Status = AppointmentStatus.Cancelled;
            appointment.CancelledAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
        });

        sender.Messages.Clear();

        using (var scope = factory.Services.CreateScope())
        {
            var publisher = scope.ServiceProvider.GetRequiredService<IEventPublisher>();
            await publisher.PublishAsync(new AppointmentCancelledEvent(
                businessId,
                appointmentId,
                "Customer cancelled",
                nowUtc.AddMinutes(10)));

            var reminderService = scope.ServiceProvider.GetRequiredService<IReminderService>();
            var dispatchSummary = await reminderService.DispatchDueRemindersAsync(
                referenceUtcNow: rescheduledStartUtc);

            Assert.Equal(0, dispatchSummary.SentCount);
        }

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var reminder = await db.Notifications
                .AsNoTracking()
                .SingleAsync(n => n.Id == reminderId);

            Assert.Equal(NotificationStatus.Cancelled, reminder.Status);
            Assert.Null(reminder.SentAt);
        });

        Assert.DoesNotContain(
            sender.Messages,
            msg => string.Equals(msg.Subject, "Appointment reminder", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ReminderBackgroundService_PollsAndDispatchesDueReminderOnceForConfirmed_AndSkipsCancelledBooking()
    {
        var nowUtc = DateTimeOffset.UtcNow;

        // Seed due reminders BEFORE starting the fast-polling hosted service
        var (businessId, confirmedAppointmentId) = await SeedAppointmentWithLeadHoursAsync(
            leadHours: 24,
            startAtUtc: nowUtc.AddHours(4),
            status: AppointmentStatus.Confirmed,
            customerEmail: "confirmed-reminder@olgax.test");

        var (_, cancelledAppointmentId) = await SeedAppointmentInExistingBusinessAsync(
            businessId,
            startAtUtc: nowUtc.AddHours(4),
            status: AppointmentStatus.Cancelled,
            customerEmail: "cancelled-reminder@olgax.test");

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var confirmedAppt = await db.Appointments.AsNoTracking().SingleAsync(a => a.Id == confirmedAppointmentId);
            var cancelledAppt = await db.Appointments.AsNoTracking().SingleAsync(a => a.Id == cancelledAppointmentId);

            db.Notifications.AddRange(
                new Notification
                {
                    Id = Guid.NewGuid(),
                    BusinessId = businessId,
                    AppointmentId = confirmedAppointmentId,
                    BusinessCustomerId = confirmedAppt.BusinessCustomerId,
                    Channel = NotificationChannel.Email,
                    NotificationType = NotificationType.AppointmentReminder,
                    Status = NotificationStatus.Scheduled,
                    Recipient = "confirmed-reminder@olgax.test",
                    ScheduledAt = nowUtc.AddMinutes(-10),
                    CreatedAt = nowUtc.AddHours(-1)
                },
                new Notification
                {
                    Id = Guid.NewGuid(),
                    BusinessId = businessId,
                    AppointmentId = cancelledAppointmentId,
                    BusinessCustomerId = cancelledAppt.BusinessCustomerId,
                    Channel = NotificationChannel.Email,
                    NotificationType = NotificationType.AppointmentReminder,
                    Status = NotificationStatus.Scheduled,
                    Recipient = "cancelled-reminder@olgax.test",
                    ScheduledAt = nowUtc.AddMinutes(-10),
                    CreatedAt = nowUtc.AddHours(-1)
                });

            await db.SaveChangesAsync();
        });

        var sender = new CapturingEmailSender();
        using var workerFactory = _fixture.Factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Reminders:Enabled", "true");
            builder.UseSetting("Reminders:InitialDelaySeconds", "0.02");
            builder.UseSetting("Reminders:PollIntervalSeconds", "0.04");
            builder.UseSetting("Reminders:BatchSize", "25");

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(sender);
            });
        });

        // Boot host (starts ReminderBackgroundService)
        using var client = workerFactory.CreateClient();

        // Wait for ReminderBackgroundService to process due reminders and let extra ticks run to prove idempotency
        var sw = Stopwatch.StartNew();
        while (sender.Messages.IsEmpty && sw.Elapsed < TimeSpan.FromSeconds(5))
        {
            await Task.Delay(30);
        }

        // Allow at least 2 additional polling ticks to confirm the reminder is never sent twice
        await Task.Delay(120);

        var sentEmail = Assert.Single(sender.Messages);
        Assert.Equal("confirmed-reminder@olgax.test", sentEmail.To);
        Assert.Equal("Appointment reminder", sentEmail.Subject);

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var confirmedReminder = await db.Notifications
                .AsNoTracking()
                .SingleAsync(n => n.AppointmentId == confirmedAppointmentId);
            Assert.Equal(NotificationStatus.Sent, confirmedReminder.Status);
            Assert.NotNull(confirmedReminder.SentAt);

            var cancelledReminder = await db.Notifications
                .AsNoTracking()
                .SingleAsync(n => n.AppointmentId == cancelledAppointmentId);
            Assert.Equal(NotificationStatus.Cancelled, cancelledReminder.Status);
            Assert.Null(cancelledReminder.SentAt);
        });
    }

    [Fact]
    public async Task DispatchDueReminders_ConcurrentPostgresSweeps_AtomicClaimSendsExactlyOnce()
    {
        var sender = new CapturingEmailSender { DelayMs = 30 };
        using var factory = _fixture.Factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(sender);
            });
        });

        var nowUtc = DateTimeOffset.UtcNow;
        var (businessId, appointmentId) = await SeedAppointmentWithLeadHoursAsync(
            leadHours: 24,
            startAtUtc: nowUtc.AddHours(2), // ScheduledAt = nowUtc - 22h -> immediately due
            status: AppointmentStatus.Pending,
            customerEmail: "concurrent-reminder@olgax.test");

        using (var setupScope = factory.Services.CreateScope())
        {
            var reminderService = setupScope.ServiceProvider.GetRequiredService<IReminderService>();
            await reminderService.ScheduleOrUpdateReminderAsync(businessId, appointmentId);
        }

        var sweepTasks = Enumerable.Range(0, 4).Select(async _ =>
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var reminderService = scope.ServiceProvider.GetRequiredService<IReminderService>();
            return await reminderService.DispatchDueRemindersAsync();
        });

        var results = await Task.WhenAll(sweepTasks);

        Assert.Equal(1, results.Sum(r => r.SentCount));
        Assert.Single(sender.Messages);
    }

    private async Task<(Guid BusinessId, Guid AppointmentId)> SeedAppointmentWithLeadHoursAsync(
        int leadHours,
        DateTimeOffset startAtUtc,
        AppointmentStatus status,
        string customerEmail = "guest@olgax.test")
    {
        return await _fixture.ExecuteDbContextAsync(async db =>
        {
            var now = DateTimeOffset.UtcNow;
            var businessId = Guid.NewGuid();

            var business = new Business
            {
                Id = businessId,
                Name = "Colombo Reminder Spa",
                Slug = $"rem-spa-{businessId:N}"[..28],
                IsActive = true,
                TimeZone = "Asia/Colombo",
                Currency = "LKR",
                CreatedAt = now,
                UpdatedAt = now
            };

            var leadSetting = new BusinessSetting
            {
                Id = Guid.NewGuid(),
                BusinessId = businessId,
                SettingKey = BusinessSettingKeys.ReminderLeadHours,
                SettingValue = leadHours.ToString(),
                UpdatedAt = now
            };

            db.AddRange(business, leadSetting);
            await db.SaveChangesAsync();

            var appointmentId = await CreateSeededAppointmentRowAsync(
                db,
                businessId,
                startAtUtc,
                status,
                customerEmail);

            return (businessId, appointmentId);
        });
    }

    private async Task<(Guid BusinessId, Guid AppointmentId)> SeedAppointmentInExistingBusinessAsync(
        Guid businessId,
        DateTimeOffset startAtUtc,
        AppointmentStatus status,
        string customerEmail)
    {
        return await _fixture.ExecuteDbContextAsync(async db =>
        {
            var appointmentId = await CreateSeededAppointmentRowAsync(
                db,
                businessId,
                startAtUtc,
                status,
                customerEmail);

            return (businessId, appointmentId);
        });
    }

    private static async Task<Guid> CreateSeededAppointmentRowAsync(
        OlgaxBook.Infrastructure.Persistence.OlgaxBookDbContext db,
        Guid businessId,
        DateTimeOffset startAtUtc,
        AppointmentStatus status,
        string customerEmail)
    {
        var now = DateTimeOffset.UtcNow;
        var customerId = Guid.NewGuid();
        var serviceId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var appointmentId = Guid.NewGuid();
        var normalized = customerEmail.Trim().ToLowerInvariant();

        var customer = new BusinessCustomer
        {
            Id = customerId,
            BusinessId = businessId,
            FullName = "Kasun Guest",
            Email = customerEmail.Trim(),
            NormalizedEmail = normalized,
            CreatedAt = now,
            UpdatedAt = now
        };

        var service = new Service
        {
            Id = serviceId,
            BusinessId = businessId,
            Name = $"Aromatherapy Session {serviceId:N}",
            DurationMinutes = 60,
            Price = 4500m,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };

        var staff = new StaffMember
        {
            Id = staffId,
            BusinessId = businessId,
            FullName = $"Nadia Therapist {staffId:N}",
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };

        var appointment = new Appointment
        {
            Id = appointmentId,
            BusinessId = businessId,
            BusinessCustomerId = customerId,
            StartAt = startAtUtc,
            EndAt = startAtUtc.AddHours(1),
            Status = status,
            CancelledAt = status == AppointmentStatus.Cancelled ? now : null,
            BookingSource = BookingSource.PublicBooking,
            Currency = "LKR",
            TotalAmount = 4500m,
            CreatedAt = now,
            UpdatedAt = now
        };

        var appointmentService = new AppointmentService
        {
            Id = Guid.NewGuid(),
            BusinessId = businessId,
            AppointmentId = appointmentId,
            ServiceId = serviceId,
            StaffMemberId = staffId,
            SequenceOrder = 1,
            ServiceNameSnapshot = service.Name,
            DurationMinutesSnapshot = 60,
            UnitPriceSnapshot = 4500m,
            StartAt = startAtUtc,
            EndAt = startAtUtc.AddHours(1)
        };

        db.AddRange(customer, service, staff, appointment, appointmentService);
        await db.SaveChangesAsync();
        return appointmentId;
    }

    private sealed class CapturingEmailSender : IEmailSender
    {
        public ConcurrentQueue<EmailMessage> Messages { get; } = new();

        public int DelayMs { get; set; }

        public async Task SendAsync(
            EmailMessage message,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (DelayMs > 0)
            {
                await Task.Delay(DelayMs, cancellationToken);
            }

            Messages.Enqueue(message);
        }
    }
}
