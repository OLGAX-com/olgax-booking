namespace OlgaxBook.Application.Modules.Platform.Businesses;

/// <summary>
/// Input payload for creating a new business workspace.
/// Ownership is always derived from the authenticated caller rather than the request body.
/// </summary>
public sealed record CreateBusinessRequest(
    string Name,
    string Slug,
    string TimeZone,
    string Currency);
