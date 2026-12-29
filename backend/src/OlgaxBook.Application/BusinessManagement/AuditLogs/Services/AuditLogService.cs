using System.Text.Json;
using OlgaxBook.Application.BusinessManagement.AuditLogs.Abstractions;
using OlgaxBook.Application.BusinessManagement.AuditLogs.Contracts;
using OlgaxBook.Application.BusinessManagement.Settings.Abstractions;
using OlgaxBook.Application.Common.Authorization;
using OlgaxBook.Application.Common.Contracts;
using OlgaxBook.Application.Common.Exceptions;
using OlgaxBook.Application.Common.Interfaces;
using OlgaxBook.Application.Common.Sorting;
using OlgaxBook.Application.Common.Validation;
using OlgaxBook.Domain.Modules.BusinessManagement.Entities;

namespace OlgaxBook.Application.BusinessManagement.AuditLogs.Services;

/// <summary>
/// Provides read-only, business-scoped audit log querying (<c>M5-F06</c>) restricted
/// strictly to <c>Owner</c> and <c>Admin</c> roles (<c>D2</c>).
/// </summary>
public sealed class AuditLogService : IAuditLogService
{
    public const int MaxActorSearchLength = 200;

    /// <summary>
    /// Allowed sort fields for <c>GET /api/v1/businesses/{businessId}/audit-logs</c>
    /// with deterministic <c>Id</c> tie-breaker.
    /// </summary>
    public static readonly SortWhitelist<BusinessAuditLog> AuditLogSortWhitelist =
        SortWhitelist.For<BusinessAuditLog>()
            .Add("occurredAtUtc", log => log.OccurredAt)
            .Add("occurredAt", log => log.OccurredAt)
            .Add("entityType", log => log.EntityType)
            .Add("action", log => log.Action)
            .WithDefault("occurredAtUtc", SortDirection.Desc)
            .WithTieBreaker(log => log.Id, SortDirection.Asc)
            .Build();

    private readonly IAuditLogRepository _repository;
    private readonly IBusinessSettingRepository _businessRepository;
    private readonly IBusinessAuthorizationService _authorizationService;

    public AuditLogService(
        IAuditLogRepository repository,
        IBusinessSettingRepository businessRepository,
        IBusinessAuthorizationService authorizationService)
    {
        _repository = repository;
        _businessRepository = businessRepository;
        _authorizationService = authorizationService;
    }

    public async Task<PagedResponse<BusinessAuditLogItemDto>> GetAuditLogsAsync(
        Guid businessId,
        AuditLogQueryRequest query,
        CancellationToken cancellationToken = default)
    {
        await _authorizationService.AuthorizeAsync(
            businessId,
            BusinessPermissions.BusinessManage,
            cancellationToken);

        var metadata = await _businessRepository.GetBusinessMetadataAsync(
            businessId,
            cancellationToken);

        if (metadata is null || !metadata.IsActive)
        {
            throw new NotFoundException(
                $"Business '{businessId}' was not found.",
                "business_not_found");
        }

        var normalizedQuery = query ?? new AuditLogQueryRequest();
        var errors = new ValidationErrorBuilder();
        errors.ValidatePagination(normalizedQuery);
        AuditLogSortWhitelist.Validate(normalizedQuery.SortBy, normalizedQuery.SortDirection, errors);

        if (normalizedQuery.StartDate.HasValue &&
            normalizedQuery.EndDate.HasValue &&
            normalizedQuery.StartDate.Value > normalizedQuery.EndDate.Value)
        {
            errors.Add("startDate", "Start date cannot be later than end date.");
        }

        var actorSearch = string.IsNullOrWhiteSpace(normalizedQuery.Actor)
            ? null
            : normalizedQuery.Actor.Trim();

        if (actorSearch is not null && actorSearch.Length > MaxActorSearchLength)
        {
            errors.Add("actor", $"Actor search term must not exceed {MaxActorSearchLength} characters.");
        }

        errors.ThrowIfHasErrors("Invalid audit log query parameters.");

        var pagination = new PaginationQuery(normalizedQuery.Page, normalizedQuery.PageSize);

        var timeZone = ResolveTimeZone(metadata.TimeZone);
        DateTimeOffset? fromUtcInclusive = normalizedQuery.StartDate.HasValue
            ? ToUtcStartOfDay(normalizedQuery.StartDate.Value, timeZone)
            : null;
        DateTimeOffset? toUtcExclusive = normalizedQuery.EndDate.HasValue
            ? ToUtcStartOfDay(normalizedQuery.EndDate.Value.AddDays(1), timeZone)
            : null;

        IReadOnlyCollection<string>? entityTypes = ResolveEntityTypeFilter(normalizedQuery.EntityType);

        var (records, totalCount) = await _repository.GetPagedAsync(
            businessId,
            entityTypes,
            fromUtcInclusive,
            toUtcExclusive,
            actorSearch,
            pagination.Skip,
            pagination.Take,
            normalizedQuery,
            cancellationToken);

        var items = records
            .Select(MapItem)
            .ToList();

        return PagedResponse<BusinessAuditLogItemDto>.Create(items, pagination, totalCount);
    }

    private static IReadOnlyCollection<string>? ResolveEntityTypeFilter(string? rawEntityType)
    {
        if (string.IsNullOrWhiteSpace(rawEntityType))
        {
            return null;
        }

        var trimmed = rawEntityType.Trim();
        if (string.Equals(trimmed, "BusinessSetting", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "BusinessSettings", StringComparison.OrdinalIgnoreCase))
        {
            return ["BusinessSetting", "BusinessSettings"];
        }

        return [trimmed];
    }

    private static BusinessAuditLogItemDto MapItem(AuditLogRecord record)
    {
        var normalizedEntityType = string.Equals(
            record.EntityType,
            "BusinessSettings",
            StringComparison.Ordinal)
            ? "BusinessSetting"
            : record.EntityType;

        var actorDisplayName = string.IsNullOrWhiteSpace(record.ActorFullName)
            ? record.ActorUserId.HasValue ? "Workspace Member" : "System"
            : record.ActorFullName;

        string? actorRole = record.ActorRole.HasValue
            ? record.ActorRole.Value.ToString()
            : record.ActorUserId.HasValue ? null : "System";

        var summary = BuildSafeSummary(record.Action, normalizedEntityType, record.Metadata);

        return new BusinessAuditLogItemDto(
            record.Id,
            record.ActorUserId,
            actorDisplayName,
            actorRole,
            record.Action,
            normalizedEntityType,
            record.EntityId,
            summary,
            record.OccurredAtUtc);
    }

    private static string BuildSafeSummary(
        string action,
        string entityType,
        string? metadataJson)
    {
        if (!string.IsNullOrWhiteSpace(metadataJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(metadataJson);
                var root = doc.RootElement;

                if (entityType == "Business" &&
                    root.TryGetProperty("changedFields", out var changedFieldsEl) &&
                    changedFieldsEl.ValueKind == JsonValueKind.Array)
                {
                    var fields = changedFieldsEl.EnumerateArray()
                        .Where(item => item.ValueKind == JsonValueKind.String)
                        .Select(item => item.GetString())
                        .Where(item => !string.IsNullOrWhiteSpace(item))
                        .ToList();

                    if (fields.Count > 0)
                    {
                        return $"Updated business profile ({string.Join(", ", fields)})";
                    }
                }

                if (entityType == "BusinessSetting" &&
                    root.TryGetProperty("changedKeys", out var changedKeysEl) &&
                    changedKeysEl.ValueKind == JsonValueKind.Array)
                {
                    var keys = changedKeysEl.EnumerateArray()
                        .Where(item => item.ValueKind == JsonValueKind.String)
                        .Select(item => item.GetString())
                        .Where(item => !string.IsNullOrWhiteSpace(item))
                        .ToList();

                    if (keys.Count > 0)
                    {
                        return $"Updated {keys.Count} setting(s): {string.Join(", ", keys)}";
                    }
                }

                if (entityType == "BusinessOperatingHours" &&
                    root.TryGetProperty("openDaysCount", out var openDaysEl) &&
                    root.TryGetProperty("periodCount", out var periodsEl))
                {
                    return $"Saved weekly schedule ({openDaysEl.GetInt32()} open day(s), {periodsEl.GetInt32()} period(s))";
                }

                if (entityType == "Appointment" &&
                    root.TryGetProperty("event", out var eventEl) &&
                    eventEl.ValueKind == JsonValueKind.String)
                {
                    var eventName = eventEl.GetString();
                    switch (eventName)
                    {
                        case "created":
                        {
                            var isPublic = root.TryGetProperty("bookingSource", out var srcEl) &&
                                           srcEl.ValueKind == JsonValueKind.String &&
                                           string.Equals(srcEl.GetString(), "PublicBooking", StringComparison.OrdinalIgnoreCase);
                            var count = root.TryGetProperty("serviceCount", out var countEl) &&
                                        countEl.TryGetInt32(out var parsedCount)
                                ? parsedCount
                                : 0;
                            var prefix = isPublic ? "Created public online booking" : "Created internal appointment";
                            return count > 0 ? $"{prefix} ({count} service(s))" : prefix;
                        }
                        case "confirmed":
                            return "Confirmed appointment";
                        case "completed":
                            return "Marked appointment as completed";
                        case "no_show":
                            return "Marked appointment as no-show";
                        case "rescheduled":
                            return "Rescheduled appointment";
                        case "cancelled":
                            return "Cancelled appointment";
                        case "staff_reassigned":
                            return "Reassigned staff on appointment";
                    }
                }

                if (entityType == "BusinessHoliday" &&
                    root.TryGetProperty("date", out var dateEl))
                {
                    var dateText = dateEl.GetString() ?? string.Empty;
                    var nameText = root.TryGetProperty("name", out var nameEl) &&
                                   nameEl.ValueKind == JsonValueKind.String
                        ? nameEl.GetString()
                        : null;
                    var isRemoved = root.TryGetProperty("change", out var changeEl) &&
                                    changeEl.ValueKind == JsonValueKind.String &&
                                    string.Equals(changeEl.GetString(), "removed", StringComparison.OrdinalIgnoreCase);

                    var verb = isRemoved ? "Removed full-day holiday" : "Added full-day holiday";
                    return string.IsNullOrWhiteSpace(nameText)
                        ? $"{verb} on {dateText}"
                        : $"{verb} on {dateText} ({nameText})";
                }
            }
            catch (JsonException)
            {
                // Ignore malformed historical metadata safely without leaking internals.
            }
        }

        return $"{action} {entityType}";
    }

    private static TimeZoneInfo ResolveTimeZone(string timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
        {
            return TimeZoneInfo.Utc;
        }

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Utc;
        }
        catch (InvalidTimeZoneException)
        {
            return TimeZoneInfo.Utc;
        }
    }

    private static DateTimeOffset ToUtcStartOfDay(DateOnly date, TimeZoneInfo timeZone)
    {
        var localDateTime = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        var offset = timeZone.GetUtcOffset(localDateTime);
        return new DateTimeOffset(localDateTime, offset).ToUniversalTime();
    }
}
