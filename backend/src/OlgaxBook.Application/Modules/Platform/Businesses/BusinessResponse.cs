using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.Application.Modules.Platform.Businesses;

/// <summary>
/// Publicly safe representation of a business workspace and the caller's role in it.
/// </summary>
public sealed record BusinessResponse(
    Guid Id,
    string Name,
    string Slug,
    string TimeZone,
    string Currency,
    bool IsActive,
    BusinessRole Role,
    DateTimeOffset CreatedAtUtc);
