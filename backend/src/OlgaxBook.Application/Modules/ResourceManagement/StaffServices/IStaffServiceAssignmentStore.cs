namespace OlgaxBook.Application.Modules.ResourceManagement.StaffServices;

/// <summary>
/// Persistence abstraction for transactional, business-scoped <c>StaffService</c> assignment replacement.
/// </summary>
public interface IStaffServiceAssignmentStore
{
    Task<StaffServicesResponse?> GetAssignedServicesAsync(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken = default);

    Task<ReplaceStaffServicesStoreResult> ReplaceAssignedServicesAsync(
        Guid businessId,
        Guid staffMemberId,
        IReadOnlyList<Guid> distinctServiceIds,
        CancellationToken cancellationToken = default);
}
