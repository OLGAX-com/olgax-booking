using OlgaxBook.Application.BusinessManagement.OperatingHours.Abstractions;
using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;
using OlgaxBook.Application.Common.Exceptions;

namespace OlgaxBook.Application.Modules.Booking.Availability;

/// <summary>
/// Implements <see cref="IAvailabilityQueryService"/> (<c>M2-F02</c> / Task 32):
/// loads business-scoped policies, operating hours, holidays, eligible staff, schedules,
/// exceptions, and existing bookings, then delegates interval math to
/// <see cref="IStaffFreeIntervalResolver"/> (<c>Task 30</c>) and
/// <see cref="ISequentialAvailabilityMatcher"/> (<c>Task 31</c>).
/// </summary>
public sealed class AvailabilityQueryService : IAvailabilityQueryService
{
    private const string BusinessNotFoundMessage = "Business was not found.";
    private const string BusinessNotFoundCode = "BUSINESS_NOT_FOUND";

    private readonly IAvailabilityQueryStore _store;
    private readonly IBusinessSettingsReader _settingsReader;
    private readonly IOperatingHoursReader _operatingHoursReader;
    private readonly IStaffFreeIntervalResolver _intervalResolver;
    private readonly ISequentialAvailabilityMatcher _sequentialMatcher;

    public AvailabilityQueryService(
        IAvailabilityQueryStore store,
        IBusinessSettingsReader settingsReader,
        IOperatingHoursReader operatingHoursReader,
        IStaffFreeIntervalResolver intervalResolver,
        ISequentialAvailabilityMatcher sequentialMatcher)
    {
        _store = store;
        _settingsReader = settingsReader;
        _operatingHoursReader = operatingHoursReader;
        _intervalResolver = intervalResolver;
        _sequentialMatcher = sequentialMatcher;
    }

    public Task<AvailabilityResponse> QueryPublicAsync(
        Guid businessId,
        QueryAvailabilityRequest request,
        CancellationToken cancellationToken = default)
        => QueryAsync(businessId, request, isPublic: true, cancellationToken);

    public Task<AvailabilityResponse> QueryInternalAsync(
        Guid businessId,
        QueryAvailabilityRequest request,
        CancellationToken cancellationToken = default)
        => QueryAsync(businessId, request, isPublic: false, cancellationToken);

    private async Task<AvailabilityResponse> QueryAsync(
        Guid businessId,
        QueryAvailabilityRequest request,
        bool isPublic,
        CancellationToken cancellationToken)
    {
        ValidateRequest(request);

        var business = await _store.GetActiveBusinessAsync(businessId, cancellationToken);
        if (business is null)
        {
            throw new NotFoundException(BusinessNotFoundMessage, BusinessNotFoundCode);
        }

        var distinctServiceIds = request.Services
            .Select(s => s.ServiceId)
            .Distinct()
            .ToArray();

        var activeServices = await _store.GetActiveServicesAsync(
            businessId,
            distinctServiceIds,
            cancellationToken);

        foreach (var serviceId in distinctServiceIds)
        {
            if (!activeServices.ContainsKey(serviceId))
            {
                throw AppValidationException.ForField(
                    "services",
                    "One or more requested services are invalid or unavailable.");
            }
        }

        var totalDurationMinutes = request.Services.Sum(
            item => activeServices[item.ServiceId].DurationMinutes);

        var effectiveSettings = await _settingsReader.GetEffectiveSettingsAsync(
            businessId,
            cancellationToken);

        var bookingPolicies = effectiveSettings.BookingPolicies;
        if (isPublic && !bookingPolicies.PublicBookingEnabled)
        {
            return new AvailabilityResponse(
                request.Date,
                business.TimeZoneId,
                totalDurationMinutes,
                []);
        }

        var operatingSchedule = await _operatingHoursReader.GetEffectiveScheduleForDateAsync(
            businessId,
            request.Date,
            cancellationToken);

        var explicitStaffIds = request.Services
            .Where(s => s.StaffMemberId.HasValue)
            .Select(s => s.StaffMemberId!.Value)
            .Distinct()
            .ToArray();

        var dayBoundsUtc = _intervalResolver.GetBusinessDayBoundsUtc(
            request.Date,
            business.TimeZoneId);

        var staffContext = await _store.LoadStaffAvailabilityContextAsync(
            businessId,
            distinctServiceIds,
            explicitStaffIds,
            request.Date.DayOfWeek,
            dayBoundsUtc,
            cancellationToken);

        // Validate explicit preferred staff IDs even on holidays/closed days so invalid/cross-business IDs consistently return 400.
        foreach (var explicitStaffId in explicitStaffIds)
        {
            if (!staffContext.ActiveStaffIds.Contains(explicitStaffId))
            {
                throw AppValidationException.ForField(
                    "services",
                    "One or more requested staff members are invalid or unavailable.");
            }
        }

        if (operatingSchedule.IsHoliday || operatingSchedule.Periods.Count == 0)
        {
            return new AvailabilityResponse(
                request.Date,
                business.TimeZoneId,
                totalDurationMinutes,
                []);
        }

        // Ignore ExcludeAppointmentId on anonymous public queries to prevent appointment probing.
        var effectiveExcludeAppointmentId = isPublic ? null : request.ExcludeAppointmentId;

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
                    Date: request.Date,
                    BusinessTimeZoneId: business.TimeZoneId,
                    BusinessOperatingSchedule: operatingSchedule,
                    StaffSchedules: schedules,
                    StaffExceptions: exceptions,
                    BookedSegments: bookings,
                    ExcludeAppointmentId: effectiveExcludeAppointmentId));
        }

        var requestedSegments = request.Services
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

        var effectiveMinLeadTimeMinutes = isPublic ? bookingPolicies.MinLeadTimeMinutes : 0;

        var matchedSlots = _sequentialMatcher.FindAvailableSlots(
            new SequentialAvailabilityRequest(
                Date: request.Date,
                BusinessTimeZoneId: business.TimeZoneId,
                Services: requestedSegments,
                StaffFreeIntervals: staffFreeIntervals,
                SlotIntervalMinutes: bookingPolicies.SlotIntervalMinutes,
                MinLeadTimeMinutes: effectiveMinLeadTimeMinutes,
                MaxAdvanceDays: bookingPolicies.MaxAdvanceDays,
                ReferenceUtcNow: DateTimeOffset.UtcNow));

        var slotDtos = matchedSlots
            .Select(slot => new AvailabilitySlotDto(
                slot.StartsAtUtc,
                slot.EndsAtUtc,
                slot.Segments
                    .Select(seg => new AvailabilityServiceSegmentDto(
                        seg.ServiceId,
                        seg.SequenceOrder,
                        seg.StartsAtUtc,
                        seg.EndsAtUtc,
                        seg.StaffMemberId))
                    .ToArray()))
            .ToArray();

        return new AvailabilityResponse(
            request.Date,
            business.TimeZoneId,
            totalDurationMinutes,
            slotDtos);
    }

    private static void ValidateRequest(QueryAvailabilityRequest request)
    {
        if (request is null)
        {
            throw AppValidationException.ForField(
                "request",
                "Availability query payload is required.");
        }

        if (request.Services is null || request.Services.Count == 0)
        {
            throw AppValidationException.ForField(
                "services",
                "At least one service must be specified to query availability.");
        }

        foreach (var item in request.Services)
        {
            if (item is null || item.ServiceId == Guid.Empty)
            {
                throw AppValidationException.ForField(
                    "services",
                    "Every requested service must specify a valid serviceId.");
            }

            if (item.StaffMemberId.HasValue && item.StaffMemberId.Value == Guid.Empty)
            {
                throw AppValidationException.ForField(
                    "services",
                    "Requested staffMemberId cannot be empty.");
            }
        }
    }
}
