using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Common.Sorting;
using OlgaxBook.Application.Common.Validation;
using OlgaxBook.Application.Modules.Booking.Availability;
using OlgaxBook.Domain.Modules.Booking.Entities;
using OlgaxBook.Domain.Modules.Booking.Enums;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.Application.Modules.Booking.Queries;

/// <summary>
/// Implements <see cref="IAppointmentQueryService"/> (<c>M2-F05</c> / <c>OLGAXBOOK-38</c>):
/// validates pagination, whitelisted sorting, <c>D4</c> statuses, and <c>Business.TimeZone</c> date bounds (<c>D3</c>),
/// and enforces <c>D2</c> role scoping (<c>Owner</c>/<c>Admin</c> full vs <c>Staff</c> own assigned appointments).
/// </summary>
public sealed class AppointmentQueryService : IAppointmentQueryService
{
    public const int MaxSearchLength = 200;

    private const string BusinessNotFoundMessage = "Business was not found.";
    private const string BusinessNotFoundCode = "BUSINESS_NOT_FOUND";

    /// <summary>
    /// Allowed sort fields for <c>GET /api/v1/businesses/{businessId}/appointments</c> with deterministic <c>Id</c> tie-breaker.
    /// </summary>
    public static readonly SortWhitelist<Appointment> AppointmentSortWhitelist =
        SortWhitelist.For<Appointment>()
            .Add("startsAtUtc", appointment => appointment.StartAt)
            .Add("createdAtUtc", appointment => appointment.CreatedAt)
            .WithDefault("startsAtUtc", SortDirection.Asc)
            .WithTieBreaker(appointment => appointment.Id, SortDirection.Asc)
            .Build();

    private readonly IAppointmentQueryStore _store;
    private readonly IBusinessAuthorizationService _authorizationService;
    private readonly ICurrentUser _currentUser;

    public AppointmentQueryService(
        IAppointmentQueryStore store,
        IBusinessAuthorizationService authorizationService,
        ICurrentUser currentUser)
    {
        _store = store;
        _authorizationService = authorizationService;
        _currentUser = currentUser;
    }

    public async Task<PagedResponse<AppointmentListItemResponse>> ListAsync(
        Guid businessId,
        ListAppointmentsQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var membership = await _authorizationService.AuthorizeAsync(
            businessId,
            BusinessPermissions.AppointmentsAccess,
            cancellationToken);

        var (parsedStatus, normalizedSearch) = ValidateQuery(query);

        var businessTimeZoneId = await _store.GetActiveBusinessTimeZoneAsync(
            businessId,
            cancellationToken);

        if (businessTimeZoneId is null)
        {
            throw new NotFoundException(BusinessNotFoundMessage, BusinessNotFoundCode);
        }

        var timeZone = BusinessTimeZoneConverter.ResolveTimeZone(businessTimeZoneId);

        DateTimeOffset? startsAtFromUtc = query.StartDate.HasValue
            ? BusinessTimeZoneConverter.GetLocalDayBoundsUtc(query.StartDate.Value, timeZone).StartAtUtc
            : null;

        DateTimeOffset? startsAtBeforeUtc = query.EndDate.HasValue
            ? BusinessTimeZoneConverter.GetLocalDayBoundsUtc(query.EndDate.Value, timeZone).EndAtUtc
            : null;

        Guid? effectiveStaffMemberId;
        if (membership.Role == BusinessRole.Staff)
        {
            var currentUserId = _currentUser.UserId ?? membership.UserId;
            var linkedStaffId = await _store.GetLinkedStaffMemberIdAsync(
                businessId,
                currentUserId,
                cancellationToken);

            // Option A (D2): unlinked Staff or a Staff caller filtering for a different specialist receives an empty page without leaking data.
            if (!linkedStaffId.HasValue ||
                (query.StaffMemberId.HasValue && query.StaffMemberId.Value != linkedStaffId.Value))
            {
                return PagedResponse<AppointmentListItemResponse>.Create(
                    Array.Empty<AppointmentListItemResponse>(),
                    query,
                    0);
            }

            effectiveStaffMemberId = linkedStaffId.Value;
        }
        else
        {
            effectiveStaffMemberId = query.StaffMemberId;
        }

        var filter = new AppointmentListFilter(
            BusinessId: businessId,
            BusinessTimeZoneId: businessTimeZoneId,
            Status: parsedStatus,
            StartsAtFromUtc: startsAtFromUtc,
            StartsAtBeforeUtc: startsAtBeforeUtc,
            StaffMemberId: effectiveStaffMemberId,
            CustomerId: query.CustomerId,
            Search: normalizedSearch,
            Paging: query);

        return await _store.ListAsync(filter, cancellationToken);
    }

    private static (AppointmentStatus? Status, string? Search) ValidateQuery(ListAppointmentsQuery query)
    {
        var errors = new ValidationErrorBuilder();
        errors.ValidatePagination(query);
        AppointmentSortWhitelist.Validate(query.SortBy, query.SortDirection, errors);

        AppointmentStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            var trimmedStatus = query.Status.Trim();
            parsedStatus = trimmedStatus.ToLowerInvariant() switch
            {
                "pending" => AppointmentStatus.Pending,
                "confirmed" => AppointmentStatus.Confirmed,
                "completed" => AppointmentStatus.Completed,
                "cancelled" => AppointmentStatus.Cancelled,
                "noshow" => AppointmentStatus.NoShow,
                _ => null
            };

            if (parsedStatus is null)
            {
                errors.Add(
                    "status",
                    "Status must be one of: pending, confirmed, completed, cancelled, noShow.");
            }
        }

        if (query.StartDate.HasValue &&
            query.EndDate.HasValue &&
            query.StartDate.Value > query.EndDate.Value)
        {
            errors.Add(
                "startDate",
                "startDate must be less than or equal to endDate.");
        }

        if (query.StaffMemberId.HasValue && query.StaffMemberId.Value == Guid.Empty)
        {
            errors.Add("staffMemberId", "staffMemberId cannot be an empty GUID.");
        }

        if (query.CustomerId.HasValue && query.CustomerId.Value == Guid.Empty)
        {
            errors.Add("customerId", "customerId cannot be an empty GUID.");
        }

        var normalizedSearch = string.IsNullOrWhiteSpace(query.Search)
            ? null
            : query.Search.Trim();

        if (normalizedSearch is not null && normalizedSearch.Length > MaxSearchLength)
        {
            errors.Add(
                "search",
                $"search must not exceed {MaxSearchLength} characters.");
        }

        errors.ThrowIfHasErrors();
        return (parsedStatus, normalizedSearch);
    }
}
