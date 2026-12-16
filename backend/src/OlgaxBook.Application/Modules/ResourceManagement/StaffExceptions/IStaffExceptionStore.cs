using OlgaxBook.Domain.Modules.ResourceManagement.Enums;

namespace OlgaxBook.Application.Modules.ResourceManagement.StaffExceptions;

/// <summary>
/// Persistence abstraction for business-scoped <c>StaffAvailabilityException</c> records.
/// </summary>
public interface IStaffExceptionStore
{
    Task<StaffExceptionOwnershipInfo?> GetOwnershipInfoAsync(
        Guid businessId,
        Guid staffMemberId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StaffExceptionResponse>> ListAsync(
        Guid businessId,
        Guid staffMemberId,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc,
        CancellationToken cancellationToken = default);

    Task<StaffExceptionResponse?> CreateAsync(
        Guid businessId,
        Guid staffMemberId,
        DateTimeOffset startAtUtc,
        DateTimeOffset endAtUtc,
        StaffAvailabilityExceptionType exceptionType,
        string? reason,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        Guid businessId,
        Guid staffMemberId,
        Guid exceptionId,
        CancellationToken cancellationToken = default);
}
