namespace OlgaxBook.Application.Modules.Platform.Businesses;

/// <summary>
/// Persistence boundary for reading active business workspaces accessible to a user.
/// </summary>
public interface IAccessibleBusinessesReader
{
    Task<IReadOnlyList<BusinessResponse>> GetAccessibleByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
