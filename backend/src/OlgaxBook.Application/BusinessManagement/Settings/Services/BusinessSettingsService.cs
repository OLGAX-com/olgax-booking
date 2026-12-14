using System.Globalization;
using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;
using OlgaxBook.Application.BusinessManagement.Settings.Contracts;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Domain.BusinessManagement;
using OlgaxBook.Domain.Modules.BusinessManagement.Entities;

namespace OlgaxBook.Application.BusinessManagement.Settings.Services;

/// <summary>
/// Implements <c>M5-F04</c> operational settings retrieval, authorization, validation,
/// persistence, default merging, audit logging, and cross-module reading.
/// </summary>
public sealed class BusinessSettingsService
    : IBusinessSettingsService, IBusinessSettingsReader
{
    private readonly IBusinessSettingRepository _repository;
    private readonly IBusinessAuthorizationService _authorizationService;
    private readonly ICurrentUser _currentUser;
    private readonly IBusinessSettingsAuditPublisher _auditPublisher;
    private readonly BusinessSettingsValidator _validator;

    public BusinessSettingsService(
        IBusinessSettingRepository repository,
        IBusinessAuthorizationService authorizationService,
        ICurrentUser currentUser,
        IBusinessSettingsAuditPublisher auditPublisher,
        BusinessSettingsValidator validator)
    {
        _repository = repository;
        _authorizationService = authorizationService;
        _currentUser = currentUser;
        _auditPublisher = auditPublisher;
        _validator = validator;
    }

    public async Task<BusinessSettingsResponse> GetSettingsAsync(
        Guid businessId,
        CancellationToken cancellationToken = default)
    {
        await AuthorizeAndGetMetadataAsync(businessId, cancellationToken);

        var metadata = await GetActiveMetadataOrThrowAsync(businessId, cancellationToken);
        var rows = await _repository.GetByBusinessIdAsync(businessId, cancellationToken);
        var effective = BuildEffectiveSettings(rows);
        var updatedAtUtc = rows.Count > 0
            ? rows.Max(r => r.UpdatedAt)
            : (DateTimeOffset?)null;

        return new BusinessSettingsResponse(
            businessId,
            metadata.Name,
            metadata.TimeZone,
            effective.BookingPolicies,
            effective.NotificationPolicies,
            updatedAtUtc);
    }

    public async Task<BusinessSettingsResponse> UpdateSettingsAsync(
        Guid businessId,
        UpdateBusinessSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        await AuthorizeAndGetMetadataAsync(businessId, cancellationToken);

        var metadata = await GetActiveMetadataOrThrowAsync(businessId, cancellationToken);

        _validator.ValidateAndThrow(request);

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
                _currentUser.UserId,
                changedKeys,
                nowUtc,
                cancellationToken);
        }

        var updatedRows = await _repository.GetByBusinessIdAsync(businessId, cancellationToken);
        var effective = BuildEffectiveSettings(updatedRows);
        var updatedAtUtc = updatedRows.Count > 0
            ? updatedRows.Max(r => r.UpdatedAt)
            : nowUtc;

        return new BusinessSettingsResponse(
            businessId,
            metadata.Name,
            metadata.TimeZone,
            effective.BookingPolicies,
            effective.NotificationPolicies,
            updatedAtUtc);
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

    private Task<ActiveBusinessMembership> AuthorizeAndGetMetadataAsync(
        Guid businessId,
        CancellationToken cancellationToken)
    {
        return _authorizationService.AuthorizeAsync(
            businessId,
            BusinessPermissions.BusinessManage,
            cancellationToken);
    }

    private async Task<BusinessSettingsMetadata> GetActiveMetadataOrThrowAsync(
        Guid businessId,
        CancellationToken cancellationToken)
    {
        var metadata = await _repository.GetBusinessMetadataAsync(businessId, cancellationToken);
        if (metadata is null || !metadata.IsActive)
        {
            throw new NotFoundException("The requested business could not be found.");
        }

        return metadata;
    }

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

        // Valid JSON primitives compatible with PostgreSQL jsonb column storage.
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
        bool defaultValue)
    {
        if (!map.TryGetValue(key, out var raw))
        {
            return defaultValue;
        }

        var normalized = raw.Trim().Trim('"');
        return bool.TryParse(normalized, out var parsed)
            ? parsed
            : defaultValue;
    }

    private static int ReadInt(
        IReadOnlyDictionary<string, string> map,
        string key,
        int defaultValue)
    {
        if (!map.TryGetValue(key, out var raw))
        {
            return defaultValue;
        }

        var normalized = raw.Trim().Trim('"');
        return int.TryParse(normalized, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : defaultValue;
    }
}
