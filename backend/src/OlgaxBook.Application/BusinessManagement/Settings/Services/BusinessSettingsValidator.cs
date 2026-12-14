using OlgaxBook.Application.BusinessManagement.Settings.Contracts;
using OlgaxBook.Application.Common.Validation;
using OlgaxBook.Domain.BusinessManagement;

namespace OlgaxBook.Application.BusinessManagement.Settings.Services;

/// <summary>
/// Validates <see cref="UpdateBusinessSettingsRequest"/> payloads using server-authoritative
/// bounds and builds <c>camelCase</c> field keys for <c>AppValidationException</c> (<c>SF-04</c>).
/// </summary>
public sealed class BusinessSettingsValidator
{
    public IReadOnlyDictionary<string, string[]> Validate(
        UpdateBusinessSettingsRequest? request)
    {
        var errors = new ValidationErrorBuilder();

        if (request is null)
        {
            errors.Add("request", "Request body is required.");
            return errors.Build();
        }

        if (request.BookingPolicies is null)
        {
            errors.Add("bookingPolicies", "Booking policies are required.");
        }
        else
        {
            ValidateBookingPolicies(request.BookingPolicies, errors);
        }

        if (request.NotificationPolicies is null)
        {
            errors.Add("notificationPolicies", "Notification policies are required.");
        }
        else
        {
            ValidateNotificationPolicies(request.NotificationPolicies, errors);
        }

        return errors.Build();
    }

    public void ValidateAndThrow(UpdateBusinessSettingsRequest? request)
    {
        var errors = new ValidationErrorBuilder();

        if (request is null)
        {
            errors.Add("request", "Request body is required.");
            errors.ThrowIfHasErrors("Please correct the highlighted settings fields and try again.");
            return;
        }

        if (request.BookingPolicies is null)
        {
            errors.Add("bookingPolicies", "Booking policies are required.");
        }
        else
        {
            ValidateBookingPolicies(request.BookingPolicies, errors);
        }

        if (request.NotificationPolicies is null)
        {
            errors.Add("notificationPolicies", "Notification policies are required.");
        }
        else
        {
            ValidateNotificationPolicies(request.NotificationPolicies, errors);
        }

        errors.ThrowIfHasErrors("Please correct the highlighted settings fields and try again.");
    }

    private static void ValidateBookingPolicies(
        BookingPoliciesDto booking,
        ValidationErrorBuilder errors)
    {
        errors.AddIf(
            booking.MinLeadTimeMinutes < BusinessSettingsDefaults.MinLeadTimeMinutesMin ||
            booking.MinLeadTimeMinutes > BusinessSettingsDefaults.MinLeadTimeMinutesMax,
            "bookingPolicies.minLeadTimeMinutes",
            $"Minimum lead time must be between {BusinessSettingsDefaults.MinLeadTimeMinutesMin} and {BusinessSettingsDefaults.MinLeadTimeMinutesMax} minutes.");

        errors.AddIf(
            booking.MaxAdvanceDays < BusinessSettingsDefaults.MaxAdvanceDaysMin ||
            booking.MaxAdvanceDays > BusinessSettingsDefaults.MaxAdvanceDaysMax,
            "bookingPolicies.maxAdvanceDays",
            $"Maximum advance booking window must be between {BusinessSettingsDefaults.MaxAdvanceDaysMin} and {BusinessSettingsDefaults.MaxAdvanceDaysMax} days.");

        errors.AddIf(
            !BusinessSettingsDefaults.AllowedSlotIntervalsMinutes.Contains(booking.SlotIntervalMinutes),
            "bookingPolicies.slotIntervalMinutes",
            "Slot interval must be 15, 30, 45, or 60 minutes.");

        errors.AddIf(
            booking.CancellationNoticeHours < BusinessSettingsDefaults.CancellationNoticeHoursMin ||
            booking.CancellationNoticeHours > BusinessSettingsDefaults.CancellationNoticeHoursMax,
            "bookingPolicies.cancellationNoticeHours",
            $"Cancellation notice must be between {BusinessSettingsDefaults.CancellationNoticeHoursMin} and {BusinessSettingsDefaults.CancellationNoticeHoursMax} hours.");
    }

    private static void ValidateNotificationPolicies(
        NotificationPoliciesDto notifications,
        ValidationErrorBuilder errors)
    {
        errors.AddIf(
            notifications.ReminderLeadHours < BusinessSettingsDefaults.ReminderLeadHoursMin ||
            notifications.ReminderLeadHours > BusinessSettingsDefaults.ReminderLeadHoursMax,
            "notificationPolicies.reminderLeadHours",
            $"Reminder lead time must be between {BusinessSettingsDefaults.ReminderLeadHoursMin} and {BusinessSettingsDefaults.ReminderLeadHoursMax} hours.");
    }
}
