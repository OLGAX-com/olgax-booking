using OlgaxBook.Application.Common.Exceptions;

namespace OlgaxBook.Application.Modules.Platform.Businesses;

/// <summary>
/// Resolves public-safe business metadata for anonymous booking pages by UUID or slug.
/// </summary>
public sealed class GetPublicBusinessHandler : IGetPublicBusinessHandler
{
    public const string BusinessNotFoundCode = "business_not_found";

    private readonly IPublicBusinessReader _reader;

    public GetPublicBusinessHandler(IPublicBusinessReader reader)
    {
        _reader = reader;
    }

    public async Task<PublicBusinessSummaryResponse> GetByIdAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        if (businessId == Guid.Empty)
        {
            throw new NotFoundException(
                "Business was not found.",
                BusinessNotFoundCode);
        }

        var business = await _reader.GetByIdAsync(businessId, cancellationToken);
        if (business is null)
        {
            throw new NotFoundException(
                $"Business '{businessId}' was not found.",
                BusinessNotFoundCode);
        }

        return business;
    }

    public async Task<PublicBusinessSummaryResponse> GetBySlugAsync(
        string slug,
        CancellationToken cancellationToken = default)
    {
        var normalizedSlug = BusinessValidation.NormalizeSlug(slug);
        if (string.IsNullOrEmpty(normalizedSlug) || normalizedSlug.Length > BusinessValidation.MaxSlugLength)
        {
            throw new NotFoundException(
                "Business was not found.",
                BusinessNotFoundCode);
        }

        var business = await _reader.GetBySlugAsync(normalizedSlug, cancellationToken);
        if (business is null)
        {
            throw new NotFoundException(
                $"Business '{normalizedSlug}' was not found.",
                BusinessNotFoundCode);
        }

        return business;
    }
}
