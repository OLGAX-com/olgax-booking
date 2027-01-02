using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;

namespace OlgaxBook.Application.Modules.Booking.Queries;

/// <summary>
/// Returns the authenticated customer's own appointments across active businesses,
/// strictly scoped to <c>BusinessCustomer.UserId == ICurrentUser.UserId</c>.
/// </summary>
public sealed class GetMyAppointmentsHandler : IGetMyAppointmentsHandler
{
    public const int DefaultPageSize = 10;
    public const int MaxPageSize = 50;

    private readonly ICurrentUser _currentUser;
    private readonly IMyAppointmentsQueryStore _queryStore;

    public GetMyAppointmentsHandler(
        ICurrentUser currentUser,
        IMyAppointmentsQueryStore queryStore)
    {
        _currentUser = currentUser;
        _queryStore = queryStore;
    }

    public Task<PagedResponse<MyAppointmentItemResponse>> HandleAsync(
        ListMyAppointmentsQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsAuthenticated || !_currentUser.UserId.HasValue || _currentUser.UserId.Value == Guid.Empty)
        {
            throw new UnauthorizedAccessException("Authentication is required to view your appointments.");
        }

        var scope = ParseScope(query.Scope);
        var page = query.Page < PaginationQuery.MinPage ? PaginationQuery.MinPage : query.Page;
        var pageSize = query.PageSize <= 0
            ? DefaultPageSize
            : Math.Clamp(query.PageSize, PaginationQuery.MinPageSize, MaxPageSize);

        return _queryStore.ListForUserAsync(
            _currentUser.UserId.Value,
            scope,
            page,
            pageSize,
            cancellationToken);
    }

    public static MyAppointmentsScope ParseScope(string? rawScope)
    {
        if (string.IsNullOrWhiteSpace(rawScope))
        {
            return MyAppointmentsScope.All;
        }

        return rawScope.Trim().ToLowerInvariant() switch
        {
            "all" => MyAppointmentsScope.All,
            "upcoming" => MyAppointmentsScope.Upcoming,
            "past" => MyAppointmentsScope.Past,
            _ => throw AppValidationException.ForField(
                "scope",
                "Scope must be one of: all, upcoming, or past.")
        };
    }
}
