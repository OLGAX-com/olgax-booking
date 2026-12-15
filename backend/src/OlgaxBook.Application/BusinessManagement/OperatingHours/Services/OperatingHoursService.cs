using System.Globalization;
using OlgaxBook.Application.BusinessManagement.OperatingHours.Abstractions;
using OlgaxBook.Application.BusinessManagement.OperatingHours.Contracts;
using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Domain.Modules.BusinessManagement.Entities;

namespace OlgaxBook.Application.BusinessManagement.OperatingHours.Services;

/// <summary>
/// Manages weekly business operating hours (<c>M5-F05</c>) with <c>D2</c> role checks
/// (<c>Owner</c>/<c>Admin</c> write, workspace members read) and <c>D3</c> schedule validation.
/// </summary>
public sealed class OperatingHoursService : IOperatingHoursService, IOperatingHoursReader
{
    private readonly IOperatingHoursRepository _repository;
    private readonly IBusinessSettingRepository _businessRepository;
    private readonly IBusinessAuthorizationService _authorizationService;
    private readonly ICurrentUser _currentUser;
    private readonly IBusinessAuditLogWriter _auditLogWriter;
    private readonly OperatingHoursValidator _validator;

    public OperatingHoursService(
        IOperatingHoursRepository repository,
        IBusinessSettingRepository businessRepository,
        IBusinessAuthorizationService authorizationService,
        ICurrentUser currentUser,
        IBusinessAuditLogWriter auditLogWriter,
        OperatingHoursValidator validator)
    {
        _repository = repository;
        _businessRepository = businessRepository;
        _authorizationService = authorizationService;
        _currentUser = currentUser;
        _auditLogWriter = auditLogWriter;
        _validator = validator;
    }

    public async Task<BusinessOperatingHoursResponse> GetOperatingHoursAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        await _authorizationService.AuthorizeAsync(
            businessId,
            BusinessPermissions.BusinessAccess,
            cancellationToken);

        var metadata = await GetActiveBusinessOrThrowAsync(businessId, cancellationToken);
        var rows = await _repository.GetOperatingHoursAsync(businessId, cancellationToken);

        return MapResponse(businessId, metadata.TimeZone, rows);
    }

    public async Task<BusinessOperatingHoursResponse> UpdateOperatingHoursAsync(
        Guid businessId,
        UpdateBusinessOperatingHoursRequest request,
        CancellationToken cancellationToken = default)
    {
        await _authorizationService.AuthorizeAsync(
            businessId,
            BusinessPermissions.BusinessManage,
            cancellationToken);

        var metadata = await GetActiveBusinessOrThrowAsync(businessId, cancellationToken);
        var parsedPeriods = _validator.ValidateAndParse(request);
        var nowUtc = DateTimeOffset.UtcNow;

        var entities = parsedPeriods
            .Select(period => new BusinessOperatingHours
            {
                Id = Guid.NewGuid(),
                BusinessId = businessId,
                DayOfWeek = period.DayOfWeek,
                StartTime = period.StartTime,
                EndTime = period.EndTime,
                CreatedAt = nowUtc,
                UpdatedAt = nowUtc,
            })
            .ToList();

        await _repository.ReplaceOperatingHoursAsync(businessId, entities, cancellationToken);

        var openDaysCount = entities.Select(e => e.DayOfWeek).Distinct().Count();
        await _auditLogWriter.WriteAsync(
            businessId,
            _currentUser.UserId,
            action: "Updated",
            entityType: "BusinessOperatingHours",
            entityId: businessId,
            metadata: new
            {
                openDaysCount,
                periodCount = entities.Count,
            },
            nowUtc,
            cancellationToken);

        var updatedRows = await _repository.GetOperatingHoursAsync(businessId, cancellationToken);
        return MapResponse(businessId, metadata.TimeZone, updatedRows);
    }

    public async Task<IReadOnlyDictionary<DayOfWeek, IReadOnlyList<EffectiveTimeRange>>> GetWeeklyHoursAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        if (businessId == Guid.Empty)
        {
            throw new ArgumentException("BusinessId cannot be empty.", nameof(businessId));
        }

        var rows = await _repository.GetOperatingHoursAsync(businessId, cancellationToken);
        return rows
            .GroupBy(row => row.DayOfWeek)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<EffectiveTimeRange>)group
                    .OrderBy(item => item.StartTime)
                    .Select(item => new EffectiveTimeRange(item.StartTime, item.EndTime))
                    .ToList());
    }

    public async Task<bool> IsHolidayAsync(
        Guid businessId,
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        if (businessId == Guid.Empty)
        {
            throw new ArgumentException("BusinessId cannot be empty.", nameof(businessId));
        }

        return await _repository.HasHolidayOnDateAsync(businessId, date, cancellationToken);
    }

    public async Task<EffectiveDateSchedule> GetEffectiveScheduleForDateAsync(
        Guid businessId,
        DateOnly date,
        CancellationToken cancellationToken = default)
    {
        if (businessId == Guid.Empty)
        {
            throw new ArgumentException("BusinessId cannot be empty.", nameof(businessId));
        }

        var holidays = await _repository.GetHolidaysAsync(businessId, cancellationToken);
        var holiday = holidays.FirstOrDefault(item => item.Date == date);
        if (holiday is not null)
        {
            return new EffectiveDateSchedule(
                date,
                IsHoliday: true,
                holiday.Name,
                Array.Empty<EffectiveTimeRange>());
        }

        var weekly = await GetWeeklyHoursAsync(businessId, cancellationToken);
        var periods = weekly.TryGetValue(date.DayOfWeek, out var dayPeriods)
            ? dayPeriods
            : Array.Empty<EffectiveTimeRange>();

        return new EffectiveDateSchedule(
            date,
            IsHoliday: false,
            HolidayName: null,
            periods);
    }

    private async Task<BusinessSettingsMetadata> GetActiveBusinessOrThrowAsync(
        Guid businessId,
        CancellationToken cancellationToken)
    {
        var metadata = await _businessRepository.GetBusinessMetadataAsync(
            businessId,
            cancellationToken);

        if (metadata is null || !metadata.IsActive)
        {
            throw new NotFoundException(
                $"Business '{businessId}' was not found.",
                "business_not_found");
        }

        return metadata;
    }

    private static BusinessOperatingHoursResponse MapResponse(
        Guid businessId,
        string timeZone,
        IReadOnlyList<BusinessOperatingHours> rows)
    {
        var periodsByDay = rows
            .GroupBy(row => row.DayOfWeek)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<OperatingHourPeriodDto>)group
                    .OrderBy(item => item.StartTime)
                    .Select(item => new OperatingHourPeriodDto(
                        item.Id,
                        item.StartTime.ToString("HH:mm", CultureInfo.InvariantCulture),
                        item.EndTime.ToString("HH:mm", CultureInfo.InvariantCulture)))
                    .ToList());

        var days = OperatingHoursValidator.CanonicalWeekdays
            .Select(dayMeta => new DayOperatingHoursDto(
                dayMeta.Key,
                periodsByDay.TryGetValue(dayMeta.Day, out var periods)
                    ? periods
                    : Array.Empty<OperatingHourPeriodDto>()))
            .ToList();

        DateTimeOffset? updatedAtUtc = rows.Count > 0
            ? rows.Max(row => row.UpdatedAt)
            : null;

        return new BusinessOperatingHoursResponse(
            businessId,
            timeZone,
            days,
            updatedAtUtc);
    }
}
