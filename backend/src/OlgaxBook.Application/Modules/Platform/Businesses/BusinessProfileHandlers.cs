using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Common.Validation;

namespace OlgaxBook.Application.Modules.Platform.Businesses;

public interface IGetBusinessProfileHandler
{
    Task<BusinessProfileResponse> HandleAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);
}

public interface IUpdateBusinessProfileHandler
{
    Task<BusinessProfileResponse> HandleAsync(
        Guid businessId,
        UpdateBusinessProfileRequest request,
        CancellationToken cancellationToken = default);
}

public interface IUpdateBusinessStatusHandler
{
    Task<BusinessProfileResponse> HandleAsync(
        Guid businessId,
        UpdateBusinessStatusRequest request,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Reads business profile identity details (<c>M1-F06</c>) for any active business member (<c>D2</c>).
/// </summary>
public sealed class GetBusinessProfileHandler : IGetBusinessProfileHandler
{
    private readonly IBusinessAuthorizationService _authorizationService;
    private readonly IBusinessProfileStore _profileStore;

    public GetBusinessProfileHandler(
        IBusinessAuthorizationService authorizationService,
        IBusinessProfileStore profileStore)
    {
        _authorizationService = authorizationService;
        _profileStore = profileStore;
    }

    public async Task<BusinessProfileResponse> HandleAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        var membership = await _authorizationService.AuthorizeAsync(
            businessId,
            BusinessPermissions.BusinessAccess,
            cancellationToken);

        return await _profileStore.GetAsync(
            businessId,
            membership.Role,
            cancellationToken);
    }
}

/// <summary>
/// Validates and updates business profile identity details (<c>M1-F06</c>),
/// restricted strictly to <c>Owner</c> and <c>Admin</c> roles (<c>D2</c>).
/// </summary>
public sealed class UpdateBusinessProfileHandler : IUpdateBusinessProfileHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IBusinessAuthorizationService _authorizationService;
    private readonly IBusinessProfileStore _profileStore;

    public UpdateBusinessProfileHandler(
        ICurrentUser currentUser,
        IBusinessAuthorizationService authorizationService,
        IBusinessProfileStore profileStore)
    {
        _currentUser = currentUser;
        _authorizationService = authorizationService;
        _profileStore = profileStore;
    }

    public async Task<BusinessProfileResponse> HandleAsync(
        Guid businessId,
        UpdateBusinessProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var membership = await _authorizationService.AuthorizeAsync(
            businessId,
            BusinessPermissions.BusinessManage,
            cancellationToken);

        var errors = new ValidationErrorBuilder();
        BusinessValidation.ValidateBusinessInputs(
            errors,
            request.Name,
            request.Slug,
            request.TimeZone,
            request.Currency);
        errors.ThrowIfHasErrors();

        return await _profileStore.UpdateAsync(
            businessId,
            _currentUser.UserId,
            membership.Role,
            BusinessValidation.NormalizeName(request.Name),
            BusinessValidation.NormalizeSlug(request.Slug),
            BusinessValidation.NormalizeTimeZone(request.TimeZone),
            BusinessValidation.NormalizeCurrency(request.Currency),
            cancellationToken);
    }
}

/// <summary>
/// Updates a business workspace's active status (including soft-deactivation / deletion)
/// strictly for workspace <c>Owner</c> members (<c>D2</c> / <c>D8</c> / <c>Q5</c>).
/// </summary>
public sealed class UpdateBusinessStatusHandler : IUpdateBusinessStatusHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IBusinessAuthorizationService _authorizationService;
    private readonly IBusinessProfileStore _profileStore;

    public UpdateBusinessStatusHandler(
        ICurrentUser currentUser,
        IBusinessAuthorizationService authorizationService,
        IBusinessProfileStore profileStore)
    {
        _currentUser = currentUser;
        _authorizationService = authorizationService;
        _profileStore = profileStore;
    }

    public async Task<BusinessProfileResponse> HandleAsync(
        Guid businessId,
        UpdateBusinessStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var membership = await _authorizationService.AuthorizeAsync(
            businessId,
            BusinessPermissions.OwnersManage,
            cancellationToken);

        return await _profileStore.UpdateStatusAsync(
            businessId,
            _currentUser.UserId,
            membership.Role,
            request.IsActive,
            cancellationToken);
    }
}
