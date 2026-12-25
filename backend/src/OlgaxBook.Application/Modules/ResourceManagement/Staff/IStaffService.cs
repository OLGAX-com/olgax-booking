using OlgaxBook.Application.Common.Contracts;

namespace OlgaxBook.Application.Modules.ResourceManagement.Staff;

/// <summary>
/// Application use cases for managing business-scoped staff profiles and exposing
/// public-safe active staff lists (<c>M3-F03</c>).
/// </summary>
public interface IStaffService
{
    Task<PagedResponse<StaffMemberResponse>> ListAsync(
        Guid businessId,
        ListStaffQuery query,
        CancellationToken cancellationToken = default);

    Task<StaffMemberResponse> GetByIdAsync(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken = default);

    Task<StaffMemberResponse> CreateAsync(
        Guid businessId,
        CreateStaffMemberRequest request,
        CancellationToken cancellationToken = default);

    Task<StaffMemberResponse> UpdateAsync(
        Guid businessId,
        Guid staffMemberId,
        UpdateStaffMemberRequest request,
        CancellationToken cancellationToken = default);

    Task<StaffMemberResponse> UpdateStatusAsync(
        Guid businessId,
        Guid staffMemberId,
        UpdateStaffStatusRequest request,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PublicStaffMemberResponse>> ListPublicActiveAsync(
        Guid businessId,
        Guid? serviceId = null,
        CancellationToken cancellationToken = default);
}
