namespace OlgaxBook.Domain.BusinessManagement;

/// <summary>
/// Whitelisted operational setting keys managed by Module 5 (<c>M5-F04</c>).
/// Distinct from Module 1 core <c>Business</c> profile properties and Module 5 <c>M5-F05</c> operating hours.
/// </summary>
public static class BusinessSettingKeys
{
    public const string PublicBookingEnabled = "booking.publicBookingEnabled";
    public const string MinLeadTimeMinutes = "booking.minLeadTimeMinutes";
    public const string MaxAdvanceDays = "booking.maxAdvanceDays";
    public const string SlotIntervalMinutes = "booking.slotIntervalMinutes";
    public const string CancellationNoticeHours = "booking.cancellationNoticeHours";
    public const string RequireDeposit = "booking.requireDeposit";

    public const string EmailEnabled = "notifications.emailEnabled";
    public const string SendConfirmationEmail = "notifications.sendConfirmationEmail";
    public const string SendReminderEmail = "notifications.sendReminderEmail";
    public const string ReminderLeadHours = "notifications.reminderLeadHours";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        PublicBookingEnabled,
        MinLeadTimeMinutes,
        MaxAdvanceDays,
        SlotIntervalMinutes,
        CancellationNoticeHours,
        RequireDeposit,
        EmailEnabled,
        SendConfirmationEmail,
        SendReminderEmail,
        ReminderLeadHours,
    };

    public static bool IsValid(string? settingKey) =>
        !string.IsNullOrWhiteSpace(settingKey) && All.Contains(settingKey);
}
