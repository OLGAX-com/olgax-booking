namespace OlgaxBook.Application.Modules.ResourceManagement.StaffServices;

/// <summary>
/// Application use cases for reading and idempotently replacing a staff member's
/// qualified service assignments (<c>M3-F04</c>).
/// </summary>
public interface IStaffServiceAssignmentService
{
    Task<StaffServicesResponse> GetAssignedServicesAsync(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken = default);

    Task<StaffServicesResponse> ReplaceAssignedServicesAsync(
        Guid businessId,
        Guid staffMemberId,
        ReplaceStaffServicesRequest request,
        CancellationToken cancellationToken = default);
}
