using System.Collections.Frozen;

using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Common.Validation;

namespace OlgaxBook.Application.Modules.Platform.Businesses;

public interface ICreateBusinessHandler
{
    Task<BusinessResponse> HandleAsync(
        CreateBusinessRequest request,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Validates workspace creation inputs (D6 currency, D10 slug rules, IANA time zone),
/// derives ownership strictly from <see cref="ICurrentUser"/>, and delegates atomic creation.
/// </summary>
public sealed class CreateBusinessHandler : ICreateBusinessHandler
{
    public const int MaxNameLength = BusinessValidation.MaxNameLength;
    public const int MaxSlugLength = BusinessValidation.MaxSlugLength;
    public const int MaxTimeZoneLength = BusinessValidation.MaxTimeZoneLength;

    /// <summary>
    /// Reserved top-level route names per architecture decision D10.
    /// </summary>
    public static readonly FrozenSet<string> ReservedSlugs = BusinessValidation.ReservedSlugs;

    private readonly ICurrentUser _currentUser;
    private readonly IBusinessCreationStore _businessCreationStore;

    public CreateBusinessHandler(
        ICurrentUser currentUser,
        IBusinessCreationStore businessCreationStore)
    {
        _currentUser = currentUser;
        _businessCreationStore = businessCreationStore;
    }

    public async Task<BusinessResponse> HandleAsync(
        CreateBusinessRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
        {
            throw new UnauthorizedAppException();
        }

        var errors = new ValidationErrorBuilder();
        BusinessValidation.ValidateBusinessInputs(
            errors,
            request.Name,
            request.Slug,
            request.TimeZone,
            request.Currency);
        errors.ThrowIfHasErrors();

        return await _businessCreationStore.CreateAsync(
            _currentUser.UserId.Value,
            BusinessValidation.NormalizeName(request.Name),
            BusinessValidation.NormalizeSlug(request.Slug),
            BusinessValidation.NormalizeTimeZone(request.TimeZone),
            BusinessValidation.NormalizeCurrency(request.Currency),
            cancellationToken);
    }
}
