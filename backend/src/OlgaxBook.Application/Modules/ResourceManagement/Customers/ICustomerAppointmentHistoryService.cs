using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Modules.Booking.Queries;

namespace OlgaxBook.Application.Modules.ResourceManagement.Customers;

public interface ICustomerAppointmentHistoryService
{
    Task<PagedResponse<AppointmentListItemResponse>> ListAsync(
        Guid businessId,
        Guid customerId,
        CustomerAppointmentHistoryQuery query,
        CancellationToken cancellationToken = default);
}
