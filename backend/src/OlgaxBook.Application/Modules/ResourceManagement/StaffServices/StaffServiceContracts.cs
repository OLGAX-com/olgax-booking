using OlgaxBook.Application.Common.Contracts;

namespace OlgaxBook.Application.Modules.ResourceManagement.StaffServices;

/// <summary>
/// Summary of a business service assigned to a staff member (<c>M3-F04</c>).
/// </summary>
public sealed record AssignedServiceResponse(
    Guid ServiceId,
    string Name,
    int DurationMinutes,
    MoneyResponse Price,
    bool IsActive,
    DateTimeOffset AssignedAt);

/// <summary>
/// List of services assigned to a specific staff member (<c>GET/PUT .../staff/{staffMemberId}/services</c>).
/// </summary>
public sealed record StaffServicesResponse(
    Guid StaffMemberId,
    IReadOnlyList<AssignedServiceResponse> Services);

/// <summary>
/// Request payload to idempotently replace the services assigned to a staff member (<c>PUT .../staff/{staffMemberId}/services</c>).
/// </summary>
public sealed record ReplaceStaffServicesRequest(IReadOnlyList<Guid> ServiceIds);

/// <summary>
/// Internal store outcome separating missing staff (<c>404</c>) from invalid/cross-business service IDs (<c>400</c>).
/// </summary>
public sealed record ReplaceStaffServicesStoreResult(
    bool StaffFound,
    IReadOnlyList<Guid> InvalidServiceIds,
    StaffServicesResponse? Response);
