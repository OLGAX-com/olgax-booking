using OlgaxBook.Application.Common.Exceptions;

namespace OlgaxBook.Application.Modules.ResourceManagement.StaffServices;

/// <summary>
/// Enforces tenant-scoped service validation and idempotent deduplication when reading or
/// replacing a staff member's assigned services (<c>M3-F04</c>).
/// </summary>
public sealed class StaffServiceAssignmentService : IStaffServiceAssignmentService
{
    private const string StaffNotFoundMessage = "Staff member was not found.";
    private const string StaffNotFoundCode = "STAFF_MEMBER_NOT_FOUND";

    private readonly IStaffServiceAssignmentStore _store;

    public StaffServiceAssignmentService(IStaffServiceAssignmentStore store)
    {
        _store = store;
    }

    public async Task<StaffServicesResponse> GetAssignedServicesAsync(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken = default)
    {
        var response = await _store.GetAssignedServicesAsync(
            businessId,
            staffMemberId,
            cancellationToken);

        if (response is null)
        {
            throw new NotFoundException(StaffNotFoundMessage, StaffNotFoundCode);
        }

        return response;
    }

    public async Task<StaffServicesResponse> ReplaceAssignedServicesAsync(
        Guid businessId,
        Guid staffMemberId,
        ReplaceStaffServicesRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null || request.ServiceIds is null)
        {
            throw AppValidationException.ForField(
                "serviceIds",
                "Service IDs list is required.");
        }

        if (request.ServiceIds.Any(id => id == Guid.Empty))
        {
            throw AppValidationException.ForField(
                "serviceIds",
                "Service IDs cannot contain an empty GUID.");
        }

        var distinctIds = request.ServiceIds.Distinct().ToList();

        var result = await _store.ReplaceAssignedServicesAsync(
            businessId,
            staffMemberId,
            distinctIds,
            cancellationToken);

        if (!result.StaffFound)
        {
            throw new NotFoundException(StaffNotFoundMessage, StaffNotFoundCode);
        }

        if (result.InvalidServiceIds.Count > 0)
        {
            throw AppValidationException.ForField(
                "serviceIds",
                "One or more selected services do not belong to this business.");
        }

        return result.Response!;
    }
}
