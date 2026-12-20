using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Domain.Modules.Booking.Enums;

namespace OlgaxBook.Application.Modules.Booking.Queries;

/// <summary>
/// Query parameters for <c>GET /api/v1/businesses/{businessId}/appointments</c> (<c>M2-F05</c> / <c>OLGAXBOOK-38</c>).
/// </summary>
public sealed record ListAppointmentsQuery : PagedSortQuery
{
    public string? Status { get; init; }

    public DateOnly? StartDate { get; init; }

    public DateOnly? EndDate { get; init; }

    public Guid? StaffMemberId { get; init; }

    public Guid? CustomerId { get; init; }

    public string? Search { get; init; }
}

/// <summary>
/// Customer summary attached to each listed appointment (<c>M2-F05</c>).
/// </summary>
public sealed record AppointmentCustomerSummaryDto(
    Guid Id,
    string FullName,
    string? Email,
    string? Phone);

/// <summary>
/// Historical service snapshot segment attached to each listed appointment (<c>Q4</c>, <c>Q6</c>, <c>D6</c>).
/// </summary>
public sealed record AppointmentServiceSummaryDto(
    Guid ServiceId,
    int SequenceOrder,
    string ServiceName,
    int DurationMinutes,
    MoneyResponse UnitPrice,
    Guid StaffMemberId,
    string StaffName,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc);

/// <summary>
/// Paginated appointment summary DTO returned by <c>GET /api/v1/businesses/{businessId}/appointments</c>.
/// </summary>
public sealed record AppointmentListItemResponse(
    Guid Id,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    string BusinessTimeZoneId,
    AppointmentStatus Status,
    BookingSource BookingSource,
    MoneyResponse TotalAmount,
    AppointmentCustomerSummaryDto Customer,
    IReadOnlyList<AppointmentServiceSummaryDto> Services,
    string? CustomerNotes,
    DateTimeOffset CreatedAtUtc);

/// <summary>
/// Validated and role-scoped filter criteria passed from <see cref="IAppointmentQueryService"/> to <see cref="IAppointmentQueryStore"/>.
/// </summary>
public sealed record AppointmentListFilter(
    Guid BusinessId,
    string BusinessTimeZoneId,
    AppointmentStatus? Status,
    DateTimeOffset? StartsAtFromUtc,
    DateTimeOffset? StartsAtBeforeUtc,
    Guid? StaffMemberId,
    Guid? CustomerId,
    string? Search,
    PagedSortQuery Paging);

/// <summary>
/// Application query service for listing, filtering, and sorting business appointments (<c>M2-F05</c>).
/// </summary>
public interface IAppointmentQueryService
{
    Task<PagedResponse<AppointmentListItemResponse>> ListAsync(
        Guid businessId,
        ListAppointmentsQuery query,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Read-only persistence store for Module 2 appointment queries (<c>M2-F05</c>).
/// </summary>
public interface IAppointmentQueryStore
{
    Task<string?> GetActiveBusinessTimeZoneAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);

    Task<Guid?> GetLinkedStaffMemberIdAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<PagedResponse<AppointmentListItemResponse>> ListAsync(
        AppointmentListFilter filter,
        CancellationToken cancellationToken = default);
}
