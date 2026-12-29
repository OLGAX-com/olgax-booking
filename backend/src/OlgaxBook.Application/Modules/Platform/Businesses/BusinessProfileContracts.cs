using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.Application.Modules.Platform.Businesses;

/// <summary>
/// Business profile details returned by <c>GET</c> and <c>PUT /api/v1/businesses/{businessId}</c> (<c>M1-F06</c>).
/// </summary>
public sealed record BusinessProfileResponse(
    Guid Id,
    string Name,
    string Slug,
    string TimeZone,
    string Currency,
    bool IsActive,
    BusinessRole Role,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc);

/// <summary>
/// Explicit update request payload for <c>PUT /api/v1/businesses/{businessId}</c> (<c>M1-F06</c>).
/// </summary>
public sealed record UpdateBusinessProfileRequest(
    string Name,
    string Slug,
    string TimeZone,
    string Currency);

/// <summary>
/// Explicit status update payload for <c>PATCH /api/v1/businesses/{businessId}/status</c>.
/// </summary>
public sealed record UpdateBusinessStatusRequest(bool IsActive);
