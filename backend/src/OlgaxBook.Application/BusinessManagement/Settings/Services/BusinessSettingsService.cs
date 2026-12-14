using System.Globalization;
using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;
using OlgaxBook.Application.BusinessManagement.Settings.Contracts;
using OlgaxBook.Domain.BusinessManagement;

namespace OlgaxBook.Application.BusinessManagement.Settings.Services;

/// <summary>
/// Implements <c>M5-F04</c> operational settings retrieval, validation, persistence,
/// default merging, audit publishing, and cross-module reading.
/// </summary>
public sealed class BusinessSettingsService
    : IBusinessSettingsService, IBusinessSettingsReader
{
    private readonly IBusinessSettingRepository _repository;
    private readonly IBusinessSettingsAccessService _accessService;
    private readonly IBusinessSettingsAuditPublisher _auditPublisher;
    private readonly BusinessSettingsValidator _validator;

    public BusinessSettingsService(
        IBusinessSettingRepository repository,
        IBusinessSettingsAccessService accessService,
        IBusinessSettingsAuditPublisher auditPublisher,
        BusinessSettingsValidator validator)
    {
        _repository = repository;
        _accessService = accessService;
        _auditPublisher = auditPublisher;
        _validator = validator;
    }

    public async Task<BusinessSettingsOperationResult> GetSettingsAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        if (businessId == Guid.Empty)
        {
            return BusinessSettingsOperationResult.NotFound(
                "The requested business could not be found.");
        }

        var access = await _accessService.AuthorizeManageSettingsAsync(
            businessId,
            cancellationToken);

        var accessFailure = MapAccessFailure(access);
        if (accessFailure is not null)
        {
            return accessFailure;
        }

        var rows = await _repository.GetByBusinessIdAsync(businessId, cancellationToken);
        var effective = BuildEffectiveSettings(rows);
        var updatedAtUtc = rows.Count > 0
            ? rows.Max(r => r.UpdatedAt)
            : (DateTimeOffset?)null;

        return BusinessSettingsOperationResult.Ok(
            new BusinessSettingsResponse(
                businessId,
                access.BusinessName ?? "Workspace",
                access.BusinessTimeZone ?? "Asia/Colombo",
                effective.BookingPolicies,
                effective.NotificationPolicies,
                updatedAtUtc));
    }

    public async Task<BusinessSettingsOperationResult> UpdateSettingsAsync(
        Guid businessId,
        UpdateBusinessSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        if (businessId == Guid.Empty)
        {
            return BusinessSettingsOperationResult.NotFound(
                "The requested business could not be found.");
        }

        var access = await _accessService.AuthorizeManageSettingsAsync(
            businessId,
            cancellationToken);

        var accessFailure = MapAccessFailure(access);
        if (accessFailure is not null)
        {
            return accessFailure;
        }

        var validationErrors = _validator.Validate(request);
        if (validationErrors.Count > 0)
        {
            return BusinessSettingsOperationResult.Invalid(validationErrors);
        }

        var nowUtc = DateTimeOffset.UtcNow;
        var serializedSettings = SerializeRequest(request);
        var changedKeys = await _repository.UpsertRangeAsync(
            businessId,
            serializedSettings,
            nowUtc,
            cancellationToken);

        if (changedKeys.Count > 0)
        {
            await _auditPublisher.PublishSettingsUpdatedAsync(
                businessId,
                access.ActorUserId,
                changedKeys,
                nowUtc,
                cancellationToken);
        }

        var updatedRows = await _repository.GetByBusinessIdAsync(businessId, cancellationToken);
        var effective = BuildEffectiveSettings(updatedRows);
        var updatedAtUtc = updatedRows.Count > 0
            ? updatedRows.Max(r => r.UpdatedAt)
            : nowUtc;

        return BusinessSettingsOperationResult.Ok(
            new BusinessSettingsResponse(
                businessId,
                access.BusinessName ?? "Workspace",
                access.BusinessTimeZone ?? "Asia/Colombo",
                effective.BookingPolicies,
                effective.NotificationPolicies,
                updatedAtUtc));
    }

    public async Task<EffectiveBusinessSettings> GetEffectiveSettingsAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        if (businessId == Guid.Empty)
        {
            throw new ArgumentException(
                "BusinessId cannot be empty.",
                nameof(businessId));
        }

        var rows = await _repository.GetByBusinessIdAsync(businessId, cancellationToken);
        return BuildEffectiveSettings(rows);
    }

    private static BusinessSettingsOperationResult? MapAccessFailure(
        BusinessSettingsAccessResult access) =>
        access.Status switch
        {
            BusinessSettingsAccessStatus.Allowed => null,
            BusinessSettingsAccessStatus.NotAuthenticated =>
                BusinessSettingsOperationResult.Unauthorized(access.ErrorDetail),
            BusinessSettingsAccessStatus.Forbidden =>
                BusinessSettingsOperationResult.Forbidden(access.ErrorDetail),
            BusinessSettingsAccessStatus.NotFound =>
                BusinessSettingsOperationResult.NotFound(access.ErrorDetail),
            _ => BusinessSettingsOperationResult.Forbidden(access.ErrorDetail),
        };

    private static EffectiveBusinessSettings BuildEffectiveSettings(
        IReadOnlyList<BusinessSetting> rows)
    {
        var map = rows.ToDictionary(
            r => r.SettingKey,
            r => r.SettingValue,
            StringComparer.Ordinal);

        var booking = new BookingPoliciesDto(
            PublicBookingEnabled: ReadBool(
                map,
                BusinessSettingKeys.PublicBookingEnabled,
                BusinessSettingsDefaults.PublicBookingEnabled),
            MinLeadTimeMinutes: ReadInt(
                map,
                BusinessSettingKeys.MinLeadTimeMinutes,
                BusinessSettingsDefaults.MinLeadTimeMinutes),
            MaxAdvanceDays: ReadInt(
                map,
                BusinessSettingKeys.MaxAdvanceDays,
                BusinessSettingsDefaults.MaxAdvanceDays),
            SlotIntervalMinutes: ReadInt(
                map,
                BusinessSettingKeys.SlotIntervalMinutes,
                BusinessSettingsDefaults.SlotIntervalMinutes),
            CancellationNoticeHours: ReadInt(
                map,
                BusinessSettingKeys.CancellationNoticeHours,
                BusinessSettingsDefaults.CancellationNoticeHours),
            RequireDeposit: ReadBool(
                map,
                BusinessSettingKeys.RequireDeposit,
                BusinessSettingsDefaults.RequireDeposit));

        var notifications = new NotificationPoliciesDto(
            EmailEnabled: ReadBool(
                map,
                BusinessSettingKeys.EmailEnabled,
                BusinessSettingsDefaults.EmailEnabled),
            SendConfirmationEmail: ReadBool(
                map,
                BusinessSettingKeys.SendConfirmationEmail,
                BusinessSettingsDefaults.SendConfirmationEmail),
            SendReminderEmail: ReadBool(
                map,
                BusinessSettingKeys.SendReminderEmail,
                BusinessSettingsDefaults.SendReminderEmail),
            ReminderLeadHours: ReadInt(
                map,
                BusinessSettingKeys.ReminderLeadHours,
                BusinessSettingsDefaults.ReminderLeadHours));

        return new EffectiveBusinessSettings(booking, notifications);
    }

    private static Dictionary<string, string> SerializeRequest(
        UpdateBusinessSettingsRequest request)
    {
        var booking = request.BookingPolicies!;
        var notifications = request.NotificationPolicies!;

        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [BusinessSettingKeys.PublicBookingEnabled] =
                booking.PublicBookingEnabled ? "true" : "false",
            [BusinessSettingKeys.MinLeadTimeMinutes] =
                booking.MinLeadTimeMinutes.ToString(CultureInfo.InvariantCulture),
            [BusinessSettingKeys.MaxAdvanceDays] =
                booking.MaxAdvanceDays.ToString(CultureInfo.InvariantCulture),
            [BusinessSettingKeys.SlotIntervalMinutes] =
                booking.SlotIntervalMinutes.ToString(CultureInfo.InvariantCulture),
            [BusinessSettingKeys.CancellationNoticeHours] =
                booking.CancellationNoticeHours.ToString(CultureInfo.InvariantCulture),
            [BusinessSettingKeys.RequireDeposit] =
                booking.RequireDeposit ? "true" : "false",
            [BusinessSettingKeys.EmailEnabled] =
                notifications.EmailEnabled ? "true" : "false",
            [BusinessSettingKeys.SendConfirmationEmail] =
                notifications.SendConfirmationEmail ? "true" : "false",
            [BusinessSettingKeys.SendReminderEmail] =
                notifications.SendReminderEmail ? "true" : "false",
            [BusinessSettingKeys.ReminderLeadHours] =
                notifications.ReminderLeadHours.ToString(CultureInfo.InvariantCulture),
        };
    }

    private static bool ReadBool(
        IReadOnlyDictionary<string, string> map,
        string key,
        bool defaultValue) =>
        map.TryGetValue(key, out var raw) && bool.TryParse(raw, out var parsed)
            ? parsed
            : defaultValue;

    private static int ReadInt(
        IReadOnlyDictionary<string, string> map,
        string key,
        int defaultValue) =>
        map.TryGetValue(key, out var raw) &&
        int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : defaultValue;
}
