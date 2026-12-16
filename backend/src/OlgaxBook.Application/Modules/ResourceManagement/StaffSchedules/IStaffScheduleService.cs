namespace OlgaxBook.Application.Modules.ResourceManagement.StaffSchedules;

/// <summary>
/// Application use cases for viewing and replacing recurring weekly staff schedules (<c>M3-F05</c>).
/// </summary>
public interface IStaffScheduleService
{
    Task<StaffScheduleResponse> GetScheduleAsync(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken = default);

    Task<StaffScheduleResponse> ReplaceScheduleAsync(
        Guid businessId,
        Guid staffMemberId,
        UpdateStaffScheduleRequest request,
        CancellationToken cancellationToken = default);
}
