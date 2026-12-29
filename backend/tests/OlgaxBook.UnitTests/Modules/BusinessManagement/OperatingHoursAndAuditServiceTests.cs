using OlgaxBook.Application.BusinessManagement.AuditLogs.Abstractions;
using OlgaxBook.Application.BusinessManagement.AuditLogs.Contracts;
using OlgaxBook.Application.BusinessManagement.AuditLogs.Services;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.BusinessManagement.OperatingHours.Abstractions;
using OlgaxBook.Application.BusinessManagement.OperatingHours.Contracts;
using OlgaxBook.Application.BusinessManagement.OperatingHours.Services;
using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Domain.Modules.BusinessManagement.Entities;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.UnitTests.Modules.BusinessManagement;

public sealed class OperatingHoursAndAuditServiceTests
{
    private sealed class FakeCurrentUser(Guid? userId) : ICurrentUser
    {
        public Guid? UserId { get; } = userId;
        public string? Email => "owner@olgax.test";
        public bool IsAuthenticated => UserId.HasValue;
    }

    private sealed class FakeAuthorizationService(
        BusinessRole role,
        Exception? exceptionToThrow = null) : IBusinessAuthorizationService
    {
        public string? LastPermission { get; private set; }

        public Task<ActiveBusinessMembership> AuthorizeAsync(
            Guid businessId,
            string permission,
            CancellationToken cancellationToken = default)
        {
            LastPermission = permission;

            if (exceptionToThrow is not null)
            {
                throw exceptionToThrow;
            }

            if (!BusinessPermissionMatrix.HasPermission(role, permission))
            {
                throw new ForbiddenException("Forbidden");
            }

            return Task.FromResult(new ActiveBusinessMembership(
                businessId,
                Guid.NewGuid(),
                role));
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
        }
    }

    private sealed class FakeBusinessRepository(BusinessSettingsMetadata? metadata)
        : IBusinessSettingRepository
    {
        public Task<BusinessSettingsMetadata?> GetBusinessMetadataAsync(
            Guid businessId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(metadata?.Id == businessId ? metadata : null);

        public Task<IReadOnlyList<BusinessSetting>> GetByBusinessIdAsync(
            Guid businessId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<BusinessSetting>>([]);

        public Task<IReadOnlyList<string>> UpsertRangeAsync(
            Guid businessId,
            IReadOnlyDictionary<string, string> valuesByKey,
            DateTimeOffset updatedAtUtc,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<string>>([]);
    }

    private sealed class FakeOperatingHoursRepository : IOperatingHoursRepository
    {
        public List<BusinessOperatingHours> Hours { get; } = [];
        public List<BusinessHoliday> Holidays { get; } = [];

        public Task<IReadOnlyList<BusinessOperatingHours>> GetOperatingHoursAsync(
            Guid businessId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<BusinessOperatingHours>>(
                Hours.Where(x => x.BusinessId == businessId).ToList());

        public Task ReplaceOperatingHoursAsync(
            Guid businessId,
            IReadOnlyList<BusinessOperatingHours> entries,
            CancellationToken cancellationToken = default)
        {
            Hours.RemoveAll(x => x.BusinessId == businessId);
            Hours.AddRange(entries);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<BusinessHoliday>> GetHolidaysAsync(
            Guid businessId,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<BusinessHoliday>>(
                Holidays.Where(x => x.BusinessId == businessId).ToList());

        public Task<BusinessHoliday?> GetHolidayByIdAsync(
            Guid businessId,
            Guid holidayId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Holidays.FirstOrDefault(
                x => x.BusinessId == businessId && x.Id == holidayId));

        public Task<bool> HasHolidayOnDateAsync(
            Guid businessId,
            DateOnly date,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Holidays.Any(
                x => x.BusinessId == businessId && x.Date == date));

        public Task AddHolidayAsync(
            BusinessHoliday holiday,
            CancellationToken cancellationToken = default)
        {
            Holidays.Add(holiday);
            return Task.CompletedTask;
        }

        public Task RemoveHolidayAsync(
            BusinessHoliday holiday,
            CancellationToken cancellationToken = default)
        {
            Holidays.Remove(holiday);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeAuditWriter : IBusinessAuditLogWriter
    {
        public List<(string Action, string EntityType, Guid? EntityId)> Entries { get; } = [];

        public Task WriteAsync(
            Guid businessId,
            Guid? actorUserId,
            string action,
            string entityType,
            Guid? entityId,
            object? metadata,
            DateTimeOffset occurredAtUtc,
            CancellationToken cancellationToken = default)
        {
            Entries.Add((action, entityType, entityId));
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task UpdateOperatingHoursAsync_AsOwner_PersistsScheduleAndWritesAuditLog()
    {
        var businessId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var repo = new FakeOperatingHoursRepository();
        var auditWriter = new FakeAuditWriter();
        var service = new OperatingHoursService(
            repo,
            new FakeBusinessRepository(new BusinessSettingsMetadata(businessId, "Bloom", "Asia/Colombo", true)),
            new FakeAuthorizationService(BusinessRole.Owner),
            new FakeCurrentUser(userId),
            auditWriter,
            new OperatingHoursValidator());

        var result = await service.UpdateOperatingHoursAsync(
            businessId,
            new UpdateBusinessOperatingHoursRequest(
            [
                new UpdateDayOperatingHoursRequest(
                    "monday",
                    [new UpdateOperatingHourPeriodRequest("09:00", "17:00")]),
            ]));

        Assert.Equal(7, result.Days.Count);
        Assert.Single(result.Days.Single(d => d.DayOfWeek == "monday").Periods);
        Assert.Empty(result.Days.Single(d => d.DayOfWeek == "sunday").Periods);
        Assert.Single(auditWriter.Entries);
        Assert.Equal("BusinessOperatingHours", auditWriter.Entries[0].EntityType);
    }

    [Fact]
    public async Task CreateHolidayAsync_WhenDateAlreadyExists_ThrowsConflictException()
    {
        var businessId = Guid.NewGuid();
        var repo = new FakeOperatingHoursRepository();
        repo.Holidays.Add(new BusinessHoliday
        {
            Id = Guid.NewGuid(),
            BusinessId = businessId,
            Date = new DateOnly(2026, 12, 25),
            Name = "Christmas Day",
        });

        var service = new BusinessHolidaysService(
            repo,
            new FakeBusinessRepository(new BusinessSettingsMetadata(businessId, "Bloom", "Asia/Colombo", true)),
            new FakeAuthorizationService(BusinessRole.Owner),
            new FakeCurrentUser(Guid.NewGuid()),
            new FakeAuditWriter(),
            new OperatingHoursValidator());

        await Assert.ThrowsAsync<ConflictException>(() =>
            service.CreateHolidayAsync(
                businessId,
                new CreateBusinessHolidayRequest(new DateOnly(2026, 12, 25), "Duplicate")));
    }

    [Fact]
    public async Task GetOperatingHoursAsync_AsStaff_SucceedsReadOnly()
    {
        var businessId = Guid.NewGuid();
        var auth = new FakeAuthorizationService(BusinessRole.Staff);
        var service = new OperatingHoursService(
            new FakeOperatingHoursRepository(),
            new FakeBusinessRepository(new BusinessSettingsMetadata(businessId, "Bloom", "Asia/Colombo", true)),
            auth,
            new FakeCurrentUser(Guid.NewGuid()),
            new FakeAuditWriter(),
            new OperatingHoursValidator());

        var result = await service.GetOperatingHoursAsync(businessId);

        Assert.Equal(BusinessPermissions.BusinessAccess, auth.LastPermission);
        Assert.Equal(7, result.Days.Count);
    }

    private sealed class FakeAuditLogRepository(IReadOnlyList<AuditLogRecord> records)
        : IAuditLogRepository
    {
        public Task<(IReadOnlyList<AuditLogRecord> Items, int TotalCount)> GetPagedAsync(
            Guid businessId,
            IReadOnlyCollection<string>? entityTypes,
            DateTimeOffset? fromUtcInclusive,
            DateTimeOffset? toUtcExclusive,
            string? actorSearch,
            int skip,
            int take,
            PagedSortQuery? sorting = null,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult((records, records.Count));
        }
    }

    [Fact]
    public async Task GetAuditLogsAsync_AsStaff_ThrowsForbiddenException()
    {
        var businessId = Guid.NewGuid();
        var service = new AuditLogService(
            new FakeAuditLogRepository([]),
            new FakeBusinessRepository(new BusinessSettingsMetadata(businessId, "Bloom", "Asia/Colombo", true)),
            new FakeAuthorizationService(BusinessRole.Staff));

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            service.GetAuditLogsAsync(businessId, new AuditLogQueryRequest()));
    }

    [Fact]
    public async Task GetAuditLogsAsync_WithInvalidDateRange_ThrowsAppValidationException()
    {
        var businessId = Guid.NewGuid();
        var service = new AuditLogService(
            new FakeAuditLogRepository([]),
            new FakeBusinessRepository(new BusinessSettingsMetadata(businessId, "Bloom", "Asia/Colombo", true)),
            new FakeAuthorizationService(BusinessRole.Owner));

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            service.GetAuditLogsAsync(
                businessId,
                new AuditLogQueryRequest
                {
                    StartDate = new DateOnly(2026, 12, 10),
                    EndDate = new DateOnly(2026, 12, 01),
                }));

        Assert.True(ex.Errors.ContainsKey("startDate"));
    }

    [Fact]
    public async Task GetAuditLogsAsync_MapsBusinessSettingsEntityTypeAndSummary()
    {
        var businessId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var service = new AuditLogService(
            new FakeAuditLogRepository(
            [
                new AuditLogRecord(
                    Guid.NewGuid(),
                    actorId,
                    "Senu Dissanayaka",
                    BusinessRole.Owner,
                    "Updated",
                    "BusinessSettings",
                    businessId,
                    """{"changedKeys":["booking.slot_interval_minutes"]}""",
                    DateTimeOffset.UtcNow),
            ]),
            new FakeBusinessRepository(new BusinessSettingsMetadata(businessId, "Bloom", "Asia/Colombo", true)),
            new FakeAuthorizationService(BusinessRole.Owner));

        var page = await service.GetAuditLogsAsync(businessId, new AuditLogQueryRequest());

        Assert.Single(page.Items);
        Assert.Equal("BusinessSetting", page.Items[0].EntityType);
        Assert.Equal("Senu Dissanayaka", page.Items[0].ActorDisplayName);
        Assert.Contains("booking.slot_interval_minutes", page.Items[0].Summary);
    }

    [Fact]
    public async Task GetEffectiveScheduleForDateAsync_WhenHolidayOverridesWeekday_ReturnsClosedHolidaySchedule()
    {
        var businessId = Guid.NewGuid();
        var repo = new FakeOperatingHoursRepository();
        // 2026-12-25 is a Friday
        repo.Hours.Add(new BusinessOperatingHours
        {
            Id = Guid.NewGuid(),
            BusinessId = businessId,
            DayOfWeek = DayOfWeek.Friday,
            StartTime = new TimeOnly(9, 0),
            EndTime = new TimeOnly(18, 0),
        });
        repo.Holidays.Add(new BusinessHoliday
        {
            Id = Guid.NewGuid(),
            BusinessId = businessId,
            Date = new DateOnly(2026, 12, 25),
            Name = "Christmas Day",
        });

        IOperatingHoursReader reader = new OperatingHoursService(
            repo,
            new FakeBusinessRepository(new BusinessSettingsMetadata(businessId, "Bloom", "Asia/Colombo", true)),
            new FakeAuthorizationService(BusinessRole.Staff),
            new FakeCurrentUser(null),
            new FakeAuditWriter(),
            new OperatingHoursValidator());

        var holidaySchedule = await reader.GetEffectiveScheduleForDateAsync(
            businessId,
            new DateOnly(2026, 12, 25));

        Assert.True(holidaySchedule.IsHoliday);
        Assert.Equal("Christmas Day", holidaySchedule.HolidayName);
        Assert.Empty(holidaySchedule.Periods);

        var regularFridaySchedule = await reader.GetEffectiveScheduleForDateAsync(
            businessId,
            new DateOnly(2026, 12, 18));

        Assert.False(regularFridaySchedule.IsHoliday);
        Assert.Single(regularFridaySchedule.Periods);
        Assert.Equal(new TimeOnly(9, 0), regularFridaySchedule.Periods[0].StartTime);
    }
}
