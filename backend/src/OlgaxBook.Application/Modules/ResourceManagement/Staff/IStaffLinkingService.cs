namespace OlgaxBook.Application.Modules.ResourceManagement.Staff;

/// <summary>
/// Cross-module Application contract (<c>M3-F03</c>) consumed by Module 1 (<c>M1-F08</c> invitations)
/// to optionally link or unlink a global user account to an existing business-scoped <c>StaffMember</c>.
/// </summary>
public interface IStaffLinkingService
{
    /// <summary>
    /// Links <paramref name="userId"/> to <paramref name="staffMemberId"/> strictly within <paramref name="businessId"/>.
    /// Idempotent when already linked to the same <paramref name="userId"/>.
    /// Throws <see cref="Common.Exceptions.NotFoundException"/> if the staff member does not exist in the business,
    /// and <see cref="Common.Exceptions.ConflictException"/> if the staff member or user is already linked elsewhere in the business.
    /// </summary>
    Task<StaffMemberResponse> LinkUserAsync(
        Guid businessId,
        Guid staffMemberId,
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Clears <c>UserId</c> on a staff member within <paramref name="businessId"/>.
    /// </summary>
    Task<StaffMemberResponse> UnlinkUserAsync(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Finds the staff profile linked to <paramref name="userId"/> inside <paramref name="businessId"/>, if any.
    /// </summary>
    Task<StaffMemberResponse?> FindByUserIdAsync(
        Guid businessId,
        Guid userId,
        CancellationToken cancellationToken = default);
}
