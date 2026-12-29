using OlgaxBook.Application.BusinessManagement.OperatingHours.Abstractions;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Events;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Modules.Booking.Availability;
using OlgaxBook.Application.Modules.Booking.Commands;
using OlgaxBook.Application.Modules.Booking.Queries;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.UnitTests.Modules.Booking;

public sealed class AppointmentLifecycleServiceTests
{
    [Fact]
    public async Task CancelAsync_PendingWithReason_TrimsReasonCancelsAndEmitsBothEventsPostCommit()
    {
        var businessId = Guid.NewGuid();
        var appointmentId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var store = new FakeLifecycleStore(businessId, appointmentId, AppointmentStatus.Pending, Guid.NewGuid());
        var publisher = new RecordingEventPublisher();
        var sut = CreateSut(store, publisher, BusinessRole.Owner, userId);

        await sut.CancelAsync(businessId, appointmentId, new CancelAppointmentRequest("  Customer called  "));

        Assert.True(store.CancelCalled);
        Assert.Equal("Customer called", store.LastCancellationReason);
        Assert.NotNull(store.LastCancelledAtUtc);

        var cancelledEvent = Assert.Single(publisher.Events.OfType<AppointmentCancelledEvent>());
        Assert.Equal(businessId, cancelledEvent.BusinessId);
        Assert.Equal(appointmentId, cancelledEvent.AppointmentId);
        Assert.Equal("Customer called", cancelledEvent.CancellationReason);

        var auditEvent = Assert.Single(publisher.Events.OfType<BusinessAuditEvent>());
        Assert.Equal("appointment.cancelled", auditEvent.Action);
        Assert.Equal(appointmentId, auditEvent.EntityId);
        Assert.Equal(userId, auditEvent.ActorUserId);
    }

    [Fact]
    public async Task CancelAsync_BlankReason_NormalizesToNull()
    {
        var businessId = Guid.NewGuid();
        var appointmentId = Guid.NewGuid();
        var store = new FakeLifecycleStore(businessId, appointmentId, AppointmentStatus.Confirmed, Guid.NewGuid());
        var publisher = new RecordingEventPublisher();
        var sut = CreateSut(store, publisher, BusinessRole.Admin, Guid.NewGuid());

        await sut.CancelAsync(businessId, appointmentId, new CancelAppointmentRequest("   "));

        Assert.True(store.CancelCalled);
        Assert.Null(store.LastCancellationReason);
        var cancelledEvent = Assert.Single(publisher.Events.OfType<AppointmentCancelledEvent>());
        Assert.Null(cancelledEvent.CancellationReason);
    }

    [Fact]
    public async Task CancelAsync_ReasonTooLong_ThrowsValidationException()
    {
        var businessId = Guid.NewGuid();
        var appointmentId = Guid.NewGuid();
        var store = new FakeLifecycleStore(businessId, appointmentId, AppointmentStatus.Pending, Guid.NewGuid());
        var publisher = new RecordingEventPublisher();
        var sut = CreateSut(store, publisher, BusinessRole.Owner, Guid.NewGuid());

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            sut.CancelAsync(
                businessId,
                appointmentId,
                new CancelAppointmentRequest(new string('r', AppointmentLifecycleService.MaxCancellationReasonLength + 1))));

        Assert.Contains("cancellationReason", ex.Errors.Keys);
        Assert.False(store.CancelCalled);
        Assert.Empty(publisher.Events);
    }

    [Theory]
    [InlineData(AppointmentStatus.Completed)]
    [InlineData(AppointmentStatus.Cancelled)]
    [InlineData(AppointmentStatus.NoShow)]
    public async Task CancelAsync_TerminalStatus_ThrowsConflictException(AppointmentStatus currentStatus)
    {
        var businessId = Guid.NewGuid();
        var appointmentId = Guid.NewGuid();
        var store = new FakeLifecycleStore(businessId, appointmentId, currentStatus, Guid.NewGuid());
        var publisher = new RecordingEventPublisher();
        var sut = CreateSut(store, publisher, BusinessRole.Owner, Guid.NewGuid());

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            sut.CancelAsync(businessId, appointmentId, null));

        Assert.Equal("INVALID_STATUS_TRANSITION", ex.ErrorCode);
        Assert.False(store.CancelCalled);
        Assert.Empty(publisher.Events);
    }

    [Fact]
    public async Task CancelAsync_UnassignedStaff_ThrowsForbiddenException()
    {
        var businessId = Guid.NewGuid();
        var appointmentId = Guid.NewGuid();
        var assignedStaffId = Guid.NewGuid();
        var otherStaffId = Guid.NewGuid();
        var store = new FakeLifecycleStore(businessId, appointmentId, AppointmentStatus.Pending, assignedStaffId)
        {
            LinkedStaffId = otherStaffId
        };
        var publisher = new RecordingEventPublisher();
        var sut = CreateSut(store, publisher, BusinessRole.Staff, Guid.NewGuid());

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            sut.CancelAsync(businessId, appointmentId, null));

        Assert.False(store.CancelCalled);
        Assert.Empty(publisher.Events);
    }

    private static AppointmentLifecycleService CreateSut(
        FakeLifecycleStore store,
        RecordingEventPublisher publisher,
        BusinessRole role,
        Guid userId)
        => new(
            store,
            new FakeAuthService(role, userId),
            new FakeCurrentUser(userId),
            new FakeQueryService(),
            new NoopOperatingHoursReader(),
            new NoopAvailabilityStore(),
            new NoopIntervalResolver(),
            publisher);

    private sealed class FakeLifecycleStore : IAppointmentLifecycleStore
    {
        private readonly Guid _businessId;
        private readonly Guid _appointmentId;
        private readonly AppointmentStatus _status;
        private readonly Guid _staffMemberId;

        public FakeLifecycleStore(Guid businessId, Guid appointmentId, AppointmentStatus status, Guid staffMemberId)
        {
            _businessId = businessId;
            _appointmentId = appointmentId;
            _status = status;
            _staffMemberId = staffMemberId;
        }

        public Guid? LinkedStaffId { get; set; }
        public bool CancelCalled { get; private set; }
        public string? LastCancellationReason { get; private set; }
        public DateTimeOffset? LastCancelledAtUtc { get; private set; }

        public Task<TResult> ExecuteInTransactionAsync<TResult>(Func<CancellationToken, Task<TResult>> action, CancellationToken cancellationToken = default)
            => action(cancellationToken);

        public Task<LockedAppointmentState?> LockAppointmentForUpdateAsync(Guid businessId, Guid appointmentId, CancellationToken cancellationToken = default)
            => Task.FromResult<LockedAppointmentState?>(
                businessId == _businessId && appointmentId == _appointmentId
                    ? new LockedAppointmentState(
                        appointmentId,
                        businessId,
                        "UTC",
                        _status,
                        [new LockedAppointmentSegment(Guid.NewGuid(), Guid.NewGuid(), 1, _staffMemberId, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddMinutes(30))])
                    : null);

        public Task<Guid?> GetLinkedStaffMemberIdAsync(Guid businessId, Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult(LinkedStaffId);

        public Task UpdateStatusAsync(Guid businessId, Guid appointmentId, AppointmentStatus newStatus, DateTimeOffset updatedAtUtc, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task<StaffEligibilityCheckResult> LockAndValidateStaffEligibilityAsync(Guid businessId, IReadOnlyCollection<Guid> staffMemberIds, IReadOnlyCollection<Guid> serviceIds, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task UpdateSegmentStaffAssignmentsAsync(Guid businessId, Guid appointmentId, IReadOnlyDictionary<int, Guid> staffBySequenceOrder, DateTimeOffset updatedAtUtc, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task CancelAppointmentAsync(Guid businessId, Guid appointmentId, string? cancellationReason, DateTimeOffset cancelledAtUtc, CancellationToken cancellationToken = default)
        {
            CancelCalled = true;
            LastCancellationReason = cancellationReason;
            LastCancelledAtUtc = cancelledAtUtc;
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingEventPublisher : IEventPublisher
    {
        public List<IApplicationEvent> Events { get; } = [];

        public Task PublishAsync<TEvent>(TEvent @event, CancellationToken cancellationToken = default)
            where TEvent : IApplicationEvent
        {
            Events.Add(@event);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeAuthService(BusinessRole role, Guid userId) : IBusinessAuthorizationService
    {
        public Task<ActiveBusinessMembership> AuthorizeAsync(Guid businessId, string permission, CancellationToken cancellationToken = default)
            => Task.FromResult(new ActiveBusinessMembership(businessId, userId, role));

        public Task<ActiveBusinessMembership> RequireActiveMembershipAsync(Guid businessId, CancellationToken cancellationToken = default)
            => Task.FromResult(new ActiveBusinessMembership(businessId, userId, role));

        public void EnsureResourceBelongsToBusiness(Guid expectedBusinessId, Guid? resourceBusinessId, string resourceName = "resource")
        {
        }
    }

    private sealed class FakeCurrentUser(Guid userId) : ICurrentUser
    {
        public Guid? UserId => userId;
        public string? Email => "test@olgax.test";
        public bool IsAuthenticated => true;
    }

    private sealed class FakeQueryService : IAppointmentQueryService
    {
        public Task<OlgaxBook.Application.Common.Contracts.PagedResponse<AppointmentListItemResponse>> ListAsync(Guid businessId, ListAppointmentsQuery query, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<AppointmentDetailResponse> GetByIdAsync(Guid businessId, Guid appointmentId, CancellationToken cancellationToken = default)
            => Task.FromResult<AppointmentDetailResponse>(null!);
    }

    private sealed class NoopOperatingHoursReader : IOperatingHoursReader
    {
        public Task<IReadOnlyDictionary<DayOfWeek, IReadOnlyList<EffectiveTimeRange>>> GetWeeklyHoursAsync(Guid businessId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<bool> IsHolidayAsync(Guid businessId, DateOnly date, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<EffectiveDateSchedule> GetEffectiveScheduleForDateAsync(Guid businessId, DateOnly date, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private sealed class NoopAvailabilityStore : IAvailabilityQueryStore
    {
        public Task<AvailabilityBusinessInfo?> GetActiveBusinessAsync(Guid businessId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<IReadOnlyDictionary<Guid, AvailabilityServiceInfo>> GetActiveServicesAsync(Guid businessId, IReadOnlyCollection<Guid> serviceIds, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<AvailabilityStaffContext> LoadStaffAvailabilityContextAsync(Guid businessId, IReadOnlyCollection<Guid> serviceIds, IReadOnlyCollection<Guid> explicitStaffIds, DayOfWeek dayOfWeek, UtcTimeInterval dayBoundsUtc, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class NoopIntervalResolver : IStaffFreeIntervalResolver
    {
        public UtcTimeInterval GetBusinessDayBoundsUtc(DateOnly date, string businessTimeZoneId) => throw new NotSupportedException();
        public IReadOnlyList<UtcTimeInterval> ResolveFreeIntervals(StaffFreeIntervalRequest request) => throw new NotSupportedException();
    }
}
