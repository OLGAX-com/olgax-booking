using OlgaxBook.Application.Common.Contracts;

namespace OlgaxBook.Application.Modules.ResourceManagement.Customers;

// Customer identity comes exclusively from the route. M2 determines the Staff scope.
public sealed record CustomerAppointmentHistoryQuery : PagedSortQuery;
