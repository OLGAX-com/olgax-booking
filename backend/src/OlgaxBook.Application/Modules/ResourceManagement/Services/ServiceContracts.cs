using OlgaxBook.Application.Common.Contracts;

namespace OlgaxBook.Application.Modules.ResourceManagement.Services;

/// <summary>
/// Representation of a business-scoped service catalog item (<c>M3-F01</c>).
/// Uses the <c>D6</c> nested <see cref="MoneyResponse"/> contract for <see cref="Price"/>.
/// </summary>
public sealed record ServiceResponse(
    Guid Id,
    Guid BusinessId,
    string Name,
    string? Description,
    int DurationMinutes,
    MoneyResponse Price,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

/// <summary>
/// Publicly visible representation of an active bookable service (<c>GET /api/v1/public/businesses/{businessId}/services</c>).
/// </summary>
public sealed record PublicServiceResponse(
    Guid Id,
    string Name,
    string? Description,
    int DurationMinutes,
    MoneyResponse Price);

/// <summary>
/// Request payload for creating a new service (<c>POST .../services</c>).
/// </summary>
public sealed record CreateServiceRequest(
    string Name,
    string? Description,
    int DurationMinutes,
    decimal Price);

/// <summary>
/// Request payload for updating a service (<c>PUT .../services/{serviceId}</c>).
/// </summary>
public sealed record UpdateServiceRequest(
    string Name,
    string? Description,
    int DurationMinutes,
    decimal Price);

/// <summary>
/// Request payload for activating or deactivating a service (<c>PATCH .../services/{serviceId}/status</c>).
/// </summary>
public sealed record UpdateServiceStatusRequest(bool IsActive);

/// <summary>
/// Query parameters for paginated, filterable, searchable, and sortable service listing.
/// </summary>
public sealed record ListServicesQuery : PagedSortQuery
{
    public bool? IsActive { get; init; }
    public string? Search { get; init; }
}

/// <summary>
/// Outcome of deleting or soft-deactivating a service (<c>DELETE .../services/{serviceId}</c>).
/// </summary>
public enum DeleteServiceOutcome
{
    NotFound,
    SoftDeactivated,
    HardDeleted
}
