using OlgaxBook.Application.Common.Contracts;

namespace OlgaxBook.Application.Modules.ResourceManagement.Customers;

/// <summary>
/// Publicly safe representation of a business-scoped customer record (<c>M3-F07</c>).
/// </summary>
public sealed record BusinessCustomerResponse(
    Guid Id,
    Guid BusinessId,
    Guid? UserId,
    string FullName,
    string? Email,
    string? Phone,
    string? Notes,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

/// <summary>
/// Request payload for creating a customer within an authorized business (<c>POST .../customers</c>).
/// </summary>
public sealed record CreateCustomerRequest(
    string FullName,
    string? Email,
    string? Phone,
    string? Notes);

/// <summary>
/// Request payload for updating a customer within an authorized business (<c>PUT .../customers/{id}</c>).
/// </summary>
public sealed record UpdateCustomerRequest(
    string FullName,
    string? Email,
    string? Phone,
    string? Notes);

/// <summary>
/// Query parameters for paginated, searchable, and whitelisted sortable customer listing.
/// </summary>
public sealed record ListCustomersQuery : PagedSortQuery
{
    public string? Search { get; init; }
}
