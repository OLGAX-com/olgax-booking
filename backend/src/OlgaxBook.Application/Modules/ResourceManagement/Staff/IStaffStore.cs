using OlgaxBook.Application.Common.Contracts;

namespace OlgaxBook.Application.Modules.ResourceManagement.Staff;

/// <summary>
/// Persistence abstraction for business-scoped staff profiles, public active staff reads,
/// and <c>M1-F08</c> user linking.
/// </summary>
public interface IStaffStore
{
    Task<PagedResponse<StaffMemberResponse>> ListAsync(
        Guid businessId,
        ListStaffQuery query,
        CancellationToken cancellationToken = default);

    Task<StaffMemberResponse?> GetByIdAsync(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken = default);

    Task<StaffMemberResponse?> FindByUserIdAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<StaffMemberResponse?> CreateAsync(
        Guid businessId,
        string fullName,
        string? email,
        string? phone,
        string? jobTitle,
        CancellationToken cancellationToken = default);

    Task<StaffMemberResponse?> UpdateAsync(
        Guid businessId,
        Guid staffMemberId,
        string fullName,
        string? email,
        string? phone,
        string? jobTitle,
        CancellationToken cancellationToken = default);

    Task<StaffMemberResponse?> UpdateStatusAsync(
        Guid businessId,
        Guid staffMemberId,
        bool isActive,
        CancellationToken cancellationToken = default);

    Task<DeleteStaffOutcome> DeleteOrDeactivateAsync(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PublicStaffMemberResponse>?> ListPublicActiveAsync(
        Guid businessId,
        Guid? serviceId = null,
        CancellationToken cancellationToken = default);

    Task<StaffMemberResponse?> LinkUserAsync(
        Guid businessId,
        Guid staffMemberId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<StaffMemberResponse?> UnlinkUserAsync(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken = default);
}
