using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;

namespace OlgaxBook.Application.Modules.Platform.Businesses;

public interface IGetAccessibleBusinessesHandler
{
    Task<IReadOnlyList<BusinessResponse>> HandleAsync(
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Returns all active businesses for which the authenticated caller holds an
/// active <c>BusinessMembership</c>.
/// </summary>
public sealed class GetAccessibleBusinessesHandler : IGetAccessibleBusinessesHandler
{
    private readonly ICurrentUser _currentUser;
    private readonly IAccessibleBusinessesReader _accessibleBusinessesReader;

    public GetAccessibleBusinessesHandler(
        ICurrentUser currentUser,
        IAccessibleBusinessesReader accessibleBusinessesReader)
    {
        _currentUser = currentUser;
        _accessibleBusinessesReader = accessibleBusinessesReader;
    }

    public async Task<IReadOnlyList<BusinessResponse>> HandleAsync(
        CancellationToken cancellationToken = default)
    {
        if (!_currentUser.IsAuthenticated || _currentUser.UserId is null)
        {
            throw new UnauthorizedAppException();
        }

        return await _accessibleBusinessesReader.GetAccessibleByUserIdAsync(
            _currentUser.UserId.Value,
            cancellationToken);
    }
}
