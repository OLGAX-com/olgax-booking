using OlgaxBook.Application.Common.Contracts;

namespace OlgaxBook.Application.Modules.ResourceManagement.Customers;

/// <summary>
/// Module 3 customer management service and cross-module booking lookup contract (<c>D7</c>).
/// </summary>
public interface IBusinessCustomerService
{
    Task<PagedResponse<BusinessCustomerResponse>> ListAsync(
        Guid businessId,
        ListCustomersQuery query,
        CancellationToken cancellationToken = default);

    Task<BusinessCustomerResponse> GetByIdAsync(
        Guid businessId,
        Guid customerId,
        CancellationToken cancellationToken = default);

    Task<BusinessCustomerResponse> CreateAsync(
        Guid businessId,
        CreateCustomerRequest request,
        CancellationToken cancellationToken = default);

    Task<BusinessCustomerResponse> UpdateAsync(
        Guid businessId,
        Guid customerId,
        UpdateCustomerRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Resolves an existing customer by normalized email within <paramref name="businessId"/>
    /// without overwriting <c>FullName</c> or <c>Phone</c> (per <c>D7</c>), or creates a new
    /// <c>BusinessCustomer</c> when none matches (including walk-ins with <c>null</c> email).
    /// </summary>
    Task<BusinessCustomerResponse> ResolveOrCreateCustomerAsync(
        Guid businessId,
        string fullName,
        string? email,
        string? phone,
        bool requireEmail,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Same as <see cref="ResolveOrCreateCustomerAsync(Guid, string, string?, string?, bool, CancellationToken)"/>,
    /// and when <paramref name="linkUserId"/> is supplied, safely attaches it if the customer record
    /// is currently unlinked and no other customer record in the same business is linked to that user.
    /// </summary>
    Task<BusinessCustomerResponse> ResolveOrCreateCustomerAsync(
        Guid businessId,
        string fullName,
        string? email,
        string? phone,
        bool requireEmail,
        Guid? linkUserId,
        CancellationToken cancellationToken = default);
}
