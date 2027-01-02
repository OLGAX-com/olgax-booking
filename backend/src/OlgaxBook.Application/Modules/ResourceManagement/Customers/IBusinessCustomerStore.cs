using OlgaxBook.Application.Common.Contracts;

namespace OlgaxBook.Application.Modules.ResourceManagement.Customers;

/// <summary>
/// Persistence boundary for tenant-scoped <c>BusinessCustomer</c> operations.
/// </summary>
public interface IBusinessCustomerStore
{
    Task<PagedResponse<BusinessCustomerResponse>> ListAsync(
        Guid businessId,
        ListCustomersQuery query,
        CancellationToken cancellationToken = default);

    Task<BusinessCustomerResponse?> GetByIdAsync(
        Guid businessId,
        Guid customerId,
        CancellationToken cancellationToken = default);

    Task<BusinessCustomerResponse?> FindByNormalizedEmailAsync(
        Guid businessId,
        string normalizedEmail,
        CancellationToken cancellationToken = default);

    Task<BusinessCustomerResponse> CreateAsync(
        Guid businessId,
        string fullName,
        string? email,
        string? normalizedEmail,
        string? phone,
        string? notes,
        CancellationToken cancellationToken = default);

    Task<BusinessCustomerResponse> CreateAsync(
        Guid businessId,
        string fullName,
        string? email,
        string? normalizedEmail,
        string? phone,
        string? notes,
        Guid? userId,
        CancellationToken cancellationToken = default)
        => CreateAsync(businessId, fullName, email, normalizedEmail, phone, notes, cancellationToken);

    Task<BusinessCustomerResponse?> LinkUserIfUnlinkedAsync(
        Guid businessId,
        Guid customerId,
        Guid userId,
        CancellationToken cancellationToken = default)
        => Task.FromResult<BusinessCustomerResponse?>(null);

    Task<BusinessCustomerResponse?> UpdateAsync(
        Guid businessId,
        Guid customerId,
        string fullName,
        string? email,
        string? normalizedEmail,
        string? phone,
        string? notes,
        CancellationToken cancellationToken = default);
}
