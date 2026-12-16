using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Modules.ResourceManagement.StaffExceptions;
using OlgaxBook.Domain.Modules.Platform.Enums;
using OlgaxBook.Domain.Modules.ResourceManagement.Enums;

namespace OlgaxBook.UnitTests.Modules.ResourceManagement;

public sealed class StaffExceptionServiceTests
{
    private sealed class FakeStaffExceptionStore : IStaffExceptionStore
    {
        public StaffExceptionOwnershipInfo? OwnershipInfo { get; set; }
        public IReadOnlyList<StaffExceptionResponse> Items { get; set; } = [];
        public bool DeleteResult { get; set; } = true;

        public DateTimeOffset? CapturedStartUtc { get; private set; }
        public DateTimeOffset? CapturedEndUtc { get; private set; }
        public string? CapturedReason { get; private set; }

        public Task<StaffExceptionOwnershipInfo?> GetOwnershipInfoAsync(
            Guid businessId,
            Guid staffMemberId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(OwnershipInfo);

        public Task<IReadOnlyList<StaffExceptionResponse>> ListAsync(
            Guid businessId,
            Guid staffMemberId,
            DateTimeOffset? fromUtc,
            DateTimeOffset? toUtc,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Items);

        public Task<StaffExceptionResponse?> CreateAsync(
            Guid businessId,
            Guid staffMemberId,
            DateTimeOffset startAtUtc,
            DateTimeOffset endAtUtc,
            StaffAvailabilityExceptionType exceptionType,
            string? reason,
            CancellationToken cancellationToken = default)
        {
            if (OwnershipInfo is null)
            {
                return Task.FromResult<StaffExceptionResponse?>(null);
            }

            CapturedStartUtc = startAtUtc;
            CapturedEndUtc = endAtUtc;
            CapturedReason = reason;

            return Task.FromResult<StaffExceptionResponse?>(new StaffExceptionResponse(
                Guid.NewGuid(),
                businessId,
                staffMemberId,
                startAtUtc,
                endAtUtc,
                exceptionType,
                reason,
                DateTimeOffset.UtcNow));
        }

        public Task<bool> DeleteAsync(
            Guid businessId,
            Guid staffMemberId,
            Guid exceptionId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(DeleteResult);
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
    public async Task CreateAsync_NormalizesOffsetToUtc_AndTrimsBlankReasonToNull()
    {
        var staffId = Guid.NewGuid();
        var store = new FakeStaffExceptionStore
        {
            OwnershipInfo = new StaffExceptionOwnershipInfo(staffId, null)
        };
        var sut = new StaffExceptionService(
            store,
            new FakeBusinessAuthorizationService(),
            new FakeCurrentUser { UserId = Guid.NewGuid() });

        // 09:00..17:00 +05:30 -> 03:30..11:30 UTC
        var offset = TimeSpan.FromHours(5.5);
        var startLocal = new DateTimeOffset(2026, 12, 20, 9, 0, 0, offset);
        var endLocal = new DateTimeOffset(2026, 12, 20, 17, 0, 0, offset);

        var created = await sut.CreateAsync(
            Guid.NewGuid(),
            staffId,
            new CreateStaffExceptionRequest(startLocal, endLocal, StaffAvailabilityExceptionType.Blocked, "   "));

        Assert.Equal(TimeSpan.Zero, created.StartAt.Offset);
        Assert.Equal(TimeSpan.Zero, created.EndAt.Offset);
        Assert.Equal(new DateTimeOffset(2026, 12, 20, 3, 30, 0, TimeSpan.Zero), store.CapturedStartUtc);
        Assert.Equal(new DateTimeOffset(2026, 12, 20, 11, 30, 0, TimeSpan.Zero), store.CapturedEndUtc);
        Assert.Null(store.CapturedReason);
    }

    [Fact]
    public async Task CreateAsync_RejectsEndBeforeOrEqualStart_InvalidEnum_AndTooLongReason()
    {
        var sut = new StaffExceptionService(
            new FakeStaffExceptionStore(),
            new FakeBusinessAuthorizationService(),
            new FakeCurrentUser { UserId = Guid.NewGuid() });

        var t = new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            sut.CreateAsync(
                Guid.NewGuid(),
                Guid.NewGuid(),
                new CreateStaffExceptionRequest(
                    t,
                    t,
                    (StaffAvailabilityExceptionType)999,
                    new string('R', StaffExceptionService.MaxReasonLength + 1))));

        Assert.True(ex.Errors.ContainsKey("endAt"));
        Assert.True(ex.Errors.ContainsKey("exceptionType"));
        Assert.True(ex.Errors.ContainsKey("reason"));
    }

    [Fact]
    public async Task ListAndDelete_EnforceStaffViewOwnRuleFromToValidationAnd404()
    {
        var staffUserId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var staffId = Guid.NewGuid();

        var store = new FakeStaffExceptionStore
        {
            OwnershipInfo = new StaffExceptionOwnershipInfo(staffId, staffUserId),
            DeleteResult = false
        };
        var auth = new FakeBusinessAuthorizationService { Role = BusinessRole.Staff, UserId = staffUserId };
        var currentUser = new FakeCurrentUser { UserId = staffUserId };
        var sut = new StaffExceptionService(store, auth, currentUser);

        // Linked staff reading own exceptions succeeds
        var ownList = await sut.ListAsync(Guid.NewGuid(), staffId, new ListStaffExceptionsQuery());
        Assert.Empty(ownList);

        // From > To throws AppValidationException
        var rangeEx = await Assert.ThrowsAsync<AppValidationException>(() =>
            sut.ListAsync(
                Guid.NewGuid(),
                staffId,
                new ListStaffExceptionsQuery
                {
                    From = DateTimeOffset.UtcNow.AddDays(2),
                    To = DateTimeOffset.UtcNow.AddDays(1)
                }));
        Assert.True(rangeEx.Errors.ContainsKey("from"));

        // Different staff user -> ForbiddenException
        auth.UserId = otherUserId;
        currentUser.UserId = otherUserId;
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            sut.ListAsync(Guid.NewGuid(), staffId, new ListStaffExceptionsQuery()));

        // Missing exception on delete -> NotFoundException
        var delEx = await Assert.ThrowsAsync<NotFoundException>(() =>
            sut.DeleteAsync(Guid.NewGuid(), staffId, Guid.NewGuid()));
        Assert.Equal("STAFF_EXCEPTION_NOT_FOUND", delEx.ErrorCode);
    }
}
