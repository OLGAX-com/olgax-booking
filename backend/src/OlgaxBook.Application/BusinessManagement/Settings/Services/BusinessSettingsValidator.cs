using OlgaxBook.Application.BusinessManagement.Settings.Contracts;
using OlgaxBook.Domain.BusinessManagement;

namespace OlgaxBook.Application.BusinessManagement.Settings.Services;

/// <summary>
/// Validates <see cref="UpdateBusinessSettingsRequest"/> payloads using server-authoritative
/// bounds and returns <c>camelCase</c> field keys compatible with ASP.NET Core <c>ValidationProblemDetails</c>.
/// </summary>
public sealed class BusinessSettingsValidator
{
    public IReadOnlyDictionary<string, string[]> Validate(
        UpdateBusinessSettingsRequest? request)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (request is null)
        {
            errors["request"] = ["Request body is required."];
            return errors;
        }

        if (request.BookingPolicies is null)
        {
            errors["bookingPolicies"] = ["Booking policies are required."];
        }
        else
        {
            ValidateBookingPolicies(request.BookingPolicies, errors);
        }

        if (request.NotificationPolicies is null)
        {
            errors["notificationPolicies"] = ["Notification policies are required."];
        }
        else
        {
            ValidateNotificationPolicies(request.NotificationPolicies, errors);
        }

        return errors;
    }

    private static void ValidateBookingPolicies(
        BookingPoliciesDto booking,
        IDictionary<string, string[]> errors)
    {
        if (booking.MinLeadTimeMinutes < BusinessSettingsDefaults.MinLeadTimeMinutesMin ||
            booking.MinLeadTimeMinutes > BusinessSettingsDefaults.MinLeadTimeMinutesMax)
        {
            errors["bookingPolicies.minLeadTimeMinutes"] =
            [
                $"Minimum lead time must be between {BusinessSettingsDefaults.MinLeadTimeMinutesMin} and {BusinessSettingsDefaults.MinLeadTimeMinutesMax} minutes."
            ];
        }

        if (booking.MaxAdvanceDays < BusinessSettingsDefaults.MaxAdvanceDaysMin ||
            booking.MaxAdvanceDays > BusinessSettingsDefaults.MaxAdvanceDaysMax)
        {
            errors["bookingPolicies.maxAdvanceDays"] =
            [
                $"Maximum advance booking window must be between {BusinessSettingsDefaults.MaxAdvanceDaysMin} and {BusinessSettingsDefaults.MaxAdvanceDaysMax} days."
            ];
        }

        if (!BusinessSettingsDefaults.AllowedSlotIntervalsMinutes.Contains(booking.SlotIntervalMinutes))
        {
            errors["bookingPolicies.slotIntervalMinutes"] =
            [
                "Slot interval must be 15, 30, 45, or 60 minutes."
            ];
        }

        if (booking.CancellationNoticeHours < BusinessSettingsDefaults.CancellationNoticeHoursMin ||
            booking.CancellationNoticeHours > BusinessSettingsDefaults.CancellationNoticeHoursMax)
        {
            errors["bookingPolicies.cancellationNoticeHours"] =
            [
                $"Cancellation notice must be between {BusinessSettingsDefaults.CancellationNoticeHoursMin} and {BusinessSettingsDefaults.CancellationNoticeHoursMax} hours."
            ];
        }
    }

    private static void ValidateNotificationPolicies(
        NotificationPoliciesDto notifications,
        IDictionary<string, string[]> errors)
    {
        if (notifications.ReminderLeadHours < BusinessSettingsDefaults.ReminderLeadHoursMin ||
            notifications.ReminderLeadHours > BusinessSettingsDefaults.ReminderLeadHoursMax)
        {
            errors["notificationPolicies.reminderLeadHours"] =
            [
                $"Reminder lead time must be between {BusinessSettingsDefaults.ReminderLeadHoursMin} and {BusinessSettingsDefaults.ReminderLeadHoursMax} hours."
            ];
        }
    }
}
