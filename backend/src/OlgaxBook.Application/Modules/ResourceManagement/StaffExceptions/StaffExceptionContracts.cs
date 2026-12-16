using OlgaxBook.Domain.Modules.ResourceManagement.Enums;

namespace OlgaxBook.Application.Modules.ResourceManagement.StaffExceptions;

/// <summary>
/// Dated availability override (<c>Blocked</c> time-off or <c>ExtraAvailability</c>)
/// stored with explicit UTC timestamps (<c>M3-F06</c>).
/// </summary>
public sealed record StaffExceptionResponse(
    Guid Id,
    Guid BusinessId,
    Guid StaffMemberId,
    DateTimeOffset StartAt,
    DateTimeOffset EndAt,
    StaffAvailabilityExceptionType ExceptionType,
    string? Reason,
    DateTimeOffset CreatedAt);

/// <summary>
/// Request payload for creating a staff availability exception (<c>POST .../exceptions</c>).
/// </summary>
public sealed record CreateStaffExceptionRequest(
    DateTimeOffset StartAt,
    DateTimeOffset EndAt,
    StaffAvailabilityExceptionType ExceptionType,
    string? Reason = null);

/// <summary>
/// Optional UTC window filter parameters for listing staff availability exceptions.
/// </summary>
public sealed record ListStaffExceptionsQuery
{
    public DateTimeOffset? From { get; init; }
    public DateTimeOffset? To { get; init; }
}

/// <summary>
/// Minimal staff ownership metadata used to enforce <c>Staff</c> view-own checks (<c>D2</c>).
/// </summary>
public sealed record StaffExceptionOwnershipInfo(
    Guid StaffMemberId,
    Guid? LinkedUserId);
