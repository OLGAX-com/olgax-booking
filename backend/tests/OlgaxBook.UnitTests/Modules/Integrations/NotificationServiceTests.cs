using System.Text.Json;
using System.Text.Json.Serialization;

using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Modules.Integrations.Notifications;
using OlgaxBook.Domain.Modules.Integrations.Enums;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.UnitTests.Modules.Integrations;

/// <summary>
/// Unit tests for <see cref="NotificationService"/> (<c>M4-F03</c> / <c>T-M4F03-1</c>),
/// verifying <c>D2</c> role/assigned-staff scoping, <c>D8</c> tenant isolation, <c>SF-05</c>
/// query/sort validation, <c>Q19</c> <c>Failed</c>-only resend (<c>409</c> on <c>Sent</c>/<c>Scheduled</c>/<c>Cancelled</c>),
/// and zero leakage of raw SMTP/provider error stack traces.
/// </summary>
public sealed class NotificationServiceTests
{
    private static readonly Guid BusinessId = Guid.NewGuid();
    private static readonly Guid ActorUserId = Guid.NewGuid();

    [Fact]
    public async Task ListAsync_WithInvalidQueryParameters_ThrowsValidationException()
    {
        var harness = CreateHarness(role: BusinessRole.Owner);

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            harness.Service.ListAsync(
                BusinessId,
                new ListNotificationsQuery
                {
                    Page = 0,
                    PageSize = 250,
                    SortBy = "rawErrorMessage",
                    Status = "unknownStatus",
                    NotificationType = "smsBlast",
                    AppointmentId = Guid.Empty
                }));

        Assert.True(ex.Errors.ContainsKey("page"));
        Assert.True(ex.Errors.ContainsKey("pageSize"));
        Assert.True(ex.Errors.ContainsKey("sortBy"));
        Assert.True(ex.Errors.ContainsKey("status"));
        Assert.True(ex.Errors.ContainsKey("notificationType"));
        Assert.True(ex.Errors.ContainsKey("appointmentId"));
    }

    [Fact]
    public async Task ListAsync_StaffCaller_ScopesStrictlyToAssignedStaffAppointmentsPerD2()
    {
        var linkedStaffId = Guid.NewGuid();
        var harness = CreateHarness(role: BusinessRole.Staff, linkedStaffMemberId: linkedStaffId);

        await harness.Service.ListAsync(
            BusinessId,
            new ListNotificationsQuery
            {
                Status = "failed",
                NotificationType = "appointmentConfirmation",
                Search = "  guest@olgax.test  "
            });

        Assert.NotNull(harness.Store.LastFilter);
        Assert.True(harness.Store.LastFilter!.RequireAssignedStaffScope);
        Assert.Equal(linkedStaffId, harness.Store.LastFilter.RestrictToAssignedStaffMemberId);
        Assert.Equal(NotificationStatus.Failed, harness.Store.LastFilter.Status);
        Assert.Equal(NotificationType.AppointmentConfirmation, harness.Store.LastFilter.NotificationType);
        Assert.Equal("guest@olgax.test", harness.Store.LastFilter.RecipientSearch);

        // Unlinked Staff user receives empty page without querying unassigned notifications
        var unlinkedHarness = CreateHarness(role: BusinessRole.Staff, linkedStaffMemberId: null);
        var emptyPage = await unlinkedHarness.Service.ListAsync(BusinessId, new ListNotificationsQuery());
        Assert.Empty(emptyPage.Items);
        Assert.Equal(0, emptyPage.TotalCount);
        Assert.Null(unlinkedHarness.Store.LastFilter);
    }

    [Theory]
    [InlineData(NotificationStatus.Sent)]
    [InlineData(NotificationStatus.Scheduled)]
    [InlineData(NotificationStatus.Pending)]
    [InlineData(NotificationStatus.Cancelled)]
    public async Task ResendAsync_WhenNotificationIsNotFailed_ThrowsConflictException409(
        NotificationStatus nonFailedStatus)
    {
        var notificationId = Guid.NewGuid();
        var harness = CreateHarness(role: BusinessRole.Owner);
        harness.Store.SeedContext(CreateResendContext(
            notificationId,
            nonFailedStatus,
            NotificationType.AppointmentConfirmation));

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            harness.Service.ResendAsync(BusinessId, notificationId));

        Assert.Equal(NotificationService.NotificationNotResendableCode, ex.ErrorCode);
        Assert.Empty(harness.EmailSender.SentMessages);
    }

    [Fact]
    public async Task ResendAsync_WhenMissingOrCrossBusiness_ThrowsNotFoundException404PerD8()
    {
        var harness = CreateHarness(role: BusinessRole.Admin);

        var ex = await Assert.ThrowsAsync<NotFoundException>(() =>
            harness.Service.ResendAsync(BusinessId, Guid.NewGuid()));

        Assert.Equal(NotificationService.NotificationNotFoundCode, ex.ErrorCode);
    }

    [Fact]
    public async Task ResendAsync_StaffCaller_RejectsUnassignedAppointmentOrInvitationWith403()
    {
        var staffId = Guid.NewGuid();
        var otherStaffId = Guid.NewGuid();
        var harness = CreateHarness(role: BusinessRole.Staff, linkedStaffMemberId: staffId);

        var unassignedNotificationId = Guid.NewGuid();
        harness.Store.SeedContext(CreateResendContext(
            unassignedNotificationId,
            NotificationStatus.Failed,
            NotificationType.AppointmentConfirmation,
            assignedStaffId: otherStaffId));

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            harness.Service.ResendAsync(BusinessId, unassignedNotificationId));

        var invitationNotificationId = Guid.NewGuid();
        harness.Store.SeedContext(CreateResendContext(
            invitationNotificationId,
            NotificationStatus.Failed,
            NotificationType.MemberInvitation,
            includeAppointment: false));

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            harness.Service.ResendAsync(BusinessId, invitationNotificationId));

        // Own assigned appointment -> permitted!
        var ownNotificationId = Guid.NewGuid();
        harness.Store.SeedContext(CreateResendContext(
            ownNotificationId,
            NotificationStatus.Failed,
            NotificationType.AppointmentReminder,
            assignedStaffId: staffId));

        var resent = await harness.Service.ResendAsync(BusinessId, ownNotificationId);
        Assert.Equal(NotificationStatus.Sent, resent.Status);
        Assert.False(resent.CanResend);
        Assert.Single(harness.EmailSender.SentMessages);
    }

    [Theory]
    [InlineData(NotificationType.AppointmentConfirmation, "Appointment confirmed")]
    [InlineData(NotificationType.AppointmentRescheduled, "Appointment rescheduled")]
    [InlineData(NotificationType.AppointmentCancelled, "Appointment cancelled")]
    [InlineData(NotificationType.AppointmentReminder, "Appointment reminder")]
    [InlineData(NotificationType.MemberInvitation, "Invitation to join Colombo Salon")]
    public async Task ResendAsync_OnFailedNotification_TransitionsFailedToPendingToSentOnExistingRow(
        NotificationType notificationType,
        string expectedSubject)
    {
        var notificationId = Guid.NewGuid();
        var harness = CreateHarness(role: BusinessRole.Owner);
        harness.Store.SeedContext(CreateResendContext(
            notificationId,
            NotificationStatus.Failed,
            notificationType,
            includeAppointment: notificationType != NotificationType.MemberInvitation));

        var updated = await harness.Service.ResendAsync(BusinessId, notificationId);

        Assert.Equal(notificationId, updated.Id);
        Assert.Equal(NotificationStatus.Sent, updated.Status);
        Assert.NotNull(updated.SentAtUtc);
        Assert.False(updated.CanResend);
        Assert.Contains(notificationId, harness.Store.ClaimedIds);

        var sentEmail = Assert.Single(harness.EmailSender.SentMessages);
        Assert.Equal("customer@olgax.test", sentEmail.To);
        Assert.Equal(expectedSubject, sentEmail.Subject);

        if (notificationType != NotificationType.MemberInvitation)
        {
            // 04:00 UTC -> 09:30 Asia/Colombo
            Assert.Contains("09:30", sentEmail.HtmlBody, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task ResendAsync_WhenSmtpThrowsProviderException_RestoresFailedStatusAndNeverExposesStackTrace()
    {
        var notificationId = Guid.NewGuid();
        var harness = CreateHarness(role: BusinessRole.Admin);
        harness.Store.SeedContext(CreateResendContext(
            notificationId,
            NotificationStatus.Failed,
            NotificationType.AppointmentConfirmation));

        harness.EmailSender.FailureException = new InvalidOperationException(
            "SmtpException: 535 Authentication credentials invalid for smtp-secret-key at 10.0.4.12:587\n   at InternalSmtpDriver.Connect()");

        var result = await harness.Service.ResendAsync(BusinessId, notificationId);

        Assert.Equal(notificationId, result.Id);
        Assert.Equal(NotificationStatus.Failed, result.Status);
        Assert.Null(result.SentAtUtc);
        Assert.True(result.CanResend);

        var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        jsonOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false));
        var serialized = JsonSerializer.Serialize(result, jsonOptions);

        Assert.DoesNotContain("SmtpException", serialized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("smtp-secret-key", serialized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("InternalSmtpDriver", serialized, StringComparison.OrdinalIgnoreCase);
    }

    private static NotificationResendContext CreateResendContext(
        Guid notificationId,
        NotificationStatus status,
        NotificationType type,
        Guid? assignedStaffId = null,
        bool includeAppointment = true)
    {
        var startAtUtc = new DateTimeOffset(2026, 12, 30, 4, 0, 0, TimeSpan.Zero); // 09:30 Asia/Colombo
        var appointmentId = includeAppointment ? Guid.NewGuid() : (Guid?)null;

        var appointment = includeAppointment
            ? new NotificationAppointmentContext(
                AppointmentId: appointmentId!.Value,
                CustomerFullName: "Nimal Guest",
                StartAtUtc: startAtUtc,
                EndAtUtc: startAtUtc.AddMinutes(45),
                ServiceNames: ["Classic Cut"],
                AssignedStaffMemberIds: [assignedStaffId ?? Guid.NewGuid()])
            : null;

        var invitation = type == NotificationType.MemberInvitation
            ? new NotificationInvitationContext(
                InvitationId: Guid.NewGuid(),
                Role: BusinessRole.Staff,
                ExpiresAtUtc: startAtUtc.AddDays(7))
            : null;

        return new NotificationResendContext(
            Id: notificationId,
            BusinessId: BusinessId,
            AppointmentId: appointmentId,
            BusinessCustomerId: includeAppointment ? Guid.NewGuid() : null,
            Channel: NotificationChannel.Email,
            NotificationType: type,
            Status: status,
            Recipient: "customer@olgax.test",
            ScheduledAtUtc: type == NotificationType.AppointmentReminder ? startAtUtc.AddHours(-24) : null,
            SentAtUtc: status == NotificationStatus.Sent ? startAtUtc.AddDays(-1) : null,
            CreatedAtUtc: startAtUtc.AddDays(-2),
            BusinessName: "Colombo Salon",
            BusinessTimeZoneId: "Asia/Colombo",
            Appointment: appointment,
            Invitation: invitation,
            FallbackCustomerName: "Nimal Guest");
    }

    private static TestHarness CreateHarness(
        BusinessRole? role,
        Guid? linkedStaffMemberId = null)
    {
        var currentUser = new FakeCurrentUser(ActorUserId);
        var membershipReader = new FakeMembershipReader(role);
        var auth = new BusinessAuthorizationService(currentUser, membershipReader);
        var store = new FakeNotificationStore { LinkedStaffMemberId = linkedStaffMemberId };
        var sender = new FakeEmailSender();
        var service = new NotificationService(
            store,
            auth,
            currentUser,
            sender,
            "https://app.olgaxbook.test");

        return new TestHarness(service, store, sender);
    }

    private sealed record TestHarness(
        NotificationService Service,
        FakeNotificationStore Store,
        FakeEmailSender EmailSender);

    private sealed class FakeNotificationStore : INotificationStore
    {
        private readonly Dictionary<(Guid BusinessId, Guid Id), NotificationResendContext> _contexts = [];

        public bool BusinessExists { get; set; } = true;

        public Guid? LinkedStaffMemberId { get; set; }

        public NotificationListFilter? LastFilter { get; private set; }

        public HashSet<Guid> ClaimedIds { get; } = [];

        public void SeedContext(NotificationResendContext context)
        {
            _contexts[(context.BusinessId, context.Id)] = context;
        }

        public Task<bool> BusinessExistsAsync(
            Guid businessId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(BusinessExists);

        public Task<Guid?> GetLinkedStaffMemberIdAsync(
            Guid businessId,
            Guid userId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(LinkedStaffMemberId);

        public Task<PagedResponse<NotificationResponse>> ListAsync(
            NotificationListFilter filter,
            CancellationToken cancellationToken = default)
        {
            LastFilter = filter;
            return Task.FromResult(PagedResponse<NotificationResponse>.Create([], filter.Paging, 0));
        }

        public Task<NotificationResendContext?> GetResendContextAsync(
            Guid businessId,
            Guid notificationId,
            CancellationToken cancellationToken = default)
        {
            _contexts.TryGetValue((businessId, notificationId), out var context);
            return Task.FromResult(context);
        }

        public Task<bool> TryBeginResendAsync(
            Guid businessId,
            Guid notificationId,
            CancellationToken cancellationToken = default)
        {
            if (!_contexts.TryGetValue((businessId, notificationId), out var existing) ||
                existing.Status != NotificationStatus.Failed)
            {
                return Task.FromResult(false);
            }

            ClaimedIds.Add(notificationId);
            _contexts[(businessId, notificationId)] = existing with
            {
                Status = NotificationStatus.Pending,
                SentAtUtc = null
            };
            return Task.FromResult(true);
        }

        public Task<NotificationResponse> CompleteResendAsync(
            Guid businessId,
            Guid notificationId,
            NotificationStatus finalStatus,
            DateTimeOffset? sentAtUtc,
            CancellationToken cancellationToken = default)
        {
            var existing = _contexts[(businessId, notificationId)];
            var updated = existing with
            {
                Status = finalStatus,
                SentAtUtc = sentAtUtc
            };
            _contexts[(businessId, notificationId)] = updated;

            return Task.FromResult(new NotificationResponse(
                Id: updated.Id,
                BusinessId: updated.BusinessId,
                AppointmentId: updated.AppointmentId,
                BusinessCustomerId: updated.BusinessCustomerId,
                Channel: updated.Channel,
                NotificationType: updated.NotificationType,
                Status: updated.Status,
                Recipient: updated.Recipient,
                ScheduledAtUtc: updated.ScheduledAtUtc,
                SentAtUtc: updated.SentAtUtc,
                CreatedAtUtc: updated.CreatedAtUtc,
                CanResend: updated.Status == NotificationStatus.Failed));
        }
    }

    private sealed class FakeEmailSender : IEmailSender
    {
        public List<EmailMessage> SentMessages { get; } = [];

        public Exception? FailureException { get; set; }

        public Task SendAsync(
            EmailMessage message,
            CancellationToken cancellationToken = default)
        {
            if (FailureException is not null)
            {
                throw FailureException;
            }

            SentMessages.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeCurrentUser(Guid userId) : ICurrentUser
    {
        public Guid? UserId => userId;

        public string? Email => "member@olgax.test";

        public bool IsAuthenticated => true;
    }

    private sealed class FakeMembershipReader(BusinessRole? role) : IBusinessMembershipReader
    {
        public Task<ActiveBusinessMembership?> GetActiveMembershipAsync(
            Guid userId,
            Guid businessId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(
                role.HasValue
                    ? new ActiveBusinessMembership(businessId, userId, role.Value)
                    : null);
    }
}
