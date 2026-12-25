namespace OlgaxBook.Application.Modules.ResourceManagement.StaffSchedules;

/// <summary>
/// Persistence abstraction for business-scoped recurring staff weekly schedules.
/// </summary>
public interface IStaffScheduleStore
{
    Task<StaffScheduleOwnershipInfo?> GetOwnershipInfoAsync(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StoredStaffShift>> GetShiftsAsync(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StoredStaffShift>?> ReplaceScheduleAsync(
        Guid businessId,
        Guid staffMemberId,
        IReadOnlyList<ParsedStaffShift> shifts,
        CancellationToken cancellationToken = default);
}
