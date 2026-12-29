using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;

using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;
using OlgaxBook.Application.BusinessManagement.Settings.Contracts;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Events;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Modules.Booking.Commands;
using OlgaxBook.Domain.Modules.Booking.Entities;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.BusinessManagement.Entities;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;
using OlgaxBook.Infrastructure.Modules.Integrations.Email.Events;
using OlgaxBook.Infrastructure.Persistence;
using OlgaxBook.Infrastructure.Persistence.Identity;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Email.Events;

[Collection(PostgresTestCollection.Name)]
public sealed class AppointmentEmailEventHandlerTests
{
    private readonly PostgresTestFixture _fixture;

    public AppointmentEmailEventHandlerTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task AppointmentCreated_SendsConfirmationAndRecordsSentNotification()
    {
        await _fixture.ResetDatabaseAsync();

        var sender = new FakeEmailSender();

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var (businessId, appointmentId) = await SeedAppointmentAsync(db);

            var handler = new AppointmentCreatedEmailHandler(
                db,
                CreateSettingsReader(),
                sender,
                NullLogger<AppointmentCreatedEmailHandler>.Instance);

            await handler.HandleAsync(new AppointmentCreatedEvent(
                businessId,
                appointmentId,
                DateTimeOffset.UtcNow));

            var notification = await db.Notifications
                .AsNoTracking()
                .SingleAsync();

            Assert.Equal(NotificationType.AppointmentConfirmation, notification.NotificationType);
            Assert.Equal(NotificationStatus.Sent, notification.Status);
            Assert.NotNull(notification.SentAt);
        });

        Assert.Single(sender.Messages);
        Assert.Equal("customer@example.com", sender.Messages[0].To);
    }

    [Fact]
    public async Task AppointmentRescheduled_SendsEmailAndRecordsSentNotification()
    {
        await _fixture.ResetDatabaseAsync();

        var sender = new FakeEmailSender();

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var (businessId, appointmentId) = await SeedAppointmentAsync(db);

            var handler = new AppointmentRescheduledEmailHandler(
                db,
                CreateSettingsReader(),
                sender,
                NullLogger<AppointmentRescheduledEmailHandler>.Instance);

            var now = DateTimeOffset.UtcNow;

            await handler.HandleAsync(new AppointmentRescheduledEvent(
                businessId,
                appointmentId,
                now.AddDays(1),
                now.AddDays(2),
                now));

            var notification = await db.Notifications
                .AsNoTracking()
                .SingleAsync();

            Assert.Equal(NotificationType.AppointmentRescheduled, notification.NotificationType);
            Assert.Equal(NotificationStatus.Sent, notification.Status);
            Assert.NotNull(notification.SentAt);
        });

        Assert.Single(sender.Messages);
    }

    [Fact]
    public async Task AppointmentCancelled_SendsEmailAndRecordsSentNotification()
    {
        await _fixture.ResetDatabaseAsync();

        var sender = new FakeEmailSender();

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var (businessId, appointmentId) = await SeedAppointmentAsync(db);

            var handler = new AppointmentCancelledEmailHandler(
                db,
                CreateSettingsReader(),
                sender,
                NullLogger<AppointmentCancelledEmailHandler>.Instance);

            await handler.HandleAsync(new AppointmentCancelledEvent(
                businessId,
                appointmentId,
                "Customer requested cancellation",
                DateTimeOffset.UtcNow));

            var notification = await db.Notifications
                .AsNoTracking()
                .SingleAsync();

            Assert.Equal(NotificationType.AppointmentCancelled, notification.NotificationType);
            Assert.Equal(NotificationStatus.Sent, notification.Status);
            Assert.NotNull(notification.SentAt);
        });

        Assert.Single(sender.Messages);
    }

    [Fact]
    public async Task AppointmentCreated_WhenEmailFails_RecordsFailedNotification()
    {
        await _fixture.ResetDatabaseAsync();

        var sender = new FakeEmailSender
        {
            ShouldFail = true
        };

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var (businessId, appointmentId) = await SeedAppointmentAsync(db);

            var handler = new AppointmentCreatedEmailHandler(
                db,
                CreateSettingsReader(),
                sender,
                NullLogger<AppointmentCreatedEmailHandler>.Instance);

            await handler.HandleAsync(new AppointmentCreatedEvent(
                businessId,
                appointmentId,
                DateTimeOffset.UtcNow));

            var notification = await db.Notifications
                .AsNoTracking()
                .SingleAsync();

            Assert.Equal(NotificationStatus.Failed, notification.Status);
            Assert.Null(notification.SentAt);
        });

        Assert.Single(sender.Messages);
    }

    [Fact]
    public async Task AppointmentHandlers_WhenWalkInCustomerHasNoEmail_SkipCleanlyWithoutCreatingNotifications()
    {
        await _fixture.ResetDatabaseAsync();

        var sender = new FakeEmailSender();

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var (businessId, appointmentId) = await SeedAppointmentAsync(db, customerEmail: null);
            var settingsReader = CreateSettingsReader();
            var now = DateTimeOffset.UtcNow;

            await new AppointmentCreatedEmailHandler(
                    db,
                    settingsReader,
                    sender,
                    NullLogger<AppointmentCreatedEmailHandler>.Instance)
                .HandleAsync(new AppointmentCreatedEvent(businessId, appointmentId, now));

            await new AppointmentRescheduledEmailHandler(
                    db,
                    settingsReader,
                    sender,
                    NullLogger<AppointmentRescheduledEmailHandler>.Instance)
                .HandleAsync(new AppointmentRescheduledEvent(
                    businessId,
                    appointmentId,
                    now.AddDays(1),
                    now.AddDays(2),
                    now));

            await new AppointmentCancelledEmailHandler(
                    db,
                    settingsReader,
                    sender,
                    NullLogger<AppointmentCancelledEmailHandler>.Instance)
                .HandleAsync(new AppointmentCancelledEvent(businessId, appointmentId, null, now));

            Assert.Empty(await db.Notifications.AsNoTracking().ToListAsync());
        });

        Assert.Empty(sender.Messages);
    }

    [Fact]
    public async Task EmailHandlers_WhenM5F04TogglesDisabled_SkipCleanly()
    {
        await _fixture.ResetDatabaseAsync();

        var sender = new FakeEmailSender();
        var config = CreateConfiguration();

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var (businessId, appointmentId) = await SeedAppointmentAsync(db);
            var invitationId = await SeedInvitationAsync(db, businessId);
            var now = DateTimeOffset.UtcNow;

            // 1. Master EmailEnabled = false skips all 4 handlers
            var allDisabledReader = CreateSettingsReader(emailEnabled: false, sendConfirmationEmail: true);

            await new AppointmentCreatedEmailHandler(
                    db, allDisabledReader, sender, NullLogger<AppointmentCreatedEmailHandler>.Instance)
                .HandleAsync(new AppointmentCreatedEvent(businessId, appointmentId, now));

            await new AppointmentRescheduledEmailHandler(
                    db, allDisabledReader, sender, NullLogger<AppointmentRescheduledEmailHandler>.Instance)
                .HandleAsync(new AppointmentRescheduledEvent(businessId, appointmentId, now, now.AddHours(2), now));

            await new AppointmentCancelledEmailHandler(
                    db, allDisabledReader, sender, NullLogger<AppointmentCancelledEmailHandler>.Instance)
                .HandleAsync(new AppointmentCancelledEvent(businessId, appointmentId, "Closed", now));

            await new MemberInvitedEmailHandler(
                    db, allDisabledReader, sender, config, NullLogger<MemberInvitedEmailHandler>.Instance)
                .HandleAsync(new BusinessInvitationCreatedEvent(businessId, invitationId, "invitee@example.com", now));

            Assert.Empty(sender.Messages);
            Assert.Empty(await db.Notifications.AsNoTracking().ToListAsync());

            // 2. EmailEnabled = true, SendConfirmationEmail = false skips AppointmentCreated only
            var confirmationDisabledReader = CreateSettingsReader(emailEnabled: true, sendConfirmationEmail: false);

            await new AppointmentCreatedEmailHandler(
                    db, confirmationDisabledReader, sender, NullLogger<AppointmentCreatedEmailHandler>.Instance)
                .HandleAsync(new AppointmentCreatedEvent(businessId, appointmentId, now));

            Assert.Empty(sender.Messages);
            Assert.Empty(await db.Notifications.AsNoTracking().ToListAsync());
        });
    }

    [Fact]
    public async Task MemberInvited_SendsEmailWithoutLeakingTokenHashAndRecordsSentNotification()
    {
        await _fixture.ResetDatabaseAsync();

        var sender = new FakeEmailSender();
        var config = CreateConfiguration("https://app.olgaxbook.test");

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var (businessId, _) = await SeedAppointmentAsync(db);
            var invitationId = await SeedInvitationAsync(
                db,
                businessId,
                inviteeEmail: "stylist@example.com",
                tokenHash: "secret-sha256-token-hash-never-expose");

            var handler = new MemberInvitedEmailHandler(
                db,
                CreateSettingsReader(),
                sender,
                config,
                NullLogger<MemberInvitedEmailHandler>.Instance);

            await handler.HandleAsync(new BusinessInvitationCreatedEvent(
                businessId,
                invitationId,
                "stylist@example.com",
                DateTimeOffset.UtcNow));

            var notification = await db.Notifications
                .AsNoTracking()
                .SingleAsync();

            Assert.Equal(NotificationType.MemberInvitation, notification.NotificationType);
            Assert.Equal(NotificationStatus.Sent, notification.Status);
            Assert.Equal("stylist@example.com", notification.Recipient);
            Assert.NotNull(notification.SentAt);
        });

        var sentEmail = Assert.Single(sender.Messages);
        Assert.Equal("stylist@example.com", sentEmail.To);
        Assert.Contains("https://app.olgaxbook.test/invitations/accept", sentEmail.HtmlBody);
        Assert.DoesNotContain("secret-sha256-token-hash-never-expose", sentEmail.HtmlBody);
    }

    [Fact]
    public async Task MemberInvited_WhenEmailFails_RecordsFailedNotification()
    {
        await _fixture.ResetDatabaseAsync();

        var sender = new FakeEmailSender { ShouldFail = true };
        var config = CreateConfiguration();

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var (businessId, _) = await SeedAppointmentAsync(db);
            var invitationId = await SeedInvitationAsync(db, businessId);

            var handler = new MemberInvitedEmailHandler(
                db,
                CreateSettingsReader(),
                sender,
                config,
                NullLogger<MemberInvitedEmailHandler>.Instance);

            await handler.HandleAsync(new BusinessInvitationCreatedEvent(
                businessId,
                invitationId,
                "invitee@example.com",
                DateTimeOffset.UtcNow));

            var notification = await db.Notifications
                .AsNoTracking()
                .SingleAsync();

            Assert.Equal(NotificationType.MemberInvitation, notification.NotificationType);
            Assert.Equal(NotificationStatus.Failed, notification.Status);
            Assert.Null(notification.SentAt);
        });

        Assert.Single(sender.Messages);
    }

    [Fact]
    public async Task CreateAppointment_WhenSmtpFails_CommitsBookingAndRecordsFailedNotification()
    {
        await _fixture.ResetDatabaseAsync();

        var failingSender = new FakeEmailSender { ShouldFail = true };

        using var factory = _fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(failingSender);
            }));

        var (businessId, serviceId, staffId, startsAtUtc) = await SeedBookableWorkspaceAsync();

        BookingConfirmationResponse confirmation;
        using (var scope = factory.Services.CreateScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<ICreateAppointmentHandler>();
            confirmation = await handler.HandleAsync(new CreateAppointmentCommand(
                BusinessId: businessId,
                StartsAtUtc: startsAtUtc,
                Services: [new BookingServiceRequestItem(serviceId, staffId)],
                Customer: new BookingCustomerInput("Guest Customer", "guest@olgax.test", "+94771234567"),
                BookingSource: BookingSource.PublicBooking));
        }

        // Booking MUST remain committed in PostgreSQL despite SMTP throwing, with Notification.Status = Failed
        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var persistedAppointment = await db.Appointments
                .AsNoTracking()
                .Include(a => a.AppointmentServices)
                .SingleOrDefaultAsync(a => a.Id == confirmation.AppointmentId);

            Assert.NotNull(persistedAppointment);
            Assert.Single(persistedAppointment.AppointmentServices);

            var notification = await db.Notifications
                .AsNoTracking()
                .SingleAsync(n =>
                    n.AppointmentId == confirmation.AppointmentId &&
                    n.NotificationType == NotificationType.AppointmentConfirmation);

            Assert.Equal(NotificationType.AppointmentConfirmation, notification.NotificationType);
            Assert.Equal(NotificationStatus.Failed, notification.Status);
            Assert.Equal("guest@olgax.test", notification.Recipient);
            Assert.Null(notification.SentAt);
        });

        Assert.Single(failingSender.Messages);
    }

    [Fact]
    public async Task CreateAppointment_InternalWalkInWithoutEmail_CommitsBookingAndSkipsEmailCleanly()
    {
        await _fixture.ResetDatabaseAsync();

        var sender = new FakeEmailSender();

        using var factory = _fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(sender);
            }));

        var (businessId, serviceId, staffId, startsAtUtc) = await SeedBookableWorkspaceAsync();

        BookingConfirmationResponse confirmation;
        using (var scope = factory.Services.CreateScope())
        {
            var handler = scope.ServiceProvider.GetRequiredService<ICreateAppointmentHandler>();
            confirmation = await handler.HandleAsync(new CreateAppointmentCommand(
                BusinessId: businessId,
                StartsAtUtc: startsAtUtc,
                Services: [new BookingServiceRequestItem(serviceId, staffId)],
                Customer: new BookingCustomerInput("Walk-In Guest", null, "+94770001111"),
                BookingSource: BookingSource.InternalStaff));
        }

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var persistedAppointment = await db.Appointments
                .AsNoTracking()
                .SingleOrDefaultAsync(a => a.Id == confirmation.AppointmentId);

            Assert.NotNull(persistedAppointment);
            Assert.Empty(await db.Notifications.AsNoTracking().ToListAsync());
        });

        Assert.Empty(sender.Messages);
    }

    private async Task<(Guid BusinessId, Guid ServiceId, Guid StaffId, DateTimeOffset StartsAtUtc)> SeedBookableWorkspaceAsync()
    {
        return await _fixture.ExecuteDbContextAsync(async db =>
        {
            var now = DateTimeOffset.UtcNow;
            var targetDate = DateOnly.FromDateTime(now.UtcDateTime.Date.AddDays(3));
            var startsAtUtc = new DateTimeOffset(
                targetDate.Year,
                targetDate.Month,
                targetDate.Day,
                10,
                0,
                0,
                TimeSpan.Zero);

            var businessId = Guid.NewGuid();
            var serviceId = Guid.NewGuid();
            var staffId = Guid.NewGuid();

            var business = new Business
            {
                Id = businessId,
                Name = "Bookable Salon",
                Slug = $"bookable-salon-{businessId:N}"[..30],
                IsActive = true,
                TimeZone = "UTC",
                Currency = "LKR",
                CreatedAt = now,
                UpdatedAt = now
            };

            var operatingHours = new BusinessOperatingHours
            {
                Id = Guid.NewGuid(),
                BusinessId = businessId,
                DayOfWeek = targetDate.DayOfWeek,
                StartTime = new TimeOnly(9, 0),
                EndTime = new TimeOnly(17, 0),
                CreatedAt = now,
                UpdatedAt = now
            };

            var service = new Service
            {
                Id = serviceId,
                BusinessId = businessId,
                Name = "Standard Haircut",
                DurationMinutes = 30,
                Price = 2000m,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            };

            var staff = new StaffMember
            {
                Id = staffId,
                BusinessId = businessId,
                FullName = "Kasun Stylist",
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            };

            var staffService = new StaffService
            {
                BusinessId = businessId,
                StaffMemberId = staffId,
                ServiceId = serviceId,
                CreatedAt = now
            };

            var staffSchedule = new StaffSchedule
            {
                Id = Guid.NewGuid(),
                BusinessId = businessId,
                StaffMemberId = staffId,
                DayOfWeek = targetDate.DayOfWeek,
                StartTime = new TimeOnly(9, 0),
                EndTime = new TimeOnly(17, 0),
                CreatedAt = now,
                UpdatedAt = now
            };

            db.AddRange(business, operatingHours, service, staff, staffService, staffSchedule);
            await db.SaveChangesAsync();

            return (businessId, serviceId, staffId, startsAtUtc);
        });
    }

    private static async Task<(Guid BusinessId, Guid AppointmentId)> SeedAppointmentAsync(
        OlgaxBookDbContext db,
        string? customerEmail = "customer@example.com")
    {
        var now = DateTimeOffset.UtcNow;
        var businessId = Guid.NewGuid();
        var customerId = Guid.NewGuid();
        var appointmentId = Guid.NewGuid();
        var normalizedEmail = string.IsNullOrWhiteSpace(customerEmail)
            ? null
            : customerEmail.Trim().ToLowerInvariant();

        var business = new Business
        {
            Id = businessId,
            Name = "Test Business",
            Slug = $"test-business-{businessId:N}"[..30],
            TimeZone = "UTC",
            Currency = "USD",
            CreatedAt = now,
            UpdatedAt = now
        };

        var customer = new BusinessCustomer
        {
            Id = customerId,
            BusinessId = businessId,
            FullName = "Test Customer",
            Email = normalizedEmail is null ? null : customerEmail!.Trim(),
            NormalizedEmail = normalizedEmail,
            CreatedAt = now,
            UpdatedAt = now
        };

        var appointment = new Appointment
        {
            Id = appointmentId,
            BusinessId = businessId,
            BusinessCustomerId = customerId,
            StartAt = now.AddDays(1),
            EndAt = now.AddDays(1).AddHours(1),
            BookingSource = normalizedEmail is null
                ? BookingSource.InternalStaff
                : BookingSource.PublicBooking,
            Currency = "USD",
            TotalAmount = 50m,
            CreatedAt = now,
            UpdatedAt = now
        };

        db.AddRange(business, customer, appointment);
        await db.SaveChangesAsync();

        return (businessId, appointmentId);
    }

    private static async Task<Guid> SeedInvitationAsync(
        OlgaxBookDbContext db,
        Guid businessId,
        string inviteeEmail = "invitee@example.com",
        string tokenHash = "hashed-invitation-token")
    {
        var now = DateTimeOffset.UtcNow;
        var inviterId = Guid.NewGuid();
        var invitationId = Guid.NewGuid();
        var normalizedInvitee = inviteeEmail.Trim().ToLowerInvariant();

        var inviter = new ApplicationUser
        {
            Id = inviterId,
            UserName = $"owner-{inviterId:N}@example.com",
            NormalizedUserName = $"OWNER-{inviterId:N}@EXAMPLE.COM",
            Email = $"owner-{inviterId:N}@example.com",
            NormalizedEmail = $"OWNER-{inviterId:N}@EXAMPLE.COM",
            FullName = "Workspace Owner",
            SecurityStamp = Guid.NewGuid().ToString("N"),
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };

        var invitation = new BusinessInvitation
        {
            Id = invitationId,
            BusinessId = businessId,
            Email = inviteeEmail.Trim(),
            NormalizedEmail = normalizedInvitee,
            Role = BusinessRole.Staff,
            InvitedByUserId = inviterId,
            TokenHash = $"{tokenHash}-{invitationId:N}"[..Math.Min(128, tokenHash.Length + 33)],
            Status = BusinessInvitationStatus.Pending,
            ExpiresAt = now.AddDays(7),
            CreatedAt = now,
            UpdatedAt = now
        };

        db.AddRange(inviter, invitation);
        await db.SaveChangesAsync();

        return invitationId;
    }

    private static IConfiguration CreateConfiguration(string frontendBaseUrl = "http://localhost:5173")
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["App:FrontendBaseUrl"] = frontendBaseUrl
            })
            .Build();
    }

    private static IBusinessSettingsReader CreateSettingsReader(
        bool emailEnabled = true,
        bool sendConfirmationEmail = true)
    {
        return new FakeBusinessSettingsReader(emailEnabled, sendConfirmationEmail);
    }

    private sealed class FakeBusinessSettingsReader(
        bool emailEnabled,
        bool sendConfirmationEmail) : IBusinessSettingsReader
    {
        public Task<EffectiveBusinessSettings> GetEffectiveSettingsAsync(
            Guid businessId,
            CancellationToken cancellationToken = default)
        {
            var settings = new EffectiveBusinessSettings(
                new BookingPoliciesDto(
                    true, 0, 365, 15, 24, false),
                new NotificationPoliciesDto(
                    emailEnabled, sendConfirmationEmail, true, 24));

            return Task.FromResult(settings);
        }
    }

    private sealed class FakeEmailSender : IEmailSender
    {
        public List<EmailMessage> Messages { get; } = new();

        public bool ShouldFail { get; set; }

        public Task SendAsync(
            EmailMessage message,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Messages.Add(message);

            if (ShouldFail)
            {
                throw new InvalidOperationException("Simulated SMTP failure.");
            }

            return Task.CompletedTask;
        }
    }
}
