using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;
using OlgaxBook.Application.BusinessManagement.Settings.Contracts;
using OlgaxBook.Application.BusinessManagement.Settings.Services;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Domain.BusinessManagement;
using OlgaxBook.Domain.Modules.BusinessManagement.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.UnitTests.Modules.BusinessManagement;

public sealed class BusinessSettingsServiceTests
{
    private sealed class FakeCurrentUser(Guid? userId, bool isAuthenticated = true) : ICurrentUser
    {
        public Guid? UserId { get; } = userId;
        public string? Email { get; } = userId.HasValue ? "owner@olgax.test" : null;
        public bool IsAuthenticated { get; } = isAuthenticated;
    }

    private sealed class FakeAuthorizationService(
        ActiveBusinessMembership? membership,
        Exception? exceptionToThrow = null) : IBusinessAuthorizationService
    {
        public string? LastAuthorizedPermission { get; private set; }

        public Task<ActiveBusinessMembership> AuthorizeAsync(
            Guid businessId,
            string permission,
            CancellationToken cancellationToken = default)
        {
            LastAuthorizedPermission = permission;

            if (exceptionToThrow is not null)
            {
                throw exceptionToThrow;
            }

            if (membership is null)
            {
                throw new ForbiddenException("Forbidden");
            }

            return Task.FromResult(membership);
        }

        public Task<ActiveBusinessMembership> RequireActiveMembershipAsync(
            Guid businessId,
            CancellationToken cancellationToken = default)
            => AuthorizeAsync(businessId, BusinessPermissions.BusinessAccess, cancellationToken);

        public void EnsureResourceBelongsToBusiness(
            Guid expectedBusinessId,
            Guid? resourceBusinessId,
            string resourceName = "resource")
        {
            if (resourceBusinessId is null || resourceBusinessId.Value != expectedBusinessId)
            {
                throw new NotFoundException($"The requested {resourceName} was not found.");
            }
        }
    }

    private sealed class FakeSettingRepository(BusinessSettingsMetadata? metadata)
        : IBusinessSettingRepository
    {
        public List<BusinessSetting> StoredSettings { get; } = [];

        public Task<BusinessSettingsMetadata?> GetBusinessMetadataAsync(
            Guid businessId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(
                metadata is not null && metadata.Id == businessId
                    ? metadata
                    : null);
        }

        public Task<IReadOnlyList<BusinessSetting>> GetByBusinessIdAsync(
            Guid businessId,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<BusinessSetting> rows = StoredSettings
                .Where(s => s.BusinessId == businessId)
                .ToList();

            return Task.FromResult(rows);
        }

        public Task<IReadOnlyList<string>> UpsertRangeAsync(
            Guid businessId,
            IReadOnlyDictionary<string, string> valuesByKey,
            DateTimeOffset updatedAtUtc,
            CancellationToken cancellationToken = default)
        {
            var changed = new List<string>();

            foreach (var (key, value) in valuesByKey)
            {
                var existing = StoredSettings.SingleOrDefault(
                    s => s.BusinessId == businessId && s.SettingKey == key);

                if (existing is not null)
                {
                    if (!string.Equals(existing.SettingValue, value, StringComparison.Ordinal))
                    {
                        existing.SettingValue = value;
                        existing.UpdatedAt = updatedAtUtc;
                        changed.Add(key);
                    }
                }
                else
                {
                    StoredSettings.Add(new BusinessSetting
                    {
                        Id = Guid.NewGuid(),
                        BusinessId = businessId,
                        SettingKey = key,
                        SettingValue = value,
                        UpdatedAt = updatedAtUtc,
                    });
                    changed.Add(key);
                }
            }

            return Task.FromResult<IReadOnlyList<string>>(changed);
        }
    }

    private sealed class FakeAuditPublisher : IBusinessSettingsAuditPublisher
    {
        public int PublishCount { get; private set; }
        public Guid? LastActorUserId { get; private set; }
        public IReadOnlyCollection<string>? LastChangedKeys { get; private set; }

        public Task PublishSettingsUpdatedAsync(
            Guid businessId,
            Guid? actorUserId,
            IReadOnlyCollection<string> changedKeys,
            DateTimeOffset occurredAtUtc,
            CancellationToken cancellationToken = default)
        {
            PublishCount++;
            LastActorUserId = actorUserId;
            LastChangedKeys = changedKeys;
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task GetSettingsAsync_WhenNoRowsExist_ReturnsAuthoritativeDefaultsAndMetadata()
    {
        var businessId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var auth = new FakeAuthorizationService(
            new ActiveBusinessMembership(businessId, userId, BusinessRole.Owner));
        var repository = new FakeSettingRepository(
            new BusinessSettingsMetadata(businessId, "Serenity Salon", "Asia/Colombo", IsActive: true));
        var audit = new FakeAuditPublisher();

        var service = new BusinessSettingsService(
            repository,
            auth,
            new FakeCurrentUser(userId),
            audit,
            new BusinessSettingsValidator());

        var response = await service.GetSettingsAsync(businessId);

        Assert.Equal(BusinessPermissions.BusinessManage, auth.LastAuthorizedPermission);
        Assert.Equal(businessId, response.BusinessId);
        Assert.Equal("Serenity Salon", response.BusinessName);
        Assert.Equal("Asia/Colombo", response.BusinessTimeZone);
        Assert.Null(response.UpdatedAtUtc);
        Assert.Equal(BusinessSettingsDefaults.SlotIntervalMinutes, response.BookingPolicies.SlotIntervalMinutes);
        Assert.Equal(BusinessSettingsDefaults.ReminderLeadHours, response.NotificationPolicies.ReminderLeadHours);
    }

    [Fact]
    public async Task GetSettingsAsync_WhenCallerLacksBusinessManagePermission_ThrowsForbidden()
    {
        var businessId = Guid.NewGuid();
        var auth = new FakeAuthorizationService(
            membership: null,
            exceptionToThrow: new ForbiddenException("Forbidden"));
        var repository = new FakeSettingRepository(
            new BusinessSettingsMetadata(businessId, "Serenity Salon", "Asia/Colombo", IsActive: true));

        var service = new BusinessSettingsService(
            repository,
            auth,
            new FakeCurrentUser(Guid.NewGuid()),
            new FakeAuditPublisher(),
            new BusinessSettingsValidator());

        await Assert.ThrowsAsync<ForbiddenException>(() => service.GetSettingsAsync(businessId));
    }

    [Fact]
    public async Task GetSettingsAsync_WhenBusinessIsMissingOrInactive_ThrowsNotFound()
    {
        var businessId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var auth = new FakeAuthorizationService(
            new ActiveBusinessMembership(businessId, userId, BusinessRole.Owner));
        var repository = new FakeSettingRepository(
            new BusinessSettingsMetadata(businessId, "Archived Biz", "Asia/Colombo", IsActive: false));

        var service = new BusinessSettingsService(
            repository,
            auth,
            new FakeCurrentUser(userId),
            new FakeAuditPublisher(),
            new BusinessSettingsValidator());

        await Assert.ThrowsAsync<NotFoundException>(() => service.GetSettingsAsync(businessId));
    }

    [Fact]
    public async Task UpdateSettingsAsync_WithValidChanges_PersistsAndPublishesAuditWithActor()
    {
        var businessId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var auth = new FakeAuthorizationService(
            new ActiveBusinessMembership(businessId, userId, BusinessRole.Admin));
        var repository = new FakeSettingRepository(
            new BusinessSettingsMetadata(businessId, "Serenity Salon", "Asia/Colombo", IsActive: true));
        var audit = new FakeAuditPublisher();

        var service = new BusinessSettingsService(
            repository,
            auth,
            new FakeCurrentUser(userId),
            audit,
            new BusinessSettingsValidator());

        var request = new UpdateBusinessSettingsRequest(
            new BookingPoliciesDto(
                PublicBookingEnabled: false,
                MinLeadTimeMinutes: 120,
                MaxAdvanceDays: 30,
                SlotIntervalMinutes: 45,
                CancellationNoticeHours: 48,
                RequireDeposit: true),
            new NotificationPoliciesDto(
                EmailEnabled: true,
                SendConfirmationEmail: true,
                SendReminderEmail: false,
                ReminderLeadHours: 12));

        var updated = await service.UpdateSettingsAsync(businessId, request);

        Assert.False(updated.BookingPolicies.PublicBookingEnabled);
        Assert.Equal(45, updated.BookingPolicies.SlotIntervalMinutes);
        Assert.True(updated.BookingPolicies.RequireDeposit);
        Assert.Equal(12, updated.NotificationPolicies.ReminderLeadHours);
        Assert.NotNull(updated.UpdatedAtUtc);
        Assert.Equal(1, audit.PublishCount);
        Assert.Equal(userId, audit.LastActorUserId);
        Assert.NotNull(audit.LastChangedKeys);
        Assert.Equal(10, audit.LastChangedKeys!.Count);
    }

    [Fact]
    public async Task UpdateSettingsAsync_WhenValidationFails_DoesNotPersistOrPublishAudit()
    {
        var businessId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var auth = new FakeAuthorizationService(
            new ActiveBusinessMembership(businessId, userId, BusinessRole.Owner));
        var repository = new FakeSettingRepository(
            new BusinessSettingsMetadata(businessId, "Serenity Salon", "Asia/Colombo", IsActive: true));
        var audit = new FakeAuditPublisher();

        var service = new BusinessSettingsService(
            repository,
            auth,
            new FakeCurrentUser(userId),
            audit,
            new BusinessSettingsValidator());

        var invalidRequest = new UpdateBusinessSettingsRequest(
            new BookingPoliciesDto(true, 60, 60, 25, 24, false),
            new NotificationPoliciesDto(true, true, true, 24));

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            service.UpdateSettingsAsync(businessId, invalidRequest));

        Assert.True(ex.Errors.ContainsKey("bookingPolicies.slotIntervalMinutes"));
        Assert.Empty(repository.StoredSettings);
        Assert.Equal(0, audit.PublishCount);
    }
}
