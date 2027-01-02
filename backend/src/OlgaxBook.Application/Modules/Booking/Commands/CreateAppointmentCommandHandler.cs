using OlgaxBook.Application.BusinessManagement.OperatingHours.Abstractions;
using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Events;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Common.Validation;
using OlgaxBook.Application.Modules.Booking.Availability;
using OlgaxBook.Application.Modules.ResourceManagement.Customers;
using OlgaxBook.Domain.Modules.Booking.Enums;

namespace OlgaxBook.Application.Modules.Booking.Commands;

/// <summary>
/// Implements <see cref="ICreateAppointmentHandler"/> (<c>M2-F03</c> / Task 34):
/// validates active catalog/staff &amp; business policies, resolves exact sequential slot
/// availability via <see cref="ISequentialAvailabilityMatcher"/>, deduplicates the customer
/// via <see cref="IBusinessCustomerService"/> (<c>D7</c>), computes server-authoritative
/// totals &amp; snapshots (<c>D6</c>, <c>Q4</c>, <c>Q6</c>, <c>Q17</c>), commits atomically,
/// and publishes <see cref="AppointmentCreatedEvent"/> via <see cref="IEventPublisher"/> (<c>SF-06</c>).
/// </summary>
public sealed class CreateAppointmentCommandHandler : ICreateAppointmentHandler
{
    public const int MaxCustomerNotesLength = 1000;
    public const int MaxServicesPerAppointment = 20;

    private const string BusinessNotFoundMessage = "Business was not found.";
    private const string BusinessNotFoundCode = "BUSINESS_NOT_FOUND";
    private const string PublicBookingDisabledMessage = "Online public booking is currently disabled for this business.";
    private const string PublicBookingDisabledCode = "PUBLIC_BOOKING_DISABLED";
    private const string SlotUnavailableMessage = "The requested time slot is no longer available.";
    private const string SlotUnavailableCode = "SLOT_UNAVAILABLE";

    private readonly IBookingCreationStore _bookingStore;
    private readonly IAvailabilityQueryStore _availabilityStore;
    private readonly IBusinessSettingsReader _settingsReader;
    private readonly IOperatingHoursReader _operatingHoursReader;
    private readonly IStaffFreeIntervalResolver _intervalResolver;
    private readonly ISequentialAvailabilityMatcher _sequentialMatcher;
    private readonly IBusinessCustomerService _customerService;
    private readonly IEventPublisher _eventPublisher;
    private readonly IBusinessAuditLogWriter _auditLogWriter;
    private readonly ICurrentUser _currentUser;

    public CreateAppointmentCommandHandler(
        IBookingCreationStore bookingStore,
        IAvailabilityQueryStore availabilityStore,
        IBusinessSettingsReader settingsReader,
        IOperatingHoursReader operatingHoursReader,
        IStaffFreeIntervalResolver intervalResolver,
        ISequentialAvailabilityMatcher sequentialMatcher,
        IBusinessCustomerService customerService,
        IEventPublisher eventPublisher,
        IBusinessAuditLogWriter auditLogWriter,
        ICurrentUser currentUser)
    {
        _bookingStore = bookingStore;
        _availabilityStore = availabilityStore;
        _settingsReader = settingsReader;
        _operatingHoursReader = operatingHoursReader;
        _intervalResolver = intervalResolver;
        _sequentialMatcher = sequentialMatcher;
        _customerService = customerService;
        _eventPublisher = eventPublisher;
        _auditLogWriter = auditLogWriter;
        _currentUser = currentUser;
    }

    public async Task<BookingConfirmationResponse> HandleAsync(
        CreateAppointmentCommand command,
        CancellationToken cancellationToken = default)
    {
        var normalizedNotes = ValidateCommand(command);

        var distinctServiceIds = command.Services
            .Select(s => s.ServiceId)
            .Distinct()
            .ToArray();

        var explicitStaffIds = command.Services
            .Where(s => s.StaffMemberId.HasValue)
            .Select(s => s.StaffMemberId!.Value)
            .Distinct()
            .ToArray();

        var startsAtUtc = command.StartsAtUtc.ToUniversalTime();

        var confirmation = await _bookingStore.ExecuteInTransactionAsync(async ct =>
        {
            // Canonical §12 / D5 lock order: businesses (FOR SHARE) -> services (FOR SHARE, id ASC) -> candidate staff_members (FOR UPDATE, id ASC).
            var lockResult = await _bookingStore.AcquireBookingLocksAsync(
                command.BusinessId,
                distinctServiceIds,
                explicitStaffIds,
                ct);

            if (!lockResult.BusinessActive)
            {
                throw new NotFoundException(BusinessNotFoundMessage, BusinessNotFoundCode);
            }

            foreach (var serviceId in distinctServiceIds)
            {
                if (!lockResult.ActiveServiceIds.Contains(serviceId))
                {
                    throw AppValidationException.ForField(
                        "services",
                        "One or more requested services are invalid or unavailable.");
                }
            }

            // Re-read authoritative business settings, service snapshots, and operating hours under held locks.
            var business = await _bookingStore.GetActiveBusinessAsync(command.BusinessId, ct)
                ?? throw new NotFoundException(BusinessNotFoundMessage, BusinessNotFoundCode);

            var effectiveSettings = await _settingsReader.GetEffectiveSettingsAsync(
                business.BusinessId,
                ct);

            var bookingPolicies = effectiveSettings.BookingPolicies;
            if (command.BookingSource == BookingSource.PublicBooking &&
                !bookingPolicies.PublicBookingEnabled)
            {
                throw new ConflictException(
                    PublicBookingDisabledMessage,
                    PublicBookingDisabledCode);
            }

            var activeServices = await _bookingStore.GetActiveServicesAsync(
                business.BusinessId,
                distinctServiceIds,
                ct);

            foreach (var serviceId in distinctServiceIds)
            {
                if (!activeServices.ContainsKey(serviceId))
                {
                    throw AppValidationException.ForField(
                        "services",
                        "One or more requested services are invalid or unavailable.");
                }
            }

            var timeZone = BusinessTimeZoneConverter.ResolveTimeZone(business.TimeZoneId);
            var localStart = TimeZoneInfo.ConvertTime(startsAtUtc, timeZone);
            var localDate = DateOnly.FromDateTime(localStart.DateTime);

            var operatingSchedule = await _operatingHoursReader.GetEffectiveScheduleForDateAsync(
                business.BusinessId,
                localDate,
                ct);

            if (operatingSchedule.IsHoliday || operatingSchedule.Periods.Count == 0)
            {
                throw new ConflictException(SlotUnavailableMessage, SlotUnavailableCode);
            }

            var dayBoundsUtc = _intervalResolver.GetBusinessDayBoundsUtc(
                localDate,
                business.TimeZoneId);

            var utcNow = DateTimeOffset.UtcNow;

            var staffContext = await _availabilityStore.LoadStaffAvailabilityContextAsync(
                business.BusinessId,
                distinctServiceIds,
                explicitStaffIds,
                localDate.DayOfWeek,
                dayBoundsUtc,
                ct);

            foreach (var explicitStaffId in explicitStaffIds)
            {
                if (!staffContext.ActiveStaffIds.Contains(explicitStaffId))
                {
                    throw AppValidationException.ForField(
                        "services",
                        "One or more requested staff members are invalid or unavailable.");
                }
            }

            var candidateStaffIds = staffContext.EligibleStaffByService.Values
                .SelectMany(ids => ids)
                .Concat(explicitStaffIds)
                .Distinct()
                .ToArray();

            var staffFreeIntervals = new Dictionary<Guid, IReadOnlyList<UtcTimeInterval>>(candidateStaffIds.Length);
            foreach (var staffId in candidateStaffIds)
            {
                var schedules = staffContext.SchedulesByStaff.TryGetValue(staffId, out var s) ? s : [];
                var exceptions = staffContext.ExceptionsByStaff.TryGetValue(staffId, out var e) ? e : [];
                var bookings = staffContext.BookedSegmentsByStaff.TryGetValue(staffId, out var b) ? b : [];

                staffFreeIntervals[staffId] = _intervalResolver.ResolveFreeIntervals(
                    new StaffFreeIntervalRequest(
                        Date: localDate,
                        BusinessTimeZoneId: business.TimeZoneId,
                        BusinessOperatingSchedule: operatingSchedule,
                        StaffSchedules: schedules,
                        StaffExceptions: exceptions,
                        BookedSegments: bookings,
                        ExcludeAppointmentId: null));
            }

            var requestedSegments = command.Services
                .Select(item =>
                {
                    var eligibleStaff = staffContext.EligibleStaffByService.TryGetValue(item.ServiceId, out var ids)
                        ? ids
                        : [];

                    return new RequestedServiceSegment(
                        ServiceId: item.ServiceId,
                        DurationMinutes: activeServices[item.ServiceId].DurationMinutes,
                        PreferredStaffMemberId: item.StaffMemberId,
                        EligibleStaffMemberIds: eligibleStaff);
                })
                .ToArray();

            var effectiveMinLeadTimeMinutes = command.BookingSource == BookingSource.PublicBooking
                ? bookingPolicies.MinLeadTimeMinutes
                : 0;

            var matchedSlot = _sequentialMatcher.TryMatchSlotAt(
                new SequentialAvailabilityRequest(
                    Date: localDate,
                    BusinessTimeZoneId: business.TimeZoneId,
                    Services: requestedSegments,
                    StaffFreeIntervals: staffFreeIntervals,
                    SlotIntervalMinutes: bookingPolicies.SlotIntervalMinutes,
                    MinLeadTimeMinutes: effectiveMinLeadTimeMinutes,
                    MaxAdvanceDays: bookingPolicies.MaxAdvanceDays,
                    ReferenceUtcNow: utcNow),
                startsAtUtc);

            if (matchedSlot is null)
            {
                throw new ConflictException(SlotUnavailableMessage, SlotUnavailableCode);
            }

            BusinessCustomerResponse customer;
            if (command.CustomerId.HasValue)
            {
                try
                {
                    customer = await _customerService.GetByIdAsync(
                        business.BusinessId,
                        command.CustomerId.Value,
                        ct);
                }
                catch (NotFoundException)
                {
                    throw AppValidationException.ForField(
                        "customerId",
                        "The selected customer was not found in this business.");
                }
            }
            else
            {
                // Attach the authenticated caller's UserId only on public bookings where the
                // submitted email matches the signed-in account email (D7 & unique-index safety).
                Guid? linkUserId = null;
                if (command.BookingSource == BookingSource.PublicBooking &&
                    _currentUser.IsAuthenticated &&
                    _currentUser.UserId.HasValue &&
                    !string.IsNullOrWhiteSpace(_currentUser.Email) &&
                    !string.IsNullOrWhiteSpace(command.Customer?.Email) &&
                    string.Equals(
                        command.Customer.Email.Trim(),
                        _currentUser.Email.Trim(),
                        StringComparison.OrdinalIgnoreCase))
                {
                    linkUserId = _currentUser.UserId.Value;
                }

                // Per D7: email is mandatory for public bookings and optional for internal walk-ins.
                customer = await _customerService.ResolveOrCreateCustomerAsync(
                    business.BusinessId,
                    command.Customer!.FullName,
                    command.Customer.Email,
                    command.Customer.Phone,
                    requireEmail: command.BookingSource == BookingSource.PublicBooking,
                    linkUserId,
                    ct);
            }

            var segmentsToPersist = new List<AppointmentSegmentToPersist>(matchedSlot.Segments.Count);
            decimal totalAmount = 0m;

            foreach (var segment in matchedSlot.Segments)
            {
                var serviceSnapshot = activeServices[segment.ServiceId];
                totalAmount += serviceSnapshot.Price;

                segmentsToPersist.Add(new AppointmentSegmentToPersist(
                    ServiceId: segment.ServiceId,
                    StaffMemberId: segment.StaffMemberId,
                    SequenceOrder: segment.SequenceOrder,
                    ServiceNameSnapshot: serviceSnapshot.Name,
                    DurationMinutesSnapshot: serviceSnapshot.DurationMinutes,
                    UnitPriceSnapshot: serviceSnapshot.Price,
                    StartAtUtc: segment.StartsAtUtc,
                    EndAtUtc: segment.EndsAtUtc));
            }

            var appointmentToPersist = new AppointmentToPersist(
                BusinessId: business.BusinessId,
                BusinessCustomerId: customer.Id,
                StartAtUtc: matchedSlot.StartsAtUtc,
                EndAtUtc: matchedSlot.EndsAtUtc,
                Status: AppointmentStatus.Pending,
                BookingSource: command.BookingSource,
                Currency: business.Currency,
                TotalAmount: totalAmount,
                CustomerNotes: normalizedNotes,
                Segments: segmentsToPersist);

            var appointmentId = await _bookingStore.PersistAppointmentAsync(
                appointmentToPersist,
                ct);

            var assignedStaffIds = segmentsToPersist
                .Select(s => s.StaffMemberId)
                .Distinct()
                .ToArray();

            var staffNames = await _bookingStore.GetActiveStaffNamesAsync(
                business.BusinessId,
                assignedStaffIds,
                ct);

            var confirmedSegments = segmentsToPersist
                .Select(seg => new BookedServiceSegmentDto(
                    ServiceId: seg.ServiceId,
                    SequenceOrder: seg.SequenceOrder,
                    ServiceName: seg.ServiceNameSnapshot,
                    DurationMinutes: seg.DurationMinutesSnapshot,
                    UnitPrice: new MoneyResponse(seg.UnitPriceSnapshot, business.Currency),
                    StaffMemberId: seg.StaffMemberId,
                    StaffName: staffNames.TryGetValue(seg.StaffMemberId, out var name)
                        ? name
                        : "Staff Member",
                    StartsAtUtc: seg.StartAtUtc,
                    EndsAtUtc: seg.EndAtUtc))
                .ToArray();

            Guid? actorUserId = command.BookingSource == BookingSource.InternalStaff
                ? _currentUser.UserId
                : null;

            await _auditLogWriter.WriteAsync(
                businessId: business.BusinessId,
                actorUserId: actorUserId,
                action: "Created",
                entityType: "Appointment",
                entityId: appointmentId,
                metadata: new
                {
                    @event = "created",
                    bookingSource = command.BookingSource.ToString(),
                    serviceCount = confirmedSegments.Length
                },
                occurredAtUtc: utcNow,
                cancellationToken: ct);

            return new BookingConfirmationResponse(
                AppointmentId: appointmentId,
                StartsAtUtc: matchedSlot.StartsAtUtc,
                EndsAtUtc: matchedSlot.EndsAtUtc,
                BusinessTimeZoneId: business.TimeZoneId,
                Status: AppointmentStatus.Pending,
                BookingSource: command.BookingSource,
                TotalAmount: new MoneyResponse(totalAmount, business.Currency),
                Services: confirmedSegments,
                Customer: new BookedCustomerSummaryDto(
                    customer.Id,
                    customer.FullName,
                    customer.Email,
                    customer.Phone),
                CustomerNotes: normalizedNotes);
        }, cancellationToken);

        // Emit SF-06 event strictly AFTER transaction commit so SMTP failures never roll back a confirmed booking.
        await _eventPublisher.PublishAsync(
            new AppointmentCreatedEvent(
                command.BusinessId,
                confirmation.AppointmentId,
                DateTimeOffset.UtcNow),
            cancellationToken);

        return confirmation;
    }

    private static string? ValidateCommand(CreateAppointmentCommand command)
    {
        if (command is null)
        {
            throw AppValidationException.ForField(
                "request",
                "Booking request payload is required.");
        }

        var errors = new ValidationErrorBuilder();

        if (command.BusinessId == Guid.Empty)
        {
            errors.Add("businessId", "Business identifier is required.");
        }

        if (command.StartsAtUtc == default)
        {
            errors.Add("startsAtUtc", "Appointment start time is required.");
        }

        if (command.Services is null || command.Services.Count == 0)
        {
            errors.Add("services", "At least one service must be selected.");
        }
        else if (command.Services.Count > MaxServicesPerAppointment)
        {
            errors.Add("services", $"A single appointment cannot include more than {MaxServicesPerAppointment} services.");
        }
        else
        {
            foreach (var item in command.Services)
            {
                if (item is null || item.ServiceId == Guid.Empty)
                {
                    errors.Add("services", "Every requested service must specify a valid serviceId.");
                    break;
                }

                if (item.StaffMemberId.HasValue && item.StaffMemberId.Value == Guid.Empty)
                {
                    errors.Add("services", "Requested staffMemberId cannot be empty.");
                    break;
                }
            }
        }

        if (!Enum.IsDefined(command.BookingSource))
        {
            errors.Add("bookingSource", "Invalid booking source.");
        }

        var hasCustomerId = command.CustomerId.HasValue;
        var hasCustomerInput = command.Customer is not null;

        if (hasCustomerId && command.CustomerId!.Value == Guid.Empty)
        {
            errors.Add("customerId", "Customer identifier cannot be empty.");
        }
        else if (hasCustomerId && command.BookingSource == BookingSource.PublicBooking)
        {
            errors.Add("customerId", "Public bookings cannot reference an existing customer identifier.");
        }
        else if (hasCustomerId && hasCustomerInput)
        {
            errors.Add("customer", "Specify either customerId or customer details, not both.");
        }
        else if (!hasCustomerId && !hasCustomerInput)
        {
            errors.Add("customer", "Customer details or an existing customerId are required.");
        }

        var normalizedNotes = string.IsNullOrWhiteSpace(command.CustomerNotes)
            ? null
            : command.CustomerNotes.Trim();

        if (normalizedNotes is not null && normalizedNotes.Length > MaxCustomerNotesLength)
        {
            errors.Add(
                "customerNotes",
                $"Customer notes must not exceed {MaxCustomerNotesLength} characters.");
        }

        errors.ThrowIfHasErrors();
        return normalizedNotes;
    }
}
