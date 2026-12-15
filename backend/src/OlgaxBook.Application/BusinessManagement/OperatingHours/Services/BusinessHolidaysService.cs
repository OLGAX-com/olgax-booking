using OlgaxBook.Application.BusinessManagement.OperatingHours.Abstractions;
using OlgaxBook.Application.BusinessManagement.OperatingHours.Contracts;
using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Domain.Modules.BusinessManagement.Entities;

namespace OlgaxBook.Application.BusinessManagement.OperatingHours.Services;

/// <summary>
/// Manages full-day business closure holidays (<c>M5-F05</c> / <c>D3</c>),
/// enforcing unique <c>(BusinessId, Date)</c> constraints and <c>D2</c> role permissions.
/// </summary>
public sealed class BusinessHolidaysService : IBusinessHolidaysService
{
    private readonly IOperatingHoursRepository _repository;
    private readonly IBusinessSettingRepository _businessRepository;
    private readonly IBusinessAuthorizationService _authorizationService;
    private readonly ICurrentUser _currentUser;
    private readonly IBusinessAuditLogWriter _auditLogWriter;
    private readonly OperatingHoursValidator _validator;

    public BusinessHolidaysService(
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

    public async Task<IReadOnlyList<BusinessHolidayItemDto>> GetHolidaysAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        await _authorizationService.AuthorizeAsync(
            businessId,
            BusinessPermissions.BusinessAccess,
            cancellationToken);

        await EnsureActiveBusinessAsync(businessId, cancellationToken);

        var holidays = await _repository.GetHolidaysAsync(businessId, cancellationToken);
        return holidays
            .OrderBy(item => item.Date)
            .Select(item => new BusinessHolidayItemDto(item.Id, item.Date, item.Name))
            .ToList();
    }

    public async Task<BusinessHolidayItemDto> CreateHolidayAsync(
        Guid businessId,
        CreateBusinessHolidayRequest request,
        CancellationToken cancellationToken = default)
    {
        await _authorizationService.AuthorizeAsync(
            businessId,
            BusinessPermissions.BusinessManage,
            cancellationToken);

        await EnsureActiveBusinessAsync(businessId, cancellationToken);

        var normalizedName = _validator.ValidateAndNormalizeHoliday(request);
        var alreadyExists = await _repository.HasHolidayOnDateAsync(
            businessId,
            request.Date,
            cancellationToken);

        if (alreadyExists)
        {
            throw new ConflictException(
                $"A full-day holiday is already scheduled for {request.Date:yyyy-MM-dd}.",
                "duplicate_holiday_date");
        }

        var nowUtc = DateTimeOffset.UtcNow;
        var entity = new BusinessHoliday
        {
            Id = Guid.NewGuid(),
            BusinessId = businessId,
            Date = request.Date,
            Name = normalizedName,
            CreatedAt = nowUtc,
            UpdatedAt = nowUtc,
        };

        await _repository.AddHolidayAsync(entity, cancellationToken);

        await _auditLogWriter.WriteAsync(
            businessId,
            _currentUser.UserId,
            action: "Created",
            entityType: "BusinessHoliday",
            entityId: entity.Id,
            metadata: new
            {
                date = entity.Date.ToString("yyyy-MM-dd"),
                name = entity.Name,
            },
            nowUtc,
            cancellationToken);

        return new BusinessHolidayItemDto(entity.Id, entity.Date, entity.Name);
    }

    public async Task DeleteHolidayAsync(
        Guid businessId,
        Guid holidayId,
        CancellationToken cancellationToken = default)
    {
        await _authorizationService.AuthorizeAsync(
            businessId,
            BusinessPermissions.BusinessManage,
            cancellationToken);

        await EnsureActiveBusinessAsync(businessId, cancellationToken);

        var holiday = await _repository.GetHolidayByIdAsync(
            businessId,
            holidayId,
            cancellationToken);

        if (holiday is null)
        {
            throw new NotFoundException(
                $"Holiday '{holidayId}' was not found for this business.",
                "holiday_not_found");
        }

        var removedDate = holiday.Date.ToString("yyyy-MM-dd");
        var removedName = holiday.Name;

        await _repository.RemoveHolidayAsync(holiday, cancellationToken);

        await _auditLogWriter.WriteAsync(
            businessId,
            _currentUser.UserId,
            action: "Updated",
            entityType: "BusinessHoliday",
            entityId: holidayId,
            metadata: new
            {
                change = "removed",
                date = removedDate,
                name = removedName,
            },
            DateTimeOffset.UtcNow,
            cancellationToken);
    }

    private async Task EnsureActiveBusinessAsync(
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
    }
}
