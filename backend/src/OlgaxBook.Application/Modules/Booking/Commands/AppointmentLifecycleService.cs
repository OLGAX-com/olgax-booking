using System.Text.Json;

using OlgaxBook.Application.BusinessManagement.OperatingHours.Abstractions;
using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Events;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Common.Validation;
using OlgaxBook.Application.Modules.Booking.Availability;
using OlgaxBook.Application.Modules.Booking.Queries;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.Application.Modules.Booking.Commands;

/// <summary>
/// Implements <see cref="IAppointmentLifecycleService"/> (<c>M2-F07</c> / <c>OLGAXBOOK-41</c>):
/// enforces <c>D2</c> RBAC, <c>D4</c> state transitions, staff eligibility &amp; conflict checks under
/// <c>FOR UPDATE</c> row locks, snapshot/payment immutability, and post-commit <see cref="BusinessAuditEvent"/> emission.
/// </summary>
public sealed class AppointmentLifecycleService : IAppointmentLifecycleService
{
    public const int MaxCancellationReasonLength = 1000;
    public const int MaxRescheduleReasonLength = 1000;

    private const int MaxRescheduleLockRetries = 3;
    private const string AppointmentNotFoundMessage = "Appointment was not found.";
    private const string AppointmentNotFoundCode = "APPOINTMENT_NOT_FOUND";
    private const string InvalidTransitionCode = "INVALID_STATUS_TRANSITION";
    private const string AppointmentNotModifiableCode = "APPOINTMENT_NOT_MODIFIABLE";
    private const string StaffUnavailableMessage = "The selected staff member is unavailable for this time window.";
    private const string StaffUnavailableCode = "STAFF_UNAVAILABLE";
    private const string SlotUnavailableMessage = "The requested time slot is no longer available.";
    private const string SlotUnavailableCode = "SLOT_UNAVAILABLE";
    private const string StaffOwnScopeForbiddenMessage =
        "Staff members may only manage their assigned appointments.";
    private const string StaffReassignForbiddenMessage =
        "Staff members may not reassign appointments to another staff member.";

    private readonly IAppointmentLifecycleStore _store;
    private readonly IBusinessAuthorizationService _authorizationService;
    private readonly ICurrentUser _currentUser;
    private readonly IAppointmentQueryService _appointmentQueryService;
    private readonly IBusinessSettingsReader _settingsReader;
    private readonly IOperatingHoursReader _operatingHoursReader;
    private readonly IAvailabilityQueryStore _availabilityStore;
    private readonly IStaffFreeIntervalResolver _intervalResolver;
    private readonly ISequentialAvailabilityMatcher _sequentialMatcher;
    private readonly IEventPublisher _eventPublisher;
    private readonly IBusinessAuditLogWriter _auditLogWriter;

    public AppointmentLifecycleService(
        IAppointmentLifecycleStore store,
        IBusinessAuthorizationService authorizationService,
        ICurrentUser currentUser,
        IAppointmentQueryService appointmentQueryService,
        IBusinessSettingsReader settingsReader,
        IOperatingHoursReader operatingHoursReader,
        IAvailabilityQueryStore availabilityStore,
        IStaffFreeIntervalResolver intervalResolver,
        ISequentialAvailabilityMatcher sequentialMatcher,
        IEventPublisher eventPublisher,
        IBusinessAuditLogWriter auditLogWriter)
    {
        _store = store;
        _authorizationService = authorizationService;
        _currentUser = currentUser;
        _appointmentQueryService = appointmentQueryService;
        _settingsReader = settingsReader;
        _operatingHoursReader = operatingHoursReader;
        _availabilityStore = availabilityStore;
        _intervalResolver = intervalResolver;
        _sequentialMatcher = sequentialMatcher;
        _eventPublisher = eventPublisher;
        _auditLogWriter = auditLogWriter;
    }

    public Task<AppointmentDetailResponse> ConfirmAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default)
        => TransitionStatusAsync(
            businessId,
            appointmentId,
            AppointmentStatus.Confirmed,
            "appointment.confirmed",
            cancellationToken);

    public Task<AppointmentDetailResponse> CompleteAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default)
        => TransitionStatusAsync(
            businessId,
            appointmentId,
            AppointmentStatus.Completed,
            "appointment.completed",
            cancellationToken);

    public Task<AppointmentDetailResponse> MarkNoShowAsync(
        Guid businessId,
        Guid appointmentId,
        CancellationToken cancellationToken = default)
        => TransitionStatusAsync(
            businessId,
            appointmentId,
            AppointmentStatus.NoShow,
            "appointment.no_show",
            cancellationToken);

    public async Task<AppointmentDetailResponse> CancelAsync(
        Guid businessId,
        Guid appointmentId,
        CancelAppointmentRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        var membership = await _authorizationService.AuthorizeAsync(
            businessId,
            BusinessPermissions.AppointmentsManage,
            cancellationToken);

        var normalizedReason = string.IsNullOrWhiteSpace(request?.CancellationReason)
            ? null
            : request.CancellationReason.Trim();

        if (normalizedReason is not null && normalizedReason.Length > MaxCancellationReasonLength)
        {
            throw AppValidationException.ForField(
                "cancellationReason",
                $"Cancellation reason must not exceed {MaxCancellationReasonLength} characters.");
        }

        if (appointmentId == Guid.Empty)
        {
            throw new NotFoundException(AppointmentNotFoundMessage, AppointmentNotFoundCode);
        }

        var actorUserId = _currentUser.UserId ?? membership.UserId;

        var result = await _store.ExecuteInTransactionAsync(async ct =>
        {
            var locked = await _store.LockAppointmentForUpdateAsync(businessId, appointmentId, ct)
                ?? throw new NotFoundException(AppointmentNotFoundMessage, AppointmentNotFoundCode);

            if (membership.Role == BusinessRole.Staff)
            {
                var linkedStaffId = await _store.GetLinkedStaffMemberIdAsync(
                    businessId,
                    actorUserId,
                    ct);

                if (!linkedStaffId.HasValue ||
                    !locked.Segments.Any(s => s.StaffMemberId == linkedStaffId.Value))
                {
                    throw new ForbiddenException(StaffOwnScopeForbiddenMessage);
                }
            }

            if (!AppointmentStatusTransitions.CanTransition(locked.Status, AppointmentStatus.Cancelled))
            {
                throw new ConflictException(
                    $"Cannot transition appointment from '{locked.Status}' to '{AppointmentStatus.Cancelled}'.",
                    InvalidTransitionCode);
            }

            var nowUtc = DateTimeOffset.UtcNow;
            await _store.CancelAppointmentAsync(businessId, appointmentId, normalizedReason, nowUtc, ct);

            await _auditLogWriter.WriteAsync(
                businessId: businessId,
                actorUserId: actorUserId,
                action: "Cancelled",
                entityType: "Appointment",
                entityId: appointmentId,
                metadata: new
                {
                    @event = "cancelled",
                    previousStatus = locked.Status.ToString(),
                    newStatus = AppointmentStatus.Cancelled.ToString(),
                    hasReason = normalizedReason is not null
                },
                occurredAtUtc: nowUtc,
                cancellationToken: ct);

            return (PreviousStatus: locked.Status, OccurredAtUtc: nowUtc);
        }, cancellationToken);

        await _eventPublisher.PublishAsync(
            new AppointmentCancelledEvent(
                BusinessId: businessId,
                AppointmentId: appointmentId,
                CancellationReason: normalizedReason,
                OccurredAtUtc: result.OccurredAtUtc),
            cancellationToken);

        await _eventPublisher.PublishAsync(
            new BusinessAuditEvent(
                BusinessId: businessId,
                ActorUserId: actorUserId,
                Action: "appointment.cancelled",
                EntityType: "Appointment",
                EntityId: appointmentId,
                MetadataJson: JsonSerializer.Serialize(new
                {
                    previousStatus = result.PreviousStatus.ToString(),
                    newStatus = AppointmentStatus.Cancelled.ToString(),
                    hasReason = normalizedReason is not null
                }),
                OccurredAtUtc: result.OccurredAtUtc),
            cancellationToken);

        return await _appointmentQueryService.GetByIdAsync(businessId, appointmentId, cancellationToken);
    }

    public async Task<AppointmentDetailResponse> RescheduleAsync(
        Guid businessId,
        Guid appointmentId,
        RescheduleAppointmentRequest request,
        CancellationToken cancellationToken = default)
    {
        var membership = await _authorizationService.AuthorizeAsync(
            businessId,
            BusinessPermissions.AppointmentsManage,
            cancellationToken);

        var normalizedReason = ValidateRescheduleRequest(request);

        if (appointmentId == Guid.Empty)
        {
            throw new NotFoundException(AppointmentNotFoundMessage, AppointmentNotFoundCode);
        }

        var actorUserId = _currentUser.UserId ?? membership.UserId;
        var newStartsAtUtc = request.StartsAtUtc.ToUniversalTime();
        var overrideStaffIds = request.StaffAssignments is { Count: > 0 }
            ? request.StaffAssignments.Select(a => a.StaffMemberId).Distinct().ToArray()
            : [];

        (bool NeedsRetry, DateTimeOffset PreviousStartAtUtc, DateTimeOffset NewStartAtUtc, DateTimeOffset NewEndAtUtc, DateTimeOffset OccurredAtUtc) outcome = default;

        for (var attempt = 1; attempt <= MaxRescheduleLockRetries; attempt++)
        {
            var lockInputs = await _store.GetRescheduleLockInputsAsync(businessId, appointmentId, cancellationToken)
                ?? throw new NotFoundException(AppointmentNotFoundMessage, AppointmentNotFoundCode);

            var lockedServiceIdSet = lockInputs.ServiceIds.ToHashSet();
            var unionStaffIds = lockInputs.ExistingStaffIds
                .Concat(overrideStaffIds)
                .Distinct()
                .ToArray();
            var lockedStaffIdSet = unionStaffIds.ToHashSet();

            outcome = await _store.ExecuteInTransactionAsync(async ct =>
            {
                var lockResult = await _store.AcquireRescheduleLocksAsync(
                    businessId,
                    appointmentId,
                    lockInputs.ServiceIds,
                    unionStaffIds,
                    ct);

                if (!lockResult.BusinessActive || lockResult.Appointment is null)
                {
                    throw new NotFoundException(AppointmentNotFoundMessage, AppointmentNotFoundCode);
                }

                var locked = lockResult.Appointment;

                // §12: verify concurrent reassignment did not introduce an unlocked staff or service row.
                var drifted = locked.Segments.Any(s =>
                    !lockedServiceIdSet.Contains(s.ServiceId) ||
                    !lockedStaffIdSet.Contains(s.StaffMemberId));

                if (drifted)
                {
                    return (NeedsRetry: true, PreviousStartAtUtc: default, NewStartAtUtc: default, NewEndAtUtc: default, OccurredAtUtc: default);
                }

                if (membership.Role == BusinessRole.Staff)
                {
                    var linkedStaffId = await _store.GetLinkedStaffMemberIdAsync(
                        businessId,
                        actorUserId,
                        ct);

                    if (!linkedStaffId.HasValue ||
                        !locked.Segments.Any(s => s.StaffMemberId == linkedStaffId.Value))
                    {
                        throw new ForbiddenException(StaffOwnScopeForbiddenMessage);
                    }
                }

                if (!AppointmentStatusTransitions.CanReschedule(locked.Status))
                {
                    throw new ConflictException(
                        $"Cannot reschedule appointment when status is '{locked.Status}'.",
                        AppointmentNotModifiableCode);
                }

                var orderedSegments = locked.Segments
                    .OrderBy(s => s.SequenceOrder)
                    .ToArray();
                var segmentsBySeq = orderedSegments.ToDictionary(s => s.SequenceOrder);
                var targetStaffBySeq = orderedSegments.ToDictionary(s => s.SequenceOrder, s => s.StaffMemberId);

                if (request.StaffAssignments is { Count: > 0 })
                {
                    foreach (var assignment in request.StaffAssignments)
                    {
                        if (!segmentsBySeq.TryGetValue(assignment.SequenceOrder, out var existingSegment))
                        {
                            throw AppValidationException.ForField(
                                "staffAssignments",
                                $"Service segment with sequenceOrder {assignment.SequenceOrder} does not exist on this appointment.");
                        }

                        if (membership.Role == BusinessRole.Staff &&
                            assignment.StaffMemberId != existingSegment.StaffMemberId)
                        {
                            throw new ForbiddenException(StaffReassignForbiddenMessage);
                        }

                        if (!lockResult.StaffEligibility.ActiveStaffIds.Contains(assignment.StaffMemberId))
                        {
                            throw AppValidationException.ForField(
                                "staffAssignments",
                                "One or more selected staff members are invalid or inactive.");
                        }

                        if (!lockResult.StaffEligibility.EligibleStaffByService.TryGetValue(existingSegment.ServiceId, out var eligible) ||
                            !eligible.Contains(assignment.StaffMemberId))
                        {
                            throw AppValidationException.ForField(
                                "staffAssignments",
                                "One or more selected staff members are not assigned to perform the requested service.");
                        }

                        targetStaffBySeq[assignment.SequenceOrder] = assignment.StaffMemberId;
                    }
                }

                var timeZone = BusinessTimeZoneConverter.ResolveTimeZone(locked.BusinessTimeZoneId);
                var localStart = TimeZoneInfo.ConvertTime(newStartsAtUtc, timeZone);
                var localDate = DateOnly.FromDateTime(localStart.DateTime);

                var effectiveSettings = await _settingsReader.GetEffectiveSettingsAsync(businessId, ct);
                var operatingSchedule = await _operatingHoursReader.GetEffectiveScheduleForDateAsync(
                    businessId,
                    localDate,
                    ct);

                if (operatingSchedule.IsHoliday || operatingSchedule.Periods.Count == 0)
                {
                    throw new ConflictException(SlotUnavailableMessage, SlotUnavailableCode);
                }

                var dayBoundsUtc = _intervalResolver.GetBusinessDayBoundsUtc(
                    localDate,
                    locked.BusinessTimeZoneId);

                var targetServiceIds = orderedSegments.Select(s => s.ServiceId).Distinct().ToArray();
                var targetStaffIds = targetStaffBySeq.Values.Distinct().ToArray();

                var staffContext = await _availabilityStore.LoadStaffAvailabilityContextAsync(
                    businessId,
                    targetServiceIds,
                    targetStaffIds,
                    localDate.DayOfWeek,
                    dayBoundsUtc,
                    ct);

                var staffFreeIntervals = new Dictionary<Guid, IReadOnlyList<UtcTimeInterval>>(targetStaffIds.Length);
                foreach (var staffId in targetStaffIds)
                {
                    var schedules = staffContext.SchedulesByStaff.TryGetValue(staffId, out var s) ? s : [];
                    var exceptions = staffContext.ExceptionsByStaff.TryGetValue(staffId, out var e) ? e : [];
                    var bookings = staffContext.BookedSegmentsByStaff.TryGetValue(staffId, out var b) ? b : [];

                    staffFreeIntervals[staffId] = _intervalResolver.ResolveFreeIntervals(
                        new StaffFreeIntervalRequest(
                            Date: localDate,
                            BusinessTimeZoneId: locked.BusinessTimeZoneId,
                            BusinessOperatingSchedule: operatingSchedule,
                            StaffSchedules: schedules,
                            StaffExceptions: exceptions,
                            BookedSegments: bookings,
                            ExcludeAppointmentId: appointmentId));
                }

                var requestedSegments = orderedSegments
                    .Select(seg =>
                    {
                        var assignedStaffId = targetStaffBySeq[seg.SequenceOrder];
                        IReadOnlyList<Guid> eligibleStaff = staffContext.ActiveStaffIds.Contains(assignedStaffId)
                            ? [assignedStaffId]
                            : [];

                        return new RequestedServiceSegment(
                            ServiceId: seg.ServiceId,
                            DurationMinutes: seg.DurationMinutesSnapshot,
                            PreferredStaffMemberId: assignedStaffId,
                            EligibleStaffMemberIds: eligibleStaff);
                    })
                    .ToArray();

                var nowUtc = DateTimeOffset.UtcNow;
                var matchedSlot = _sequentialMatcher.TryMatchSlotAt(
                    new SequentialAvailabilityRequest(
                        Date: localDate,
                        BusinessTimeZoneId: locked.BusinessTimeZoneId,
                        Services: requestedSegments,
                        StaffFreeIntervals: staffFreeIntervals,
                        SlotIntervalMinutes: effectiveSettings.BookingPolicies.SlotIntervalMinutes,
                        MinLeadTimeMinutes: 0,
                        MaxAdvanceDays: effectiveSettings.BookingPolicies.MaxAdvanceDays,
                        ReferenceUtcNow: nowUtc),
                    newStartsAtUtc);

                if (matchedSlot is null)
                {
                    throw new ConflictException(SlotUnavailableMessage, SlotUnavailableCode);
                }

                var updatedSegments = orderedSegments
                    .Select((seg, index) =>
                    {
                        var matchedSegment = matchedSlot.Segments[index];
                        return new RescheduledSegmentWindow(
                            SequenceOrder: seg.SequenceOrder,
                            StaffMemberId: matchedSegment.StaffMemberId,
                            StartAtUtc: matchedSegment.StartsAtUtc,
                            EndAtUtc: matchedSegment.EndsAtUtc);
                    })
                    .ToArray();

                await _store.UpdateRescheduledScheduleAsync(
                    businessId,
                    appointmentId,
                    matchedSlot.StartsAtUtc,
                    matchedSlot.EndsAtUtc,
                    updatedSegments,
                    nowUtc,
                    ct);

                await _auditLogWriter.WriteAsync(
                    businessId: businessId,
                    actorUserId: actorUserId,
                    action: "Updated",
                    entityType: "Appointment",
                    entityId: appointmentId,
                    metadata: new
                    {
                        @event = "rescheduled",
                        previousStartAtUtc = locked.StartAtUtc,
                        newStartAtUtc = matchedSlot.StartsAtUtc,
                        newEndAtUtc = matchedSlot.EndsAtUtc,
                        hasReason = normalizedReason is not null
                    },
                    occurredAtUtc: nowUtc,
                    cancellationToken: ct);

                return (
                    NeedsRetry: false,
                    PreviousStartAtUtc: locked.StartAtUtc,
                    NewStartAtUtc: matchedSlot.StartsAtUtc,
                    NewEndAtUtc: matchedSlot.EndsAtUtc,
                    OccurredAtUtc: nowUtc);
            }, cancellationToken);

            if (!outcome.NeedsRetry)
            {
                break;
            }
        }

        if (outcome.NeedsRetry)
        {
            throw new ConflictException(SlotUnavailableMessage, SlotUnavailableCode);
        }

        await _eventPublisher.PublishAsync(
            new AppointmentRescheduledEvent(
                BusinessId: businessId,
                AppointmentId: appointmentId,
                PreviousStartAtUtc: outcome.PreviousStartAtUtc,
                NewStartAtUtc: outcome.NewStartAtUtc,
                OccurredAtUtc: outcome.OccurredAtUtc),
            cancellationToken);

        await _eventPublisher.PublishAsync(
            new BusinessAuditEvent(
                BusinessId: businessId,
                ActorUserId: actorUserId,
                Action: "appointment.rescheduled",
                EntityType: "Appointment",
                EntityId: appointmentId,
                MetadataJson: JsonSerializer.Serialize(new
                {
                    previousStartAtUtc = outcome.PreviousStartAtUtc,
                    newStartAtUtc = outcome.NewStartAtUtc,
                    newEndAtUtc = outcome.NewEndAtUtc,
                    reason = normalizedReason
                }),
                OccurredAtUtc: outcome.OccurredAtUtc),
            cancellationToken);

        return await _appointmentQueryService.GetByIdAsync(businessId, appointmentId, cancellationToken);
    }

    public async Task<AppointmentDetailResponse> ReassignStaffAsync(
        Guid businessId,
        Guid appointmentId,
        UpdateAppointmentStaffRequest request,
        CancellationToken cancellationToken = default)
    {
        var membership = await _authorizationService.AuthorizeAsync(
            businessId,
            BusinessPermissions.AppointmentsManageAll,
            cancellationToken);

        ValidateReassignRequest(request);

        if (appointmentId == Guid.Empty)
        {
            throw new NotFoundException(AppointmentNotFoundMessage, AppointmentNotFoundCode);
        }

        var actorUserId = _currentUser.UserId ?? membership.UserId;

        var auditResult = await _store.ExecuteInTransactionAsync(async ct =>
        {
            var locked = await _store.LockAppointmentForUpdateAsync(businessId, appointmentId, ct)
                ?? throw new NotFoundException(AppointmentNotFoundMessage, AppointmentNotFoundCode);

            if (!AppointmentStatusTransitions.CanReassignStaff(locked.Status))
            {
                throw new ConflictException(
                    $"Cannot reassign staff when appointment status is '{locked.Status}'.",
                    AppointmentNotModifiableCode);
            }

            var segmentsBySeq = locked.Segments.ToDictionary(s => s.SequenceOrder);

            foreach (var assignment in request.Assignments)
            {
                if (!segmentsBySeq.ContainsKey(assignment.SequenceOrder))
                {
                    throw AppValidationException.ForField(
                        "assignments",
                        $"Service segment with sequenceOrder {assignment.SequenceOrder} does not exist on this appointment.");
                }
            }

            var targetStaffIds = request.Assignments
                .Select(a => a.StaffMemberId)
                .Distinct()
                .ToArray();

            var serviceIds = request.Assignments
                .Select(a => segmentsBySeq[a.SequenceOrder].ServiceId)
                .Distinct()
                .ToArray();

            var eligibility = await _store.LockAndValidateStaffEligibilityAsync(
                businessId,
                targetStaffIds,
                serviceIds,
                ct);

            foreach (var assignment in request.Assignments)
            {
                var segment = segmentsBySeq[assignment.SequenceOrder];

                if (!eligibility.ActiveStaffIds.Contains(assignment.StaffMemberId))
                {
                    throw AppValidationException.ForField(
                        "assignments",
                        "One or more selected staff members are invalid or inactive.");
                }

                if (!eligibility.EligibleStaffByService.TryGetValue(segment.ServiceId, out var eligible) ||
                    !eligible.Contains(assignment.StaffMemberId))
                {
                    throw AppValidationException.ForField(
                        "assignments",
                        "One or more selected staff members are not assigned to perform the requested service.");
                }
            }

            // Build effective post-reassignment staff map across all segments of this appointment.
            var effectiveStaffBySeq = locked.Segments.ToDictionary(
                s => s.SequenceOrder,
                s => s.StaffMemberId);

            foreach (var assignment in request.Assignments)
            {
                effectiveStaffBySeq[assignment.SequenceOrder] = assignment.StaffMemberId;
            }

            // Reject intra-appointment overlaps assigned to the same staff member.
            for (var i = 0; i < locked.Segments.Count; i++)
            {
                for (var j = i + 1; j < locked.Segments.Count; j++)
                {
                    var left = locked.Segments[i];
                    var right = locked.Segments[j];

                    if (effectiveStaffBySeq[left.SequenceOrder] == effectiveStaffBySeq[right.SequenceOrder]
                        && left.StartAt < right.EndAt
                        && right.StartAt < left.EndAt)
                    {
                        throw new ConflictException(StaffUnavailableMessage, StaffUnavailableCode);
                    }
                }
            }

            var timeZone = BusinessTimeZoneConverter.ResolveTimeZone(locked.BusinessTimeZoneId);
            var changes = new List<object>();
            var updatedBySeq = new Dictionary<int, Guid>();

            foreach (var assignment in request.Assignments)
            {
                var segment = segmentsBySeq[assignment.SequenceOrder];
                if (assignment.StaffMemberId == segment.StaffMemberId)
                {
                    continue;
                }

                var localStart = TimeZoneInfo.ConvertTime(segment.StartAt.ToUniversalTime(), timeZone);
                var localDate = DateOnly.FromDateTime(localStart.DateTime);

                var operatingSchedule = await _operatingHoursReader.GetEffectiveScheduleForDateAsync(
                    businessId,
                    localDate,
                    ct);

                if (operatingSchedule.IsHoliday || operatingSchedule.Periods.Count == 0)
                {
                    throw new ConflictException(StaffUnavailableMessage, StaffUnavailableCode);
                }

                var dayBoundsUtc = _intervalResolver.GetBusinessDayBoundsUtc(
                    localDate,
                    locked.BusinessTimeZoneId);

                var staffContext = await _availabilityStore.LoadStaffAvailabilityContextAsync(
                    businessId,
                    [segment.ServiceId],
                    [assignment.StaffMemberId],
                    localDate.DayOfWeek,
                    dayBoundsUtc,
                    ct);

                var schedules = staffContext.SchedulesByStaff.TryGetValue(assignment.StaffMemberId, out var s) ? s : [];
                var exceptions = staffContext.ExceptionsByStaff.TryGetValue(assignment.StaffMemberId, out var e) ? e : [];
                var bookings = staffContext.BookedSegmentsByStaff.TryGetValue(assignment.StaffMemberId, out var b) ? b : [];

                var freeIntervals = _intervalResolver.ResolveFreeIntervals(
                    new StaffFreeIntervalRequest(
                        Date: localDate,
                        BusinessTimeZoneId: locked.BusinessTimeZoneId,
                        BusinessOperatingSchedule: operatingSchedule,
                        StaffSchedules: schedules,
                        StaffExceptions: exceptions,
                        BookedSegments: bookings,
                        ExcludeAppointmentId: appointmentId));

                var segStartUtc = segment.StartAt.ToUniversalTime();
                var segEndUtc = segment.EndAt.ToUniversalTime();
                var isCovered = freeIntervals.Any(
                    iv => iv.StartAtUtc <= segStartUtc && segEndUtc <= iv.EndAtUtc);

                if (!isCovered)
                {
                    throw new ConflictException(StaffUnavailableMessage, StaffUnavailableCode);
                }

                updatedBySeq[assignment.SequenceOrder] = assignment.StaffMemberId;
                changes.Add(new
                {
                    sequenceOrder = assignment.SequenceOrder,
                    previousStaffMemberId = segment.StaffMemberId,
                    newStaffMemberId = assignment.StaffMemberId
                });
            }

            var nowUtc = DateTimeOffset.UtcNow;

            if (updatedBySeq.Count > 0)
            {
                await _store.UpdateSegmentStaffAssignmentsAsync(
                    businessId,
                    appointmentId,
                    updatedBySeq,
                    nowUtc,
                    ct);

                await _auditLogWriter.WriteAsync(
                    businessId: businessId,
                    actorUserId: actorUserId,
                    action: "Updated",
                    entityType: "Appointment",
                    entityId: appointmentId,
                    metadata: new
                    {
                        @event = "staff_reassigned",
                        changeCount = changes.Count
                    },
                    occurredAtUtc: nowUtc,
                    cancellationToken: ct);
            }

            return (Changes: changes, OccurredAtUtc: nowUtc);
        }, cancellationToken);

        if (auditResult.Changes.Count > 0)
        {
            await _eventPublisher.PublishAsync(
                new BusinessAuditEvent(
                    BusinessId: businessId,
                    ActorUserId: actorUserId,
                    Action: "appointment.staff_reassigned",
                    EntityType: "Appointment",
                    EntityId: appointmentId,
                    MetadataJson: JsonSerializer.Serialize(new { changes = auditResult.Changes }),
                    OccurredAtUtc: auditResult.OccurredAtUtc),
                cancellationToken);
        }

        return await _appointmentQueryService.GetByIdAsync(businessId, appointmentId, cancellationToken);
    }

    private async Task<AppointmentDetailResponse> TransitionStatusAsync(
        Guid businessId,
        Guid appointmentId,
        AppointmentStatus targetStatus,
        string auditAction,
        CancellationToken cancellationToken)
    {
        var membership = await _authorizationService.AuthorizeAsync(
            businessId,
            BusinessPermissions.AppointmentsManage,
            cancellationToken);

        if (appointmentId == Guid.Empty)
        {
            throw new NotFoundException(AppointmentNotFoundMessage, AppointmentNotFoundCode);
        }

        var actorUserId = _currentUser.UserId ?? membership.UserId;

        var result = await _store.ExecuteInTransactionAsync(async ct =>
        {
            var locked = await _store.LockAppointmentForUpdateAsync(businessId, appointmentId, ct)
                ?? throw new NotFoundException(AppointmentNotFoundMessage, AppointmentNotFoundCode);

            if (membership.Role == BusinessRole.Staff)
            {
                var linkedStaffId = await _store.GetLinkedStaffMemberIdAsync(
                    businessId,
                    actorUserId,
                    ct);

                if (!linkedStaffId.HasValue ||
                    !locked.Segments.Any(s => s.StaffMemberId == linkedStaffId.Value))
                {
                    throw new ForbiddenException(StaffOwnScopeForbiddenMessage);
                }
            }

            if (!AppointmentStatusTransitions.CanTransition(locked.Status, targetStatus))
            {
                throw new ConflictException(
                    $"Cannot transition appointment from '{locked.Status}' to '{targetStatus}'.",
                    InvalidTransitionCode);
            }

            var nowUtc = DateTimeOffset.UtcNow;
            await _store.UpdateStatusAsync(businessId, appointmentId, targetStatus, nowUtc, ct);

            await _auditLogWriter.WriteAsync(
                businessId: businessId,
                actorUserId: actorUserId,
                action: "Updated",
                entityType: "Appointment",
                entityId: appointmentId,
                metadata: new
                {
                    @event = auditAction.Replace("appointment.", string.Empty, StringComparison.Ordinal),
                    previousStatus = locked.Status.ToString(),
                    newStatus = targetStatus.ToString()
                },
                occurredAtUtc: nowUtc,
                cancellationToken: ct);

            return (PreviousStatus: locked.Status, OccurredAtUtc: nowUtc);
        }, cancellationToken);

        await _eventPublisher.PublishAsync(
            new BusinessAuditEvent(
                BusinessId: businessId,
                ActorUserId: actorUserId,
                Action: auditAction,
                EntityType: "Appointment",
                EntityId: appointmentId,
                MetadataJson: JsonSerializer.Serialize(new
                {
                    previousStatus = result.PreviousStatus.ToString(),
                    newStatus = targetStatus.ToString()
                }),
                OccurredAtUtc: result.OccurredAtUtc),
            cancellationToken);

        return await _appointmentQueryService.GetByIdAsync(businessId, appointmentId, cancellationToken);
    }

    private static void ValidateReassignRequest(UpdateAppointmentStaffRequest? request)
    {
        var errors = new ValidationErrorBuilder();

        if (request is null || request.Assignments is null || request.Assignments.Count == 0)
        {
            errors.Add("assignments", "At least one staff assignment is required.");
            errors.ThrowIfHasErrors();
            return;
        }

        var seenSequenceOrders = new HashSet<int>();

        foreach (var assignment in request.Assignments)
        {
            if (assignment is null)
            {
                errors.Add("assignments", "Each assignment entry must be non-null.");
                break;
            }

            if (assignment.SequenceOrder <= 0)
            {
                errors.Add("assignments", "Each assignment must specify a positive sequenceOrder.");
                break;
            }

            if (!seenSequenceOrders.Add(assignment.SequenceOrder))
            {
                errors.Add("assignments", $"Duplicate sequenceOrder {assignment.SequenceOrder} is not allowed.");
                break;
            }

            if (assignment.StaffMemberId == Guid.Empty)
            {
                errors.Add("assignments", "Each assignment must specify a valid staffMemberId.");
                break;
            }
        }

        errors.ThrowIfHasErrors();
    }

    private static string? ValidateRescheduleRequest(RescheduleAppointmentRequest? request)
    {
        var errors = new ValidationErrorBuilder();

        if (request is null)
        {
            errors.Add("request", "Reschedule request payload is required.");
            errors.ThrowIfHasErrors();
            return null;
        }

        if (request.StartsAtUtc == default)
        {
            errors.Add("startsAtUtc", "A valid startsAtUtc timestamp is required.");
        }

        var normalizedReason = string.IsNullOrWhiteSpace(request.Reason)
            ? null
            : request.Reason.Trim();

        if (normalizedReason is not null && normalizedReason.Length > MaxRescheduleReasonLength)
        {
            errors.Add("reason", $"Reschedule reason must not exceed {MaxRescheduleReasonLength} characters.");
        }

        if (request.StaffAssignments is { Count: > 0 })
        {
            var seenSequenceOrders = new HashSet<int>();

            foreach (var assignment in request.StaffAssignments)
            {
                if (assignment is null)
                {
                    errors.Add("staffAssignments", "Each staff assignment entry must be non-null.");
                    break;
                }

                if (assignment.SequenceOrder <= 0)
                {
                    errors.Add("staffAssignments", "Each staff assignment must specify a positive sequenceOrder.");
                    break;
                }

                if (!seenSequenceOrders.Add(assignment.SequenceOrder))
                {
                    errors.Add("staffAssignments", $"Duplicate sequenceOrder {assignment.SequenceOrder} is not allowed.");
                    break;
                }

                if (assignment.StaffMemberId == Guid.Empty)
                {
                    errors.Add("staffAssignments", "Each staff assignment must specify a valid staffMemberId.");
                    break;
                }
            }
        }

        errors.ThrowIfHasErrors();
        return normalizedReason;
    }
}
