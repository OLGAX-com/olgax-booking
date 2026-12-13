using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.Application.Common.Authorization;

/// <summary>
/// Represents a live, verified active business membership for the current authenticated user.
/// </summary>
public sealed record ActiveBusinessMembership(
    Guid BusinessId,
    Guid UserId,
    BusinessRole Role);
