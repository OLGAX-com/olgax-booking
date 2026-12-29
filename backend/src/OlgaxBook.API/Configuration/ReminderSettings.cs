namespace OlgaxBook.API.Configuration;

/// <summary>
/// Configuration options for <see cref="Services.ReminderBackgroundService"/> (<c>M4-F02</c> / <c>T-M4F02-1</c>).
/// </summary>
public sealed class ReminderSettings
{
    public const string SectionName = "Reminders";

    /// <summary>
    /// Enables periodic background polling for due scheduled appointment reminders. Defaults to <c>true</c>.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Delay in seconds before the first reminder sweep after host startup. Defaults to 5 seconds.
    /// </summary>
    public double InitialDelaySeconds { get; set; } = 5;

    /// <summary>
    /// Polling interval in seconds between due-reminder sweeps. Defaults to 60 seconds.
    /// </summary>
    public double PollIntervalSeconds { get; set; } = 60;

    /// <summary>
    /// Maximum number of due reminders processed per sweep. Defaults to 50.
    /// </summary>
    public int BatchSize { get; set; } = 50;
}
