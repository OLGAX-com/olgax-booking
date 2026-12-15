using OlgaxBook.Domain.Modules.BusinessManagement.Entities;

namespace OlgaxBook.Application.BusinessManagement.OperatingHours.Abstractions;

/// <summary>
/// Persistence repository for <see cref="BusinessOperatingHours"/> and <see cref="BusinessHoliday"/>.
/// Every query and write is strictly scoped to the specified <c>BusinessId</c>.
/// </summary>
public interface IOperatingHoursRepository
{
    Task<IReadOnlyList<BusinessOperatingHours>> GetOperatingHoursAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);

    Task ReplaceOperatingHoursAsync(
        Guid businessId,
        IReadOnlyList<BusinessOperatingHours> entries,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BusinessHoliday>> GetHolidaysAsync(
        Guid businessId,
        CancellationToken cancellationToken = default);

    Task<BusinessHoliday?> GetHolidayByIdAsync(
        Guid businessId,
        Guid holidayId,
        CancellationToken cancellationToken = default);

    Task<bool> HasHolidayOnDateAsync(
        Guid businessId,
        DateOnly date,
        CancellationToken cancellationToken = default);

    Task AddHolidayAsync(
        BusinessHoliday holiday,
        CancellationToken cancellationToken = default);

    Task RemoveHolidayAsync(
        BusinessHoliday holiday,
        CancellationToken cancellationToken = default);
}
