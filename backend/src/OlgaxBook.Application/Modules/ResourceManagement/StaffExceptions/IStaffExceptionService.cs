namespace OlgaxBook.Application.Modules.ResourceManagement.StaffExceptions;

/// <summary>
/// Application use cases for viewing, creating, and deleting dated staff availability
/// exceptions (<c>M3-F06</c>).
/// </summary>
public interface IStaffExceptionService
{
    Task<IReadOnlyList<StaffExceptionResponse>> ListAsync(
        Guid businessId,
        Guid staffMemberId,
        ListStaffExceptionsQuery query,
        CancellationToken cancellationToken = default);

    Task<StaffExceptionResponse> CreateAsync(
        Guid businessId,
        Guid staffMemberId,
        CreateStaffExceptionRequest request,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        Guid businessId,
        Guid staffMemberId,
        Guid exceptionId,
        CancellationToken cancellationToken = default);
}
