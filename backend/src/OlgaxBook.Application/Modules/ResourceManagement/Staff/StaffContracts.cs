using OlgaxBook.Application.Common.Contracts;

namespace OlgaxBook.Application.Modules.ResourceManagement.Staff;

/// <summary>
/// Representation of a business-scoped staff profile (<c>M3-F03</c>).
/// Supports optional <see cref="UserId"/>, <see cref="Email"/>, <see cref="Phone"/>, and <see cref="JobTitle"/>.
/// </summary>
public sealed record StaffMemberResponse(
    Guid Id,
    Guid BusinessId,
    Guid? UserId,
    string FullName,
    string? Email,
    string? Phone,
    string? JobTitle,
    bool IsActive,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

/// <summary>
/// Publicly safe representation of an active staff member (<c>GET /api/v1/public/businesses/{businessId}/staff</c>).
/// Strictly excludes private PII (<c>Email</c>, <c>Phone</c>, <c>UserId</c>).
/// </summary>
public sealed record PublicStaffMemberResponse(
    Guid Id,
    string FullName,
    string? JobTitle);

/// <summary>
/// Request payload for creating a staff profile (<c>POST .../staff</c>).
/// </summary>
public sealed record CreateStaffMemberRequest(
    string FullName,
    string? Email,
    string? Phone,
    string? JobTitle);

/// <summary>
/// Request payload for updating a staff profile (<c>PUT .../staff/{staffMemberId}</c>).
/// </summary>
public sealed record UpdateStaffMemberRequest(
    string FullName,
    string? Email,
    string? Phone,
    string? JobTitle);

/// <summary>
/// Request payload for activating or deactivating a staff member (<c>PATCH .../staff/{staffMemberId}/status</c>).
/// </summary>
public sealed record UpdateStaffStatusRequest(bool IsActive);

/// <summary>
/// Query parameters for paginated, filterable, searchable, and sortable staff listing.
/// </summary>
public sealed record ListStaffQuery : PagedSortQuery
{
    public bool? IsActive { get; init; }
    public string? Search { get; init; }
}

/// <summary>
/// Outcome of deleting or soft-deactivating a staff member (<c>DELETE .../staff/{staffMemberId}</c>).
/// </summary>
public enum DeleteStaffOutcome
{
    NotFound,
    SoftDeactivated,
    HardDeleted
}
