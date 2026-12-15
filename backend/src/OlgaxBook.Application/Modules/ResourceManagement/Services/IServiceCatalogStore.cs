using OlgaxBook.Application.Common.Contracts;

namespace OlgaxBook.Application.Modules.ResourceManagement.Services;

/// <summary>
/// Persistence abstraction for business-scoped service catalog operations and
/// public active catalog reads.
/// </summary>
public interface IServiceCatalogStore
{
    Task<PagedResponse<ServiceResponse>> ListAsync(
        Guid businessId,
        ListServicesQuery query,
        CancellationToken cancellationToken = default);

    Task<ServiceResponse?> GetByIdAsync(
        Guid businessId,
        Guid serviceId,
        CancellationToken cancellationToken = default);

    Task<ServiceResponse?> CreateAsync(
        Guid businessId,
        string name,
        string? description,
        int durationMinutes,
        decimal price,
        CancellationToken cancellationToken = default);

    Task<ServiceResponse?> UpdateAsync(
        Guid businessId,
        Guid serviceId,
        string name,
        string? description,
        int durationMinutes,
        decimal price,
        CancellationToken cancellationToken = default);

    Task<ServiceResponse?> UpdateStatusAsync(
        Guid businessId,
        Guid serviceId,
        bool isActive,
        CancellationToken cancellationToken = default);

    Task<DeleteServiceOutcome> DeleteOrDeactivateAsync(
        Guid businessId,
        Guid serviceId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PublicServiceResponse>?> ListPublicActiveAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);
}
