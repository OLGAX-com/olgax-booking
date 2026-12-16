using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Modules.ResourceManagement.StaffSchedules;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.UnitTests.Modules.ResourceManagement;

public sealed class StaffScheduleServiceTests
{
    private sealed class FakeStaffScheduleStore : IStaffScheduleStore
    {
        public StaffScheduleOwnershipInfo? OwnershipInfo { get; set; }
        public IReadOnlyList<StoredStaffShift> Shifts { get; set; } = [];
        public IReadOnlyList<ParsedStaffShift>? CapturedReplacedShifts { get; private set; }

        public Task<StaffScheduleOwnershipInfo?> GetOwnershipInfoAsync(
            Guid businessId,
            Guid staffMemberId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(OwnershipInfo);

        public Task<IReadOnlyList<StoredStaffShift>> GetShiftsAsync(
            Guid businessId,
            Guid staffMemberId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Shifts);

        public Task<IReadOnlyList<StoredStaffShift>?> ReplaceScheduleAsync(
            Guid businessId,
            Guid staffMemberId,
            IReadOnlyList<ParsedStaffShift> shifts,
            CancellationToken cancellationToken = default)
        {
            CapturedReplacedShifts = shifts;
            if (OwnershipInfo is null)
            {
                return Task.FromResult<IReadOnlyList<StoredStaffShift>?>(null);
            }

            IReadOnlyList<StoredStaffShift> saved = shifts
                .Select(s => new StoredStaffShift(
                    Guid.NewGuid(),
                    s.DayOfWeek,
                    s.StartTime,
                    s.EndTime,
                    s.EffectiveFrom,
                    s.EffectiveTo))
                .ToList();

            Shifts = saved;
            return Task.FromResult<IReadOnlyList<StoredStaffShift>?>(saved);
        }
    }

    private sealed class FakeBusinessAuthorizationService : IBusinessAuthorizationService
    {
        public BusinessRole Role { get; set; } = BusinessRole.Owner;
        public Guid UserId { get; set; } = Guid.NewGuid();

        public Task<ActiveBusinessMembership> AuthorizeAsync(
            Guid businessId,
            string permission,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new ActiveBusinessMembership(businessId, UserId, Role));

        public Task<ActiveBusinessMembership> RequireActiveMembershipAsync(
            Guid businessId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new ActiveBusinessMembership(businessId, UserId, Role));

        public void EnsureResourceBelongsToBusiness(
            Guid expectedBusinessId,
            Guid? resourceBusinessId,
            string resourceName = "resource")
        {
        }
    }

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public Guid? UserId { get; set; }
        public string? Email => "user@olgax.test";
        public bool IsAuthenticated => UserId.HasValue;
    }

    [Fact]
    public void ValidateAndParse_RejectsInvalidTimesOverlapDuplicateDayAndInvalidEffectiveDates()
    {
        var invalidRequest = new UpdateStaffScheduleRequest(
        [
            new UpdateStaffDayScheduleRequest("monday",
            [
                new UpdateStaffShiftRequest("17:00", "09:00")
            ]),
            new UpdateStaffDayScheduleRequest("tuesday",
            [
                new UpdateStaffShiftRequest("09:00", "09:00")
            ]),
            new UpdateStaffDayScheduleRequest("wednesday",
            [
                new UpdateStaffShiftRequest("09:00", "13:00"),
                new UpdateStaffShiftRequest("12:00", "17:00")
            ]),
            new UpdateStaffDayScheduleRequest("thursday",
            [
                new UpdateStaffShiftRequest("09:00", "17:00", new DateOnly(2026, 12, 31), new DateOnly(2026, 12, 1))
            ]),
            new UpdateStaffDayScheduleRequest("thursday", [])
        ]);

        var ex = Assert.Throws<AppValidationException>(() =>
            StaffScheduleService.ValidateAndParse(invalidRequest));

        Assert.True(ex.Errors.ContainsKey("monday"));
        Assert.True(ex.Errors.ContainsKey("tuesday"));
        Assert.True(ex.Errors.ContainsKey("wednesday"));
        Assert.True(ex.Errors.ContainsKey("thursday"));
    }

    [Fact]
    public void ValidateAndParse_AllowsAdjacentShiftsAndNonOverlappingEffectiveRanges()
    {
        var validRequest = new UpdateStaffScheduleRequest(
        [
            new UpdateStaffDayScheduleRequest("monday",
            [
                new UpdateStaffShiftRequest("09:00", "12:00"),
                new UpdateStaffShiftRequest("12:00", "17:00")
            ]),
            new UpdateStaffDayScheduleRequest("friday",
            [
                new UpdateStaffShiftRequest("09:00", "17:00", new DateOnly(2026, 1, 1), new DateOnly(2026, 6, 30)),
                new UpdateStaffShiftRequest("10:00", "18:00", new DateOnly(2026, 7, 1), new DateOnly(2026, 12, 31))
            ])
        ]);

        var parsed = StaffScheduleService.ValidateAndParse(validRequest);

        Assert.Equal(4, parsed.Count);
    }

    [Fact]
    public async Task GetScheduleAsync_EnforcesStaffViewOwnRuleAnd404WhenMissing()
    {
        var staffUserId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var staffId = Guid.NewGuid();

        var store = new FakeStaffScheduleStore
        {
            OwnershipInfo = new StaffScheduleOwnershipInfo(staffId, staffUserId, "Asia/Colombo")
        };
        var auth = new FakeBusinessAuthorizationService { Role = BusinessRole.Staff, UserId = staffUserId };
        var currentUser = new FakeCurrentUser { UserId = staffUserId };
        var sut = new StaffScheduleService(store, auth, currentUser);

        // Linked staff member reading own schedule -> succeeds with 7 canonical days
        var ownSchedule = await sut.GetScheduleAsync(Guid.NewGuid(), staffId);
        Assert.Equal(7, ownSchedule.Days.Count);
        Assert.Equal("Asia/Colombo", ownSchedule.BusinessTimeZone);

        // Different staff user reading this schedule -> ForbiddenException
        auth.UserId = otherUserId;
        currentUser.UserId = otherUserId;
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            sut.GetScheduleAsync(Guid.NewGuid(), staffId));

        // Missing staff -> NotFoundException
        store.OwnershipInfo = null;
        var notFound = await Assert.ThrowsAsync<NotFoundException>(() =>
            sut.GetScheduleAsync(Guid.NewGuid(), staffId));
        Assert.Equal("STAFF_MEMBER_NOT_FOUND", notFound.ErrorCode);
    }
}
