namespace OlgaxBook.Domain.BusinessManagement;

/// <summary>
/// Authoritative default values and validation bounds for <c>M5-F04</c> operational settings.
/// Aligned with the frontend Task 66 validation rules.
/// </summary>
public static class BusinessSettingsDefaults
{
    public const bool PublicBookingEnabled = true;
    public const int MinLeadTimeMinutes = 60;
    public const int MaxAdvanceDays = 60;
    public const int SlotIntervalMinutes = 30;
    public const int CancellationNoticeHours = 24;
    public const bool RequireDeposit = false;

    public const bool EmailEnabled = true;
    public const bool SendConfirmationEmail = true;
    public const bool SendReminderEmail = true;
    public const int ReminderLeadHours = 24;

    public const int MinLeadTimeMinutesMin = 0;
    public const int MinLeadTimeMinutesMax = 43200;

    public const int MaxAdvanceDaysMin = 1;
    public const int MaxAdvanceDaysMax = 365;

    public static readonly IReadOnlySet<int> AllowedSlotIntervalsMinutes =
        new HashSet<int> { 15, 30, 45, 60 };

    public const int CancellationNoticeHoursMin = 0;
    public const int CancellationNoticeHoursMax = 720;

    public const int ReminderLeadHoursMin = 1;
    public const int ReminderLeadHoursMax = 168;
}
