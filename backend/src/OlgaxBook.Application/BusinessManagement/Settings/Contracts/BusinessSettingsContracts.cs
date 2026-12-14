namespace OlgaxBook.Application.BusinessManagement.Settings.Contracts;

/// <summary>
/// Booking availability and cancellation policy settings (<c>M5-F04</c>).
/// </summary>
public sealed record BookingPoliciesDto(
    bool PublicBookingEnabled,
    int MinLeadTimeMinutes,
    int MaxAdvanceDays,
    int SlotIntervalMinutes,
    int CancellationNoticeHours,
    bool RequireDeposit);

/// <summary>
/// Automated email notification and reminder policy settings (<c>M5-F04</c>).
/// </summary>
public sealed record NotificationPoliciesDto(
    bool EmailEnabled,
    bool SendConfirmationEmail,
    bool SendReminderEmail,
    int ReminderLeadHours);

/// <summary>
/// API response contract for <c>GET</c> and <c>PUT /api/v1/businesses/{businessId}/settings</c>.
/// Matches the frontend <c>BusinessSettingsResponse</c> TypeScript contract.
/// </summary>
public sealed record BusinessSettingsResponse(
    Guid BusinessId,
    string BusinessName,
    string BusinessTimeZone,
    BookingPoliciesDto BookingPolicies,
    NotificationPoliciesDto NotificationPolicies,
    DateTimeOffset? UpdatedAtUtc);

/// <summary>
/// Explicit update request DTO for <c>PUT /api/v1/businesses/{businessId}/settings</c>.
/// Never accepts <c>BusinessId</c> or actor identity in the request body.
/// </summary>
public sealed record UpdateBusinessSettingsRequest(
    BookingPoliciesDto? BookingPolicies,
    NotificationPoliciesDto? NotificationPolicies);
