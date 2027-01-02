using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Modules.Booking.Queries;
using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.Application.Modules.ResourceManagement.Customers;

public sealed class CustomerAppointmentHistoryService(
    IBusinessAuthorizationService authorization,
    IBusinessCustomerService customers,
    IAppointmentQueryService appointments) : ICustomerAppointmentHistoryService
{
    public async Task<PagedResponse<AppointmentListItemResponse>> ListAsync(
        Guid businessId,
        Guid customerId,
        CustomerAppointmentHistoryQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var membership = await authorization.AuthorizeAsync(
            businessId, BusinessPermissions.AppointmentsAccess, cancellationToken);

        // Managers distinguish a missing customer from an empty history. For Staff,
        // only M2's assigned rows can reveal that a customer exists (D2).
        if (membership.Role is BusinessRole.Owner or BusinessRole.Admin)
        {
            await customers.GetByIdAsync(businessId, customerId, cancellationToken);
        }

        return await appointments.ListAsync(businessId, new ListAppointmentsQuery
        {
            CustomerId = customerId,
            Page = query.Page,
            PageSize = query.PageSize,
            SortBy = query.SortBy,
            SortDirection = query.SortDirection
        }, cancellationToken);
    }
}
