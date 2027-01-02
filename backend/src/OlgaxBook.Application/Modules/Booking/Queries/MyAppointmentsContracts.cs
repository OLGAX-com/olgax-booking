using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Domain.Modules.Booking.Enums;

namespace OlgaxBook.Application.Modules.Booking.Queries;

public enum MyAppointmentsScope
{
    All = 0,
    Upcoming = 1,
    Past = 2
}

public sealed record MyAppointmentServiceItemResponse(
    string ServiceName,
    int DurationMinutes,
    string StaffName);

public sealed record MyAppointmentItemResponse(
    Guid AppointmentId,
    Guid BusinessId,
    string BusinessName,
    string BusinessSlug,
    string BusinessTimeZoneId,
    DateTimeOffset StartsAtUtc,
    DateTimeOffset EndsAtUtc,
    AppointmentStatus Status,
    MoneyResponse TotalAmount,
    string? CustomerNotes,
    IReadOnlyList<MyAppointmentServiceItemResponse> Services);

public sealed record ListMyAppointmentsQuery(
    string? Scope = null,
    int Page = PaginationQuery.DefaultPage,
    int PageSize = 10);

public interface IMyAppointmentsQueryStore
{
    Task<PagedResponse<MyAppointmentItemResponse>> ListForUserAsync(
        Guid userId,
        MyAppointmentsScope scope,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}

public interface IGetMyAppointmentsHandler
{
    Task<PagedResponse<MyAppointmentItemResponse>> HandleAsync(
        ListMyAppointmentsQuery query,
        CancellationToken cancellationToken = default);
}
