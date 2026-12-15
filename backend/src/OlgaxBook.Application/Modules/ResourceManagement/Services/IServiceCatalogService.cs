using OlgaxBook.Application.Common.Contracts;

namespace OlgaxBook.Application.Modules.ResourceManagement.Services;

/// <summary>
/// Application use cases for managing a business's service catalog and exposing
/// its active services to public booking clients (<c>M3-F01</c>).
/// </summary>
public interface IServiceCatalogService
{
    Task<PagedResponse<ServiceResponse>> ListAsync(
        Guid businessId,
        ListServicesQuery query,
        CancellationToken cancellationToken = default);

    Task<ServiceResponse> GetByIdAsync(
        Guid businessId,
        Guid serviceId,
        CancellationToken cancellationToken = default);

    Task<ServiceResponse> CreateAsync(
        Guid businessId,
        CreateServiceRequest request,
        CancellationToken cancellationToken = default);

    Task<ServiceResponse> UpdateAsync(
        Guid businessId,
        Guid serviceId,
        UpdateServiceRequest request,
        CancellationToken cancellationToken = default);

    Task<ServiceResponse> UpdateStatusAsync(
        Guid businessId,
        Guid serviceId,
        UpdateServiceStatusRequest request,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        Guid businessId,
        Guid serviceId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PublicServiceResponse>> ListPublicActiveAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);
}
