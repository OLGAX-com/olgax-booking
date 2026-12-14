namespace OlgaxBook.Application.Modules.Platform.Businesses;

/// <summary>
/// Persistence boundary for atomically creating a <c>Business</c> and its initial
/// active <c>Owner</c> <c>BusinessMembership</c>.
/// </summary>
public interface IBusinessCreationStore
{
    Task<BusinessResponse> CreateAsync(
        Guid ownerUserId,
        string name,
        string normalizedSlug,
        string timeZone,
        string normalizedCurrency,
        CancellationToken cancellationToken = default);
}
