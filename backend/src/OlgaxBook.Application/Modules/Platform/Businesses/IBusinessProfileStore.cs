using OlgaxBook.Domain.Modules.Platform.Enums;

namespace OlgaxBook.Application.Modules.Platform.Businesses;

public interface IBusinessProfileStore
{
    Task<BusinessProfileResponse> GetAsync(
        Guid businessId,
        BusinessRole callerRole,
        CancellationToken cancellationToken = default);

    Task<BusinessProfileResponse> UpdateAsync(
        Guid businessId,
        Guid? actorUserId,
        BusinessRole callerRole,
        string name,
        string normalizedSlug,
        string timeZone,
        string normalizedCurrency,
        CancellationToken cancellationToken = default);

    Task<BusinessProfileResponse> UpdateStatusAsync(
        Guid businessId,
        Guid? actorUserId,
        BusinessRole callerRole,
        bool isActive,
        CancellationToken cancellationToken = default);
}
