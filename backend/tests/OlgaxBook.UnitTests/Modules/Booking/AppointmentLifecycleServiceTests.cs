using OlgaxBook.Application.BusinessManagement.OperatingHours.Abstractions;
using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;
using OlgaxBook.Application.BusinessManagement.Settings.Contracts;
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
        var store = new FakeLifecycleStore(businessId, appointmentId, AppointmentStatus.Pending, Guid.NewGuid(), Guid.NewGuid());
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
        var store = new FakeLifecycleStore(businessId, appointmentId, AppointmentStatus.Confirmed, Guid.NewGuid(), Guid.NewGuid());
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
        var store = new FakeLifecycleStore(businessId, appointmentId, AppointmentStatus.Pending, Guid.NewGuid(), Guid.NewGuid());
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
        var store = new FakeLifecycleStore(businessId, appointmentId, currentStatus, Guid.NewGuid(), Guid.NewGuid());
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
        var store = new FakeLifecycleStore(businessId, appointmentId, AppointmentStatus.Pending, Guid.NewGuid(), assignedStaffId)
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

    [Fact]
    public async Task RescheduleAsync_ValidSlot_UpdatesScheduleWithSelfExclusionAndEmitsEvents()
    {
        var businessId = Guid.NewGuid();
        var appointmentId = Guid.NewGuid();
        var serviceId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var oldStart = DateTimeOffset.UtcNow.AddDays(2);
        var newStart = oldStart.AddHours(1);
        var store = new FakeLifecycleStore(businessId, appointmentId, AppointmentStatus.Confirmed, serviceId, staffId, oldStart);
        var publisher = new RecordingEventPublisher();
        var intervalResolver = new FakeIntervalResolver();
        var matcher = new FakeSequentialMatcher(new AvailableBookingSlot(
            newStart,
            newStart.AddMinutes(45),
            [new MatchedServiceSegment(serviceId, 1, newStart, newStart.AddMinutes(45), staffId)]));
        var sut = CreateSut(store, publisher, BusinessRole.Owner, userId, intervalResolver, matcher);

        await sut.RescheduleAsync(businessId, appointmentId, new RescheduleAppointmentRequest(newStart, Reason: "  Customer asked for later  "));

        Assert.True(store.RescheduleCalled);
        Assert.Equal(newStart, store.LastRescheduledStartUtc);
        Assert.Equal(newStart.AddMinutes(45), store.LastRescheduledEndUtc);
        Assert.Equal(appointmentId, intervalResolver.LastRequest?.ExcludeAppointmentId);

        var rescheduledEvent = Assert.Single(publisher.Events.OfType<AppointmentRescheduledEvent>());
        Assert.Equal(oldStart, rescheduledEvent.PreviousStartAtUtc);
        Assert.Equal(newStart, rescheduledEvent.NewStartAtUtc);

        var auditEvent = Assert.Single(publisher.Events.OfType<BusinessAuditEvent>());
        Assert.Equal("appointment.rescheduled", auditEvent.Action);
        Assert.Contains("Customer asked for later", auditEvent.MetadataJson);
    }

    [Fact]
    public async Task RescheduleAsync_MissingStartsAt_ThrowsValidationException()
    {
        var store = new FakeLifecycleStore(Guid.NewGuid(), Guid.NewGuid(), AppointmentStatus.Pending, Guid.NewGuid(), Guid.NewGuid());
        var publisher = new RecordingEventPublisher();
        var sut = CreateSut(store, publisher, BusinessRole.Owner, Guid.NewGuid());

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            sut.RescheduleAsync(Guid.NewGuid(), Guid.NewGuid(), new RescheduleAppointmentRequest(default)));

        Assert.Contains("startsAtUtc", ex.Errors.Keys);
        Assert.False(store.RescheduleCalled);
    }

    [Fact]
    public async Task RescheduleAsync_ReasonTooLong_ThrowsValidationException()
    {
        var store = new FakeLifecycleStore(Guid.NewGuid(), Guid.NewGuid(), AppointmentStatus.Pending, Guid.NewGuid(), Guid.NewGuid());
        var publisher = new RecordingEventPublisher();
        var sut = CreateSut(store, publisher, BusinessRole.Owner, Guid.NewGuid());

        var ex = await Assert.ThrowsAsync<AppValidationException>(() =>
            sut.RescheduleAsync(
                Guid.NewGuid(),
                Guid.NewGuid(),
                new RescheduleAppointmentRequest(
                    DateTimeOffset.UtcNow.AddDays(1),
                    Reason: new string('x', AppointmentLifecycleService.MaxRescheduleReasonLength + 1))));

        Assert.Contains("reason", ex.Errors.Keys);
        Assert.False(store.RescheduleCalled);
        Assert.Empty(publisher.Events);
    }

    [Theory]
    [InlineData(AppointmentStatus.Completed)]
    [InlineData(AppointmentStatus.Cancelled)]
    [InlineData(AppointmentStatus.NoShow)]
    public async Task RescheduleAsync_TerminalStatus_ThrowsConflictException(AppointmentStatus status)
    {
        var businessId = Guid.NewGuid();
        var appointmentId = Guid.NewGuid();
        var store = new FakeLifecycleStore(businessId, appointmentId, status, Guid.NewGuid(), Guid.NewGuid());
        var publisher = new RecordingEventPublisher();
        var sut = CreateSut(store, publisher, BusinessRole.Owner, Guid.NewGuid());

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            sut.RescheduleAsync(businessId, appointmentId, new RescheduleAppointmentRequest(DateTimeOffset.UtcNow.AddDays(1))));

        Assert.Equal("APPOINTMENT_NOT_MODIFIABLE", ex.ErrorCode);
        Assert.False(store.RescheduleCalled);
        Assert.Empty(publisher.Events);
    }

    [Fact]
    public async Task RescheduleAsync_SlotUnavailable_ThrowsConflictException()
    {
        var businessId = Guid.NewGuid();
        var appointmentId = Guid.NewGuid();
        var serviceId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var store = new FakeLifecycleStore(businessId, appointmentId, AppointmentStatus.Pending, serviceId, staffId);
        var publisher = new RecordingEventPublisher();
        var sut = CreateSut(store, publisher, BusinessRole.Owner, Guid.NewGuid(), new FakeIntervalResolver(), new FakeSequentialMatcher(null));

        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            sut.RescheduleAsync(businessId, appointmentId, new RescheduleAppointmentRequest(DateTimeOffset.UtcNow.AddDays(1))));

        Assert.Equal("SLOT_UNAVAILABLE", ex.ErrorCode);
        Assert.False(store.RescheduleCalled);
        Assert.Empty(publisher.Events);
    }

    [Fact]
    public async Task RescheduleAsync_StaffReassigningToAnotherStaff_ThrowsForbiddenException()
    {
        var businessId = Guid.NewGuid();
        var appointmentId = Guid.NewGuid();
        var serviceId = Guid.NewGuid();
        var ownStaffId = Guid.NewGuid();
        var otherStaffId = Guid.NewGuid();
        var store = new FakeLifecycleStore(businessId, appointmentId, AppointmentStatus.Confirmed, serviceId, ownStaffId)
        {
            LinkedStaffId = ownStaffId
        };
        var publisher = new RecordingEventPublisher();
        var sut = CreateSut(store, publisher, BusinessRole.Staff, Guid.NewGuid());

        await Assert.ThrowsAsync<ForbiddenException>(() =>
            sut.RescheduleAsync(
                businessId,
                appointmentId,
                new RescheduleAppointmentRequest(
                    DateTimeOffset.UtcNow.AddDays(1),
                    [new AppointmentSegmentStaffAssignment(1, otherStaffId)])));

        Assert.False(store.RescheduleCalled);
        Assert.Empty(publisher.Events);
    }

    private static AppointmentLifecycleService CreateSut(
        FakeLifecycleStore store,
        RecordingEventPublisher publisher,
        BusinessRole role,
        Guid userId,
        FakeIntervalResolver? intervalResolver = null,
        FakeSequentialMatcher? matcher = null)
        => new(
            store,
            new FakeAuthService(role, userId),
            new FakeCurrentUser(userId),
            new FakeQueryService(),
            new FakeSettingsReader(),
            new FakeOperatingHoursReader(),
            new FakeAvailabilityStore(store.ServiceId, store.StaffMemberId),
            intervalResolver ?? new FakeIntervalResolver(),
            matcher ?? new FakeSequentialMatcher(null),
            publisher,
            new NoopAuditLogWriter());

    private sealed class FakeLifecycleStore : IAppointmentLifecycleStore
    {
        private readonly Guid _businessId;
        private readonly Guid _appointmentId;
        private readonly AppointmentStatus _status;
        private readonly DateTimeOffset _startAtUtc;

        public FakeLifecycleStore(
            Guid businessId,
            Guid appointmentId,
            AppointmentStatus status,
            Guid serviceId,
            Guid staffMemberId,
            DateTimeOffset? startAtUtc = null)
        {
            _businessId = businessId;
            _appointmentId = appointmentId;
            _status = status;
            ServiceId = serviceId;
            StaffMemberId = staffMemberId;
            _startAtUtc = startAtUtc ?? DateTimeOffset.UtcNow.AddDays(1);
        }

        public Guid ServiceId { get; }
        public Guid StaffMemberId { get; }
        public Guid? LinkedStaffId { get; set; }
        public bool CancelCalled { get; private set; }
        public string? LastCancellationReason { get; private set; }
        public DateTimeOffset? LastCancelledAtUtc { get; private set; }
        public bool RescheduleCalled { get; private set; }
        public DateTimeOffset? LastRescheduledStartUtc { get; private set; }
        public DateTimeOffset? LastRescheduledEndUtc { get; private set; }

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
                        _startAtUtc,
                        [new LockedAppointmentSegment(Guid.NewGuid(), ServiceId, 1, StaffMemberId, _startAtUtc, _startAtUtc.AddMinutes(45), 45)])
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

        public Task<RescheduleLockInputs?> GetRescheduleLockInputsAsync(Guid businessId, Guid appointmentId, CancellationToken cancellationToken = default)
            => Task.FromResult<RescheduleLockInputs?>(
                businessId == _businessId && appointmentId == _appointmentId
                    ? new RescheduleLockInputs([ServiceId], [StaffMemberId])
                    : null);

        public async Task<RescheduleLockResult> AcquireRescheduleLocksAsync(
            Guid businessId,
            Guid appointmentId,
            IReadOnlyCollection<Guid> serviceIds,
            IReadOnlyCollection<Guid> staffMemberIds,
            CancellationToken cancellationToken = default)
        {
            var appt = await LockAppointmentForUpdateAsync(businessId, appointmentId, cancellationToken);
            var activeSet = staffMemberIds.ToHashSet();
            var eligible = serviceIds.ToDictionary(id => id, _ => (IReadOnlySet<Guid>)activeSet);
            return new RescheduleLockResult(true, appt, new StaffEligibilityCheckResult(activeSet, eligible));
        }

        public Task UpdateRescheduledScheduleAsync(
            Guid businessId,
            Guid appointmentId,
            DateTimeOffset newStartAtUtc,
            DateTimeOffset newEndAtUtc,
            IReadOnlyList<RescheduledSegmentWindow> segments,
            DateTimeOffset updatedAtUtc,
            CancellationToken cancellationToken = default)
        {
            RescheduleCalled = true;
            LastRescheduledStartUtc = newStartAtUtc;
            LastRescheduledEndUtc = newEndAtUtc;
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

    private sealed class FakeSettingsReader : IBusinessSettingsReader
    {
        public Task<EffectiveBusinessSettings> GetEffectiveSettingsAsync(Guid businessId, CancellationToken cancellationToken = default)
            => Task.FromResult(new EffectiveBusinessSettings(
                new BookingPoliciesDto(true, 60, 60, 30, 24, false),
                new NotificationPoliciesDto(true, true, true, 24)));
    }

    private sealed class FakeOperatingHoursReader : IOperatingHoursReader
    {
        public Task<IReadOnlyDictionary<DayOfWeek, IReadOnlyList<EffectiveTimeRange>>> GetWeeklyHoursAsync(Guid businessId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<bool> IsHolidayAsync(Guid businessId, DateOnly date, CancellationToken cancellationToken = default)
            => Task.FromResult(false);

        public Task<EffectiveDateSchedule> GetEffectiveScheduleForDateAsync(Guid businessId, DateOnly date, CancellationToken cancellationToken = default)
            => Task.FromResult(new EffectiveDateSchedule(date, false, null, [new EffectiveTimeRange(new TimeOnly(9, 0), new TimeOnly(18, 0))]));
    }

    private sealed class FakeAvailabilityStore(Guid serviceId, Guid staffId) : IAvailabilityQueryStore
    {
        public Task<AvailabilityBusinessInfo?> GetActiveBusinessAsync(Guid businessId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<IReadOnlyDictionary<Guid, AvailabilityServiceInfo>> GetActiveServicesAsync(Guid businessId, IReadOnlyCollection<Guid> serviceIds, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<AvailabilityStaffContext> LoadStaffAvailabilityContextAsync(Guid businessId, IReadOnlyCollection<Guid> serviceIds, IReadOnlyCollection<Guid> explicitStaffIds, DayOfWeek dayOfWeek, UtcTimeInterval dayBoundsUtc, CancellationToken cancellationToken = default)
            => Task.FromResult(new AvailabilityStaffContext(
                new Dictionary<Guid, IReadOnlyList<Guid>> { [serviceId] = [staffId] },
                new HashSet<Guid> { staffId },
                new Dictionary<Guid, IReadOnlyList<StaffScheduleWindow>>(),
                new Dictionary<Guid, IReadOnlyList<StaffExceptionWindow>>(),
                new Dictionary<Guid, IReadOnlyList<BookedSegmentWindow>>()));
    }

    private sealed class FakeIntervalResolver : IStaffFreeIntervalResolver
    {
        public StaffFreeIntervalRequest? LastRequest { get; private set; }

        public UtcTimeInterval GetBusinessDayBoundsUtc(DateOnly date, string businessTimeZoneId)
            => new(new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero), new DateTimeOffset(date.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero));

        public IReadOnlyList<UtcTimeInterval> ResolveFreeIntervals(StaffFreeIntervalRequest request)
        {
            LastRequest = request;
            return [];
        }
    }

    private sealed class FakeSequentialMatcher(AvailableBookingSlot? result) : ISequentialAvailabilityMatcher
    {
        public IReadOnlyList<AvailableBookingSlot> FindAvailableSlots(SequentialAvailabilityRequest request)
            => throw new NotSupportedException();

        public AvailableBookingSlot? TryMatchSlotAt(SequentialAvailabilityRequest request, DateTimeOffset requestedStartAtUtc)
            => result;
    }

    private sealed class NoopAuditLogWriter : IBusinessAuditLogWriter
    {
        public Task WriteAsync(
            Guid businessId,
            Guid? actorUserId,
            string action,
            string entityType,
            Guid? entityId,
            object? metadata,
            DateTimeOffset occurredAtUtc,
            CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }
}
