using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Modules.Integrations.Notifications;
using OlgaxBook.Application.Modules.Platform.Auth;
using OlgaxBook.Application.Modules.Platform.Businesses;
using OlgaxBook.Domain.Modules.Booking.Entities;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Integrations.Entities;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Domain.Modules.Platform.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.Domain.Modules.ResourceManagement.Entities;
using OlgaxBook.IntegrationTests.Infrastructure;

namespace OlgaxBook.IntegrationTests.Modules.Integrations;

/// <summary>
/// Real PostgreSQL HTTP integration tests for <c>GET /api/v1/businesses/{businessId}/notifications</c>
/// and <c>POST /api/v1/businesses/{businessId}/notifications/{notificationId}/resend</c>
/// (<c>M4-F03</c> / <c>T-M4F03-1</c>).
/// </summary>
[Collection(PostgresTestCollection.Name)]
public sealed class NotificationsEndpointTests : IAsyncLifetime
{
    private static readonly JsonSerializerOptions ApiJsonOptions = CreateApiJsonOptions();

    private readonly PostgresTestFixture _fixture;

    public NotificationsEndpointTests(PostgresTestFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync() => _fixture.ResetDatabaseAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task ListAndResend_EnforcesPaginationFilteringQ19ResendRulesAndNeverExposesStackTraces()
    {
        var sender = new ControllableEmailSender();
        using var factory = _fixture.Factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(sender);
            });
        });

        var (ownerClient, _) = await CreateAuthenticatedUserClientAsync(factory, "notif-owner@olgax.test");
        sender.SentMessages.Clear(); // Ignore the registration verification email; this test asserts notification resends only
        var business = await CreateBusinessAsync(ownerClient, "Colombo Notification Spa", "colombo-notif-spa");

        var (apptA, _) = await SeedAppointmentWithStaffAsync(business.Id, "kasun@olgax.test");
        var (apptB, _) = await SeedAppointmentWithStaffAsync(business.Id, "nadia@olgax.test");

        var nowUtc = DateTimeOffset.UtcNow;
        var sentId = Guid.NewGuid();
        var scheduledId = Guid.NewGuid();
        var cancelledId = Guid.NewGuid();
        var failedId = Guid.NewGuid();

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            db.Notifications.AddRange(
                new Notification
                {
                    Id = sentId,
                    BusinessId = business.Id,
                    AppointmentId = apptA,
                    Channel = NotificationChannel.Email,
                    NotificationType = NotificationType.AppointmentConfirmation,
                    Status = NotificationStatus.Sent,
                    Recipient = "kasun@olgax.test",
                    SentAt = nowUtc.AddMinutes(-30),
                    CreatedAt = nowUtc.AddMinutes(-31)
                },
                new Notification
                {
                    Id = scheduledId,
                    BusinessId = business.Id,
                    AppointmentId = apptA,
                    Channel = NotificationChannel.Email,
                    NotificationType = NotificationType.AppointmentReminder,
                    Status = NotificationStatus.Scheduled,
                    Recipient = "kasun@olgax.test",
                    ScheduledAt = nowUtc.AddHours(12),
                    CreatedAt = nowUtc.AddMinutes(-20)
                },
                new Notification
                {
                    Id = cancelledId,
                    BusinessId = business.Id,
                    AppointmentId = apptB,
                    Channel = NotificationChannel.Email,
                    NotificationType = NotificationType.AppointmentReminder,
                    Status = NotificationStatus.Cancelled,
                    Recipient = "nadia@olgax.test",
                    ScheduledAt = nowUtc.AddHours(6),
                    CreatedAt = nowUtc.AddMinutes(-10)
                },
                new Notification
                {
                    Id = failedId,
                    BusinessId = business.Id,
                    AppointmentId = apptB,
                    Channel = NotificationChannel.Email,
                    NotificationType = NotificationType.AppointmentRescheduled,
                    Status = NotificationStatus.Failed,
                    Recipient = "nadia@olgax.test",
                    CreatedAt = nowUtc.AddMinutes(-5)
                });

            await db.SaveChangesAsync();
        });

        // 1. Paginated list & filters
        var allPage = await ownerClient.GetFromJsonAsync<PagedResponse<NotificationResponse>>(
            $"/api/v1/businesses/{business.Id}/notifications?page=1&pageSize=2",
            ApiJsonOptions);
        Assert.NotNull(allPage);
        Assert.Equal(4, allPage.TotalCount);
        Assert.Equal(2, allPage.TotalPages);
        Assert.Equal(2, allPage.Items.Count);
        Assert.Equal(failedId, allPage.Items[0].Id); // newest first

        var failedFilterPage = await ownerClient.GetFromJsonAsync<PagedResponse<NotificationResponse>>(
            $"/api/v1/businesses/{business.Id}/notifications?status=failed&notificationType=appointmentRescheduled&appointmentId={apptB}",
            ApiJsonOptions);
        Assert.NotNull(failedFilterPage);
        var failedItem = Assert.Single(failedFilterPage.Items);
        Assert.Equal(failedId, failedItem.Id);
        Assert.True(failedItem.CanResend);

        // 2. Resending Sent, Scheduled, or Cancelled returns 409 Conflict
        foreach (var nonResendableId in new[] { sentId, scheduledId, cancelledId })
        {
            var conflictResp = await ownerClient.PostAsync(
                $"/api/v1/businesses/{business.Id}/notifications/{nonResendableId}/resend",
                content: null);
            Assert.Equal(HttpStatusCode.Conflict, conflictResp.StatusCode);
            using var doc = JsonDocument.Parse(await conflictResp.Content.ReadAsStringAsync());
            Assert.Equal(
                NotificationService.NotificationNotResendableCode,
                doc.RootElement.GetProperty("code").GetString());
        }
        Assert.Empty(sender.SentMessages);

        // 3. Resending Failed while SMTP throws -> retains existing row as Failed, 0 raw provider stack trace exposed
        sender.ShouldThrow = true;
        var failedAttemptResp = await ownerClient.PostAsync(
            $"/api/v1/businesses/{business.Id}/notifications/{failedId}/resend",
            content: null);
        Assert.Equal(HttpStatusCode.OK, failedAttemptResp.StatusCode);
        var rawFailedAttemptBody = await failedAttemptResp.Content.ReadAsStringAsync();
        Assert.DoesNotContain("SecretSmtpPassword", rawFailedAttemptBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("StackTrace", rawFailedAttemptBody, StringComparison.OrdinalIgnoreCase);

        var stillFailed = JsonSerializer.Deserialize<NotificationResponse>(rawFailedAttemptBody, ApiJsonOptions);
        Assert.NotNull(stillFailed);
        Assert.Equal(NotificationStatus.Failed, stillFailed.Status);
        Assert.Null(stillFailed.SentAtUtc);

        // 4. Resending Failed once SMTP recovers -> updates the SAME notification row to Sent (no duplicate row)
        sender.ShouldThrow = false;
        var recoveredResp = await ownerClient.PostAsync(
            $"/api/v1/businesses/{business.Id}/notifications/{failedId}/resend",
            content: null);
        Assert.Equal(HttpStatusCode.OK, recoveredResp.StatusCode);
        var resent = await recoveredResp.Content.ReadFromJsonAsync<NotificationResponse>(ApiJsonOptions);
        Assert.NotNull(resent);
        Assert.Equal(failedId, resent.Id);
        Assert.Equal(NotificationStatus.Sent, resent.Status);
        Assert.NotNull(resent.SentAtUtc);
        Assert.False(resent.CanResend);
        Assert.Single(sender.SentMessages);
        Assert.Equal("nadia@olgax.test", sender.SentMessages.Single().To);

        // Subsequent resend on now-Sent notification returns 409 Conflict
        var repeatResend = await ownerClient.PostAsync(
            $"/api/v1/businesses/{business.Id}/notifications/{failedId}/resend",
            content: null);
        Assert.Equal(HttpStatusCode.Conflict, repeatResend.StatusCode);

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var count = await db.Notifications.CountAsync(n => n.BusinessId == business.Id);
            Assert.Equal(4, count); // Q19: retains existing notifications rows without creating attempt duplicates
        });
    }

    [Fact]
    public async Task NotificationsEndpoints_EnforceD2StaffScopingAndD8CrossBusinessIsolation()
    {
        var (ownerAClient, _) = await CreateAuthenticatedUserClientAsync(_fixture.Factory, "notif-ownera@olgax.test");
        var (ownerBClient, _) = await CreateAuthenticatedUserClientAsync(_fixture.Factory, "notif-ownerb@olgax.test");
        var (staffClient, staffUserId) = await CreateAuthenticatedUserClientAsync(_fixture.Factory, "notif-staff@olgax.test");
        using var anonClient = _fixture.Factory.CreateClient();

        var businessA = await CreateBusinessAsync(ownerAClient, "Notif Biz A", "notif-biz-a");
        var businessB = await CreateBusinessAsync(ownerBClient, "Notif Biz B", "notif-biz-b");

        await AddMembershipAsync(businessA.Id, staffUserId, BusinessRole.Staff);

        var (ownApptA, _) = await SeedAppointmentWithStaffAsync(
            businessA.Id,
            "own-guest@olgax.test",
            linkedStaffUserId: staffUserId);
        var (otherApptA, _) = await SeedAppointmentWithStaffAsync(
            businessA.Id,
            "other-guest@olgax.test");
        var (apptB, _) = await SeedAppointmentWithStaffAsync(
            businessB.Id,
            "bizb-guest@olgax.test");

        var ownNotifId = Guid.NewGuid();
        var otherNotifId = Guid.NewGuid();
        var bizBNotifId = Guid.NewGuid();

        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var now = DateTimeOffset.UtcNow;
            db.Notifications.AddRange(
                new Notification
                {
                    Id = ownNotifId,
                    BusinessId = businessA.Id,
                    AppointmentId = ownApptA,
                    Channel = NotificationChannel.Email,
                    NotificationType = NotificationType.AppointmentConfirmation,
                    Status = NotificationStatus.Failed,
                    Recipient = "own-guest@olgax.test",
                    CreatedAt = now
                },
                new Notification
                {
                    Id = otherNotifId,
                    BusinessId = businessA.Id,
                    AppointmentId = otherApptA,
                    Channel = NotificationChannel.Email,
                    NotificationType = NotificationType.AppointmentConfirmation,
                    Status = NotificationStatus.Failed,
                    Recipient = "other-guest@olgax.test",
                    CreatedAt = now
                },
                new Notification
                {
                    Id = bizBNotifId,
                    BusinessId = businessB.Id,
                    AppointmentId = apptB,
                    Channel = NotificationChannel.Email,
                    NotificationType = NotificationType.AppointmentConfirmation,
                    Status = NotificationStatus.Failed,
                    Recipient = "bizb-guest@olgax.test",
                    CreatedAt = now
                });

            await db.SaveChangesAsync();
        });

        // 1. Anonymous -> 401
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonClient.GetAsync($"/api/v1/businesses/{businessA.Id}/notifications")).StatusCode);

        // 2. Non-member -> 403
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await ownerBClient.GetAsync($"/api/v1/businesses/{businessA.Id}/notifications")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await ownerBClient.PostAsync($"/api/v1/businesses/{businessA.Id}/notifications/{ownNotifId}/resend", null)).StatusCode);

        // 3. Cross-business NotificationId -> 404 Not Found (D8)
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await ownerAClient.PostAsync($"/api/v1/businesses/{businessA.Id}/notifications/{bizBNotifId}/resend", null)).StatusCode);

        // 4. Staff in Business A -> sees ONLY notifications for their assigned appointments, and gets 403 resending colleague's appointment
        var staffPage = await staffClient.GetFromJsonAsync<PagedResponse<NotificationResponse>>(
            $"/api/v1/businesses/{businessA.Id}/notifications",
            ApiJsonOptions);
        Assert.NotNull(staffPage);
        var visibleToStaff = Assert.Single(staffPage.Items);
        Assert.Equal(ownNotifId, visibleToStaff.Id);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await staffClient.PostAsync($"/api/v1/businesses/{businessA.Id}/notifications/{otherNotifId}/resend", null)).StatusCode);
    }

    private sealed class ControllableEmailSender : IEmailSender
    {
        public ConcurrentQueue<EmailMessage> SentMessages { get; } = new();

        public bool ShouldThrow { get; set; }

        public Task SendAsync(
            EmailMessage message,
            CancellationToken cancellationToken = default)
        {
            if (ShouldThrow)
            {
                throw new InvalidOperationException("SMTP AUTH failed: SecretSmtpPassword123 at mail.internal:587");
            }

            SentMessages.Enqueue(message);
            return Task.CompletedTask;
        }
    }

    private async Task AddMembershipAsync(Guid businessId, Guid userId, BusinessRole role)
    {
        await _fixture.ExecuteDbContextAsync(async db =>
        {
            var now = DateTimeOffset.UtcNow;
            db.BusinessMemberships.Add(new BusinessMembership
            {
                Id = Guid.NewGuid(),
                BusinessId = businessId,
                UserId = userId,
                Role = role,
                Status = BusinessMembershipStatus.Active,
                JoinedAt = now,
                CreatedAt = now,
                UpdatedAt = now
            });
            await db.SaveChangesAsync();
        });
    }

    private async Task<(Guid AppointmentId, Guid StaffMemberId)> SeedAppointmentWithStaffAsync(
        Guid businessId,
        string customerEmail,
        Guid? linkedStaffUserId = null)
    {
        return await _fixture.ExecuteDbContextAsync(async db =>
        {
            var now = DateTimeOffset.UtcNow;
            var customerId = Guid.NewGuid();
            var serviceId = Guid.NewGuid();
            var staffId = Guid.NewGuid();
            var appointmentId = Guid.NewGuid();
            var startAt = now.AddDays(2);
            var endAt = startAt.AddMinutes(45);
            var normalizedEmail = customerEmail.Trim().ToLowerInvariant();

            var customer = new BusinessCustomer
            {
                Id = customerId,
                BusinessId = businessId,
                FullName = "Kasun Guest",
                Email = customerEmail.Trim(),
                NormalizedEmail = normalizedEmail,
                CreatedAt = now,
                UpdatedAt = now
            };

            var service = new Service
            {
                Id = serviceId,
                BusinessId = businessId,
                Name = $"Hair Styling {serviceId:N}",
                DurationMinutes = 45,
                Price = 3000m,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            };

            var staff = new StaffMember
            {
                Id = staffId,
                BusinessId = businessId,
                UserId = linkedStaffUserId,
                FullName = $"Assigned Specialist {staffId:N}",
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            };

            var appointment = new Appointment
            {
                Id = appointmentId,
                BusinessId = businessId,
                BusinessCustomerId = customerId,
                StartAt = startAt,
                EndAt = endAt,
                Status = AppointmentStatus.Confirmed,
                BookingSource = BookingSource.PublicBooking,
                Currency = "LKR",
                TotalAmount = 3000m,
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
                DurationMinutesSnapshot = 45,
                UnitPriceSnapshot = 3000m,
                StartAt = startAt,
                EndAt = endAt
            };

            db.AddRange(customer, service, staff, appointment, appointmentService);
            await db.SaveChangesAsync();
            return (appointmentId, staffId);
        });
    }

    private static async Task<(HttpClient Client, Guid UserId)> CreateAuthenticatedUserClientAsync(
        Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory,
        string email)
    {
        using var anonClient = factory.CreateClient();

        var registerResponse = await anonClient.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterUserRequest("Test User", email, "Password123"));
        Assert.Equal(HttpStatusCode.Created, registerResponse.StatusCode);

        var user = await registerResponse.Content.ReadFromJsonAsync<UserResponse>(ApiJsonOptions);
        Assert.NotNull(user);

        var authedClient = factory.CreateClient();
        authedClient.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue(
                "Bearer",
                TestAuthHelper.CreateBearerToken(user.Id, user.Email));
        return (authedClient, user.Id);
    }

    private static async Task<BusinessResponse> CreateBusinessAsync(
        HttpClient client,
        string name,
        string slug)
    {
        var response = await client.PostAsJsonAsync(
            "/api/v1/businesses",
            new CreateBusinessRequest(name, slug, "Asia/Colombo", "LKR"));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var business = await response.Content.ReadFromJsonAsync<BusinessResponse>(ApiJsonOptions);
        Assert.NotNull(business);
        return business;
    }

    private static JsonSerializerOptions CreateApiJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        return options;
    }
}
